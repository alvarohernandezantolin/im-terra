using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Factores de volumen del diagrama de masas (spec 044, D-3): 1,0 y 1,0 por defecto; el programa de referencia usa desmonte × 1,1 y terraplén × 0,9 [APP §60].</summary>
    public sealed class MassOptions
    {
        public double CutFactor = 1.0, FillFactor = 1.0;
    }

    /// <summary>
    /// Volumen de un tramo entre dos perfiles consecutivos (spec 044, RF-1): <see cref="Pk"/> es el P.K. del perfil en que acaba y
    /// <see cref="PkStart"/> el del anterior; desmonte y terraplén son positivos y ya llevan los factores.
    /// </summary>
    public sealed class MassStretch
    {
        public double PkStart, Pk, Cut, Fill;
        /// <summary>Volumen neto con signo: desmonte positivo, terraplén negativo.</summary>
        public double Net { get { return Cut - Fill; } }
    }

    /// <summary>Tramos del diagrama de masas a partir de los volúmenes por perfil que ya existen (036 y 039).</summary>
    public static class MassCalc
    {
        /// <summary>
        /// Tramos de la cubicación por perfiles de dos <c>.TRA</c> (<see cref="CrossVolumeCalc"/>): los volúmenes de sus filas son
        /// <b>acumulados</b>, el del tramo es la diferencia de dos filas consecutivas [spec 036; APP §60].
        /// </summary>
        public static List<MassStretch> FromCross(CrossVolumeResult r, MassOptions o)
        {
            if (r == null) throw new ArgumentNullException("r");
            o = o ?? new MassOptions();
            var res = new List<MassStretch>();
            for (int k = 1; k < r.Rows.Count; k++)
            {
                var a = r.Rows[k - 1]; var b = r.Rows[k];
                res.Add(new MassStretch { PkStart = a.Pk, Pk = b.Pk, Cut = (b.VolCut - a.VolCut) * o.CutFactor, Fill = (b.VolFill - a.VolFill) * o.FillFactor });
            }
            return res;
        }

        /// <summary>Tramos de la cubicación de un segmento (<see cref="CubicationCalc"/>): cada fila ya trae el volumen del tramo que acaba en su P.K.</summary>
        public static List<MassStretch> FromCubication(CubicationResult r, MassOptions o)
        {
            if (r == null) throw new ArgumentNullException("r");
            o = o ?? new MassOptions();
            var res = new List<MassStretch>();
            for (int k = 1; k < r.Rows.Count; k++)
            {
                var a = r.Rows[k - 1]; var b = r.Rows[k];
                res.Add(new MassStretch { PkStart = a.Pk, Pk = b.Pk, Cut = b.VolCut.Total * o.CutFactor, Fill = b.VolFill.Total * o.FillFactor });
            }
            return res;
        }
    }
}
