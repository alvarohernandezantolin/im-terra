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
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.CatenaryCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Longitudinales ▸ Líneas Eléctricas (spec 064c): <c>ITPERCATENARIA</c> (definir, verificar y dibujar la catenaria sobre un perfil dibujado, con su
    /// <c>.CTN</c>), <c>ITPERCATBORRAR</c> e <c>ITPERCATLISTAR</c>. El cálculo está en <see cref="Catenary"/> y el fichero en <see cref="CatenaryFile"/>.
    /// Lo dibujado lleva datos extendidos «CATENARIA» (.CTN y manejador del terreno, P-1) y, si el perfil tiene vínculo, va a su grupo «CATENARIA»,
    /// así que <c>ITPERBORRAR</c> también lo quita.
    /// </summary>
    public class CatenaryCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal const string Kind = "CATENARIA";
        static LonCatenaryOptions Cfg { get { return AppSettings.Current.Longitudinales.Catenary; } }

        /// <summary>Manejador del terreno del perfil: identifica la catenaria sin vínculo.</summary>
        internal static string TerrainHandle(LonDrawnCommands.Picked p)
        {
            return p.Data != null && !p.Data.TerrainId.IsNull ? p.Data.TerrainId.Handle.ToString() : (p.Key ?? "");
        }

        /// <summary>Borra la catenaria del perfil: el grupo «CATENARIA» del vínculo y las entidades marcadas con el manejador de su terreno.</summary>
        internal static int EraseCatenary(Transaction tr, Database db, LonDrawnCommands.Picked p)
        {
            int n = 0;
            if (p.Link != null)
            {
                var mine = p.Link.Extras.Where(e => e.Kind == Kind).ToList();
                if (mine.Count > 0)
                {
                    n += ProfileLinkService.EraseHandles(tr, db, mine.SelectMany(e => e.Handles));
                    p.Link.Extras.RemoveAll(e => e.Kind == Kind);
                    ProfileLinkService.Update(tr, db, p.Key, p.Link);
                }
            }
            string th = TerrainHandle(p);
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (id.IsErased) continue;
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null || CadUtil.XKind(ent) != Kind) continue;
                var x = CadUtil.GetXData(ent);
                if (x.Length > 3 && string.Equals(x[3].Value as string, th, StringComparison.OrdinalIgnoreCase)) { ent.UpgradeOpen(); ent.Erase(); n++; }
            }
            return n;
        }

        /// <summary>Dibuja la catenaria sobre el perfil (sustituye la anterior, D-20). Devuelve el mensaje; <paramref name="line"/> es lo calculado.</summary>
        internal static string RunDraw(Database db, LonDrawnCommands.Picked p, IList<LonPoint> terrain, CatenaryDoc doc, string ctnPath, LonCatenaryOptions o, out CatenaryLine line)
        {
            line = Catenary.Build(doc, terrain, o.Step);
            if (line.Points.Count == 0) throw new InvalidOperationException(string.Join(" ", line.Warnings));
            var f = p.Frame;
            string th = TerrainHandle(p);
            int erased;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erased = EraseCatenary(tr, db, p);
                long seed = db.Handseed.Value;
                string layS = LonDrawnCommands.LayerOr(tr, db, string.IsNullOrWhiteSpace(o.SupportLayer) ? "CATENARIA_APOYO" : o.SupportLayer);
                string layC = LonDrawnCommands.LayerOr(tr, db, string.IsNullOrWhiteSpace(o.Layer) ? "CATENARIA" : o.Layer);
                var ms = CadUtil.ModelSpace(tr, db);
                Func<Entity, ObjectId> Add = e =>
                {
                    var id = ms.AppendEntity(e);
                    tr.AddNewlyCreatedDBObject(e, true);
                    CadUtil.SetXData(e, Kind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, ctnPath ?? ""), new TypedValue((int)DxfCode.ExtendedDataAsciiString, th));
                    return id;
                };
                foreach (var s in line.Supports)
                {
                    double x0, y0, x1, y1;
                    f.ToDrawing(s.Pk, s.Ground, out x0, out y0);
                    f.ToDrawing(s.Pk, s.Head, out x1, out y1);
                    var ln = new Line(new Point3d(x0, y0, 0), new Point3d(x1, y1, 0)) { Layer = layS };
                    ln.ColorIndex = o.SupportColor > 0 ? o.SupportColor : 256;
                    Add(ln);
                }
                var pl = new Polyline { Layer = layC };
                for (int i = 0; i < line.Points.Count; i++)
                {
                    double x, y;
                    f.ToDrawing(line.Points[i].Pk, line.Points[i].Z, out x, out y);
                    pl.AddVertexAt(i, new Point2d(x, y), 0, 0, 0);
                }
                Add(pl);
                if (p.Link != null)
                    ProfileLinkService.Register(tr, db, p.Key, p.Link, Kind, ctnPath ?? "", ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
            }
            var err = Catenary.Verify(line, terrain, doc.MinClearance);
            return "Catenaria dibujada: " + line.Supports.Count + " apoyos y " + line.Points.Count + " vértices"
                + (erased > 0 ? " (sustituye a la anterior)" : "")
                + (err.Count == 0 ? "; se cumple la distancia mínima al terreno." : "; " + err.Count + " puntos por debajo de la distancia mínima.")
                + (p.Link == null ? " El perfil no tiene vínculo: ITPERBORRAR no la quitará (use ITPERCATBORRAR)." : "");
        }

        static string DefaultCtn()
        {
            string dwg = CadUtil.Doc.Name;
            string dir = Path.IsPathRooted(dwg) ? Path.GetDirectoryName(dwg) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(dir, Path.GetFileNameWithoutExtension(dwg) + ".CTN");
        }

        const string Filter = "Fichero de catenarias (*.CTN)|*.CTN|Todos los ficheros|*.*";

        static string AskCtn(bool create)
        {
            string def = DefaultCtn();
            FileDialog dlg = create ? (FileDialog)new SaveFileDialog { OverwritePrompt = false, Title = "Fichero de definición de Catenarias" }
                                    : new OpenFileDialog { Title = "Fichero de definición de Catenarias" };
            using (dlg)
            {
                dlg.Filter = Filter;
                dlg.InitialDirectory = Path.GetDirectoryName(def);
                dlg.FileName = Path.GetFileName(def);
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
            }
        }

        static void ShowTables(IList<ListingTable> tables, string title)
        {
            var o = AppSettings.Current.Listing;
            ListingTable draw = null;
            using (var f = new ListingForm(tables, o, title))
            {
                AcApp.ShowModalDialog(null, f, false);
                if (f.DrawTableRequested) draw = f.SelectedTable;
            }
            if (draw != null) ListingCommands.DrawTable(draw, o);
        }

        static bool EditOptions(LonCatenaryOptions target)
        {
            var copy = AppSettings.Clone(target);
            if (!OptionsForm.Edit("Opciones de Líneas Eléctricas", ref copy, "Valores de un fichero .CTN nuevo, capas de la catenaria y de los apoyos y paso de cálculo.")) return false;
            foreach (var pr in typeof(LonCatenaryOptions).GetProperties().Where(q => q.CanRead && q.CanWrite)) pr.SetValue(target, pr.GetValue(copy, null), null);
            AppSettings.Current.Longitudinales.Catenary = target;
            AppSettings.Save();
            return true;
        }

        [CommandMethod("ITCP", "ITPERCATENARIA", CommandFlags.Modal)]
        public void DefineCmd()
        {
            try
            {
                var p = LonDrawnCommands.PickProfile("Perfil longitudinal: ", false);
                if (p == null) return;
                var db = CadUtil.Doc.Database;
                var terrain = LonDrawnCommands.TerrainOf(db, p);
                string path = AskCtn(true);
                if (path == null) return;
                CatenaryDoc doc = File.Exists(path) ? CatenaryFile.Read(path) : null;
                CadUtil.Msg(doc != null ? "Fichero de catenaria: " + path + " (" + doc.Supports.Count + " apoyos)." : "Fichero de catenaria nuevo: " + path);
                var o = Cfg;
                Func<Form, double?> pick = form =>
                {
                    using (CadUtil.Ed.StartUserInteraction(form))
                    {
                        Point3d q;
                        if (!Prompts.Point("Punto del perfil para el apoyo: ", out q)) return null;
                        double pk, z;
                        p.Frame.FromDrawing(q.X, q.Y, out pk, out z);
                        return Math.Round(pk, 3);
                    }
                };
                Func<CatenaryDoc, string> draw = d =>
                {
                    try { CatenaryLine l; string m = RunDraw(db, p, terrain, d, path, o, out l); CadUtil.Msg(m); CadUtil.Ed.Regen(); return m; }
                    catch (System.Exception ex) { LonDrawnCommands.Fail(ex); return ex.Message; }
                };
                using (var f = new CatenaryForm(doc, terrain, o, path, pick, draw, t => ShowTables(new[] { t }, t.Title), EditOptions))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    CatenaryFile.Write(path, f.Result);
                    CadUtil.Msg("Fichero de catenaria guardado: " + path + " (" + f.Result.Supports.Count + " apoyos).");
                }
            }
            catch (System.Exception ex) { LonDrawnCommands.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITPERCATBORRAR", CommandFlags.Modal)]
        public void EraseCmd()
        {
            try
            {
                var p = LonDrawnCommands.PickProfile("Perfil longitudinal: ", false);
                if (p == null) return;
                var db = CadUtil.Doc.Database;
                int n;
                using (var tr = db.TransactionManager.StartTransaction()) { n = EraseCatenary(tr, db, p); tr.Commit(); }
                CadUtil.Msg(n > 0 ? "Catenaria borrada: " + n + " entidades (apoyos y curva). El fichero .CTN no se toca." : "Ese perfil no tiene catenaria dibujada.");
            }
            catch (System.Exception ex) { LonDrawnCommands.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITPERCATLISTAR", CommandFlags.Modal)]
        public void ListCmd()
        {
            try
            {
                var r = CadUtil.Ed.GetEntity(new PromptEntityOptions("\nPerfil longitudinal (Intro para elegir solo el fichero): ") { AllowNone = true });
                if (r.Status != PromptStatus.OK && r.Status != PromptStatus.None) return;
                string path = AskCtn(false);
                if (path == null) return;
                ShowTables(Catenary.ListingTables(CatenaryFile.Read(path)), "Catenaria. Listados de Vanos");
            }
            catch (System.Exception ex) { LonDrawnCommands.Fail(ex); }
        }
    }
}
