using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.SurfaceCommands))]

namespace IMTerra.Commands
{
    public class SurfaceCommands
    {
        /// <summary>
        /// Superficie actual desde fichero (.SUP, LandXML, MDE, GeoTIFF, ASC) y, si se quiere, dibujarla.
        /// ITMALLA se mantiene como alias para quien lo tenga en guiones o menús.
        /// </summary>
        [CommandMethod("ITCP", "ITSUPACT", CommandFlags.Modal)]
        public void CurrentSurface() => LoadSurface(SurfaceIO.OpenFilter, "Superficie actual");

        [CommandMethod("ITCP", "ITMALLA", CommandFlags.Modal)]
        public void InsertGrid() => LoadSurface(SurfaceIO.OpenFilter, "Superficie actual");

        static void LoadSurface(string filter, string title)
        {
            var db = CadUtil.Doc.Database;
            try
            {
                string path;
                using (var dlg = new OpenFileDialog { Filter = filter, Title = title })
                {
                    string prev = SurfaceManager.GetStoredPath(db);
                    if (!string.IsNullOrEmpty(prev) && File.Exists(prev)) dlg.InitialDirectory = Path.GetDirectoryName(prev);
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    path = dlg.FileName;
                }
                CadUtil.Msg("Leyendo " + path + " ...");
                var s = SurfaceIO.Load(path);
                using (var tr = CadUtil.Doc.TransactionManager.StartTransaction())
                {
                    SurfaceManager.Set(tr, db, s);
                    tr.Commit();
                }
                CadUtil.Msg("Superficie actual: " + s.Describe());

                // Lo normal es sólo cargarla para trabajar (perfiles, cotas, curvado, pistas); dibujarla es opcional
                if (!Prompts.YesNo("¿Dibujar la superficie en el plano?", false)) return;
                var o = AppSettings.Current.SurfaceDraw;
                if (o.Mode == DibujoSuperficie.Nada) o.Mode = DibujoSuperficie.Triangulos;
                if (!OptionsForm.Edit("Dibujar superficie", ref o,
                    "Superficie: " + s.Describe() + ". En mallas grandes (MDT de vuelo) use el paso de celdas para no generar demasiadas entidades.")) return;
                AppSettings.Current.SurfaceDraw = o;
                AppSettings.Save();
                DrawSurface(db, s, o);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static void DrawSurface(Database db, ISurface s, SurfaceDrawOptions o)
        {
            if (o.Mode == DibujoSuperficie.Nada) return;
            long est = SurfaceService.EstimateFaces(s, o);
            if (est > o.MaxFaces && !Prompts.YesNo("Se van a dibujar unas " + est + " entidades. ¿Continuar?", false)) return;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int n = SurfaceService.Draw(tr, db, s, o);
                tr.Commit();
                CadUtil.Msg(n + " entidades dibujadas en la capa " + o.Layer + ".");
            }
        }

        [CommandMethod("ITCP", "ITSUPCREAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void CreateSurface()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.SurfaceCreate;
                if (!OptionsForm.Edit("Crear superficie (triangulación)", ref o,
                    "Se triangulan puntos, bloques, vértices de polilíneas/curvas de nivel elevadas, líneas 3D, caras 3D y textos de cota.")) return;
                AppSettings.Current.SurfaceCreate = o;
                AppSettings.Save();
                var ids = Prompts.Select("Seleccione puntos, curvas de nivel y líneas de rotura: ");
                if (ids == null) return;
                Tin tin;
                int n, dup;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    tin = SurfaceService.Create(tr, ids, o, out n, out dup);
                    tr.Commit();
                }
                CadUtil.Msg(string.Format("{0} puntos ({1} duplicados descartados) -> {2} triángulos.", n, dup, tin.TriangleCount));

                string path;
                using (var dlg = new SaveFileDialog { Filter = "LandXML (*.xml)|*.xml", Title = "Guardar superficie", FileName = Path.GetFileNameWithoutExtension(db.Filename) + "_sup.xml" })
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(db.Filename); } catch { }
                    path = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                }
                tin.Name = path != null ? Path.GetFileNameWithoutExtension(path) : "Superficie";
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    if (path != null)
                    {
                        LandXml.Write(path, tin, tin.Name);
                        tin.SourcePath = path;
                        SurfaceManager.Set(tr, db, tin);
                        CadUtil.Msg("Superficie guardada en " + path + " y establecida como actual.");
                    }
                    else
                    {
                        SurfaceManager.SetInMemory(db, tin);
                        CadUtil.Msg("Superficie actual sólo en memoria (no guardada).");
                    }
                    if (o.Draw != DibujoSuperficie.Nada)
                    {
                        var d = AppSettings.Clone(AppSettings.Current.SurfaceDraw);
                        d.Mode = o.Draw;
                        CadUtil.Msg(SurfaceService.Draw(tr, db, tin, d) + " entidades dibujadas.");
                    }
                    tr.Commit();
                }
                CadUtil.Msg(tin.Describe());
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITSUPDIB", CommandFlags.Modal)]
        public void DrawCurrent()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var o = AppSettings.Current.SurfaceDraw;
                if (!OptionsForm.Edit("Dibujar superficie", ref o)) return;
                AppSettings.Current.SurfaceDraw = o;
                AppSettings.Save();
                DrawSurface(db, s, o);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITSUPINFO", CommandFlags.Modal)]
        public void Info()
        {
            var db = CadUtil.Doc.Database;
            var s = Prompts.CurrentSurface(db);
            if (s == null) return;
            CadUtil.Msg(s.Describe());
            CadUtil.Msg("Fichero: " + (s.SourcePath ?? "(en memoria)"));
        }

