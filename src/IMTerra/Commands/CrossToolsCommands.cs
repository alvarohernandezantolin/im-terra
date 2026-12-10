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
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.CrossToolsCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Transversales ▸ lo que faltaba del menú (spec 063b): <i>Añadir Perfiles al Dibujo</i> (<c>ITTRAANADIR</c>), <i>Propiedades</i>
    /// (<c>ITTRAPROPIEDADES</c>), <i>Proyectar Puntos en Planta</i> (<c>ITTRAPLANTAPUN</c>), <i>Dibujar Cortes</i> (<c>ITTRACORTES</c>) y
    /// <i>Convertir Cortes</i> (<c>ITTRACONVCORTES</c>). Trabajan sobre las matrices dibujadas con <c>ITTRADIBUJAR</c> (su vínculo, 034b).
    /// </summary>
    public class CrossToolsCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        /// <summary>Tipo de datos extendidos de un corte dibujado: PK, índice del eje y números de los puntos separados por «;».</summary>
        public const string CutKind = "CORTE";
        static CrossSettings Cfg { get { return AppSettings.Current.Transversales; } }
        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException || ex is RoadFormatException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static void ShowListing(ListingTable t, string title)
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

        // ------------------------------------------------------------------ Añadir Perfiles al Dibujo

        /// <summary>Rutina de la orden y de la sonda: dibuja los perfiles del .TRA sobre la matriz y los añade a su vínculo.</summary>
        internal static string RunAdd(Database db, string key, CrossLink link, string traPath, CrossAddOptions o, out int drawn)
        {
            var doc = TraFile.Read(traPath);
            var warn = new List<string>();
            var lines = CrossAddPlan.Build(link.ToDrawn(), doc, 0.001, warn);
            drawn = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, o.Layer, (short)Math.Max(1, Math.Min(255, o.Color)));
                var lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                bool hasLt = !string.IsNullOrWhiteSpace(o.Linetype) && lt.Has(o.Linetype.Trim());
                if (!hasLt && !string.IsNullOrWhiteSpace(o.Linetype)) warn.Add("El tipo de línea «" + o.Linetype + "» no está cargado en el dibujo; se usa el de la capa.");
                var ms = CadUtil.ModelSpace(tr, db);
                foreach (var l in lines)
                {
                    var pl = CadUtil.AddPolyline(tr, ms, o.Layer, l.Points.Select(p => new Point2d(p.X, p.Y)).ToList());
                    pl.ColorIndex = Math.Max(1, Math.Min(255, o.Color));
                    if (hasLt) pl.Linetype = o.Linetype.Trim();
                    var prof = link.Profiles.FirstOrDefault(p => p.Number == l.Number);
                    if (prof != null) prof.Handles.Add(pl.Handle.ToString());
                    drawn++;
                }
                CrossDrawService.UpdateLink(tr, db, key, link);
                tr.Commit();
            }
            var sb = new StringBuilder("Perfiles añadidos a «" + link.Title + "» desde " + Path.GetFileName(traPath) + ": " + drawn + " de " + doc.Profiles.Count + ".");
            foreach (var w in warn) sb.Append("\n  · ").Append(w);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITTRAANADIR", CommandFlags.Modal)]
        public void AddCmd()
        {
            try
            {
                string key; int n;
                var link = CrossDrawCommands.PickProfileLink(out key, out n);
                if (link == null) return;
                string tra;
                using (var dlg = new OpenFileDialog { Title = "Fichero de Transversales", Filter = "Perfil transversal de REF (*.TRA;*.TRE)|*.TRA;*.TRE|Todos los ficheros|*.*" })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    tra = dlg.FileName;
                }
                var o = Cfg.Add;
                if (!OptionsForm.Edit("Adicionar perfiles transversales", ref o, "Dibuja los perfiles de otro .TRA sobre la matriz designada, uno por perfil con el mismo PK, con su marco y sus escalas.")) return;
                Cfg.Add = o;
                int drawn;
                CadUtil.Msg(RunAdd(CadUtil.Doc.Database, key, link, tra, o, out drawn));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Propiedades

        /// <summary>La tabla «Propiedades» de una matriz: lo del vínculo y lo del .TRA (si existe).</summary>
        internal static ListingTable PropertiesTable(CrossLink link)
        {
            var t = new ListingTable("Propiedades");
            t.Columns.Add(new ListingColumn("Dato")); t.Columns.Add(new ListingColumn("Valor"));
            t.AddRow("Título", link.Title);
            t.AddRow("Perfiles dibujados", link.Profiles.Count.ToString(Inv));
            if (!string.IsNullOrWhiteSpace(link.TraPath) && File.Exists(link.TraPath))
            {
                var p = CrossProperties.Of(TraFile.Read(link.TraPath));
                foreach (var r in p.Rows()) t.AddRow(r[0], r[1]);
            }
            else
            {
                t.AddRow("Fichero de Transversal", (link.TraPath ?? "") + " (no se encuentra)");
                t.AddRow("Fichero de Eje", link.AxisPath ?? "");
                if (link.Profiles.Count > 0) { t.AddRow("P.K. inicial", F(link.Profiles.Min(x => x.Pk))); t.AddRow("P.K. final", F(link.Profiles.Max(x => x.Pk))); }
            }
            return t;
        }

        [CommandMethod("ITCP", "ITTRAPROPIEDADES", CommandFlags.Modal)]
        public void PropertiesCmd()
        {
            try
            {
                string key; int n;
                var link = CrossDrawCommands.PickProfileLink(out key, out n);
                if (link == null) return;
                ShowListing(PropertiesTable(link), "Propiedades");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Proyectar Puntos en Planta

        /// <summary>Dibuja en alzado y en planta los puntos proyectados (rutina de la orden y de la sonda).</summary>
        internal static void DrawPlanPoints(Database db, IList<CrossPlanPoint> pts, CrossPlanPointsOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, o.ProfileLayer, 7);
                CadUtil.EnsureLayer(tr, db, o.PlanLayer, 7);
                var ms = CadUtil.ModelSpace(tr, db);
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                bool block = !string.IsNullOrWhiteSpace(o.Block) && bt.Has(o.Block.Trim());
                foreach (var p in pts)
                {
                    CadUtil.Add(tr, ms, new Circle(new Point3d(p.DrawX, p.DrawY, 0), Vector3d.ZAxis, o.Radius) { Layer = o.ProfileLayer, ColorIndex = 7 });
                    if (block) CadUtil.Add(tr, ms, new BlockReference(new Point3d(p.X, p.Y, p.Z), bt[o.Block.Trim()]) { Layer = o.PlanLayer });
                    else CadUtil.Add(tr, ms, new Circle(new Point3d(p.X, p.Y, p.Z), Vector3d.ZAxis, Math.Max(o.Radius, 0.25)) { Layer = o.PlanLayer });
                }
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITTRAPLANTAPUN", CommandFlags.Modal)]
        public void PlanPointsCmd()
        {
            try
            {
                var o = Cfg.PlanPoints;
                if (!OptionsForm.Edit("Proyectar Puntos en Planta", ref o, "Lleva a planta los puntos que se designen sobre los perfiles dibujados: un círculo en el perfil y, en planta, un bloque (o un círculo) en X, Y del eje con la cota del punto; al final, el listado de puntos.")) return;
                Cfg.PlanPoints = o;
                AppSettings.Save();
                var db = CadUtil.Doc.Database;
                var all = new List<CrossPlanPoint>();
                PlanAxis axis = null;
                while (true)
                {
                    string key; int number;
                    CrossLink link;
                    try { link = CrossDrawCommands.PickProfileLink(out key, out number); }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); continue; }
                    if (link == null) break;
                    if (axis == null) axis = CrossDrawCommands.AxisOf(link);
                    var prof = link.ToDrawn().FirstOrDefault(p => p.Number == number);
                    if (prof == null) { CadUtil.Msg("** No se encuentra ese perfil en la matriz."); continue; }
                    var here = new List<CrossPlanPoint>();
                    Point3d q;
                    while (Prompts.Point("Seleccione puntos a proyectar (Intro para terminar el perfil): ", out q))
                    {
                        var pp = CrossProjectPlan.Point(axis, prof, q.X, q.Y);
                        here.Add(pp);
                        CadUtil.Msg("  PK " + F(pp.Pk) + "  RET " + pp.Offset.ToString("0.000", Inv) + "  Z " + pp.Z.ToString("0.000", Inv));
                    }
                    DrawPlanPoints(db, here, o);
                    all.AddRange(here);
                }
                if (all.Count == 0) return;
                CadUtil.Msg(all.Count + " puntos proyectados en planta.");
                ShowListing(CrossProjectPlan.ToTable(all), "Listado de Puntos");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Dibujar Cortes

        sealed class TopoPoint { public string Name; public XYZ P; }

        static List<TopoPoint> DrawingPoints(Database db)
        {
            var res = new List<TopoPoint>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead);
                    var br = e as BlockReference;
                    if (br != null && PointService.IsPoint(tr, br)) { var r = PointService.Read(tr, br); res.Add(new TopoPoint { Name = r.Name ?? "", P = new XYZ(r.X, r.Y, r.Z) }); }
                    else { var dp = e as DBPoint; if (dp != null) res.Add(new TopoPoint { Name = "", P = new XYZ(dp.Position.X, dp.Position.Y, dp.Position.Z) }); }
                }
                tr.Commit();
            }
            return res;
        }

        /// <summary>Dibuja un corte como polilínea 3D con sus datos (rutina de la orden y de la sonda).</summary>
        internal static ObjectId DrawCut(Database db, CrossCut cut, string layer)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, 7);
                CadUtil.EnsureRegApp(tr, db);
                var ms = CadUtil.ModelSpace(tr, db);
                var pts = new Point3dCollection();
                foreach (var v in cut.Vertices) pts.Add(new Point3d(v.X, v.Y, v.Z));
                var pl = new Polyline3d(Poly3dType.SimplePoly, pts, false) { Layer = layer };
                var id = CadUtil.Add(tr, ms, pl);
                CadUtil.SetXData(pl, CutKind, new TypedValue((int)DxfCode.ExtendedDataReal, cut.Pk), new TypedValue((int)DxfCode.ExtendedDataInteger32, cut.AxisIndex),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, string.Join(";", cut.Names ?? new List<string>())));
                tr.Commit();
                return id;
            }
        }

        /// <summary>Corte guardado en una polilínea 3D dibujada con ITTRACORTES; null si no lo es.</summary>
        internal static CrossCut ReadCut(Transaction tr, ObjectId id)
        {
            var pl = tr.GetObject(id, OpenMode.ForRead) as Polyline3d;
            if (pl == null || CadUtil.XKind(pl) != CutKind) return null;
            var x = CadUtil.GetXData(pl);
            if (x == null || x.Length < 5) return null;
            var c = new CrossCut { Pk = Convert.ToDouble(x[2].Value, Inv), AxisIndex = Convert.ToInt32(x[3].Value, Inv) };
            c.Names = ((x[4].Value as string) ?? "").Split(';').ToList();
            foreach (ObjectId vid in pl)
            {
                var v = (PolylineVertex3d)tr.GetObject(vid, OpenMode.ForRead);
                c.Vertices.Add(new XYZ(v.Position.X, v.Position.Y, v.Position.Z));
            }
            return c;
        }

        [CommandMethod("ITCP", "ITTRACORTES", CommandFlags.Modal)]
        public void CutsCmd()
        {
            try
            {
                var o = Cfg.Cuts;
                if (!OptionsForm.Edit("Dibujar Cortes", ref o, "Dibuja perfiles uniendo a mano puntos topográficos de izquierda a derecha; en cada corte se marca la posición del eje y se da el PK. Después, Convertir Cortes los pasa a .TRA.")) return;
                Cfg.Cuts = o;
                AppSettings.Save();
                var db = CadUtil.Doc.Database;
                var topo = DrawingPoints(db);
                if (topo.Count == 0) throw new InvalidOperationException("No hay puntos en el dibujo (puntos de IM-Terra o POINT).");
                double pk = o.StartPk;
                int made = 0;
                while (true)
                {
                    var cut = new CrossCut { Pk = pk };
                    Point3d q;
                    while (Prompts.Point(cut.Vertices.Count == 0 ? "Primer punto (PK " + F(pk) + "; Intro para terminar): " : "Otro punto (Intro para cerrar el corte): ", out q))
                    {
                        var best = topo.OrderBy(t => (t.P.X - q.X) * (t.P.X - q.X) + (t.P.Y - q.Y) * (t.P.Y - q.Y)).First();
                        double d = Math.Sqrt((best.P.X - q.X) * (best.P.X - q.X) + (best.P.Y - q.Y) * (best.P.Y - q.Y));
                        if (d > o.SnapRadius) { CadUtil.Msg("** No hay ningún punto a menos de " + F(o.SnapRadius) + " m."); continue; }
                        if (cut.Vertices.Any(v => v.X == best.P.X && v.Y == best.P.Y)) { CadUtil.Msg("** Ese punto ya está en el corte."); continue; }
                        cut.Vertices.Add(best.P); cut.Names.Add(best.Name);
                        CadUtil.Msg("  punto " + (best.Name.Length > 0 ? best.Name : "(sin número)") + " (" + cut.Vertices.Count + ")");
                    }
                    if (cut.Vertices.Count == 0) break;
                    if (cut.Vertices.Count < 2) { CadUtil.Msg("** Un corte necesita al menos dos puntos; se descarta."); continue; }
                    if (!Prompts.Point("Posición de eje: ", out q)) break;
                    cut.AxisIndex = Enumerable.Range(0, cut.Vertices.Count).OrderBy(i => (cut.Vertices[i].X - q.X) * (cut.Vertices[i].X - q.X) + (cut.Vertices[i].Y - q.Y) * (cut.Vertices[i].Y - q.Y)).First();
                    DrawCut(db, cut, o.Layer);
                    made++;
                    CadUtil.Msg("Corte del PK " + F(pk) + ": " + cut.Vertices.Count + " puntos, eje en el " + (cut.AxisIndex + 1) + "º.");
                    double next;
                    if (!Prompts.Double("P.K. del siguiente corte <" + F(pk + o.Interval) + ">: ", pk + o.Interval, out next)) break;
                    pk = next;
                }
                CadUtil.Msg(made + " cortes dibujados. Con ITTRACONVCORTES se pasan a .TRA.");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Convertir Cortes

        /// <summary>Rutina de la orden y de la sonda: los cortes designados a un .TRA (con el eje para comprobar el sentido, si se da).</summary>
        internal static string RunConvertCuts(Database db, IEnumerable<ObjectId> ids, PlanAxis axis, string traPath)
        {
            var cuts = new List<CrossCut>();
            int other = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids) { var c = ReadCut(tr, id); if (c == null) other++; else cuts.Add(c); }
                tr.Commit();
            }
            if (cuts.Count == 0) throw new InvalidOperationException("No se ha designado ningún corte dibujado con ITTRACORTES.");
            var warn = new List<string>();
            Func<double, double> az = null;
            if (axis != null) az = pk => AxisQuery.PointAt(axis, pk).Azimuth;
            var sections = CrossCuts.ToSections(cuts, az, warn);
            if (sections.Count == 0) throw new InvalidOperationException("Ningún corte se puede convertir:\n  · " + string.Join("\n  · ", warn));
            File.WriteAllText(traPath, CrossCuts.ToTraText(sections), Encoding.ASCII);
            var sb = new StringBuilder(sections.Count + " perfiles generados. Generados desde el PK " + sections[0].Pk.ToString("0.000", Inv) + " al PK " + sections[sections.Count - 1].Pk.ToString("0.000", Inv) + " en " + traPath + ".");
            if (other > 0) sb.Append("\n  · ").Append(other).Append(" entidades designadas no son cortes.");
            foreach (var w in warn) sb.Append("\n  · ").Append(w);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITTRACONVCORTES", CommandFlags.Modal)]
        public void ConvertCutsCmd()
        {
            try
            {
                var ids = Prompts.Select("Designe los cortes: ", "POLYLINE");
                if (ids == null || ids.Length == 0) return;
                PlanAxis axis = null;
                string k = Prompts.Keyword("Eje para comprobar el sentido de los cortes: ", "Ninguno", "Ninguno", "Eje");
                if (k == null) return;
                if (k == "Eje") { string p; axis = CrossCommands.PickAxis(out p); }
                string tra;
                using (var dlg = new SaveFileDialog { Title = "Fichero de Perfiles Transversales", Filter = "Perfil transversal de REF (*.TRA)|*.TRA", DefaultExt = "TRA" })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    tra = dlg.FileName;
                }
                CadUtil.Msg(RunConvertCuts(CadUtil.Doc.Database, ids, axis, tra));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
