using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Fichero de sección tipo <c>.ITSEC</c> (spec 032a, RF-1 y RF-2): texto «clave=valor» con los mismos textos que la 007
    /// (<see cref="SectionText"/>), de modo que el segmento puede tener una sección propia.
    /// </summary>
    public static class SectionFile
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.######", Inv); }

        public static string ToText(TypicalSection s)
        {
            var sb = new StringBuilder();
            sb.Append("# Seccion tipo de IM-Terra\r\n");
            sb.Append("izquierda=").Append(SectionText.FormatVectors(s.Left)).Append("\r\n");
            sb.Append("derecha=").Append(SectionText.FormatVectors(s.Right)).Append("\r\n");
            sb.Append("firme=").Append(F(s.FirmThickness)).Append("\r\n");
            sb.Append("subrasante=").Append(F(s.SubgradePercent)).Append("\r\n");
            sb.Append("talud_firme=").Append(F(s.FirmRatio)).Append("\r\n");
            sb.Append("desmonte=").Append(SectionText.FormatSlopes(s.Cut)).Append("\r\n");
            sb.Append("terraplen=").Append(SectionText.FormatSlopes(s.Fill)).Append("\r\n");
            sb.Append("distancia_maxima=").Append(F(s.MaxDistance)).Append("\r\n");
            if (s.SlopeSides != SlopeSide.Both) sb.Append("taludes_lado=").Append(s.SlopeSides == SlopeSide.Left ? "izquierda" : "derecha").Append("\r\n"); // spec 032d: opcional
            // Opcionales de la spec 038: cuneta por lado, geología, tierra vegetal y muro
            if (s.DitchLeft.Count > 0) sb.Append("cuneta_izquierda=").Append(FormatDitch(s.DitchLeft)).Append("\r\n");
            if (s.DitchRight.Count > 0) sb.Append("cuneta_derecha=").Append(FormatDitch(s.DitchRight)).Append("\r\n");
            if (s.EarthThickness > 0 || s.TransitThickness > 0) sb.Append("geologia=tierra:").Append(F(s.EarthThickness)).Append(";transito:").Append(F(s.TransitThickness)).Append("\r\n");
            if (s.TopsoilThickness > 0) sb.Append("tierra_vegetal=").Append(F(s.TopsoilThickness)).Append("\r\n");
            if (s.WallLeft > 0) sb.Append("muro_izquierda=").Append(F(s.WallLeft)).Append("\r\n");
            if (s.WallRight > 0) sb.Append("muro_derecha=").Append(F(s.WallRight)).Append("\r\n");
            // Bloque opcional de capas de firme (spec 032b1): un campo por vector (separados por «|»), cada capa «nombre,material,espesor» separada por «;»
            if (s.Left.Any(v => v.Layers.Count > 0)) sb.Append("capas_izquierda=").Append(FormatLayers(s.Left)).Append("\r\n");
            if (s.Right.Any(v => v.Layers.Count > 0)) sb.Append("capas_derecha=").Append(FormatLayers(s.Right)).Append("\r\n");
            // Bloque opcional de unidades de obra de las capas (spec 032c): misma estructura que las capas, con la asignación de cada capa (vacía si no tiene)
            if (HasAssignments(s.Left)) sb.Append("uo_izquierda=").Append(FormatAssignments(s.Left)).Append("\r\n");
            if (HasAssignments(s.Right)) sb.Append("uo_derecha=").Append(FormatAssignments(s.Right)).Append("\r\n");
            return sb.ToString();
        }

        static string FormatDitch(IList<DitchPoint> ditch) { return string.Join(";", ditch.Select(p => F(p.Dx) + ":" + F(p.Dz))); }

        static double Number(string text, string key)
        {
            double v;
            if (!double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v) || double.IsNaN(v) || double.IsInfinity(v)) throw new FormatException("Valor no válido en «" + key + "».");
            return v;
        }

        static void ParseDitch(string text, List<DitchPoint> ditch, string key)
        {
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = item.Split(':');
                if (f.Length != 2) throw new FormatException("Vértice de cuneta no válido en «" + key + "»: «" + item.Trim() + "» (se esperaba «dx:dz»).");
                ditch.Add(new DitchPoint(Number(f[0], key), Number(f[1], key)));
            }
        }

        static double NonNegative(string text, string key)
        {
            double v = Number(text, key);
            if (v < 0) throw new FormatException("«" + key + "» no puede ser negativo.");
            return v;
        }

        static string FormatLayers(IList<PlatformVector> vectors)
        {
            return string.Join("|", vectors.Select(v => string.Join(";", v.Layers.Select(l => l.Name + "," + l.Material + "," + F(l.Thickness)))));
        }

        static bool HasAssignments(IList<PlatformVector> vectors)
        {
            return vectors.Any(v => v.Layers.Any(l => l.Assignment != null && !l.Assignment.IsEmpty));
        }

        static string FormatAssignments(IList<PlatformVector> vectors)
        {
            return string.Join("|", vectors.Select(v => string.Join(";", v.Layers.Select(l => l.Assignment == null || l.Assignment.IsEmpty ? "" : l.Assignment.ToText()))));
        }

        /// <summary>Interpreta las unidades de obra de las capas de un lado (un campo por vector y una asignación por capa, separadas por «;»).</summary>
        static void ParseAssignments(string text, IList<PlatformVector> vectors, string key)
        {
            string[] perVector = text.Split('|');
            if (perVector.Length != vectors.Count) throw new FormatException("«" + key + "» tiene " + perVector.Length + " vectores y la sección " + vectors.Count + ".");
            for (int i = 0; i < vectors.Count; i++)
            {
                var layers = vectors[i].Layers;
                if (layers.Count == 0) { if (perVector[i].Trim().Length > 0) throw new FormatException("«" + key + "» da unidades de obra al vector " + (i + 1) + ", que no tiene capas."); continue; }
                string[] perLayer = perVector[i].Split(';');
                if (perLayer.Length != layers.Count) throw new FormatException("«" + key + "» tiene " + perLayer.Length + " capas en el vector " + (i + 1) + " y la sección " + layers.Count + ".");
                for (int k = 0; k < layers.Count; k++) layers[k].Assignment = WorkUnitAssignment.Parse(perLayer[k]);
            }
        }

        /// <summary>Interpreta el texto de capas de un lado (un campo por vector) y lo deja en los vectores; un campo vacío = sin capas.</summary>
        static void ParseLayers(string text, IList<PlatformVector> vectors, string key)
        {
            string[] perVector = text.Split('|');
            if (perVector.Length != vectors.Count) throw new FormatException("«" + key + "» tiene " + perVector.Length + " vectores y la sección " + vectors.Count + ".");
            for (int i = 0; i < vectors.Count; i++)
            {
                if (perVector[i].Trim().Length == 0) continue;
                foreach (string layer in perVector[i].Split(';'))
                {
                    string[] f = layer.Split(',');
                    double th;
                    if (f.Length != 3 || !double.TryParse(f[2].Trim().Replace(',', '.'), NumberStyles.Float, Inv, out th) || double.IsNaN(th) || double.IsInfinity(th))
                        throw new FormatException("Capa no válida en «" + key + "»: «" + layer.Trim() + "» (se esperaba «nombre,material,espesor»).");
                    vectors[i].Layers.Add(new PavementLayer(f[0].Trim(), f[1].Trim(), th));
                }
            }
        }

        /// <summary>Interpreta el texto de un .ITSEC.</summary>
        /// <exception cref="FormatException">Línea o valor no válido (con el número de línea).</exception>
        public static TypicalSection Parse(string text)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int ln = 0;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                ln++;
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) throw new FormatException("Línea " + ln + " no válida en la sección tipo: «" + line + "».");
                d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            Func<string, string> get = k => { string v; if (!d.TryGetValue(k, out v)) throw new FormatException("Falta «" + k + "» en la sección tipo."); return v; };
            Func<string, double> num = k =>
            {
                double v;
                if (!double.TryParse(get(k).Replace(',', '.'), NumberStyles.Float, Inv, out v) || double.IsNaN(v) || double.IsInfinity(v))
                    throw new FormatException("Valor no válido en «" + k + "».");
                return v;
            };
            var sec = SectionText.Build(get("izquierda"), get("derecha"), num("firme"), num("subrasante"), num("talud_firme"), get("desmonte"), get("terraplen"), num("distancia_maxima"));
            string sideText;
            if (d.TryGetValue("taludes_lado", out sideText))
            {
                string st = sideText.Trim().ToLowerInvariant();
                if (st == "izquierda") sec.SlopeSides = SlopeSide.Left; else if (st == "derecha") sec.SlopeSides = SlopeSide.Right; else if (st == "ambos") sec.SlopeSides = SlopeSide.Both; else throw new FormatException("«taludes_lado» debe ser «izquierda», «derecha» o «ambos».");
            }
            string optional;
            if (d.TryGetValue("cuneta_izquierda", out optional)) ParseDitch(optional, sec.DitchLeft, "cuneta_izquierda");
            if (d.TryGetValue("cuneta_derecha", out optional)) ParseDitch(optional, sec.DitchRight, "cuneta_derecha");
            if (d.TryGetValue("geologia", out optional))
            {
                foreach (string item in optional.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] f = item.Split(':');
                    if (f.Length != 2) throw new FormatException("Valor no válido en «geologia»: «" + item.Trim() + "» (se esperaba «tierra:e;transito:e»).");
                    string name = f[0].Trim().ToLowerInvariant();
                    if (name == "tierra") sec.EarthThickness = NonNegative(f[1], "geologia");
                    else if (name == "transito") sec.TransitThickness = NonNegative(f[1], "geologia");
                    else throw new FormatException("«geologia» solo admite «tierra» y «transito» (lo que falta es roca).");
                }
            }
            if (d.TryGetValue("tierra_vegetal", out optional)) sec.TopsoilThickness = NonNegative(optional, "tierra_vegetal");
            if (d.TryGetValue("muro_izquierda", out optional)) sec.WallLeft = NonNegative(optional, "muro_izquierda");
            if (d.TryGetValue("muro_derecha", out optional)) sec.WallRight = NonNegative(optional, "muro_derecha");
            foreach (var ditch in new[] { sec.DitchLeft, sec.DitchRight })
                for (int i = 0; i < ditch.Count; i++)
                    if (!(ditch[i].Dx > (i > 0 ? ditch[i - 1].Dx : 0))) throw new FormatException("Los vértices de la cuneta deben alejarse del pie de firme (dx positivo y creciente).");
            string layersL, layersR;
            if (d.TryGetValue("capas_izquierda", out layersL)) ParseLayers(layersL, sec.Left, "capas_izquierda");
            if (d.TryGetValue("capas_derecha", out layersR)) ParseLayers(layersR, sec.Right, "capas_derecha");
            string uoL, uoR;
            if (d.TryGetValue("uo_izquierda", out uoL)) ParseAssignments(uoL, sec.Left, "uo_izquierda");
            if (d.TryGetValue("uo_derecha", out uoR)) ParseAssignments(uoR, sec.Right, "uo_derecha");
            if (layersL != null || layersR != null)
                try { PavementCheck.Validate(sec); } catch (ArgumentException ex) { throw new FormatException(ex.Message); }
            return sec;
        }

        public static TypicalSection Read(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8)); }
        public static void Write(string path, TypicalSection s) { File.WriteAllText(path, ToText(s), new UTF8Encoding(false)); }
    }
}
