using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml.Serialization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.LonDrawnCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Longitudinales ▸ perfil dibujado (spec 064b): el vínculo del perfil que dibuja <c>ITPERLON</c> (también desde un <c>.LON</c>) y las órdenes
    /// <c>ITPERBORRAR</c>, <c>ITPERPROPIEDADES</c>, <c>ITPERREVISAR</c>, <c>ITPERINCORPORA</c>, <c>ITPERPROYPUN</c>, <c>ITPERPROYPOL</c>,
    /// <c>ITPERPLANTAPUN</c>, <c>ITPERAPLANTA</c>, <c>ITPERROTULAR</c>, <c>ITPERBLOQUE</c> e <c>ITPERTEXTO</c>. El cálculo está en
    /// <c>IMTerra.Core/LongProfile</c> (<see cref="ProfileTools"/>, <see cref="ProfileLink"/>).
    /// </summary>
    public class LonDrawnCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }
        static LonToolsSettings Cfg { get { return AppSettings.Current.Longitudinales; } }

        internal static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException || ex is RoadFormatException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        // ------------------------------------------------------------------ Dibujo con vínculo (ITPERLON)

        static string ToXml(LongProfileOptions o)
        {
            var ser = new XmlSerializer(typeof(LongProfileOptions));
            using (var w = new StringWriter()) { ser.Serialize(w, o); return w.ToString(); }
        }

        static LongProfileOptions FromXml(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return new LongProfileOptions();
            var ser = new XmlSerializer(typeof(LongProfileOptions));
            using (var r = new StringReader(xml)) return (LongProfileOptions)ser.Deserialize(r);
        }

        /// <summary>Dibuja el perfil y devuelve las entidades creadas y su marco (de los datos <c>PERFIL</c> del terreno o, si faltan, del origen y el plano).</summary>
        static List<ObjectId> DrawBase(Transaction tr, Database db, string name, Alignment al, IList<string> names, IList<List<ProfilePoint>> profs, LongProfileOptions o,
            Point3d origin, ProfileDrawer.LongLayout lay, IList<ProfileMark> marks, out ProfileFrame frame)
        {
            long seed = db.Handseed.Value;
            ProfileDrawer.DrawLongitudinal(tr, db, name, al, names, profs, o, origin, lay, marks);
            var ids = ProfileLinkService.CreatedSince(tr, db, seed);
            frame = null;
            foreach (var id in ids)
            {
                var d = ProfileDrawer.ReadProfile(tr, id);
                if (d != null) { frame = d.Frame; break; }
            }
            if (frame == null) frame = new ProfileFrame { OriginX = origin.X, OriginY = origin.Y, Datum = lay.Datum, Exaggeration = o.Exaggeration, Pk0 = o.StartPk };
            return ids;
        }

        /// <summary>Dibuja el perfil y guarda su vínculo (RF-7, D-9). Devuelve la clave del vínculo.</summary>
        internal static string DrawLinked(Transaction tr, Database db, string name, Alignment al, IList<string> names, IList<List<ProfilePoint>> profs, LongProfileOptions o,
            Point3d origin, ProfileDrawer.LongLayout lay, IList<ProfileMark> marks, string lonPath, string axisPath, string surfacePath, out ProfileLink link)
        {
            ProfileFrame frame;
            var ids = DrawBase(tr, db, name, al, names, profs, o, origin, lay, marks, out frame);
            link = new ProfileLink
            {
                Name = name ?? "", LonPath = lonPath ?? "", AxisPath = axisPath ?? "", SurfacePath = surfacePath ?? "", Frame = frame, Length = al.Length,
                OptionsXml = ToXml(o)
            };
            link.Base.AddRange(ids.Select(i => i.Handle.ToString()));
            return ProfileLinkService.Save(tr, db, link);
        }

        /// <summary>Los vértices del <c>.LON</c> como perfil para <see cref="ProfileDrawer"/> (los PK repetidos se quedan con el primero).</summary>
        static List<ProfilePoint> ToProfile(IList<LonPoint> pts, double pk0)
        {
            var res = new List<ProfilePoint>();
            foreach (var p in pts)
                if (res.Count == 0 || p.Pk - pk0 > res[res.Count - 1].Dist + 1e-9) res.Add(new ProfilePoint { Dist = p.Pk - pk0, Z = p.Elevation });
            return res;
        }

        /// <summary>Dibuja un <c>.LON</c> en <paramref name="origin"/> con las opciones dadas y su vínculo (rutina de <c>ITPERLON</c> y de la sonda).</summary>
        internal static string DrawLonAt(Database db, string lonPath, LongProfileOptions o, Point3d origin, string name, out ProfileLink link)
        {
            var doc = LonFile.Read(lonPath);
            LonEdit.SortIfNeeded(doc);
            if (doc.Points.Count < 2) throw new InvalidOperationException("El perfil tiene menos de dos vértices.");
            var oo = FromXml(ToXml(o));
            oo.StartPk = doc.Points[0].Pk;
            oo.LonFile = lonPath;
            var prof = ToProfile(doc.Points, oo.StartPk);
            double len = prof[prof.Count - 1].Dist;
            var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(len, 0, 0) });
            var profs = new List<List<ProfilePoint>> { prof };
            var lay = ProfileDrawer.ComputeLayout(profs, oo);
            if (!lay.Valid) throw new InvalidOperationException("No se puede dibujar el perfil (sin cotas válidas).");
            string key;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                key = DrawLinked(tr, db, name, al, new List<string> { "Terreno" }, profs, oo, origin, lay, null, lonPath, doc.EjePath ?? "", doc.SurfacePath ?? "", out link);
                tr.Commit();
            }
            return key;
        }

        /// <summary><c>ITPERLON</c> con «Perfil longitudinal (.LON)» (D-12): nombre, punto de inserción y dibujo con vínculo.</summary>
        internal static void DrawLonFile(Database db, LongProfileOptions o)
        {
            string path = Path.GetFullPath(o.LonFile.Trim());
            if (!File.Exists(path)) throw new FileNotFoundException("No existe el perfil: " + path, path);
            var nm = Prompts.String("Nombre del perfil", Path.GetFileNameWithoutExtension(path));
            if (nm == null) return;
            if (!Prompts.Point("Punto de inserción (origen del perfil, sobre el plano de comparación): ", out var org)) return;
            ProfileLink link;
            DrawLonAt(db, path, o, org, nm, out link);
            CadUtil.Msg(string.Format(Inv, "Perfil {0} desde {1}: {2:F2} m, PC={3:F2}.", nm, Path.GetFileName(path), link.Length, link.Frame.Datum));
        }

        // ------------------------------------------------------------------ Designar el perfil

        internal sealed class Picked
        {
            public string Key;
            public ProfileLink Link;
            public ProfileFrame Frame;
            public ProfileDrawer.ProfileData Data;
            public double PkEnd;
        }

        internal static ObjectId IdOf(Database db, string h)
        {
            long v;
            if (!long.TryParse(h, NumberStyles.HexNumber, Inv, out v)) return ObjectId.Null;
            ObjectId id;
            return db.TryGetObjectId(new Handle(v), out id) && !id.IsErased ? id : ObjectId.Null;
        }

        /// <summary>El perfil de una entidad: su vínculo (si lo tiene) y su marco.</summary>
        internal static Picked ProfileOf(Database db, ObjectId id, bool needLink)
        {
            var p = new Picked();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                p.Link = ProfileLinkService.LinkOf(tr, db, id, out p.Key);
                if (p.Link != null)
                    foreach (string h in p.Link.Base)
                    {
                        var tid = IdOf(db, h);
                        if (tid.IsNull) continue;
                        var d = ProfileDrawer.ReadProfile(tr, tid);
                        if (d != null) { p.Data = d; break; }
                    }
                if (p.Data == null) p.Data = ProfileDrawer.ReadProfile(tr, id);
                tr.Commit();
            }
            p.Frame = p.Link != null ? p.Link.Frame : (p.Data != null ? p.Data.Frame : null);
            if (p.Frame == null) throw new InvalidOperationException("La entidad no es de un perfil longitudinal de IM-Terra (dibújelo con ITPERLON).");
            if (p.Link == null)
            {
                if (needLink) throw new InvalidOperationException("El perfil no tiene vínculo (está dibujado con una versión anterior): vuelva a dibujarlo con ITPERLON.");
                CadUtil.Msg("** El perfil no tiene vínculo (versión anterior): lo que se añada no se registra con él.");
            }
            p.PkEnd = p.Link != null ? p.Link.PkEnd : p.Frame.Pk0 + (p.Data != null ? p.Data.Length : 1e9);
            return p;
        }

        internal static Picked PickProfile(string msg, bool needLink)
        {
            var r = CadUtil.Ed.GetEntity(new PromptEntityOptions("\n" + msg));
            if (r.Status != PromptStatus.OK) return null;
            return ProfileOf(CadUtil.Doc.Database, r.ObjectId, needLink);
        }

        /// <summary>Vértices del terreno del perfil: los del <c>.LON</c> vinculado o, si no hay, los de la polilínea dibujada.</summary>
        internal static List<LonPoint> TerrainOf(Database db, Picked p)
        {
            if (p.Link != null && !string.IsNullOrWhiteSpace(p.Link.LonPath) && File.Exists(p.Link.LonPath))
            {
                var doc = LonFile.Read(p.Link.LonPath);
                LonEdit.SortIfNeeded(doc);
                return doc.Points;
            }
            if (p.Data == null || p.Data.TerrainId.IsNull) throw new InvalidOperationException("No se encuentra el terreno del perfil.");
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var c = (Curve)tr.GetObject(p.Data.TerrainId, OpenMode.ForRead);
                var v = CadUtil.CurveVertices(c, 0.5);
                tr.Commit();
                return LonFromDrawing.FromFrame(v, p.Frame, double.NaN, double.NaN);
            }
        }

        /// <summary>Eje del perfil: el <c>.EJE</c> del vínculo si existe; si no, designado o de fichero.</summary>
        static PlanAxis AxisFor(Picked p)
        {
            string path = p.Link != null ? p.Link.AxisPath : null;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) { CadUtil.Msg("Eje del perfil: " + path); return CrossCommands.LoadAxisFile(path); }
            string k = Prompts.Keyword("Eje del perfil", "Dibujo", "Dibujo", "Fichero");
            if (k == null) return null;
            if (k == "Fichero")
                using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de REF (*.EJE)|*.EJE|Todos los ficheros|*.*" })
                    return dlg.ShowDialog() == DialogResult.OK ? CrossCommands.LoadAxisFile(dlg.FileName) : null;
            string ap;
            return CrossCommands.PickAxis(out ap);
        }

        internal static string LayerOr(Transaction tr, Database db, string layer, short color = 7)
        {
            if (string.IsNullOrWhiteSpace(layer)) return ((LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead)).Name;
            string l = CadUtil.CleanSymbolName(layer.Trim());
            CadUtil.EnsureLayer(tr, db, l, color);
            return l;
        }

        static void Register(Transaction tr, Database db, Picked p, string kind, string name, long seed)
        {
            if (p == null || p.Link == null) return;
            ProfileLinkService.Register(tr, db, p.Key, p.Link, kind, name, ProfileLinkService.CreatedSince(tr, db, seed));
        }

        // ------------------------------------------------------------------ Borrar Perfil

        internal static int RunErase(Database db, string key, ProfileLink link)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int n = ProfileLinkService.EraseHandles(tr, db, link.AllHandles());
                ProfileLinkService.Delete(tr, db, key);
                tr.Commit();
                return n;
            }
        }

        [CommandMethod("ITCP", "ITPERBORRAR", CommandFlags.Modal)]
        public void EraseCmd()
        {
            try
            {
                var p = PickProfile("Designe el perfil longitudinal: ", true);
                if (p == null) return;
                int n = RunErase(CadUtil.Doc.Database, p.Key, p.Link);
                CadUtil.Msg("Perfil «" + p.Link.Name + "» borrado: " + n + " entidades (con lo incorporado y lo añadido). El fichero .LON no se toca.");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Propiedades

        internal static ListingTable PropertiesTable(ProfileLink link, IList<LonPoint> terrain)
        {
            var t = new ListingTable("Propiedades del perfil");
            t.Columns.Add(new ListingColumn("Dato", ListingAlign.Left, 0));
            t.Columns.Add(new ListingColumn("Valor", ListingAlign.Left, 0));
            Func<string, string> Or = s => string.IsNullOrWhiteSpace(s) ? "—" : s;
            t.AddRow("Perfil", Or(link != null ? link.Name : ""));
            t.AddRow("Fichero de longitudinal", Or(link != null ? link.LonPath : ""));
            t.AddRow("Fichero de eje", Or(link != null ? link.AxisPath : ""));
            t.AddRow("Superficie", Or(link != null ? link.SurfacePath : ""));
            foreach (var r in ProfileTools.PropertyRows(ProfileTools.Properties(terrain))) t.AddRow(r[0], r[1]);
            t.AddRow("Terrenos incorporados", (link != null ? link.Extras.Count(e => e.Kind == "TERRENO") : 0).ToString(Inv));
            return t;
        }

        internal static void ShowListing(ListingTable t, string title)
        {
            var o = AppSettings.Current.Listing;
            ListingTable draw = null;
            using (var f = new ListingForm(new[] { t }, o, title))
            {
                AcApp.ShowModalDialog(null, f, false);
                if (f.DrawTableRequested) draw = f.SelectedTable;
            }
            if (draw != null) ListingCommands.DrawTable(draw, o);
        }

        [CommandMethod("ITCP", "ITPERPROPIEDADES", CommandFlags.Modal)]
        public void PropertiesCmd()
        {
            try
            {
                var p = PickProfile("Seleccione terreno del perfil longitudinal: ", false);
                if (p == null) return;
                ShowListing(PropertiesTable(p.Link, TerrainOf(CadUtil.Doc.Database, p)), "Propiedades");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Revisar Perfil

        /// <summary>Vuelve a dibujar la base del perfil con los vértices nuevos, en el mismo origen y plano de comparación (P-4). Devuelve el mensaje.</summary>
        internal static string RunRedraw(Database db, string key, ProfileLink link, IList<LonPoint> pts)
        {
            var o = FromXml(link.OptionsXml);
            o.StartPk = pts[0].Pk;
            o.AutoDatum = false;
            o.Datum = link.Frame.Datum;
            var prof = ToProfile(pts, o.StartPk);
            double len = prof[prof.Count - 1].Dist;
            var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(len, 0, 0) });
            var profs = new List<List<ProfilePoint>> { prof };
            var lay = ProfileDrawer.ComputeLayout(profs, o);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileLinkService.EraseHandles(tr, db, link.Base);
                ProfileFrame frame;
                var ids = DrawBase(tr, db, link.Name, al, new List<string> { "Terreno" }, profs, o, new Point3d(link.Frame.OriginX, link.Frame.OriginY, 0), lay, null, out frame);
                link.Base = ids.Select(i => i.Handle.ToString()).ToList();
                link.Frame = frame;
                link.Length = len;
                link.OptionsXml = ToXml(o);
                ProfileLinkService.Update(tr, db, key, link);
                tr.Commit();
            }
            return "Perfil «" + link.Name + "» redibujado con " + pts.Count + " vértices.";
        }

        [CommandMethod("ITCP", "ITPERREVISAR", CommandFlags.Modal)]
        public void ReviewCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var po = new PromptEntityOptions("\nSeleccione terreno del perfil longitudinal (Intro: un fichero .LON): ") { AllowNone = true };
                var r = CadUtil.Ed.GetEntity(po);
                Picked p = null;
                string path;
                List<LonPoint> start;
                LonDocument doc = null;
                if (r.Status == PromptStatus.OK)
                {
                    p = ProfileOf(db, r.ObjectId, true);
                    path = p.Link.LonPath;
                    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    {
                        CadUtil.Msg("El perfil no tiene .LON (está dibujado desde la superficie): se guardará en uno nuevo.");
                        using (var dlg = new SaveFileDialog { Title = "Fichero de Perfil Longitudinal", Filter = "Perfil longitudinal de REF (*.LON)|*.LON", DefaultExt = "LON" })
                            if (dlg.ShowDialog() != DialogResult.OK) return; else path = dlg.FileName;
                        start = TerrainOf(db, p);
                    }
                    else { doc = LonFile.Read(path); LonEdit.SortIfNeeded(doc); start = doc.Points; }
                }
                else if (r.Status == PromptStatus.None)
                {
                    using (var dlg = new OpenFileDialog { Title = "Fichero de Perfil Longitudinal", Filter = "Perfil longitudinal de REF (*.LON)|*.LON|Todos los ficheros|*.*" })
                        if (dlg.ShowDialog() != DialogResult.OK) return; else path = dlg.FileName;
                    doc = LonFile.Read(path); LonEdit.SortIfNeeded(doc); start = doc.Points;
                }
                else return;
                List<LonPoint> pts;
                using (var f = new LonEntryForm(start, Path.GetFileName(path), true))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    pts = f.Result;
                }
                if (pts.Count < 2) { CadUtil.Msg("** El perfil necesita al menos dos vértices; no se guarda."); return; }
                var res = new LonDocument();
                if (doc != null) res.HeaderLines.AddRange(doc.HeaderLines);
                res.Points.AddRange(pts);
                string bak = LonEdit.Save(res, path, true);
                var sb = new StringBuilder("Perfil revisado: " + pts.Count + " vértices en " + path + "." + (bak != null ? " Copia en " + bak + "." : ""));
                if (p != null)
                {
                    p.Link.LonPath = path;
                    sb.Append("\n").Append(RunRedraw(db, p.Key, p.Link, pts));
                }
                CadUtil.Msg(sb.ToString());
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Incorpora Perfil al Dibujo

        internal static string RunIncorpora(Database db, string key, ProfileLink link, ProfileDrawer.ProfileData data, string lonPath, LonIncorporaOptions o)
        {
            var doc = LonFile.Read(lonPath);
            LonEdit.SortIfNeeded(doc);
            var f = link != null ? link.Frame : data.Frame;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = LayerOr(tr, db, o.Layer, (short)Math.Max(1, o.Color));
                var pts = doc.Points.Select(q => { double x, y; f.ToDrawing(q.Pk, q.Elevation, out x, out y); return new Point2d(x, y); }).ToList();
                var pl = CadUtil.AddPolyline(tr, ms, layer, pts);
                if (o.Color > 0) pl.ColorIndex = o.Color;
                int row = -1;
                if (data != null)
                {
                    var d = ProfileDrawer.ReadProfile(tr, data.TerrainId) ?? data;
                    row = ProfileDrawer.AddGuitarRow(tr, db, d, string.IsNullOrWhiteSpace(o.RowName) ? Path.GetFileNameWithoutExtension(lonPath) : o.RowName,
                        doc.Points.Select(q => q.Pk).ToList(), doc.Points.Select(q => q.Elevation.ToString("0.000", Inv)).ToList());
                }
                if (link != null) ProfileLinkService.Register(tr, db, key, link, "TERRENO", Path.GetFileName(lonPath), ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
                return "Incorporado " + Path.GetFileName(lonPath) + ": " + doc.Points.Count + " vértices en " + layer + (row >= 0 ? " y fila «" + o.RowName + "» en la guitarra" : "") + ".";
            }
        }

        [CommandMethod("ITCP", "ITPERINCORPORA", CommandFlags.Modal)]
        public void IncorporaCmd()
        {
            try
            {
                var p = PickProfile("Seleccione terreno del perfil longitudinal: ", false);
                if (p == null) return;
                string lon;
                using (var dlg = new OpenFileDialog { Title = "Perfil longitudinal a incorporar", Filter = "Perfil longitudinal de REF (*.LON)|*.LON|Todos los ficheros|*.*" })
                    if (dlg.ShowDialog() != DialogResult.OK) return; else lon = dlg.FileName;
                var o = Cfg.Incorpora;
                if (!OptionsForm.Edit("Incorpora Perfil al Dibujo", ref o, "Añade otro .LON al perfil dibujado, con su marco, y una fila de cotas a la guitarra (debajo de las que hay).")) return;
                Cfg.Incorpora = o;
                AppSettings.Save();
                CadUtil.Msg(RunIncorpora(CadUtil.Doc.Database, p.Key, p.Link, p.Data, lon, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Proyectar Puntos en Perfil

        internal static string RunProjectPoints(Database db, string key, ProfileLink link, ProfileFrame frame, double pkEnd, PlanAxis axis, IList<PointRecord> points, LonProjectPointsOptions o)
        {
            var po = new ProfilePointsOptions { Number = o.Number, Offset = o.Offset, Elevation = o.Elevation, Code = o.Code };
            var marks = ProfileTools.ProjectPoints(axis, frame, pkEnd, points, po);
            var draw = marks.Where(m => !(o.IgnoreExterior && m.Exterior)).ToList();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = LayerOr(tr, db, o.Layer);
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                bool block = o.Representation == RepresentacionPuntos.Bloques && !string.IsNullOrWhiteSpace(o.Block) && bt.Has(o.Block.Trim());
                double h = o.TextHeight;
                foreach (var m in draw)
                {
                    var at = new Point3d(m.X, m.Y, 0);
                    var txt = new Point3d(m.X + 8 * h / 1.5, m.Y + 28 * h / 1.5, 0);
                    if (block) CadUtil.Add(tr, ms, new BlockReference(at, bt[o.Block.Trim()]) { Layer = layer });
                    CadUtil.AddLine(tr, ms, layer, at, txt);
                    CadUtil.Add(tr, ms, new MText { Contents = m.Text, Location = txt, TextHeight = h, Attachment = AttachmentPoint.BottomLeft, Layer = layer });
                }
                if (link != null) ProfileLinkService.Register(tr, db, key, link, "PROYPUN", "", ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
            }
            return marks.Count + " puntos proyectados; " + draw.Count + " dibujados" + (marks.Count > draw.Count ? " (" + (marks.Count - draw.Count) + " exteriores ignorados)" : "") + ".";
        }

        static List<PointRecord> PointsFrom(OrigenPuntos source, string file)
        {
            var db = CadUtil.Doc.Database;
            if (source == OrigenPuntos.Fichero)
            {
                if (string.IsNullOrWhiteSpace(file) || !File.Exists(file.Trim())) throw new FileNotFoundException("Indique un fichero de puntos que exista.");
                var errs = new List<string>();
                return PointFile.Read(file.Trim(), PointFile.Guess(PointFile.ReadLines(file.Trim(), 200)), errs).Where(q => q.HasZ).ToList();
            }
            ObjectId[] ids = null;
            if (source == OrigenPuntos.Designar) { ids = Prompts.Select("Designe los puntos: "); if (ids == null || ids.Length == 0) return null; }
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var pts = CrossConvertService.ReadPoints(tr, db, ids);
                tr.Commit();
                return pts;
            }
        }

        [CommandMethod("ITCP", "ITPERPROYPUN", CommandFlags.Modal)]
        public void ProjectPointsCmd()
        {
            try
            {
                var p = PickProfile("Seleccione terreno del perfil longitudinal: ", false);
                if (p == null) return;
                var axis = AxisFor(p);
                if (axis == null) return;
                var o = Cfg.ProjectPoints;
                if (!OptionsForm.Edit("Proyectar Puntos sobre Longitudinal", ref o, "Cada punto se proyecta sobre el eje y se marca en el perfil en su PK y su cota, con los datos elegidos.")) return;
                Cfg.ProjectPoints = o;
                AppSettings.Save();
                var pts = PointsFrom(o.Source, o.PointsFile);
                if (pts == null) return;
                if (pts.Count == 0) throw new InvalidOperationException("No hay puntos con cota en el origen elegido.");
                CadUtil.Msg(RunProjectPoints(CadUtil.Doc.Database, p.Key, p.Link, p.Frame, p.PkEnd, axis, pts, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Proyectar Polilínea en Perfil

        internal static string RunProjectPolylines(Database db, string key, ProfileLink link, ProfileFrame frame, double pkEnd, PlanAxis axis,
            IList<Tuple<string, IList<XYZ>>> polylines, LonProjectPolylineOptions o)
        {
            int n = 0, skipped = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                var ms = CadUtil.ModelSpace(tr, db);
                foreach (var pl in polylines)
                {
                    var v = ProfileTools.ProjectPolyline(axis, frame, pkEnd, pl.Item2);
                    skipped += pl.Item2.Count - v.Count;
                    if (v.Count < 2) continue;
                    string layer = LayerOr(tr, db, pl.Item1 + (o.Suffix ?? ""));
                    CadUtil.AddPolyline(tr, ms, layer, v.Select(q => new Point2d(q.X, q.Y)).ToList());
                    n++;
                }
                if (link != null) ProfileLinkService.Register(tr, db, key, link, "PROYPOL", "", ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
            }
            return n + " polilíneas proyectadas en el perfil" + (skipped > 0 ? " (" + skipped + " vértices fuera del eje omitidos)" : "") + ".";
        }

        static List<Tuple<string, IList<XYZ>>> Polylines3d(IEnumerable<ObjectId> ids)
        {
            var db = CadUtil.Doc.Database;
            var res = new List<Tuple<string, IList<XYZ>>>();
            int not3d = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Polyline3d;
                    if (c == null) { not3d++; continue; }
                    res.Add(Tuple.Create(c.Layer, (IList<XYZ>)CadUtil.CurveVertices(c, 0.5)));
                }
                tr.Commit();
            }
            if (not3d > 0) CadUtil.Msg("** " + not3d + " entidades no son polilíneas 3D; se ignoran.");
            return res;
        }

        [CommandMethod("ITCP", "ITPERPROYPOL", CommandFlags.Modal)]
        public void ProjectPolylineCmd()
        {
            try
            {
                var o = Cfg.ProjectPolyline;
                if (!OptionsForm.Edit("Proyectar Polilínea en Perfil", ref o, "Las polilíneas 3D (designadas o de unas capas) se dibujan en el perfil: cada vértice en su PK sobre el eje y su cota.")) return;
                Cfg.ProjectPolyline = o;
                AppSettings.Save();
                var db = CadUtil.Doc.Database;
                List<ObjectId> ids;
                if (o.Mode == SeleccionPolilineas.PorCapas)
                {
                    var layers = new HashSet<string>(LayerListEditor.SplitLayers(o.Layers), StringComparer.OrdinalIgnoreCase);
                    if (layers.Count == 0) throw new FormatException("Indique las capas de las polilíneas.");
                    ids = new List<ObjectId>();
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                        {
                            var e = tr.GetObject(id, OpenMode.ForRead) as Polyline3d;
                            if (e != null && layers.Contains(e.Layer)) ids.Add(id);
                        }
                        tr.Commit();
                    }
                }
                else
                {
                    var sel = Prompts.Select("Designe las polilíneas 3D: ", "POLYLINE");
                    if (sel == null || sel.Length == 0) return;
                    ids = sel.ToList();
                }
                var pls = Polylines3d(ids);
                if (pls.Count == 0) throw new InvalidOperationException("No hay ninguna polilínea 3D.");
                var p = PickProfile("Seleccione terreno del perfil longitudinal: ", false);
                if (p == null) return;
                var axis = AxisFor(p);
                if (axis == null) return;
                CadUtil.Msg(RunProjectPolylines(db, p.Key, p.Link, p.Frame, p.PkEnd, axis, pls, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Proyectar Puntos en Planta

        internal static string RunPlanPoints(Database db, string key, ProfileLink link, ProfileFrame frame, PlanAxis axis, IList<XYZ> picks, LonPlanPointsOptions o, out List<ProfilePlanPoint> rows)
        {
            rows = picks.Select(q => ProfileTools.PlanPoint(axis, frame, q.X, q.Y)).ToList();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                var ms = CadUtil.ModelSpace(tr, db);
                string la = LayerOr(tr, db, o.ProfileLayer), lp = LayerOr(tr, db, o.PlanLayer);
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                bool block = !string.IsNullOrWhiteSpace(o.Block) && bt.Has(o.Block.Trim());
                double s = o.Scale / 1000.0;
                for (int i = 0; i < picks.Count; i++)
                {
                    CadUtil.Add(tr, ms, new Circle(new Point3d(picks[i].X, picks[i].Y, 0), Vector3d.ZAxis, o.Radius) { Layer = la, ColorIndex = 7 });
                    var at = new Point3d(rows[i].X, rows[i].Y, rows[i].Z);
                    if (block) CadUtil.Add(tr, ms, new BlockReference(at, bt[o.Block.Trim()]) { Layer = lp, ScaleFactors = new Scale3d(s) });
                    else CadUtil.Add(tr, ms, new Circle(at, Vector3d.ZAxis, Math.Max(o.Radius, 0.25)) { Layer = lp });
                }
                var created = ProfileLinkService.CreatedSince(tr, db, seed);
                // Al perfil solo se registran los círculos del alzado (lo de planta no es del perfil)
                if (link != null)
                {
                    var onProfile = created.Where(id => ((Entity)tr.GetObject(id, OpenMode.ForRead)).Layer == la).ToList();
                    ProfileLinkService.Register(tr, db, key, link, "PLANTA", "", onProfile);
                }
                tr.Commit();
            }
            return rows.Count + " puntos proyectados en planta.";
        }

        [CommandMethod("ITCP", "ITPERPLANTAPUN", CommandFlags.Modal)]
        public void PlanPointsCmd()
        {
            try
            {
                var p = PickProfile("Seleccione terreno del perfil longitudinal: ", false);
                if (p == null) return;
                var axis = AxisFor(p);
                if (axis == null) return;
                var o = Cfg.PlanPoints;
                if (!OptionsForm.Edit("Insertar bloques en Planta", ref o, "Los puntos que se designen en el perfil se llevan a planta: un círculo en el perfil y un bloque (o un círculo) en X, Y del eje con la cota del punto; al final, el listado.")) return;
                Cfg.PlanPoints = o;
                AppSettings.Save();
                var picks = new List<XYZ>();
                Point3d q;
                while (Prompts.Point("Seleccione puntos a proyectar (Intro para terminar): ", out q))
                {
                    picks.Add(new XYZ(q.X, q.Y, 0));
                    var pp = ProfileTools.PlanPoint(axis, p.Frame, q.X, q.Y);
                    CadUtil.Msg("  PK " + pp.Pk.ToString("0.000", Inv) + "  Z " + pp.Z.ToString("0.000", Inv));
                }
                if (picks.Count == 0) return;
                List<ProfilePlanPoint> rows;
                CadUtil.Msg(RunPlanPoints(CadUtil.Doc.Database, p.Key, p.Link, p.Frame, axis, picks, o, out rows));
                ShowListing(ProfileTools.PlanTable(rows), "Puntos");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Proyectar Longitudinal en Planta

        internal static ObjectId RunToPlan(Database db, PlanAxis axis, IList<LonPoint> pts, LonToPlanOptions o)
        {
            var v = ProfileTools.PlanPolyline(axis, pts);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                var col = new Point3dCollection();
                foreach (var q in v) col.Add(new Point3d(q.X, q.Y, q.Z));
                var pl = new Polyline3d(Poly3dType.SimplePoly, col, false) { Layer = LayerOr(tr, db, o.Layer) };
                var id = CadUtil.Add(tr, ms, pl);
                tr.Commit();
                return id;
            }
        }

        [CommandMethod("ITCP", "ITPERAPLANTA", CommandFlags.Modal)]
        public void ToPlanCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var r = CadUtil.Ed.GetEntity(new PromptEntityOptions("\nSeleccione terreno del perfil longitudinal (Intro: un fichero .LON): ") { AllowNone = true });
                List<LonPoint> pts;
                Picked p = null;
                if (r.Status == PromptStatus.OK) { p = ProfileOf(db, r.ObjectId, false); pts = TerrainOf(db, p); }
                else if (r.Status == PromptStatus.None)
                {
                    using (var dlg = new OpenFileDialog { Title = "Fichero de Perfil Longitudinal", Filter = "Perfil longitudinal de REF (*.LON)|*.LON|Todos los ficheros|*.*" })
                        if (dlg.ShowDialog() != DialogResult.OK) return; else { var d = LonFile.Read(dlg.FileName); LonEdit.SortIfNeeded(d); pts = d.Points; }
                    p = new Picked();
                }
                else return;
                var axis = AxisFor(p);
                if (axis == null) return;
                var o = Cfg.ToPlan;
                if (!OptionsForm.Edit("Proyectar Longitudinal en Planta", ref o, "Una polilínea 3D con un vértice por vértice del perfil, en X, Y del eje en su PK y con su cota.")) return;
                Cfg.ToPlan = o;
                AppSettings.Save();
                RunToPlan(db, axis, pts, o);
                CadUtil.Msg("Polilínea 3D de " + pts.Count + " vértices dibujada en planta.");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Rotular P.K. y Cota

        internal static string RunLabel(Database db, string key, ProfileLink link, ProfileFrame frame, IList<XYZ> picks, LonLabelOptions o)
        {
            var lo = new ProfileLabelOptions { Pk = o.Pk, Elevation = o.Elevation, Prefix = o.Prefix, Decimals = o.Decimals };
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = LayerOr(tr, db, o.Layer);
                var style = CadUtil.EnsureTextStyle(tr, db, "");
                double h = o.TextHeight;
                foreach (var q in picks)
                {
                    var texts = ProfileTools.LabelTexts(frame, q.X, q.Y, lo);
                    for (int i = 0; i < texts.Count; i++)
                    {
                        var pos = o.Vertical ? new Point3d(q.X - i * 1.5 * h, q.Y + 0.5 * h, 0) : new Point3d(q.X + 0.5 * h, q.Y + 0.5 * h - i * 1.5 * h, 0);
                        CadUtil.AddText(tr, db, ms, layer, style, texts[i], pos, h, o.Vertical ? Math.PI / 2 : 0);
                    }
                }
                if (link != null) ProfileLinkService.Register(tr, db, key, link, "ROTULO", "", ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
            }
            return picks.Count + " puntos rotulados.";
        }

        [CommandMethod("ITCP", "ITPERROTULAR", CommandFlags.Modal)]
        public void LabelCmd()
        {
            try
            {
                var o = Cfg.Label;
                if (!OptionsForm.Edit("Rotular Puntos en Perfil", ref o, "Rotula el PK y la cota de los puntos que se designen sobre el perfil (la cota del punto designado, como el programa de referencia).")) return;
                Cfg.Label = o;
                AppSettings.Save();
                var p = PickProfile("Seleccione terreno del perfil longitudinal: ", false);
                if (p == null) return;
                var picks = new List<XYZ>();
                Point3d q;
                while (Prompts.Point("Seleccione puntos a rotular (Intro para terminar): ", out q)) picks.Add(new XYZ(q.X, q.Y, 0));
                if (picks.Count == 0) return;
                CadUtil.Msg(RunLabel(CadUtil.Doc.Database, p.Key, p.Link, p.Frame, picks, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Insertar Bloques

        internal static string RunBlock(Database db, string key, ProfileLink link, ProfileFrame frame, IList<LonPoint> terrain, IList<XYZ> picks, LonBlockOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = LayerOr(tr, db, o.Layer);
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                bool block = !string.IsNullOrWhiteSpace(o.Block) && bt.Has(o.Block.Trim());
                var style = CadUtil.EnsureTextStyle(tr, db, "");
                int n = 0;
                foreach (var q in picks)
                {
                    XYZ textAt;
                    XYZ at;
                    try { at = ProfileTools.BlockAt(frame, terrain, q.X, o.Height, o.TextHeight, out textAt); }
                    catch (ArgumentException) { CadUtil.Msg("** Punto fuera del perfil; se omite."); continue; }
                    var p3 = new Point3d(at.X, at.Y, 0);
                    if (block) CadUtil.Add(tr, ms, new BlockReference(p3, bt[o.Block.Trim()]) { Layer = layer, ScaleFactors = new Scale3d(o.WidthFactor, 1, 1) });
                    else CadUtil.Add(tr, ms, new Circle(p3, Vector3d.ZAxis, Math.Max(0.5, o.TextHeight / 2)) { Layer = layer });
                    if (!string.IsNullOrWhiteSpace(o.Text))
                        CadUtil.AddText(tr, db, ms, layer, style, o.Text, new Point3d(textAt.X, textAt.Y, 0), o.TextHeight, Math.PI / 2, TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
                    n++;
                }
                if (link != null) ProfileLinkService.Register(tr, db, key, link, "BLOQUE", o.Block ?? "", ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
                return n + " bloques insertados" + (block ? "" : " (el bloque no está en el dibujo: círculos)") + ".";
            }
        }

        [CommandMethod("ITCP", "ITPERBLOQUE", CommandFlags.Modal)]
        public void BlockCmd()
        {
            try
            {
                var o = Cfg.Block;
                if (!OptionsForm.Edit("Insertar bloques manualmente", ref o, "Inserta un bloque en el PK designado, a la cota del terreno más la altura, con un texto vertical debajo.")) return;
                Cfg.Block = o;
                AppSettings.Save();
                var p = PickProfile("Seleccione en el dibujo el perfil longitudinal: ", false);
                if (p == null) return;
                var terrain = TerrainOf(CadUtil.Doc.Database, p);
                var picks = new List<XYZ>();
                Point3d q;
                while (Prompts.Point("Punto inserción del bloque (Intro para terminar): ", out q)) picks.Add(new XYZ(q.X, q.Y, 0));
                if (picks.Count == 0) return;
                CadUtil.Msg(RunBlock(CadUtil.Doc.Database, p.Key, p.Link, p.Frame, terrain, picks, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Insertar Textos

        internal static ObjectId RunText(Database db, XYZ a, XYZ b, LonTextOptions o)
        {
            var lines = new[] { o.Line1, o.Line2, o.Line3, o.Line4 }.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (lines.Count == 0) throw new FormatException("Escriba al menos una línea de texto.");
            double w;
            var mid = ProfileTools.TextBetween(a, b, out w);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                var mt = new MText
                {
                    Contents = string.Join("\\P", lines), TextHeight = o.Height, Width = w, Layer = LayerOr(tr, db, o.Layer),
                    TextStyleId = CadUtil.EnsureTextStyle(tr, db, o.Style ?? "")
                };
                switch (o.Justification)
                {
                    case JustificacionTextoPerfil.Izquierda: mt.Attachment = AttachmentPoint.MiddleLeft; mt.Location = new Point3d(Math.Min(a.X, b.X), mid.Y, 0); break;
                    case JustificacionTextoPerfil.Derecha: mt.Attachment = AttachmentPoint.MiddleRight; mt.Location = new Point3d(Math.Max(a.X, b.X), mid.Y, 0); break;
                    default: mt.Attachment = AttachmentPoint.MiddleCenter; mt.Location = new Point3d(mid.X, mid.Y, 0); break;
                }
                var id = CadUtil.Add(tr, ms, mt);
                tr.Commit();
                return id;
            }
        }

        [CommandMethod("ITCP", "ITPERTEXTO", CommandFlags.Modal)]
        public void TextCmd()
        {
            try
            {
                var o = Cfg.Text;
                if (!OptionsForm.Edit("Insertar textos manualmente", ref o, "Hasta cuatro líneas de texto entre dos puntos, con la anchura entre ellos.")) return;
                Cfg.Text = o;
                AppSettings.Save();
                Point3d a, b;
                if (!Prompts.Point("Primer punto: ", out a)) return;
                if (!Prompts.Point("Segundo punto: ", out b, a)) return;
                var db = CadUtil.Doc.Database;
                var id = RunText(db, new XYZ(a.X, a.Y, 0), new XYZ(b.X, b.Y, 0), o);
                // Si el primer punto cae en un perfil vinculado, el texto se registra con él
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var kv in ProfileLinkService.LoadAll(tr, db))
                    {
                        var f = kv.Value.Frame; double pk, z; f.FromDrawing(a.X, a.Y, out pk, out z);
                        if (pk >= f.Pk0 && pk <= kv.Value.PkEnd && z >= f.Datum) { ProfileLinkService.Register(tr, db, kv.Key, kv.Value, "TEXTO", "", new[] { id }); break; }
                    }
                    tr.Commit();
                }
                CadUtil.Msg("Texto insertado.");
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
