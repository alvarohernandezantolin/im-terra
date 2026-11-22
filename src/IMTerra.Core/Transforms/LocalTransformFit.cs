using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Cálculo de una <see cref="LocalTransform"/> por mínimos cuadrados a partir de pares de puntos (spec 024, RF-1 a RF-3).</summary>
    public static class LocalTransformFit
    {
        /// <summary>Número mínimo de pares: (horizontales, verticales, completos 3D).</summary>
        public static string MinimumText(TransformMethod m)
        {
            switch (m)
            {
                case TransformMethod.Translation2D: return "1 par";
                case TransformMethod.Helmert2D: return "2 pares";
                case TransformMethod.Affine2D: return "3 pares";
                case TransformMethod.Projective2D: return "4 pares";
                case TransformMethod.Translation3D: return "1 par 3D";
                case TransformMethod.Helmert3D: return "3 pares 3D";
                case TransformMethod.Helmert2DVertical: return "2 pares con X,Y y 1 con Z";
                default: return "2 pares con X,Y y 3 con Z";
            }
        }

        public static LocalTransform Fit(IList<ControlPair> pairs, TransformMethod method)
        {
            if (pairs == null) throw new ArgumentNullException("pairs");
            var t = new LocalTransform(method);
            t.Equations(pairs, out var h, out var v);
            switch (method)
            {
                case TransformMethod.Translation2D:
                    Need(h.Count >= 1, method);
                    MeanShift(h, out t.P[0], out t.P[1]);
                    break;
                case TransformMethod.Helmert2D:
                    Need(h.Count >= 2, method);
                    Helmert2D(h, t.P);
                    break;
                case TransformMethod.Affine2D:
                    Need(h.Count >= 3, method);
                    Affine2D(h, t.P);
                    break;
                case TransformMethod.Projective2D:
                    Need(h.Count >= 4, method);
                    Projective2D(h, t.P);
                    break;
                case TransformMethod.Translation3D:
                    Need(h.Count >= 1 && v.Count >= 1, method);
                    MeanShift(h, out t.P[0], out t.P[1]);
                    t.P[2] = v.Average(p => p.Target.Z - p.Source.Z);
                    break;
                case TransformMethod.Helmert3D:
                    Helmert3D(pairs, h, v, t);
                    break;
                case TransformMethod.Helmert2DVertical:
                    Need(h.Count >= 2 && v.Count >= 1, method);
                    Helmert2D(h, t.P);
                    t.P[4] = v.Average(p => p.Target.Z - p.Source.Z);
                    break;
                default:
                    Need(h.Count >= 2 && v.Count >= 3, method);
                    Helmert2D(h, t.P);
                    Slopes(pairs, v, t.P);
                    break;
            }
            t.Evaluate(pairs);
            return t;
        }

        static void Need(bool ok, TransformMethod m)
        {
            if (!ok) throw new ArgumentException(LocalTransform.DisplayName(m) + " necesita al menos " + MinimumText(m) + " con coordenadas válidas.");
        }

        static void MeanShift(List<ControlPair> h, out double tx, out double ty)
        {
            tx = h.Average(p => p.Target.X - p.Source.X);
            ty = h.Average(p => p.Target.Y - p.Source.Y);
        }

        static void Helmert2D(List<ControlPair> h, double[] P)
        {
            int n = h.Count;
            double sx = h.Average(p => p.Source.X), sy = h.Average(p => p.Source.Y), tx = h.Average(p => p.Target.X), ty = h.Average(p => p.Target.Y);
            double num1 = 0, num2 = 0, den = 0;
            foreach (var p in h)
            {
                double x = p.Source.X - sx, y = p.Source.Y - sy, X = p.Target.X - tx, Y = p.Target.Y - ty;
                num1 += x * X + y * Y; num2 += x * Y - y * X; den += x * x + y * y;
            }
            if (den <= 0) throw new InvalidOperationException("Los puntos origen son coincidentes.");
            double a = num1 / den, b = num2 / den;
            double s = Math.Sqrt(a * a + b * b);
            if (s < 1e-15) throw new InvalidOperationException("El valor de la escala es 0: los puntos destino son coincidentes.");
            P[2] = s; P[3] = Math.Atan2(b, a);
            P[0] = tx - (a * sx - b * sy); P[1] = ty - (b * sx + a * sy);
        }

        static void Affine2D(List<ControlPair> h, double[] P)
        {
            double sx = h.Average(p => p.Source.X), sy = h.Average(p => p.Source.Y), tx = h.Average(p => p.Target.X), ty = h.Average(p => p.Target.Y);
            double sxx = 0, sxy = 0, syy = 0, sxX = 0, syX = 0, sxY = 0, syY = 0;
            foreach (var p in h)
            {
                double x = p.Source.X - sx, y = p.Source.Y - sy, X = p.Target.X - tx, Y = p.Target.Y - ty;
                sxx += x * x; sxy += x * y; syy += y * y; sxX += x * X; syX += y * X; sxY += x * Y; syY += y * Y;
            }
            double det = sxx * syy - sxy * sxy;
            if (Math.Abs(det) < 1e-12 * Math.Max(1, sxx * syy)) throw new InvalidOperationException("Los puntos origen están alineados o son coincidentes; use Helmert 2D.");
            P[0] = (sxX * syy - syX * sxy) / det; P[1] = (syX * sxx - sxX * sxy) / det;
            P[3] = (sxY * syy - syY * sxy) / det; P[4] = (syY * sxx - sxY * sxy) / det;
            P[2] = tx - (P[0] * sx + P[1] * sy); P[5] = ty - (P[3] * sx + P[4] * sy);
        }

        static void Projective2D(List<ControlPair> h, double[] P)
        {
            int n = h.Count;
            double cxs = h.Average(p => p.Source.X), cys = h.Average(p => p.Source.Y), cxt = h.Average(p => p.Target.X), cyt = h.Average(p => p.Target.Y);
            double ds = h.Average(p => Math.Sqrt((p.Source.X - cxs) * (p.Source.X - cxs) + (p.Source.Y - cys) * (p.Source.Y - cys)));
            double dt = h.Average(p => Math.Sqrt((p.Target.X - cxt) * (p.Target.X - cxt) + (p.Target.Y - cyt) * (p.Target.Y - cyt)));
            if (ds < 1e-12) throw new InvalidOperationException("Los puntos origen son coincidentes.");
            if (dt < 1e-12) throw new InvalidOperationException("Los puntos destino son coincidentes.");
            double ns = Math.Sqrt(2) / ds, nt = Math.Sqrt(2) / dt;
            var a = new double[2 * n, 8]; var l = new double[2 * n];
            for (int i = 0; i < n; i++)
            {
                double x = (h[i].Source.X - cxs) * ns, y = (h[i].Source.Y - cys) * ns, X = (h[i].Target.X - cxt) * nt, Y = (h[i].Target.Y - cyt) * nt;
                a[2 * i, 0] = x; a[2 * i, 1] = y; a[2 * i, 2] = 1; a[2 * i, 6] = -X * x; a[2 * i, 7] = -X * y; l[2 * i] = X;
                a[2 * i + 1, 3] = x; a[2 * i + 1, 4] = y; a[2 * i + 1, 5] = 1; a[2 * i + 1, 6] = -Y * x; a[2 * i + 1, 7] = -Y * y; l[2 * i + 1] = Y;
            }
            var sol = LeastSquares.Solve(a, l, out _);
            if (sol == null) throw new InvalidOperationException("Los puntos origen están alineados: la transformación proyectiva no tiene solución.");
            var hn = new[,] { { sol[0], sol[1], sol[2] }, { sol[3], sol[4], sol[5] }, { sol[6], sol[7], 1 } };
            var ts = new[,] { { ns, 0, -ns * cxs }, { 0, ns, -ns * cys }, { 0, 0, 1 } };
            var tti = new[,] { { 1 / nt, 0, cxt }, { 0, 1 / nt, cyt }, { 0, 0, 1 } };
            var hh = LeastSquares.Mul3(LeastSquares.Mul3(tti, hn), ts);
            if (Math.Abs(hh[2, 2]) < 1e-15) throw new InvalidOperationException("La transformación proyectiva es degenerada.");
            double k = hh[2, 2];
            P[0] = hh[0, 0] / k; P[1] = hh[0, 1] / k; P[2] = hh[0, 2] / k;
            P[3] = hh[1, 0] / k; P[4] = hh[1, 1] / k; P[5] = hh[1, 2] / k;
            P[6] = hh[2, 0] / k; P[7] = hh[2, 1] / k;
        }

        /// <summary>z' = z + Tz + Px·(x − X0) + Py·(y − Y0), con X0, Y0 la coordenada original del primer par usado.</summary>
        static void Slopes(IList<ControlPair> all, List<ControlPair> v, double[] P)
        {
            var first = all.First(p => p.Used);
            double x0 = first.Source.X, y0 = first.Source.Y;
            var a = new double[v.Count, 3]; var l = new double[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                a[i, 0] = 1; a[i, 1] = v[i].Source.X - x0; a[i, 2] = v[i].Source.Y - y0;
                l[i] = v[i].Target.Z - v[i].Source.Z;
            }
            var sol = LeastSquares.Solve(a, l, out _);
            if (sol == null) throw new InvalidOperationException("Los puntos con cota están alineados: no se pueden calcular las pendientes.");
            P[4] = sol[0]; P[5] = sol[1]; P[6] = sol[2]; P[7] = x0; P[8] = y0;
        }

        // ---------------------------------------------------------------- Helmert 3D

        static void Helmert3D(IList<ControlPair> pairs, List<ControlPair> h, List<ControlPair> v, LocalTransform t)
        {
            var full = pairs.Where(p => p.Used && p.Control == ControlUse.Full && !double.IsNaN(p.Source.Z) && !double.IsNaN(p.Target.Z)).ToList();
            if (full.Count < 3) throw new ArgumentException("Helmert 3D necesita al menos 3 pares 3D con X, Y y Z.");
            int n = full.Count;
            double csx = full.Average(p => p.Source.X), csy = full.Average(p => p.Source.Y), csz = full.Average(p => p.Source.Z);
            double ctx = full.Average(p => p.Target.X), cty = full.Average(p => p.Target.Y), ctz = full.Average(p => p.Target.Z);
            double sxx = 0, sxy = 0, sxz = 0, syx = 0, syy = 0, syz = 0, szx = 0, szy = 0, szz = 0, den = 0;
            foreach (var p in full)
            {
                double ax = p.Source.X - csx, ay = p.Source.Y - csy, az = p.Source.Z - csz, bx = p.Target.X - ctx, by = p.Target.Y - cty, bz = p.Target.Z - ctz;
                sxx += ax * bx; sxy += ax * by; sxz += ax * bz; syx += ay * bx; syy += ay * by; syz += ay * bz; szx += az * bx; szy += az * by; szz += az * bz;
                den += ax * ax + ay * ay + az * az;
            }
            if (den <= 1e-12) throw new InvalidOperationException("Los puntos origen son coincidentes.");
            // Horn (1987): cuaternión del mayor autovalor
            var nm = new[,] {
                { sxx + syy + szz, syz - szy, szx - sxz, sxy - syx },
                { syz - szy, sxx - syy - szz, sxy + syx, szx + sxz },
                { szx - sxz, sxy + syx, -sxx + syy - szz, syz + szy },
                { sxy - syx, szx + sxz, syz + szy, -sxx - syy + szz } };
            var ev = LeastSquares.EigenSymmetric(nm, out var vec);
            int best = 0;
            for (int i = 1; i < 4; i++) if (ev[i] > ev[best]) best = i;
            double q0 = vec[0, best], qx = vec[1, best], qy = vec[2, best], qz = vec[3, best];
            var r = new[,] {
                { q0 * q0 + qx * qx - qy * qy - qz * qz, 2 * (qx * qy - q0 * qz), 2 * (qx * qz + q0 * qy) },
                { 2 * (qx * qy + q0 * qz), q0 * q0 - qx * qx + qy * qy - qz * qz, 2 * (qy * qz - q0 * qx) },
                { 2 * (qx * qz - q0 * qy), 2 * (qy * qz + q0 * qx), q0 * q0 - qx * qx - qy * qy + qz * qz } };
            double num = 0;
            foreach (var p in full)
            {
                double ax = p.Source.X - csx, ay = p.Source.Y - csy, az = p.Source.Z - csz, bx = p.Target.X - ctx, by = p.Target.Y - cty, bz = p.Target.Z - ctz;
                num += bx * (r[0, 0] * ax + r[0, 1] * ay + r[0, 2] * az) + by * (r[1, 0] * ax + r[1, 1] * ay + r[1, 2] * az) + bz * (r[2, 0] * ax + r[2, 1] * ay + r[2, 2] * az);
            }
            double s = num / den;
            if (s < 1e-15) throw new InvalidOperationException("El valor de la escala es 0.");
            LocalTransform.RotationAngles(r, out double wx, out double wy, out double wz);
            var P = t.P;
            P[3] = wx; P[4] = wy; P[5] = wz; P[6] = s;
            P[0] = ctx - s * (r[0, 0] * csx + r[0, 1] * csy + r[0, 2] * csz);
            P[1] = cty - s * (r[1, 0] * csx + r[1, 1] * csy + r[1, 2] * csz);
            P[2] = ctz - s * (r[2, 0] * csx + r[2, 1] * csy + r[2, 2] * csz);

            // refinamiento por mínimos cuadrados con todas las ecuaciones (pares con control H o V incluidos)
            bool converged = false;
            double last = double.MaxValue;
            for (int it = 0; it < 50 && !converged; it++)
            {
                var res = t.Residuals(h, v);
                var j = t.Jacobian(h, v);
                var dx = LeastSquares.Solve(j, res, out _);
                if (dx == null) throw new InvalidOperationException("Helmert 3D: el sistema no tiene solución (puntos alineados o insuficientes).");
                double maxd = 0;
                for (int i = 0; i < 7; i++)
                {
                    if (double.IsNaN(dx[i]) || double.IsInfinity(dx[i])) throw new InvalidOperationException("El sistema no converge.");
                    P[i] -= dx[i];   // el jacobiano es el de los residuos (destino − calculado): el paso de Gauss-Newton lleva el signo opuesto
                    maxd = Math.Max(maxd, Math.Abs(dx[i]) / Math.Max(1, Math.Abs(P[i])));
                }
                last = maxd;
                if (maxd < 1e-13) converged = true;
            }
            if (!converged && last > 1e-9) throw new InvalidOperationException("El sistema no converge.");
        }
    }
}
