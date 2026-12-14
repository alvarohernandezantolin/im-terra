using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Talud de desmonte y de terraplén como <b>relación horizontal/vertical</b> (0,667 y 1,5 por defecto en el programa de referencia).</summary>
    public sealed class SlopePair
    {
        public double Cut, Fill;
        public SlopePair(double cut, double fill) { Cut = cut; Fill = fill; }
        /// <summary>Valores por defecto de el programa de referencia (§59).</summary>
        public static SlopePair Default { get { return new SlopePair(0.667, 1.5); } }
    }

    /// <summary>
    /// Poligonal cerrada simple de una explanada o de un contacto (spec 043, RF-1): vértices en sentido antihorario, cota por vértice,
    /// taludes por lado y normales exteriores. El lado <c>i</c> va del vértice <c>i</c> al <c>(i+1) % N</c>.
    /// </summary>
    public sealed class EarthPolygon
    {
        /// <summary>Talud mínimo admitido (el 0 de la spec, «vertical», se trata como casi vertical).</summary>
        public const double MinSlope = 1e-4;

        public readonly int N;
        public readonly double[] X, Y, Z;
        /// <summary>Taludes de desmonte y de terraplén de cada lado (relación horizontal/vertical, ≥ <see cref="MinSlope"/>).</summary>
        public readonly double[] CutSlope, FillSlope;
        /// <summary>Longitud y vectores unitarios (tangente y normal exterior) de cada lado.</summary>
        public readonly double[] Len, Tx, Ty, Nx, Ny;
        /// <summary>Índice, en el orden de entrada, del lado <c>i</c> (para los taludes por lado y los mensajes).</summary>
        public readonly int[] InputEdge;
        /// <summary>Verdadero si el vértice es convexo (ángulo interior menor de 180°); los colineales cuentan como convexos.</summary>
        public readonly bool[] ConvexVertex;
        /// <summary>Verdadero si la entrada estaba en sentido horario (se invirtió).</summary>
        public readonly bool Reversed;
        public readonly double Area;
        public readonly Bounds2 Bounds;
        /// <summary>Verdadero si los taludes salen hacia el interior de la poligonal (contacto «por cota de terreno»): las normales apuntan dentro.</summary>
        public readonly bool Inward;

        public bool IsConvex
        {
            get { for (int i = 0; i < N; i++) if (!ConvexVertex[i]) return false; return true; }
        }

        EarthPolygon(IList<XYZ> pts, double[] zs, SlopePair general, IList<SlopePair> perEdge, bool inward)
        {
            int n = pts.Count;
            Inward = inward;
            // área con signo (positiva = antihorario)
            double a2 = 0;
            for (int i = 0; i < n; i++) { var p = pts[i]; var q = pts[(i + 1) % n]; a2 += p.X * q.Y - q.X * p.Y; }
            Reversed = a2 < 0;
            Area = Math.Abs(a2) / 2;
            N = n;
            X = new double[n]; Y = new double[n]; Z = new double[n]; InputEdge = new int[n];
            CutSlope = new double[n]; FillSlope = new double[n];
            for (int i = 0; i < n; i++)
            {
                int k = Reversed ? n - 1 - i : i;      // vértice de entrada
                X[i] = pts[k].X; Y[i] = pts[k].Y; Z[i] = zs[k];
            }
            for (int i = 0; i < n; i++)
            {
                // lado i = (i, i+1) en el orden nuevo; en la entrada es el lado (k, k+1) con k = i (si no se invirtió) o n-2-i (mod n)
                int e = Reversed ? ((n - 2 - i) % n + n) % n : i;
                InputEdge[i] = e;
                SlopePair s = (perEdge != null && e < perEdge.Count && perEdge[e] != null) ? perEdge[e] : general;
                CutSlope[i] = Math.Max(MinSlope, s.Cut);
                FillSlope[i] = Math.Max(MinSlope, s.Fill);
            }
            Len = new double[n]; Tx = new double[n]; Ty = new double[n]; Nx = new double[n]; Ny = new double[n];
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                double dx = X[j] - X[i], dy = Y[j] - Y[i], l = Math.Sqrt(dx * dx + dy * dy);
                Len[i] = l; Tx[i] = dx / l; Ty[i] = dy / l;
                // exterior a la derecha en sentido antihorario; con los taludes hacia dentro, la normal apunta al interior
                Nx[i] = inward ? -Ty[i] : Ty[i]; Ny[i] = inward ? Tx[i] : -Tx[i];
            }
            ConvexVertex = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int a = (i + n - 1) % n;                   // lado que llega al vértice i
                double cross = Tx[a] * Ty[i] - Ty[a] * Tx[i];
                // vértice «convexo» para el avance de los taludes: hacia fuera, el convexo de la poligonal; hacia dentro, el cóncavo
                ConvexVertex[i] = inward ? cross <= 1e-12 : cross >= -1e-12;
            }
            Bounds = Bounds2.Of(Points());
        }

        IEnumerable<XYZ> Points() { for (int i = 0; i < N; i++) yield return new XYZ(X[i], Y[i], Z[i]); }

        /// <summary>Crea la poligonal con una cota constante.</summary>
        public static EarthPolygon Create(IList<XYZ> pts, double cota, SlopePair general, IList<SlopePair> perEdge, bool inward = false)
        {
            var list = Clean(pts);
            var zs = new double[list.Count];
            for (int i = 0; i < zs.Length; i++) zs[i] = cota;
            return Validated(list, zs, general, perEdge, inward);
        }

        /// <summary>Crea la poligonal con la cota de cada vértice (la tercera coordenada de los puntos).</summary>
        public static EarthPolygon CreateWithZ(IList<XYZ> pts, SlopePair general, IList<SlopePair> perEdge, bool inward = false)
        {
            var list = Clean(pts);
            var zs = new double[list.Count];
            for (int i = 0; i < zs.Length; i++) zs[i] = list[i].Z;
            return Validated(list, zs, general, perEdge, inward);
        }

        static List<XYZ> Clean(IList<XYZ> pts)
        {
            if (pts == null) throw new SurfaceException("No hay polilínea.");
            var list = new List<XYZ>(pts);
            if (list.Count > 1 && Same(list[0], list[list.Count - 1])) list.RemoveAt(list.Count - 1);
            return list;
        }

        static bool Same(XYZ a, XYZ b) { return Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9; }

        static EarthPolygon Validated(List<XYZ> list, double[] zs, SlopePair general, IList<SlopePair> perEdge, bool inward)
        {
            int n = list.Count;
            if (n < 3) throw new SurfaceException("La polilínea necesita al menos 3 vértices distintos.");
            for (int i = 0; i < n; i++)
                if (Same(list[i], list[(i + 1) % n])) throw new SurfaceException("La polilínea tiene vértices repetidos.");
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    if (j == i + 1 || (i == 0 && j == n - 1)) continue;   // lados contiguos
                    if (SegmentsTouch(list[i], list[(i + 1) % n], list[j], list[(j + 1) % n]))
                        throw new SurfaceException("La polilínea se cruza consigo misma.");
                }
            var p = new EarthPolygon(list, zs, general ?? SlopePair.Default, perEdge, inward);
            if (p.Area < 1e-9) throw new SurfaceException("La polilínea no encierra superficie.");
            return p;
        }

        static double Orient(XYZ a, XYZ b, XYZ c) { return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); }

        static bool OnSeg(XYZ a, XYZ b, XYZ p)
        {
            return Math.Min(a.X, b.X) - 1e-9 <= p.X && p.X <= Math.Max(a.X, b.X) + 1e-9
                && Math.Min(a.Y, b.Y) - 1e-9 <= p.Y && p.Y <= Math.Max(a.Y, b.Y) + 1e-9;
        }

        /// <summary>Verdadero si los segmentos se cruzan o se tocan (incluido un extremo sobre el otro segmento).</summary>
        static bool SegmentsTouch(XYZ a, XYZ b, XYZ c, XYZ d)
        {
            double o1 = Orient(a, b, c), o2 = Orient(a, b, d), o3 = Orient(c, d, a), o4 = Orient(c, d, b);
            if (((o1 > 1e-12 && o2 < -1e-12) || (o1 < -1e-12 && o2 > 1e-12)) && ((o3 > 1e-12 && o4 < -1e-12) || (o3 < -1e-12 && o4 > 1e-12))) return true;
            if (Math.Abs(o1) <= 1e-12 && OnSeg(a, b, c)) return true;
            if (Math.Abs(o2) <= 1e-12 && OnSeg(a, b, d)) return true;
            if (Math.Abs(o3) <= 1e-12 && OnSeg(c, d, a)) return true;
            if (Math.Abs(o4) <= 1e-12 && OnSeg(c, d, b)) return true;
            return false;
        }

        /// <summary>Verdadero si (x, y) cae dentro de la poligonal (regla par-impar).</summary>
        public bool Contains(double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = N - 1; i < N; j = i++)
            {
                if ((Y[i] > y) != (Y[j] > y) && x < (X[j] - X[i]) * (y - Y[i]) / (Y[j] - Y[i]) + X[i]) inside = !inside;
            }
            return inside;
        }

        /// <summary>Distancia con signo de (x, y) a la recta del lado <paramref name="i"/>: positiva hacia el exterior.</summary>
        public double SignedDistance(int i, double x, double y)
        {
            return (x - X[i]) * Nx[i] + (y - Y[i]) * Ny[i];
        }
    }
}
