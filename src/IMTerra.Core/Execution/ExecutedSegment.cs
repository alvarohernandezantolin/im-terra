using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Opciones de la obra ejecutada de un segmento (spec 040, RF-7): intervalo de PK y opciones del cálculo.</summary>
    public sealed class ExecutedSegmentOptions
    {
        /// <summary>P.K. inicial y final (0 o menor en el final = el final del eje), intervalo (m) y puntos singulares, como en las mediciones de áreas.</summary>
        public double PkStart, PkEnd;
        public double Interval = 5;
        public bool Singular = true;
        public ExecutedOptions Executed = new ExecutedOptions();
    }

    /// <summary>Obra ejecutada de un segmento propio: eje, rasante, sección tipo (<c>.ITSEC</c>), terreno original (<c>.TRA</c>) y terreno del estado actual (otro <c>.TRA</c>) (spec 040, RF-1, RF-2 y RF-7).</summary>
    public static class ExecutedSegment
    {
        /// <summary>
        /// Obra ejecutada del segmento frente al terreno del estado actual. El terreno actual se interpola entre sus PK (con aviso) como el original; si no cubre algún PK se lanza
        /// <see cref="InvalidOperationException"/>. Los avisos (<c>info.Warnings</c>) incluyen la obra ejecutada de más.
        /// </summary>
        public static ExecutedResult Execute(SegmentData d, TraDocument actual, ExecutedSegmentOptions o, out AreasProfiles info)
        {
            o = o ?? new ExecutedSegmentOptions();
            if (actual == null || actual.Profiles.Count == 0) throw new InvalidOperationException("Falta el terreno del estado actual (.TRA con transversales).");
            var seg = new AreasSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular, Area = o.Executed.Area, Subgrade = o.Executed.Subgrade };
            info = AreasSegment.Build(d, seg, true);
            var warnings = info.Warnings;
            var res = ExecutedWork.Build(info.Pks, info.Profiles, pk => AreasSegment.TerrainAt(actual, pk, warnings), o.Executed);
            if (res.Excess > 1e-6)
                warnings.Add("Hay obra ejecutada de más (" + res.Excess.ToString("0.###", CultureInfo.InvariantCulture) + " m²·PK de exceso): el estado actual pasa del proyecto y ese exceso no suma a lo ejecutado.");
            return res;
        }

        /// <summary>Listado de Superficies del segmento.</summary>
        public static ExecutedTable Surfaces(SegmentData d, TraDocument actual, ExecutedSegmentOptions o, out AreasProfiles info)
        {
            return ExecutedTables.Surfaces(Execute(d, actual, o, out info));
        }

        /// <summary>Listado de Volúmenes del segmento (hacen falta al menos dos PK).</summary>
        public static ExecutedTable Volumes(SegmentData d, TraDocument actual, ExecutedSegmentOptions o, out AreasProfiles info)
        {
            var r = Execute(d, actual, o, out info);
            if (r.Rows.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K.; amplíe el intervalo.");
            return ExecutedTables.Volumes(r);
        }
    }
}
