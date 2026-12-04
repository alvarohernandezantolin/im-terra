using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.PointCodeCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Puntos ▸ Códigos y resto (spec 055): clasificar por niveles, códigos a partir de polilíneas, listado de códigos diferentes (con *Añadir a
    /// BDC*), rotular puntos, comparación de dos ficheros e insertar nube de puntos. Las reglas están en el núcleo (<see cref="CodeLevels"/>,
    /// <see cref="CodeFromPolylines"/>, <see cref="DistinctCodes"/>, <see cref="BdcWriter"/>, <see cref="PointFileCompare"/>); aquí se piden los
    /// datos y se cambia el dibujo en una transacción. Cada orden tiene un <c>Run…</c> sin preguntas que usa también la sonda <c>ITPRUEBA055</c>.
    /// </summary>
    public class PointCodeCommands
    {
        static PointEditOptions Cfg { get { return AppSettings.Current.PointEdit; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException || ex is UnauthorizedAccessException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string Folder(Database db)
        {
            try { return string.IsNullOrEmpty(db.Filename) ? "" : Path.GetDirectoryName(db.Filename); } catch { return ""; }
        }

        internal static List<EditPoint> AllPoints(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = PointService.AllEditPoints(tr, db);
                tr.Commit();
                return l;
            }
        }

        // ------------------------------------------------------------- BDC

        /// <summary>La BDC que usa <c>ITPUNCOD</c> (configurada → la de el programa de referencia → la de ejemplo de IM-Terra).</summary>
        internal static BdcLocation LocateBdc()
        {
            string dataDir = Path.GetDirectoryName(AppSettings.FilePath);
            return BdcLocator.Resolve(AppSettings.Current.Codes.BdcPath, BdcLocator.Defaultel programa de referenciaRoots(), BdcLocator.DefaultLanguages(), dataDir);
        }

        /// <summary>Lee la BDC y avisa de lo que haga falta; <c>null</c> si no hay ninguna.</summary>
        internal static List<CodeEntry> ReadBdc(out BdcLocation loc)
        {
            loc = LocateBdc();
            foreach (string w in loc.Warnings) CadUtil.Msg(w);
            if (loc.Source == BdcSource.None) { CadUtil.Msg(loc.Error ?? "No hay BDC."); return null; }
            if (loc.Created) CadUtil.Msg("Se ha creado una BDC de ejemplo en " + loc.Path + ": edítela o indique la suya en las opciones de ITPUNCOD.");
            var bdc = BdcFile.Read(loc.Path);
            foreach (var i in bdc.Issues.Take(5)) CadUtil.Msg("BDC " + i);
            if (bdc.Issues.Count > 5) CadUtil.Msg("... y " + (bdc.Issues.Count - 5) + " avisos más de la BDC.");
            CadUtil.Msg("BDC: " + loc.Path + " (" + bdc.Entries.Count + " códigos).");
            return bdc.Entries;
        }

        // ------------------------------------------------------------- Clasificar Puntos por Niveles (RF-7)

        internal static EditResult RunClassify(IList<EditPoint> pts, IList<CodeEntry> bdc, ClassifyOptions o)
        {
            return CodeLevels.Classify(pts, bdc, o.UnmatchedLevel());
        }

        [CommandMethod("ITCP", "ITPUNCLASIFICAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Classify()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                BdcLocation loc;
                var bdc = ReadBdc(out loc);
                if (bdc == null) return;
                var o = Cfg.Classify;
                if (!OptionsForm.Edit("Clasificar puntos por niveles", ref o, "Pone a cada punto el nivel que su código tiene en la base de datos de códigos (" + Path.GetFileName(loc.Path) + "). Después se eligen los puntos (Aceptar en la selección = todos).")) return;
                Cfg.Classify = o; AppSettings.Save();
                List<EditPoint> all; PointGroups groups;
                var pts = PointEditCommands.ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var r = RunClassify(pts, bdc, o);
                foreach (string i in r.Info) CadUtil.Msg(i);
                PointEditCommands.Apply(db, r, "Clasificar puntos por niveles");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Asignar Códigos a partir de Polilíneas (RF-8)

        /// <summary>Las polilíneas ligeras, 2D y 3D designadas, con sus vértices en universales y su capa.</summary>
        internal static List<CodePolyline> ReadPolylines(Database db, IEnumerable<ObjectId> ids, out int skipped)
        {
            var res = new List<CodePolyline>();
            skipped = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (!(c is Polyline || c is Polyline2d || c is Polyline3d)) { skipped++; continue; }
                    var pl = new CodePolyline(c.Layer);
                    foreach (var v in ContourEditService.RealVertices(tr, c)) pl.AddVertex(v.X, v.Y);
                    res.Add(pl);
                }
                tr.Commit();
            }
            return res;
        }

        internal static EditResult RunCodePoly(IList<EditPoint> all, IList<CodePolyline> polys, CodePolyOptions o)
        {
            return CodeFromPolylines.Assign(all, polys, o.Tolerance, o.Mode == AsignacionCodigo.Anadir);
        }

        [CommandMethod("ITCP", "ITPUNCODPOL", CommandFlags.Modal)]
        public void CodesFromPolylines()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var all = AllPoints(db);
                if (all.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo: impórtelos con ITPUNIMP."); return; }
                var o = Cfg.CodePoly;
                if (!OptionsForm.Edit("Asignar códigos a partir de polilíneas", ref o, "El nombre de la capa de cada polilínea pasa a ser el código de los puntos que están junto a alguno de sus vértices. Después se designan las polilíneas.")) return;
                string err = CodeFromPolylines.ValidateTolerance(o.Tolerance);
                if (err != null) { CadUtil.Msg("** " + err + "."); return; }
                Cfg.CodePoly = o; AppSettings.Save();
                var ids = Prompts.Select("Seleccione polilíneas: ", "LWPOLYLINE,POLYLINE");
                if (ids == null) return;
                int skipped;
                var polys = ReadPolylines(db, ids, out skipped);
                if (skipped > 0) CadUtil.Msg(skipped + " objetos no son polilíneas.");
                var r = RunCodePoly(all, polys, o);
                foreach (string i in r.Info) CadUtil.Msg(i);
                PointEditCommands.Apply(db, r, "Asignar códigos");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Listado de Códigos Diferentes (RF-9, D-4, P-2)

        /// <summary>
        /// Añade los códigos a la BDC en uso si es de IM-Terra; si es la de el programa de referencia (o está protegida), crea —con permiso— una BDC propia como copia de
        /// ella más los nuevos y la deja configurada (spec 055, P-2). <paramref name="path"/> sale con la BDC usada. Devuelve sus filas, o
        /// <c>null</c> si no se añadió nada.
        /// </summary>
        internal static IList<CodeEntry> AddCodes(ref string path, BdcSource source, IList<DistinctCode> items, Func<string, string> askOwnPath)
        {
            return AddCodes(ref path, source, items, askOwnPath, dest => { AppSettings.Current.Codes.BdcPath = dest; AppSettings.Save(); });
        }

        /// <summary>Como el anterior; <paramref name="configure"/> deja configurada la BDC propia (la sonda no toca la configuración).</summary>
        internal static IList<CodeEntry> AddCodes(ref string path, BdcSource source, IList<DistinctCode> items, Func<string, string> askOwnPath, Action<string> configure)
        {
            var entries = items.Select(d => BdcWriter.Defaults(d.Code)).ToList();
            if (source == BdcSource.el programa de referencia || BdcWriter.IsProtected(path))
            {
                string dest = askOwnPath?.Invoke(path);
                if (string.IsNullOrEmpty(dest)) return null;
                if (BdcWriter.IsProtected(dest)) throw new InvalidOperationException("No se escribe en la carpeta de una instalación: elija otra carpeta.");
                bool existed = File.Exists(dest);
                int n = existed ? BdcWriter.Append(dest, entries) : BdcWriter.CopyWith(path, dest, entries);
                configure?.Invoke(dest);
                CadUtil.Msg((existed ? "" : "BDC propia creada como copia de la de el programa de referencia: ") + n + (n == 1 ? " código añadido" : " códigos añadidos") + " en " + dest + ". Desde ahora IM-Terra usa esa BDC (opciones de ITPUNCOD).");
                path = dest;
            }
            else
            {
                int n = BdcWriter.Append(path, entries);
                CadUtil.Msg(n + (n == 1 ? " código añadido" : " códigos añadidos") + " a " + path + ".");
            }
            return BdcFile.Read(path).Entries;
        }

        /// <summary>Pregunta dónde crear la BDC propia (por defecto <c>%APPDATA%\IMTerra\Codigos.BDC</c>).</summary>
        static string AskOwnBdc(IWin32Window owner, string refPath)
        {
            string msg = "La BDC en uso es la de el programa de referencia:\n" + refPath + "\n\nNo se modifica. ¿Crear una BDC propia de IM-Terra con sus códigos más los nuevos y usarla desde ahora?";
            if (MessageBox.Show(owner, msg, "Añadir a BDC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return null;
            string dataDir = Path.GetDirectoryName(AppSettings.FilePath);
            using (var dlg = new SaveFileDialog { Title = "BDC propia de IM-Terra", Filter = "Base de datos de códigos (*.bdc)|*.bdc|Todos (*.*)|*.*", OverwritePrompt = false, InitialDirectory = dataDir, FileName = BdcLocator.SampleFileName })
            {
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
                if (File.Exists(dlg.FileName) &&
                    MessageBox.Show(owner, dlg.FileName + " ya existe: se le añadirán los códigos nuevos (no se copia la de el programa de referencia encima). ¿Seguir?", "Añadir a BDC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return null;
                return dlg.FileName;
            }
        }

        internal static List<DistinctCode> RunDistinct(IEnumerable<EditPoint> all, IList<CodeEntry> bdc)
        {
            return DistinctCodes.Count(all.Select(p => p.Code), bdc ?? new List<CodeEntry>());
        }

        [CommandMethod("ITCP", "ITPUNCODDIF", CommandFlags.Modal)]
        public void DistinctCodesList()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var all = AllPoints(db);
                if (all.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo: impórtelos con ITPUNIMP."); return; }
                BdcLocation loc;
                var bdc = ReadBdc(out loc) ?? new List<CodeEntry>();
                var list = RunDistinct(all, bdc);
                CadUtil.Msg(list.Count + " códigos distintos en " + all.Count + " puntos; " + list.Count(d => !d.InBdc) + " no están en la BDC.");
                string path = loc.Path; var source = loc.Source;
                using (var f = new CodesForm(list, path == null ? "" : Path.GetFileName(path), AppSettings.Current.Listing))
                {
                    f.AddToBdc = items =>
                    {
                        if (path == null) throw new InvalidOperationException("No hay BDC.");
                        var res = AddCodes(ref path, source, items, p => AskOwnBdc(f, p));
                        if (res != null) { source = BdcSource.Configured; f.SetBdcName(Path.GetFileName(path)); }
                        return res;
                    };
                    AcApp.ShowModalDialog(null, f, false);
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Rotular Puntos (RF-10, P-1)

        /// <summary>Dibuja la tabla de puntos en <paramref name="origin"/> (esquina superior izquierda); devuelve el número de tablas.</summary>
        internal static int RunRotulate(Database db, IList<EditPoint> pts, RotulateOptions o, Point3d origin)
        {
            var lst = AppSettings.Current.Listing;
            var listing = PointListing.Build(pts.Select(p => p.ToRecord()), o.Fields(), lst.DecimalsXY, lst.DecimalsZ);
            int lines = ListingSplit.LinesFor(pts.Count, Math.Max(1, o.Tables));
            var lo = new ListingOptions
            {
                LinesPerTable = lines, TextHeight = o.TextHeight, TableStyle = lst.TableStyle, DecimalComma = lst.DecimalComma,
                Layer = string.IsNullOrWhiteSpace(o.Layer) ? "TOPO-ROTULOS" : o.Layer.Trim(),
            };
            using (var tr = db.TransactionManager.StartTransaction())
            {
                bool fb;
                int n = ListingService.DrawTables(tr, db, listing, lo, origin, !o.NativeTable, out fb);
                tr.Commit();
                return n;
            }
        }

        [CommandMethod("ITCP", "ITPUNROTULAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Rotulate()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                List<EditPoint> all; PointGroups groups;
                var pts = PointEditCommands.ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = Cfg.Rotulate;
                o.RowCount = pts.Count;
                o.Lines = ListingSplit.LinesFor(pts.Count, Math.Max(1, o.Tables));
                if (!OptionsForm.Edit("Tabla de puntos", ref o, "Dibuja una tabla con los " + pts.Count + " puntos elegidos, ordenados por nombre: elija los elementos y en cuántas tablas se reparten.")) return;
                if (!o.AnyElement()) { CadUtil.Msg("** Marque al menos un elemento."); return; }
                Cfg.Rotulate = o; AppSettings.Save();
                Point3d origin;
                if (!Prompts.Point("Origen del listado (esquina superior izquierda): ", out origin)) return;
                int n = RunRotulate(db, pts, o, origin);
                CadUtil.Msg("Rotular puntos: " + pts.Count + " puntos en " + n + (n == 1 ? " tabla" : " tablas") + " (capa " + (string.IsNullOrWhiteSpace(o.Layer) ? "TOPO-ROTULOS" : o.Layer.Trim()) + ").");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Comparación de puntos (RF-11, D-6, P-5)

        internal static PointCompareResult RunCompare(string first, string second, CompareFilesOptions o, List<string> errors)
        {
            var fmt = o.ToFormat();
            var e1 = new List<string>(); var e2 = new List<string>();
            var a = PointFile.Read(first, fmt, e1);
            var b = PointFile.Read(second, fmt, e2);
            if (errors != null)
            {
                errors.AddRange(e1.Select(x => Path.GetFileName(first) + ": " + x));
                errors.AddRange(e2.Select(x => Path.GetFileName(second) + ": " + x));
            }
            return PointFileCompare.Compare(a, b);
        }

        [CommandMethod("ITCP", "ITPUNCOMPARAR", CommandFlags.Modal)]
        public void CompareFiles()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.CompareFiles;
                if (!OptionsForm.Edit("Comparación de puntos", ref o, "Compara dos ficheros de puntos con el mismo formato: empareja los puntos por nombre y da sus diferencias.")) return;
                Cfg.CompareFiles = o; AppSettings.Save();
                string first, second;
                using (var dlg = new OpenFileDialog { Title = "Primer fichero de puntos", Filter = PointFile.Filter, InitialDirectory = Folder(db) })
                    first = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                if (first == null) return;
                using (var dlg = new OpenFileDialog { Title = "Segundo fichero de puntos", Filter = PointFile.Filter, InitialDirectory = Path.GetDirectoryName(first) })
                    second = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                if (second == null) return;
                var errors = new List<string>();
                var r = RunCompare(first, second, o, errors);
                CadUtil.Msg("Comparación de puntos: " + r.Summary);
                foreach (string w in r.Warnings) CadUtil.Msg("** " + w);
                if (errors.Count > 0) { CadUtil.Msg("** " + errors.Count + " líneas no se han podido leer:"); foreach (string e in errors.Take(5)) CadUtil.Msg("   " + e); }
                var table = PointFileCompare.ToListing(r, o.Decimals);
                bool draw;
                using (var f = new ListingForm(table, AppSettings.Current.Listing)) { AcApp.ShowModalDialog(null, f, false); draw = f.DrawTableRequested; }
                AppSettings.Save();
                if (!draw) return;
                Point3d origin;
                if (!Prompts.Point("Origen de la tabla (esquina superior izquierda): ", out origin)) return;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    bool fb;
                    ListingService.DrawTables(tr, db, table, AppSettings.Current.Listing, origin, out fb);
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Insertar Nube de Puntos (RF-12, D-7)

        internal static string CloudFilter()
        {
            string pats = string.Join(";", PointCloudHost.Extensions.Select(e => "*." + e));
            return "Nubes de puntos (" + pats.Replace(";", ", ") + ")|" + pats + "|Todos (*.*)|*.*";
        }

        /// <summary><c>null</c> si el CAD admite el fichero; si no, el aviso.</summary>
        internal static string CheckCloud(string path)
        {
            string ext = (Path.GetExtension(path) ?? "").TrimStart('.').ToLowerInvariant();
            if (!File.Exists(path)) return "No se encuentra el fichero " + path + ".";
            return PointCloudHost.Extensions.Contains(ext) ? null : PointCloudHost.Unsupported;
        }

        [CommandMethod("ITCP", "ITPUNNUBE", CommandFlags.Modal)]
        public void PointCloud()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string path;
                using (var dlg = new OpenFileDialog { Title = "Fichero de nube de puntos", Filter = CloudFilter(), InitialDirectory = Folder(db) })
                    path = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                if (path == null) return;
                string err = CheckCloud(path);
                if (err != null) { CadUtil.Msg("** " + err); return; }
                CadUtil.Msg("Insertando nube de puntos «" + Path.GetFileName(path) + "» con la orden de " + PointCloudHost.CadName + " (conteste a sus preguntas; puede tardar).");
                CadUtil.Doc.SendStringToExecute(PointCloudHost.Command(path), true, false, false);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
