using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Terreno + sección tipo sencilla → transversales (spec 034c, RF-3; Funciones_probadas §45.3). Por cada PK del terreno: talud izquierdo,
    /// plataforma (borde izquierdo, eje, borde derecho) y talud derecho; el talud corta el terreno del propio corte (terraplén: baja 1 por
    /// <c>FillSlope</c> de distancia; desmonte: sube 1 por <c>CutSlope</c>). Más allá de los extremos del terreno, el programa de referencia lo prolonga horizontalmente
    /// con la cota del <b>último</b> vértice del corte (observado en los 7 PK de <c>sec_a</c>); en el extremo derecho se supone la del primero (reserva).
    /// </summary>
    public static class CrossSimpleSection
    {
        const double Eps = 1e-9;

        public static TraDocument Build(TraDocument terrain, SimpleSectionOptions o)
        {
            if (terrain == null || terrain.Profiles.Count == 0) throw new ArgumentException("El terreno no tiene perfiles.");
            if (!(o.CutSlope > 0) || !(o.FillSlope > 0)) throw new ArgumentException("El talud debe ser mayor que cero.");
            if (o.PlatformShape == null)
            {
                if (o.LeftPlatform < 0 || o.RightPlatform < 0 || o.LeftPlatform + o.RightPlatform <= 0) throw new ArgumentException("La plataforma es incorrecta: las anchuras deben ser positivas.");
            }
            else if (o.PlatformShape.Count < 2 || o.PlatformShape.Min(s => s.Key) >= 0 || o.PlatformShape.Max(s => s.Key) <= 0)
                throw new ArgumentException("La plataforma es incorrecta: la polilínea debe cruzar el eje.");
            GradeLine grade = o.Grade != null ? GradeRas.FromDocument(o.Grade) : null;
            var doc = new TraDocument();
            doc.HeaderLines.AddRange(terrain.HeaderLines);
            foreach (var tp in terrain.Profiles)
            {
                if (tp.Points.Count == 0) continue;
                double zAxis = o.AxisElevation;
                if (grade != null)
                {
                    zAxis = GradeQuery.ElevationAt(grade, tp.Pk);
                    if (double.IsNaN(zAxis)) throw new ArgumentException("El PK " + tp.Pk.ToString("0.###", CultureInfo.InvariantCulture) + " queda fuera de la rasante.");
                    zAxis += o.GradeIncrement;
                }
                double lc = o.LeftCant, rc = o.RightCant;
                if (o.Cant != null && o.Cant.Rows.Count > 0) CantAt(o.Cant, tp.Pk, out lc, out rc);
                var plat = Platform(o, zAxis, lc, rc);
                var ter = tp.Points.OrderBy(t => t.Offset).ToList();
                var prof = new TraProfile { Pk = tp.Pk };
                var left = plat[0]; var right = plat[plat.Count - 1];
                var lt = Talud(ter, left.Key, left.Value, -1, o);
                prof.Points.Add(lt);
                foreach (var v in plat)
                    prof.Points.Add(new TraPoint { Offset = v.Key, Elevation = v.Value, Layer = Math.Abs(v.Key) < Eps ? o.AxisCode : o.EdgeCode });
                prof.Points.Add(Talud(ter, right.Key, right.Value, +1, o));
                doc.Profiles.Add(prof);
            }
            return doc;
        }

        /// <summary>Peralte (%) de un .PER en un PK: lineal entre filas, constante fuera (positivo = sube hacia fuera del eje).</summary>
        public static void CantAt(PerDocument per, double pk, out double left, out double right)
        {
            var r = per.Rows.OrderBy(x => x.Pk).ToList();
            if (pk <= r[0].Pk) { left = r[0].Left; right = r[0].Right; return; }
            for (int i = 1; i < r.Count; i++)
                if (pk <= r[i].Pk)
                {
                    double dp = r[i].Pk - r[i - 1].Pk;
                    double t = dp < 1e-12 ? 1 : (pk - r[i - 1].Pk) / dp;
                    left = r[i - 1].Left + (r[i].Left - r[i - 1].Left) * t;
                    right = r[i - 1].Right + (r[i].Right - r[i - 1].Right) * t;
                    return;
                }
            left = r[r.Count - 1].Left; right = r[r.Count - 1].Right;
        }

        /// <summary>Vértices de la plataforma (distancia, cota) de izquierda a derecha, con el eje.</summary>
        static List<KeyValuePair<double, double>> Platform(SimpleSectionOptions o, double zAxis, double lc, double rc)
        {
            var l = new List<KeyValuePair<double, double>>();
            if (o.PlatformShape == null)
            {
                if (o.LeftPlatform > 0) l.Add(new KeyValuePair<double, double>(-o.LeftPlatform, zAxis + lc / 100 * o.LeftPlatform));
                l.Add(new KeyValuePair<double, double>(0, zAxis));
                if (o.RightPlatform > 0) l.Add(new KeyValuePair<double, double>(o.RightPlatform, zAxis + rc / 100 * o.RightPlatform));
                return l;
            }
            foreach (var s in o.PlatformShape.OrderBy(s => s.Key)) l.Add(new KeyValuePair<double, double>(s.Key, zAxis + s.Value));
            if (!l.Any(v => Math.Abs(v.Key) < Eps))
            {
                int i = l.FindIndex(v => v.Key > 0);
                double z = l[i - 1].Value + (l[i].Value - l[i - 1].Value) * (0 - l[i - 1].Key) / (l[i].Key - l[i - 1].Key);
                l.Insert(i, new KeyValuePair<double, double>(0, z));
            }
            return l;
        }

        /// <summary>Terreno en una distancia: lineal dentro del corte; fuera, la cota del último vértice (izquierda) o del primero (derecha).</summary>
        static double TerrainZ(List<TraPoint> t, double d)
        {
            if (d < t[0].Offset) return t[t.Count - 1].Elevation;
            if (d > t[t.Count - 1].Offset) return t[0].Elevation;
            return CrossInterpolate.ZAt(t, d);
        }

        /// <summary>Vértice donde el talud (desde el borde de plataforma hacia fuera) corta el terreno.</summary>
        static TraPoint Talud(List<TraPoint> ter, double edgeD, double edgeZ, int dir, SimpleSectionOptions o)
        {
            bool fill = TerrainZ(ter, edgeD) <= edgeZ;
            double inv = fill ? o.FillSlope : o.CutSlope;      // distancia horizontal por unidad de cota
            double sgn = fill ? -1 : 1;
            Func<double, double> talud = d => edgeZ + sgn * Math.Abs(d - edgeD) / inv;
            var br = new List<double> { edgeD };
            foreach (var p in ter) if (dir < 0 ? p.Offset < edgeD - Eps : p.Offset > edgeD + Eps) br.Add(p.Offset);
            if (dir < 0) br.Sort((a, b) => b.CompareTo(a)); else br.Sort();
            for (int i = 0; i + 1 < br.Count; i++)
            {
                double f0 = talud(br[i]) - TerrainZ(ter, br[i]), f1 = talud(br[i + 1]) - TerrainZ(ter, br[i + 1]);
                if ((i == 0 && Math.Abs(f0) < Eps) || f0 * f1 <= 0)
                {
                    double x = Math.Abs(f0 - f1) < Eps ? br[i] : br[i] + (br[i + 1] - br[i]) * f0 / (f0 - f1);
                    return New(x, talud(x), fill, o);
                }
            }
            // tramo final: el terreno prolongado es horizontal, a la cota del extremo opuesto
            double ze = dir < 0 ? ter[ter.Count - 1].Elevation : ter[0].Elevation;
            double xe = edgeD + dir * Math.Abs(ze - edgeZ) * inv;
            double lastD = br[br.Count - 1];
            if (Math.Abs(xe - edgeD) < Math.Abs(lastD - edgeD)) xe = lastD;
            return New(xe, talud(xe), fill, o);
        }

        static TraPoint New(double d, double z, bool fill, SimpleSectionOptions o)
        {
            return new TraPoint { Offset = d, Elevation = z, Layer = fill ? o.FillCode : o.CutCode };
        }
    }
}
