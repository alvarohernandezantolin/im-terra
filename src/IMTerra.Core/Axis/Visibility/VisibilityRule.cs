using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public static partial class VisibilityStudy
    {
        /// <summary>Desplazamiento mínimo del conductor (D-5): con menos, el programa de referencia calcula como con 0,5 (§81).</summary>
        public const double MinOffset = 0.5;

        /// <summary>Estudio completo: parada (RF-2) y visibilidad (RF-4) del modelo.</summary>
        public static VisibilityReport Run(VisibilityModel model, VisibilityRequest r)
        {
            if (model == null) throw new ArgumentException("Falta el modelo del segmento.");
            r = r ?? new VisibilityRequest();
            if (!(r.EyeHeight >= 0) || !(r.TargetHeight >= 0)) throw new ArgumentException("Las alturas de vista y del obstáculo no pueden ser negativas.");
            if (!(r.Speed > 0)) throw new ArgumentException("La velocidad de proyecto debe ser positiva.");
            var rep = new VisibilityReport { Request = r, AxisName = model.Axis.Name };
            double start, end;
            RowPks(model.Axis, r, out start, out end);
            rep.PkStart = start; rep.PkEnd = end;
            bool outOfRange; double fl = StoppingDistance.Fl(r.Speed, out outOfRange);
            if (outOfRange)
                rep.Warnings.Add("La velocidad " + F(r.Speed) + " km/h está fuera de la tabla de la 3.1-IC (" + F(StoppingDistance.MinSpeed) + " a " + F(StoppingDistance.MaxSpeed) + "): se usa el fl del extremo (" + F(fl) + ").");
            rep.Stop.AddRange(StopRows(model.Axis, model.Grade, r));
            double od = Math.Max(r.Offset, MinOffset);
            foreach (var st in rep.Stop)
            {
                if (double.IsNaN(st.Distance))
                    rep.Warnings.Add("PK " + F(st.Pk) + ": la pendiente (" + F(st.SlopePercent) + " %) anula el rozamiento (fl " + F(fl) + "); no hay distancia de parada.");
                var row = new VisibilityRow { Pk = st.Pk, Required = st.Distance, Speed = r.Speed };
                int blockSection; double blockOffset, blockZ;
                row.Available = Available(model, st.Pk, r.Reverse, od, r.EyeHeight, r.TargetHeight, out blockSection, out blockOffset, out blockZ);
                if (!double.IsNaN(row.Available) && !double.IsNaN(st.Distance) && row.Available < st.Distance)
                {
                    double off; bool terrain;
                    model.Sections[blockSection].Blocker(blockOffset, blockZ, out off, out terrain);
                    row.Obstacle = terrain ? "Terreno" : "Calzada";
                    row.Clearance = off;
                    if (row.Available > 0)
                    {
                        double v = StoppingDistance.SpeedFor(row.Available, fl, st.SlopePercent / 100);
                        if (!double.IsNaN(v)) row.Speed = v;
                    }
                }
                rep.Visibility.Add(row);
            }
            return rep;
        }

        /// <summary>
        /// Distancia disponible desde el PK <paramref name="pk"/> (regla de §81): objetivos en las secciones siguientes en el sentido de marcha, sin la del
        /// final del eje; la visual se comprueba en las secciones intermedias. NaN si no se tapa ningún objetivo (se ve hasta el final); 0 si se tapa el
        /// primero. Si se tapa alguno, devuelve la sección, el desplazamiento y la cota de la visual donde se tapa.
        /// </summary>
        public static double Available(VisibilityModel m, double pk, bool reverse, double offset, double eyeHeight, double targetHeight,
            out int blockSection, out double blockOffset, out double blockZ)
        {
            blockSection = -1; blockOffset = double.NaN; blockZ = double.NaN;
            var secs = m.Sections;
            double ax, ay, za; m.Point(pk, offset, out ax, out ay, out za); za += eyeHeight;
            double axisEnd = reverse ? m.Axis.StartPk : m.Axis.EndPk;
            int step = reverse ? -1 : 1;
            // primera sección estrictamente después del observador en el sentido de marcha
            int first = -1;
            if (!reverse) { for (int k = 0; k < secs.Count; k++) if (secs[k].Pk > pk + 1e-9) { first = k; break; } }
            else { for (int k = secs.Count - 1; k >= 0; k--) if (secs[k].Pk < pk - 1e-9) { first = k; break; } }
            if (first < 0) return double.NaN;
            double best = 0;
            for (int q = first; q >= 0 && q < secs.Count; q += step)
            {
                if (Math.Abs(secs[q].Pk - axisEnd) < 1e-3) break; // el objetivo del final del eje no se prueba
                double bx, by, zb; m.Point(secs[q].Pk, offset, out bx, out by, out zb); zb += targetHeight;
                for (int s = first; s != q; s += step)
                {
                    var sec = secs[s];
                    double f0 = (ax - sec.X) * sec.Tx + (ay - sec.Y) * sec.Ty, f1 = (bx - sec.X) * sec.Tx + (by - sec.Y) * sec.Ty;
                    if (Math.Abs(f0 - f1) < 1e-12) continue;
                    double t = f0 / (f0 - f1);
                    double x = ax + (bx - ax) * t, y = ay + (by - ay) * t, z = za + (zb - za) * t;
                    double off = (x - sec.X) * sec.Rx + (y - sec.Y) * sec.Ry;
                    double g = sec.ObstructionAt(off);
                    if (!double.IsNaN(g) && g > z)
                    {
                        blockSection = s; blockOffset = off; blockZ = z;
                        return best;
                    }
                }
                best = Math.Abs(secs[q].Pk - pk);
            }
            return double.NaN;
        }
    }
}
