using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Transformación de coordenadas local (spec 024): método, parámetros, estadísticos del ajuste y pares de control.
    /// Convención (D-B): ángulos antihorarios con 0 en el Este; Helmert 2D: x' = S·cosθ·x − S·senθ·y + Tx, y' = S·senθ·x + S·cosθ·y + Ty.
    /// Helmert 3D (D-C): x' = S·M·x + T con M = Rx(ω)·Ry(φ)·Rz(κ).
    /// </summary>
    public sealed class LocalTransform
    {
        public TransformMethod Method;
        /// <summary>Parámetros según <see cref="ParameterNames"/>.</summary>
        public double[] P;
        /// <summary>Desviación estándar de cada parámetro libre (0 si no hay redundancia).</summary>
        public double[] StdDev;
        /// <summary>Ecuaciones − incógnitas del ajuste (≤ 0 = sin redundancia).</summary>
        public int Redundancy;
        /// <summary>Error cuadrático medio horizontal, vertical y global (ver spec 024, RF-3).</summary>
        public double MseH, MseV, Mse3D;
        public double MaxResX, MaxResY, MaxResZ;
        public string MaxResXName = "", MaxResYName = "", MaxResZName = "";
        public List<ControlPair> Pairs = new List<ControlPair>();

        public LocalTransform(TransformMethod method)
        {
            Method = method;
            P = new double[ParameterCount(method)];
            StdDev = new double[P.Length];
            switch (method)
            {
                case TransformMethod.Helmert2D: P[2] = 1; break;
                case TransformMethod.Affine2D: P[0] = 1; P[4] = 1; break;
                case TransformMethod.Helmert3D: P[6] = 1; break;
                case TransformMethod.Helmert2DVertical:
                case TransformMethod.Helmert2DVerticalSlopes: P[2] = 1; break;
            }
        }

        public static int ParameterCount(TransformMethod m)
        {
            switch (m)
            {
                case TransformMethod.Translation2D: return 2;
                case TransformMethod.Helmert2D: return 4;
                case TransformMethod.Affine2D: return 6;
                case TransformMethod.Projective2D: return 8;
                case TransformMethod.Translation3D: return 3;
                case TransformMethod.Helmert3D: return 7;
                case TransformMethod.Helmert2DVertical: return 5;
                default: return 9;   // pendientes: ... Tz, Px, Py, X0, Y0
            }
        }

        /// <summary>Parámetros que se ajustan (los últimos de «pendientes», X0 e Y0, son datos, no incógnitas).</summary>
        public static int FreeCount(TransformMethod m)
        {
            return m == TransformMethod.Helmert2DVerticalSlopes ? 7 : ParameterCount(m);
        }

        public static string[] ParameterNames(TransformMethod m)
        {
            switch (m)
            {
                case TransformMethod.Translation2D: return new[] { "TX", "TY" };
                case TransformMethod.Helmert2D: return new[] { "TX", "TY", "Scale", "Rotation" };
                case TransformMethod.Affine2D: return new[] { "A", "B", "C", "D", "E", "F" };
                case TransformMethod.Projective2D: return new[] { "A1", "B1", "C1", "A2", "B2", "C2", "A3", "B3" };
                case TransformMethod.Translation3D: return new[] { "TX", "TY", "TZ" };
                case TransformMethod.Helmert3D: return new[] { "TX", "TY", "TZ", "RX", "RY", "RZ", "Scale" };
                case TransformMethod.Helmert2DVertical: return new[] { "TX", "TY", "Scale", "Rotation", "TZ" };
                default: return new[] { "TX", "TY", "Scale", "Rotation", "TZ", "PX", "PY", "X0", "Y0" };
            }
        }

        /// <summary>Texto del tipo para la sección <c>[Type]</c> del <c>.NTR</c> (el de Helmert 3D es el del manual).</summary>
        public static string TypeText(TransformMethod m)
        {
            switch (m)
            {
                case TransformMethod.Translation2D: return "2D Translation";
                case TransformMethod.Helmert2D: return "2D Helmert (4-parameter similarity transformation)";
                case TransformMethod.Affine2D: return "2D Affine (6-parameter transformation)";
                case TransformMethod.Projective2D: return "2D Projective (8-parameter transformation)";
                case TransformMethod.Translation3D: return "3D Translation";
                case TransformMethod.Helmert3D: return "3D Helmert (7-parameter similarity transformation)";
                case TransformMethod.Helmert2DVertical: return "2D Helmert + vertical shift";
                default: return "2D Helmert + vertical shift and slopes";
            }
        }

        public static string DisplayName(TransformMethod m)
        {
            switch (m)
            {
                case TransformMethod.Translation2D: return "Traslaciones 2D";
                case TransformMethod.Helmert2D: return "Helmert 2D";
                case TransformMethod.Affine2D: return "Afín 2D";
                case TransformMethod.Projective2D: return "Proyectiva 2D";
                case TransformMethod.Translation3D: return "Traslaciones 3D";
                case TransformMethod.Helmert3D: return "Helmert 3D";
                case TransformMethod.Helmert2DVertical: return "Helmert 2D + desplazamiento vertical";
                default: return "Helmert 2D + desplazamiento vertical y pendientes";
            }
        }

        /// <summary>El método usa la cota (3D o 2D+1D).</summary>
        public bool UsesZ { get { return Method >= TransformMethod.Translation3D; } }

        /// <summary>Semejanza (traslación, giro y escala única): se puede aplicar con una matriz a entidades como círculos o textos.</summary>
        public bool IsSimilarity
        {
            get
            {
                return Method == TransformMethod.Translation2D || Method == TransformMethod.Helmert2D || Method == TransformMethod.Translation3D || Method == TransformMethod.Helmert3D;
            }
        }

        public LocalTransform Clone()
        {
            var t = (LocalTransform)MemberwiseClone();
            t.P = (double[])P.Clone(); t.StdDev = (double[])StdDev.Clone(); t.Pairs = new List<ControlPair>(Pairs);
            return t;
        }

        // ---------------------------------------------------------------- aplicar

        public static double[,] RotationMatrix(double wx, double wy, double wz)
        {
            double sx = Math.Sin(wx), cx = Math.Cos(wx), sy = Math.Sin(wy), cy = Math.Cos(wy), sz = Math.Sin(wz), cz = Math.Cos(wz);
            var rx = new[,] { { 1, 0, 0 }, { 0, cx, -sx }, { 0, sx, cx } };
            var ry = new[,] { { cy, 0, sy }, { 0, 1, 0 }, { -sy, 0, cy } };
            var rz = new[,] { { cz, -sz, 0 }, { sz, cz, 0 }, { 0, 0, 1 } };
            return LeastSquares.Mul3(LeastSquares.Mul3(rx, ry), rz);
        }

        /// <summary>Ángulos ω, φ, κ de M = Rx(ω)·Ry(φ)·Rz(κ).</summary>
        public static void RotationAngles(double[,] m, out double wx, out double wy, out double wz)
        {
            wy = Math.Asin(Math.Max(-1, Math.Min(1, m[0, 2])));
            wx = Math.Atan2(-m[1, 2], m[2, 2]);
            wz = Math.Atan2(-m[0, 1], m[0, 0]);
        }

        public XYZ Apply(XYZ p)
        {
            switch (Method)
            {
                case TransformMethod.Translation2D: return new XYZ(p.X + P[0], p.Y + P[1], p.Z);
                case TransformMethod.Helmert2D:
                    {
                        double a = P[2] * Math.Cos(P[3]), b = P[2] * Math.Sin(P[3]);
                        return new XYZ(a * p.X - b * p.Y + P[0], b * p.X + a * p.Y + P[1], p.Z);
                    }
                case TransformMethod.Affine2D: return new XYZ(P[0] * p.X + P[1] * p.Y + P[2], P[3] * p.X + P[4] * p.Y + P[5], p.Z);
                case TransformMethod.Projective2D:
                    {
                        double w = P[6] * p.X + P[7] * p.Y + 1;
                        return new XYZ((P[0] * p.X + P[1] * p.Y + P[2]) / w, (P[3] * p.X + P[4] * p.Y + P[5]) / w, p.Z);
                    }
                case TransformMethod.Translation3D: return new XYZ(p.X + P[0], p.Y + P[1], p.Z + P[2]);
                case TransformMethod.Helmert3D:
                    {
                        var m = RotationMatrix(P[3], P[4], P[5]); double s = P[6];
                        return new XYZ(s * (m[0, 0] * p.X + m[0, 1] * p.Y + m[0, 2] * p.Z) + P[0],
                                       s * (m[1, 0] * p.X + m[1, 1] * p.Y + m[1, 2] * p.Z) + P[1],
                                       s * (m[2, 0] * p.X + m[2, 1] * p.Y + m[2, 2] * p.Z) + P[2]);
                    }
                default:
                    {
                        double a = P[2] * Math.Cos(P[3]), b = P[2] * Math.Sin(P[3]);
                        double z = p.Z + P[4];
                        if (Method == TransformMethod.Helmert2DVerticalSlopes) z += P[5] * (p.X - P[7]) + P[6] * (p.Y - P[8]);
                        return new XYZ(a * p.X - b * p.Y + P[0], b * p.X + a * p.Y + P[1], z);
                    }
            }
        }

        public XYZ ApplyInverse(XYZ q)
        {
            switch (Method)
            {
                case TransformMethod.Translation2D: return new XYZ(q.X - P[0], q.Y - P[1], q.Z);
                case TransformMethod.Translation3D: return new XYZ(q.X - P[0], q.Y - P[1], q.Z - P[2]);
                case TransformMethod.Affine2D:
                    {
                        double det = P[0] * P[4] - P[1] * P[3];
                        double dx = q.X - P[2], dy = q.Y - P[5];
                        return new XYZ((P[4] * dx - P[1] * dy) / det, (-P[3] * dx + P[0] * dy) / det, q.Z);
                    }
                case TransformMethod.Projective2D:
                    {
                        var h = new[,] { { P[0], P[1], P[2] }, { P[3], P[4], P[5] }, { P[6], P[7], 1 } };
                        var inv = LeastSquares.Invert(h, out bool sing);
                        if (sing) return new XYZ(double.NaN, double.NaN, q.Z);
                        double w = inv[2, 0] * q.X + inv[2, 1] * q.Y + inv[2, 2];
                        return new XYZ((inv[0, 0] * q.X + inv[0, 1] * q.Y + inv[0, 2]) / w, (inv[1, 0] * q.X + inv[1, 1] * q.Y + inv[1, 2]) / w, q.Z);
                    }
                case TransformMethod.Helmert3D:
                    {
                        var m = RotationMatrix(P[3], P[4], P[5]); double s = P[6];
                        double dx = (q.X - P[0]) / s, dy = (q.Y - P[1]) / s, dz = (q.Z - P[2]) / s;
                        return new XYZ(m[0, 0] * dx + m[1, 0] * dy + m[2, 0] * dz, m[0, 1] * dx + m[1, 1] * dy + m[2, 1] * dz, m[0, 2] * dx + m[1, 2] * dy + m[2, 2] * dz);
                    }
                default:   // Helmert 2D y sus variantes verticales
                    {
                        double c = Math.Cos(P[3]), sn = Math.Sin(P[3]), s = P[2];
                        double dx = q.X - P[0], dy = q.Y - P[1];
                        double x = (c * dx + sn * dy) / s, y = (-sn * dx + c * dy) / s;
                        double z = q.Z;
                        if (Method == TransformMethod.Helmert2DVertical || Method == TransformMethod.Helmert2DVerticalSlopes) z -= P[4];
                        if (Method == TransformMethod.Helmert2DVerticalSlopes) z -= P[5] * (x - P[7]) + P[6] * (y - P[8]);
                        return new XYZ(x, y, z);
                    }
            }
        }

        /// <summary>Transformación inversa con los mismos tipos de parámetros (los estadísticos se calculan con los pares intercambiados).</summary>
        public LocalTransform Inverse()
        {
            var r = new LocalTransform(Method);
            switch (Method)
            {
                case TransformMethod.Translation2D:
                case TransformMethod.Translation3D:
                    for (int i = 0; i < P.Length; i++) r.P[i] = -P[i];
                    break;
                case TransformMethod.Affine2D:
                    {
                        double det = P[0] * P[4] - P[1] * P[3];
                        r.P[0] = P[4] / det; r.P[1] = -P[1] / det; r.P[3] = -P[3] / det; r.P[4] = P[0] / det;
                        r.P[2] = -(r.P[0] * P[2] + r.P[1] * P[5]); r.P[5] = -(r.P[3] * P[2] + r.P[4] * P[5]);
                        break;
                    }
                case TransformMethod.Projective2D:
                    {
                        var h = new[,] { { P[0], P[1], P[2] }, { P[3], P[4], P[5] }, { P[6], P[7], 1 } };
                        var inv = LeastSquares.Invert(h, out bool sing);
                        if (sing) throw new InvalidOperationException("La transformación proyectiva no es invertible.");
                        double k = inv[2, 2];
                        r.P[0] = inv[0, 0] / k; r.P[1] = inv[0, 1] / k; r.P[2] = inv[0, 2] / k;
                        r.P[3] = inv[1, 0] / k; r.P[4] = inv[1, 1] / k; r.P[5] = inv[1, 2] / k;
                        r.P[6] = inv[2, 0] / k; r.P[7] = inv[2, 1] / k;
                        break;
                    }
                case TransformMethod.Helmert3D:
                    {
                        var m = RotationMatrix(P[3], P[4], P[5]); double s = P[6];
                        var mt = new double[3, 3];
                        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) mt[i, j] = m[j, i];
                        RotationAngles(mt, out r.P[3], out r.P[4], out r.P[5]);
                        r.P[6] = 1 / s;
                        for (int i = 0; i < 3; i++) r.P[i] = -(mt[i, 0] * P[0] + mt[i, 1] * P[1] + mt[i, 2] * P[2]) / s;
                        break;
                    }
                default:
                    {
                        double c = Math.Cos(P[3]), sn = Math.Sin(P[3]), s = P[2];
                        r.P[2] = 1 / s; r.P[3] = -P[3];
                        r.P[0] = -(c * P[0] + sn * P[1]) / s; r.P[1] = -(-sn * P[0] + c * P[1]) / s;
                        if (Method != TransformMethod.Helmert2D)
                        {
                            r.P[4] = -P[4];
                            if (Method == TransformMethod.Helmert2DVerticalSlopes)
                            {
                                double r00 = c / s, r01 = sn / s, r10 = -sn / s, r11 = c / s;   // parte lineal de la inversa horizontal
                                r.P[5] = -(P[5] * r00 + P[6] * r10); r.P[6] = -(P[5] * r01 + P[6] * r11);
                                var img = Apply(new XYZ(P[7], P[8], 0));
                                r.P[7] = img.X; r.P[8] = img.Y;
                            }
                        }
                        break;
                    }
            }
            foreach (var p in Pairs) r.Pairs.Add(p.Swapped());
            r.Evaluate(r.Pairs);
            return r;
        }

        // ---------------------------------------------------------------- estadísticos

        void Lists(IList<ControlPair> pairs, out List<ControlPair> h, out List<ControlPair> v)
        {
            h = new List<ControlPair>(); v = new List<ControlPair>();
            foreach (var p in pairs)
            {
                if (!p.Used) continue;
                if (p.Control != ControlUse.Vertical) h.Add(p);
                if (UsesZ && p.Control != ControlUse.Horizontal && !double.IsNaN(p.Source.Z) && !double.IsNaN(p.Target.Z)) v.Add(p);
            }
        }

        double[] ResidualVector(List<ControlPair> h, List<ControlPair> v)
        {
            var r = new double[2 * h.Count + v.Count];
            int k = 0;
            foreach (var p in h) { var c = Apply(p.Source); r[k++] = p.Target.X - c.X; r[k++] = p.Target.Y - c.Y; }
            foreach (var p in v) { var c = Apply(p.Source); r[k++] = p.Target.Z - c.Z; }
            return r;
        }

        /// <summary>Jacobiano numérico (diferencias centrales) del vector de residuos respecto de los parámetros libres.</summary>
        internal double[,] Jacobian(List<ControlPair> h, List<ControlPair> v)
        {
            int u = FreeCount(Method), m = 2 * h.Count + v.Count;
            var j = new double[m, u];
            for (int i = 0; i < u; i++)
            {
                double save = P[i], step = 1e-6 * Math.Max(1, Math.Abs(save));
                P[i] = save + step; var r1 = ResidualVector(h, v);
                P[i] = save - step; var r2 = ResidualVector(h, v);
                P[i] = save;
                for (int k = 0; k < m; k++) j[k, i] = (r1[k] - r2[k]) / (2 * step);
            }
            return j;
        }

        internal void Equations(IList<ControlPair> pairs, out List<ControlPair> h, out List<ControlPair> v) { Lists(pairs, out h, out v); }
        internal double[] Residuals(List<ControlPair> h, List<ControlPair> v) { return ResidualVector(h, v); }

        /// <summary>Calcula los residuos de todos los pares, el ECM, los residuos máximos y la desviación estándar de los parámetros con la transformación actual.</summary>
        public void Evaluate(IList<ControlPair> pairs)
        {
            Pairs = new List<ControlPair>(pairs);
            Lists(pairs, out var h, out var v);
            foreach (var p in pairs)
            {
                var c = Apply(p.Source);
                p.ResX = p.ResY = p.ResZ = double.NaN;
                if (p.Control != ControlUse.Vertical) { p.ResX = p.Target.X - c.X; p.ResY = p.Target.Y - c.Y; }
                if (UsesZ && p.Control != ControlUse.Horizontal && !double.IsNaN(p.Source.Z) && !double.IsNaN(p.Target.Z)) p.ResZ = p.Target.Z - c.Z;
            }
            double sh = 0, sv = 0;
            MaxResX = MaxResY = MaxResZ = 0; MaxResXName = MaxResYName = MaxResZName = "";
            foreach (var p in h)
            {
                sh += p.ResX * p.ResX + p.ResY * p.ResY;
                if (Math.Abs(p.ResX) > MaxResX) { MaxResX = Math.Abs(p.ResX); MaxResXName = p.Name; }
                if (Math.Abs(p.ResY) > MaxResY) { MaxResY = Math.Abs(p.ResY); MaxResYName = p.Name; }
            }
            foreach (var p in v)
            {
                sv += p.ResZ * p.ResZ;
                if (Math.Abs(p.ResZ) > MaxResZ) { MaxResZ = Math.Abs(p.ResZ); MaxResZName = p.Name; }
            }
            int nUsed = pairs.Count(p => p.Used && (h.Contains(p) || v.Contains(p)));
            MseH = h.Count > 0 ? Math.Sqrt(sh / h.Count) : 0;
            MseV = v.Count > 0 ? Math.Sqrt(sv / v.Count) : 0;
            Mse3D = nUsed > 0 ? Math.Sqrt((sh + sv) / nUsed) : 0;

            int u = FreeCount(Method), m = 2 * h.Count + v.Count;
            Redundancy = m - u;
            StdDev = new double[P.Length];
            if (Redundancy > 0)
            {
                var j = Jacobian(h, v);
                var q = LeastSquares.Invert(LeastSquares.Normal(j), out bool sing);
                if (!sing)
                {
                    double s0 = Math.Sqrt((sh + sv) / Redundancy);
                    for (int i = 0; i < u; i++) StdDev[i] = q[i, i] > 0 ? s0 * Math.Sqrt(q[i, i]) : 0;
                }
            }
        }

        // ---------------------------------------------------------------- magnitudes derivadas (afín y semejanza)

        public double ScaleX { get { return Method == TransformMethod.Affine2D ? Math.Sqrt(P[0] * P[0] + P[3] * P[3]) : (Method == TransformMethod.Helmert3D ? P[6] : (Method == TransformMethod.Helmert2D || Method >= TransformMethod.Helmert2DVertical ? P[2] : 1)); } }
        public double ScaleY { get { return Method == TransformMethod.Affine2D ? Math.Sqrt(P[1] * P[1] + P[4] * P[4]) : ScaleX; } }
        /// <summary>Giro (rad, antihorario) de la parte lineal: del eje X en el afín.</summary>
        public double RotationRad { get { return Method == TransformMethod.Affine2D ? Math.Atan2(P[3], P[0]) : (Method == TransformMethod.Helmert2D || Method >= TransformMethod.Helmert2DVertical ? P[3] : 0); } }
    }
}
