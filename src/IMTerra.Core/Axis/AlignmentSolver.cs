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
        public static PlanAxis Solve(IList<AxisAlignment> alignments, double startPk)
        {
            if (alignments == null || alignments.Count == 0) throw new ArgumentException("El eje no tiene alineaciones");
            int n = alignments.Count;
            for (int i = 0; i < n; i++)
                if (alignments[i].Kind == AlignmentKind.Unknown) throw Fail(i, "tipo de alineación no soportado");
            if (alignments[0].Kind != AlignmentKind.Fixed) throw Fail(0, "la primera alineación debe ser fija");
            if (alignments[n - 1].Kind != AlignmentKind.Fixed) throw Fail(n - 1, "la última alineación debe ser fija");
            if (alignments[0].A1 > 0) throw Fail(0, "la clotoide inicial no puede ser el origen de un eje: inserte antes una curva");

            var loci = new Locus[n];
            for (int i = 0; i < n; i++)
                if (alignments[i].Kind == AlignmentKind.Fixed)
                {
                    try { loci[i] = AlignmentGeometry.FixedLocus(alignments[i]); }
                    catch (ArgumentException e) { throw Fail(i, e.Message); }
                }
            ComputeVariableLoci(alignments, loci);
            return Chain(alignments, loci, startPk);
        }

        /// <summary>Lugares geométricos de las giratorias y las móviles (T3 y T4).</summary>
        static void ComputeVariableLoci(IList<AxisAlignment> al, Locus[] loci)
        {
            for (int i = 0; i < al.Count; i++)
                if (loci[i] == null) throw Fail(i, al[i].Kind == AlignmentKind.Rotating ? "giratoria sin calcular" : "móvil sin calcular");
        }

        // ------------------------------------------------------------------ cadena de elementos

        sealed class State
        {
            public double X, Y, H; // posición y rumbo (rad)
            public double Pk;
            public PlanAxis Axis;

            public void Add(AxisElement e)
            {
                e.Pk = Pk; Axis.Elements.Add(e);
                double x, y; e.EndPoint(out x, out y);
                X = x; Y = y; H = AxisMath.GonToRad(e.EndAzimuth); Pk += e.Length;
            }
        }

        static PlanAxis Chain(IList<AxisAlignment> al, Locus[] loci, double startPk)
        {
            int n = al.Count;
            var st = new State { Axis = new PlanAxis(), Pk = startPk };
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
            if (t < -1e-6) throw Fail(i, "la recta quedaría con longitud negativa (" + F(t) + " m)");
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
            if (turn > 2 * Math.PI - 1e-7) turn = 0;
            double arcLen = turn * L.R;
            if (arcLen > 1e-9) st.Add(AxisElement.NewArc(0, st.X, st.Y, AxisMath.RadToGon(st.H), arcLen, sr));
            if (a.A2 > 0 && !last && Ln.IsLine)
                st.Add(AxisElement.NewClothoid(0, st.X, st.Y, AxisMath.RadToGon(st.H), len2, a.A2, sr, false));
        }
    }
}
