using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Líneas de máxima pendiente (del pie a la coronación) repartidas por la superficie, para etiquetar
    /// curvas de nivel en columnas como se hace a mano. Cada línea se traza desde una semilla hacia arriba y
    /// hacia abajo siguiendo el gradiente, y se detiene en terreno llano, al salir de la zona o al acercarse
    /// a otra línea (separación mínima = la mitad de la separación pedida), así quedan uniformemente repartidas.
    /// </summary>
    public static class FlowLines
    {
        public sealed class Options
        {
            /// <summary>Separación entre líneas (m).</summary>
            public double Spacing = 100;
            /// <summary>Paso de integración (m). 0 = automático (Spacing / 40, entre 0,5 y 3 m).</summary>
            public double Step = 0;
            /// <summary>Base de las diferencias finitas del gradiente (m): suaviza el ruido de los modelos del terreno de dron.</summary>
            public double GradientBase = 3;
            /// <summary>Pendiente (%) por debajo de la cual el terreno es llano y la línea se detiene.</summary>
            public double MinSlopePercent = 2;
            /// <summary>Longitud mínima de una línea (m). 0 = la separación.</summary>
            public double MinLength = 0;
            /// <summary>Fracción de la separación a la que una línea se detiene al acercarse a otra.</summary>
            public double StopFraction = 0.5;
            /// <summary>Anchura máxima de una berma o plataforma que la línea salta para seguir por el talud siguiente (m). 0 = la separación.</summary>
            public double MaxHop = 0;
        }

        /// <summary>Líneas dentro de la extensión dada (y del polígono, si lo hay), ordenadas de pie a coronación.</summary>
        public static List<List<XYZ>> Trace(ISurface s, Bounds2 area, Options o, IList<XYZ> polygon = null)
        {
            var res = new List<List<XYZ>>();
            Filled = 0;
            if (s == null || area.IsEmpty || o.Spacing <= 0) return res;
            double sep = o.Spacing, step = o.Step > 0 ? o.Step : Math.Max(0.5, Math.Min(3, sep / 40));
            // Columnas cortas también valen (taludes entre bermas): basta con que crucen unas pocas curvas
            double stopDist = sep * o.StopFraction, minLen = o.MinLength > 0 ? o.MinLength : Math.Max(8, sep / 5);
            var cellSize = Math.Max(stopDist, step);
            var hash = new Dictionary<long, List<XYZ>>();

            bool Inside(double x, double y) =>
                area.Contains(x, y) && (polygon == null || polygon.Count < 3 || SpotPlanner.PointInPolygon(polygon, x, y));

            long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

            bool NearOthers(double x, double y, double d)
            {
                int ci = (int)Math.Floor(x / cellSize), cj = (int)Math.Floor(y / cellSize);
                int r = (int)Math.Ceiling(d / cellSize);
                for (int a = -r; a <= r; a++)
                    for (int b = -r; b <= r; b++)
                        if (hash.TryGetValue(Key(ci + a, cj + b), out var l))
                            foreach (var q in l)
                                if ((q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y) < d * d) return true;
                return false;
            }

            // Semillas en una malla al tresbolillo; primero las del centro de la zona
            var seeds = new List<XYZ>();
            int row = 0;
            for (double y = area.MinY + sep / 2; y < area.MaxY; y += sep * 0.866, row++)
                for (double x = area.MinX + (row % 2 == 0 ? sep / 2 : sep); x < area.MaxX; x += sep)
                    if (Inside(x, y)) seeds.Add(new XYZ(x, y, 0));
            double cx = (area.MinX + area.MaxX) / 2, cy = (area.MinY + area.MaxY) / 2;
            seeds.Sort((a, b) => ((a.X - cx) * (a.X - cx) + (a.Y - cy) * (a.Y - cy)).CompareTo((b.X - cx) * (b.X - cx) + (b.Y - cy) * (b.Y - cy)));

            // Cola de semillas: primero las que proponen las líneas ya trazadas (a una separación a cada lado),
            // después las de la malla; así las columnas quedan seguidas y a distancia uniforme
            var queue = new LinkedList<XYZ>(seeds);
            while (queue.Count > 0)
            {
                var seed = queue.First.Value;
                queue.RemoveFirst();
                if (!Inside(seed.X, seed.Y) || NearOthers(seed.X, seed.Y, sep * 0.6)) continue;
                if (!Gradient(s, seed.X, seed.Y, o.GradientBase, out _, out _, out double sl) || sl < o.MinSlopePercent) continue;
                var up = Walk(s, seed, +1, step, o, Inside, NearOthers, stopDist);
                var down = Walk(s, seed, -1, step, o, Inside, NearOthers, stopDist);
                var line = new List<XYZ>();
                for (int k = down.Count - 1; k >= 1; k--) line.Add(down[k]); // del pie...
                line.AddRange(up);                                          // ...a la coronación
                if (line.Count < 2 || RasterOps.Length(line) < minLen) continue;
                res.Add(line);
                foreach (var p in line)
                {
                    long k = Key((int)Math.Floor(p.X / cellSize), (int)Math.Floor(p.Y / cellSize));
                    if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<XYZ>();
                    l.Add(p);
                }
                // Semillas vecinas: a una separación a cada lado, cada media separación a lo largo de la línea
                double acc = 0;
                for (int k = 1; k < line.Count; k++)
                {
                    double dx = line[k].X - line[k - 1].X, dy = line[k].Y - line[k - 1].Y, d = Math.Sqrt(dx * dx + dy * dy);
                    acc += d;
                    if (acc < sep / 2 || d < 1e-9) continue;
                    acc = 0;
                    double nx = -dy / d, ny = dx / d;
                    queue.AddFirst(new XYZ(line[k].X + nx * sep, line[k].Y + ny * sep, 0));
                    queue.AddFirst(new XYZ(line[k].X - nx * sep, line[k].Y - ny * sep, 0));
                }
            }
            // Relleno: zonas con pendiente apreciable que han quedado sin columna (líneas cortas que bloquean la
            // siembra, taludes largos entre bermas...). Se siembra en una malla fina y se deja acercar algo más.
            double fillStep = sep / 2, fillStop = sep * 0.35;
            var fill = new List<XYZ>();
            for (double y = area.MinY + fillStep / 2; y < area.MaxY; y += fillStep)
                for (double x = area.MinX + fillStep / 2; x < area.MaxX; x += fillStep)
                    if (Inside(x, y) && Gradient(s, x, y, o.GradientBase, out _, out _, out double fsl) && fsl >= Math.Max(10, o.MinSlopePercent * 5))
                        fill.Add(new XYZ(x, y, fsl));
            fill.Sort((a, b) => b.Z.CompareTo(a.Z)); // primero lo más inclinado
            foreach (var seed in fill)
            {
                if (NearOthers(seed.X, seed.Y, sep * 0.6)) continue;
                var up = Walk(s, seed, +1, step, o, Inside, NearOthers, fillStop);
                var down = Walk(s, seed, -1, step, o, Inside, NearOthers, fillStop);
                var line = new List<XYZ>();
                for (int k = down.Count - 1; k >= 1; k--) line.Add(down[k]);
                line.AddRange(up);
                if (line.Count < 2 || RasterOps.Length(line) < minLen) continue;
                res.Add(line);
                Filled++;
                foreach (var p in line)
                {
                    long k = Key((int)Math.Floor(p.X / cellSize), (int)Math.Floor(p.Y / cellSize));
                    if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<XYZ>();
                    l.Add(p);
                }
            }
            return res;
        }

        /// <summary>Columnas añadidas en la pasada de relleno de la última llamada (diagnóstico).</summary>
        [ThreadStatic] public static int Filled;

        /// <summary>Recorrido desde la semilla subiendo (+1) o bajando (-1) por la máxima pendiente (Runge-Kutta 2).</summary>
        static List<XYZ> Walk(ISurface s, XYZ seed, int dir, double step, Options o, Func<double, double, bool> inside,
            Func<double, double, double, bool> nearOthers, double stopDist)
        {
            var pts = new List<XYZ>();
            if (!s.TryGetZ(seed.X, seed.Y, out double z0)) return pts;
            pts.Add(new XYZ(seed.X, seed.Y, z0));
            double px = seed.X, py = seed.Y, lastUx = 0, lastUy = 0;
            int maxSteps = (int)(20000 / step);
            double hopMax = o.MaxHop > 0 ? o.MaxHop : stopDist * 2;
            for (int n = 0; n < maxSteps; n++)
            {
                if (!Gradient(s, px, py, o.GradientBase, out double gx, out double gy, out double slope)) break;
                if (slope < o.MinSlopePercent)
                {
                    // Berma o plataforma: se cruza en línea recta hasta el talud siguiente (si lo hay en el mismo sentido)
                    if (n == 0 || !Hop(s, ref px, ref py, lastUx, lastUy, dir, step, hopMax, o, inside, nearOthers, stopDist, pts)) break;
                    continue;
                }
                double g = Math.Sqrt(gx * gx + gy * gy), ux = dir * gx / g, uy = dir * gy / g;
                // Punto medio (RK2) para seguir bien las curvas de la ladera
                double mx = px + ux * step / 2, my = py + uy * step / 2;
                if (!Gradient(s, mx, my, o.GradientBase, out double gx2, out double gy2, out _)) break;
                double g2 = Math.Sqrt(gx2 * gx2 + gy2 * gy2);
                if (g2 < 1e-12) break;
                ux = dir * gx2 / g2; uy = dir * gy2 / g2;
                // Vaguadas y divisorias: si la dirección da la vuelta, la línea termina
                if (n > 0 && ux * lastUx + uy * lastUy < 0.3) break;
                double nx = px + ux * step, ny = py + uy * step;
                if (!inside(nx, ny) || !s.TryGetZ(nx, ny, out double nz)) break;
                if (nearOthers(nx, ny, stopDist)) break;
                pts.Add(new XYZ(nx, ny, nz));
                px = nx; py = ny; lastUx = ux; lastUy = uy;
            }
            return pts;
        }

        /// <summary>
        /// Cruza una zona llana avanzando en la última dirección hasta encontrar pendiente que siga subiendo (o bajando);
        /// añade el punto de llegada. false si no hay talud a menos de <paramref name="hopMax"/> m.
        /// </summary>
        static bool Hop(ISurface s, ref double px, ref double py, double ux, double uy, int dir, double step, double hopMax, Options o,
            Func<double, double, bool> inside, Func<double, double, double, bool> nearOthers, double stopDist, List<XYZ> pts)
        {
            if (!s.TryGetZ(px, py, out double z0)) return false;
            for (double h = step; h <= hopMax; h += step)
            {
                double x = px + ux * h, y = py + uy * h;
                if (!inside(x, y) || nearOthers(x, y, stopDist) || !s.TryGetZ(x, y, out double z)) return false;
                if (!Gradient(s, x, y, o.GradientBase, out double gx, out double gy, out double sl) || sl < o.MinSlopePercent * 3) continue;
                double g = Math.Sqrt(gx * gx + gy * gy);
                // El talud siguiente debe ir en el mismo sentido (seguir subiendo o bajando) y en dirección parecida
                if ((dir * gx / g) * ux + (dir * gy / g) * uy < 0.5 || dir * (z - z0) < -0.5) return false;
                px = x; py = y;
                pts.Add(new XYZ(x, y, z));
                return true;
            }
            return false;
        }

        /// <summary>Gradiente (dz/dx, dz/dy) por diferencias centradas con base h, y pendiente en %.</summary>
        public static bool Gradient(ISurface s, double x, double y, double h, out double gx, out double gy, out double slopePercent)
        {
            gx = gy = slopePercent = 0;
            if (!s.TryGetZ(x + h, y, out double ze) || !s.TryGetZ(x - h, y, out double zw) ||
                !s.TryGetZ(x, y + h, out double zn) || !s.TryGetZ(x, y - h, out double zs)) return false;
            gx = (ze - zw) / (2 * h);
            gy = (zn - zs) / (2 * h);
            slopePercent = 100 * Math.Sqrt(gx * gx + gy * gy);
            return true;
        }
    }
}
