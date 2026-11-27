using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.ExecutedCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Obra ejecutada (spec 040): Listado de Obra Ejecutada de un segmento frente al terreno de un estado actual (otro <c>.TRA</c>), en superficies o en volúmenes.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Execution</c>); aquí se piden los datos, se escribe el resultado y se entrega el listado.
    /// </summary>
    public class ExecutedCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static ExecutedSettings Cfg { get { return AppSettings.Current.ObraEjecutada; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string F(double v) { return v.ToString("0.###", Inv); }

        static ExecutedSegmentOptions Segment(ExecutedCadOptions o)
        {
            return new ExecutedSegmentOptions
            {
                PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular,
                Executed = new ExecutedOptions { Area = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea }, Subgrade = o.Layer == CapaMedicion.Subrasante }
            };
        }

        static string Warnings(AreasProfiles info)
        {
            if (info == null || info.Warnings.Count == 0) return "";
            var sb = new StringBuilder("\n  Avisos (" + info.Warnings.Count + "):");
            foreach (string w in info.Warnings.Take(5)) sb.Append("\n    ").Append(w);
            if (info.Warnings.Count > 5) sb.Append("\n    …");
            return sb.ToString();
        }

        /// <summary>Calcula el listado, lo escribe si se pide y devuelve el resumen; <paramref name="table"/> es el listado para la ventana.</summary>
        internal static string Run(ExecutedCadOptions o, out ExecutedTable table)
        {
            if (string.IsNullOrWhiteSpace(o.SegmentFile)) throw new FormatException("Indique el fichero .ITSEG del segmento.");
            if (string.IsNullOrWhiteSpace(o.ActualFile)) throw new FormatException("Indique el fichero .TRA con el terreno del estado actual.");
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            string title = Path.GetFileName(Path.GetFullPath(o.SegmentFile.Trim()));
            var d = SegmentFiles.Load(seg, folder);
            var actual = TraFile.Read(Path.GetFullPath(o.ActualFile.Trim()));
            AreasProfiles info;
            var res = ExecutedSegment.Execute(d, actual, Segment(o), out info);
            bool volumes = o.Kind == TipoListadoObra.Volumenes;
            if (volumes && res.Rows.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K.; amplíe el intervalo.");
            table = volumes ? ExecutedTables.Volumes(res) : ExecutedTables.Surfaces(res);
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = Path.GetFullPath(o.OutputFile.Trim());
                File.WriteAllText(path, path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? ExecutedListing.Csv(table, o.Decimals) : ExecutedListing.Text(table, o.Decimals), new UTF8Encoding(false));
                saved = " Escrito en " + path + ".";
            }
            var sb = new StringBuilder();
            sb.Append("Obra ejecutada del segmento «").Append(title).Append("» (").Append(volumes ? "volúmenes" : "superficies").Append("): ").Append(res.Rows.Count).Append(" P.K. entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            sb.Append("\n  Desmonte: ejecutado ").Append(table.CutDone.ToString("0.000", Inv)).Append(", por ejecutar ").Append(table.CutMissing.ToString("0.000", Inv)).Append(" (").Append(table.CutPercent.ToString("0.00", Inv)).Append(" %).");
            sb.Append("\n  Terraplén: ejecutado ").Append(table.FillDone.ToString("0.000", Inv)).Append(", por ejecutar ").Append(table.FillMissing.ToString("0.000", Inv)).Append(" (").Append(table.FillPercent.ToString("0.00", Inv)).Append(" %).");
            sb.Append("\n  Total: ").Append(table.Percent.ToString("0.00", Inv)).Append(" % ejecutado (").Append(volumes ? "m³" : "m², suma de los P.K.").Append(").");
            sb.Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITOBRAEJECUTADA", CommandFlags.Modal)]
        public void ExecutedCmd()
        {
            try
            {
                var o = Cfg.Executed;
                if (!OptionsForm.Edit("Obra ejecutada de un segmento", ref o, "Listado de Obra Ejecutada como el de el programa de referencia: por P.K. (o por tramo, en volúmenes), la superficie de desmonte y de terraplén total del proyecto, la ejecutada ya en el terreno del estado actual (otro .TRA) y la que falta, con su porcentaje y los totales. Necesita las transversales del terreno original del segmento y las del estado actual.")) return;
                Cfg.Executed = o;
                ExecutedTable t;
                CadUtil.Msg(Run(o, out t));
                ListingCommands.Deliver(ExecutedListing.Table(t, o.Decimals), AppSettings.Current.Listing, o.Kind == TipoListadoObra.Volumenes ? "obra_ejecutada_volumenes" : "obra_ejecutada_superficies");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
