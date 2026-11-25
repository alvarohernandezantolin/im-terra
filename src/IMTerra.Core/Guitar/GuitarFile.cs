using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Fichero de guitarra propio <c>.ITGTR</c> (texto UTF-8) y lectura de solo lectura del <c>.GTR</c> binario de el programa de referencia (spec 035, RF-2, RF-3).
    /// Del <c>.GTR</c> solo se recupera lo que es legible: tipo, orden, 2.º terreno o rasante, alto de fila, escalas y nombre [BINARIO, formato_GTR.md].
    /// </summary>
    public static class GuitarFile
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string Header = "ITGTR 1";

        // ---- .ITGTR ----

        public static string Write(GuitarDefinition g)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header);
            sb.AppendLine("name=" + g.Name);
            if (!string.IsNullOrEmpty(g.Legacy)) sb.AppendLine("legacy=" + g.Legacy);
            sb.AppendLine("scales=" + g.HScale.ToString("R", Inv) + ";" + g.VScale.ToString("R", Inv) + ";" + g.CurvatureScale.ToString("R", Inv));
            sb.AppendLine("options=" + B(g.SingularPoints) + ";" + B(g.VerticalCurves) + ";" + B(g.SpecifiedDistances) + ";" + B(g.GradeExtremes) + ";" + B(g.Sawtooth) + ";" + B(g.Frame));
            foreach (var e in g.Elements)
                sb.AppendLine("element=" + e.Type + "\t" + B(e.Second) + "\t" + e.RowHeight.ToString("R", Inv) + "\t" + e.Decimals.ToString(Inv) + "\t" + B(e.Enabled)
                    + "\t" + e.Color.ToString(Inv) + "\t" + Clean(e.Title) + "\t" + Clean(e.Text) + "\t" + Clean(e.SourceName));
            return sb.ToString();
        }

        public static void Save(string path, GuitarDefinition g) { File.WriteAllText(path, Write(g), new UTF8Encoding(false)); }

        public static GuitarDefinition Load(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8)); }

        public static GuitarDefinition Parse(string text)
        {
            var lines = (text ?? "").Replace("\r", "").Split('\n');
            if (lines.Length == 0 || lines[0].Trim() != Header) throw new FormatException("No es un fichero de guitarra ITGTR (falta la cabecera «" + Header + "»).");
            var g = new GuitarDefinition();
            for (int i = 1; i < lines.Length; i++)
            {
                string l = lines[i];
                if (l.Trim().Length == 0) continue;
                int eq = l.IndexOf('=');
                if (eq < 0) throw new FormatException("Línea " + (i + 1) + " sin «=».");
                string key = l.Substring(0, eq), val = l.Substring(eq + 1);
                try
                {
                    switch (key)
                    {
                        case "name": g.Name = val; break;
                        case "legacy": g.Legacy = val.Trim(); break;
                        case "scales": { var p = val.Split(';'); g.HScale = D(p[0]); g.VScale = D(p[1]); g.CurvatureScale = D(p[2]); break; }
                        case "options": { var p = val.Split(';'); g.SingularPoints = P(p[0]); g.VerticalCurves = P(p[1]); g.SpecifiedDistances = P(p[2]); g.GradeExtremes = P(p[3]); g.Sawtooth = P(p[4]); g.Frame = P(p[5]); break; }
                        case "element":
                            {
                                var p = val.Split('\t');
                                var e = new GuitarElement();
                                e.Type = (GuitarElementType)Enum.Parse(typeof(GuitarElementType), p[0]);
                                e.Second = P(p[1]); e.RowHeight = D(p[2]); e.Decimals = int.Parse(p[3], Inv); e.Enabled = P(p[4]); e.Color = int.Parse(p[5], Inv);
                                e.Title = p[6]; e.Text = p.Length > 7 ? p[7] : ""; e.SourceName = p.Length > 8 ? p[8] : "";
                                g.Elements.Add(e);
                                break;
                            }
                        default: break;   // claves desconocidas de versiones futuras: se ignoran
                    }
                }
                catch (FormatException) { throw new FormatException("Línea " + (i + 1) + " (" + key + ") con un valor no válido."); }
                catch (ArgumentException) { throw new FormatException("Línea " + (i + 1) + " (" + key + ") con un tipo de elemento desconocido."); }
                catch (IndexOutOfRangeException) { throw new FormatException("Línea " + (i + 1) + " (" + key + ") incompleta."); }
            }
            return g;
        }

        static string B(bool b) { return b ? "1" : "0"; }
        static bool P(string s) { return s.Trim() == "1"; }
        static double D(string s) { return double.Parse(s, Inv); }
        static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        /// <summary>
        /// Resuelve la guitarra elegida en un cuadro de opciones: vacío o las guitarras propias (heredadas) = <c>null</c> (el dibujo de siempre); el nombre de una plantilla;
        /// o la ruta de un <c>.ITGTR</c> o de un <c>.GTR</c> de el programa de referencia. Lanza <see cref="ArgumentException"/> si no se encuentra o no se puede leer.
        /// </summary>
        public static GuitarDefinition Resolve(string spec)
        {
            spec = (spec ?? "").Trim();
            if (spec.Length == 0) return null;
            var t = GuitarDefinition.Template(spec);
            if (t != null) return string.IsNullOrEmpty(t.Legacy) ? t : null;
            if (!File.Exists(spec)) throw new ArgumentException("No se encuentra la guitarra «" + spec + "» (ni como plantilla ni como fichero .ITGTR o .GTR).");
            try
            {
                string ext = Path.GetExtension(spec).ToLowerInvariant();
                var g = ext == ".gtr" ? ImportGtr(spec).Guitar : Load(spec);
                return string.IsNullOrEmpty(g.Legacy) ? g : null;
            }
            catch (FormatException ex) { throw new ArgumentException("La guitarra «" + spec + "» no se puede leer: " + ex.Message); }
        }

        // ---- .GTR de el programa de referencia (solo lectura) ----

        const int GtrHeader = 640, GtrElement = 1096;

        /// <summary>Resultado de importar un <c>.GTR</c>: la guitarra y los avisos (elementos no soportados, valores por defecto).</summary>
        public sealed class GtrResult
        {
            public GuitarDefinition Guitar;
            public List<string> Warnings = new List<string>();
        }

        public static GtrResult ImportGtr(string path)
        {
            return ImportGtr(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));
        }

        /// <summary>Lee un <c>.GTR</c>. Lanza <see cref="FormatException"/> si el tamaño o el número de elementos no cuadran; nunca otra excepción con datos arbitrarios.</summary>
        public static GtrResult ImportGtr(byte[] d, string name)
        {
            if (d == null || d.Length < GtrHeader + GtrElement) throw new FormatException("El fichero no tiene el tamaño de una guitarra de el programa de referencia.");
            int n = BitConverter.ToInt32(d, 636);
            if (n < 1 || n > 64 || d.Length != GtrHeader + (long)GtrElement * n)
                throw new FormatException("El tamaño del fichero (" + d.Length + " bytes) no corresponde a una guitarra de el programa de referencia con " + n + " elementos.");
            var res = new GtrResult { Guitar = new GuitarDefinition { Name = string.IsNullOrEmpty(name) ? "Guitarra" : name } };
            var g = res.Guitar;
            double h = Dbl(d, 300), v = Dbl(d, 308), c = Dbl(d, 316);
            if (h > 0) g.HScale = h;
            if (v > 0) g.VScale = v;
            if (c > 0) g.CurvatureScale = c;
            for (int i = 0; i < n; i++)
            {
                int o = GtrHeader + i * GtrElement;
                int code = BitConverter.ToInt32(d, o);
                string src = SourceName(d, o);
                var type = GuitarDefinition.TypeOfGtrCode(code);
                GuitarElement e;
                if (type == GuitarElementType.Unsupported)
                {
                    e = new GuitarElement { Type = type, Title = src.Length > 0 ? src : "Elemento " + code, Enabled = false, SourceName = src };
                    res.Warnings.Add("Elemento «" + e.Title + "» (tipo " + code + ") no soportado: se conserva desactivado.");
                }
                else
                {
                    bool second = (type == GuitarElementType.Grade && BitConverter.ToInt32(d, o + 280) != 0) || (type == GuitarElementType.Terrain && BitConverter.ToInt32(d, o + 284) != 0);
                    e = GuitarDefinition.NewElement(type, second);
                    // El 8,0 (3,0 en pendientes) del desplazamiento 4 es la mitad del alto dibujado (16 y 6 en el programa de referencia) [APP §46]
                    double rh = Dbl(d, o + 4);
                    if (rh >= 0.5 && rh <= 100) e.RowHeight = rh * 2;
                    e.SourceName = src;
                }
                g.Elements.Add(e);
            }
            res.Warnings.Add("Decimales, colores y textos no se leen del .GTR: se usan los valores por defecto.");
            return res;
        }

        static double Dbl(byte[] d, int o)
        {
            double x = BitConverter.ToDouble(d, o);
            return double.IsNaN(x) || double.IsInfinity(x) ? 0 : x;
        }

        /// <summary>Nombre del elemento: cadena ASCII desde el desplazamiento 12 (el «@» que se ve antes es parte del <c>double</c> 8,0 del 4).</summary>
        static string SourceName(byte[] d, int o)
        {
            var sb = new StringBuilder();
            for (int i = o + 12; i < o + 260 && d[i] >= 32 && d[i] < 127; i++) sb.Append((char)d[i]);
            return sb.ToString();
        }
    }
}
