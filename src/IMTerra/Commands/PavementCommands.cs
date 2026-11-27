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

[assembly: CommandClass(typeof(IMTerra.Commands.PavementCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Capas de firme (spec 032b1): editar las capas de la sección tipo de un segmento y medir su superficie y su volumen por P.K.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Pavement</c>); aquí se piden los datos y se escribe el resultado. No modifica el dibujo.
    /// </summary>
    public class PavementCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static PavementSettings Cfg { get { return AppSettings.Current.Firmes; } }

        /// <summary>Catálogo y materiales de la carpeta dada o de la instalación de REF; null si no existen (las capas se definen a mano).</summary>
        internal static void LoadCatalog(string configured, out FirmCatalog catalog, out MaterialLibrary library)
        {
            catalog = null; library = null;
            string dir = PavementFiles.Resolve(configured);
            if (dir == null) return;
            catalog = CatFile.Read(PavementFiles.CatalogPath(dir));
            string mtr = PavementFiles.MaterialsPath(dir);
            if (File.Exists(mtr)) library = MtrFile.Read(mtr);
        }

        // ------------------------------------------------------------------ Capas

        /// <summary>Abre el .ITSEC para editar sus capas (devuelve el modelo y el catálogo cargados).</summary>
        internal static PavementLayersModel OpenLayers(PavementLayersOptions o, out FirmCatalog catalog, out MaterialLibrary library)
        {
            var model = PavementLayersModel.Open(o.SectionFile);
            LoadCatalog(o.CatalogFolder, out catalog, out library);
            return model;
        }

        [CommandMethod("ITCP", "ITFIRMECAPAS", CommandFlags.Modal)]
        public void LayersCmd()
        {
            try
            {
                var o = Cfg.Layers;
                if (!OptionsForm.Edit("Capas de firme de la sección tipo", ref o, "Define las capas del firme (nombre, material y espesor) de cada vector de la plataforma en un .ITSEC, a mano o con una sección del catálogo de firmes de REF. La suma de espesores no puede superar el espesor del firme.")) return;
                Cfg.Layers = o;
                FirmCatalog cat; MaterialLibrary lib;
                var model = OpenLayers(o, out cat, out lib);
                if (!PavementLayersForm.Edit(model, cat, lib, WorkUnitFiles.LoadPriceBase(AppSettings.Current.UnidadesObra.Assign.PriceBaseFile))) return;
                string saved = model.Save();
                int n = model.Section.Left.Concat(model.Section.Right).Count(v => v.Layers.Count > 0);
                CadUtil.Msg("Capas de firme guardadas en " + saved + " (" + n + " vectores con capas; copia .BAK).");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Medir

        /// <summary>Mide las capas del segmento, escribe el fichero de salida si se pidió y devuelve el resumen y la medición.</summary>
        internal static string RunMeasure(PavementMeasureCadOptions o, out PavementMeasurement result)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            FirmCatalog cat; MaterialLibrary lib;
            LoadCatalog(o.CatalogFolder, out cat, out lib);
            var so = new PavementSegmentOptions
            {
                PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular,
                Measure = new PavementMeasureOptions { Rule = (VolumeRule)(int)o.Rule, IncludeVerges = o.IncludeVerges, Library = lib }
            };
            List<double> pks;
            result = PavementSegment.Measure(seg, folder, so, out pks);
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = Path.GetFullPath(o.OutputFile.Trim());
                bool csv = path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
                string text = csv ? PavementListing.Csv(result, o.Listing == ListadoFirme.PorMaterial)
                    : o.Listing == ListadoFirme.PorMaterial ? PavementListing.ByMaterial(result) : PavementListing.ByPk(result);
                File.WriteAllText(path, text, csv ? new UTF8Encoding(false) : Encoding.GetEncoding(1252));
                saved = " Escrito en " + path + ".";
            }
            var sb = new StringBuilder();
            sb.Append("Capas de firme del segmento «").Append(seg.Name).Append("»: ").Append(pks.Count).Append(" P.K. entre ").Append(pks[0].ToString("0.###", Inv)).Append(" y ").Append(pks[pks.Count - 1].ToString("0.###", Inv)).Append(".");
            foreach (var kv in result.VolumeByLayer()) sb.Append("\n  ").Append(kv.Key).Append(": ").Append(kv.Value.ToString("0.000", Inv)).Append(" m³");
            sb.Append("\n  Volumen total: ").Append(result.TotalVolume.ToString("0.000", Inv)).Append(" m³.").Append(saved);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Mediciones de Firmes (spec 032b2)

        /// <summary>Calcula «Mediciones de Firmes» del segmento, escribe el fichero de salida si se pidió y devuelve el resumen y el resultado.</summary>
        internal static string RunMediciones(PavementMedicionesOptions o, out MedicionesResult result)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            List<double> pks;
            result = PavementSegment.Mediciones(seg, folder, new PavementSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular, VolumeFactor = o.VolumeFactor }, out pks);
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = Path.GetFullPath(o.OutputFile.Trim());
                bool csv = path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
                File.WriteAllText(path, csv ? PavementMedicionesListing.Csv(result) : PavementMedicionesListing.Text(result), csv ? new UTF8Encoding(false) : new UTF8Encoding(false));
                saved = " Escrito en " + path + ".";
            }
            var t = result.Totals;
            var sb = new StringBuilder();
            sb.Append("Mediciones de Firmes del segmento «").Append(seg.Name).Append("»: ").Append(result.Rows.Count).Append(" tramos entre ").Append(pks[0].ToString("0.###", Inv)).Append(" y ").Append(pks[pks.Count - 1].ToString("0.###", Inv)).Append(".");
            sb.Append("\n  Superficie de calzada: ").Append(t[4].ToString("0.000", Inv)).Append(" m²; arcén izquierdo ").Append(t[5].ToString("0.000", Inv)).Append(" m², derecho ").Append(t[6].ToString("0.000", Inv)).Append(" m²");
            sb.Append("\n  Bandas exteriores: izquierda ").Append(t[2].ToString("0.000", Inv)).Append(" m, derecha ").Append(t[3].ToString("0.000", Inv)).Append(" m; interiores ").Append((t[0] + t[1]).ToString("0.000", Inv)).Append(" m");
            sb.Append("\n  Volumen de firme: ").Append(t[7].ToString("0.000", Inv)).Append(" m³.").Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITFIRMEMEDICIONES", CommandFlags.Modal)]
        public void MedicionesCmd()
        {
            try
            {
                var o = Cfg.Mediciones;
                if (!OptionsForm.Edit("Mediciones de Firmes", ref o, "Listado de mediciones de un segmento por tramos entre P.K.: longitud de bandas exteriores, superficies de calzada y de arcén y volumen de firme, con el acumulado y los totales, como «Mediciones de Firmes» de el programa de referencia. Usa el eje, la rasante, el peralte y el sobreancho del segmento y su sección tipo con capas.")) return;
                Cfg.Mediciones = o;
                MedicionesResult m;
                CadUtil.Msg(RunMediciones(o, out m));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITFIRMEMEDIR", CommandFlags.Modal)]
        public void MeasureCmd()
        {
            try
            {
                var o = Cfg.Measure;
                if (!OptionsForm.Edit("Medición de capas de firme", ref o, "Mide la superficie y el volumen de cada capa de firme de un segmento por P.K.: superficie del polígono de la capa (bajo la superficie del vector, con el talud del firme) por la distancia al P.K. siguiente. Usa el eje, la rasante, el peralte y el sobreancho del segmento y las capas de su .ITSEC.")) return;
                Cfg.Measure = o;
                PavementMeasurement m;
                CadUtil.Msg(RunMeasure(o, out m));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
