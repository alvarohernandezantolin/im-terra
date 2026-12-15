using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de los comandos de unidades de obra (spec 032c): un ejemplo calculado con el mismo código que los informes (una capa de 120 m³ con cemento,
        // una polilínea de 85,5 m con betún) con la fila de cada informe y el presupuesto; las bases de ejemplo son pequeñas y están en el propio código.

        const string SampleBc3 =
            "~V|IM-Terra|FIEBDC-3/2012|ejemplo||ANSI||\r\n~C|RAIZ##||BASE|0|260101|0|\r\n~D|RAIZ##|05\\1\\1\\|\r\n~C|05#||FIRMES|0|260101|0|\r\n~D|05#|202.0020\\1\\1\\211.0000\\1\\1\\|\r\n" +
            "~C|202.0020|t|CEMENTO PARA ESTABILIZACIÓN|67.15|260101|0|\r\n~C|211.0000|t|BETÚN ASFÁLTICO B15/25|433.96|260101|0|\r\n";
        const string SampleAcv = "cabecera\r\n202.0020;740.816;10.5;3790.027;792.794;0.35;0.03\r\n";

        static void WorkUnitPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var prices = Bc3File.Parse(SampleBc3, "ejemplo");
            var acv = AcvFile.Parse(SampleAcv, "ejemplo");
            var layer = new WorkUnitElement { Kind = "Capa", Name = "Suelocemento", Volume = 120, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Volume, 2.4, 0.05) } };
            var line = new WorkUnitElement { Kind = "Entidad", Name = "Polilínea 1", Length = 85.5, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("211.0000", WorkUnitMeasure.Length, 1, 0.04) } };
            var res = WorkUnitReport.Build(new[] { layer, line }, prices, acv);
            Func<double, string> n = v => v.ToString("0.###", CultureInfo.InvariantCulture);
            var lines = new List<string>();
            string title;
            if (opt is WorkUnitConsumptionOptions)
            {
                title = "Consumos y emisiones (Total × factor de ACV)";
                foreach (var row in res.ConsumptionRows) lines.Add(row.Code + ": Total " + n(row.Total) + " " + row.Unit + " → CO₂ " + n(row.Co2) + " kg, energía " + n(row.EnergyKWh) + " kWh");
                lines.Add("Total CO₂ " + n(res.SumAcv(x => x.Co2)) + " kg");
            }
            else if (opt is WorkUnitBudgetOptions)
            {
                title = "Presupuesto de ejecución material (precio × medición)";
                var b = WorkUnitBudget.Build(res);
                foreach (var l in b.Lines) lines.Add(l.Code + ": " + n(l.Quantity) + " " + l.Unit + " × " + n(l.Price) + " = " + n(l.Amount) + " €");
                lines.Add("TOTAL " + n(b.Total) + " €");
            }
            else if (opt is WorkUnitAssignOptions)
            {
                title = "Asignación: principal y complementarias";
                lines.Add("★ 202.0020  Volumen  densidad 2,4  dotación 0,05");
                lines.Add("   800.0010  Longitud  densidad 1  dotación 1");
                lines.Add("La medición geométrica sale de la capa o la entidad");
            }
            else
            {
                title = "Informe (Total = medición × densidad × dotación)";
                foreach (var row in res.Rows) lines.Add(row.Name + " · " + row.Code + ": " + n(row.Geometric) + " " + row.MeasureUnit + " × " + n(row.Density) + " × " + n(row.Dotation) + " = " + n(row.Total) + " " + row.Unit);
            }
            using (var f = new Font("Segoe UI Semibold", 9f))
            using (var br = new SolidBrush(Color.FromArgb(220, 230, 240)))
                g.DrawString(title, f, br, r.Left + 12, r.Top + 14);
            Info(g, r, false, lines.ToArray());
            Note(g, r, "Ejemplo calculado con el mismo código que los informes; las bases reales son la BC3 y el acv.csv de la instalación de referencia.");
        }
    }
}
