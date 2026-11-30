using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.SurfaceToolsCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Superficies, las cinco funciones sencillas de la spec 046: a partir de malla, representar como, rellenar huecos, caída de gota y borrar
    /// superficie. Cada una tiene su rutina sin cuadros ni clics, que usa también la sonda ITPRUEBASUP046.
    /// </summary>
    public class SurfaceToolsCommands
    {
        /// <summary>Triángulos a partir de los cuales se pide confirmación.</summary>
        const long ManyTriangles = 2000000;
        const long ManyEntities = 300000;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string F3(double v) { return v.ToString("0.000", Inv); }

        // ------------------------------------------------------------------ A partir de malla

        [CommandMethod("ITCP", "ITSUPDEMALLA", CommandFlags.Modal)]
        public void FromGrid()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                string path;
                using (var dlg = new OpenFileDialog { Filter = "Mallas (*.mde;*.asc;*.tif;*.tiff)|*.mde;*.asc;*.tif;*.tiff", Title = "Fichero de malla" })
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(db.Filename); } catch { }
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    path = dlg.FileName;
                }
                CadUtil.Msg("Leyendo " + path + " ...");
                var grid = GridDem.Load(path);

                IList<IList<XYZ>> contour;
                if (!PickContour(db, out contour)) return;

                var o = AppSettings.Current.Superficies.FromGrid;
                GridSurfaceContext.Current = new GridSurfaceContext { Grid = grid, Contour = contour };
                try
                {
                    if (!OptionsForm.Edit("Crear superficie a partir de malla", ref o,
                        "Malla " + Path.GetFileName(path) + ", celda " + grid.Dx.ToString("0.######", Inv) + " m. La vista previa dice las celdas y los triángulos que se van a crear.")) return;
                }
                finally { GridSurfaceContext.Current = null; }
                AppSettings.Current.Superficies.FromGrid = o;
                AppSettings.Save();

                var options = Options(grid, o, contour);
                var count = GridTriangulation.Count(grid, options);
                if (count.Triangles > ManyTriangles && !Prompts.YesNo("Se van a crear " + count.Triangles + " triángulos. ¿Continuar?", false)) return;
                var mesh = GridTriangulation.Create(grid, options);

                string target;
                using (var dlg = new SaveFileDialog { Filter = "Superficie de REF (*.SUP)|*.SUP", Title = "Guardar superficie", FileName = Path.GetFileNameWithoutExtension(path) + ".SUP" })
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(path); } catch { }
                    target = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                }
                if (target == null && !o.SetCurrent) { CadUtil.Msg("No se ha guardado la superficie."); return; }
                CadUtil.Msg(RunFromGrid(db, mesh, target, o.SetCurrent, Path.GetFileNameWithoutExtension(path)));
            }
            catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        internal static GridTriangulationOptions Options(GridDem grid, GridSurfaceOptions o, IList<IList<XYZ>> contour)
        {
            return new GridTriangulationOptions { CellSize = o.EffectiveCell(grid.Dx), PerCell = o.Method == TriangulosPorCelda.Cuatro ? 4 : 2, Contour = contour };
        }

        /// <summary>Guarda la superficie (si hay fichero) y, si se pide, la deja como actual.</summary>
        internal static string RunFromGrid(Database db, TriMesh mesh, string target, bool setCurrent, string name)
        {
            var tin = mesh.ToTin();
            tin.Name = target != null ? Path.GetFileNameWithoutExtension(target) : name;
            SurfaceMeshCache.Set(tin, mesh);
            string text;
            if (target != null)
            {
                SupWriter.Write(target, mesh, new SupWriteOptions { Name = tin.Name, Overwrite = true });
                tin.SourcePath = target;
                text = mesh.TriangleCount + " triángulos guardados en " + target + ".";
            }
            else text = mesh.TriangleCount + " triángulos creados (sin guardar; use ITSUPGUARDAR).";
            if (setCurrent)
            {
                if (target != null)
                    using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, tin); tr.Commit(); }
                else SurfaceManager.SetInMemory(db, tin);
                text += " Es la superficie actual.";
            }
            int holes = HoleFiller.Find(mesh).Count;
            if (holes > 0) text += " Tiene " + holes + " hueco(s).";
            return text;
        }

        /// <summary>Polilínea de contorno opcional. Falso si se cancela.</summary>
        static bool PickContour(Database db, out IList<IList<XYZ>> contour)
        {
            contour = null;
            var peo = new PromptEntityOptions("\nDesigne la polilínea cerrada que limita la zona <sin contorno>: ") { AllowNone = true };
            peo.SetRejectMessage("\nTiene que ser una polilínea u otra curva.");
            peo.AddAllowedClass(typeof(Curve), false);
            var r = CadUtil.Ed.GetEntity(peo);
            if (r.Status == PromptStatus.None) return true;
            if (r.Status != PromptStatus.OK) return false;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var c = (Curve)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                if (!c.Closed) CadUtil.Msg("Aviso: la curva no está cerrada; se cierra entre sus extremos.");
                var v = CadUtil.CurveVertices(c, 1.0);
                tr.Commit();
                if (v.Count < 3) { CadUtil.Msg("El contorno necesita al menos tres vértices."); return false; }
                contour = new List<IList<XYZ>> { v };
            }
            return true;
        }

        // ------------------------------------------------------------------ Representar como

        [CommandMethod("ITCP", "ITSUPCOMO", CommandFlags.Modal)]
        public void DrawAs()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var o = AppSettings.Current.Superficies.DrawAs;
                if (!OptionsForm.Edit("Dibujar superficie como...", ref o, "Superficie: " + s.Describe())) return;
                AppSettings.Current.Superficies.DrawAs = o;
                AppSettings.Save();
                var mesh = MeshOf(s);
                if (mesh == null) return;
                long entities = o.Entity == EntidadSuperficie.Policara ? 1 : mesh.TriangleCount;
                if (entities > ManyEntities && !Prompts.YesNo("Se van a dibujar " + entities + " entidades. ¿Continuar?", false)) return;
                var res = RunDrawAs(db, mesh, s, o);
                CadUtil.Msg(Describe(res, o));
                if (o.Zoom) Prompts.ZoomTo(res.Min, res.Max);
            }
            catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        internal static SurfaceToolsService.DrawAsResult RunDrawAs(Database db, TriMesh mesh, ISurface s, SurfaceAsOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var res = SurfaceToolsService.DrawAs(tr, db, mesh, s, o);
                tr.Commit();
                return res;
            }
        }

        static string Describe(SurfaceToolsService.DrawAsResult r, SurfaceAsOptions o)
        {
            if (o.Entity == EntidadSuperficie.Policara)
                return (r.Entities == 1 ? "Creada policara con " : "Creadas " + r.Entities + " policaras con ") + r.Vertices + " vértices y " + r.Triangles + " triángulos en la capa " + r.Layer + ".";
            string what = o.Entity == EntidadSuperficie.Caras3D ? "caras 3D" : o.Entity == EntidadSuperficie.Solidos2D ? "sólidos 2D" : "polilíneas";
            return r.Entities + " " + what + " en la capa " + r.Layer + ".";
        }

        /// <summary>La malla de la superficie actual; una malla regular se triangula con 2 triángulos por celda (RF-20).</summary>
        internal static TriMesh MeshOf(ISurface s)
        {
            var tin = s as Tin;
            if (tin != null) return SurfaceMeshCache.Get(tin);
            var grid = s as GridDem;
            if (grid == null) { CadUtil.Msg("La superficie actual no está triangulada."); return null; }
            var count = GridTriangulation.Count(grid, new GridTriangulationOptions());
            if (count.Triangles > ManyTriangles && !Prompts.YesNo("La superficie actual es una malla: hay que triangular " + count.Triangles + " triángulos. ¿Continuar?", false)) return null;
            CadUtil.Msg("Triangulando la malla (" + count.Triangles + " triángulos)...");
            return GridTriangulation.Create(grid, new GridTriangulationOptions());
        }

        // ------------------------------------------------------------------ Caída de gota

        [CommandMethod("ITCP", "ITSUPGOTA", CommandFlags.Modal)]
        public void Drop()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var o = AppSettings.Current.Superficies.Drop;
                if (!OptionsForm.Edit("Caída de gota", ref o)) return;
                AppSettings.Current.Superficies.Drop = o;
                AppSettings.Save();
                var mesh = MeshOf(s);
                if (mesh == null) return;
                Point3d p;
                while (Prompts.Point("Seleccione el punto de caída de la gota (Intro para terminar): ", out p))
                    CadUtil.Msg(RunDrop(db, mesh, p.X, p.Y, o));
            }
            catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        internal static string RunDrop(Database db, TriMesh mesh, double x, double y, DropOptions o)
        {
            var drop = DropPath.Trace(mesh, x, y);
            if (drop == null) return "El punto no tiene cota en la superficie.";
            if (drop.Path.Count < 2) return "La superficie es plana en el punto seleccionado.";
            using (var tr = db.TransactionManager.StartTransaction())
            {
                SurfaceToolsService.DrawDrop(tr, db, drop, o);
                tr.Commit();
            }
            return "Distancia 3D recorrida: " + F3(drop.Length3D) + " m.\nProyección en 2D: " + F3(drop.Length2D) + " m.";
        }

        // ------------------------------------------------------------------ Rellenar huecos

        /// <summary>Edición en curso de los huecos de la superficie actual.</summary>
        internal sealed class HoleSession
        {
            public Tin Source;
            public TriMesh Mesh;
            public IList<IList<XYZ>> Islands;
            public List<SurfaceHole> Holes;
            public int Filled, NewTriangles, Next = -1;

            public void Refresh() { Holes = HoleFiller.Find(Mesh, Islands); Next = -1; }

            public string Fill(IList<SurfaceHole> which)
            {
                var res = HoleFiller.Fill(Mesh, which);
                Filled += res.Filled;
                NewTriangles += res.NewTriangles;
                Refresh();
                return string.Join("\n", new[] { res.Filled + " hueco(s) relleno(s) con " + res.NewTriangles + " triángulos." }.Concat(res.Failed).ToArray());
            }

            public string Summary()
            {
                int islands = Holes.Count(h => h.IsIsland);
                return Holes.Count + " hueco(s)" + (islands > 0 ? ", " + islands + " de ellos isla(s)" : "") + ".";
            }
        }

        internal static HoleSession OpenHoles(Database db, Tin tin)
        {
            var s = new HoleSession { Source = tin, Mesh = SurfaceMeshCache.Get(tin).Clone() };
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                s.Islands = SurfaceToolsService.IslandOutlines(tr, db, SurfaceToolsService.IslandLayers(tin));
                tr.Commit();
            }
            s.Refresh();
            return s;
        }

        /// <summary>Si se ha rellenado algo, la superficie modificada pasa a ser la actual (en memoria, como al editarla).</summary>
        internal static string CloseHoles(Database db, HoleSession s)
        {
            if (s.Filled == 0) return "Sin cambios en la superficie.";
            var edited = s.Mesh.ToTin();
            edited.Name = s.Source.Name;
            edited.SourcePath = s.Source.SourcePath;
            SurfaceMeshCache.Set(edited, s.Mesh);
            SurfaceManager.SetInMemory(db, edited);
            return "Superficie modificada y establecida como actual (" + s.Mesh.TriangleCount + " triángulos). Guárdela con ITSUPGUARDAR. La orden U no deshace el relleno: para volver atrás, active de nuevo el fichero con ITSUPACT.";
        }

        [CommandMethod("ITCP", "ITSUPHUECOS", CommandFlags.Modal)]
        public void FillHoles()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var tin = s as Tin;
                if (tin == null) { CadUtil.Msg("La superficie actual es una malla regular: para sus huecos use ITMALHUECOS."); return; }
                var session = OpenHoles(db, tin);
                if (session.Holes.Count == 0) { CadUtil.Msg("No hay huecos en la superficie."); return; }
                CadUtil.Msg(session.Summary());
                try
                {
                    while (session.Holes.Count > 0)
                    {
                        // las opciones las añade el CAD al mensaje: escritas a mano entre corchetes, BricsCAD no las enseña
                        var ppo = new PromptPointOptions("\nSeleccione una coordenada próxima al hueco o") { AllowNone = true };
                        ppo.Keywords.Add("Buscar");
                        ppo.Keywords.Add("Todos");
                        var r = CadUtil.Ed.GetPoint(ppo);
                        if (r.Status == PromptStatus.Keyword && r.StringResult == "Buscar")
                        {
                            session.Next = (session.Next + 1) % session.Holes.Count;
                            var h = session.Holes[session.Next];
                            Show(h);
                            CadUtil.Msg("Hueco " + (session.Next + 1) + " de " + session.Holes.Count + ": " + h.Area.ToString("0.###", Inv) + " m²" + (h.IsIsland ? " (isla)" : "") + ".");
                            continue;
                        }
                        if (r.Status == PromptStatus.Keyword && r.StringResult == "Todos")
                        {
                            int islands = session.Holes.Count(h => h.IsIsland);
                            CadUtil.Msg(session.Fill(session.Holes.Where(h => !h.IsIsland).ToList()));
                            if (islands > 0) CadUtil.Msg(islands + " isla(s) sin rellenar: para rellenar una, señálela con un punto.");
                            break;
                        }
                        if (r.Status != PromptStatus.OK) break;
                        var p = r.Value.TransformBy(CadUtil.Ed.CurrentUserCoordinateSystem);
                        var near = HoleFiller.Nearest(session.Mesh, session.Holes, p.X, p.Y);
                        if (!near.Bounds.Contains(p.X, p.Y)) Show(near);
                        if (near.IsIsland && !Prompts.YesNo("El hueco es una isla. ¿Rellenarlo?", false)) continue;
                        CadUtil.Msg(session.Fill(new[] { near }));
                    }
                    if (session.Holes.Count == 0) CadUtil.Msg("No quedan huecos en la superficie.");
                }
                finally { CadUtil.Msg(CloseHoles(db, session)); }
            }
            catch (SurfaceException ex) { CadUtil.Msg("Error: " + ex.Message); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static void Show(SurfaceHole h)
        {
            Prompts.ZoomTo(new Point3d(h.Bounds.MinX, h.Bounds.MinY, 0), new Point3d(h.Bounds.MaxX, h.Bounds.MaxY, 0), 0.4);
        }

        // ------------------------------------------------------------------ Borrar superficie

        [CommandMethod("ITCP", "ITSUPBORRAR", CommandFlags.Modal)]
        public void Remove()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                if (!Prompts.YesNo("¿Seguro que desea borrar la superficie actual (" + SurfaceMarks.Of(s) + ")? El fichero no se borra.", false)) return;
                CadUtil.Msg(RunRemove(db, s));
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Deja el dibujo sin superficie actual y quita lo que IM-Terra dibujó de ella (RF-21, RF-22).</summary>
        internal static string RunRemove(Database db, ISurface s)
        {
            int n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = SurfaceMarks.Erase(tr, db, SurfaceMarks.Of(s));
                SurfaceManager.Set(tr, db, null);
                tr.Commit();
            }
            return "Superficie borrada: el dibujo no tiene superficie actual. " + (n > 0 ? "Se han quitado " + n + " entidades que IM-Terra había dibujado de ella." : "No había nada dibujado por IM-Terra.") +
                (string.IsNullOrEmpty(s.SourcePath) ? "" : " El fichero " + s.SourcePath + " no se ha tocado.");
        }
    }
}
