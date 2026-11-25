using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Listado, totales y dibujo de la cubicación por perfiles (spec 036, RF-8, RF-10).</summary>
    static partial class Program
    {
        static void TestCrossVolumeReport()
        {
            var a = RectDoc(100, 0, 10, 20); var b = RectDoc(102, 0, 10, 20);
            var r = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { VegThickness = 0.5, CutFactor = 1, FillFactor = 1 });
            var t = CrossVolumeReport.Table(r);
            Check(t.Columns.Select(c => c.Header).SequenceEqual(new[] { "P.K.", "Sup.Des.", "Sup.Ter.", "Sup.Veg.", "Vol.Des.", "Vol.Ter.", "Vol.Veg." }) && t.Rows.Count == 3, "columnas del listado de el programa de referencia");
            var f = t.Format(false);
            Check(f[2][0] == "20.000" && f[2][5] == "500.000" && f[1][3] == "5.000" && f[2][6] == "100.000", "valores del listado: " + string.Join(" | ", f[2]));
            var pi = CrossVolumeReport.Table(r, 3, true);
            Check(pi.Columns.Count == 11 && pi.Format(false)[2][1] == "10.000" && pi.Format(false)[2][9] == "250.000", "listado con intervalos: distancia y volumen parcial");
            var tot = CrossVolumeReport.Totals(r).Format(true);
            Check(tot.Length == 5 && tot[1][0] == "Volumen Terraplén" && tot[1][1] == "500,000" && tot[3][1] == "-500,000" && tot[4][0] == "Superficie Desbroce", "totales con coma decimal: " + tot[3][1]);
            string text = CrossVolumeReport.Text(r);
            Check(text.Contains("Vol.Ter.") && text.Contains("Volumen Neto"), "informe de texto");
            Check(CrossVolumeReport.Text(CrossVolumeCalc.Run(a, RectDoc(102, 100), new CrossVolumeOptions())).Contains("Aviso:"), "los avisos van al informe");
            string csv = ListingCsv.ToText(t, FieldSeparator.PuntoYComa, true, true);
            Check(csv.Split('\n')[0].StartsWith("P.K.;Sup.Des.") && csv.Contains("500,000"), "CSV con coma decimal");
        }

        static void TestCrossVolumeDraw()
        {
            var ini = new TraDocument(); var fin = new TraDocument();
            foreach (double pk in new[] { 0.0, 10, 20 })
            {
                var p = new TraProfile { Pk = pk }; p.Points.Add(new TraPoint { Offset = -10, Elevation = 100 }); p.Points.Add(new TraPoint { Offset = 10, Elevation = 100 }); ini.Profiles.Add(p);
                var q = new TraProfile { Pk = pk }; q.Points.Add(new TraPoint { Offset = -5, Elevation = 98 }); q.Points.Add(new TraPoint { Offset = 5, Elevation = 102 }); fin.Profiles.Add(q);
            }
            var o = new CrossVolumeOptions();
            var r = CrossVolumeCalc.Run(ini, fin, o);
            var plan = CrossVolumeDraw.Build(ini, fin, r, o, new XYZ(0, 0, 0));
            Check(plan.OnLayer("CUBIC-INICIAL").Count() == 3 && plan.OnLayer("CUBIC-FINAL").Count() == 3 && plan.OnLayer("CUBIC-EJE").Count() == 3, "un perfil inicial, uno final y un eje por P.K.");
            Check(plan.OnLayer("CUBIC-DESMONTE").Count() == 3 && plan.OnLayer("CUBIC-TERRAPLEN").Count() == 3 && plan.OnLayer("CUBIC-DESMONTE").All(p => p.Closed && p.Points.Count == 4), "una superficie de desmonte y otra de terraplén por P.K., cerradas");
            Check(plan.OnLayer("CUBIC-TEXTO").First().Text == "P.K.= 0.000  Des=5.00  Ter=5.00", "rótulo: " + plan.OnLayer("CUBIC-TEXTO").First().Text);
            Check(plan.Items.GroupBy(p => p.ProfileNumber).Count() == 3, "las primitivas se agrupan por perfil");
            Check(CrossVolumeDraw.Build(ini, fin, new CrossVolumeResult(), o, new XYZ(0, 0, 0)).Count == 0, "sin filas no se dibuja nada");
            var plan2 = CrossVolumeDraw.Build(ini, fin, CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions { PkStart = 10, PkEnd = 10 }), o, new XYZ(0, 0, 0));
            Check(plan2.OnLayer("CUBIC-INICIAL").Count() == 1, "solo los P.K. cubicados");
        }

        static void TestCrossVolumeBoundary()
        {
            var axis = new PlanAxis();
            axis.Elements.Add(new AxisElement { Kind = AxisKind.Line, Pk = 0, X = 0, Y = 0, Azimuth = 100, Length = 100 });   // hacia el este
            Func<double, double, double, double, IList<double[]>> rect = (x0, y0, x1, y1) => new List<double[]> { new[] { x0, y0 }, new[] { x1, y0 }, new[] { x1, y1 }, new[] { x0, y1 } };
            var polys = new List<IList<double[]>> { rect(20, -10, 60, 5) };
            var l = CrossVolumeBoundary.Limits(axis, polys, 30);
            Check(l != null && Math.Abs(l[0] + 5) < 1e-9 && Math.Abs(l[1] - 10) < 1e-9, "límites a la derecha (sur) 10 y a la izquierda (norte) 5: " + (l == null ? "nulo" : l[0] + ", " + l[1]));
            var fuera = CrossVolumeBoundary.Limits(axis, polys, 70);
            Check(fuera != null && fuera[0] == 0 && fuera[1] == 0, "un corte fuera de la frontera no tiene superficie");
            Check(CrossVolumeBoundary.Limits(axis, null, 30) == null && CrossVolumeBoundary.LimitFunction(axis, new List<IList<double[]>>()) == null, "sin fronteras no hay límites");
            var dos = new List<IList<double[]>> { rect(20, -10, 60, -4), rect(20, 2, 60, 8) };
            var l2 = CrossVolumeBoundary.Limits(axis, dos, 40);
            Check(Math.Abs(l2[0] + 8) < 1e-9 && Math.Abs(l2[1] - 10) < 1e-9, "dos fronteras: envolvente de ambas");
            // con el cálculo: frontera de 4 m de ancho a cada lado
            var a = RectDoc(100, 25, 30, 35); var b = RectDoc(102, 25, 30, 35);
            var f = CrossVolumeBoundary.LimitFunction(axis, new List<IList<double[]>> { rect(20, -2, 60, 2) });
            var r = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { Limits = f });
            Check(Math.Abs(r.Rows[0].SupFill - 8) < 1e-9 && Math.Abs(r.TotalFill - 80) < 1e-9, "superficie limitada por la frontera: 4 × 2 = 8 y volumen 80");
        }
    }
}
