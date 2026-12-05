using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// Recálculo de un eje desde sus alineaciones tipadas (spec 006d, RF-2 a RF-6). Cada alineación define un lugar geométrico (recta o circunferencia);
    /// el eje es la cadena de rectas, arcos y clotoides que los une, con los extremos de cada tramo fijados por sus vecinas.
    /// </summary>
    public static class AlignmentSolver
    {
        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static ArgumentException Fail(int index, string text)
        {
            return new ArgumentException("Alineación " + (index + 1) + ": " + text);
        }

        /// <summary>Elementos (rectas, arcos y clotoides) que resultan de las alineaciones, con el PK inicial dado.</summary>
        /// <exception cref="ArgumentException">Una alineación no se puede calcular (mensaje con su número y el motivo).</exception>
        public static PlanAxis Solve(IList<AxisAlignment> alignments, double startPk) { return Solve(alignments, startPk, null); }

        /// <summary>
        /// Como <see cref="Solve(IList{AxisAlignment}, double)"/>, sin excepción (spec 058, P-1): el eje, la alineación de la que sale cada elemento y,
        /// si algo falla, el índice de la alineación y el motivo. Antes de calcular se comprueba, en orden, que cada alineación tenga sus datos.
        /// </summary>
        public static AlignmentSolution TrySolve(IList<AxisAlignment> alignments, double startPk)
        {
            var res = new AlignmentSolution();
            if (alignments == null || alignments.Count == 0) { res.Message = "El eje no tiene alineaciones"; return res; }
            for (int i = 0; i < alignments.Count; i++)
            {
                string m = Missing(alignments[i]);
                if (m != null) { res.FailedIndex = i; res.Message = m; return res; }
            }
            var owner = new List<int>();
            try
            {
                res.Axis = Solve(alignments, startPk, owner);
                res.Owner.AddRange(owner);
                res.Alignments.AddRange(res.Axis.Alignments);
            }
            catch (ArgumentException e)
            {
                res.Axis = null;
                var m = System.Text.RegularExpressions.Regex.Match(e.Message, @"^Alineación (\d+): (.*)$", System.Text.RegularExpressions.RegexOptions.Singleline);
                if (m.Success) { res.FailedIndex = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - 1; res.Message = m.Groups[2].Value; }
                else { res.FailedIndex = 0; res.Message = e.Message; }
            }
            return res;
        }

        /// <summary>Lo que le falta a una alineación para calcularse (mensajes de el programa de referencia, <c>alin.msg</c> 26), o null.</summary>
        static string Missing(AxisAlignment a)
        {
            if (!AlignmentCodes.Supported(a.Kind)) return "Alineación no soportada";
            bool p1 = !double.IsNaN(a.X1) && !double.IsNaN(a.Y1), p2 = !double.IsNaN(a.X2) && !double.IsNaN(a.Y2);
            switch (a.Kind)
            {
                case AlignmentKind.Fixed:
                    if (!p1) return "No se ha designado el punto inicial";
                    if (!p2) return "No se ha designado el punto final";
                    return null;
                case AlignmentKind.Fixed3P:
                    if (!p1) return "No se ha designado el punto inicial";
                    if (!p2) return "No se ha designado el punto final";
                    if (double.IsNaN(a.X3) || double.IsNaN(a.Y3)) return "No se ha designado el punto de paso";
                    return null;
                case AlignmentKind.Rotating:
                    if (!p1) return "No se ha designado el punto de paso";
                    if (double.IsNaN(a.Radius) || a.Radius == 0) return "El radio no puede ser cero";
                    return null;
                default:
                    if (double.IsNaN(a.Radius) || a.Radius == 0) return "El radio no puede ser cero";
                    return null;
            }
        }

        /// <summary>La fija 3P como fija 2P1R: la circunferencia por P1, el punto intermedio (X3, Y3) y P2, con el radio + si gira a derechas (spec 058, P-2).</summary>
        public static AxisAlignment ThreePointsToFixed(AxisAlignment a)
        {
            double ax = a.X1, ay = a.Y1, bx = a.X3, by = a.Y3, cx = a.X2, cy = a.Y2;
            double d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
            if (Math.Abs(d) < 1e-9) throw new ArgumentException("los tres puntos están alineados");
            double a2 = ax * ax + ay * ay, b2 = bx * bx + by * by, c2 = cx * cx + cy * cy;
            double ux = (a2 * (by - cy) + b2 * (cy - ay) + c2 * (ay - by)) / d, uy = (a2 * (cx - bx) + b2 * (ax - cx) + c2 * (bx - ax)) / d;
            double r = Math.Sqrt((ax - ux) * (ax - ux) + (ay - uy) * (ay - uy));
            double cross = (bx - ax) * (cy - by) - (by - ay) * (cx - bx);
            var f = a.Clone();
            f.Kind = AlignmentKind.Fixed;
            f.Radius = cross < 0 ? r : -r; // giro horario (a derechas) = radio positivo
            f.X3 = f.Y3 = 0;
            return f;
        }

        static PlanAxis Solve(IList<AxisAlignment> alignments, double startPk, List<int> owner)
        {
            if (alignments == null || alignments.Count == 0) throw new ArgumentException("El eje no tiene alineaciones");
            int n = alignments.Count;
            var conv = new List<AxisAlignment>();
            for (int i = 0; i < n; i++)
            {
                var a = alignments[i];
                if (!AlignmentCodes.Supported(a.Kind)) throw Fail(i, "Alineación no soportada");
                if (a.Kind == AlignmentKind.Fixed3P)
                {
                    try { a = ThreePointsToFixed(a); } catch (ArgumentException e) { throw Fail(i, e.Message); }
                }
                else a = a.Clone();
                if (a.Kind == AlignmentKind.Fixed && double.IsNaN(a.Radius)) a.Radius = 0;
                if (double.IsNaN(a.A1)) a.A1 = 0;
                if (double.IsNaN(a.A2)) a.A2 = 0;
                if (double.IsNaN(a.Offset)) a.Offset = 0;
                conv.Add(a);
            }
            alignments = conv;
            if (alignments[0].Kind != AlignmentKind.Fixed) throw Fail(0, "la primera alineación debe ser fija");
            if (alignments[n - 1].Kind != AlignmentKind.Fixed) throw Fail(n - 1, "la última alineación debe ser fija");
            if (alignments[0].A1 > 0) throw Fail(0, "la clotoide inicial no puede ser el origen de un eje: inserte antes una curva");

            var input = alignments;
            alignments = new List<AxisAlignment>();
            foreach (var s in input) alignments.Add(s.Clone());
            var loci = new Locus[n];
            for (int i = 0; i < n; i++)
                if (alignments[i].Kind == AlignmentKind.Fixed)
                {
                    try { loci[i] = AlignmentGeometry.FixedLocus(alignments[i]); }
                    catch (ArgumentException e) { throw Fail(i, e.Message); }
                }
            var issues = new List<AxisIssue>();
            ComputeVariableLoci(alignments, loci, input, issues);
            var axis = Chain(alignments, loci, startPk, owner);
            axis.Issues.AddRange(issues);
            axis.Alignments.AddRange(alignments);
            return axis;
        }

        /// <summary>Lugares geométricos de las giratorias (T3) y las móviles (T4).</summary>
        static void ComputeVariableLoci(IList<AxisAlignment> al, Locus[] loci, IList<AxisAlignment> input, List<AxisIssue> issues)
        {
            for (int i = 0; i < al.Count; i++)
                if (al[i].Kind == AlignmentKind.Rotating) SolveRotating(al, loci, i, input, issues);
            for (int i = 0; i < al.Count; i++)
                if (al[i].Kind == AlignmentKind.Mobile) SolveMobile(al, loci, i);
            for (int i = 0; i < al.Count; i++)
                if (loci[i] == null) throw Fail(i, "alineación sin calcular");
        }

        /// <summary>Punto de tangencia sobre la circunferencia (cp, rp) de otra circunferencia de centro c y radio r.</summary>
        static void TangentPoint(Locus other, double cx, double cy, double r, bool external, out double tx, out double ty)
        {
            double dx = cx - other.Px, dy = cy - other.Py, d = Math.Sqrt(dx * dx + dy * dy);
            double sg = (external || other.R > r) ? 1 : -1;
            tx = other.Px + sg * other.R * dx / d; ty = other.Py + sg * other.R * dy / d;
        }

        /// <summary>Móvil (A1 = A2 = 0): circunferencia de radio R tangente a las circunferencias de la alineación anterior y de la siguiente; de las dos soluciones, la de arco más corto.</summary>
        static void SolveMobile(IList<AxisAlignment> al, Locus[] loci, int i)
        {
            var a = al[i];
            if (i == 0 || i == al.Count - 1) throw Fail(i, "la móvil necesita una alineación anterior y otra posterior");
            if (a.Radius == 0) throw Fail(i, "el radio de la móvil no puede ser 0");
            if (a.A1 > 0 || a.A2 > 0) throw Fail(i, "móvil con clotoides: no se admite todavía");
            var p = loci[i - 1]; var q = loci[i + 1];
            if (p == null || q == null) throw Fail(i, "la móvil necesita las alineaciones anterior y posterior calculadas");
            if (p.IsLine || q.IsLine) throw Fail(i, "móvil entre una recta y una curva: no se admite todavía");
            double R = Math.Abs(a.Radius); int side = a.Radius > 0 ? 1 : -1;
            bool extP = side != p.Side, extQ = side != q.Side;
            double d1 = extP ? R + p.R : Math.Abs(R - p.R), d2 = extQ ? R + q.R : Math.Abs(R - q.R);
            double dx = q.Px - p.Px, dy = q.Py - p.Py, dc = Math.Sqrt(dx * dx + dy * dy);
            if (dc < 1e-9) throw Fail(i, "las circunferencias vecinas son concéntricas");
            double along = (d1 * d1 - d2 * d2 + dc * dc) / (2 * dc), h2 = d1 * d1 - along * along;
            if (h2 < -1e-6) throw Fail(i, "móvil sin solución (radio demasiado pequeño)");
            double h = Math.Sqrt(Math.Max(0, h2)), ex = dx / dc, ey = dy / dc;
            double[] cxs = { p.Px + along * ex - h * ey, p.Px + along * ex + h * ey };
            double[] cys = { p.Py + along * ey + h * ex, p.Py + along * ey - h * ex };
            int best = -1; double bestTurn = double.MaxValue;
            for (int k = 0; k < 2; k++)
            {
                double t1x, t1y, t2x, t2y;
                TangentPoint(p, cxs[k], cys[k], R, extP, out t1x, out t1y);
                TangentPoint(q, cxs[k], cys[k], R, extQ, out t2x, out t2y);
                double r1 = AlignmentGeometry.Azimuth(t1x - cxs[k], t1y - cys[k]), r2 = AlignmentGeometry.Azimuth(t2x - cxs[k], t2y - cys[k]);
                double turn = AlignmentGeometry.Wrap((r2 - r1) * side);
                if (turn < bestTurn) { bestTurn = turn; best = k; }
            }
            loci[i] = new Locus { Px = cxs[best], Py = cys[best], R = R, Side = side };
        }

        static double Cross(double ax, double ay, double bx, double by) { return ax * by - ay * bx; }

        /// <summary>Giratoria: circunferencia de radio R tangente a la alineación anterior que pasa por el punto de paso; la clotoide de salida (A2) se calcula contra la recta siguiente.</summary>
        static void SolveRotating(IList<AxisAlignment> al, Locus[] loci, int i, IList<AxisAlignment> input, List<AxisIssue> issues)
        {
            var a = al[i];
            if (i == 0) throw Fail(i, "la giratoria necesita una alineación anterior");
            if (a.Radius == 0) throw Fail(i, "el radio de la giratoria no puede ser 0");
            if (a.Offset != 0) throw Fail(i, "la distancia al punto de paso no se admite todavía (sin observar en el programa de referencia)");
            var prev = loci[i - 1];
            if (prev == null) throw Fail(i, "la giratoria no puede seguir a una móvil");
            double R = Math.Abs(a.Radius); int side = a.Radius > 0 ? 1 : -1;
            double qx = a.X1, qy = a.Y1;
            double reff = R;
            if (a.A1 > 0)
            {
                if (!prev.IsLine) throw Fail(i, "clotoide de entrada entre dos curvas: no se admite todavía");
                double l, tau, m, p, lx, ly;
                AlignmentGeometry.ClothoidJoin(a.A1, R, out l, out tau, out m, out p, out lx, out ly);
                reff = R + p;
            }
            double[] cxs = new double[2], cys = new double[2]; int count = 0;
            if (prev.IsLine)
            {
                double ux = Math.Sin(prev.Az), uy = Math.Cos(prev.Az);
                double nx = side * Math.Cos(prev.Az), ny = -side * Math.Sin(prev.Az); // normal hacia el lado de giro
                double wx = qx - (prev.Px + reff * nx), wy = qy - (prev.Py + reff * ny);
                double wv = wx * nx + wy * ny, wu = wx * ux + wy * uy;
                double disc = R * R - wv * wv;
                if (disc < -1e-9) throw Fail(i, "giratoria sin solución");
                double sq = Math.Sqrt(Math.Max(0, disc));
                foreach (double sgn in new[] { -1.0, 1.0 })
                {
                    double t = wu + sgn * sq;
                    cxs[count] = prev.Px + reff * nx + t * ux; cys[count] = prev.Py + reff * ny + t * uy; count++;
                }
            }
            else
            {
                bool external = side != prev.Side;
                double d = external ? R + prev.R : Math.Abs(R - prev.R);
                double dx = qx - prev.Px, dy = qy - prev.Py, dq = Math.Sqrt(dx * dx + dy * dy);
                if (dq < 1e-9) throw Fail(i, "el punto de paso coincide con el centro de la circunferencia anterior");
                double along = (d * d - R * R + dq * dq) / (2 * dq), h2 = d * d - along * along;
                if (h2 < -1e-9) throw Fail(i, "giratoria sin solución");
                double h = Math.Sqrt(Math.Max(0, h2));
                double ex = dx / dq, ey = dy / dq;
                cxs[0] = prev.Px + along * ex - h * ey; cys[0] = prev.Py + along * ey + h * ex;
                cxs[1] = prev.Px + along * ex + h * ey; cys[1] = prev.Py + along * ey - h * ex; count = 2;
            }
            // se elige la solución en la que el arco desde la tangencia hasta el punto de paso es el más corto
            int best = -1; double bestTurn = double.MaxValue;
            for (int k = 0; k < count; k++)
            {
                double tx, ty;
                if (prev.IsLine)
                {
                    double nx = side * Math.Cos(prev.Az), ny = -side * Math.Sin(prev.Az);
                    tx = cxs[k] - R * nx; ty = cys[k] - R * ny; // pie de la tangencia
                }
                else
                {
                    double dxc = cxs[k] - prev.Px, dyc = cys[k] - prev.Py, dc = Math.Sqrt(dxc * dxc + dyc * dyc);
                    bool external = side != prev.Side;
                    double sg = (external || prev.R > R) ? 1 : -1;
                    tx = prev.Px + sg * prev.R * dxc / dc; ty = prev.Py + sg * prev.R * dyc / dc;
                }
                double radT = AlignmentGeometry.Azimuth(tx - cxs[k], ty - cys[k]), radQ = AlignmentGeometry.Azimuth(qx - cxs[k], qy - cys[k]);
                double turn = AlignmentGeometry.Wrap((radQ - radT) * side);
                if (turn < bestTurn) { bestTurn = turn; best = k; }
            }
            var L = new Locus { Px = cxs[best], Py = cys[best], R = R, Side = side };
            loci[i] = L;
            // clotoide de salida contra la recta siguiente: A2 sale del cálculo
            if (i + 1 < al.Count && al[i + 1].Kind == AlignmentKind.Fixed)
            {
                var next = AlignmentGeometry.FixedLocus(al[i + 1]);
                if (next.IsLine)
                {
                    double dn = Math.Abs(Cross(Math.Sin(next.Az), Math.Cos(next.Az), L.Px - next.Px, L.Py - next.Py));
                    double need = dn - R;
                    if (need < -1e-6) throw Fail(i, "giratoria sin solución: la circunferencia cruza la recta siguiente (el radio es demasiado pequeño)");
                    a.A2 = need <= 1e-9 ? 0 : SolveA(R, need, i);
                    if (Math.Abs(a.A2 - input[i].A2) > 0.01)
                        issues.Add(new AxisIssue { Message = "Alineación " + (i + 1) + ": parámetro A2 calculado " + F(a.A2) + " (dato " + F(input[i].A2) + ")" });
                }
                else a.A2 = 0;
            }
        }

        /// <summary>A tal que el desplazamiento p de la clotoide de radio R vale <paramref name="need"/> (crece con A): bisección.</summary>
        static double SolveA(double R, double need, int i)
        {
            double lo = 0, hi = R * Math.Sqrt(Math.PI); // τ ≤ π/2
            double l, tau, m, p, lx, ly;
            AlignmentGeometry.ClothoidJoin(hi, R, out l, out tau, out m, out p, out lx, out ly);
            if (p < need) throw Fail(i, "la clotoide no existe (intersectan las dos curvas circulares)");
            for (int it = 0; it < 100; it++)
            {
                double mid = (lo + hi) / 2;
                AlignmentGeometry.ClothoidJoin(mid, R, out l, out tau, out m, out p, out lx, out ly);
                if (p < need) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }

        // ------------------------------------------------------------------ cadena de elementos

        sealed class State
        {
            public double X, Y, H; // posición y rumbo (rad)
            public double Pk;
            public PlanAxis Axis;
            /// <summary>Alineación de cada elemento añadido (spec 058, P-1); null si no se pide.</summary>
            public List<int> Owner;
            public int Current;

            public void Add(AxisElement e)
            {
                e.Pk = Pk; Axis.Elements.Add(e);
                if (Owner != null) Owner.Add(Current);
                double x, y; e.EndPoint(out x, out y);
                X = x; Y = y; H = AxisMath.GonToRad(e.EndAzimuth); Pk += e.Length;
            }
        }

        static PlanAxis Chain(IList<AxisAlignment> al, Locus[] loci, double startPk, List<int> owner)
        {
            int n = al.Count;
            var st = new State { Axis = new PlanAxis(), Pk = startPk, Owner = owner };
            var a0 = al[0]; var l0 = loci[0];
            st.X = a0.X1; st.Y = a0.Y1;
            if (l0.IsLine) st.H = l0.Az;
            else
            {
                // el arco arranca en P1 con la tangente de la circunferencia
                st.H = AlignmentGeometry.HeadingAt(AlignmentGeometry.Azimuth(a0.X1 - l0.Px, a0.Y1 - l0.Py), l0.Side);
            }
            for (int i = 0; i < n; i++)
            {
                var a = al[i]; var L = loci[i];
                st.Current = i;
                bool last = i == n - 1;
                var an = last ? null : al[i + 1]; var Ln = last ? null : loci[i + 1];
                if (L.IsLine) AddLine(st, a, L, an, Ln, last, i);
                else AddCircle(st, a, L, an, Ln, last, i);
            }
            return st.Axis;
        }

        static void AddLine(State st, AxisAlignment a, Locus L, AxisAlignment an, Locus Ln, bool last, int i)
        {
            st.H = L.Az;
            double ux = Math.Sin(L.Az), uy = Math.Cos(L.Az);
            double t;
            if (last) t = (a.X2 - st.X) * ux + (a.Y2 - st.Y) * uy;
            else if (Ln.IsLine)
            {
                // recta → recta: se cortan (el vértice no es tangente)
                double vx = Math.Sin(Ln.Az), vy = Math.Cos(Ln.Az);
                double den = ux * vy - uy * vx;
                if (Math.Abs(den) < 1e-12) throw Fail(i, "las rectas consecutivas son paralelas");
                t = ((Ln.Px - st.X) * vy - (Ln.Py - st.Y) * vx) / den;
            }
            else
            {
                double m = 0;
                if (an.A1 > 0)
                {
                    double l, tau, p, lx, ly;
                    AlignmentGeometry.ClothoidJoin(an.A1, Ln.R, out l, out tau, out m, out p, out lx, out ly);
                }
                t = (Ln.Px - st.X) * ux + (Ln.Py - st.Y) * uy - m;
            }
            if (t < -1e-6) throw Fail(i, "Solape: la recta quedaría con longitud negativa (" + F(t) + " m)");
            if (t > 1e-9) st.Add(AxisElement.NewLine(0, st.X, st.Y, AxisMath.RadToGon(st.H), t));
        }

        static void AddCircle(State st, AxisAlignment a, Locus L, AxisAlignment an, Locus Ln, bool last, int i)
        {
            double sr = L.SignedRadius;
            if (a.A1 > 0)
            {
                double len, tau, m, p, lx, ly;
                AlignmentGeometry.ClothoidJoin(a.A1, L.R, out len, out tau, out m, out p, out lx, out ly);
                st.Add(AxisElement.NewClothoid(0, st.X, st.Y, AxisMath.RadToGon(st.H), len, a.A1, sr, true));
            }
            // rumbo final del arco según lo que sigue
            double hEnd;
            double tau2 = 0, len2 = 0;
            if (last) hEnd = AlignmentGeometry.HeadingAt(AlignmentGeometry.Azimuth(a.X2 - L.Px, a.Y2 - L.Py), L.Side);
            else if (Ln.IsLine)
            {
                if (a.A2 > 0)
                {
                    double m, p, lx, ly;
                    AlignmentGeometry.ClothoidJoin(a.A2, L.R, out len2, out tau2, out m, out p, out lx, out ly);
                }
                hEnd = Ln.Az - L.Side * tau2;
            }
            else
            {
                if (a.A2 > 0) throw Fail(i, "clotoide de salida entre dos curvas: no se admite todavía");
                if (an.A1 > 0) throw Fail(i + 1, "clotoide de entrada entre dos curvas: no se admite todavía");
                double dx = Ln.Px - L.Px, dy = Ln.Py - L.Py, d = Math.Sqrt(dx * dx + dy * dy);
                if (d < 1e-9) throw Fail(i, "las circunferencias consecutivas son concéntricas");
                double radial = AlignmentGeometry.Azimuth(dx, dy);
                bool external = Ln.Side != L.Side;
                if (!external && L.R < Ln.R) radial += Math.PI; // la propia circunferencia queda dentro de la siguiente
                hEnd = AlignmentGeometry.HeadingAt(radial, L.Side);
            }
            double turn = AlignmentGeometry.Wrap((hEnd - st.H) * L.Side);
            if (turn > 1.9 * Math.PI && turn < 2 * Math.PI - 1e-7) throw Fail(i, "Solape: el arco quedaría con longitud negativa (" + F(-(2 * Math.PI - turn) * L.R) + " m)");
            if (turn > 2 * Math.PI - 1e-7) turn = 0;
            double arcLen = turn * L.R;
            if (arcLen > 1e-9) st.Add(AxisElement.NewArc(0, st.X, st.Y, AxisMath.RadToGon(st.H), arcLen, sr));
            if (a.A2 > 0 && !last && Ln.IsLine)
                st.Add(AxisElement.NewClothoid(0, st.X, st.Y, AxisMath.RadToGon(st.H), len2, a.A2, sr, false));
        }
    }

    /// <summary>Resultado de <see cref="AlignmentSolver.TrySolve"/> (spec 058, P-1).</summary>
    public sealed class AlignmentSolution
    {
        /// <summary>El eje calculado; null si alguna alineación falla.</summary>
        public PlanAxis Axis;
        /// <summary>Índice de la alineación de la que sale cada elemento del eje.</summary>
        public readonly List<int> Owner = new List<int>();
        /// <summary>Alineaciones tal como quedan tras calcular (la giratoria con su A2 calculado; la fija 3P como 2P1R).</summary>
        public readonly List<AxisAlignment> Alignments = new List<AxisAlignment>();
        /// <summary>Índice de la alineación que falla, o −1.</summary>
        public int FailedIndex = -1;
        public string Message = "";
        public bool Ok { get { return Axis != null; } }
    }
}
