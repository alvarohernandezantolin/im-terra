using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Perfiles dibujados → transversales (spec 034c, RF-6). Dos orígenes: la matriz de <c>ITTRADIBUJAR</c> por su vínculo (inverso exacto del dibujo:
    /// distancia = x − X del eje, cota = cota del eje + (y − Y del eje) / exageración; el código del vértice sale del <c>.TRA</c> original por orden) y
    /// dibujos de otro software por capas (reglas del manual §3.6, sin oráculo de el programa de referencia).
    /// </summary>
    public static class CrossFromDrawing
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// Perfiles de una matriz vinculada. <paramref name="terrain"/>: la polilínea del terreno de cada perfil (por número), con los vértices
        /// que tenga ahora el dibujo (puede estar retocada). <paramref name="original"/>: el <c>.TRA</c> del vínculo (opcional) para recuperar los códigos.
        /// </summary>
        public static TraDocument FromLink(IList<DrawnProfile> profiles, IDictionary<int, IList<XYZ>> terrain, TraDocument original, List<string> warnings)
        {
            if (profiles == null || profiles.Count == 0) throw new ArgumentException("La matriz no tiene perfiles.");
            warnings = warnings ?? new List<string>();
            var doc = new TraDocument();
            if (original != null) doc.HeaderLines.AddRange(original.HeaderLines);
            foreach (var dp in profiles.OrderBy(p => p.Pk))
            {
                IList<XYZ> pl;
                if (!terrain.TryGetValue(dp.Number, out pl) || pl == null || pl.Count == 0) { warnings.Add("El perfil " + dp.Number + " (PK " + dp.Pk.ToString("0.###", Inv) + ") no tiene terreno en el dibujo."); continue; }
                var pts = pl.Select(p => new TraPoint { Offset = dp.OffsetOf(p.X), Elevation = dp.ZOf(p.Y) }).ToList();
                var sorted = pts.Select((t, i) => new { t, i }).OrderBy(x => x.t.Offset).ThenBy(x => x.i).Select(x => x.t).ToList();
                TraProfile orig = original == null ? null : original.Profiles.FirstOrDefault(q => Math.Abs(q.Pk - dp.Pk) < 1e-6);
                if (orig != null)
                {
                    var oPts = orig.Points.OrderBy(t => t.Offset).ToList();
                    // los códigos se recuperan por orden mientras no se hayan añadido ni quitado vértices
                    if (oPts.Count == sorted.Count) for (int i = 0; i < sorted.Count; i++) sorted[i].Layer = oPts[i].Layer;
                    else warnings.Add("El perfil PK " + dp.Pk.ToString("0.###", Inv) + " cambió de número de vértices (" + oPts.Count + " → " + sorted.Count + "): se escriben sin código.");
                }
                var prof = new TraProfile { Pk = dp.Pk };
                prof.Points.AddRange(sorted);
                doc.Profiles.Add(prof);
            }
            if (doc.Profiles.Count == 0) throw new ArgumentException("Ningún perfil de la matriz tiene terreno en el dibujo.");
            return doc;
        }

        /// <summary>Perfiles de otro software por capas: cada polilínea de terreno con su texto de PK, su texto de cota y su línea de eje.</summary>
        public static TraDocument FromLayers(DrawnLayers d, DrawingConvOptions o, List<string> warnings)
        {
            warnings = warnings ?? new List<string>();
            if (d == null || d.Terrain.Count == 0) throw new ArgumentException("No hay polilíneas de terreno en las capas elegidas.");
            if (!(o.VerticalFactor > 0)) throw new ArgumentException("El factor vertical debe ser positivo.");
            var doc = new TraDocument();
            var usedPk = new List<double>();
            foreach (var pl in d.Terrain)
            {
                if (pl == null || pl.Count == 0) continue;
                double minX = pl.Min(p => p.X), maxX = pl.Max(p => p.X), minY = pl.Min(p => p.Y), maxY = pl.Max(p => p.Y);
                double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
                // texto de PK: el más cercano al centro del perfil con el prefijo
                double pk;
                var pkText = Nearest(d.PkTexts, o.PkPrefix, cx, cy, out pk);
                if (pkText == null) { warnings.Add("Perfil en x=" + cx.ToString("0.###", Inv) + ": sin texto de PK (prefijo «" + o.PkPrefix + "»)."); continue; }
                // eje: la línea cuya X cae dentro del perfil y más cercana al centro
                var axis = d.Axes.Where(a => a != null && a.Length >= 2 && a[0].X >= minX - 1e-9 && a[0].X <= maxX + 1e-9).OrderBy(a => Math.Abs(a[0].X - cx)).FirstOrDefault();
                if (axis == null) { warnings.Add("Perfil PK " + pk.ToString("0.###", Inv) + ": sin línea de eje."); continue; }
                double ax = axis[0].X;
                double zref;
                var zText = Nearest(d.ZTexts, o.ZPrefix, cx, cy, out zref);
                if (zText == null) { warnings.Add("Perfil PK " + pk.ToString("0.###", Inv) + ": sin texto de cota (prefijo «" + o.ZPrefix + "»)."); continue; }
                double yRef;
                if (o.ReferenceAtAxis)
                {
                    if (!YAt(pl, ax, out yRef)) { warnings.Add("Perfil PK " + pk.ToString("0.###", Inv) + ": el terreno no cruza el eje."); continue; }
                }
                else yRef = o.FixedY;
                if (usedPk.Any(u => Math.Abs(u - pk) < 1e-6)) { warnings.Add("PK " + pk.ToString("0.###", Inv) + " repetido: se ignora el segundo perfil."); continue; }
                usedPk.Add(pk);
                var prof = new TraProfile { Pk = pk };
                prof.Points.AddRange(pl.Select((p, i) => new { p, i }).OrderBy(x => x.p.X).ThenBy(x => x.i)
                    .Select(x => new TraPoint { Offset = x.p.X - ax, Elevation = zref + (x.p.Y - yRef) / o.VerticalFactor }));
                doc.Profiles.Add(prof);
            }
            if (doc.Profiles.Count == 0) throw new ArgumentException("Ningún perfil tiene PK, eje y cota.");
            doc.Profiles.Sort((a, b) => a.Pk.CompareTo(b.Pk));
            return doc;
        }

        /// <summary>Texto con el prefijo más cercano a un punto; <paramref name="value"/> es el número que sigue al prefijo.</summary>
        static DrawnTextItem Nearest(IEnumerable<DrawnTextItem> texts, string prefix, double x, double y, out double value)
        {
            DrawnTextItem best = null; double bestD = double.MaxValue; value = 0;
            foreach (var t in texts)
            {
                string s = (t.Text ?? "").Trim();
                string p = (prefix ?? "").Trim();
                if (p.Length > 0 && !s.StartsWith(p, StringComparison.OrdinalIgnoreCase)) continue;
                double v;
                string num = s.Substring(p.Length).Trim().Split(' ', '\t')[0].Replace(',', '.'); // solo el primer número tras el prefijo
                if (!double.TryParse(num, NumberStyles.Float, Inv, out v)) continue;
                double dd = (t.X - x) * (t.X - x) + (t.Y - y) * (t.Y - y);
                if (dd < bestD) { bestD = dd; best = t; value = v; }
            }
            return best;
        }

        /// <summary>Y de la polilínea en una X (primer cruce); falso si no la cruza.</summary>
        public static bool YAt(IList<XYZ> pl, double x, out double y)
        {
            y = 0;
            for (int i = 0; i + 1 < pl.Count; i++)
            {
                double x0 = pl[i].X, x1 = pl[i + 1].X;
                if (x < Math.Min(x0, x1) - 1e-9 || x > Math.Max(x0, x1) + 1e-9) continue;
                if (Math.Abs(x1 - x0) < 1e-12) { y = pl[i].Y; return true; }
                y = pl[i].Y + (pl[i + 1].Y - pl[i].Y) * (x - x0) / (x1 - x0);
                return true;
            }
            return false;
        }
    }
}
