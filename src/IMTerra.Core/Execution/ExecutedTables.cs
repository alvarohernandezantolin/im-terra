using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Fila del listado de obra ejecutada: PK, porcentaje y, de desmonte y de terraplén, total, ejecutada y falta (superficies en m² o volúmenes en m³). Un tipo ausente no se lista (<see cref="HasCut"/>, <see cref="HasFill"/>).</summary>
    public sealed class ExecutedTableRow
    {
        public double Pk, Percent;
        public bool HasCut, HasFill;
        /// <summary>Cotas teórica y medida del PK (solo en la certificación rápida; NaN si no hay).</summary>
        public double ZTheo = double.NaN, ZMeas = double.NaN;
        public double CutTotal, CutDone, CutMissing, FillTotal, FillDone, FillMissing;
    }

    /// <summary>Listado de obra ejecutada (superficies o volúmenes) con los totales del pie (spec 040, RF-3 y RF-4) [APP §55].</summary>
    public sealed class ExecutedTable
    {
        /// <summary>Verdadero en el listado de volúmenes.</summary>
        public bool Volumes;
        /// <summary>Listado de la certificación rápida (spec 041): con las columnas de cota teórica y medida y sin las de total.</summary>
        public bool Levels;
        public readonly List<ExecutedTableRow> Rows = new List<ExecutedTableRow>();
        public double CutDone, CutMissing, FillDone, FillMissing;
        public double CutPercent { get { double t = CutDone + CutMissing; return t <= 0 ? 0 : CutDone / t * 100; } }
        public double FillPercent { get { double t = FillDone + FillMissing; return t <= 0 ? 0 : FillDone / t * 100; } }
        public double Done { get { return CutDone + FillDone; } }
        public double Missing { get { return CutMissing + FillMissing; } }
        public double Percent { get { double t = Done + Missing; return t <= 0 ? 0 : Done / t * 100; } }
    }

    /// <summary>Tablas de la obra ejecutada (spec 040, RF-3 y RF-4).</summary>
    public static class ExecutedTables
    {
        /// <summary>Listado de Superficies: una fila por PK; los totales son la suma de las filas (no ponderada por la distancia).</summary>
        public static ExecutedTable Surfaces(ExecutedResult r)
        {
            if (r == null) throw new ArgumentNullException("r");
            var t = new ExecutedTable();
            foreach (var row in r.Rows)
            {
                var a = row.Areas;
                t.Rows.Add(new ExecutedTableRow
                {
                    Pk = row.Pk, Percent = a.Percent, HasCut = a.CutTotal > 0, HasFill = a.FillTotal > 0,
                    CutTotal = a.CutTotal, CutDone = a.CutDone, CutMissing = a.CutMissing, FillTotal = a.FillTotal, FillDone = a.FillDone, FillMissing = a.FillMissing
                });
            }
            t.CutDone = r.CutDone; t.CutMissing = r.CutMissing; t.FillDone = r.FillDone; t.FillMissing = r.FillMissing;
            return t;
        }

        /// <summary>
        /// Listado de Volúmenes: cada fila es el volumen del tramo que <b>empieza</b> en su PK, por áreas medias de las superficies ejecutada y por ejecutar (el último PK no tiene fila);
        /// la columna «Total» sale a 0 como en el programa de referencia [APP §55] (se replica; el volumen total no se calcula).
        /// </summary>
        public static ExecutedTable Volumes(ExecutedResult r)
        {
            if (r == null) throw new ArgumentNullException("r");
            var t = new ExecutedTable { Volumes = true };
            for (int i = 0; i + 1 < r.Rows.Count; i++)
            {
                var a = r.Rows[i].Areas; var b = r.Rows[i + 1].Areas;
                double len = r.Rows[i + 1].Pk - r.Rows[i].Pk;
                var row = new ExecutedTableRow
                {
                    Pk = r.Rows[i].Pk, Percent = a.Percent, HasCut = a.CutTotal > 0, HasFill = a.FillTotal > 0, // como el programa de referencia: los tipos de la fila son los del PK, aunque el tramo siguiente tenga el otro
                    CutDone = len * (a.CutDone + b.CutDone) / 2, CutMissing = len * (a.CutMissing + b.CutMissing) / 2,
                    FillDone = len * (a.FillDone + b.FillDone) / 2, FillMissing = len * (a.FillMissing + b.FillMissing) / 2
                };
                t.Rows.Add(row);
                t.CutDone += row.CutDone; t.CutMissing += row.CutMissing; t.FillDone += row.FillDone; t.FillMissing += row.FillMissing;
            }
            return t;
        }
    }

    /// <summary>Tablas de la certificación rápida (spec 041, RF-5): las de obra ejecutada con las cotas teórica y medida de cada PK.</summary>
    public static class CertificationTables
    {
        public static ExecutedTable Surfaces(CertificationResult r)
        {
            if (r == null) throw new ArgumentNullException("r");
            var t = ExecutedTables.Surfaces(r.ToExecuted());
            t.Levels = true;
            for (int i = 0; i < t.Rows.Count; i++) { t.Rows[i].ZTheo = r.Rows[i].ZTheo; t.Rows[i].ZMeas = r.Rows[i].ZMeas; }
            return t;
        }

        /// <summary>Volumen de cada tramo por áreas medias (como la 040; sin oráculo): la fila de un PK lleva sus cotas y el volumen del tramo que empieza en él.</summary>
        public static ExecutedTable Volumes(CertificationResult r)
        {
            if (r == null) throw new ArgumentNullException("r");
            var t = ExecutedTables.Volumes(r.ToExecuted());
            t.Levels = true;
            for (int i = 0; i < t.Rows.Count; i++) { t.Rows[i].ZTheo = r.Rows[i].ZTheo; t.Rows[i].ZMeas = r.Rows[i].ZMeas; }
            return t;
        }
    }
}
