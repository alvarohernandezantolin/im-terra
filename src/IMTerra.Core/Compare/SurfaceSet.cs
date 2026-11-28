using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>De dónde sale una superficie del trabajo.</summary>
    public enum SurfaceOrigin { Current, File, Drawing }

    /// <summary>Qué papel tiene una superficie en la comparación (spec 042, RF-1).</summary>
    public enum SurfaceFunction { Original, Current, Project, Other }

    /// <summary>Superficie del trabajo: nombre único (también nombre de capa), origen, ruta, función, color AutoCAD y visibilidad.</summary>
    public sealed class WorkSurface
    {
        public string Name = "";
        public SurfaceOrigin Origin = SurfaceOrigin.File;
        public string Path = "";
        public SurfaceFunction Function = SurfaceFunction.Other;
        /// <summary>Color AutoCAD (1 a 255; no 0, 7 ni 256).</summary>
        public int Color = 3;
        public bool Visible = true;

        public WorkSurface Clone() { return (WorkSurface)MemberwiseClone(); }
    }

    /// <summary>
    /// Lista ordenada y sin límite de superficies del trabajo (spec 042, RF-1, D-1): cada una con su nombre y su color; la primera visible es la de referencia.
    /// Se guarda como texto en el dibujo.
    /// </summary>
    public sealed class SurfaceSet
    {
        public const string Header = "ITSUPCONJUNTO 1";
        public const int MaxName = 60;
        static readonly char[] BadChars = "<>/\\\":;?*|=`,".ToCharArray();
        // 3 y 13 son los de el programa de referencia; el resto, colores bien distintos del CAD
        static readonly int[] Palette = { 3, 13, 5, 2, 6, 4, 1, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200, 210, 220, 230, 240 };

        public readonly List<WorkSurface> Items = new List<WorkSurface>();

        /// <summary>Mensaje del primer defecto del nombre o null si es válido (no vacío, sin tabuladores ni signos de capa, único).</summary>
        public static string ValidateName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "El nombre de la superficie no puede estar vacío.";
            if (name.Length > MaxName) return "El nombre de la superficie tiene más de " + MaxName + " caracteres.";
            if (name.IndexOfAny(BadChars) >= 0 || name.Any(c => c < ' ')) return "El nombre «" + name + "» lleva signos que no se admiten en una capa.";
            return null;
        }

        public WorkSurface Find(string name)
        {
            return Items.FirstOrDefault(s => string.Equals(s.Name, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public void Add(WorkSurface s)
        {
            if (s == null) throw new ArgumentNullException("s");
            string err = ValidateName(s.Name);
            if (err != null) throw new ArgumentException(err);
            s.Name = s.Name.Trim();
            if (Find(s.Name) != null) throw new ArgumentException("Ya hay una superficie llamada «" + s.Name + "».");
            Items.Add(s);
        }

        public bool Remove(string name)
        {
            var s = Find(name);
            return s != null && Items.Remove(s);
        }

        /// <summary>Mueve la superficie de la posición <paramref name="index"/> arriba (−1) o abajo (+1); falso si no se puede.</summary>
        public bool Move(int index, int delta)
        {
            int j = index + delta;
            if (index < 0 || index >= Items.Count || j < 0 || j >= Items.Count) return false;
            var t = Items[index]; Items[index] = Items[j]; Items[j] = t;
            return true;
        }

        /// <summary>Primer color de la paleta que ninguna superficie usa (3, 13, y luego la rueda del CAD).</summary>
        public int NextColor()
        {
            foreach (int c in Palette) if (!Items.Any(s => s.Color == c)) return c;
            for (int c = 1; c < 256; c++) if (c != 7 && !Items.Any(s => s.Color == c)) return c;
            return 3;
        }

        /// <summary>Añade un fichero como superficie: nombre del fichero (único: «x», «x 2»…) y el siguiente color.</summary>
        public WorkSurface AddFile(string path)
        {
            string stem = System.IO.Path.GetFileNameWithoutExtension(path ?? "");
            if (string.IsNullOrWhiteSpace(stem)) throw new ArgumentException("Falta el fichero de la superficie.");
            foreach (char c in BadChars) stem = stem.Replace(c, '_');
            string name = stem; int k = 2;
            while (Find(name) != null) name = stem + " " + k++;
            var s = new WorkSurface { Name = name, Origin = SurfaceOrigin.File, Path = path, Color = NextColor() };
            Add(s);
            return s;
        }

        /// <summary>La de referencia: la primera visible; null si no hay.</summary>
        public WorkSurface Reference() { return Items.FirstOrDefault(s => s.Visible); }

        public string ToText()
        {
            var sb = new StringBuilder(Header).Append('\n');
            foreach (var s in Items)
                sb.Append(s.Name).Append('\t').Append(OriginText(s.Origin)).Append('\t').Append((s.Path ?? "").Replace('\t', ' ')).Append('\t').Append(FunctionText(s.Function)).Append('\t')
                  .Append(s.Color.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(s.Visible ? "1" : "0").Append('\n');
            return sb.ToString();
        }

        /// <summary>Lee un conjunto; las líneas ilegibles y los nombres repetidos se omiten con aviso y la función o el color desconocidos se sustituyen por «otra» y un color libre.</summary>
        public static SurfaceSet Parse(string text, List<string> warnings)
        {
            var set = new SurfaceSet();
            if (string.IsNullOrEmpty(text)) return set;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Trim().Length == 0 || line == Header) continue;
                var f = line.Split('\t');
                if (f.Length < 6) { Warn(warnings, "Línea ilegible en el conjunto de superficies: «" + line + "»."); continue; }
                var s = new WorkSurface { Name = f[0].Trim(), Path = f[2] };
                SurfaceFunction fn; int col;
                s.Origin = ParseOrigin(f[1]);
                if (ParseFunction(f[3], out fn)) s.Function = fn;
                else { s.Function = SurfaceFunction.Other; Warn(warnings, "Función desconocida «" + f[3] + "» en la superficie «" + s.Name + "»: se toma «otra»."); }
                s.Visible = f[5].Trim() != "0";
                bool okColor = int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out col) && col > 0 && col < 256 && col != 7;
                s.Color = okColor ? col : set.NextColor();
                if (!okColor) Warn(warnings, "Color no válido «" + f[4] + "» en la superficie «" + s.Name + "»: se asigna uno libre.");
                string err = ValidateName(s.Name);
                if (err != null) { Warn(warnings, err); continue; }
                if (set.Find(s.Name) != null) { Warn(warnings, "La superficie «" + s.Name + "» está repetida: se omite la segunda."); continue; }
                set.Items.Add(s);
            }
            return set;
        }

        static string OriginText(SurfaceOrigin o) { return o == SurfaceOrigin.Current ? "Actual" : o == SurfaceOrigin.Drawing ? "Dibujo" : "Fichero"; }
        static SurfaceOrigin ParseOrigin(string t)
        {
            t = (t ?? "").Trim();
            if (string.Equals(t, "Actual", StringComparison.OrdinalIgnoreCase)) return SurfaceOrigin.Current;
            if (string.Equals(t, "Dibujo", StringComparison.OrdinalIgnoreCase)) return SurfaceOrigin.Drawing;
            return SurfaceOrigin.File;
        }
        static string FunctionText(SurfaceFunction f) { return f == SurfaceFunction.Original ? "Original" : f == SurfaceFunction.Current ? "Actual" : f == SurfaceFunction.Project ? "Proyecto" : "Otra"; }
        static bool ParseFunction(string t, out SurfaceFunction f)
        {
            t = (t ?? "").Trim();
            foreach (SurfaceFunction x in Enum.GetValues(typeof(SurfaceFunction)))
                if (string.Equals(FunctionText(x), t, StringComparison.OrdinalIgnoreCase)) { f = x; return true; }
            f = SurfaceFunction.Other; return false;
        }

        static void Warn(List<string> w, string m) { if (w != null) w.Add(m); }
    }
}
