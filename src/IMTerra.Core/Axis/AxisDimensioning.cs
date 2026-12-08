using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Dónde va el texto de una marca de acotación (cuadro «Marcas de Acotacion» de el programa de referencia).</summary>
    public enum DimTextMode { None = 0, Left = 1, Center = 2, Right = 3 }

    /// <summary>Lado de los textos de las curvas en los puntos singulares (Interior / Exterior / Ignorar).</summary>
    public enum DimCurveSide { Interior, Exterior, Ignore }

    /// <summary>Opciones de un tipo de marca: longitud, prolongación (hacia el texto) y lado del texto; las dimensiones son «a escala 1:1000».</summary>
    public sealed class DimMarkOptions
    {
        public double Interval, Length, Prolongation;
        public DimTextMode Text;

        public DimMarkOptions() { }
        public DimMarkOptions(double interval, double length, double prolongation, DimTextMode text) { Interval = interval; Length = length; Prolongation = prolongation; Text = text; }
        public DimMarkOptions Clone() { return (DimMarkOptions)MemberwiseClone(); }
    }

    /// <summary>Opciones de «Acotar Eje» con los valores por defecto de el programa de referencia (spec 061, RF-2/RF-5; §77.1).</summary>
    public sealed class AxisDimOptions
    {
        public DimMarkOptions Short = new DimMarkOptions(10, 3, 0, DimTextMode.None);
        public DimMarkOptions Long = new DimMarkOptions(100, 7, 15, DimTextMode.Left);
        public DimMarkOptions Singular = new DimMarkOptions(0, 7, 30, DimTextMode.Right);
        public bool SingularOn = true;
        public DimCurveSide CurveSide = DimCurveSide.Interior;
        public bool Intersections;
        public bool InvertVertically;
        public bool UseSpecific;
        public List<double> SpecificPks = new List<double>();
        public double Scale = 1000;
        public double TextHeight = 1.5;
        public string Layer = "EJE-ACOTACION";
        public string Style = "STANDARD";
        public bool AxisName;
        /// <summary>Tipo de línea de las tangentes de los PI.</summary>
        public string IntersectionLineType = "ISO03W100";
        /// <summary>Capa del nombre del eje.</summary>
        public string NameLayer = "EJE_PK";

        public AxisDimOptions Clone()
        {
            var o = (AxisDimOptions)MemberwiseClone();
            o.Short = Short.Clone(); o.Long = Long.Clone(); o.Singular = Singular.Clone(); o.SpecificPks = new List<double>(SpecificPks);
            return o;
        }
    }

    /// <summary>Una línea de la acotación (marca o tangente de un PI).</summary>
    public sealed class DimLine
    {
        public double X1, Y1, X2, Y2;
        public string Layer, LineType;
    }

    /// <summary>
    /// Un texto de la acotación: punto de alineación, altura, giro (rad) y justificación como las de <c>TEXT</c> (horizontal 0 izquierda, 1 centro,
    /// 2 derecha; vertical 0 línea base, 1 abajo, 2 centro, 3 arriba).
    /// </summary>
    public sealed class DimText
    {
        public string Text, Layer;
        public double X, Y, Height, Rotation;
        public int HAlign, VAlign;
    }

    /// <summary>Resultado de acotar un eje.</summary>
    public sealed class DimResult
    {
        public readonly List<DimLine> Lines = new List<DimLine>();
        public readonly List<DimText> Texts = new List<DimText>();
    }

    /// <summary>Formatos de los textos de la acotación de el programa de referencia (spec 061, §77.1).</summary>
    public static class AxisDimFormat
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>« 0+762.798 »: km, «+», metros con tres cifras enteras y tres decimales si no es entero, con un espacio a cada lado.</summary>
        public static string Pk(double pk)
        {
            double v = Math.Round(Math.Abs(pk) * 1000.0) / 1000.0;
            double km = Math.Floor(v / 1000.0 + 1e-12);
            double m = Math.Round((v - km * 1000.0) * 1000.0) / 1000.0;
            string s = m.ToString("0.000", Inv);
            int dot = s.IndexOf('.');
            string ip = s.Substring(0, dot).PadLeft(3, '0');
            string fp = s.Substring(dot + 1);
            bool whole = fp == "000";
            return " " + (pk < 0 ? "-" : "") + km.ToString("0", Inv) + "+" + ip + (whole ? "" : "." + fp) + " ";
        }

        /// <summary>Número con hasta tres decimales sin ceros finales («40», «97.727»).</summary>
        public static string Trim3(double v)
        {
            string s = Math.Round(v, 3).ToString("0.000", Inv).TrimEnd('0').TrimEnd('.');
            return s == "-0" ? "0" : s;
        }

        /// <summary>Texto del elemento que empieza o acaba en un nodo: «RECTA», «R=97.727» o «A=42.574».</summary>
        public static string Element(AxisElement e)
        {
            if (e.Kind == AxisKind.Line) return "RECTA";
            if (e.Kind == AxisKind.Arc) return "R=" + Trim3(Math.Abs(e.Radius));
            return "A=" + e.ClothoidA.ToString("0.000", Inv);
        }
    }

    /// <summary>
    /// Acotación de un eje como la de el programa de referencia (spec 061, RF-2; §77.1): marcas cortas, largas y singulares con sus textos, tangentes de los PI,
    /// PKs específicos y nombre del eje. Devuelve líneas y textos neutros que el CAD dibuja.
    /// </summary>
    public static class AxisDimensioning
    {
        const double Eps = 1e-6;

        sealed class Node { public double X, Y, Pk, Az; public AxisElement Prev, Next; }

        public static DimResult Build(PlanAxis axis, AxisDimOptions o)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            var res = new DimResult();
            double k = o.Scale / 1000.0;
            var els = axis.Elements;
            var nodes = Nodes(axis);

            // PK largos (múltiplos del intervalo largo que no son nodos) y cortos (que no son largos ni nodos)
            var longPks = new List<double>(); var longSet = new List<double>();
            double pk0 = axis.StartPk, pk1 = axis.EndPk;
            if (o.Long.Interval > 0)
                for (double p = Math.Ceiling(pk0 / o.Long.Interval - Eps) * o.Long.Interval; p <= pk1 + Eps; p += o.Long.Interval)
                    if (!IsNode(nodes, p)) longPks.Add(p);
            if (o.Short.Interval > 0)
                for (double p = Math.Ceiling(pk0 / o.Short.Interval - Eps) * o.Short.Interval; p <= pk1 + Eps; p += o.Short.Interval)
                {
                    if (IsNode(nodes, p) || (o.Long.Interval > 0 && Math.Abs(p / o.Long.Interval - Math.Round(p / o.Long.Interval)) < Eps)) continue;
                    var pt = AxisQuery.PointAt(axis, p);
                    Mark(res, o, o.Short, pt.X, pt.Y, pt.Azimuth, true, k, AxisDimFormat.Pk(p));
                }
            foreach (double p in longPks)
            {
                var pt = AxisQuery.PointAt(axis, p);
                Mark(res, o, o.Long, pt.X, pt.Y, pt.Azimuth, true, k, AxisDimFormat.Pk(p));
                longSet.Add(p);
            }
            if (o.UseSpecific)
                foreach (double p in o.SpecificPks)
                {
                    if (p < pk0 - Eps || p > pk1 + Eps || IsNode(nodes, p) || longSet.Exists(q => Math.Abs(q - p) < Eps)) continue;
                    var pt = AxisQuery.PointAt(axis, p);
                    Mark(res, o, o.Long, pt.X, pt.Y, pt.Azimuth, true, k, AxisDimFormat.Pk(p));
                    longSet.Add(p);
                }

            // puntos singulares
            if (o.SingularOn)
                foreach (var n in nodes)
                {
                    bool right = SingularRight(o, n);
                    Mark(res, o, o.Singular, n.X, n.Y, n.Az, right, k, AxisDimFormat.Pk(n.Pk), true);
                    if (o.Singular.Text == DimTextMode.None) continue;
                    // textos del elemento que acaba (arriba, detrás) y del que empieza (línea base, delante), en medio de la prolongación
                    double th = AxisMath.GonToRad(n.Az);
                    double rx = Math.Cos(th), ry = -Math.Sin(th), fx = Math.Sin(th), fy = Math.Cos(th);
                    double mid = (o.Singular.Length + o.Singular.Prolongation) / 2 * k * (right ? 1 : -1);
                    double h = o.TextHeight;
                    double bx = n.X + rx * mid, by = n.Y + ry * mid;
                    if (n.Prev != null) res.Texts.Add(Txt(AxisDimFormat.Element(n.Prev), bx - fx * h / 2, by - fy * h / 2, o, th, 1, 3));
                    if (n.Next != null) res.Texts.Add(Txt(AxisDimFormat.Element(n.Next), bx + fx * h / 2, by + fy * h / 2, o, th, 1, 0));
                }

            // tangentes de los PI
            if (o.Intersections)
                foreach (var u in AxisUnits.Of(axis))
                {
                    if (double.IsNaN(u.PiX)) continue;
                    res.Lines.Add(new DimLine { X1 = u.StartX, Y1 = u.StartY, X2 = u.PiX, Y2 = u.PiY, Layer = o.Layer, LineType = o.IntersectionLineType });
                    res.Lines.Add(new DimLine { X1 = u.PiX, Y1 = u.PiY, X2 = u.EndX, Y2 = u.EndY, Layer = o.Layer, LineType = o.IntersectionLineType });
                }

            // nombre del eje
            if (o.AxisName && !string.IsNullOrEmpty(axis.Name))
                res.Texts.Add(new DimText { Text = axis.Name, Layer = o.NameLayer, X = nodes[0].X + o.TextHeight / 2, Y = nodes[0].Y + o.TextHeight / 2, Height = o.TextHeight, Rotation = 0, HAlign = 0, VAlign = 0 });
            return res;
        }

        static List<Node> Nodes(PlanAxis axis)
        {
            var res = new List<Node>();
            var els = axis.Elements;
            for (int i = 0; i <= els.Count; i++)
            {
                var n = new Node();
                if (i < els.Count) { n.X = els[i].X; n.Y = els[i].Y; n.Pk = els[i].Pk; n.Next = els[i]; }
                else { els[i - 1].EndPoint(out n.X, out n.Y); n.Pk = els[i - 1].EndPk; }
                if (i > 0) n.Prev = els[i - 1];
                if (n.Prev != null && n.Next != null) n.Az = AxisMath.NormGon(n.Prev.EndAzimuth + AxisMath.DiffGon(n.Next.Azimuth, n.Prev.EndAzimuth) / 2);
                else n.Az = n.Prev != null ? n.Prev.EndAzimuth : n.Next.Azimuth;
                res.Add(n);
            }
            return res;
        }

        static bool IsNode(List<Node> nodes, double pk)
        {
            foreach (var n in nodes) if (Math.Abs(n.Pk - pk) < Eps) return true;
            return false;
        }

        /// <summary>Lado de la prolongación en un nodo: según el sentido de giro de la curva (Interior/Exterior) y, si no hay curva, por el lado del texto.</summary>
        static bool SingularRight(AxisDimOptions o, Node n)
        {
            int turn = 0;
            if (n.Prev != null && n.Prev.Kind != AxisKind.Line) turn = Math.Sign(n.Prev.Radius);
            else if (n.Next != null && n.Next.Kind != AxisKind.Line) turn = Math.Sign(n.Next.Radius);
            if (turn != 0 && o.CurveSide != DimCurveSide.Ignore)
            {
                bool interiorRight = turn > 0;
                return o.CurveSide == DimCurveSide.Interior ? interiorRight : !interiorRight;
            }
            return o.Singular.Text != DimTextMode.Left;
        }

        /// <summary>Marca centrada en el eje y perpendicular, de izquierda a derecha, con su prolongación al lado del texto y el PK al extremo.</summary>
        static void Mark(DimResult res, AxisDimOptions o, DimMarkOptions m, double x, double y, double azGon, bool right, double k, string pkText, bool singular = false)
        {
            double th = AxisMath.GonToRad(azGon);
            double rx = Math.Cos(th), ry = -Math.Sin(th);
            double len = m.Length * k, prol = m.Prolongation * k;
            if (!singular) right = m.Text != DimTextMode.Left;
            double a = right ? -len / 2 : -(len / 2 + prol);      // extremo izquierdo (posición sobre la normal derecha)
            double b = right ? len / 2 + prol : len / 2;           // extremo derecho
            res.Lines.Add(new DimLine { X1 = x + rx * a, Y1 = y + ry * a, X2 = x + rx * b, Y2 = y + ry * b, Layer = o.Layer });
            if (m.Text == DimTextMode.None) return;
            // el texto va al extremo lejano; a la derecha se alinea a la izquierda del texto y a la izquierda, a la derecha
            double far = right ? b : a;
            res.Texts.Add(Txt(pkText, x + rx * far, y + ry * far, o, th, right ? 0 : 2, 2));
        }

        static DimText Txt(string text, double x, double y, AxisDimOptions o, double th, int h, int v)
        {
            double rot = 2 * Math.PI - th;
            if (o.InvertVertically)
            {
                rot += Math.PI;
                if (h == 0) h = 2; else if (h == 2) h = 0;
                if (v == 3) v = 0; else if (v == 0) v = 3;
            }
            return new DimText { Text = text, Layer = o.Layer, X = x, Y = y, Height = o.TextHeight, Rotation = rot, HAlign = h, VAlign = v };
        }
    }
}
