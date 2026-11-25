using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Lista plana de triángulos de una superficie (spec 023): los vértices del triángulo <c>i</c> son los índices <c>3i, 3i+1, 3i+2</c>
    /// de <see cref="X"/>, <see cref="Y"/> y <see cref="Z"/>. Es la entrada de los mapas de pendientes, orientaciones y flechas.
    /// </summary>
    public sealed class TerrainTriangles
    {
        public readonly double[] X, Y, Z;
        public int Count => X.Length / 3;

        public TerrainTriangles(double[] x, double[] y, double[] z)
        {
            if (x.Length != y.Length || x.Length != z.Length || x.Length % 3 != 0) throw new ArgumentException("Los vértices deben ser un múltiplo de tres.");
            X = x; Y = y; Z = z;
        }

        /// <summary>Los triángulos de una triangulación (TIN).</summary>
        public static TerrainTriangles From(Tin tin)
        {
            if (tin == null) throw new ArgumentNullException(nameof(tin));
            int n = tin.TriangleCount;
            var x = new double[3 * n]; var y = new double[3 * n]; var z = new double[3 * n];
            for (int i = 0; i < 3 * n; i++)
            {
                int v = tin.T[i];
                x[i] = tin.X[v]; y[i] = tin.Y[v]; z[i] = tin.Z[v];
            }
            return new TerrainTriangles(x, y, z);
        }

        /// <summary>
        /// Los triángulos de una malla: cada celda de cuatro nodos válidos se divide en dos por la diagonal noroeste-sureste
        /// (diseño propio: el programa de referencia no se observó para las pendientes de una malla). Las celdas con algún nodo sin dato no dan triángulos.
        /// </summary>
        public static TerrainTriangles From(GridDem g)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            int nc = g.Cols, nr = g.Rows;
            var xs = new System.Collections.Generic.List<double>(); var ys = new System.Collections.Generic.List<double>(); var zs = new System.Collections.Generic.List<double>();
            for (int r = 0; r < nr - 1; r++)
                for (int c = 0; c < nc - 1; c++)
                {
                    float a = g.Data[r * nc + c], b = g.Data[r * nc + c + 1], d = g.Data[(r + 1) * nc + c + 1], e = g.Data[(r + 1) * nc + c];
                    if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(d) || float.IsNaN(e)) continue;
                    double xw = g.CellX(c), xe = g.CellX(c + 1), yn = g.CellY(r), ys_ = g.CellY(r + 1);
                    // NO, NE, SE  y  NO, SE, SO
                    Add(xs, ys, zs, xw, yn, a, xe, yn, b, xe, ys_, d);
                    Add(xs, ys, zs, xw, yn, a, xe, ys_, d, xw, ys_, e);
                }
            return new TerrainTriangles(xs.ToArray(), ys.ToArray(), zs.ToArray());
        }

        static void Add(System.Collections.Generic.List<double> xs, System.Collections.Generic.List<double> ys, System.Collections.Generic.List<double> zs,
            double x1, double y1, double z1, double x2, double y2, double z2, double x3, double y3, double z3)
        {
            xs.Add(x1); ys.Add(y1); zs.Add(z1); xs.Add(x2); ys.Add(y2); zs.Add(z2); xs.Add(x3); ys.Add(y3); zs.Add(z3);
        }

        public static TerrainTriangles From(ISurface s)
        {
            if (s is Tin t) return From(t);
            if (s is GridDem g) return From(g);
            throw new NotSupportedException("Superficie no admitida para los mapas por triángulo.");
        }

        /// <summary>
        /// Normal del plano del triángulo <paramref name="i"/> orientada hacia arriba (nz ≥ 0). Devuelve falso si el triángulo es degenerado
        /// (área nula en planta y en alzado).
        /// </summary>
        public bool Normal(int i, out double nx, out double ny, out double nz)
        {
            int k = 3 * i;
            double ux = X[k + 1] - X[k], uy = Y[k + 1] - Y[k], uz = Z[k + 1] - Z[k];
            double vx = X[k + 2] - X[k], vy = Y[k + 2] - Y[k], vz = Z[k + 2] - Z[k];
            nx = uy * vz - uz * vy; ny = uz * vx - ux * vz; nz = ux * vy - uy * vx;
            if (nz < 0) { nx = -nx; ny = -ny; nz = -nz; }
            return nx != 0 || ny != 0 || nz != 0;
        }

        /// <summary>Pendiente (gradiente) que se da a un triángulo vertical: finita pero enorme, para que quede fuera de cualquier paleta.</summary>
        public const double VerticalGradient = 1e12;

        /// <summary>
        /// Gradiente del plano (dz/dx, dz/dy). Un triángulo vertical (nz = 0) da un gradiente de ±<see cref="VerticalGradient"/> en la dirección
        /// de su normal horizontal; uno degenerado (área nula), falso.
        /// </summary>
        public bool Gradient(int i, out double gx, out double gy)
        {
            gx = gy = 0;
            if (!Normal(i, out double nx, out double ny, out double nz)) return false;
            if (nz == 0)
            {
                double l = Math.Sqrt(nx * nx + ny * ny);
                gx = -VerticalGradient * nx / l; gy = -VerticalGradient * ny / l;
                return true;
            }
            gx = -nx / nz; gy = -ny / nz;
            return true;
        }

        public void Centroid(int i, out double x, out double y, out double z)
        {
            int k = 3 * i;
            x = (X[k] + X[k + 1] + X[k + 2]) / 3; y = (Y[k] + Y[k + 1] + Y[k + 2]) / 3; z = (Z[k] + Z[k + 1] + Z[k + 2]) / 3;
        }
    }
}
