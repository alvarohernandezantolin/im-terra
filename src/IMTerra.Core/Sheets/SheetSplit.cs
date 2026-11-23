using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Vértice de polilínea con el <c>Bulge</c> del tramo que sale de él (positivo = antihorario).</summary>
    public struct PolyVertex
    {
        public double X, Y, Bulge;
        public PolyVertex(double x, double y, double bulge) { X = x; Y = y; Bulge = bulge; }
    }

    /// <summary>Trozo de una polilínea que cae en una hoja (<c>Sheet</c> = <c>Sheet.Index</c>, −1 si queda fuera de la matriz).</summary>
    public sealed class PolyPiece
    {
        public int Sheet;
        public bool Closed;
        public List<PolyVertex> Vertices = new List<PolyVertex>();
    }

    /// <summary>Trozo de un arco o círculo (ángulos en radianes, antihorario, <c>A1 &gt; A0</c>); <c>Full</c> = circunferencia entera.</summary>
    public sealed class ArcPiece
    {
        public int Sheet;
        public bool Full;
        public double CX, CY, R, A0, A1;
    }

    /// <summary>
    /// Asignación de entidades a hojas y partido por los bordes (spec 029a, RF-3 y RF-4). El criterio es geométrico y exacto:
    /// cada trozo pertenece a la hoja que contiene su punto medio. el programa de referencia solo parte líneas y polilíneas; aquí se parten también arcos y círculos (D-E).
    /// </summary>
    public static class SheetSplit
    {
        const double Eps = 1e-9;

        /// <summary>Índice de la hoja que contiene el punto (en un borde, la de arriba o la de la derecha); −1 si queda fuera de la matriz.</summary>
        public static int SheetIndexAt(SheetGrid g, double x, double y)
        {
            int c = (int)Math.Floor((x - g.OriginX) / g.SheetWidth + 1e-12), r = (int)Math.Floor((y - g.OriginY) / g.SheetHeight + 1e-12);
            if (c < 0 || r < 0 || c >= g.Cols || r >= g.Rows) return -1;
            return r * g.Cols + c;
        }

        static double GridX(SheetGrid g, int k) { return g.OriginX + k * g.SheetWidth; }
        static double GridY(SheetGrid g, int k) { return g.OriginY + k * g.SheetHeight; }

        /// <summary>Un tramo de polilínea ya cortado: extremos, bulge del trozo y hoja.</summary>
        struct Sub { public double X0, Y0, X1, Y1, Bulge; public int Sheet; }

        public static List<PolyPiece> SplitPolyline(SheetGrid g, IList<PolyVertex> v, bool closed)
        {
            var res = new List<PolyPiece>();
            int n = v.Count;
            if (n == 0) return res;
            if (n == 1) { res.Add(new PolyPiece { Sheet = SheetIndexAt(g, v[0].X, v[0].Y), Vertices = { v[0] } }); return res; }
            int segCount = closed ? n : n - 1;
            var subs = new List<Sub>();
            for (int i = 0; i < segCount; i++)
            {
                var a = v[i]; var b = v[(i + 1) % n];
                CutSegment(g, a.X, a.Y, b.X, b.Y, a.Bulge, subs);
            }
            // agrupar trozos consecutivos de la misma hoja
            var pieces = new List<PolyPiece>();
            PolyPiece cur = null;
            foreach (var s in subs)
            {
                if (cur != null && cur.Sheet == s.Sheet)
                {
                    var last = cur.Vertices[cur.Vertices.Count - 1];
                    last.Bulge = s.Bulge;
                    cur.Vertices[cur.Vertices.Count - 1] = last;
                    cur.Vertices.Add(new PolyVertex(s.X1, s.Y1, 0));
                }
                else
                {
                    cur = new PolyPiece { Sheet = s.Sheet };
                    cur.Vertices.Add(new PolyVertex(s.X0, s.Y0, s.Bulge));
                    cur.Vertices.Add(new PolyVertex(s.X1, s.Y1, 0));
                    pieces.Add(cur);
                }
            }
            if (closed)
            {
                if (pieces.Count == 1)
                {
                    // sin cortes: la polilínea cerrada original, entera
                    var one = pieces[0];
                    one.Closed = true;
                    one.Vertices = v.ToList();
                    res.Add(one);
                    return res;
                }
                if (pieces.Count > 1 && pieces[0].Sheet == pieces[pieces.Count - 1].Sheet)
                {
                    var last = pieces[pieces.Count - 1]; var first = pieces[0];
                    last.Vertices.AddRange(first.Vertices.Skip(1));
                    pieces.RemoveAt(0);
                }
            }
            return pieces;
        }

        /// <summary>Corta un tramo (recto si <c>bulge</c> = 0, arco si no) por las rectas de la matriz y lo anota en <c>outSubs</c> con su hoja.</summary>
        static void CutSegment(SheetGrid g, double x0, double y0, double x1, double y1, double bulge, List<Sub> outSubs)
        {
            double dx = x1 - x0, dy = y1 - y0;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < Eps) return;
            var cuts = new List<double>();
            if (Math.Abs(bulge) < 1e-12)
            {
                for (int k = 0; k <= g.Cols; k++)
                    if (Math.Abs(dx) > Eps) { double t = (GridX(g, k) - x0) / dx; if (t > Eps && t < 1 - Eps) cuts.Add(t); }
                for (int k = 0; k <= g.Rows; k++)
                    if (Math.Abs(dy) > Eps) { double t = (GridY(g, k) - y0) / dy; if (t > Eps && t < 1 - Eps) cuts.Add(t); }
                cuts.Sort();
                var ts = new List<double> { 0 };
                foreach (double t in cuts) if (t - ts[ts.Count - 1] > Eps) ts.Add(t);
                if (1 - ts[ts.Count - 1] > Eps) ts.Add(1); else ts[ts.Count - 1] = 1;
                for (int i = 0; i + 1 < ts.Count; i++)
                {
                    double ta = ts[i], tb = ts[i + 1], tm = (ta + tb) / 2;
                    outSubs.Add(new Sub
                    {
                        X0 = i == 0 ? x0 : x0 + ta * dx, Y0 = i == 0 ? y0 : y0 + ta * dy,
                        X1 = i + 2 == ts.Count ? x1 : x0 + tb * dx, Y1 = i + 2 == ts.Count ? y1 : y0 + tb * dy,
                        Bulge = 0, Sheet = SheetIndexAt(g, x0 + tm * dx, y0 + tm * dy),
                    });
                }
                return;
            }
            // tramo de arco: centro, radio y barrido con signo
            double theta = 4 * Math.Atan(bulge);
            double r = len / (2 * Math.Abs(Math.Sin(theta / 2)));
            double mx = (x0 + x1) / 2, my = (y0 + y1) / 2, nx = -dy / len, ny = dx / len; // normal a la izquierda
            double off = (len / 2) / Math.Tan(theta / 2);
            double cx = mx + nx * off, cy = my + ny * off;
            double a0 = Math.Atan2(y0 - cy, x0 - cx);
            double sweep = Math.Abs(theta);
            double dir = theta > 0 ? 1 : -1;
            var us = new List<double>();
            Action<double> addAngle = a =>
            {
                double s = dir > 0 ? a - a0 : a0 - a;
                s = s % (2 * Math.PI); if (s < 0) s += 2 * Math.PI;
                double u = s / sweep;
                if (u > Eps && u < 1 - Eps) us.Add(u);
            };
            for (int k = 0; k <= g.Cols; k++)
            {
                double c = (GridX(g, k) - cx) / r;
                if (Math.Abs(c) <= 1) { double a = Math.Acos(c); addAngle(a); addAngle(-a); }
            }
            for (int k = 0; k <= g.Rows; k++)
            {
                double s = (GridY(g, k) - cy) / r;
                if (Math.Abs(s) <= 1) { double a = Math.Asin(s); addAngle(a); addAngle(Math.PI - a); }
            }
            us.Sort();
            var list = new List<double> { 0 };
            foreach (double u in us) if (u - list[list.Count - 1] > Eps) list.Add(u);
            if (1 - list[list.Count - 1] > Eps) list.Add(1); else list[list.Count - 1] = 1;
            for (int i = 0; i + 1 < list.Count; i++)
            {
                double ua = list[i], ub = list[i + 1];
                double aa = a0 + dir * sweep * ua, ab = a0 + dir * sweep * ub, am = a0 + dir * sweep * (ua + ub) / 2;
                outSubs.Add(new Sub
                {
                    X0 = i == 0 ? x0 : cx + r * Math.Cos(aa), Y0 = i == 0 ? y0 : cy + r * Math.Sin(aa),
                    X1 = i + 2 == list.Count ? x1 : cx + r * Math.Cos(ab), Y1 = i + 2 == list.Count ? y1 : cy + r * Math.Sin(ab),
                    Bulge = dir * Math.Tan(sweep * (ub - ua) / 4), Sheet = SheetIndexAt(g, cx + r * Math.Cos(am), cy + r * Math.Sin(am)),
                });
            }
        }

        /// <summary>Parte un arco (antihorario de <c>a0</c> a <c>a1</c>) por los bordes; los trozos son contiguos.</summary>
        public static List<ArcPiece> SplitArc(SheetGrid g, double cx, double cy, double r, double a0, double a1)
        {
            while (a1 <= a0) a1 += 2 * Math.PI;
            double sweep = a1 - a0;
            var us = new List<double>();
            Action<double> addAngle = a =>
            {
                double s = (a - a0) % (2 * Math.PI); if (s < 0) s += 2 * Math.PI;
                if (s > Eps && s < sweep - Eps) us.Add(s);
            };
            AddGridAngles(g, cx, cy, r, addAngle);
            us.Sort();
            var cuts = new List<double> { 0 };
            foreach (double s in us) if (s - cuts[cuts.Count - 1] > Eps) cuts.Add(s);
            cuts.Add(sweep);
            var res = new List<ArcPiece>();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                double aa = a0 + cuts[i], ab = a0 + cuts[i + 1], am = (aa + ab) / 2;
                res.Add(new ArcPiece { CX = cx, CY = cy, R = r, A0 = aa, A1 = ab, Sheet = SheetIndexAt(g, cx + r * Math.Cos(am), cy + r * Math.Sin(am)) });
            }
            return res;
        }

        /// <summary>Parte un círculo: entero si cae en una sola hoja; si no, arcos entre los cortes.</summary>
        public static List<ArcPiece> SplitCircle(SheetGrid g, double cx, double cy, double r)
        {
            var us = new List<double>();
            AddGridAngles(g, cx, cy, r, a => { double s = a % (2 * Math.PI); if (s < 0) s += 2 * Math.PI; us.Add(s); });
            us.Sort();
            var cuts = new List<double>();
            foreach (double s in us) if (cuts.Count == 0 || s - cuts[cuts.Count - 1] > Eps) cuts.Add(s);
            if (cuts.Count > 1 && cuts[0] + 2 * Math.PI - cuts[cuts.Count - 1] < Eps) cuts.RemoveAt(cuts.Count - 1);
            if (cuts.Count < 2)
            {
                // sin cortes (o tangente a un borde en un único punto): círculo entero en la hoja de su centro
                return new List<ArcPiece> { new ArcPiece { CX = cx, CY = cy, R = r, A0 = 0, A1 = 2 * Math.PI, Full = true, Sheet = SheetIndexAt(g, cx, cy) } };
            }
            var res = new List<ArcPiece>();
            for (int i = 0; i < cuts.Count; i++)
            {
                double aa = cuts[i], ab = i + 1 < cuts.Count ? cuts[i + 1] : cuts[0] + 2 * Math.PI, am = (aa + ab) / 2;
                res.Add(new ArcPiece { CX = cx, CY = cy, R = r, A0 = aa, A1 = ab, Sheet = SheetIndexAt(g, cx + r * Math.Cos(am), cy + r * Math.Sin(am)) });
            }
            return res;
        }

        static void AddGridAngles(SheetGrid g, double cx, double cy, double r, Action<double> add)
        {
            for (int k = 0; k <= g.Cols; k++)
            {
                double c = (GridX(g, k) - cx) / r;
                if (Math.Abs(c) < 1 - 1e-12) { double a = Math.Acos(c); add(a); add(-a); }
            }
            for (int k = 0; k <= g.Rows; k++)
            {
                double s = (GridY(g, k) - cy) / r;
                if (Math.Abs(s) < 1 - 1e-12) { double a = Math.Asin(s); add(a); add(Math.PI - a); }
            }
        }
    }
}
