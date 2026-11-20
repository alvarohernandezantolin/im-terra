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
                    "Superficie: " + s.Describe() + ". En mallas grandes (REF de vuelo) use el paso de celdas para no generar demasiadas entidades.")) return;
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
                    "Se triangulan puntos, bloques, vértices de polilíneas/curvas de nivel elevadas, líneas 3D, caras 3D y textos de cota. " +
                    "Las capas de roturas, contorno e islas se leen de todo el dibujo.")) return;
                AppSettings.Current.SurfaceCreate = o;
                AppSettings.Save();

                double[] window = null;
                if (o.UseWindow)
                {
                    if (!Prompts.Point("Primera esquina de la ventana: ", out var wa)) return;
                    if (!Prompts.Point("Esquina opuesta: ", out var wb, wa)) return;
                    window = new[] { Math.Min(wa.X, wb.X), Math.Min(wa.Y, wb.Y), Math.Max(wa.X, wb.X), Math.Max(wa.Y, wb.Y) };
                }
                var ids = Prompts.Select("Seleccione puntos y curvas de nivel (las líneas de rotura, el contorno y las islas se toman de sus capas): ");
                if (ids == null) return;

                SurfaceBuildResult res;
                int n;
                try
                {
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        res = SurfaceService.CreateMesh(tr, db, ids, o, window, VolumeService.Progress(), out n);
                        tr.Commit();
                    }
                }
                catch (SurfaceException ex)
                {
                    CadUtil.Msg(ex.Cancelled ? "Creación cancelada." : "Error: " + ex.Message);
                    return;
                }
                var tin = res.Mesh.ToTin();
                SurfaceMeshCache.Set(tin, res.Mesh);
                CadUtil.Msg(string.Format("{0} puntos ({1} duplicados descartados) -> {2} triángulos.", n, res.Duplicates, tin.TriangleCount));
                foreach (var line in SurfaceReport.Lines(res)) CadUtil.Msg("  " + line);
                foreach (var w in res.Warnings) CadUtil.Msg("Aviso: " + w);

                string path;
                using (var dlg = new SaveFileDialog
                {
                    Filter = "Superficie de REF (*.SUP)|*.SUP|LandXML (*.xml)|*.xml",
                    Title = "Guardar superficie",
                    FileName = Path.GetFileNameWithoutExtension(db.Filename) + "_sup.SUP"
                })
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(db.Filename); } catch { }
                    path = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                }
                tin.Name = path != null ? Path.GetFileNameWithoutExtension(path) : "Superficie";
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    bool saved = false;
                    if (path != null)
                    {
                        try
                        {
                            if (string.Equals(Path.GetExtension(path), ".sup", StringComparison.OrdinalIgnoreCase))
                                SupWriter.Write(path, res.Mesh, new SupWriteOptions { Name = tin.Name, MaxEdgeLength = o.MaxEdgeLength, Overwrite = true });
                            else
                                LandXml.Write(path, tin, tin.Name);
                            saved = true;
                        }
                        catch (SurfaceException ex) { CadUtil.Msg("No se pudo guardar: " + ex.Message); }
                    }
                    if (saved)
                    {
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
                    if (res.Crossings.Count > 0) MarkCrossings(tr, db, res.Crossings);
                    tr.Commit();
                }
                CadUtil.Msg(tin.Describe());
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Marca cada cruce de roturas con un círculo de radio 1 en la capa SUP-ERROR-CRUCES (como hace el programa de referencia al verificar roturas).</summary>
        static void MarkCrossings(Transaction tr, Database db, System.Collections.Generic.List<XYZ> crossings)
        {
            const string layer = "SUP-ERROR-CRUCES";
            CadUtil.EnsureLayer(tr, db, layer, 1);
            CadUtil.EraseOnLayer(tr, db, layer);
            var ms = CadUtil.ModelSpace(tr, db);
            foreach (var c in crossings)
                CadUtil.Add(tr, ms, new Circle(new Autodesk.AutoCAD.Geometry.Point3d(c.X, c.Y, c.Z), Autodesk.AutoCAD.Geometry.Vector3d.ZAxis, 1.0) { Layer = layer });
            CadUtil.Msg(crossings.Count + " cruce(s) de roturas marcado(s) con un círculo en la capa " + layer + ".");
        }

        /// <summary>Guarda la superficie actual (triangulada) como .SUP de el programa de referencia.</summary>
        [CommandMethod("ITCP", "ITSUPGUARDAR", CommandFlags.Modal)]
        public void SaveAsSup()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var tin = s as Tin;
                if (tin == null) { CadUtil.Msg("La superficie actual es una malla regular: solo se pueden guardar como .SUP las superficies trianguladas."); return; }
                TriMesh mesh;
                try { mesh = SurfaceMeshCache.Get(tin); }
                catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); return; }
                string path;
                using (var dlg = new SaveFileDialog
                {
                    Filter = "Superficie de REF (*.SUP)|*.SUP",
                    Title = "Guardar superficie como .SUP",
                    FileName = (string.IsNullOrEmpty(tin.Name) ? "superficie" : tin.Name) + ".SUP"
                })
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(string.IsNullOrEmpty(tin.SourcePath) ? db.Filename : tin.SourcePath); } catch { }
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    path = dlg.FileName;
                }
                SupWriter.Write(path, mesh, new SupWriteOptions { Name = Path.GetFileNameWithoutExtension(path), Overwrite = true });
                CadUtil.Msg(string.Format("Superficie guardada en {0}: {1} triángulos, {2} vértices, {3} aristas de rotura.", path, mesh.TriangleCount, mesh.VertexCount,
                    mesh.FlaggedEdges().Count(e => (e[2] & TriMesh.EdgeBreak) != 0)));
            }
            catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Dibuja el contorno (polilínea 3D cerrada) y las islas de la superficie actual.</summary>
        [CommandMethod("ITCP", "ITSUPCONTORNO", CommandFlags.Modal)]
        public void FindOutline()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var tin = s as Tin;
                if (tin == null) { CadUtil.Msg("La superficie actual es una malla regular: el contorno solo se halla en superficies trianguladas."); return; }
                SurfaceOutline outline;
                try { outline = ContourFinder.Find(SurfaceMeshCache.Get(tin)); }
                catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); return; }
                string layer = Prompts.String("Capa del contorno", "ROT-CONTORNO");
                if (layer == null) return;
                string islandLayer = "ROT-ISLAS";
                if (outline.Holes.Count > 0)
                {
                    islandLayer = Prompts.String("Capa de las islas", "ROT-ISLAS");
                    if (islandLayer == null) return;
                }
                layer = CadUtil.CleanSymbolName(layer);
                islandLayer = CadUtil.CleanSymbolName(islandLayer);
                bool clean = Prompts.YesNo("¿Borrar antes las polilíneas 3D que haya en esas capas?", true);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, layer, 4);
                    if (outline.Holes.Count > 0) CadUtil.EnsureLayer(tr, db, islandLayer, 6);
                    if (clean)
                    {
                        CadUtil.EraseOnLayer(tr, db, layer, e => e is Polyline3d);
                        if (outline.Holes.Count > 0) CadUtil.EraseOnLayer(tr, db, islandLayer, e => e is Polyline3d);
                    }
                    var ms = CadUtil.ModelSpace(tr, db);
                    foreach (var poly in outline.Outer) AddClosed3d(tr, ms, poly, layer);
                    foreach (var poly in outline.Holes) AddClosed3d(tr, ms, poly, islandLayer);
                    tr.Commit();
                }
                CadUtil.Msg(string.Format("Contorno: {0} polilínea(s) de {1} vértices en la capa {2}{3}.",
                    outline.Outer.Count, string.Join("+", outline.Outer.Select(p => p.Count.ToString(CultureInfo.InvariantCulture))), layer,
                    outline.Holes.Count > 0 ? "; " + outline.Holes.Count + " isla(s) en la capa " + islandLayer : ""));
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static void AddClosed3d(Transaction tr, BlockTableRecord ms, System.Collections.Generic.List<XYZ> poly, string layer)
        {
            var p3 = new Polyline3d(Poly3dType.SimplePoly, new Autodesk.AutoCAD.Geometry.Point3dCollection(poly.Select(CadUtil.P).ToArray()), true) { Layer = layer };
            CadUtil.Add(tr, ms, p3);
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
