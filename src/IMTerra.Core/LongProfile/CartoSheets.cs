using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Formato de papel de <c>HOJAS.DAT</c> de el programa de referencia: nombre, ancho y alto y los cuatro márgenes, en mm (spec 064d, RF-1).</summary>
    public sealed class PaperFormat
    {
        public string Name = "";
        public double Width, Height, Left, Right, Top, Bottom;

        public override string ToString() { return Name; }
    }

    /// <summary>Formatos de papel de los perfiles (<c>Config\&lt;idioma&gt;\perfiles\HOJAS.DAT</c> de el programa de referencia): una línea por formato,
    /// «nombre ancho alto margen1 margen2 margen3 margen4» (spec 064d, RF-1).</summary>
    public static class PaperFormats
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Los cinco formatos de <c>HOJAS.DAT</c> de el programa de referencia, para cuando no hay fichero.</summary>
        public static List<PaperFormat> Defaults
        {
            get
            {
                return Parse("DIN-A0 1188.000 840.000 80.000 80.000 60.000 40.000\nDIN-A1 840.000 594.000 60.000 60.000 40.000 40.000\n" +
                             "DIN-A2 594.000 420.000 65.000 55.000 40.000 40.000\nDIN-A3 420.000 297.000 60.000 40.000 40.000 30.000\n" +
                             "USER 840.000 594.000 50.000 50.000 50.000 50.000\n");
            }
        }

        public static List<PaperFormat> Parse(string text)
        {
            var res = new List<PaperFormat>();
            int n = 0;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                n++;
                string line = raw.Trim();
                if (line.Length == 0) continue;
                var t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length < 7) throw new FormatException("HOJAS.DAT, línea " + n + ": hacen falta nombre, ancho, alto y cuatro márgenes.");
                var v = new double[6];
                for (int i = 0; i < 6; i++)
                    if (!double.TryParse(t[i + 1], NumberStyles.Float, Inv, out v[i])) throw new FormatException("HOJAS.DAT, línea " + n + ": «" + t[i + 1] + "» no es un número.");
                res.Add(new PaperFormat { Name = t[0], Width = v[0], Height = v[1], Left = v[2], Right = v[3], Top = v[4], Bottom = v[5] });
            }
            return res;
        }

        public static List<PaperFormat> Read(string path) { return Parse(File.ReadAllText(path)); }

        public static PaperFormat ByName(IEnumerable<PaperFormat> formats, string name)
        {
            return formats.FirstOrDefault(f => string.Equals(f.Name, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>El <c>HOJAS.DAT</c> de la primera instalación de el programa de referencia que lo tenga (o null).</summary>
        public static string Find(IEnumerable<string> configRoots, IEnumerable<string> languages)
        {
            foreach (string root in configRoots ?? new string[0])
                foreach (string lang in languages ?? new string[0])
                {
                    string p = Path.Combine(root, lang, "perfiles", "HOJAS.DAT");
                    if (File.Exists(p)) return p;
                }
            return null;
        }

        /// <summary>Los formatos del <c>HOJAS.DAT</c> de el programa de referencia, o los de por defecto si no hay o no se lee.</summary>
        public static List<PaperFormat> Load(IEnumerable<string> configRoots, IEnumerable<string> languages)
        {
            try
            {
                string p = Find(configRoots, languages);
                if (p != null) { var f = Read(p); if (f.Count > 0) return f; }
            }
            catch (Exception ex) when (ex is IOException || ex is FormatException || ex is UnauthorizedAccessException) { }
            return Defaults;
        }
    }

    /// <summary>Una hoja de cartografía sobre la planta del eje: PK que abarca y las 4 esquinas del marco (inicio derecha, fin derecha, fin izquierda, inicio izquierda).</summary>
    public sealed class CartoSheet
    {
        public int Index;
        public double PkStart, PkEnd;
        public double[][] Corners = new double[4][];
    }

    /// <summary>Hojas de Cartografía (spec 064d, RF-2 y RF-3): los marcos de las hojas de papel del perfil sobre la planta del eje, como
    /// «Dibujar Hojas de Cartografía» de el programa de referencia (§87).</summary>
    public static class CartoSheets
    {
        /// <summary>Ancho de los títulos de la guitarra en el papel (mm) que el programa de referencia descuenta de la longitud de perfil por hoja (D-26).</summary>
        public const double DefaultTitles = 100;

        /// <summary>Metros de perfil por hoja: (ancho − margen izquierdo − margen derecho − títulos) × escala / 1000. DIN-A3 a 1:500 → 110 m, como el programa de referencia.</summary>
        public static double LengthPerSheet(PaperFormat f, double hScale, double titles = DefaultTitles)
        {
            if (f == null) throw new ArgumentNullException(nameof(f));
            return (f.Width - f.Left - f.Right - titles) * hScale / 1000.0;
        }

        /// <summary>Ocupación por defecto (mm): la mitad de la altura del papel, como el programa de referencia.</summary>
        public static double Occupation(PaperFormat f) { return f.Height / 2; }

        static double[] At(PlanAxis axis, double pk)
        {
            var p = AxisQuery.PointAt(axis, pk);
            return new[] { p.X, p.Y };
        }

        /// <summary>
        /// Marcos de las hojas entre <paramref name="pk0"/> y <paramref name="pk1"/>: la hoja i lleva la línea del eje que va del punto del PK pk0 + i·L al del
        /// PK pk0 + (i+1)·L (el extremo del eje si ese PK se sale); el marco empieza <paramref name="before"/> m antes del primero, mide L + antes + después
        /// y su ancho es la ocupación (mm) a la escala horizontal, centrado en esa línea. Así salen los marcos de el programa de referencia (§87).
        /// </summary>
        public static List<CartoSheet> Build(PlanAxis axis, double pk0, double pk1, double length, double before, double after, double occupationMm, double hScale)
        {
            if (axis == null) throw new ArgumentNullException(nameof(axis));
            if (!(length > 0)) throw new ArgumentException("La longitud de perfil por hoja debe ser positiva.");
            if (!(occupationMm > 0) || !(hScale > 0)) throw new ArgumentException("La ocupación y la escala deben ser positivas.");
            if (before < 0 || after < 0) throw new ArgumentException("Los solapes no pueden ser negativos.");
            if (!(pk1 > pk0)) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            int n = Math.Max(1, (int)Math.Ceiling((pk1 - pk0) / length - 1e-9));
            double half = occupationMm * hScale / 1000.0 / 2;
            var res = new List<CartoSheet>();
            for (int i = 0; i < n; i++)
            {
                double a = pk0 + i * length, b = pk0 + (i + 1) * length;
                // Fuera del eje, el programa de referencia toma su extremo (no prolonga la tangente): la última hoja sigue la cuerda hasta el final del eje (§87)
                var pa = At(axis, Math.Max(a, axis.StartPk)); var pb = At(axis, Math.Min(b, axis.EndPk));
                double dx = pb[0] - pa[0], dy = pb[1] - pa[1], d = Math.Sqrt(dx * dx + dy * dy);
                if (d < 1e-9) throw new InvalidOperationException("El eje no avanza en la hoja " + (i + 1) + ".");
                double ux = dx / d, uy = dy / d, nx = -uy, ny = ux;
                double sx = pa[0] - before * ux, sy = pa[1] - before * uy;
                double len = length + before + after;
                double ex = sx + len * ux, ey = sy + len * uy;
                res.Add(new CartoSheet
                {
                    Index = i,
                    PkStart = a - before,
                    PkEnd = b + after,
                    Corners = new[]
                    {
                        new[] { sx - nx * half, sy - ny * half }, new[] { ex - nx * half, ey - ny * half },
                        new[] { ex + nx * half, ey + ny * half }, new[] { sx + nx * half, sy + ny * half }
                    }
                });
            }
            return res;
        }
    }
}
