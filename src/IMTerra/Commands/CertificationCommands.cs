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

[assembly: CommandClass(typeof(IMTerra.Commands.CertificationCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Certificación rápida (spec 041): obra ejecutada de un segmento a partir de un fichero de puntos medidos sobre el eje, en superficies o en volúmenes, con las cotas teórica y medida de cada PK.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Execution</c>); aquí se piden los datos, se escribe el resultado y se entrega el listado.
    /// </summary>
    public class CertificationCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static CertificationSettings Cfg { get { return AppSettings.Current.CertRapida; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string F(double v) { return v.ToString("0.###", Inv); }

        static CertificationSegmentOptions Segment(CertificationCadOptions o)
        {
            return new CertificationSegmentOptions
            {
                PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular, MaxDistance = o.MaxDistance,
                Certification = new CertificationOptions { Area = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea }, Subgrade = o.Layer == CapaMedicion.Subrasante }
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

        /// <summary>Lee los puntos con el formato que se adivina de sus primeras líneas (num x y z por defecto).</summary>
        static List<PointRecord> ReadPoints(string file)
        {
            string path = Path.GetFullPath(file.Trim());
            var fmt = PointFile.Guess(PointFile.ReadLines(path, 30));
            var errors = new List<string>();
            var pts = PointFile.Read(path, fmt, errors);
            if (pts.Count == 0) throw new InvalidOperationException("El fichero de puntos no tiene ningún punto legible" + (errors.Count > 0 ? ": " + errors[0] : "."));
            return pts;
        }

        /// <summary>Calcula el listado, lo escribe si se pide y devuelve el resumen; <paramref name="table"/> es el listado para la ventana.</summary>
        internal static string Run(CertificationCadOptions o, out ExecutedTable table)
        {
            if (string.IsNullOrWhiteSpace(o.SegmentFile)) throw new FormatException("Indique el fichero .ITSEG del segmento.");
            if (string.IsNullOrWhiteSpace(o.PointsFile)) throw new FormatException("Indique el fichero de puntos medidos.");
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            string title = Path.GetFileName(Path.GetFullPath(o.SegmentFile.Trim()));
            var d = SegmentFiles.Load(seg, folder);
            var points = ReadPoints(o.PointsFile);
            AreasProfiles info;
            CertificationResult res;
            bool volumes = o.Kind == TipoListadoObra.Volumenes;
            var opt = Segment(o);
            table = volumes ? CertificationSegment.Volumes(d, points, opt, out info, out res) : CertificationSegment.Surfaces(d, points, opt, out info, out res);
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = Path.GetFullPath(o.OutputFile.Trim());
                File.WriteAllText(path, path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? ExecutedListing.Csv(table, o.Decimals) : ExecutedListing.Text(table, o.Decimals), new UTF8Encoding(false));
                saved = " Escrito en " + path + ".";
            }
            if (!string.IsNullOrWhiteSpace(o.StateFile))
            {
                string tra = Path.GetFullPath(o.StateFile.Trim());
                TraFile.Write(CertificationSegment.EstimatedTra(info, res, o.Layer == CapaMedicion.Subrasante), tra, true);
                saved += " Estado estimado escrito en " + tra + ".";
            }
            var sb = new StringBuilder();
            sb.Append("Certificación rápida del segmento «").Append(title).Append("» (").Append(volumes ? "volúmenes" : "superficies").Append("): ").Append(res.Rows.Count).Append(" P.K. entre ").Append(F(res.Rows[0].Pk)).Append(" y ").Append(F(res.Rows[res.Rows.Count - 1].Pk)).Append(".");
            sb.Append("\n  Desmonte: ejecutado ").Append(table.CutDone.ToString("0.000", Inv)).Append(", por ejecutar ").Append(table.CutMissing.ToString("0.000", Inv)).Append(" (").Append(table.CutPercent.ToString("0.00", Inv)).Append(" %).");
            sb.Append("\n  Terraplén: ejecutado ").Append(table.FillDone.ToString("0.000", Inv)).Append(", por ejecutar ").Append(table.FillMissing.ToString("0.000", Inv)).Append(" (").Append(table.FillPercent.ToString("0.00", Inv)).Append(" %).");
            sb.Append("\n  Total: ").Append(table.Percent.ToString("0.00", Inv)).Append(" % ejecutado (").Append(volumes ? "m³" : "m², suma de los P.K.").Append(").");
            sb.Append(Warnings(info)).Append(saved);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITCERTRAPIDA", CommandFlags.Modal)]
        public void CertificationCmd()
        {
            try
            {
                var o = Cfg.Certification;
                if (!OptionsForm.Edit("Certificación rápida de un segmento", ref o, "Obra ejecutada de un segmento a partir de puntos tomados sobre el eje de la plataforma, como «Certificación Rápida» de el programa de referencia: por P.K., la cota teórica de la capa, la cota medida (interpolada entre los puntos), la superficie de desmonte y de terraplén ejecutada y la que falta, con su porcentaje y los totales. Necesita las transversales del terreno original del segmento.")) return;
                Cfg.Certification = o;
                ExecutedTable t;
                CadUtil.Msg(Run(o, out t));
                ListingCommands.Deliver(ExecutedListing.Table(t, o.Decimals), AppSettings.Current.Listing, o.Kind == TipoListadoObra.Volumenes ? "certificacion_rapida_volumenes" : "certificacion_rapida_superficies");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
