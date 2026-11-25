using System;

namespace IMTerra.Core
{
    /// <summary>Resultado de una consulta sobre el eje: un punto del eje con su PK, azimut y radio, y su relación con un punto dado.</summary>
    public sealed class AxisPoint
    {
        public double Pk;
        /// <summary>Coordenadas del punto del eje (el pie de la proyección).</summary>
        public double X, Y;
        /// <summary>Azimut del eje en el punto (gon, desde el Norte, horario).</summary>
        public double Azimuth;
        /// <summary>Radio con signo del elemento (0 en rectas y en las prolongaciones).</summary>
        public double Radius;
        /// <summary>Desplazamiento con signo del punto consultado respecto del eje: positivo a la derecha del sentido del PK (solo en <see cref="AxisQuery.Project"/>).</summary>
        public double Offset;
        /// <summary>Metros por fuera de los extremos del eje (negativo antes del inicio, positivo tras el final); 0 si el PK está dentro.</summary>
        public double Excess;
        /// <summary>Índice (0…) del elemento; -1 en las prolongaciones fuera de los extremos.</summary>
        public int Element;
    }

    /// <summary>Consultas de PK, punto, azimut, radio y desplazamiento sobre un eje en planta (spec 006a, RF-4).</summary>
    public static class AxisQuery
    {
        /// <summary>Índice del último elemento cuyo PK inicial es ≤ pk (0 si pk es menor que el inicio): búsqueda binaria.</summary>
        public static int FindElement(PlanAxis axis, double pk)
        {
            var els = axis.Elements;
            int lo = 0, hi = els.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (els[mid].Pk <= pk) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>
        /// Punto, azimut y radio del eje en el PK dado. Fuera de los extremos se prolonga la recta tangente (D-D) y se informa del exceso;
        /// en un PK que une dos elementos se toma el elemento que empieza.
        /// </summary>
        public static AxisPoint PointAt(PlanAxis axis, double pk)
        {
            Require(axis);
            if (double.IsNaN(pk) || double.IsInfinity(pk)) throw new ArgumentException("PK no finito");
            var first = axis.Elements[0];
            var lastEl = axis.Elements[axis.Elements.Count - 1];
            double x, y, az;
            if (pk < first.Pk)
            {
                double t = pk - first.Pk;
                double a = AxisMath.GonToRad(first.Azimuth);
                return new AxisPoint { Pk = pk, X = first.X + t * Math.Sin(a), Y = first.Y + t * Math.Cos(a), Azimuth = first.Azimuth, Radius = 0, Excess = t, Element = -1 };
            }
            if (pk > lastEl.EndPk)
            {
                double ex, ey; lastEl.EndPoint(out ex, out ey);
                double t = pk - lastEl.EndPk;
                double a = AxisMath.GonToRad(lastEl.EndAzimuth);
                return new AxisPoint { Pk = pk, X = ex + t * Math.Sin(a), Y = ey + t * Math.Cos(a), Azimuth = lastEl.EndAzimuth, Radius = 0, Excess = t, Element = -1 };
            }
            int k = FindElement(axis, pk);
            var e = axis.Elements[k];
            e.PointAt(Math.Min(Math.Max(pk - e.Pk, 0), e.Length), out x, out y, out az);
            return new AxisPoint { Pk = pk, X = x, Y = y, Azimuth = az, Radius = e.RadiusAt(Math.Min(Math.Max(pk - e.Pk, 0), e.Length)), Excess = 0, Element = k };
        }

        /// <summary>
        /// PK y desplazamiento de un punto cualquiera: pie de la perpendicular al elemento más cercano (en un arco, a lo largo del radio); si el punto
        /// cae más allá de un extremo del eje, sobre la prolongación de su tangente. Con dos elementos a igual distancia se toma el primero (D-D).
        /// </summary>
        public static AxisPoint Project(PlanAxis axis, double x, double y)
        {
            Require(axis);
            if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y)) throw new ArgumentException("punto no finito");
            var els = axis.Elements;
            int best = 0; double bestS = 0, bestD2 = double.MaxValue;
            for (int i = 0; i < els.Count; i++)
            {
                if (els[i].Kind == AxisKind.Clothoid)
                {
                    // poda: la distancia a la clotoide es al menos la del punto a su inicio menos su longitud
                    double ds = Math.Sqrt((x - els[i].X) * (x - els[i].X) + (y - els[i].Y) * (y - els[i].Y)) - els[i].Length;
                    if (ds > 0 && ds * ds > bestD2) continue;
                }
                double s, d2 = Distance2(els[i], x, y, out s);
                if (d2 < bestD2 - 1e-12 * (1 + bestD2)) { bestD2 = d2; best = i; bestS = s; }
            }
            var e = els[best];
            double fx, fy, az;
            if (best == 0 && bestS <= 0)
            {
                double a0 = AxisMath.GonToRad(e.Azimuth);
                double t = (x - e.X) * Math.Sin(a0) + (y - e.Y) * Math.Cos(a0);
                if (t < 0) return Extension(e.Pk + t, e.X + t * Math.Sin(a0), e.Y + t * Math.Cos(a0), e.Azimuth, x, y, t);
            }
            if (best == els.Count - 1 && bestS >= e.Length)
            {
                double ex, ey; e.EndPoint(out ex, out ey);
                double a1 = AxisMath.GonToRad(e.EndAzimuth);
                double t = (x - ex) * Math.Sin(a1) + (y - ey) * Math.Cos(a1);
                if (t > 0) return Extension(e.EndPk + t, ex + t * Math.Sin(a1), ey + t * Math.Cos(a1), e.EndAzimuth, x, y, t);
            }
            e.PointAt(bestS, out fx, out fy, out az);
            return new AxisPoint { Pk = e.Pk + bestS, X = fx, Y = fy, Azimuth = az, Radius = e.RadiusAt(bestS), Offset = SignedOffset(x, y, fx, fy, az), Excess = 0, Element = best };
        }

