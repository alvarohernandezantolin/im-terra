using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.RotCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Líneas de rotura (spec 051): verificarlas antes de triangular, ir de un error al siguiente y exportarlas o importarlas en los formatos ref (<c>.ROT</c>) y
    /// ASCII de el programa de referencia. Cada orden tiene sus rutinas sin cuadros ni clics, que usa también la sonda ITPRUEBA051; lo que hace una orden se deshace con un solo U.
    /// </summary>
    public class RotCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static RotSettings Cfg { get { return AppSettings.Current.LineasRotura.Rot; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is UnauthorizedAccessException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        static string F(double v) { return v.ToString("0.###", Inv); }

        /// <summary>Las capas pedidas o, sin ninguna, las de roturas de la configuración que haya en el dibujo.</summary>
        static List<string> LayersOrDefault(Database db, string layers)
        {
            var list = LayerListEditor.SplitLayers(layers);
            return list.Count > 0 ? list : LayerListEditor.SplitLayers(RotService.DefaultLayers(db));
        }

        /// <summary>Un aviso por motivo, con cuántas polilíneas se saltaron.</summary>
        static IEnumerable<string> Reasons(IEnumerable<string> why)
        {
            return why.Where(w => !string.IsNullOrEmpty(w)).GroupBy(w => w).Select(g => "** " + Count(g.Count(), "polilínea saltada", "polilíneas saltadas") + ": " + g.Key + ".");
        }

        // ------------------------------------------------------------------ verificar

        internal static string RunVerify(Database db, RotVerifySettings o, ISurface surface)
        {
            if (!o.LooseVertices && !o.PointsOnLine && !o.Crossings && !o.Elevations && !o.Segments) throw new InvalidOperationException("Elija alguna clase de error que comprobar.");
            var layers = LayersOrDefault(db, o.Layers);
            if (layers.Count == 0) throw new InvalidOperationException("No hay capas donde mirar: elija alguna.");
            var notes = new List<string>();
            TriMesh mesh = null;
            if (o.Segments)
            {
                var tin = surface as Tin;
                if (surface == null) notes.Add("No hay superficie actual: no se buscan segmentos sin incluir.");
                else if (tin == null) notes.Add("La superficie actual es una malla regular: los segmentos sin incluir solo valen con superficies trianguladas.");
                else
                {
                    try { mesh = SurfaceMeshCache.Get(tin); }
                    catch (SurfaceException ex) { notes.Add("La superficie no sirve para buscar segmentos sin incluir: " + ex.Message); }
                }
            }

            RotVerifyResult res;
            RotRead read;
            int cleared = 0, lockedMarks = 0, drawn = 0;
            Tuple<int, int> numbers = null;
            int loose = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var points = BreaklineService.ReadPoints(tr, db, false);
                read = RotService.ReadLines(tr, db, layers);
                res = RotVerify.Run(read.Lines, points, new RotVerifyOptions
                {
                    LooseVertices = o.LooseVertices, PointsOnLine = o.PointsOnLine, Crossings = o.Crossings, Elevations = o.Elevations, Segments = o.Segments && mesh != null,
                    LineTolerance = o.LineTolerance, VertexTolerance = o.VertexTolerance, ElevationTolerance = o.ElevationTolerance
                }, mesh);
                if (o.Clean) cleared = RotService.ClearMarks(tr, db, out lockedMarks);
                var circles = res.Marks;
                if (o.Mode == ModoVerificarRot.CrearPuntos)
                {
                    var vertices = res.Marks.Where(m => m.Kind == RotErrorKind.LooseVertex).Select(m => new XYZ(m.X, m.Y, m.Z)).ToList();
                    loose = vertices.Count;
                    if (vertices.Count > 0) numbers = BreaklineService.AddPoints(tr, db, vertices, (int)o.Level, "ERROR");
                    circles = res.Marks.Where(m => m.Kind != RotErrorKind.LooseVertex).ToList();
                }
                drawn = RotService.DrawMarks(tr, db, circles, o.Radius);
                tr.Commit();
            }

            var lines = new List<string>();
            lines.Add("Revisadas " + Count(res.Polylines, "polilínea", "polilíneas") + " (" + Count(res.SegmentsChecked, "tramo", "tramos") + ") de " + Count(layers.Count, "capa", "capas") + ".");
            lines.AddRange(res.Messages.Select(m => "  " + m));
            if (numbers != null) lines.Add("  " + Count(loose, "punto creado", "puntos creados") + " en los vértices sueltos, del " + numbers.Item1 + " al " + numbers.Item2 + ", con el código ERROR.");
            if (drawn > 0) lines.Add("  " + Count(drawn, "marca", "marcas") + " con círculos en las capas de error.");
            if (cleared > 0) lines.Add("  " + Count(cleared, "marca anterior borrada", "marcas anteriores borradas") + ".");
            if (lockedMarks > 0) lines.Add("** " + Count(lockedMarks, "marca anterior se queda", "marcas anteriores se quedan") + " en una capa bloqueada.");
            lines.AddRange(res.Warnings.Select(w => "** " + w));
            lines.AddRange(notes.Select(w => "** " + w));
            lines.AddRange(Reasons(read.Skipped));
            if (res.Count(RotErrorKind.LooseVertex) > 0 && AnyArcs(read)) lines.Add("** Las polilíneas con arcos se revisan por su cuerda.");
            return string.Join("\n", lines);
        }

        static bool AnyArcs(RotRead read) { return read.Lines.Any(l => l.HasArcs); }

        [CommandMethod("ITCP", "ITROTVERIFICAR", CommandFlags.Modal)]
        public void VerifyCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Verify;
                if (string.IsNullOrWhiteSpace(o.Layers)) o.Layers = RotService.DefaultLayers(db);
                if (!OptionsForm.Edit("Verificar líneas de rotura", ref o, "Busca vértices sueltos, puntos en línea, cruces y tramos fuera de la superficie. Los errores se marcan con círculos en capas de error; después, ITROTSIGUIENTE lleva la vista de uno a otro.")) return;
                Cfg.Verify = o;
                AppSettings.Save();
                ISurface surface = null;
                if (o.Segments) surface = Prompts.CurrentSurface(db, false);
                CadUtil.Msg(RunVerify(db, o, surface));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ siguiente error, margen y borrar

        static readonly string[] ClassKeys = { "Vertices", "Puntos", "Cruces", "Lineas", "Cotas" };
        static readonly RotErrorKind[] ClassKinds = { RotErrorKind.LooseVertex, RotErrorKind.PointOnLine, RotErrorKind.Crossing, RotErrorKind.Segment, RotErrorKind.Elevation };

        /// <summary>Lleva la vista a la marca que toca (la última creada de las clases pedidas; null, todas) y cuenta las que hay.</summary>
        internal static string RunNext(Database db, ISet<RotErrorKind> kinds, double margin, bool zoom)
        {
            List<RotMarkRef> marks;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) marks = RotService.ListMarks(tr, db);
            if (kinds != null) marks = marks.Where(m => kinds.Contains(m.Kind)).ToList();
            var next = RotMarks.Next(marks, null);
            if (next == null) return "No hay marcas de error" + (kinds != null ? " de esa clase" : "") + ". Use ITROTVERIFICAR.";
            double cx, cy, h;
            RotMarks.Frame(next, margin, out cx, out cy, out h);
            bool moved = !zoom || Prompts.ZoomCenter(cx, cy, h, next.Z);
            string where = "(" + F(next.X) + ", " + F(next.Y) + (next.Kind == RotErrorKind.Crossing ? "" : ", " + F(next.Z)) + ")";
            return RotMarks.Describe(next.Kind).Substring(0, 1).ToUpperInvariant() + RotMarks.Describe(next.Kind).Substring(1) + " en " + where + ". Hay " + Count(marks.Count, "marca", "marcas")
                + (kinds != null ? " de esa clase" : "") + " (la vista tiene " + F(h) + " de alto)." + (moved ? "" : "\n** No se ha podido cambiar la vista.")
                + "\n  Bórrela con ITROTBORRARERR (o todas) para pasar a la siguiente.";
        }

        [CommandMethod("ITCP", "ITROTSIGUIENTE", CommandFlags.Modal)]
        public void NextCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                List<RotMarkRef> marks;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) marks = RotService.ListMarks(tr, db);
                if (marks.Count == 0) { CadUtil.Msg("No hay marcas de error. Use ITROTVERIFICAR."); return; }
                ISet<RotErrorKind> kinds = null;
                var present = ClassKinds.Select((k, i) => Tuple.Create(k, ClassKeys[i])).Where(t => marks.Any(m => m.Kind == t.Item1)).ToList();
                if (present.Count > 1)
                {
                    var keys = present.Select(t => t.Item2).Concat(new[] { "Todos" }).ToArray();
                    string def = keys.Contains(Cfg.NextClass) ? Cfg.NextClass : "Todos";
                    string pick = Prompts.Keyword("Clase de error", def, keys);
                    if (pick == null) return;
                    Cfg.NextClass = pick;
                    AppSettings.Save();
                    if (pick != "Todos") kinds = new HashSet<RotErrorKind> { present.First(t => t.Item2 == pick).Item1 };
                }
                CadUtil.Msg(RunNext(db, kinds, Cfg.Margin, true));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITROTMARGEN", CommandFlags.Modal)]
        public void MarginCmd()
        {
            try
            {
                double v;
                if (!Prompts.Double("Margen de localización <" + F(Cfg.Margin) + "> (la vista tendrá el doble de alto)", Cfg.Margin, out v)) return;
                if (!(v > 0)) { CadUtil.Msg("** El margen tiene que ser mayor que cero."); return; }
                Cfg.Margin = v;
                AppSettings.Save();
                CadUtil.Msg("Margen de localización: " + F(v) + ".");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunClear(Database db)
        {
            int n, locked;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = RotService.ClearMarks(tr, db, out locked);
                tr.Commit();
            }
            return (n == 0 ? "No había marcas de error que borrar." : Count(n, "marca de error borrada", "marcas de error borradas") + " (las capas y los puntos creados se quedan).")
                + (locked > 0 ? "\n** " + Count(locked, "marca está", "marcas están") + " en una capa bloqueada y no se borra." : "");
        }

        [CommandMethod("ITCP", "ITROTBORRARERR", CommandFlags.Modal)]
        public void ClearCmd()
        {
            try { CadUtil.Msg(RunClear(CadUtil.Doc.Database)); }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ exportar

        internal static string RunExport(Database db, RotExportSettings o, string path)
        {
            var layers = LayersOrDefault(db, o.Layers);
            if (layers.Count == 0) throw new InvalidOperationException("No hay capas que exportar: elija alguna.");
            RotRead read;
            List<RotLayer> infos;
            List<RotLine> ordered;
            string text;
            int written;
            var omitted = new List<string>();
            int omittedCount = 0;
            var warnings = new List<string>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                read = RotService.ReadLines(tr, db, layers);
                infos = RotService.LayerInfos(tr, db, read.Lines.Select(l => l.Layer));
                // la última creada primero, como las recorre el programa de referencia
                ordered = Enumerable.Range(0, read.Lines.Count).OrderByDescending(i => read.Ids[i].Handle.Value).Select(i => read.Lines[i]).ToList();
                if (o.Format == FormatoRot.Numerado)
                {
                    var w = RotNumbered.Write(infos, ordered, BreaklineService.ReadPoints(tr, db, false), o.VertexTolerance);
                    text = w.Text;
                    written = w.Written;
                    warnings.AddRange(w.Warnings);
                    omittedCount = w.OmittedLines.Count;
                    foreach (var g in w.OmittedLines.GroupBy(l => l.Layer)) omitted.Add(g.Key + " (" + g.Count() + ")");
                }
                else
                {
                    text = RotAscii.Write(infos, ordered);
                    written = ordered.Count(l => l.Pts.Count >= 2);
                }
            }
            var lines = new List<string>();
            if (written == 0)
            {
                lines.Add("No hay nada que escribir: no se crea el fichero.");
            }
            else
            {
                RotFiles.WriteText(path, text);
                lines.Add(Count(written, "polilínea exportada", "polilíneas exportadas") + " en " + (o.Format == FormatoRot.Numerado ? "ref" : "ASCII") + ": " + path);
            }
            if (omitted.Count > 0) lines.Add("** No se han escrito " + Count(omittedCount, "polilínea", "polilíneas")
                                              + " porque algún vértice no coincide con ningún punto (capas: " + string.Join(", ", omitted) + ").");
            lines.AddRange(warnings.Select(w => "** " + w));
            lines.AddRange(Reasons(read.Skipped));
            return string.Join("\n", lines);
        }

        [CommandMethod("ITCP", "ITROTEXPORTAR", CommandFlags.Modal)]
        public void ExportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Export;
                if (string.IsNullOrWhiteSpace(o.Layers)) o.Layers = RotService.DefaultLayers(db);
                if (!OptionsForm.Edit("Exportar líneas de rotura", ref o, "Escribe las líneas de las capas en un fichero ref (.ROT, con números de punto) o ASCII (con coordenadas). No cambia el dibujo.")) return;
                Cfg.Export = o;
                AppSettings.Save();
                bool refData = o.Format == FormatoRot.Numerado;
                string path;
                using (var dlg = new SaveFileDialog
                {
                    Title = "Exportar líneas de rotura",
                    Filter = refData ? "Líneas de rotura de REF (*.ROT)|*.ROT|Todos los ficheros|*.*" : "ASCII (*.txt)|*.txt|Todos los ficheros|*.*",
                    FileName = DrawingName(db) + (refData ? ".ROT" : "_roturas.txt"),
                    OverwritePrompt = true
                })
                {
                    SetFolder(dlg, db);
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    path = dlg.FileName;
                }
                RememberFolder(path);
                CadUtil.Msg(RunExport(db, o, path));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        static string DrawingName(Database db)
        {
            try { string n = Path.GetFileNameWithoutExtension(db.Filename); return string.IsNullOrEmpty(n) ? "roturas" : n; } catch { return "roturas"; }
        }

        static void SetFolder(FileDialog dlg, Database db)
        {
            try
            {
                string dir = !string.IsNullOrEmpty(Cfg.LastFolder) && Directory.Exists(Cfg.LastFolder) ? Cfg.LastFolder : Path.GetDirectoryName(db.Filename);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
            }
            catch { }
        }

        static void RememberFolder(string path)
        {
            try { Cfg.LastFolder = Path.GetDirectoryName(path); AppSettings.Save(); } catch { }
        }

        // ------------------------------------------------------------------ importar

        /// <summary>Lee el fichero. En ref los números de punto se buscan en los puntos del dibujo.</summary>
        internal static RotFile ReadImport(Database db, RotImportSettings o, string path)
        {
            string text = RotFiles.ReadText(path);
            if (o.Format == FormatoRot.Ascii) return RotAscii.Read(text);
            return RotNumbered.Read(text, BreaklineService.ReadPoints(db, false));
        }

        /// <summary>Cuántas líneas hay ya en las capas del fichero (para pedir confirmación) y en cuáles.</summary>
        internal static int ExistingOnLayers(Database db, RotFile file, out List<string> layers)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                return RotService.CountOnLayers(tr, db, file.Lines.Select(l => l.Layer).Distinct(StringComparer.OrdinalIgnoreCase), out layers);
        }

        /// <summary>Dibuja lo leído. Con <paramref name="deleteLayers"/> borra antes lo que hubiera en las capas del fichero (ya confirmado).</summary>
        internal static string RunImport(Database db, RotFile file, bool deleteLayers)
        {
            if (file.Lines.Count == 0) return "El fichero no tiene ninguna polilínea que dibujar." + string.Concat(file.Warnings.Take(10).Select(w => "\n** " + w));
            var warnings = new List<string>();
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string layerName in file.Lines.Select(l => l.Layer).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var info = file.FindLayer(layerName) ?? new RotLayer { Name = layerName };
                int color = info.Color >= 1 && info.Color <= 255 ? info.Color : 7;
                names[layerName] = BreakLayerName(db, info.Name, color, info.Linetype, warnings);
            }
            int erased = 0, locked = 0, split = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (deleteLayers) erased = RotService.EraseOnLayers(tr, db, names.Values, out locked);
                foreach (var line in file.Lines)
                    if (RotService.AddImported(tr, db, line, names[line.Layer])) split++;
                tr.Commit();
            }
            var res = new List<string> { Count(file.Lines.Count, "polilínea importada", "polilíneas importadas") + " en " + Count(names.Count, "capa", "capas") + " (" + string.Join(", ", names.Values) + ")." };
            if (deleteLayers) res.Add("  " + (erased == 0 ? "No había nada que borrar en esas capas." : Count(erased, "polilínea anterior borrada", "polilíneas anteriores borradas") + "."));
            if (locked > 0) res.Add("** " + Count(locked, "polilínea está", "polilíneas están") + " en una capa bloqueada y no se ha borrado.");
            if (split > 0) res.Add("  " + Count(split, "polilínea tenía arcos, que se han dividido en tramos rectos (son 3D).", "polilíneas tenían arcos, que se han dividido en tramos rectos (son 3D)."));
            res.AddRange(warnings.Select(w => "** " + w));
            res.AddRange(file.Warnings.Take(10).Select(w => "** " + w));
            if (file.Warnings.Count > 10) res.Add("** …y " + (file.Warnings.Count - 10) + " avisos más.");
            return string.Join("\n", res);
        }

        static string BreakLayerName(Database db, string name, int color, string linetype, List<string> warnings)
        {
            return BreaklineService.EnsureBreakLayer(db, name, color, linetype, warnings);
        }

        [CommandMethod("ITCP", "ITROTIMPORTAR", CommandFlags.Modal)]
        public void ImportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Import;
                if (!OptionsForm.Edit("Importar líneas de rotura", ref o, "Lee un fichero ref (.ROT, con números de punto) o ASCII (con coordenadas) y dibuja las polilíneas en la capa de su cabecera.")) return;
                Cfg.Import = o;
                AppSettings.Save();
                bool refData = o.Format == FormatoRot.Numerado;
                string path;
                using (var dlg = new OpenFileDialog
                {
                    Title = "Importar líneas de rotura",
                    Filter = refData ? "Líneas de rotura de REF (*.ROT)|*.ROT|Todos los ficheros|*.*" : "ASCII (*.txt)|*.txt|Todos los ficheros|*.*",
                    CheckFileExists = true
                })
                {
                    SetFolder(dlg, db);
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    path = dlg.FileName;
                }
                RememberFolder(path);
                var file = ReadImport(db, o, path);
                bool delete = false;
                if (o.DeleteLayers && file.Lines.Count > 0)
                {
                    List<string> layers;
                    int n = ExistingOnLayers(db, file, out layers);
                    if (n > 0)
                    {
                        if (!Prompts.YesNo("Se van a borrar " + Count(n, "polilínea", "polilíneas") + " de " + string.Join(", ", layers) + " antes de importar. ¿Continuar?", false))
                        { CadUtil.Msg("No se importa nada."); return; }
                        delete = true;
                    }
                }
                CadUtil.Msg(RunImport(db, file, delete));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
