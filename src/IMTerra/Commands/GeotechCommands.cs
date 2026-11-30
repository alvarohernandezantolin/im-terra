using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.GeotechCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Geotecnia (spec 048): prospecciones en los puntos y superficie de una capa. Cada orden tiene su rutina sin cuadros ni clics, que usa
    /// también la sonda ITPRUEBA048.
    /// </summary>
    public class GeotechCommands
    {
        /// <summary>Nodos a partir de los cuales se pide confirmación.</summary>
        const long ManyNodes = 4000000;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string F3(double v) { return v.ToString("0.000", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is SurfaceException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        // ------------------------------------------------------------------ Crear prospecciones

        /// <summary>Guarda en los puntos la profundidad de la capa y devuelve el resumen; <paramref name="changed"/> cuenta los que cambian.</summary>
        internal static string RunCreate(BoreholeCreateOptions o, IList<ObjectId> ids, out int changed)
        {
            var db = CadUtil.Doc.Database;
            string layer = Boreholes.CleanName(o.Layer);
            var mode = o.Mode == ModoProfundidad.Superficie ? BoreholeDepthMode.Surface : o.Mode == ModoProfundidad.CotaZ ? BoreholeDepthMode.ZCoordinate
                : o.Mode == ModoProfundidad.Manual ? BoreholeDepthMode.Manual : BoreholeDepthMode.Code;
            ISurface surface = null;
            string label = "", src;
            if (mode == BoreholeDepthMode.Surface) surface = GeotechService.Surface(db, o.SurfaceFile, o.SurfaceName, out label, out src);
            // si la capa ya existe con otras mayúsculas, se usa el nombre que ya tiene
            layer = GeotechService.Layers(db).FirstOrDefault(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)) ?? layer;
            changed = 0;
            int others = 0, negative = 0;
            var skipped = new Dictionary<BoreholeSkip, int>();
            using (CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null || !PointService.IsPoint(tr, br)) { others++; continue; }
                    var p = PointService.Read(tr, br);
                    BoreholeSkip skip;
                    double? depth = Boreholes.Depth(mode, p.X, p.Y, p.Z, p.Code, surface, o.ManualDepth, o.CodePosition, out skip);
                    if (!depth.HasValue) { int n; skipped.TryGetValue(skip, out n); skipped[skip] = n + 1; continue; }
                    var data = GeotechService.Read(tr, br);
                    data.Set(layer, depth.Value);
                    br.UpgradeOpen();
                    GeotechService.Write(tr, br, data);
                    changed++;
                    if (depth.Value < -1e-9) negative++;
                }
                tr.Commit();
            }
            var sb = new StringBuilder();
            sb.Append(changed).Append(" puntos cambiados en la capa «").Append(layer).Append("»").Append(mode == BoreholeDepthMode.Surface ? " con la superficie «" + label + "»" : "").Append(".");
            foreach (var s in skipped) sb.Append("\n  ** ").Append(s.Value).Append(" punto(s) sin cambiar: ").Append(Boreholes.SkipText(s.Key)).Append(".");
            if (others > 0) sb.Append("\n  ** ").Append(others).Append(" objeto(s) designado(s) no son puntos de IM-Terra.");
            if (negative > 0) sb.Append("\n  ** ").Append(negative).Append(" profundidad(es) negativa(s): el punto queda por encima de la superficie.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITPROSPCREAR", CommandFlags.Modal)]
        public void CreateCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = AppSettings.Current.Geotecnia.Create;
                o.Layer = Boreholes.NextName(GeotechService.Layers(db));
                if (!OptionsForm.Edit("Crear prospecciones", ref o, "Guarda en cada punto la profundidad a la que aparece una capa de geotecnia. Con esas profundidades se crea después la superficie de la capa (ITSUPGEOTEC).")) return;
                AppSettings.Current.Geotecnia.Create = o;
                AppSettings.Save();
                var ids = Prompts.SelectOrAll("Designe los puntos <todos>: ", "INSERT");
                if (ids == null) return;
                if (ids.Length == 0)
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { ids = PointService.AllPointIds(tr, db).ToArray(); tr.Commit(); }
                if (ids.Length == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo."); return; }
                int changed;
                CadUtil.Msg(RunCreate(o, ids, out changed));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Listar y borrar

        /// <summary>La tabla de las capas elegidas, en su orden.</summary>
        internal static ListingTable RunList(IList<string> layers)
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var table = BoreholeListing.Build(GeotechService.All(tr, db).Select(p => p.Value).ToList(), layers);
                tr.Commit();
                return table;
            }
        }

        /// <summary>Cuántos puntos tienen una capa.</summary>
        internal static int CountLayer(string layer)
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int n = GeotechService.All(tr, db).Count(p => p.Value.Layers.Layers.Contains(layer, StringComparer.OrdinalIgnoreCase));
                tr.Commit();
                return n;
            }
        }

        /// <summary>Quita una capa de todos los puntos y devuelve cuántos la tenían.</summary>
        internal static int RunDelete(string layer)
        {
            var db = CadUtil.Doc.Database;
            int n = 0;
            using (CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var p in GeotechService.All(tr, db))
                {
                    if (!p.Value.Layers.Remove(layer)) continue;
                    var br = (BlockReference)tr.GetObject(p.Key, OpenMode.ForWrite);
                    GeotechService.Write(tr, br, p.Value.Layers);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        static List<string> PickLayers(string title)
        {
            var layers = GeotechService.Layers(CadUtil.Doc.Database);
            if (layers.Count == 0) { CadUtil.Msg("Ningún punto de IM-Terra del dibujo tiene prospecciones (ITPROSPCREAR)."); return null; }
            using (var f = new LayerPickForm(title, layers))
            {
                if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return null;
                if (f.Selected.Count == 0) { CadUtil.Msg("No se ha elegido ninguna capa."); return null; }
                return f.Selected;
            }
        }

        [CommandMethod("ITCP", "ITPROSPLISTAR", CommandFlags.Modal)]
        public void ListCmd()
        {
            try
            {
                var layers = PickLayers("Listar prospecciones");
                if (layers == null) return;
                var table = RunList(layers);
                var o = AppSettings.Clone(AppSettings.Current.Listing);
                o.Destination = ListingDestination.Ventana;
                ListingCommands.Deliver(table, o, "prospecciones");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITPROSPBORRAR", CommandFlags.Modal)]
        public void DeleteCmd()
        {
            try
            {
                var layers = PickLayers("Borrar prospecciones");
                if (layers == null) return;
                foreach (string layer in layers)
                {
                    int n = CountLayer(layer);
                    if (!Prompts.YesNo("¿Seguro que quiere borrar las " + n + " prospecciones de la capa '" + layer + "'?", false)) continue;
                    CadUtil.Msg("Borradas " + RunDelete(layer) + " prospecciones de la capa «" + layer + "». Los puntos no se tocan.");
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Superficie geotécnica

        /// <summary>El nombre propuesto: «referencia-capa.MDE», junto a la referencia o, a falta de ella, junto al dibujo.</summary>
        internal static string ProposedFile(Database db, string sourcePath, string label, string layer)
        {
            string dir = null;
            if (!string.IsNullOrWhiteSpace(sourcePath)) dir = Path.GetDirectoryName(Path.GetFullPath(sourcePath));
            if (string.IsNullOrEmpty(dir)) try { dir = Path.GetDirectoryName(db.Filename); } catch { }
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Path.GetTempPath();
            string name = label + "-" + layer;
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return Path.Combine(dir, name + ".MDE");
        }

        /// <summary>Los sondeos de una capa y las opciones del núcleo, con las polilíneas de contorno e islas leídas del dibujo.</summary>
        internal static GeotechSurfaceOptions Prepare(GeotechSurfaceCadOptions o, Bounds2? window, out List<BoreholeSample> samples, List<string> notes)
        {
            var db = CadUtil.Doc.Database;
            string layer = (o.Layer ?? "").Trim();
            if (layer.Length == 0) throw new InvalidOperationException("Elija la capa de geotecnia.");
            var core = new GeotechSurfaceOptions { CellSize = o.CellSize, UseMinDepth = o.UseMinDepth, MinDepth = o.MinDepth };
            if (o.UseWindow)
            {
                if (!window.HasValue) throw new InvalidOperationException("Falta la ventana de actuación.");
                core.UseWindow = true;
                core.Window = window.Value;
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                samples = new List<BoreholeSample>();
                foreach (var p in GeotechService.All(tr, db))
                {
                    double d;
                    if (p.Value.Layers.TryGet(layer, out d)) samples.Add(new BoreholeSample(p.Value.X, p.Value.Y, d));
                }
                foreach (var zone in new[] { Tuple.Create(o.UseContour, o.ContourLayer, "contorno"), Tuple.Create(o.UseIslands, o.IslandLayer, "islas") })
                {
                    if (!zone.Item1) continue;
                    if (string.IsNullOrWhiteSpace(zone.Item2)) throw new InvalidOperationException("Indique la capa de las polilíneas de " + zone.Item3 + ".");
                    int open;
                    var rings = GeotechService.Rings(tr, db, zone.Item2.Trim(), out open);
                    if (rings.Count == 0) throw new InvalidOperationException("La capa «" + zone.Item2.Trim() + "» no tiene polilíneas cerradas (" + zone.Item3 + ").");
                    if (open > 0) notes.Add(open + " curva(s) sin cerrar en la capa «" + zone.Item2.Trim() + "»: no cuentan.");
                    if (zone.Item3 == "contorno") core.Contour = rings; else core.Islands = rings;
                }
                tr.Commit();
            }
            if (samples.Count == 0) throw new InvalidOperationException("Ningún punto de IM-Terra tiene prospecciones de la capa «" + layer + "».");
            return core;
        }

        /// <summary>Calcula la malla de la capa, la escribe en <paramref name="path"/> y devuelve el resumen.</summary>
        internal static string RunSurface(GeotechSurfaceCadOptions o, Bounds2? window, string path, bool overwrite, out GeotechSurfaceResult result)
        {
            var db = CadUtil.Doc.Database;
            var notes = new List<string>();
            string label, src;
            var reference = GeotechService.Surface(db, o.ReferenceFile, o.ReferenceName, out label, out src);
            List<BoreholeSample> samples;
            var core = Prepare(o, window, out samples, notes);
            path = Path.GetFullPath(path);
            if (!path.EndsWith(".MDE", StringComparison.OrdinalIgnoreCase)) path += ".MDE";
            if (!string.IsNullOrWhiteSpace(src) && string.Equals(path, Path.GetFullPath(src), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La malla no puede escribirse sobre la propia superficie de referencia.");
            if (!overwrite && File.Exists(path)) throw new IOException("El fichero «" + path + "» ya existe: no se sobrescribe.");
            var r = GeotechSurface.Build(reference, samples, core);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            MdeWriter.Write(path, r.Grid);
            var sb = new StringBuilder();
            sb.Append("Superficie geotécnica de la capa «").Append(o.Layer.Trim()).Append("» bajo «").Append(label).Append("»: ").Append(r.Nodes).Append(" nodos cada ").Append(o.CellSize.ToString("0.###", Inv)).Append(" m con ").Append(r.Samples).Append(" sondeo(s).");
            sb.Append("\n  Profundidad entre ").Append(F3(r.MinDepth)).Append(" y ").Append(F3(r.MaxDepth)).Append(" m.");
            foreach (string w in notes.Concat(r.Warnings)) sb.Append("\n  ** ").Append(w);
            sb.Append("\n  Malla nueva en ").Append(path).Append(".");
            using (CadUtil.Doc.LockDocument())
            {
                if (o.AddToSet)
                {
                    var set = SurfaceSetService.Load(db, new List<string>());
                    var ws = set.AddFile(path);
                    SurfaceSetService.Save(db, set);
                    sb.Append(" Añadida al conjunto como «").Append(ws.Name).Append("».");
                }
                if (o.MakeCurrent)
                {
                    var grid = SurfaceIO.Load(path);
                    using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, grid); tr.Commit(); }
                    sb.Append(" Es la superficie actual.");
                }
            }
            result = r;
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITSUPGEOTEC", CommandFlags.Modal)]
        public void SurfaceCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var layers = GeotechService.Layers(db);
                if (layers.Count == 0) { CadUtil.Msg("Ningún punto de IM-Terra del dibujo tiene prospecciones (ITPROSPCREAR)."); return; }
                var o = AppSettings.Current.Geotecnia.Surface;
                if (!layers.Contains(o.Layer, StringComparer.OrdinalIgnoreCase)) o.Layer = layers[0];
                if (!OptionsForm.Edit("Crear superficie geotécnica", ref o, "La superficie del techo de una capa: a la cota de la superficie de referencia se le resta la profundidad, interpolada entre los sondeos de la capa. Se escribe una malla .MDE nueva.")) return;
                AppSettings.Current.Geotecnia.Surface = o;
                AppSettings.Save();
                string label, src;
                var reference = GeotechService.Surface(db, o.ReferenceFile, o.ReferenceName, out label, out src);
                long nodes = GeotechSurface.NodeCount(reference.Bounds, o.CellSize);
                if (nodes > ManyNodes && !Prompts.YesNo("La malla tendrá " + nodes + " nodos. ¿Continuar?", false)) return;
                Bounds2? window = null;
                if (o.UseWindow)
                {
                    Point3d a, b;
                    if (!Prompts.Point("Primera esquina de la ventana de actuación: ", out a)) return;
                    if (!Prompts.Point("Esquina opuesta: ", out b, a)) return;
                    window = new Bounds2 { MinX = Math.Min(a.X, b.X), MaxX = Math.Max(a.X, b.X), MinY = Math.Min(a.Y, b.Y), MaxY = Math.Max(a.Y, b.Y) };
                }
                string path = (o.OutputFile ?? "").Trim();
                bool overwrite = false;
                if (path.Length == 0)
                {
                    string proposed = ProposedFile(db, src, label, o.Layer.Trim());
                    using (var dlg = new SaveFileDialog { Filter = "Malla binaria de REF (*.MDE)|*.MDE", Title = "Fichero de malla", FileName = Path.GetFileName(proposed), InitialDirectory = Path.GetDirectoryName(proposed), OverwritePrompt = true })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        path = dlg.FileName;
                        overwrite = true;   // el propio cuadro ya ha preguntado
                    }
                }
                else if (File.Exists(path))
                {
                    if (!Prompts.YesNo("El fichero «" + path + "» ya existe. ¿Sobrescribirlo?", false)) return;
                    overwrite = true;
                }
                GeotechSurfaceResult r;
                CadUtil.Msg(RunSurface(o, window, path, overwrite, out r));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
