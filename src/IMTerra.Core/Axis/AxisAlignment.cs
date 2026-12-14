using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Tipo de alineación del eje: códigos 10, 30 y 20 del bloque del .EJE de el programa de referencia (spec 006d) y los demás tipos del editor de el programa de referencia (spec 058,
    /// §74): 11, 21, 31, 40-43 y 50. Unknown conserva una línea de otro código sin interpretar. Los valores numéricos se guardan en los datos del
    /// eje: no se reordena.
    /// </summary>
    public enum AlignmentKind { Fixed, Rotating, Mobile, Unknown, Fixed3P, MobileSpecial, RetroRotating, CoupledP1, CoupledP2, RetroCoupledP1, RetroCoupledP2, Link }

    /// <summary>
    /// Alineación tipada de un eje. Fija 2P1R (código 10): <c>X1 Y1 X2 Y2 Radio A1 A2 Retranqueo</c>; giratoria (30): <c>X Y Radio A1 A2 Distancia</c>
    /// con el punto de paso en (X1, Y1); móvil (20): <c>Radio A1 A2</c>. Spec 058: fija 3P (11) con el tercer punto en (X3, Y3); móvil especial (21) y
    /// retrogiratoria (31) como la móvil y la giratoria; acopladas (40-43) con Longitud, Long.(Acoplado) y un indicador; enlace (50) con Longitud.
    /// Un valor vacío (el centinela de el programa de referencia) es NaN.
    /// </summary>
    public sealed class AxisAlignment
    {
        public AlignmentKind Kind;
        public double X1, Y1, X2, Y2;
        /// <summary>Radio con signo (positivo = derechas); 0 = recta (solo fijas).</summary>
        public double Radius;
        public double A1, A2;
        /// <summary>Retranqueo de una fija o distancia al punto de paso de una giratoria.</summary>
        public double Offset;
        /// <summary>Tercer punto de la fija 3P (spec 058).</summary>
        public double X3, Y3;
        /// <summary>Longitud de las acopladas y del enlace, y longitud de la acoplada (Long.(Acoplado)) (spec 058).</summary>
        public double Length, CoupledLength;
        /// <summary>Último campo de las acopladas («00» en el programa de referencia), sin interpretar.</summary>
        public string Flag = "00";
        /// <summary>Línea original del bloque si se leyó de un fichero ("" si no).</summary>
        public string RawLine = "";

        public AxisAlignment Clone() { return (AxisAlignment)MemberwiseClone(); }

        /// <summary>Alineación nueva del tipo dado, como la crea el editor de el programa de referencia: puntos y radio vacíos, A1, A2 y el resto a 0.</summary>
        public static AxisAlignment New(AlignmentKind kind)
        {
            return new AxisAlignment { Kind = kind, X1 = double.NaN, Y1 = double.NaN, X2 = double.NaN, Y2 = double.NaN, X3 = double.NaN, Y3 = double.NaN, Radius = double.NaN };
        }
    }

    /// <summary>Códigos, nombres y campos de los tipos de alineación de el programa de referencia (spec 058, §74; nombres de <c>alin.msg</c> grupo 25).</summary>
    public static class AlignmentCodes
    {
        /// <summary>Valor vacío de el programa de referencia en el .ALN y en el bloque del .EJE.</summary>
        public const string Sentinel = "-9876543210.123457";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Los tipos en el orden del desplegable de el programa de referencia.</summary>
        public static readonly AlignmentKind[] Kinds = { AlignmentKind.Fixed, AlignmentKind.Fixed3P, AlignmentKind.Mobile, AlignmentKind.MobileSpecial, AlignmentKind.Rotating,
            AlignmentKind.RetroRotating, AlignmentKind.CoupledP1, AlignmentKind.CoupledP2, AlignmentKind.RetroCoupledP1, AlignmentKind.RetroCoupledP2, AlignmentKind.Link };

        public static int Code(AlignmentKind k)
        {
            switch (k)
            {
                case AlignmentKind.Fixed: return 10;
                case AlignmentKind.Fixed3P: return 11;
                case AlignmentKind.Mobile: return 20;
                case AlignmentKind.MobileSpecial: return 21;
                case AlignmentKind.Rotating: return 30;
                case AlignmentKind.RetroRotating: return 31;
                case AlignmentKind.CoupledP1: return 40;
                case AlignmentKind.CoupledP2: return 41;
                case AlignmentKind.RetroCoupledP1: return 42;
                case AlignmentKind.RetroCoupledP2: return 43;
                case AlignmentKind.Link: return 50;
                default: return -1;
            }
        }

        public static AlignmentKind KindOf(int code)
        {
            foreach (var k in Kinds) if (Code(k) == code) return k;
            return AlignmentKind.Unknown;
        }

        /// <summary>Nombre del tipo en el programa de referencia [MSG 25].</summary>
        public static string Name(AlignmentKind k)
        {
            switch (k)
            {
                case AlignmentKind.Fixed: return "Fija 2P1R (dos puntos un radio)";
                case AlignmentKind.Fixed3P: return "Fija 3P (tres puntos)";
                case AlignmentKind.Mobile: return "Móvil";
                case AlignmentKind.MobileSpecial: return "Móvil Especial";
                case AlignmentKind.Rotating: return "Giratoria";
                case AlignmentKind.RetroRotating: return "Retrogiratoria";
                case AlignmentKind.CoupledP1: return "Acoplada a P1";
                case AlignmentKind.CoupledP2: return "Acoplada a P2";
                case AlignmentKind.RetroCoupledP1: return "Retroacoplada a P1";
                case AlignmentKind.RetroCoupledP2: return "Retroacoplada a P2";
                case AlignmentKind.Link: return "Enlace";
                default: return "Desconocida";
            }
        }

        /// <summary>true para los tipos que IM-Terra calcula: los 11 de el programa de referencia (spec 059; la 058 solo calculaba fija, fija 3P, móvil y giratoria).</summary>
        public static bool Supported(AlignmentKind k)
        {
            return k != AlignmentKind.Unknown;
        }

        public static bool IsMobile(AlignmentKind k) { return k == AlignmentKind.Mobile || k == AlignmentKind.MobileSpecial; }

        public static bool IsCoupled(AlignmentKind k)
        {
            return k == AlignmentKind.CoupledP1 || k == AlignmentKind.CoupledP2 || k == AlignmentKind.RetroCoupledP1 || k == AlignmentKind.RetroCoupledP2;
        }

        /// <summary>Columnas que usa cada tipo en el editor: P1, P2, Retranqueo, Longitud y Long.(Acoplado).</summary>
        public static void Columns(AlignmentKind k, out bool p1, out bool p2, out bool offset, out bool length, out bool coupled)
        {
            p1 = k == AlignmentKind.Fixed || k == AlignmentKind.Fixed3P || k == AlignmentKind.Rotating || k == AlignmentKind.RetroRotating;
            p2 = k == AlignmentKind.Fixed || k == AlignmentKind.Fixed3P;
            offset = p1;
            length = IsCoupled(k) || k == AlignmentKind.Link;
            coupled = IsCoupled(k);
        }

        /// <summary>Valores de la alineación en el orden del fichero (sin el código ni el indicador de las acopladas).</summary>
        static double[] Values(AxisAlignment a)
        {
            switch (a.Kind)
            {
                case AlignmentKind.Fixed: return new[] { a.X1, a.Y1, a.X2, a.Y2, a.Radius, a.A1, a.A2, a.Offset };
                case AlignmentKind.Fixed3P: return new[] { a.X1, a.Y1, a.X2, a.Y2, a.Radius, a.A1, a.A2, a.Offset, a.X3, a.Y3 };
                case AlignmentKind.Mobile:
                case AlignmentKind.MobileSpecial: return new[] { a.Radius, a.A1, a.A2 };
                case AlignmentKind.Rotating:
                case AlignmentKind.RetroRotating: return new[] { a.X1, a.Y1, a.Radius, a.A1, a.A2, a.Offset };
                case AlignmentKind.Link: return new[] { a.Radius, a.A1, a.A2, a.Length };
                default:
                    if (IsCoupled(a.Kind)) return new[] { a.Radius, a.A1, a.A2, a.Length, a.CoupledLength };
                    return null;
            }
        }

        static string Num(double v) { return double.IsNaN(v) ? Sentinel : RoadText.FormatFixed(v, 0, 6); }

        /// <summary>Línea del bloque de alineaciones (código y campos separados por tabuladores, 6 decimales, centinela para lo vacío).</summary>
        public static string FormatLine(AxisAlignment a)
        {
            var v = Values(a);
            if (v == null) return a.RawLine ?? "";
            var sb = new StringBuilder();
            sb.Append(Code(a.Kind).ToString(Inv));
            foreach (double x in v) sb.Append('\t').Append(Num(x));
            if (IsCoupled(a.Kind)) sb.Append('\t').Append(string.IsNullOrEmpty(a.Flag) ? "00" : a.Flag);
            return sb.ToString();
        }

        static double Parse(string t)
        {
            t = t.Trim();
            if (t == Sentinel || t.StartsWith("-9876543210.12", StringComparison.Ordinal)) return double.NaN;
            double v;
            if (!double.TryParse(t, NumberStyles.Float, Inv, out v)) throw new FormatException("valor no numérico «" + t + "»");
            return v;
        }

        /// <summary>Alineación de una línea del bloque (cualquier código; una línea que no se entiende queda como Unknown con su texto).</summary>
        public static AxisAlignment ParseLine(string line)
        {
            var raw = line ?? "";
            var t = raw.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int code;
            var unknown = new AxisAlignment { Kind = AlignmentKind.Unknown, RawLine = raw };
            if (t.Length == 0 || !int.TryParse(t[0], NumberStyles.Integer, Inv, out code)) return unknown;
            var k = KindOf(code);
            if (k == AlignmentKind.Unknown) return unknown;
            var a = new AxisAlignment { Kind = k, RawLine = raw };
            int need = Values(a).Length + (IsCoupled(k) ? 1 : 0);
            if (t.Length - 1 < need) return unknown;
            try
            {
                var v = new double[t.Length - 1];
                int n = Values(a).Length;
                for (int i = 0; i < n; i++) v[i] = Parse(t[i + 1]);
                switch (k)
                {
                    case AlignmentKind.Fixed:
                    case AlignmentKind.Fixed3P:
                        a.X1 = v[0]; a.Y1 = v[1]; a.X2 = v[2]; a.Y2 = v[3]; a.Radius = v[4]; a.A1 = v[5]; a.A2 = v[6]; a.Offset = v[7];
                        if (k == AlignmentKind.Fixed3P) { a.X3 = v[8]; a.Y3 = v[9]; }
                        break;
                    case AlignmentKind.Mobile:
                    case AlignmentKind.MobileSpecial:
                        a.Radius = v[0]; a.A1 = v[1]; a.A2 = v[2]; break;
                    case AlignmentKind.Rotating:
                    case AlignmentKind.RetroRotating:
                        a.X1 = v[0]; a.Y1 = v[1]; a.Radius = v[2]; a.A1 = v[3]; a.A2 = v[4]; a.Offset = v[5]; break;
                    case AlignmentKind.Link:
                        a.Radius = v[0]; a.A1 = v[1]; a.A2 = v[2]; a.Length = v[3]; break;
                    default:
                        a.Radius = v[0]; a.A1 = v[1]; a.A2 = v[2]; a.Length = v[3]; a.CoupledLength = v[4]; a.Flag = t[6]; break;
                }
                return a;
            }
            catch (FormatException) { return unknown; }
        }
    }

    /// <summary>Conversión de las alineaciones a y desde las líneas del bloque del .EJE (tabuladores y 6 decimales; spec 006d y 058).</summary>
    public static class AlignmentLines
    {
        /// <summary>
        /// Alineaciones del bloque de un .EJE: fijas (10), giratorias (30) y móviles (20) del lector del .EJE; las demás líneas se interpretan con
        /// <see cref="AlignmentCodes.ParseLine"/> (spec 058) y, si no se entienden, se conservan como <see cref="AlignmentKind.Unknown"/> con su texto.
        /// </summary>
        public static List<AxisAlignment> Parse(IList<EjeAlignment> lines)
        {
            var res = new List<AxisAlignment>();
            foreach (var l in lines)
            {
                var f = l as EjeFixedAlignment; var r = l as EjeRotatingAlignment; var m = l as EjeMovableAlignment;
                if (f != null) res.Add(new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = f.X1, Y1 = f.Y1, X2 = f.X2, Y2 = f.Y2, Radius = f.Radius, A1 = f.A1, A2 = f.A2, Offset = f.Offset, RawLine = l.RawLine ?? "" });
                else if (r != null) res.Add(new AxisAlignment { Kind = AlignmentKind.Rotating, X1 = r.X, Y1 = r.Y, Radius = r.Radius, A1 = r.A1, A2 = r.A2, Offset = r.Distance, RawLine = l.RawLine ?? "" });
                else if (m != null) res.Add(new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = m.Radius, A1 = m.A1, A2 = m.A2, RawLine = l.RawLine ?? "" });
                else res.Add(AlignmentCodes.ParseLine(l.RawLine ?? ""));
            }
            return res;
        }

        static bool AllFinite(params double[] v) { foreach (var x in v) if (double.IsNaN(x) || double.IsInfinity(x)) return false; return true; }

        /// <summary>Líneas del bloque para escribir en un .EJE: las fijas, giratorias y móviles completas, tipadas; las demás, como texto de su línea.</summary>
        public static List<EjeAlignment> ToLines(IList<AxisAlignment> alignments)
        {
            var res = new List<EjeAlignment>();
            foreach (var a in alignments)
            {
                switch (a.Kind)
                {
                    case AlignmentKind.Fixed when AllFinite(a.X1, a.Y1, a.X2, a.Y2, a.Radius, a.A1, a.A2, a.Offset):
                        res.Add(new EjeFixedAlignment { X1 = a.X1, Y1 = a.Y1, X2 = a.X2, Y2 = a.Y2, Radius = a.Radius, A1 = a.A1, A2 = a.A2, Offset = a.Offset }); break;
                    case AlignmentKind.Rotating when AllFinite(a.X1, a.Y1, a.Radius, a.A1, a.A2, a.Offset):
                        res.Add(new EjeRotatingAlignment { X = a.X1, Y = a.Y1, Radius = a.Radius, A1 = a.A1, A2 = a.A2, Distance = a.Offset }); break;
                    case AlignmentKind.Mobile when AllFinite(a.Radius, a.A1, a.A2):
                        res.Add(new EjeMovableAlignment { Radius = a.Radius, A1 = a.A1, A2 = a.A2 }); break;
                    case AlignmentKind.Unknown:
                        res.Add(new EjeAlignment { RawLine = a.RawLine }); break;
                    default:
                        res.Add(new EjeAlignment { Code = AlignmentCodes.Code(a.Kind), RawLine = AlignmentCodes.FormatLine(a) }); break;
                }
            }
            return res;
        }
    }

    /// <summary>Fichero .ALN de el programa de referencia (spec 058, §74): solo el bloque de alineaciones, una línea por alineación, CRLF.</summary>
    public static class AlnFile
    {
        public static List<AxisAlignment> Parse(string text)
        {
            var res = new List<AxisAlignment>();
            foreach (var line in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                if (line.Trim().Length == 0) continue;
                res.Add(AlignmentCodes.ParseLine(line.TrimEnd('\r')));
            }
            return res;
        }

        public static string ToText(IList<AxisAlignment> alignments)
        {
            var sb = new StringBuilder();
            foreach (var a in alignments) sb.Append(AlignmentCodes.FormatLine(a)).Append("\r\n");
            return sb.ToString();
        }

        public static List<AxisAlignment> Read(string path) { return Parse(RoadText.ReadAllText(path)); }

        public static void Write(string path, IList<AxisAlignment> alignments) { RoadText.WriteAllText(path, ToText(alignments)); }
    }
}