        static AxisPoint Extension(double pk, double fx, double fy, double az, double x, double y, double excess)
        {
            return new AxisPoint { Pk = pk, X = fx, Y = fy, Azimuth = az, Radius = 0, Offset = SignedOffset(x, y, fx, fy, az), Excess = excess, Element = -1 };
        }

        /// <summary>Desplazamiento con signo: positivo a la derecha del sentido del eje.</summary>
        static double SignedOffset(double x, double y, double fx, double fy, double azGon)
        {
            double a = AxisMath.GonToRad(azGon);
            return (x - fx) * Math.Cos(a) - (y - fy) * Math.Sin(a);
        }

        /// <summary>Distancia² del punto al elemento y abscisa s (0…Length) del pie más cercano.</summary>
        static double Distance2(AxisElement e, double x, double y, out double s)
        {
            if (e.Kind == AxisKind.Clothoid) return ClothoidDistance2(e, x, y, out s);
            if (e.Kind == AxisKind.Line)
            {
                double a = AxisMath.GonToRad(e.Azimuth);
                double dx = x - e.X, dy = y - e.Y;
                double t = dx * Math.Sin(a) + dy * Math.Cos(a);
                s = Math.Min(Math.Max(t, 0), e.Length);
                double px = dx - s * Math.Sin(a), py = dy - s * Math.Cos(a);
                return px * px + py * py;
            }
            double cx, cy; e.Center(out cx, out cy);
            double r = Math.Abs(e.Radius);
            double sx = e.X - cx, sy = e.Y - cy; // vector del centro al inicio
            double vx = x - cx, vy = y - cy;
            double total = e.Length / r;
            double ccw = Math.Atan2(sx * vy - sy * vx, sx * vx + sy * vy); // ángulo antihorario de sv a v
            double swept = e.Radius < 0 ? ccw : -ccw; // giro a izquierdas = antihorario
            if (swept < 0) swept += 2 * Math.PI;
            double vlen = Math.Sqrt(vx * vx + vy * vy);
            if (vlen < 1e-12) { s = 0; return r * r; } // el centro equidista de todo el arco: se toma el inicio
            if (swept <= total)
            {
                s = swept * r;
                double d = vlen - r;
                return d * d;
            }
            // fuera del sector: el extremo más próximo
            s = swept > total + (2 * Math.PI - total) / 2 ? 0 : e.Length;
            double ex, ey, az; e.PointAt(s, out ex, out ey, out az);
            return (x - ex) * (x - ex) + (y - ey) * (y - ey);
        }

        /// <summary>Distancia² a una clotoide y abscisa del pie: muestreo en 16 intervalos y bisección sobre (P(s) − Q)·T(s) en el intervalo del mínimo.</summary>
        static double ClothoidDistance2(AxisElement e, double x, double y, out double s)
        {
            const int n = 16;
            double best = double.MaxValue; int bi = 0;
            for (int i = 0; i <= n; i++)
            {
                double px, py, pa; e.PointAt(e.Length * i / n, out px, out py, out pa);
                double d = (px - x) * (px - x) + (py - y) * (py - y);
                if (d < best) { best = d; bi = i; }
            }
            double lo = e.Length * Math.Max(bi - 1, 0) / n, hi = e.Length * Math.Min(bi + 1, n) / n;
            Func<double, double> f = t =>
            {
                double px, py, pa; e.PointAt(t, out px, out py, out pa);
                double ar = AxisMath.GonToRad(pa);
                return (px - x) * Math.Sin(ar) + (py - y) * Math.Cos(ar);
            };
            double flo = f(lo), fhi = f(hi);
            if (flo >= 0) s = lo;
            else if (fhi <= 0) s = hi;
            else
            {
                for (int it = 0; it < 80; it++)
                {
                    double mid = (lo + hi) / 2;
                    if (f(mid) < 0) lo = mid; else hi = mid;
                }
                s = (lo + hi) / 2;
            }
            double qx, qy, qa; e.PointAt(s, out qx, out qy, out qa);
            return (qx - x) * (qx - x) + (qy - y) * (qy - y);
        }

        static void Require(PlanAxis axis)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
        }
    }
}
