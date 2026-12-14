using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// «Replanteo de Capas» (spec 027b, RF-7) [APP §61, REF cap. 16 p. 513]: en cada P.K., la cota de la rasante <b>con su peralte</b> a las distancias al eje
    /// pedidas (interpolada en los tramos de plataforma del perfil) menos la profundidad de la capa elegida y el espesor; los singulares se marcan «PSing».
    /// </summary>
    public static class LayerListing
    {
        public const string GradeLayer = "Rasante", SubgradeLayer = "Subrasante";

        /// <summary>Capas que se pueden elegir en una sección: rasante, las capas de firme de sus vectores y la subrasante.</summary>
        public static List<string> Names(TypicalSection s)
        {
            var res = new List<string> { GradeLayer };
            if (s != null)
                foreach (var v in s.Right.Concat(s.Left))
                    foreach (var l in v.Layers)
                        if (!string.IsNullOrWhiteSpace(l.Name) && !res.Contains(l.Name, StringComparer.OrdinalIgnoreCase)) res.Add(l.Name);
            res.Add(SubgradeLayer);
            return res;
        }

        /// <summary>
        /// Tramo de plataforma que contiene el desplazamiento, buscando del eje hacia fuera: índice del tramo en el perfil, lado y número de vector desde el eje (0…).
        /// Falso si queda fuera de la plataforma.
        /// </summary>
        static bool Find(ProjectProfile p, double offset, out int stretch, out int side, out int vector)
        {
            stretch = -1; side = offset < 0 ? -1 : 1; vector = -1;
            int axis = -1;
            for (int i = 0; i < p.Vertices.Count; i++)
                if (Math.Abs(p.Vertices[i].X) < 1e-6) { axis = i; break; }
            if (axis < 0) return false;
            int n = 0;
            for (int i = axis; i + side >= 0 && i + side < p.Vertices.Count; i += side)
            {
                int j = i + side, k = Math.Min(i, j);
                if (p.Kinds[k] != StretchKind.Lane && p.Kinds[k] != StretchKind.Shoulder && p.Kinds[k] != StretchKind.Verge) return false;
                if (Math.Abs(offset) <= Math.Abs(p.Vertices[j].X) + 1e-6) { stretch = k; vector = n; return true; }
                n++;
            }
            return false;
        }

        static double Interpolate(ProjectProfile p, int k, double offset, bool top)
        {
            var a = p.Vertices[k]; var b = p.Vertices[k + 1];
            double dx = b.X - a.X;
            double u = Math.Abs(dx) > 1e-12 ? Math.Max(0, Math.Min(1, (offset - a.X) / dx)) : 0;
            double za = top ? a.ZTop : a.ZBottom, zb = top ? b.ZTop : b.ZBottom;
            return za + u * (zb - za);
        }

        /// <summary>Cota de la rasante en un desplazamiento de la plataforma; falso fuera de ella.</summary>
        public static bool GradeAt(ProjectProfile p, double offset, out double z)
        {
            int k, side, v;
            z = double.NaN;
            if (!Find(p, offset, out k, out side, out v)) return false;
            z = Interpolate(p, k, offset, true);
            return true;
        }

        /// <summary>
        /// Profundidad bajo la rasante de la <b>cara superior</b> de la capa en un desplazamiento (plan T-3): 0 en la rasante y en la primera capa, la suma de las de
        /// encima en las demás y, en «Subrasante», el firme entero. NaN fuera de la plataforma o si ese vector no tiene la capa.
        /// </summary>
        public static double Depth(TypicalSection section, ProjectProfile p, double offset, string layer)
        {
            if (string.IsNullOrWhiteSpace(layer) || string.Equals(layer, GradeLayer, StringComparison.OrdinalIgnoreCase)) return 0;
            int k, side, v;
            if (!Find(p, offset, out k, out side, out v)) return double.NaN;
            if (string.Equals(layer, SubgradeLayer, StringComparison.OrdinalIgnoreCase)) return Interpolate(p, k, offset, true) - Interpolate(p, k, offset, false);
            var list = section == null ? null : side < 0 ? section.Left : section.Right;
            if (list == null || v >= list.Count) return double.NaN;
            double above = 0;
            foreach (var l in list[v].Layers)
            {
                if (string.Equals(l.Name, layer, StringComparison.OrdinalIgnoreCase)) return above;
                above += l.Thickness;
            }
            return double.NaN;
        }

        public static StakeTable Build(PlanAxis axis, TypicalSection section, IList<ProjectProfile> profiles, IList<StakePk> stations, IList<double> distances, string layer = "",
            double thickness = 0, StakeFrame frame = null)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (profiles == null || profiles.Count == 0) throw new ArgumentException("No hay perfiles en el rango de P.K.");
            if (distances == null || distances.Count == 0) throw new ArgumentException("Indique al menos una distancia al eje.");
            var offsets = distances.Distinct().OrderBy(x => x).ToList();
            var t = new StakeTable { Kind = StakeTableKind.SegmentLines, Frame = frame };
            int outside = 0, noLayer = 0;
            foreach (var pr in profiles)
            {
                bool singular = stations != null && stations.Any(s => s.Singular && Math.Abs(s.Pk - pr.Pk) <= 0.0006);
                var on = StakeAxis.PointsAtOffsets(axis, new[] { new StakePk { Pk = pr.Pk } }, offsets);
                if (on.Count != offsets.Count) { t.Warnings.Add("El P.K. " + pr.Pk.ToString("0.###", CultureInfo.InvariantCulture) + " queda fuera del eje: se omite."); continue; }
                for (int i = 0; i < offsets.Count; i++)
                {
                    double z, depth = 0;
                    if (!GradeAt(pr, offsets[i], out z)) outside++;
                    else
                    {
                        depth = Depth(section, pr, offsets[i], layer);
                        if (double.IsNaN(depth)) { noLayer++; z = double.NaN; }
                        else z -= depth + thickness;
                    }
                    var row = new StakeRow { Pk = pr.Pk, Offset = offsets[i], X = on[i].X, Y = on[i].Y, Z = z, Code = singular ? "PSing" : "", Singular = singular };
                    if (frame != null) row.Reading = frame.Read(row.X, row.Y);
                    t.Rows.Add(row);
                }
            }
            if (outside > 0) t.Warnings.Add(outside + " puntos quedan fuera de la plataforma: van sin cota.");
            if (noLayer > 0) t.Warnings.Add(noLayer + " puntos están en vectores sin la capa «" + layer + "»: van sin cota.");
            return t;
        }
    }
}
