using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.AxisVisibilityCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Ejes ▸ Utilidades ▸ <i>Listado de Visibilidad…</i> (spec 062d): sobre un segmento <c>.ITSEG</c>, la distancia de parada y la disponible por PK con la
    /// regla de el programa de referencia (§81), en la ventana de listados con las pestañas General, D.Parada y Visibilidad. Los datos del cuadro se recuerdan en
    /// <c>config.xml</c>.
    /// </summary>
    public class AxisVisibilityCommands
    {
        static AxisUtilSettings Cfg { get { return AppSettings.Current.Axis.Util; } }
        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static void Fail(System.Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Modelo de visibilidad de un segmento .ITSEG (avisa de lo que falta).</summary>
        internal static VisibilityModel LoadModel(string segmentFile)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(segmentFile, out folder);
            var data = SegmentFiles.Load(seg, folder);
            var m = VisibilityModel.FromSegment(data);
            if (string.IsNullOrWhiteSpace(m.Axis.Name)) m.Axis.Name = seg.Name;
            return m;
        }

        /// <summary>Rutina de la orden y de la sonda: el estudio y el mensaje para la línea de órdenes.</summary>
        internal static string RunStudy(VisibilityModel m, VisibilityRequest r, out VisibilityReport rep)
        {
            rep = VisibilityStudy.Run(m, r);
            int rows = rep.Visibility.Count;
            int shortRows = rep.Visibility.Count(v => v.Obstacle != null);
            int toEnd = rep.Visibility.Count(v => double.IsNaN(v.Available));
            var sb = new StringBuilder();
            sb.Append("Listado de visibilidad de «").Append(m.Axis.Name).Append("» (").Append(r.Reverse ? "inverso" : "directo").Append(", ").Append(F(r.Speed)).Append(" km/h, PK ")
              .Append(F(rep.PkStart)).Append(" a ").Append(F(rep.PkEnd)).Append("): ").Append(rows).Append(" filas; ").Append(shortRows)
              .Append(" sin la distancia de parada; ").Append(toEnd).Append(" con visibilidad hasta el final del eje.");
            foreach (var w in rep.Warnings.Take(6)) sb.Append("\n  · ").Append(w);
            if (rep.Warnings.Count > 6) sb.Append("\n  · … y ").Append(rep.Warnings.Count - 6).Append(" avisos más.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITEJEVISIBILIDAD", CommandFlags.Modal)]
        public void VisibilityCmd()
        {
            try
            {
                string file;
                using (var dlg = new OpenFileDialog { Title = "Fichero de Vial/Segmentos", Filter = "Segmento de IM-Terra (*.ITSEG)|*.ITSEG|Todos (*.*)|*.*" })
                {
                    if (!string.IsNullOrWhiteSpace(Cfg.VisibSegment) && File.Exists(Cfg.VisibSegment))
                    {
                        dlg.InitialDirectory = Path.GetDirectoryName(Cfg.VisibSegment);
                        dlg.FileName = Path.GetFileName(Cfg.VisibSegment);
                    }
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    file = dlg.FileName;
                }
                var m = LoadModel(file);
                double speed = m.Axis.Speed > 0 ? m.Axis.Speed : 80;
                VisibilityRequest r;
                using (var f = new VisibilityForm(m.Axis.Name, speed, m.Axis.StartPk, m.Axis.EndPk, Cfg))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    r = f.Request;
                }
                Cfg.VisibSegment = file; Cfg.VisibInterval = r.Interval; Cfg.VisibReverse = r.Reverse; Cfg.VisibOperating = r.OperatingSpeed;
                Cfg.VisibEyeHeight = r.EyeHeight; Cfg.VisibTargetHeight = r.TargetHeight; Cfg.VisibOffset = r.Offset;
                AppSettings.Save();
                VisibilityReport rep;
                CadUtil.Msg(RunStudy(m, r, out rep));
                var o = AppSettings.Current.Listing;
                ListingTable draw = null;
                using (var f = new ListingForm(VisibilityStudy.ToTables(rep), o, "Estudio de Visibilidad"))
                {
                    AcApp.ShowModalDialog(null, f, false);
                    if (f.DrawTableRequested) draw = f.SelectedTable;
                }
                if (draw != null) ListingCommands.DrawTable(draw, o);
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
