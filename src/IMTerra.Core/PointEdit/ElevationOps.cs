using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public enum ElevationMode { Absolute, Relative }

    /// <summary>Cota de una superficie en (X, Y); devuelve <c>false</c> si el punto cae fuera de ella.</summary>
    public delegate bool SurfaceZ(double x, double y, out double z);

    /// <summary>Cambiar cotas de puntos (spec 021, RF-2). Operaciones puras: devuelven un <see cref="EditResult"/>.</summary>
    public static class ElevationOps
    {
        /// <summary>
        /// Cota <b>absoluta</b> (todos al valor) o <b>relativa</b> (se suma el valor). La relativa no toca los puntos sin cota.
        /// </summary>
        public static EditResult SetZ(IEnumerable<EditPoint> points, ElevationMode mode, double value)
        {
            var r = new EditResult();
            int noZ = 0;
            foreach (var p in points)
            {
                r.Selected++;
                double z;
                if (mode == ElevationMode.Absolute) z = value;
                else if (!p.HasZ) { noZ++; continue; }
                else z = p.Z + value;
                if (p.HasZ && p.Z == z) continue;
                var q = p.Clone();
                q.Z = z;
                r.Modified.Add(q);
            }
            if (noZ > 0) r.Warnings.Add(noZ + " puntos sin cota no se han cambiado (cota relativa).");
            r.Info.Add(r.Modified.Count + " puntos con la cota cambiada.");
            return r;
        }

        /// <summary>
        /// «Cota de la superficie»: cada punto toma la cota de la superficie en su X, Y (<b>relativa</b>: más el valor; con
        /// <b>absoluta</b> el valor no se usa). Un punto fuera de la superficie no cambia (como el programa de referencia, §25.13).
        /// </summary>
        public static EditResult ToSurface(IEnumerable<EditPoint> points, ElevationMode mode, double value, SurfaceZ surface)
        {
            var r = new EditResult();
            if (surface == null) { r.Warnings.Add("No hay superficie."); return r; }
            int outside = 0;
            foreach (var p in points)
            {
                r.Selected++;
                double zs;
                if (!surface(p.X, p.Y, out zs) || double.IsNaN(zs)) { outside++; continue; }
                double z = mode == ElevationMode.Relative ? zs + value : zs;
                if (p.HasZ && p.Z == z) continue;
                var q = p.Clone();
                q.Z = z;
                r.Modified.Add(q);
            }
            if (outside > 0) r.Warnings.Add(outside + " puntos fuera de la superficie no se han cambiado.");
            r.Info.Add(r.Modified.Count + " puntos llevados a la cota de la superficie.");
            return r;
        }
    }
}
