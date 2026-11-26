using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.WorkUnitCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Unidades de obra (spec 032c): asignarlas a entidades del dibujo y generar el informe de unidades de obra, el de consumos y emisiones y el presupuesto de ejecución material
    /// (exportable a BC3). El cálculo está en <c>IMTerra.Core</c> (carpeta <c>WorkUnits</c>); aquí se piden los datos y se escribe el resultado.
    /// </summary>
    public class WorkUnitCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static WorkUnitSettings Cfg { get { return AppSettings.Current.UnidadesObra; } }

        // ------------------------------------------------------------------ Asignar

        [CommandMethod("ITCP", "ITUOASIGNAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AssignCmd()
        {
            try
            {
                var o = Cfg.Assign;
                if (!OptionsForm.Edit("Asignar unidades de obra", ref o, "Asigna a líneas, polilíneas y bloques una unidad de obra principal y varias complementarias de una base de precios BC3, con su medición (volumen, superficies, longitud o unidad), densidad y dotación. La asignación se guarda en los datos extendidos de la entidad.")) return;
                Cfg.Assign = o;
                var ids = Prompts.Select("Seleccione las entidades (líneas, polilíneas, bloques): ", "LINE,LWPOLYLINE,POLYLINE,INSERT");
                if (ids == null || ids.Length == 0) return;
                var db = CadUtil.Doc.Database;
                var prices = WorkUnitFiles.LoadPriceBase(o.PriceBaseFile);
                var a = WorkUnitService.First(db, ids);
                if (!WorkUnitForm.Edit("Unidades de obra de " + ids.Length + " entidad" + (ids.Length == 1 ? "" : "es"), ref a, prices)) return;
                int n = WorkUnitService.Apply(db, ids, a);
                CadUtil.Msg(a == null ? "Unidades de obra quitadas de " + n + " entidades." : "Unidades de obra asignadas a " + n + " entidades: " + a.ToText().Replace("~", " + ") + ".");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Datos de los informes

        /// <summary>Elementos medidos: las capas del segmento y las entidades del dibujo, según las opciones; con las bases cargadas.</summary>
        internal static WorkUnitResult Collect(WorkUnitSourceOptions o, Func<List<WorkUnitElement>> entities, out string source)
        {
            var elements = new List<WorkUnitElement>();
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(o.SegmentFile))
            {
                string folder;
                var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
                List<double> pks;
                var layers = WorkUnitMeasures.ForSegment(SegmentFiles.Load(seg, folder), new PavementSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular }, out pks);
                elements.AddRange(layers);
                parts.Add(layers.Count + " capas del segmento «" + seg.Name + "» (" + pks.Count + " P.K.)");
            }
            if (o.IncludeEntities && entities != null)
            {
                var ents = entities();
                elements.AddRange(ents);
                parts.Add(ents.Count + " entidades del dibujo");
            }
            if (elements.Count == 0) throw new InvalidOperationException("No hay nada con unidades de obra: indique un segmento con unidades de obra en sus capas (ITFIRMECAPAS) o asigne unidades a entidades (ITUOASIGNAR).");
            source = string.Join(" y ", parts);
            return WorkUnitReport.Build(elements, WorkUnitFiles.LoadPriceBase(o.PriceBaseFile), WorkUnitFiles.LoadAcv(o.AcvFile));
        }

        static string Warnings(WorkUnitResult r)
        {
            return r.Warnings.Count == 0 ? "" : "\n** " + string.Join("\n** ", r.Warnings.Take(6)) + (r.Warnings.Count > 6 ? "\n** …" : "");
        }

        /// <summary>Escribe el listado (texto o CSV según la extensión) y devuelve «Escrito en …» o vacío.</summary>
        static string Save(string path, ListingTable t)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string full = Path.GetFullPath(path.Trim());
            bool csv = full.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
            File.WriteAllText(full, csv ? WorkUnitListings.Csv(t) : WorkUnitListings.Text(t), csv ? new UTF8Encoding(false) : Encoding.GetEncoding(1252));
            return " Escrito en " + full + ".";
        }

        static string Head(ListingTable t, int lines)
        {
            var all = WorkUnitListings.Text(t).Replace("\r\n", "\n").Split('\n');
            return "\n" + string.Join("\n", all.Take(lines)) + (all.Length > lines ? "\n… (use un fichero de salida para ver todo el listado)" : "");
        }

        // ------------------------------------------------------------------ Informe

        internal static string RunReport(WorkUnitSourceOptions o, Func<List<WorkUnitElement>> entities, out ListingTable table)
        {
            string source;
            var res = Collect(o, entities, out source);
            table = WorkUnitListings.Report(res);
            return "Informe de Unidades de Obra: " + res.Rows.Count + " filas de " + source + "." + Save(o.OutputFile, table) + Warnings(res);
        }

        [CommandMethod("ITCP", "ITUOINFORME", CommandFlags.Modal)]
        public void ReportCmd()
        {
            try
            {
                var o = Cfg.Report;
                if (!OptionsForm.Edit("Informe de Unidades de Obra", ref o, "Una fila por unidad de obra aplicada a cada capa de firme del segmento y a cada entidad del dibujo: capítulo, código, descripción, medición geométrica, densidad, dotación y Total (= medición × densidad × dotación).")) return;
                Cfg.Report = o;
                ListingTable t;
                string msg = RunReport(o, () => WorkUnitService.Elements(CadUtil.Doc.Database), out t);
                CadUtil.Msg(msg + Head(t, 14));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Consumos y emisiones

        internal static string RunConsumption(WorkUnitSourceOptions o, Func<List<WorkUnitElement>> entities, out ListingTable table)
        {
            string source;
            var res = Collect(o, entities, out source);
            table = WorkUnitListings.Consumption(res);
            var rows = res.ConsumptionRows;
            if (rows.Count == 0) return "Consumos y emisiones: ninguna de las unidades de obra de " + source + " tiene factores de ACV (base de ACV " + (WorkUnitFiles.ResolveAcv(o.AcvFile) == null ? "no encontrada" : "sin esos códigos") + ")." + Warnings(res);
            return "Consumos y emisiones: " + rows.Count + " filas de " + source + "; CO₂ " + rows.Sum(x => x.Co2).ToString("0.###", Inv) + " kg, energía " + rows.Sum(x => x.EnergyKWh).ToString("0.###", Inv) + " kWh, residuos " + rows.Sum(x => x.Waste).ToString("0.###", Inv) + " t." + Save(o.OutputFile, table) + Warnings(res);
        }

        [CommandMethod("ITCP", "ITUOCONSUMOS", CommandFlags.Modal)]
        public void ConsumptionCmd()
        {
            try
            {
                var o = Cfg.Consumption;
                if (!OptionsForm.Edit("Consumos y emisiones", ref o, "Para cada unidad de obra con factores de ACV (emisiones de CO₂, combustible, agua, energía y residuos), el producto de la medición calculada por cada factor.")) return;
                Cfg.Consumption = o;
                ListingTable t;
                string msg = RunConsumption(o, () => WorkUnitService.Elements(CadUtil.Doc.Database), out t);
                CadUtil.Msg(msg + (t.Rows.Count > 0 ? Head(t, 12) : ""));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Presupuesto

        internal static string RunBudget(WorkUnitBudgetOptions o, Func<List<WorkUnitElement>> entities, out ListingTable table, out Budget budget)
        {
            string source;
            var res = Collect(o, entities, out source);
            budget = WorkUnitBudget.Build(res);
            table = WorkUnitListings.BudgetTable(budget);
            string bc3 = "";
            if (!string.IsNullOrWhiteSpace(o.Bc3File))
            {
                string path = Path.GetFullPath(o.Bc3File.Trim());
                Bc3Writer.Write(path, budget, o.ProjectName, DateTime.Today);
                bc3 = " Exportado a BC3 en " + path + ".";
            }
            return "Presupuesto de Ejecución Material: " + budget.Lines.Count() + " unidades de obra en " + budget.Chapters.Count + " capítulos de " + source + "; total " + budget.Total.ToString("0.00", Inv) + " €." + Save(o.OutputFile, table) + bc3 + Warnings(res);
        }

        [CommandMethod("ITCP", "ITUOPRESUPUESTO", CommandFlags.Modal)]
        public void BudgetCmd()
        {
            try
            {
                var o = Cfg.Budget;
                if (!OptionsForm.Edit("Presupuesto de ejecución material", ref o, "Presupuesto por unidad de obra (medición × precio de la base BC3) con subtotales por capítulo y total; se puede exportar a un fichero BC3 (FIEBDC-3) para un programa de presupuestos.")) return;
                Cfg.Budget = o;
                ListingTable t; Budget b;
                string msg = RunBudget(o, () => WorkUnitService.Elements(CadUtil.Doc.Database), out t, out b);
                CadUtil.Msg(msg + Head(t, 14));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
