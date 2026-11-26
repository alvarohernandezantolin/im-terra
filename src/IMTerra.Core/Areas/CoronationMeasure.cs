using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Medidas de «Mediciones de Transversales» en un PK (spec 038, RF-8): longitudes de la polilínea de proyecto en planta o desarrolladas.</summary>
    public sealed class TransversalValues
    {
        /// <summary>Coronación: longitud de toda la polilínea con la rasante (o la capa elegida) por encima (terraplén) o por debajo (desmonte) del terreno.</summary>
        public double CoronationFill, CoronationCut;
        /// <summary>Taludes de terraplén y de desmonte (incluida, con un lado sin talud, la cara del firme: derecha = terraplén, izquierda = desmonte).</summary>
        public double SlopeFill, SlopeCut;
        public double WallLeft, WallRight, DitchLeft, DitchRight;
        /// <summary>Hay cuneta o muro en ese PK (para la longitud en planta de cuneta y de muro a lo largo del eje).</summary>
        public bool HasDitchLeft, HasDitchRight, HasWallLeft, HasWallRight;
    }

    /// <summary>Medidas de «Mediciones de Taludes» en un PK (spec 038, RF-9).</summary>
    public sealed class SlopeValues
    {
        public double FillLeft, FillRight, CutLeft, CutRight;
        /// <summary>Taludes de desmonte (los dos lados) por tipo de terreno; sin geología todo es roca.</summary>
        public double Earth, Transit, Rock;
    }

    /// <summary>Pieza de un tramo del perfil entre dos puntos de corte con el terreno: extremos, profundidad bajo el terreno y si la polilínea queda por encima.</summary>
    sealed class StretchPiece
    {
        public int Stretch;
        public double Xa, Za, Xb, Zb, DepthA, DepthB;
        public bool Above;
    }

    /// <summary>Coronación, taludes, cunetas y muros del perfil de proyecto (spec 038, RF-8, RF-9 y RF-10).</summary>
    public static class CoronationMeasure
    {
        static double Len(double dx, double dz, bool developed) { return developed ? Math.Sqrt(dx * dx + dz * dz) : Math.Abs(dx); }

        /// <summary>Parte cada tramo de la polilínea del nivel elegido en piezas de un solo lado del terreno.</summary>
        static List<StretchPiece> Pieces(ProjectProfile p, bool top)
        {
            var res = new List<StretchPiece>();
            if (p.Terrain.Count == 0) return res;
            var ter = p.TerrainLine();
            for (int i = 0; i < p.StretchCount; i++)
            {
                double xa = p.Vertices[i].X, xb = p.Vertices[i + 1].X, za = p.Z(i, top), zb = p.Z(i + 1, top);
                if (Math.Abs(xb - xa) < 1e-12) continue;
                var xs = new SortedSet<double> { xa, xb };
                foreach (var t in ter) if (t[0] > Math.Min(xa, xb) && t[0] < Math.Max(xa, xb)) xs.Add(t[0]);
                var list = xs.ToList(); if (xb < xa) list.Reverse();
                for (int k = 0; k < list.Count - 1; k++)
                {
                    double x0 = list[k], x1 = list[k + 1];
                    double z0 = za + (zb - za) * (x0 - xa) / (xb - xa), z1 = za + (zb - za) * (x1 - xa) / (xb - xa);
                    double d0 = AreaMeasure.ZAt(ter, x0) - z0, d1 = AreaMeasure.ZAt(ter, x1) - z1; // terreno − proyecto
                    if (d0 * d1 < 0)
                    {
                        double t = d0 / (d0 - d1), xm = x0 + (x1 - x0) * t, zm = z0 + (z1 - z0) * t;
                        res.Add(new StretchPiece { Stretch = i, Xa = x0, Za = z0, Xb = xm, Zb = zm, DepthA = d0, DepthB = 0, Above = d0 < 0 });
                        res.Add(new StretchPiece { Stretch = i, Xa = xm, Za = zm, Xb = x1, Zb = z1, DepthA = 0, DepthB = d1, Above = d1 < 0 });
                    }
                    else res.Add(new StretchPiece { Stretch = i, Xa = x0, Za = z0, Xb = x1, Zb = z1, DepthA = d0, DepthB = d1, Above = d0 + d1 < 0 });
                }
            }
            return res;
        }

        /// <summary>Valores de «Mediciones de Transversales» de un perfil, con la polilínea de la rasante (<paramref name="top"/>) o de la subrasante.</summary>
        public static TransversalValues Transversals(ProjectProfile p, bool top, bool developed)
        {
            var v = new TransversalValues();
            foreach (var pc in Pieces(p, top))
            {
                double len = Len(pc.Xb - pc.Xa, pc.Zb - pc.Za, developed);
                if (pc.Above) v.CoronationFill += len; else v.CoronationCut += len;
            }
            bool slopeLeft = false, slopeRight = false;
            for (int i = 0; i < p.StretchCount; i++)
            {
                var k = p.Kinds[i];
                var a = p.Vertices[i]; var b = p.Vertices[i + 1];
                bool left = (a.X + b.X) / 2 < 0;
                double len = Len(b.X - a.X, p.Z(i + 1, top) - p.Z(i, top), developed);
                if (k == StretchKind.FillSlope) { v.SlopeFill += len; if (left) slopeLeft = true; else slopeRight = true; }
                else if (k == StretchKind.CutSlope) { v.SlopeCut += len; if (left) slopeLeft = true; else slopeRight = true; }
                else if (k == StretchKind.Ditch)
                {
                    if (left) { v.DitchLeft += len; v.HasDitchLeft = true; } else { v.DitchRight += len; v.HasDitchRight = true; }
                }
            }
            // con un lado sin talud se cuenta su tramo exterior (la cara del firme o la pared de la cuneta) como terraplén a la derecha y como desmonte a la izquierda (el programa de referencia, §53)
            if (!slopeRight && p.StretchCount > 0 && p.Kinds[p.StretchCount - 1] != StretchKind.Wall) { int i = p.StretchCount - 1; v.SlopeFill += Len(p.Vertices[i + 1].X - p.Vertices[i].X, p.Z(i + 1, top) - p.Z(i, top), developed); }
            if (!slopeLeft && p.StretchCount > 0 && p.Kinds[0] != StretchKind.Wall) { v.SlopeCut += Len(p.Vertices[1].X - p.Vertices[0].X, p.Z(1, top) - p.Z(0, top), developed); }            if (p.WallLeft > 0) { v.HasWallLeft = true; v.WallLeft = developed ? p.WallLeft : 0; }
            if (p.WallRight > 0) { v.HasWallRight = true; v.WallRight = developed ? p.WallRight : 0; }
            return v;
        }

        /// <summary>Valores de «Mediciones de Taludes» de un perfil (solo taludes reales); el desmonte se reparte por la profundidad bajo el terreno.</summary>
        public static SlopeValues Slopes(ProjectProfile p, bool developed, double earth, double transit)
        {
            var v = new SlopeValues();
            // sin talud en un lado, la pared exterior de la cuneta cuenta como talud (a la izquierda de desmonte y a la derecha de terraplén); la cara del firme no (el programa de referencia, §53)
            int n = p.StretchCount;
            bool slopeLeft = Enumerable.Range(0, n).Any(i => (p.Kinds[i] == StretchKind.CutSlope || p.Kinds[i] == StretchKind.FillSlope) && p.Vertices[i].X + p.Vertices[i + 1].X < 0);
            bool slopeRight = Enumerable.Range(0, n).Any(i => (p.Kinds[i] == StretchKind.CutSlope || p.Kinds[i] == StretchKind.FillSlope) && p.Vertices[i].X + p.Vertices[i + 1].X >= 0);
            foreach (var pc in Pieces(p, true))
            {
                var k = p.Kinds[pc.Stretch];
                if (k == StretchKind.Ditch && n > 0 && ((pc.Stretch == 0 && !slopeLeft) || (pc.Stretch == n - 1 && !slopeRight))) k = pc.Stretch == 0 ? StretchKind.CutSlope : StretchKind.FillSlope;
                if (k != StretchKind.FillSlope && k != StretchKind.CutSlope) continue;
                bool left = (pc.Xa + pc.Xb) / 2 < 0;
                double len = Len(pc.Xb - pc.Xa, pc.Zb - pc.Za, developed);
                if (k == StretchKind.FillSlope) { if (left) v.FillLeft += len; else v.FillRight += len; continue; }
                if (left) v.CutLeft += len; else v.CutRight += len;
                double le = len * Frac(pc.DepthA, pc.DepthB, 0, earth), lt = len * Frac(pc.DepthA, pc.DepthB, earth, earth + transit);
                v.Earth += le; v.Transit += lt; v.Rock += len - le - lt; // lo que no es tierra ni tránsito es roca (suman el talud entero)
            }
            return v;
        }

        /// <summary>Fracción (0..1) del tramo, con la profundidad lineal de d0 a d1, cuya profundidad está entre lo y hi.</summary>
        static double Frac(double d0, double d1, double lo, double hi)
        {
            if (!(hi > lo)) return 0;
            var ts = new List<double> { 0, 1 };
            foreach (double level in new[] { lo, hi })
                if (!double.IsInfinity(level) && (d0 - level) * (d1 - level) < 0) ts.Add((level - d0) / (d1 - d0));
            ts.Sort();
            double f = 0;
            for (int i = 0; i < ts.Count - 1; i++)
            {
                double m = d0 + (d1 - d0) * (ts[i] + ts[i + 1]) / 2;
                if (m >= lo && m < hi) f += ts[i + 1] - ts[i];
            }
            return f;
        }
    }
}



