using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Por qué se detiene una gota (spec 046, RF-17).</summary>
    public enum DropEnd
    {
        /// <summary>Ha llegado al borde de la superficie.</summary>
        Border,
        /// <summary>Ha llegado a un punto sin ninguna dirección de bajada: un hoyo.</summary>
        Pit,
        /// <summary>Ha llegado a una zona o arista horizontal.</summary>
        Flat
    }

    /// <summary>Resultado de dejar caer una gota: los vértices del recorrido (con el punto inicial) y sus longitudes.</summary>
    public sealed class DropResult
    {
        public List<XYZ> Path = new List<XYZ>();
        public DropEnd End;
        public double Length3D, Length2D;
    }

    /// <summary>
    /// Recorrido de una gota sobre una superficie triangulada, como el programa de referencia (§62): en cada triángulo, la recta de máxima pendiente de su
    /// plano, con un vértice en cada arista cruzada; si el terreno del otro lado de la arista vierte hacia ella (vaguada), la gota la sigue
    /// hasta su extremo bajo; en un vértice toma la bajada más fuerte. Se detiene al llegar al borde o cuando ya no puede bajar. Como la cota
    /// disminuye en cada paso, el recorrido siempre termina.
    /// </summary>
    public static class DropPath
    {
        /// <summary>Pendiente (m/m) por debajo de la cual el terreno es horizontal.</summary>
        const double FlatSlope = 1e-9;
        /// <summary>Distancia a la que un punto se considera un vértice.</summary>
        const double Snap = 1e-6;

        /// <summary>
        /// Traza la gota que cae en (x, y). Devuelve null si el punto queda fuera de la superficie. Si desde el punto no se puede bajar,
        /// el recorrido tiene un solo vértice.
        /// </summary>
        public static DropResult Trace(TriMesh m, double x, double y)
        {
            if (m == null || m.TriangleCount == 0) throw new SurfaceException("La superficie no tiene triángulos.");
            var loc = m.Locate(x, y, 0);
            if (loc.Kind == LocateKind.Outside) return null;
            return new Walker(m).Run(loc, x, y);
        }

        sealed class Walker
        {
            readonly TriMesh _m;
            readonly bool[] _border;
            readonly DropResult _res = new DropResult();

            // estado: en un vértice (_v ≥ 0) o dentro del triángulo _t (o entrando en él por una arista)
            int _v = -1, _t = -1;
            double _x, _y;
            bool _done;

            public Walker(TriMesh m)
            {
                _m = m;
                _border = new bool[m.VertexCount];
                for (int h = 0; h < 3 * m.TriangleCount; h++)
                    if (m.N[h] < 0) { _border[m.V[h]] = true; _border[m.V[3 * (h / 3) + (h % 3 + 1) % 3]] = true; }
            }

            public DropResult Run(Location loc, double x, double y)
            {
                int t = loc.Triangle;
                if (loc.Kind == LocateKind.OnVertex)
                {
                    _v = _m.V[3 * t + loc.Index];
                    Add(_m.X[_v], _m.Y[_v], _m.Z[_v]);
                }
                else
                {
                    Add(x, y, PlaneZ(t, x, y));
                    if (loc.Kind == LocateKind.OnEdge) FromEdge(t, loc.Index);
                    else _t = t;
                }
                int limit = 4 * _m.TriangleCount + 16;
                for (int step = 0; !_done; step++)
                {
                    if (step > limit) throw new SurfaceException("El recorrido de la gota no termina (superficie degenerada).");
                    if (_v >= 0) AtVertex(); else InTriangle();
                }
                for (int i = 1; i < _res.Path.Count; i++)
                {
                    var a = _res.Path[i - 1]; var b = _res.Path[i];
                    double d2 = (b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y);
                    _res.Length2D += Math.Sqrt(d2);
                    _res.Length3D += Math.Sqrt(d2 + (b.Z - a.Z) * (b.Z - a.Z));
                }
                return _res;
            }

            /// <summary>Punto de partida sobre una arista: entra en el triángulo que baje más fuerte desde ella o sigue la arista.</summary>
            void FromEdge(int t, int i)
            {
                int a = _m.V[3 * t + i], b = _m.V[3 * t + (i + 1) % 3];
                int other = _m.N[3 * t + i];
                int best = -1; double bestSlope = FlatSlope;
                foreach (int k in new[] { t, other })
                {
                    if (k < 0) continue;
                    int e = EdgeOf(k, a, b);
                    double gx, gy;
                    Gradient(k, out gx, out gy);
                    if (Leaves(k, e, -gx, -gy)) continue;   // desde la arista ese triángulo solo sube: la bajada sale de él
                    double slope = Math.Sqrt(gx * gx + gy * gy);
                    if (slope > bestSlope) { bestSlope = slope; best = k; }
                }
                if (best >= 0) { _t = best; return; }
                AlongEdge(a, b);
            }

            void InTriangle()
            {
                double gx, gy;
                Gradient(_t, out gx, out gy);
                double slope = Math.Sqrt(gx * gx + gy * gy);
                if (slope <= FlatSlope) { Stop(DropEnd.Flat); return; }
                double dx = -gx / slope, dy = -gy / slope;

                // salida: la primera arista que se alcanza avanzando en (dx, dy)
                int exit = -1; double best = double.MaxValue;
                for (int i = 0; i < 3; i++)
                {
                    int a = _m.V[3 * _t + i], b = _m.V[3 * _t + (i + 1) % 3];
                    double nx = _m.Y[b] - _m.Y[a], ny = _m.X[a] - _m.X[b];   // normal exterior (triángulo antihorario)
                    double len = Math.Sqrt(nx * nx + ny * ny);
                    double toward = (dx * nx + dy * ny) / len;
                    if (toward <= 1e-12) continue;
                    double s = (((_m.X[a] - _x) * nx + (_m.Y[a] - _y) * ny) / len) / toward;
                    if (s < best) { best = s; exit = i; }
                }
                if (exit < 0) { Stop(DropEnd.Flat); return; }
                if (best < 0) best = 0;
                double qx = _x + best * dx, qy = _y + best * dy;
                int p = _m.V[3 * _t + exit], q = _m.V[3 * _t + (exit + 1) % 3];

                foreach (int v in new[] { p, q })
                    if (Math.Abs(qx - _m.X[v]) < Snap && Math.Abs(qy - _m.Y[v]) < Snap) { Arrive(v); return; }

                double ex = _m.X[q] - _m.X[p], ey = _m.Y[q] - _m.Y[p];
                double f = ((qx - _m.X[p]) * ex + (qy - _m.Y[p]) * ey) / (ex * ex + ey * ey);
                Add(qx, qy, _m.Z[p] + f * (_m.Z[q] - _m.Z[p]));
                int next = _m.N[3 * _t + exit];
                if (next < 0) { Stop(DropEnd.Border); return; }
                int back = EdgeOf(next, p, q);
                double hx, hy;
                Gradient(next, out hx, out hy);
                // si el siguiente baja alejándose de la arista, se entra en él; si no, las dos caras vierten a la arista
                if (Enters(next, back, -hx, -hy)) _t = next;
                else AlongEdge(p, q);
            }

            /// <summary>Sigue la arista a–b, desde un punto interior de ella, hasta su extremo más bajo.</summary>
            void AlongEdge(int a, int b)
            {
                if (Math.Abs(_m.Z[a] - _m.Z[b]) <= FlatSlope) { Stop(DropEnd.Flat); return; }
                Arrive(_m.Z[a] < _m.Z[b] ? a : b);
            }

            void Arrive(int v)
            {
                Add(_m.X[v], _m.Y[v], _m.Z[v]);
                _v = v;
                _t = -1;
                if (_border[v]) Stop(DropEnd.Border);
            }

            /// <summary>En un vértice: la bajada más fuerte entre las caras que la contienen y las aristas.</summary>
            void AtVertex()
            {
                int v = _v;
                double bestSlope = FlatSlope;
                int bestFace = -1, bestVertex = -1;
                bool level = false;
                foreach (int t in _m.TrianglesAround(v))
                {
                    int i = _m.IndexOf(t, v);
                    int a = _m.V[3 * t + (i + 1) % 3], b = _m.V[3 * t + (i + 2) % 3];
                    double gx, gy;
                    Gradient(t, out gx, out gy);
                    double slope = Math.Sqrt(gx * gx + gy * gy);
                    if (slope > bestSlope)
                    {
                        // la bajada cae estrictamente dentro del ángulo que el triángulo abre en el vértice
                        double ax = _m.X[a] - _m.X[v], ay = _m.Y[a] - _m.Y[v], bx = _m.X[b] - _m.X[v], by = _m.Y[b] - _m.Y[v];
                        double eps = 1e-9 * slope;
                        if (ax * -gy - ay * -gx > eps * Math.Sqrt(ax * ax + ay * ay) && -gx * by - -gy * bx > eps * Math.Sqrt(bx * bx + by * by))
                        {
                            bestSlope = slope; bestFace = t; bestVertex = -1;
                        }
                    }
                    foreach (int w in new[] { a, b })
                    {
                        double drop = _m.Z[v] - _m.Z[w];
                        if (Math.Abs(drop) <= FlatSlope) level = true;
                        double wx = _m.X[w] - _m.X[v], wy = _m.Y[w] - _m.Y[v];
                        double s = drop / Math.Sqrt(wx * wx + wy * wy);
                        if (s > bestSlope * (1 + 1e-12)) { bestSlope = s; bestVertex = w; bestFace = -1; }
                    }
                }
                if (bestVertex >= 0) { Arrive(bestVertex); return; }
                if (bestFace >= 0) { _t = bestFace; _v = -1; return; }
                Stop(level ? DropEnd.Flat : DropEnd.Pit);
            }

            int EdgeOf(int t, int a, int b)
            {
                for (int i = 0; i < 3; i++)
                {
                    int p = _m.V[3 * t + i], q = _m.V[3 * t + (i + 1) % 3];
                    if ((p == a && q == b) || (p == b && q == a)) return i;
                }
                throw new SurfaceException("Triangulación inconsistente al seguir la gota.");
            }

            /// <summary>Componente de (dx, dy) hacia fuera del triángulo por su arista i, relativa a la longitud de (dx, dy).</summary>
            double Outward(int t, int i, double dx, double dy)
            {
                int a = _m.V[3 * t + i], b = _m.V[3 * t + (i + 1) % 3];
                double nx = _m.Y[b] - _m.Y[a], ny = _m.X[a] - _m.X[b];
                double len = Math.Sqrt(nx * nx + ny * ny) * Math.Sqrt(dx * dx + dy * dy);
                return len == 0 ? 0 : (dx * nx + dy * ny) / len;
            }

            bool Leaves(int t, int i, double dx, double dy) { return Outward(t, i, dx, dy) > 1e-9; }

            bool Enters(int t, int i, double dx, double dy) { return Outward(t, i, dx, dy) < -1e-9; }

            void Gradient(int t, out double gx, out double gy)
            {
                int a = _m.V[3 * t], b = _m.V[3 * t + 1], c = _m.V[3 * t + 2];
                double x1 = _m.X[b] - _m.X[a], y1 = _m.Y[b] - _m.Y[a], z1 = _m.Z[b] - _m.Z[a];
                double x2 = _m.X[c] - _m.X[a], y2 = _m.Y[c] - _m.Y[a], z2 = _m.Z[c] - _m.Z[a];
                double det = x1 * y2 - x2 * y1;
                if (det == 0) { gx = gy = 0; return; }
                gx = (z1 * y2 - z2 * y1) / det;
                gy = (x1 * z2 - x2 * z1) / det;
            }

            double PlaneZ(int t, double x, double y)
            {
                double gx, gy;
                Gradient(t, out gx, out gy);
                int a = _m.V[3 * t];
                return _m.Z[a] + gx * (x - _m.X[a]) + gy * (y - _m.Y[a]);
            }

            void Add(double x, double y, double z)
            {
                _x = x; _y = y;
                if (_res.Path.Count > 0)
                {
                    var last = _res.Path[_res.Path.Count - 1];
                    if (Math.Abs(last.X - x) < Snap && Math.Abs(last.Y - y) < Snap) return;
                }
                _res.Path.Add(new XYZ(x, y, z));
            }

            void Stop(DropEnd why)
            {
                _res.End = why;
                _done = true;
            }
        }
    }
}
