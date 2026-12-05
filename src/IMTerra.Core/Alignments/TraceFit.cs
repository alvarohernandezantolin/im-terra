using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Elemento de referencia designado (spec 056, RF-17): una recta (tomada infinita) o una curva (su circunferencia), tal como está
    /// dibujada, con el punto de designación. Los ángulos del arco son los de un <c>ARC</c>: radianes, antihorarios, de <see cref="A0"/> a <see cref="A1"/>.
    /// </summary>
    public sealed class TraceRef
    {
        public bool IsLine;
        public double X1, Y1, X2, Y2;
        public double Cx, Cy, R, A0, A1;
        public double PickX, PickY;
        /// <summary>Sentido de recorrido conocido por sus datos (signo del radio: +1 horario, −1 antihorario; 0 si no se sabe). Desempata (D-4).</summary>
        public int PreferredSign;

        public static TraceRef Line(double x1, double y1, double x2, double y2, double pickX, double pickY)
        {
            return new TraceRef { IsLine = true, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, PickX = pickX, PickY = pickY };
        }

        public static TraceRef Arc(double cx, double cy, double r, double a0, double a1, double pickX, double pickY, int preferredSign = 0)
        {
            return new TraceRef { Cx = cx, Cy = cy, R = Math.Abs(r), A0 = a0, A1 = a1, PickX = pickX, PickY = pickY, PreferredSign = Math.Sign(preferredSign) };
        }

        /// <summary>Referencia desde un elemento de trazado (recta o curva) y el punto de designación; la curva conserva su sentido como preferido.</summary>
        public static TraceRef From(TraceElement e, double pickX, double pickY)
        {
            double ex, ey; e.EndPoint(out ex, out ey);
            if (e.Kind == TraceKind.Line) return Line(e.X, e.Y, ex, ey, pickX, pickY);
            if (e.Kind != TraceKind.Arc) throw new TraceException("Seleccione una recta o una curva");
            double cx, cy; e.Center(out cx, out cy);
            double ts = Math.Atan2(e.Y - cy, e.X - cx), te = Math.Atan2(ey - cy, ex - cx);
            // horario: de te a ts en sentido antihorario
            return e.Radius > 0 ? Arc(cx, cy, e.Radius, te, ts, pickX, pickY, 1) : Arc(cx, cy, e.Radius, ts, te, pickX, pickY, -1);
        }

        public double Length { get { return IsLine ? Math.Sqrt((X2 - X1) * (X2 - X1) + (Y2 - Y1) * (Y2 - Y1)) : R * Span; } }
        double Span { get { double s = TraceBuild.Norm2Pi(A1 - A0); return s < 1e-12 ? 2 * Math.PI : s; } }
    }

    /// <summary>Una solución de un procedimiento «entre» (spec 056, RF-11): los elementos nuevos, las referencias recortadas y la cadena.</summary>
    public sealed class TraceSolution
    {
        /// <summary>Referencias como quedan (recortadas, prolongadas o con el sentido de recorrido de la solución); null = no cambian.</summary>
        public TraceElement Ref1, Ref2;
        public List<TraceElement> New = new List<TraceElement>();
        /// <summary>Si la solución agrupa referencias y elementos nuevos (anterior, siguiente y PK).</summary>
        public bool Chain = true;
        /// <summary>Puntos de tangencia con las referencias.</summary>
        public double T1x, T1y, T2x, T2y;
        /// <summary>Menor = mejor (D-4): distancia de los puntos de tangencia a los de designación y penalizaciones.</summary>
        public double Score;
        /// <summary>Tipo de la solución para el cuadro de 4 soluciones (0-3), o −1.</summary>
        public int Type = -1;
        public string Message;

        /// <summary>La cadena en orden [Ref1, nuevos…, Ref2] con el PK acumulado desde <paramref name="pk0"/>.</summary>
        public List<TraceElement> ChainElements(double pk0 = 0)
        {
            var list = new List<TraceElement>();
            if (Ref1 != null) list.Add(Ref1);
            list.AddRange(New);
            if (Ref2 != null) list.Add(Ref2);
            TraceFit.AssignPk(list, pk0);
            return list;
        }
    }

    /// <summary>
    /// Encaje de las referencias (spec 056, RF-11): recorte o prolongación en los puntos de tangencia, sin pasar de la circunferencia
    /// completa, con el sentido de recorrido que pide la solución; elección de la solución por los puntos de designación (D-4).
    /// </summary>
    public static class TraceFit
    {
        /// <summary>Tolerancia de distancias (m) y angular (gon) de el programa de referencia.</summary>
        public const double Tol = 0.001, AngTol = 0.0001;

        static double Dir(double azGon, out double ux) { double a = AxisMath.GonToRad(azGon); ux = Math.Sin(a); return Math.Cos(a); }

        /// <summary>Signo de radio (+1 horario) con que se recorre la circunferencia de la referencia en (tx, ty) con el azimut dado.</summary>
        public static int ArcSign(TraceRef r, double tx, double ty, double azGon)
        {
            double ux, uy = Dir(azGon, out ux);
            // horario: el centro a la derecha → (C − T) · derecha > 0, derecha = (uy, −ux)
            double d = (r.Cx - tx) * uy - (r.Cy - ty) * ux;
            return d > 0 ? 1 : -1;
        }

        /// <summary>
        /// La referencia que llega al punto (tx, ty) con el azimut de recorrido dado: la recta desde su extremo de atrás; la curva desde
        /// el extremo de su arco que queda detrás. null si la longitud queda ≤ tolerancia.
        /// </summary>
        public static TraceElement TrimIn(TraceRef r, double tx, double ty, double azGon)
        {
            double ux, uy = Dir(azGon, out ux);
            if (r.IsLine)
            {
                double p1 = (r.X1 - tx) * ux + (r.Y1 - ty) * uy, p2 = (r.X2 - tx) * ux + (r.Y2 - ty) * uy;
                double back = Math.Min(p1, p2); // ≤ 0 si queda detrás
                if (-back <= Tol) return null;
                double sx = tx + back * ux, sy = ty + back * uy;
                return TraceElement.NewLine(sx, sy, azGon, -back);
            }
            int sign = ArcSign(r, tx, ty, azGon);
            double t = Math.Atan2(ty - r.Cy, tx - r.Cx);
            double span, start;
            if (sign < 0) { span = TraceBuild.Norm2Pi(t - r.A0); start = r.A0; }
            else { span = TraceBuild.Norm2Pi(r.A1 - t); start = r.A1; }
            if (span * r.R <= Tol || span * r.R >= 2 * Math.PI * r.R - Tol) return null;
            double sx2 = r.Cx + r.R * Math.Cos(start), sy2 = r.Cy + r.R * Math.Sin(start);
            return TraceBuild.FromCenter(sx2, sy2, r.Cx, r.Cy, r.R, sign > 0, span);
        }

        /// <summary>La referencia que sale del punto (tx, ty) con el azimut de recorrido dado, hasta su extremo de delante.</summary>
        public static TraceElement TrimOut(TraceRef r, double tx, double ty, double azGon)
        {
            double ux, uy = Dir(azGon, out ux);
            if (r.IsLine)
            {
                double p1 = (r.X1 - tx) * ux + (r.Y1 - ty) * uy, p2 = (r.X2 - tx) * ux + (r.Y2 - ty) * uy;
                double fwd = Math.Max(p1, p2);
                if (fwd <= Tol) return null;
                return TraceElement.NewLine(tx, ty, azGon, fwd);
            }
            int sign = ArcSign(r, tx, ty, azGon);
            double t = Math.Atan2(ty - r.Cy, tx - r.Cx);
            double span = sign < 0 ? TraceBuild.Norm2Pi(r.A1 - t) : TraceBuild.Norm2Pi(t - r.A0);
            if (span * r.R <= Tol || span * r.R >= 2 * Math.PI * r.R - Tol) return null;
            return TraceBuild.FromCenter(tx, ty, r.Cx, r.Cy, r.R, sign > 0, span);
        }

        /// <summary>
        /// Completa una solución con las referencias recortadas y su puntuación (D-4): distancia de los puntos de tangencia a los de
        /// designación, más una penalización pequeña si el sentido no es el de los datos de la referencia. Devuelve false si una referencia quedaría con longitud nula.
        /// </summary>
        public static bool Fit(TraceSolution s, TraceRef r1, double az1, TraceRef r2, double az2)
        {
            s.Ref1 = r1 == null ? null : TrimIn(r1, s.T1x, s.T1y, az1);
            s.Ref2 = r2 == null ? null : TrimOut(r2, s.T2x, s.T2y, az2);
            if ((r1 != null && s.Ref1 == null) || (r2 != null && s.Ref2 == null)) return false;
            double score = 0;
            if (r1 != null) score += Score(s.Ref1, r1, s.T1x, s.T1y, az1, true);
            if (r2 != null) score += Score(s.Ref2, r2, s.T2x, s.T2y, az2, false);
            s.Score = score;
            return true;
        }

        static double Score(TraceElement kept, TraceRef r, double tx, double ty, double az, bool incoming)
        {
            double d = Math.Sqrt((tx - r.PickX) * (tx - r.PickX) + (ty - r.PickY) * (ty - r.PickY));
            double score = d;
            if (!r.IsLine && r.PreferredSign != 0 && ArcSign(r, tx, ty, az) != r.PreferredSign) score += 1;
            return score;
        }

        /// <summary>La mejor solución (menor puntuación; empate: elementos nuevos más cortos).</summary>
        public static TraceSolution Best(IEnumerable<TraceSolution> candidates)
        {
            var list = candidates.Where(c => c != null).ToList();
            if (list.Count == 0) throw new TraceException("No hay soluciones");
            return list.OrderBy(c => Math.Round(c.Score, 6)).ThenBy(c => c.New.Sum(e => e.Length)).First();
        }

        /// <summary>PK acumulado desde <paramref name="pk0"/> en el orden de la lista.</summary>
        public static void AssignPk(IList<TraceElement> chain, double pk0)
        {
            double pk = pk0;
            foreach (var e in chain) { e.Pk = pk; pk += e.Length; }
        }
    }
}
