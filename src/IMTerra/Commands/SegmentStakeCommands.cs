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

[assembly: CommandClass(typeof(IMTerra.Commands.SegmentStakeCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Listados de replanteo por segmento (spec 027b): ITREPSEGMENTO (Líneas, Cotas, Plataformas, Cunetas, Taludes y Capas) e ITREPTRANSVERSALES. El cálculo está
    /// en <c>IMTerra.Core/Staking</c>; aquí se cargan los ficheros y las bases y se entregan los listados.
    /// </summary>
    public class SegmentStakeCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static StakeSettings Cfg { get { return StakeCommon.Cfg; } }

        /// <summary>Resultado de un listado: el de filas (nulo en Cotas) y la tabla que se muestra.</summary>
        internal sealed class Result
        {
            public StakeTable Rows;
            public ListingTable Table;
            public int Stations;
        }

        static bool UsesBases(ListadoSegmento l) { return l == ListadoSegmento.Lineas || l == ListadoSegmento.Capas; }

        internal static string RunSegment(SegmentStakeCadOptions o, out Result result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(o.SegmentFile)) throw new FormatException("Indique el segmento (.ITSEG).");
            string folder;
            var seg = SegmentCommands.LoadSegment(o.SegmentFile, out folder);
            var d = SegmentFiles.Load(seg, folder);
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);

            var so = o.Stations();
            // sin intervalo, la tabla de cotas usa los P.K. de las transversales del segmento (como el programa de referencia)
            if (o.Listing == ListadoSegmento.Cotas && o.Interval == 0 && d.Tra != null)
                so.Extra.AddRange(d.Tra.Profiles.Select(p => p.Pk).Where(pk => pk >= Math.Max(o.PkStart, d.Axis.StartPk) && (o.PkEnd <= o.PkStart || pk <= o.PkEnd) && pk <= d.Axis.EndPk));
            var warnings = new List<string>();
            var stations = SegmentStations.Build(d.Axis, so, warnings);

            bool hasTerrain = d.Tra != null && d.Tra.Profiles.Count > 0;
            bool needsTerrain = o.Listing == ListadoSegmento.Cunetas || o.Listing == ListadoSegmento.Taludes;
            if (needsTerrain && !hasTerrain) throw new InvalidOperationException("Este listado necesita los transversales del terreno (.TRA) del segmento.");
            var info = AreasSegment.At(d, stations.Select(s => s.Pk).ToList(), hasTerrain);
            warnings.AddRange(info.Warnings);
            if (!hasTerrain && o.Listing != ListadoSegmento.Capas) warnings.Add("El segmento no tiene transversales del terreno: solo se obtienen las líneas de la plataforma.");

            var frame = UsesBases(o.Listing) ? StakeCommon.BuildFrame(o) : null;
            if (!UsesBases(o.Listing) && !string.IsNullOrWhiteSpace(o.StationName)) warnings.Add("Las bases solo se usan en Líneas y Capas.");
            var side = (StakeSide)(int)o.Side;
            StakeTable t = null;
            ListingTable table = null;
            switch (o.Listing)
            {
                case ListadoSegmento.Lineas:
                    {
                        int noLayer = 0;
                        Func<ProjectProfile, SectionLinePoint, double> depthOf = (pr, p) =>
                        {
                            double v = LayerListing.Depth(d.Section, pr, p.Offset, o.Layer);
                            if (double.IsNaN(v)) { noLayer++; v = 0; }
                            return v + o.Thickness;
                        };
                        t = Lines(d.Axis, info.Profiles, o.Selection(), o.Layer, o.Thickness, depthOf, frame);
                        if (noLayer > 0) t.Warnings.Add(noLayer + " puntos están en vectores sin la capa «" + o.Layer + "»: van a la rasante.");
                        break;
                    }
                case ListadoSegmento.Cotas:
                    table = SegmentListing.Elevations(info.Profiles, o.Selection(), warnings);
                    break;
                case ListadoSegmento.Plataformas: t = SegmentListing.Platform(d.Axis, info.Profiles, side); break;
                case ListadoSegmento.Cunetas: t = SegmentListing.Ditches(d.Axis, info.Profiles, side); break;
                case ListadoSegmento.Taludes: t = SegmentListing.Slopes(d.Axis, info.Profiles, side); break;
                default:
                    t = LayerListing.Build(d.Axis, d.Section, info.Profiles, stations, SegmentStakeCadOptions.Numbers(o.Distances, "Distancia"), o.Layer, o.Thickness, frame);
                    break;
            }
            if (t != null)
            {
                t.Warnings.InsertRange(0, warnings);
                t.Unit = StakeCommon.Unit(o.Unit);
                table = StakeListing.Table(t);
            }
            result = new Result { Rows = t, Table = table, Stations = stations.Count };

            var sb = new StringBuilder();
            sb.Append(Title(o.Listing)).Append(" del segmento «").Append(seg.Name).Append("»: ").Append(stations.Count).Append(" P.K. entre ").Append(F(stations[0].Pk)).Append(" y ").Append(F(stations[stations.Count - 1].Pk));
            if (t != null)
            {
                sb.Append(", ").Append(StakeCommon.Plural(t.Rows.Count, "fila", "filas")).Append('.');
                if (t.Frame != null) foreach (string l in StakeListing.FrameLines(t)) sb.Append("\n  ").Append(l);
                sb.Append(StakeCommon.WarningsText(t)).Append(StakeCommon.SaveOutput(t, o.OutputFile));
            }
            else
            {
                sb.Append(", ").Append(table.Columns.Count - 1).Append(" líneas.");
                var distinct = warnings.Distinct().ToList();
                if (distinct.Count > 0) sb.Append("\n  Avisos (").Append(distinct.Count).Append("):\n    ").Append(string.Join("\n    ", distinct.Take(5)));
                sb.Append(SaveElevations(table, o.OutputFile));
            }
            return sb.ToString();
        }

        /// <summary>Líneas con la capa o el espesor: la profundidad depende del perfil de cada P.K.</summary>
        static StakeTable Lines(PlanAxis axis, IList<ProjectProfile> profiles, SegmentLineSelection sel, string layer, double thickness,
            Func<ProjectProfile, SectionLinePoint, double> depthOf, StakeFrame frame)
        {
            bool plain = thickness == 0 && (string.IsNullOrWhiteSpace(layer) || string.Equals(layer.Trim(), LayerListing.GradeLayer, StringComparison.OrdinalIgnoreCase));
            if (plain) return SegmentListing.Lines(axis, profiles, sel, null, frame);
            var all = new StakeTable { Kind = StakeTableKind.SegmentLines, Frame = frame };
            foreach (var pr in profiles)
            {
                var one = SegmentListing.Lines(axis, new[] { pr }, sel, p => depthOf(pr, p), frame);
                all.Rows.AddRange(one.Rows);
                all.Warnings.AddRange(one.Warnings.Where(w => !w.StartsWith("Ninguna", StringComparison.Ordinal)));
            }
            if (all.Rows.Count == 0) all.Warnings.Add("Ninguna de las líneas elegidas existe en esos P.K.");
            return all;
        }

        static string F(double v) { return v.ToString("0.###", Inv); }

        internal static string Title(ListadoSegmento l)
        {
            return l == ListadoSegmento.Lineas ? "Replanteo de líneas" : l == ListadoSegmento.Cotas ? "Listado de cotas" : l == ListadoSegmento.Plataformas ? "Vértices de plataforma"
                : l == ListadoSegmento.Cunetas ? "Vértices de cuneta" : l == ListadoSegmento.Taludes ? "Vértices de talud" : "Replanteo de capas";
        }

        /// <summary>La tabla de cotas solo se escribe en CSV o en texto de columnas (no es un fichero de puntos).</summary>
        static string SaveElevations(ListingTable table, string file)
        {
            if (string.IsNullOrWhiteSpace(file)) return "";
            string path = Path.GetFullPath(file.Trim());
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".pun") throw new FormatException("La tabla de cotas no se puede guardar como fichero de puntos: use .txt o .csv.");
            if (ext == ".csv") ListingCsv.Write(path, table, FieldSeparator.PuntoYComa, false, true);
            else ListingText.Write(path, table, false);
            return " Escrito en " + path + ".";
        }

        internal static string RunTra(TraStakeCadOptions o, out Result result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(o.TraFile)) throw new FormatException("Indique el fichero de transversales (.TRA).");
            string path = Path.GetFullPath(o.TraFile.Trim());
            if (!File.Exists(path)) throw new FileNotFoundException("No existe el fichero de transversales: " + path, path);
            var axis = StakeCommon.AxisOrPick(o.AxisFile);
            if (axis == null) return "Cancelado.";
            var tra = Core.TraFile.Read(path);
            var frame = StakeCommon.BuildFrame(o);
            var t = TraStakeout.Build(axis, tra, o.ToCore(), frame);
            t.Unit = StakeCommon.Unit(o.Unit);
            result = new Result { Rows = t, Table = StakeListing.Table(t), Stations = t.Rows.Select(r => r.Pk).Distinct().Count() };
            var sb = new StringBuilder();
            sb.Append("Replanteo de transversales sobre el eje «").Append(axis.Name).Append("»: ").Append(result.Stations).Append(" P.K., ").Append(StakeCommon.Plural(t.Rows.Count, "fila", "filas")).Append('.');
            sb.Append("\n  Códigos del fichero: ").Append(string.Join(", ", TraStakeout.Codes(tra).Select(c => c.Length == 0 ? "(sin código)" : c))).Append('.');
            if (t.Frame != null) foreach (string l in StakeListing.FrameLines(t)) sb.Append("\n  ").Append(l);
            sb.Append(StakeCommon.WarningsText(t)).Append(StakeCommon.SaveOutput(t, o.OutputFile));
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITREPSEGMENTO", CommandFlags.Modal)]
        public void SegmentCmd()
        {
            try
            {
                var o = Cfg.SegmentList;
                if (!OptionsForm.Edit("Replanteo de un segmento", ref o, "Listados de replanteo de un segmento por P.K., como los de el programa de referencia: líneas de la sección, tabla de cotas, vértices de plataforma, de cuneta y de talud y cotas de las capas de firme a las distancias que se indiquen. En Líneas y Capas, con bases, azimut y distancia.")) return;
                Cfg.SegmentList = o;
                Result r;
                CadUtil.Msg(RunSegment(o, out r));
                if (r != null) ListingCommands.Deliver(r.Table, AppSettings.Current.Listing, "replanteo_" + o.Listing.ToString().ToLowerInvariant());
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITREPTRANSVERSALES", CommandFlags.Modal)]
        public void TraCmd()
        {
            try
            {
                var o = Cfg.Transversal;
                if (!OptionsForm.Edit("Replanteo de transversales", ref o, "Coordenadas, PK, desplazamiento y cota de los vértices de unos transversales (.TRA) con los códigos elegidos, sobre un eje y sin necesidad de segmento. Con bases, azimut y distancia.")) return;
                Cfg.Transversal = o;
                Result r;
                CadUtil.Msg(RunTra(o, out r));
                if (r != null) ListingCommands.Deliver(r.Table, AppSettings.Current.Listing, "replanteo_transversales");
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }
    }
}
