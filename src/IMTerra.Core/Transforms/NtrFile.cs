using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Fichero <c>.NTR</c> de transformación (spec 024, RF-5): ASCII con secciones entre corchetes, la estructura del manual de el programa de referencia para el Helmert 3D
    /// ([Type], [Parameters], [Inverse Parameters], [MSE], [Inverse MSE], [Standard Deviation], [Max X/Y/Z Residual], [Control Points]) extendida a todos los métodos.
    /// Ángulos en radianes. Los de IM-Terra no están contrastados con los de el programa de referencia (D-A).
    /// </summary>
    public static class NtrFile
    {
        static string N(double v) { return double.IsNaN(v) ? "-" : v.ToString("R", CultureInfo.InvariantCulture); }
        static string YesNo(bool b) { return b ? "Yes" : "No"; }

        public static string ToText(LocalTransform t)
        {
            var sb = new StringBuilder();
            var names = LocalTransform.ParameterNames(t.Method);
            sb.AppendLine("[Type]");
            sb.AppendLine(LocalTransform.TypeText(t.Method));
            sb.AppendLine("[Parameters]");
            for (int i = 0; i < names.Length; i++) sb.AppendLine(names[i] + " " + N(t.P[i]));
            LocalTransform inv = null;
            try { inv = t.Pairs.Count > 0 ? t.Inverse() : InverseNoPairs(t); } catch (InvalidOperationException) { }
            sb.AppendLine("[Inverse Parameters]");
            if (inv != null) for (int i = 0; i < names.Length; i++) sb.AppendLine(names[i] + " " + N(inv.P[i]));
            sb.AppendLine("[MSE]");
            sb.AppendLine("3D " + N(t.Mse3D) + " H " + N(t.MseH) + " V " + N(t.MseV));
            sb.AppendLine("[Inverse MSE]");
            if (inv != null) sb.AppendLine("3D " + N(inv.Mse3D) + " H " + N(inv.MseH) + " V " + N(inv.MseV));
            sb.AppendLine("[Standard Deviation]");
            for (int i = 0; i < LocalTransform.FreeCount(t.Method); i++) sb.AppendLine(names[i] + " " + N(t.StdDev[i]));
            sb.AppendLine("[Max X Residual]");
            sb.AppendLine(N(t.MaxResX) + " (Control Point " + t.MaxResXName + ")");
            sb.AppendLine("[Max Y Residual]");
            sb.AppendLine(N(t.MaxResY) + " (Control Point " + t.MaxResYName + ")");
            sb.AppendLine("[Max Z Residual]");
            sb.AppendLine(N(t.MaxResZ) + " (Control Point " + t.MaxResZName + ")");
            sb.AppendLine("[Control Points]");
            sb.AppendLine(t.Pairs.Count.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Point Used HControl VControl XSource YSource ZSource XTarget YTarget ZTarget XRes YRes ZRes");
            foreach (var p in t.Pairs)
                sb.AppendLine(string.Join(" ", Clean(p.Name), YesNo(p.Used), YesNo(p.Control != ControlUse.Vertical), YesNo(p.Control != ControlUse.Horizontal),
                    N(p.Source.X), N(p.Source.Y), N(p.Source.Z), N(p.Target.X), N(p.Target.Y), N(p.Target.Z), N(p.ResX), N(p.ResY), N(p.ResZ)));
            return sb.ToString();
        }

        static LocalTransform InverseNoPairs(LocalTransform t) { return t.Inverse(); }

        static string Clean(string name) { return string.IsNullOrWhiteSpace(name) ? "_" : name.Trim().Replace(' ', '_'); }

        public static void Write(string path, LocalTransform t)
        {
            File.WriteAllText(path, ToText(t), new UTF8Encoding(false));
        }

        /// <summary>Lee un <c>.NTR</c>. Lanza <see cref="FormatException"/> con un mensaje en castellano si no es válido.</summary>
        public static LocalTransform Read(string path)
        {
            if (!File.Exists(path)) throw new FormatException("No se encuentra el fichero de transformación: " + path);
            return Parse(File.ReadAllLines(path, Encoding.UTF8));
        }

        public static LocalTransform Parse(IEnumerable<string> lines)
        {
            var sections = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            List<string> cur = null;
            foreach (var raw in lines)
            {
                string l = raw.Trim();
                if (l.Length == 0) continue;
                if (l.StartsWith("[") && l.EndsWith("]")) { cur = new List<string>(); sections[l.Substring(1, l.Length - 2).Trim()] = cur; continue; }
                if (cur != null) cur.Add(l);
            }
            if (!sections.TryGetValue("Type", out var typeLines) || typeLines.Count == 0 || !sections.ContainsKey("Parameters"))
                throw new FormatException("El fichero no es una transformación válida (*.NTR): faltan las secciones [Type] y [Parameters].");
            TransformMethod? method = null;
            foreach (TransformMethod m in Enum.GetValues(typeof(TransformMethod)))
                if (string.Equals(LocalTransform.TypeText(m), typeLines[0].Trim(), StringComparison.OrdinalIgnoreCase)) method = m;
            if (method == null) throw new FormatException("Tipo de transformación no reconocido: «" + typeLines[0].Trim() + "».");
            var t = new LocalTransform(method.Value);
            var names = LocalTransform.ParameterNames(t.Method);
            foreach (var l in sections["Parameters"])
            {
                var f = l.Split(new[] { ' ', '\t', '=' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 2) continue;
                int idx = Array.FindIndex(names, n => string.Equals(n, f[0], StringComparison.OrdinalIgnoreCase));
                if (idx < 0) continue;
                if (!double.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) throw new FormatException("Valor no válido en el parámetro " + f[0] + ".");
                t.P[idx] = v;
            }
            if (t.Method == TransformMethod.Helmert2D || t.Method == TransformMethod.Helmert3D || t.Method >= TransformMethod.Helmert2DVertical)
            {
                double s = t.Method == TransformMethod.Helmert3D ? t.P[6] : t.P[2];
                if (s == 0) throw new FormatException("El valor de la escala es 0.");
            }
            if (sections.TryGetValue("Control Points", out var cp))
            {
                var pairs = new List<ControlPair>();
                foreach (var l in cp.Skip(1))
                {
                    if (l.StartsWith("Point", StringComparison.OrdinalIgnoreCase)) continue;
                    var f = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length < 10) continue;
                    double D(int i) { return f[i] == "-" || !double.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? double.NaN : v; }
                    bool hc = f[2].StartsWith("Y", StringComparison.OrdinalIgnoreCase), vc = f[3].StartsWith("Y", StringComparison.OrdinalIgnoreCase);
                    pairs.Add(new ControlPair(f[0], new XYZ(D(4), D(5), D(6)), new XYZ(D(7), D(8), D(9)),
                        hc && vc ? ControlUse.Full : (hc ? ControlUse.Horizontal : ControlUse.Vertical), f[1].StartsWith("Y", StringComparison.OrdinalIgnoreCase)));
                }
                if (pairs.Count > 0) t.Evaluate(pairs);
            }
            return t;
        }
    }
}
