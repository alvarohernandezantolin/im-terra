using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>Formatos de eje de otros programas que convierte <i>Convertir Ejes</i> (spec 062c, D-2: los seis de salida de el programa de referencia, §80.2).</summary>
    public enum AxisFormat { LandXml, ClipPlt, Inroads, Topograph, Triton, Ferrovial }

    /// <summary>Nombre, extensión y filtro de cada formato.</summary>
    public static class AxisFormats
    {
        public static readonly AxisFormat[] All = { AxisFormat.LandXml, AxisFormat.ClipPlt, AxisFormat.Inroads, AxisFormat.Topograph, AxisFormat.Triton, AxisFormat.Ferrovial };

        /// <summary>Nombre de la lista de el programa de referencia (§80.2).</summary>
        public static string Name(AxisFormat f)
        {
            switch (f)
            {
                case AxisFormat.LandXml: return "LandXML";
                case AxisFormat.ClipPlt: return "Clip (PLT)";
                case AxisFormat.Inroads: return "Inroads";
                case AxisFormat.Topograph: return "Topograph";
                case AxisFormat.Triton: return "Tritón/FastSurvey/SurvCE";
                default: return "Ferrovial";
            }
        }

        /// <summary>Extensión con punto, la que pone el programa de referencia (§80.2).</summary>
        public static string Extension(AxisFormat f)
        {
            switch (f)
            {
                case AxisFormat.LandXml: return ".xml";
                case AxisFormat.ClipPlt: return ".asc";
                case AxisFormat.Inroads: return ".asc";
                case AxisFormat.Topograph: return ".TGH";
                case AxisFormat.Triton: return ".CL";
                default: return ".ODB";
            }
        }

        /// <summary>Filtro del selector de ficheros.</summary>
        public static string Filter(AxisFormat f)
        {
            string ext = Extension(f);
            return Name(f) + " (*" + ext + ")|*" + ext + "|Todos (*.*)|*.*";
        }
    }

    /// <summary>
    /// Conversión de ejes entre el .EJE de el programa de referencia y los seis formatos de <see cref="AxisFormat"/> (spec 062c, RF-1 a RF-4). Todo pasa por la lista de
    /// nodos del .EJE (<see cref="EjeDocument"/>): los escritores la leen y los lectores la devuelven sin cabecera (la pone quien llama, D-6) ni bloque
    /// de alineaciones (ningún otro formato lo guarda).
    /// </summary>
    public static class AxisConverter
    {
        /// <summary>Texto del eje en el formato. <paramref name="path"/> es el fichero de destino: da el nombre del eje (P-6) y la cabecera de Inroads.</summary>
        public static string ToText(EjeDocument doc, AxisFormat f, string path)
        {
            if (doc == null || doc.Elements.Count < 2) throw new ArgumentException("el eje necesita al menos dos nodos");
            string name = Path.GetFileNameWithoutExtension(path ?? "") ?? "";
            if (name.Length == 0) name = "Eje";
            switch (f)
            {
                case AxisFormat.LandXml: return LandXmlAxis.ToText(doc, name, DateTime.Now);
                case AxisFormat.ClipPlt: return ClipPltAxis.ToText(doc, name);
                case AxisFormat.Inroads: return InroadsAxis.ToText(doc, path ?? name);
                case AxisFormat.Topograph: return TopographAxis.ToText(doc);
                case AxisFormat.Triton: return TritonAxis.ToText(doc);
                default: return FerrovialAxis.ToText(doc);
            }
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe uno existente salvo que se pida). LandXML en UTF-8 sin BOM; los demás, un byte por carácter.</summary>
        public static void Write(EjeDocument doc, AxisFormat f, string path, bool overwrite)
        {
            string text = ToText(doc, f, path);
            byte[] bytes = f == AxisFormat.LandXml ? new System.Text.UTF8Encoding(false).GetBytes(text) : RoadText.Latin1.GetBytes(text);
            RoadText.WriteNewBytes(path, bytes, overwrite);
        }

        /// <summary>Lee un fichero del formato como nodos de .EJE (sin cabecera). <paramref name="alignment"/>: índice de la alineación de un LandXML.</summary>
        public static EjeDocument Read(string path, AxisFormat f, int alignment)
        {
            if (f == AxisFormat.LandXml) return LandXmlAxis.Read(path, alignment);
            return Parse(RoadText.ReadAllText(path), f, path, alignment);
        }

        /// <summary>Como <see cref="Read"/> desde el texto.</summary>
        public static EjeDocument Parse(string text, AxisFormat f, string fileName, int alignment)
        {
            EjeDocument doc;
            switch (f)
            {
                case AxisFormat.LandXml: doc = LandXmlAxis.Parse(text, fileName, alignment); break;
                case AxisFormat.ClipPlt: doc = ClipPltAxis.Parse(text, fileName); break;
                case AxisFormat.Inroads: doc = InroadsAxis.Parse(text, fileName); break;
                case AxisFormat.Topograph: doc = TopographAxis.Parse(text, fileName); break;
                case AxisFormat.Triton: doc = TritonAxis.Parse(text, fileName); break;
                default: doc = FerrovialAxis.Parse(text, fileName); break;
            }
            if (doc.Elements.Count < 2) throw new RoadFormatException(fileName, 0, "el fichero no contiene ningún tramo de eje");
            return doc;
        }

        /// <summary>Nombres de las alineaciones de un LandXML, en orden.</summary>
        public static List<string> AlignmentNames(string path) { return LandXmlAxis.AlignmentNames(path); }
    }

    /// <summary>Un tramo del eje entre dos nodos del .EJE, con su elemento geométrico.</summary>
    internal sealed class ConvSegment
    {
        public EjeElement Start, End;
        public AxisElement Element;
        public double Length { get { return End.Pk - Start.Pk; } }
    }

    /// <summary>Utilidades comunes de los formatos.</summary>
    internal static class AxisConvertUtil
    {
        internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Tramos del .EJE (los nodos que no avanzan se saltan, como en <see cref="AxisEje.FromDocument"/>).</summary>
        internal static List<ConvSegment> Segments(EjeDocument doc)
        {
            var axis = AxisEje.FromDocument(doc);
            var res = new List<ConvSegment>(); int k = 0;
            for (int i = 0; i + 1 < doc.Elements.Count; i++)
            {
                var n0 = doc.Elements[i]; var n1 = doc.Elements[i + 1];
                if (n1.Pk - n0.Pk <= 1e-9) continue;
                res.Add(new ConvSegment { Start = n0, End = n1, Element = axis.Elements[k++] });
            }
            return res;
        }

        /// <summary><c>printf("%w.df")</c> con el signo del cero.</summary>
        internal static string F(double v, int decimals, int width = 0) { return RoadText.FormatFixed(v, width, decimals); }

        internal static double Num(string s, string file, int line, string field) { return RoadText.ParseNumber(s.Trim(), file, line, field); }

        /// <summary>Radio con signo del inicio y del final de un elemento (0 = infinito).</summary>
        internal static void EndRadii(AxisElement e, out double r0, out double r1)
        {
            r0 = e.RadiusAt(0); r1 = e.RadiusAt(e.Length);
            if (e.Kind == AxisKind.Arc) { r0 = r1 = e.Radius; }
        }

        /// <summary>Parámetro A de una clotoide de longitud L entre los radios con signo r0 y r1 (0 = infinito): A² = L / |1/r0 − 1/r1|.</summary>
        internal static double ClothoidA(double length, double r0, double r1)
        {
            double k0 = r0 == 0 ? 0 : 1 / r0, k1 = r1 == 0 ? 0 : 1 / r1;
            double dk = Math.Abs(k1 - k0);
            return dk < 1e-15 ? 0 : Math.Sqrt(length / dk);
        }

        /// <summary>Azimut (gon) de un ángulo matemático (radianes desde el Este, antihorario).</summary>
        internal static double MathRadToAzimuth(double rad) { return AxisMath.NormGon(100 - AxisMath.RadToGon(rad)); }

        /// <summary>Ángulo matemático (radianes desde el Este, antihorario, en [0, 2π)) de un azimut en gon.</summary>
        internal static double AzimuthToMathRad(double gon)
        {
            double r = AxisMath.GonToRad(100 - gon);
            r %= 2 * Math.PI; if (r < 0) r += 2 * Math.PI;
            return r;
        }

        /// <summary>Intersección de dos rectas dadas por un punto y un azimut; false si son paralelas.</summary>
        internal static bool Intersect(double x0, double y0, double az0, double x1, double y1, double az1, out double x, out double y)
        {
            double d0x = Math.Sin(AxisMath.GonToRad(az0)), d0y = Math.Cos(AxisMath.GonToRad(az0));
            double d1x = Math.Sin(AxisMath.GonToRad(az1)), d1y = Math.Cos(AxisMath.GonToRad(az1));
            double den = d0x * d1y - d0y * d1x;
            if (Math.Abs(den) < 1e-12) { x = y = double.NaN; return false; }
            double t = ((x1 - x0) * d1y - (y1 - y0) * d1x) / den;
            x = x0 + t * d0x; y = y0 + t * d0y;
            return true;
        }

        internal static double Dist(double x0, double y0, double x1, double y1) { return Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); }

        /// <summary>Líneas no vacías del texto con su número (1…).</summary>
        internal static List<KeyValuePair<int, string>> Lines(string text, string fileName)
        {
            var lines = RoadText.SplitLines(text);
            var res = new List<KeyValuePair<int, string>>();
            for (int i = 0; i < lines.Count; i++) if (lines[i].Trim().Length > 0) res.Add(new KeyValuePair<int, string>(i + 1, lines[i]));
            if (res.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero está vacío");
            return res;
        }

        /// <summary>Nodo final del eje: el final del último elemento con su azimut, sin radio ni parámetro.</summary>
        internal static EjeElement EndNode(double pk, double x, double y, double azimuth) { return new EjeElement { Pk = pk, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuth) }; }
    }
}