        [CommandMethod("ITCP", "ITSUPZ", CommandFlags.Modal)]
        public void QueryZ()
        {
            var db = CadUtil.Doc.Database;
            var s = Prompts.CurrentSurface(db);
            if (s == null) return;
            while (Prompts.Point("Punto a consultar (Intro para terminar): ", out var p))
            {
                CadUtil.Msg(s.TryGetZ(p.X, p.Y, out double z)
                    ? string.Format(CultureInfo.InvariantCulture, "X={0:F3}  Y={1:F3}  Z={2:F3}", p.X, p.Y, z)
                    : "Punto fuera de la superficie.");
            }
        }

        [CommandMethod("ITCP", "ITSUPEXP", CommandFlags.Modal)]
        public void Export()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                if (s is Tin tin)
                {
                    using (var dlg = new SaveFileDialog { Filter = "LandXML (*.xml)|*.xml", FileName = (tin.Name ?? "superficie") + ".xml" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        LandXml.Write(dlg.FileName, tin, tin.Name);
                        CadUtil.Msg("Superficie exportada a " + dlg.FileName);
                    }
                }
                else if (s is GridDem g)
                {
                    using (var dlg = new SaveFileDialog { Filter = "ESRI ASCII Grid (*.asc)|*.asc", FileName = (g.Name ?? "malla") + ".asc" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        WriteAsc(dlg.FileName, g);
                        CadUtil.Msg("Malla exportada a " + dlg.FileName);
                    }
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static void WriteAsc(string path, GridDem g)
        {
            var ci = CultureInfo.InvariantCulture;
            using (var w = new StreamWriter(path))
            {
                w.WriteLine("ncols " + g.Cols);
                w.WriteLine("nrows " + g.Rows);
                w.WriteLine("xllcorner " + g.X0.ToString("R", ci));
                w.WriteLine("yllcorner " + (g.Y0 - g.Rows * g.Dy).ToString("R", ci));
                w.WriteLine("cellsize " + g.Dx.ToString("R", ci));
                w.WriteLine("NODATA_value -9999");
                var sb = new System.Text.StringBuilder();
                for (int r = 0; r < g.Rows; r++)
                {
                    sb.Clear();
                    for (int c = 0; c < g.Cols; c++)
                    {
                        if (c > 0) sb.Append(' ');
                        float v = g.Get(c, r);
                        sb.Append(float.IsNaN(v) ? "-9999" : v.ToString("0.###", ci));
                    }
                    w.WriteLine(sb);
                }
            }
        }
    }
}
