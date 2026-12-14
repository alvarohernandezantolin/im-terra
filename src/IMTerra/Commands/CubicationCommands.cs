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

[assembly: CommandClass(typeof(IMTerra.Commands.CubicationCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Cubicación por segmento (spec 039): Listado de Cubicación y Listado de Volúmenes de un segmento con las áreas por PK de la spec 038.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Cubication</c>); aquí se piden los datos, se escribe el resultado y se entrega el listado.
    /// </summary>
    public class CubicationCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static CubicationSettings Cfg { get { return AppSettings.Current.Cubicacion; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string F(double v) { return v.ToString("0.###", Inv); }

        static CubicationSegmentOptions Segment(CubicationBaseOptions o, double initialCut, double initialFill, double initialTopsoil)
        {
            return new CubicationSegmentOptions
            {
                PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular,
                Cubication = new CubicationOptions
                {
                    Method = o.Method == MetodoVolumenSegmento.Prismatoides ? SegmentVolumeMethod.Prismatoid : SegmentVolumeMethod.AverageAreas,
                    InitialCut = initialCut, InitialFill = initialFill, InitialTopsoil = initialTopsoil,
                    Area = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea }
                }
            };
        }

        static SegmentData Load(AreasBaseOptions o, out string title)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            title = Path.GetFileName(Path.GetFullPath(o.SegmentFile.Trim()));
            return SegmentFiles.Load(seg, folder);
        }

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

        static CubicationLayout Layout(TipoListadoCubicacion t) { return t == TipoListadoCubicacion.PorLados ? CubicationLayout.BySides : t == TipoListadoCubicacion.Acumulado ? CubicationLayout.Accumulated : CubicationLayout.Normal; }

        // ------------------------------------------------------------------ Listado de Cubicación

        internal static string RunCubicate(CubicationCadOptions o, out CubicationResult result)
        {
            string title;
            var d = Load(o, out title);
            AreasProfiles info;
            result = CubicationSegment.Cubicate(d, Segment(o, o.InitialCut, o.InitialFill, o.InitialTopsoil), out info);
            var layout = Layout(o.Layout);
            string saved = Save(o.OutputFile, CubicationListing.Text(result, title, layout, o.Decimals), CubicationListing.Csv(result, layout, o.Decimals));
            var sb = new StringBuilder();
            sb.Append("Cubicación del segmento «").Append(title).Append("»: ").Append(result.Rows.Count).Append(" P.K. entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            sb.Append("\n  Volumen de desmonte: ").Append(result.TotalCut.Total.ToString("0.000", Inv)).Append(" m³; terraplén: ").Append(result.TotalFill.Total.ToString("0.000", Inv)).Append(" m³.");
            sb.Append("\n  Neto (desmonte − terraplén): ").Append(result.Net.ToString("0.000", Inv)).Append(" m³");
            if (result.TotalVeg.Total > 0) sb.Append("; tierra vegetal: ").Append(result.TotalVeg.Total.ToString("0.000", Inv)).Append(" m³; superficie de desbroce: ").Append(result.Clearing.ToString("0.000", Inv)).Append(" m²");
            sb.Append(".").Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITSEGCUBICAR", CommandFlags.Modal)]
        public void CubicateCmd()
        {
            try
            {
                var o = Cfg.Cubication;
                if (!OptionsForm.Edit("Cubicación de un segmento", ref o, "Listado de cubicación de un segmento por P.K., como «Listado de Cubicación» de el programa de referencia: superficies de desmonte, terraplén y tierra vegetal y volúmenes acumulados, por áreas medias o prismatoides, normal, acumulado o por lados, con los volúmenes de partida y los factores. Necesita las transversales del terreno del segmento.")) return;
                Cfg.Cubication = o;
                CubicationResult r;
                CadUtil.Msg(RunCubicate(o, out r));
                ListingCommands.Deliver(CubicationListing.Table(r, Layout(o.Layout), o.Decimals), AppSettings.Current.Listing, "listado_de_cubicacion");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Listado de Volúmenes

        internal static string RunVolumes(VolumesCadOptions o, out VolumesTable result)
        {
            string title;
            var d = Load(o, out title);
            AreasProfiles info;
            result = CubicationSegment.Volumes(d, Segment(o, 0, 0, 0), out info);
            string saved = Save(o.OutputFile, CubicationListing.Text(result, o.Decimals), CubicationListing.Csv(result, o.Decimals));
            var sb = new StringBuilder();
            sb.Append("Volúmenes del segmento «").Append(title).Append("»: ").Append(result.Rows.Count).Append(" tramos entre ").Append(F(info.Pks[0])).Append(" y ").Append(F(info.Pks[info.Pks.Count - 1])).Append(".");
            sb.Append("\n  Terraplén: ").Append(result.TotalFill.ToString("0.000", Inv)).Append(" m³; desmonte: ").Append(result.TotalCut.ToString("0.000", Inv)).Append(" m³");
            if (result.TotalTopsoil > 0) sb.Append("; tierra vegetal: ").Append(result.TotalTopsoil.ToString("0.000", Inv)).Append(" m³; desbroce: ").Append(result.Clearing.ToString("0.000", Inv)).Append(" m²");
            sb.Append(".").Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITSEGVOLUMENES", CommandFlags.Modal)]
        public void VolumesCmd()
        {
            try
            {
                var o = Cfg.Volumes;
                if (!OptionsForm.Edit("Volúmenes de un segmento", ref o, "Volumen de cada tramo de un segmento entre P.K. consecutivos (terraplén, desmonte, tierra vegetal bajo desmonte y bajo terraplén) con los totales, como «Listado de Volúmenes» de el programa de referencia. Necesita las transversales del terreno del segmento.")) return;
                Cfg.Volumes = o;
                VolumesTable t;
                CadUtil.Msg(RunVolumes(o, out t));
                ListingCommands.Deliver(CubicationListing.Table(t, o.Decimals), AppSettings.Current.Listing, "listado_de_volumenes");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
