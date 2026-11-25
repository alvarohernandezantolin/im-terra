using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Cabecera de los <c>.TRA</c> (spec 034a, RF-2 y RF-3).</summary>
    public static class CrossHeader
    {
        /// <summary>Cabecera de una línea (<c>*&lt;eje&gt;</c>), como los .TRA de varias superficies (§41.1).</summary>
        public static void SetSingle(TraDocument doc, string axisName)
        {
            if (string.IsNullOrWhiteSpace(axisName)) throw new ArgumentException("Falta el nombre del eje.");
            doc.HeaderLines.Clear();
            doc.HeaderLines.Add("*" + axisName.Trim());
        }

        /// <summary>Cabecera de una superficie (§7): la ruta del eje y, si se da, la de la superficie (espacios como «|»).</summary>
        public static void SetStandard(TraDocument doc, string axisPath, string surfacePath)
        {
            doc.HeaderLines.Clear();
            if (!string.IsNullOrWhiteSpace(axisPath)) doc.SetEjePath(axisPath);
            if (!string.IsNullOrWhiteSpace(surfacePath)) doc.SetSurfacePath(surfacePath);
        }
    }

    /// <summary>Fin de los cortes de un corte al borde de la superficie guardado en el <c>.tgn</c>: 0 Cortar, 1 Repetir, 2 Interpolar.</summary>
    public sealed class CrossTgn
    {
        public string TraPath, AxisPath, SurfacePath;
        public double PkStart, PkEnd, Left = 30, Right = 30;
        public CrossEnds Ends;
        public bool Singular = true, Distances = true;
        public double Interval = 2, CurveInterval = 2;
        /// <summary>Último valor (siempre 1 en los ficheros observados; significado desconocido).</summary>
        public int Flag = 1;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.000", Inv); }

        /// <summary>
        /// Texto del <c>.tgn</c> que escribe el programa de referencia junto a cada <c>.TRA</c> (spec 034a, RF-2; §43): tres rutas, <c>PKi⇥PKf⇥izq⇥der⇥extremos</c>,
        /// <c>1⇥1⇥intervalo⇥intervaloCurvas</c> (casillas y valores), <c>1</c> y una línea vacía; CRLF.
        /// </summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append(TraPath).Append("\r\n").Append(AxisPath).Append("\r\n").Append(SurfacePath).Append("\r\n");
            sb.Append(F(PkStart)).Append('\t').Append(F(PkEnd)).Append('\t').Append(F(Left)).Append('\t').Append(F(Right)).Append('\t').Append((int)Ends).Append("\r\n");
            sb.Append(Singular ? 1 : 0).Append('\t').Append(Distances ? 1 : 0).Append('\t').Append(F(Interval)).Append('\t').Append(F(CurveInterval)).Append("\r\n");
            sb.Append(Flag).Append("\r\n\r\n");
            return sb.ToString();
        }

        /// <exception cref="FormatException">El fichero no tiene la estructura observada.</exception>
        public static CrossTgn Parse(string text)
        {
            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            if (lines.Length < 6) throw new FormatException("El fichero .tgn debe tener al menos 6 líneas.");
            var t = new CrossTgn { TraPath = lines[0], AxisPath = lines[1], SurfacePath = lines[2] };
            var a = lines[3].Split('\t');
            var b = lines[4].Split('\t');
            if (a.Length != 5 || b.Length != 4) throw new FormatException("Líneas de parámetros del .tgn no válidas.");
            double v;
            Func<string, double> num = s =>
            {
                if (!double.TryParse(s, NumberStyles.Float, Inv, out v)) throw new FormatException("Valor no válido en el .tgn: «" + s + "».");
                return v;
            };
            t.PkStart = num(a[0]); t.PkEnd = num(a[1]); t.Left = num(a[2]); t.Right = num(a[3]);
            int e = (int)num(a[4]);
            if (e < 0 || e > 2) throw new FormatException("Modo de extremos no válido en el .tgn: " + e + ".");
            t.Ends = (CrossEnds)e;
            t.Singular = num(b[0]) != 0; t.Distances = num(b[1]) != 0; t.Interval = num(b[2]); t.CurveInterval = num(b[3]);
            t.Flag = (int)num(lines[5]);
            return t;
        }
    }

    /// <summary>Resultado de generar los transversales de una superficie o de un eje en una operación múltiple.</summary>
    public sealed class CrossMultiItem
    {
        public string FileName;
        public TraDocument Doc;
        public string Warning;
    }

    /// <summary>Varias superficies o varios ejes → un <c>.TRA</c> por elemento (spec 034a, RF-3 y RF-4).</summary>
    public static class CrossMulti
    {
        /// <summary>Nombre <c>&lt;superficie&gt;_&lt;eje&gt;.TRA</c> (§41.1); la superficie sin extensión ni carpeta.</summary>
        public static string FileName(string surfaceName, string axisName)
        {
            string s = Path.GetFileNameWithoutExtension(surfaceName ?? "");
            if (string.IsNullOrWhiteSpace(s)) throw new ArgumentException("Falta el nombre de la superficie.");
            if (string.IsNullOrWhiteSpace(axisName)) throw new ArgumentException("Falta el nombre del eje.");
            return s + "_" + axisName.Trim() + ".TRA";
        }

        /// <summary>Nombre del <c>.TRA</c> de cada eje de «Obtener de Varios Ejes»: el nombre base y el del eje como sufijo [REF §3.3].</summary>
        public static string FileNameForAxis(string baseName, string axisName)
        {
            string b = Path.GetFileNameWithoutExtension(baseName ?? "");
            if (string.IsNullOrWhiteSpace(b)) throw new ArgumentException("Falta el nombre base del fichero.");
            if (string.IsNullOrWhiteSpace(axisName)) throw new ArgumentException("Falta el nombre del eje.");
            return b + "_" + axisName.Trim() + ".TRA";
        }

        /// <summary>
        /// Un <c>.TRA</c> por superficie con el mismo muestreo y cabecera de una línea. Si dos superficies dan el mismo nombre de fichero
        /// (el programa de referencia sobrescribe sin avisar, §41.1) la segunda lleva un aviso en <see cref="CrossMultiItem.Warning"/> y un sufijo numérico.
        /// </summary>
        public static List<CrossMultiItem> BySurfaces(PlanAxis axis, IList<ISurface> surfaces, CrossGenOptions o)
        {
            if (surfaces == null || surfaces.Count == 0) throw new ArgumentException("Indique al menos una superficie.");
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var res = new List<CrossMultiItem>();
            foreach (var s in surfaces)
            {
                string name = FileName(string.IsNullOrWhiteSpace(s.SourcePath) ? s.Name : s.SourcePath, axis.Name);
                string warn = null;
                if (!used.Add(name))
                {
                    string stem = Path.GetFileNameWithoutExtension(name); int k = 2;
                    string alt;
                    do { alt = stem + "_" + k++ + ".TRA"; } while (!used.Add(alt));
                    warn = "Dos superficies dan el mismo nombre de fichero (" + name + "): la segunda se guarda como " + alt + " para no sobrescribir la primera.";
                    name = alt;
                }
                var doc = CrossGenerate.Generate(axis, s, o);
                CrossHeader.SetSingle(doc, axis.Name);
                res.Add(new CrossMultiItem { FileName = name, Doc = doc, Warning = warn });
            }
            return res;
        }

        /// <summary>Un <c>.TRA</c> por eje con el mismo muestreo y la misma superficie [REF §3.3].</summary>
        public static List<CrossMultiItem> ByAxes(IList<PlanAxis> axes, ISurface surface, string baseName, CrossGenOptions o)
        {
            if (axes == null || axes.Count == 0) throw new ArgumentException("Indique al menos un eje.");
            var res = new List<CrossMultiItem>();
            foreach (var ax in axes)
            {
                var doc = CrossGenerate.Generate(ax, surface, o);
                CrossHeader.SetSingle(doc, ax.Name);
                res.Add(new CrossMultiItem { FileName = FileNameForAxis(baseName, ax.Name), Doc = doc });
            }
            return res;
        }
    }
}
