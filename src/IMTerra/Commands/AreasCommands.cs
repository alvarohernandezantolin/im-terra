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

[assembly: CommandClass(typeof(IMTerra.Commands.AreasCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Mediciones de áreas (spec 038): Listado de Áreas y Mediciones de Plataforma, de Transversales y de Taludes de un segmento.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Areas</c>); aquí se piden los datos, se escribe el resultado y se entrega el listado. No modifica el dibujo
    /// (salvo la tabla, si se elige).
    /// </summary>
    public class AreasCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static AreasSettings Cfg { get { return AppSettings.Current.Areas; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string F(double v) { return v.ToString("0.###", Inv); }

        static AreasSegmentOptions Segment(AreasBaseOptions o)
        {
            return new AreasSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular };
        }

        static SegmentData Load(AreasBaseOptions o, out string name)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            name = seg.Name;
            return SegmentFiles.Load(seg, folder);
        }

        static AreaCalc Calc(TipoMedicion t) { return t == TipoMedicion.Longitudes ? AreaCalc.Length : t == TipoMedicion.SuperficiesDesarrolladas ? AreaCalc.Developed : AreaCalc.Plan; }

        /// <summary>Escribe el fichero de salida (texto o CSV) si se pidió; devuelve el aviso para el resumen.</summary>
        static string Save(string outputFile, string text, string csv)
        {
            if (string.IsNullOrWhiteSpace(outputFile)) return "";
            string path = Path.GetFullPath(outputFile.Trim());
            File.WriteAllText(path, path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? csv : text, new UTF8Encoding(false));
            return " Escrito en " + path + ".";
        }

        static string Warnings(AreasProfiles info)
        {
            if (info == null || info.Warnings.Count == 0) return "";
            var sb = new StringBuilder("\n  Avisos (" + info.Warnings.Count + "):");
            foreach (string w in info.Warnings.Take(5)) sb.Append("\n    ").Append(w);
            if (info.Warnings.Count > 5) sb.Append("\n    …");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Listado de Áreas

        internal static string RunAreas(AreasCadOptions o, out AreasResult result)
        {
            string name;
            var d = Load(o, out name);
            AreasProfiles info;
            var opt = Segment(o);
            opt.Area = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea };
            result = AreasSegment.Areas(d, opt, out info);
            string saved = Save(o.OutputFile, AreasListing.Text(result), AreasListing.Csv(result));
            var sb = new StringBuilder();
            sb.Append("Listado de áreas del segmento «").Append(name).Append("»: ").Append(result.Rows.Count).Append(" P.K. entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            sb.Append("\n  Superficie de ocupación: ").Append(result.OccupationTotal.ToString("0.000", Inv)).Append(" m²; asiento de terraplén: ").Append(result.SettlementTotal.ToString("0.000", Inv)).Append(" m².");
            sb.Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITAREAS", CommandFlags.Modal)]
        public void AreasCmd()
        {
            try
            {
                var o = Cfg.Areas;
                if (!OptionsForm.Edit("Listado de áreas", ref o, "Listado de áreas de un segmento por P.K., como «Listado de Áreas» de el programa de referencia: tierra vegetal, terraplén, desmonte (tierra, tránsito y roca), superficie de ocupación y asiento de terraplén. Las áreas son las del terreno contra la subrasante, con los factores de desmonte y terraplén y la superficie mínima. Necesita las transversales del terreno del segmento.")) return;
                Cfg.Areas = o;
                AreasResult r;
                CadUtil.Msg(RunAreas(o, out r));
                ListingCommands.Deliver(AreasListing.Table(r), AppSettings.Current.Listing, "listado_de_areas");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Mediciones de Plataforma

        internal static string RunPlatform(PlatformCadOptions o, out TramoTable result)
        {
            string name;
            var d = Load(o, out name);
            AreasProfiles info;
            Func<string, bool> include = null;
            if (!string.IsNullOrWhiteSpace(o.Vectors))
            {
                var wanted = o.Vectors.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
                var known = AreasSegment.VectorNames(d.Section);
                foreach (string w in wanted)
                    if (!known.Contains(w, StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("No existe el vector «" + w + "». Los de la sección son: " + string.Join("; ", known) + ".");
                include = n => wanted.Contains(n, StringComparer.OrdinalIgnoreCase);
            }
            result = AreasSegment.Platform(d, Segment(o), o.Calc == PlantaAlzado.Alzado, include, out info);
            string saved = Save(o.OutputFile, AreasListing.Text(result), AreasListing.Csv(result));
            var sb = new StringBuilder();
            sb.Append("Mediciones de plataforma (").Append(o.Calc == PlantaAlzado.Alzado ? "alzado" : "planta").Append(") del segmento «").Append(name).Append("»: ").Append(result.Rows.Count).Append(" tramos entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            for (int i = 0; i < result.Columns.Length; i++) sb.Append("\n  ").Append(result.Columns[i]).Append(": ").Append(result.Totals[i].ToString("0.000", Inv)).Append(" m²");
            sb.Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITMEDPLATAFORMA", CommandFlags.Modal)]
        public void PlatformCmd()
        {
            try
            {
                var o = Cfg.Platform;
                if (!OptionsForm.Edit("Mediciones de plataforma", ref o, "Superficie en planta o desarrollada de cada vector de la plataforma de un segmento por tramos entre P.K. (anchura × distancia al P.K. siguiente), como «Mediciones de Plataforma» de el programa de referencia. No necesita las transversales del terreno.")) return;
                Cfg.Platform = o;
                TramoTable t;
                CadUtil.Msg(RunPlatform(o, out t));
                ListingCommands.Deliver(AreasListing.Table(t), AppSettings.Current.Listing, "mediciones_de_plataforma");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Mediciones de Transversales

        internal static string RunTransversals(TransversalsCadOptions o, out TramoTable result)
        {
            string name;
            var d = Load(o, out name);
            AreasProfiles info;
            var opt = Segment(o); opt.Subgrade = o.Layer == CapaMedicion.Subrasante;
            result = AreasSegment.Transversals(d, opt, Calc(o.Calc), out info);
            string saved = Save(o.OutputFile, AreasListing.Text(result), AreasListing.Csv(result));
            var sb = new StringBuilder();
            sb.Append(result.Title).Append(" del segmento «").Append(name).Append("»: ").Append(result.Rows.Count).Append(" tramos entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            for (int i = 0; i < result.Totals.Length; i++) if (Math.Abs(result.Totals[i]) > 1e-9) sb.Append("\n  ").Append(result.TotalNames[i]).Append(": ").Append(result.Totals[i].ToString("0.000", Inv));
            foreach (var e in result.Extras) if (e.Value > 0) sb.Append("\n  ").Append(e.Key).Append(": ").Append(e.Value.ToString("0.000", Inv));
            sb.Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITMEDTRANSVERSALES", CommandFlags.Modal)]
        public void TransversalsCmd()
        {
            try
            {
                var o = Cfg.Transversals;
                if (!OptionsForm.Edit("Mediciones de transversales", ref o, "Superficies (en planta o desarrolladas) o longitudes de la coronación en terraplén y en desmonte, los taludes, los muros y las cunetas de un segmento por tramos entre P.K., como «Mediciones de Transversales» de el programa de referencia. La coronación es toda la polilínea de la sección repartida por la rasante frente al terreno. Necesita las transversales del terreno del segmento.")) return;
                Cfg.Transversals = o;
                TramoTable t;
                CadUtil.Msg(RunTransversals(o, out t));
                ListingCommands.Deliver(AreasListing.Table(t), AppSettings.Current.Listing, "mediciones_de_transversales");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Mediciones de Taludes

        internal static string RunSlopes(SlopesCadOptions o, out TramoTable result)
        {
            string name;
            var d = Load(o, out name);
            AreasProfiles info;
            result = AreasSegment.Slopes(d, Segment(o), Calc(o.Calc), out info);
            string saved = Save(o.OutputFile, AreasListing.Text(result), AreasListing.Csv(result));
            var sb = new StringBuilder();
            sb.Append(result.Title).Append(" del segmento «").Append(name).Append("»: ").Append(result.Rows.Count).Append(" tramos entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            for (int i = 0; i < result.Totals.Length; i++) if (Math.Abs(result.Totals[i]) > 1e-9) sb.Append("\n  ").Append(result.TotalNames[i]).Append(": ").Append(result.Totals[i].ToString("0.000", Inv));
            sb.Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITMEDTALUDES", CommandFlags.Modal)]
        public void SlopesCmd()
        {
            try
            {
                var o = Cfg.Slopes;
                if (!OptionsForm.Edit("Mediciones de taludes", ref o, "Superficies (en planta o desarrolladas) o longitudes de los taludes de terraplén y de desmonte de un segmento por lado y tramo entre P.K., con el desmonte desglosado en tierra, tránsito y roca, como «Mediciones de Taludes» de el programa de referencia. Necesita las transversales del terreno del segmento.")) return;
                Cfg.Slopes = o;
                TramoTable t;
                CadUtil.Msg(RunSlopes(o, out t));
                ListingCommands.Deliver(AreasListing.Table(t), AppSettings.Current.Listing, "mediciones_de_taludes");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
