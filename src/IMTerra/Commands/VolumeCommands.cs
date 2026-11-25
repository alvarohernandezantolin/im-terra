using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.VolumeCommands))]

namespace IMTerra.Commands
{
    /// <summary>Cubicación entre dos superficies (desmonte y terraplén): ITVOLUMEN.</summary>
    public class VolumeCommands
    {
        [CommandMethod("ITCP", "ITVOLUMEN", CommandFlags.Modal)]
        public void Volume()
        {
            var db = CadUtil.Doc.Database;
            VolumeDetailCsv detail = null;
            try
            {
                var s1 = PickSurface(db, "primera (la de arriba: desmonte donde queda por encima)", null);
                if (s1 == null) return;
                var s2 = PickSurface(db, "segunda (la de abajo)", s1);
                if (s2 == null) return;
                CadUtil.Msg("Primera: " + s1.Describe());
                CadUtil.Msg("Segunda: " + s2.Describe());

                var opt = AppSettings.Current.Volume;
                if (!OptionsForm.Edit("Cubicación entre superficies", ref opt,
                    "Desmonte donde la primera superficie queda por encima de la segunda y terraplén donde queda por debajo. "
                    + "Con mallas se reproduce el cálculo de el programa de referencia (Diferencia de Superficies y de Mallas)."))
                    return;
                AppSettings.Current.Volume = opt;
                AppSettings.Save();

                List<List<XYZ>> contour = null;
                if (opt.UseContour && opt.Method == MetodoCubicacion.Mallas)
                {
                    contour = PickContour();
                    if (contour == null) return;
                }
                var core = VolumeService.ToCore(opt, contour);

                // Dónde guardar el detalle: se pregunta antes de calcular (el fichero se va escribiendo y solo se coloca al terminar)
                string detailPath = null;
                if (opt.SaveDetail && opt.Method == MetodoCubicacion.Mallas)
                {
                    detailPath = AskSavePath("Detalle de la cubicación celda a celda", "Detalle CSV (*.csv)|*.csv", "cubicacion_detalle.csv");
                    if (detailPath == null) return;
                    detail = new VolumeDetailCsv(detailPath, opt.DetailAllCells, true);
                }

                CadUtil.Msg("Calculando (Esc cancela)...");
                var visitor = detail != null ? (Action<VolumeCell>)detail.Add : null;
                var res = VolumeEngine.Compute(s1, s2, core, visitor, VolumeService.Progress());
                if (detail != null) { detail.Commit(); CadUtil.Msg("Detalle guardado en " + detailPath + " (" + detail.Rows + " filas)."); }

                DateTime now = DateTime.Now;
                string l1 = VolumeService.Label(s1), l2 = VolumeService.Label(s2);
                CadUtil.Msg(VolumeReport.ToText(res, core, l1, l2, now).Replace("\r\n", "\n"));

                if (core.IdentifyZones)
                {
                    int ignored = res.ZonesIgnored;
                    CadUtil.Msg(res.Zones.Count + " zona(s) identificada(s)" + (ignored > 0 ? " (" + ignored + " ignorada(s) por pequeñas)" : "") + ".");
                    foreach (var z in res.Zones)
                        CadUtil.Msg("  " + z.Id + ": desmonte " + z.Cut.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ", terraplén " + z.Fill.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ", área " + z.Area.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m²");
                    if (res.Zones.Count > 0) { int nz = VolumeService.DrawZones(db, res, opt); CadUtil.Msg(nz + " zona(s) dibujada(s) en la capa " + opt.ZoneLayer + "."); }
                }

                if (opt.DrawMap)
                {
                    if (opt.Method != MetodoCubicacion.Mallas) CadUtil.Msg("El mapa de volúmenes solo se dibuja con el método de mallas.");
                    else
                    {
                        long faces = VolumeService.EstimateFaces(res, opt);
                        if (faces > opt.MaxFaces && !Prompts.YesNo("Se van a dibujar unas " + faces + " caras 3D. ¿Continuar?", false)) faces = -1;
                        if (faces >= 0)
                        {
                            Autodesk.AutoCAD.Geometry.Point3d? at = null;
                            if (opt.DrawLegend && Prompts.Point("Designe una posición para la leyenda (Esc: sin leyenda): ", out var lp)) at = lp;
                            int n = VolumeService.DrawMap(db, s1, s2, core, res, opt, at, VolumeService.Progress());
                            CadUtil.Msg(n + " caras 3D dibujadas en las capas " + opt.CutLayer + " y " + opt.FillLayer + ".");
                        }
                    }
                }

                if (opt.SaveReport)
                {
                    string txt = AskSavePath("Informe de la cubicación (se guardan también los resultados en CSV)", "Informe de texto (*.txt)|*.txt", "cubicacion.txt");
                    if (txt != null)
                    {
                        string csv = Path.ChangeExtension(txt, ".csv");
                        bool over = !File.Exists(csv) || Prompts.YesNo("Ya existe " + Path.GetFileName(csv) + ". ¿Sobrescribirlo?", false);
                        VolumeService.SaveReport(txt, res, core, l1, l2, now, over);
                        CadUtil.Msg("Informe guardado en " + txt + (over ? " y " + csv : "."));
                    }
                }
            }
            catch (VolumeException ex) { CadUtil.Msg(ex.Cancelled ? "** Cálculo cancelado." : "** " + ex.Message); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
            finally { if (detail != null) detail.Dispose(); }
        }

        /// <summary>Superficie actual del dibujo o de un fichero; «other» es la ya elegida (para no repetirla).</summary>
        internal static ISurface PickSurface(Database db, string which, ISurface other)
        {
            var current = SurfaceManager.Get(db);
            bool canCurrent = current != null && !ReferenceEquals(current, other) && !(other != null && string.Equals(other.SourcePath, current.SourcePath, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(current.SourcePath));
            string def = canCurrent ? "Actual" : "Fichero";
            string k = canCurrent
                ? Prompts.Keyword("Superficie " + which + " [Actual/Fichero] <" + def + ">: ", def, "Actual", "Fichero")
                : Prompts.Keyword("Superficie " + which + " [Fichero] <Fichero>: ", def, "Fichero");
            if (k == null) return null;
            if (k == "Actual") return current;
            string path;
            using (var dlg = new OpenFileDialog { Filter = SurfaceIO.OpenFilter, Title = "Superficie " + which })
            {
                string prev = SurfaceManager.GetStoredPath(db);
                if (!string.IsNullOrEmpty(prev) && File.Exists(prev)) dlg.InitialDirectory = Path.GetDirectoryName(prev);
                if (dlg.ShowDialog() != DialogResult.OK) return null;
                path = dlg.FileName;
            }
            CadUtil.Msg("Leyendo " + path + " ...");
            return SurfaceIO.Load(path);
        }

        /// <summary>Contorno: polilíneas cerradas designadas; las que quedan dentro de otra son islas (regla par-impar).</summary>
        static List<List<XYZ>> PickContour()
        {
            var ids = Prompts.Select("Designe las polilíneas cerradas del contorno (las interiores serán islas): ", "LWPOLYLINE,POLYLINE");
            if (ids == null || ids.Length == 0) { CadUtil.Msg("** No se ha designado ningún contorno."); return null; }
            var rings = new List<List<XYZ>>();
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (c == null) continue;
                    if (!c.Closed) CadUtil.Msg("Aviso: una polilínea no está cerrada; se cierra entre sus extremos.");
                    var pts = CadUtil.CurveVertices(c, 1.0);
                    if (pts.Count >= 3) rings.Add(pts);
                }
                tr.Commit();
            }
            if (rings.Count == 0) { CadUtil.Msg("** Ninguna de las entidades designadas es un contorno válido."); return null; }
            return rings;
        }

        static string AskSavePath(string title, string filter, string name)
        {
            using (var dlg = new SaveFileDialog { Title = title, Filter = filter, FileName = name, OverwritePrompt = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }
    }
}
