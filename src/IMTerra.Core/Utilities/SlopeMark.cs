using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Rótulo de pendiente de un tramo (spec 029b, RF-5 y D-D): texto en % con un decimal a 1,2 alturas del tramo, girado para que se lea, y una flecha triangular
    /// centrada en el tramo que apunta hacia la cota menor. Positiva (sube) va a la capa FLECHAS+ y negativa (baja) a FLECHAS- [APP §37, decisión de Samuel].
    /// </summary>
    public sealed class SlopeMark
    {
        public double Mx, My;      // punto medio del tramo
        public double Tx, Ty;      // centro del texto
        public double Percent;
        public string Text;
        public bool Up;            // pendiente ≥ 0 (capa FLECHAS+)
        public double TextAngle;   // radianes, en (−90°, 90°]
        public XYZ[] Arrow;        // punta y los dos vértices de la base

        /// <summary>Rótulo del tramo (x0,y0,z0)→(x1,y1,z1); null si los dos puntos coinciden en planta.</summary>
        public static SlopeMark Of(double x0, double y0, double z0, double x1, double y1, double z1, double textHeight)
        {
            double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-12) return null;
            var m = new SlopeMark { Mx = (x0 + x1) / 2, My = (y0 + y1) / 2 };
            m.Percent = PolyMeasure.Slope(z0, z1, len);
            m.Text = PolyMeasure.Percent(m.Percent);
            m.Up = Math.Round(m.Percent, 1) >= 0;
            double ang = Math.Atan2(dy, dx);
            if (ang > Math.PI / 2 + 1e-9) ang -= Math.PI;
            else if (ang <= -Math.PI / 2 + 1e-9) ang += Math.PI;
            m.TextAngle = ang;
            // el texto queda al lado «de arriba» del texto girado
            double nx = -Math.Sin(ang), ny = Math.Cos(ang);
            m.Tx = m.Mx + nx * 1.2 * textHeight;
            m.Ty = m.My + ny * 1.2 * textHeight;
            // flecha hacia la cota menor: a lo largo del tramo hacia el extremo más bajo
            double ux = dx / len, uy = dy / len;
            if (z1 > z0) { ux = -ux; uy = -uy; }
            double s = textHeight;
            double px = -uy, py = ux;
            m.Arrow = new[]
            {
                new XYZ(m.Mx + ux * 0.75 * s, m.My + uy * 0.75 * s, 0),
                new XYZ(m.Mx - ux * 0.25 * s + px * 0.35 * s, m.My - uy * 0.25 * s + py * 0.35 * s, 0),
                new XYZ(m.Mx - ux * 0.25 * s - px * 0.35 * s, m.My - uy * 0.25 * s - py * 0.35 * s, 0),
            };
            return m;
        }
    }
}
