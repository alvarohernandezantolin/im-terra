using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Fila del Listado de Volúmenes: volumen del tramo que acaba en el PK (spec 039, RF-5).</summary>
    public sealed class VolumesRow
    {
        public double Pk, Fill, Cut, Topsoil, TopsoilCut, TopsoilFill, Boxing;
    }

    /// <summary>Listado de Volúmenes de un segmento: una fila por PK salvo el primero y pie de totales (spec 039, RF-5) [APP §54].</summary>
    public sealed class VolumesTable
    {
        public readonly List<VolumesRow> Rows = new List<VolumesRow>();
        public double TotalFill, TotalCut, TotalTopsoil, TotalTopsoilCut, TotalTopsoilFill, TotalBoxing;
        /// <summary>Superficie de desbroce y su parte bajo el desmonte y bajo el terraplén (m²).</summary>
        public double Clearing, ClearingCut, ClearingFill;
    }

    /// <summary>Tablas derivadas de una cubicación (spec 039, RF-3 a RF-5).</summary>
    public static class CubicationTables
    {
        public static readonly string[] VolumesColumns = { "Terraplén", "Desmonte", "T.Vegetal", "Veg.Des", "Veg.Ter", "Cajeo" };

        /// <summary>
        /// Listado de Volúmenes: el volumen de cada tramo (los volúmenes de partida no entran). <b>T.Vegetal, Veg.Des, Veg.Ter y desbroce son una regla propia por el manual, sin oráculo (D-4)</b>
        /// y el cajeo vale 0 porque la sección tipo no lo tiene.
        /// </summary>
        public static VolumesTable Volumes(CubicationResult r)
        {
            if (r == null) throw new ArgumentNullException("r");
            var t = new VolumesTable();
            foreach (var row in r.Rows.Skip(1))
            {
                t.Rows.Add(new VolumesRow { Pk = row.Pk, Fill = row.VolFill.Total, Cut = row.VolCut.Total, Topsoil = row.VolVeg.Total, TopsoilCut = row.VolVegCut.Total, TopsoilFill = row.VolVegFill.Total });
            }
            t.TotalFill = t.Rows.Sum(x => x.Fill); t.TotalCut = t.Rows.Sum(x => x.Cut); t.TotalTopsoil = t.Rows.Sum(x => x.Topsoil);
            t.TotalTopsoilCut = t.Rows.Sum(x => x.TopsoilCut); t.TotalTopsoilFill = t.Rows.Sum(x => x.TopsoilFill);
            t.Clearing = r.Clearing; t.ClearingCut = r.ClearingCut; t.ClearingFill = r.ClearingFill;
            return t;
        }
    }
}
