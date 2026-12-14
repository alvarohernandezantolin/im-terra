using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CrossDrawCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Dibujo de transversales (spec 034b): dibujar un <c>.TRA</c> en una matriz de perfiles con guitarra, dibujar los cortes en planta, proyectar
    /// polilíneas 3D y puntos sobre los perfiles, rotular distancia y cota, y buscar y borrar matrices. El cálculo está en <c>IMTerra.Core</c>
    /// (<c>CrossDraw</c>) y aquí se piden los datos y se escribe en el dibujo, un comando = una transacción.
    /// </summary>
    public class CrossDrawCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static CrossSettings Cfg { get { return AppSettings.Current.Transversales; } }

        static string Require(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return path.Trim();
        }

        static string Warn(List<string> w) { return w.Count == 0 ? "" : "\n** " + string.Join("\n** ", w.Distinct().Take(8)) + (w.Distinct().Count() > 8 ? "\n** …" : ""); }

        // ------------------------------------------------------------------ Dibujar

        /// <summary>Esquina superior izquierda de la vista actual (origen «Automático»).</summary>
        internal static XYZ ViewTopLeftPublic() { return ViewTopLeft(); }

        static XYZ ViewTopLeft()
        {
            try
            {
                var v = CadUtil.Ed.GetCurrentView();
                return new XYZ(v.CenterPoint.X - v.Width / 2, v.CenterPoint.Y + v.Height / 2, 0);
            }
            catch { return new XYZ(0, 0, 0); }
        }

        /// <summary>Dibuja la matriz de perfiles de un .TRA (spec 034b, RF-1 a RF-6, RF-11, RF-12).</summary>
        internal static string RunDraw(CrossDrawCadOptions o, XYZ origin)
        {
            string tra = Path.GetFullPath(Require(o.TraFile, "fichero .TRA o .TRE"));
            var doc = CrossFiles.Read(tra);
            if (doc.Profiles.Count == 0) throw new InvalidOperationException("El fichero no tiene perfiles.");
            var core = string.IsNullOrWhiteSpace(o.LoadStyle) ? o.ToCore() : CrossStyleFile.Read(Path.GetFullPath(o.LoadStyle.Trim()));
            if (!string.IsNullOrWhiteSpace(o.LoadStyle)) { core.PkStart = o.PkStart; core.PkEnd = o.PkEnd; core.Title = o.Title; core.ShowSkew = o.ShowSkew; }
            // Un .TRE se dibuja con la disposición de esviados de el programa de referencia (spec 037a, RF-7; §48.2)
            core.SkewLayout = CrossFiles.IsSkewFile(tra);
            if (!core.SkewLayout) core.ShowSkew = false;
            // Capas de firme del segmento (spec 032b2, RF-6): las líneas se calculan con la sección y la rasante del segmento
            if (o.DrawLayers)
            {
                string folder;
                var seg = SegmentCommands.LoadSegment(Require(o.SegmentFile, "segmento (.ITSEG) con las capas de firme"), out folder);
                var data = SegmentFiles.Load(seg, folder);
                if (data.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
                if (data.Grade == null) throw new InvalidOperationException("El segmento no tiene rasante.");
                if (data.Section == null || !data.Section.Left.Concat(data.Section.Right).Any(v => v.Layers.Count > 0)) throw new InvalidOperationException(PavementSegment.NoLayers);
                core.LayerLines = pk => PavementSegment.LayerLinesAt(data, pk);
            }
            if (!string.IsNullOrWhiteSpace(o.SaveStyle)) CrossStyleFile.Write(Path.GetFullPath(o.SaveStyle.Trim()), core);
            string title = !string.IsNullOrWhiteSpace(core.Title) ? core.Title.Trim() : Path.GetFileNameWithoutExtension(tra);
            string axisPath = !string.IsNullOrWhiteSpace(o.AxisFile) ? Path.GetFullPath(o.AxisFile.Trim()) : (doc.EjePath ?? "");
            var layout = CrossLayout.Build(doc, core, origin);
            if (layout.Cells.Count == 0) throw new InvalidOperationException("No hay perfiles en el rango de P.K. indicado.");
            var plan = CrossDrawer.Build(doc, core, origin, title);
            var link = CrossLink.From(title, tra, axisPath, layout, core, origin);
            List<string> warnings;
            var db = CadUtil.Doc.Database;
            string key;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var pks = layout.Cells.ToDictionary(c => c.Number, c => c.Profile.Pk);
                var handles = CrossDrawService.Write(tr, db, plan, title, pks, out warnings, core.TextStyle);
                foreach (var p in link.Profiles) { List<string> hs; if (handles.TryGetValue(p.Number, out hs)) p.Handles.AddRange(hs); }
                List<string> gen; if (handles.TryGetValue(0, out gen)) link.General.AddRange(gen);
                key = CrossDrawService.SaveLink(tr, db, link);
                tr.Commit();
            }
            return layout.Cells.Count + " perfiles de «" + title + "» en una matriz de " + layout.Rows + " × " + layout.Columns + " (celda " + CrossDrawer.F(layout.CellLength, 0) + " × " + CrossDrawer.F(layout.CellHeight, 0) + "), " + plan.Count + " entidades." + Warn(warnings);
        }

        [CommandMethod("ITCP", "ITTRADIBUJAR", CommandFlags.Modal)]
        public void DrawCmd()
        {
            try
            {
                var o = Cfg.Draw;
                if (!OptionsForm.Edit("Dibujar transversales", ref o, "Dibuja los perfiles de un .TRA en una matriz (por columnas, de arriba abajo) con título, P.K., cota del eje, terreno, eje y guitarra de distancias, cotas y códigos, como el programa de referencia. Las capas llevan el prefijo elegido. La matriz queda vinculada al .TRA para buscarla, borrarla y proyectar sobre ella.")) return;
                Cfg.Draw = o;
                XYZ origin;
                Point3d pt;
                if (Prompts.Point("Origen (esquina superior izquierda) o Intro para la esquina de la vista: ", out pt)) origin = new XYZ(pt.X, pt.Y, 0);
                else origin = ViewTopLeft();
                CadUtil.Msg(RunDraw(o, origin));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Planta

        internal static string RunPlan(CrossPlanCadOptions o, PlanAxis axis)
        {
            string tra = Path.GetFullPath(Require(o.TraFile, "fichero .TRA"));
            var doc = TraFile.Read(tra);
            var plan = CrossPlanDraw.Build(doc, axis, o.ToCore());
            List<string> warnings;
            var db = CadUtil.Doc.Database;
            int erased = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (o.ClearLayer && !string.IsNullOrWhiteSpace(o.Layer)) erased = CadUtil.EraseOnLayer(tr, db, CadUtil.CleanSymbolName(o.Layer));
                CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out warnings);
                tr.Commit();
            }
            return doc.Profiles.Count + " cortes dibujados en planta (" + plan.OfKind(DrawKind.Line).Count() + " tramos, " + plan.OfKind(DrawKind.Text).Count() + " textos) en la capa " + o.Layer + (erased > 0 ? "; se borraron antes " + erased + " entidades" : "") + "." + Warn(warnings);
        }

        [CommandMethod("ITCP", "ITTRAPLANTA", CommandFlags.Modal)]
        public void PlanCmd()
        {
            try
            {
                var o = Cfg.Plan;
                if (!OptionsForm.Edit("Dibujar cortes en planta", ref o, "Dibuja sobre el eje, en planta, los cortes de un .TRA: una línea por tramo del perfil, con el número, el P.K. y la pendiente de cada tramo si se piden.")) return;
                Cfg.Plan = o;
                PlanAxis axis; string p = "";
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { axis = CrossCommands.PickAxis(out p); if (axis == null) return; }
                else axis = CrossCommands.LoadAxisFile(o.AxisFile);
                CadUtil.Msg(RunPlan(o, axis));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Elegir una matriz y su eje

        /// <summary>Designa la línea de eje de un perfil dibujado y devuelve su matriz.</summary>
        internal static CrossLink PickProfileLink(out string key, out int number)
        {
            key = null; number = 0;
            var ids = Prompts.Select("Designe el eje de un perfil dibujado: ", "LINE");
            if (ids == null || ids.Length == 0) return null;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var link = CrossDrawService.LinkOfProfile(tr, db, ids[0], out key, out number);
                tr.Commit();
                if (link == null) throw new InvalidOperationException("La línea designada no es el eje de un perfil dibujado con ITTRADIBUJAR.");
                return link;
            }
        }

        internal static PlanAxis AxisOf(CrossLink link)
        {
            if (!string.IsNullOrWhiteSpace(link.AxisPath) && File.Exists(link.AxisPath)) return CrossCommands.LoadAxisFile(link.AxisPath);
            string p; var axis = CrossCommands.PickAxis(out p);
            if (axis == null) throw new InvalidOperationException("Se necesita el eje de la matriz.");
            return axis;
        }

        // ------------------------------------------------------------------ Proyectar polilíneas

        internal static string RunProjectPolylines(CrossProjPolOptions o, CrossLink link, PlanAxis axis, IList<IList<XYZ>> polylines, string polylineLayer)
        {
            var hits = CrossProject.Polylines(axis, link.ToDrawn(), polylines);
            if (hits.Count == 0) return "Ninguna polilínea cruza los perfiles de la matriz.";
            string layer = string.IsNullOrWhiteSpace(o.Layer) ? polylineLayer : o.Layer.Trim();
            var po = new ProjectPointsOptions { Layer = layer, Block = o.Block ?? "", TextHeight = o.TextHeight, Label = o.LabelElevation, ShowNumber = false, ShowOffset = false, ShowElevation = true };
            var plan = CrossProject.PointMarks(hits, po);
            List<string> warnings;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out warnings);
                tr.Commit();
            }
            return hits.Count + " cruces proyectados en " + hits.Select(h => h.Profile).Distinct().Count() + " perfiles (capa " + layer + ")." + Warn(warnings);
        }

        [CommandMethod("ITCP", "ITTRAPROYPOL", CommandFlags.Modal)]
        public void ProjectPolylinesCmd()
        {
            try
            {
                var o = Cfg.ProjPol;
                if (!OptionsForm.Edit("Proyectar polilíneas en los perfiles", ref o, "Marca en cada perfil de una matriz dibujada el cruce de las polilíneas 3D designadas (distancia al eje y cota de la polilínea): una marca con su cota o un bloque de alzado.")) return;
                Cfg.ProjPol = o;
                string key; int n;
                var link = PickProfileLink(out key, out n);
                if (link == null) return;
                var axis = AxisOf(link);
                var ids = Prompts.Select("Designe las polilíneas 3D: ", "LWPOLYLINE,POLYLINE");
                if (ids == null || ids.Length == 0) return;
                var polys = new List<IList<XYZ>>(); string layer = "0";
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in ids) { var c = tr.GetObject(id, OpenMode.ForRead) as Curve; if (c != null) { polys.Add(CadUtil.CurveVertices(c, 0.5)); layer = ((Entity)c).Layer; } }
                    tr.Commit();
                }
                CadUtil.Msg(RunProjectPolylines(o, link, axis, polys, layer));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Proyectar puntos

        internal static string RunProjectPoints(CrossProjPunOptions o, CrossLink link, PlanAxis axis, IList<ProjectablePoint> points)
        {
            var po = new ProjectPointsOptions
            {
                PkTolerance = o.PkTolerance, MaxDistance = o.MaxDistance, Label = o.Label, ShowNumber = o.ShowNumber, ShowOffset = o.ShowOffset, ShowElevation = o.ShowElevation,
                ShowCode = o.ShowCode, TextHeight = o.TextHeight, Layer = string.IsNullOrWhiteSpace(o.Layer) ? "PERTRAN-PUNTOS" : o.Layer.Trim(),
                Block = o.Representation == RepresentacionPuntosTra.Bloques ? (o.Block ?? "") : ""
            };
            List<string> warn;
            var hits = CrossProject.Points(axis, link.ToDrawn(), points, po, out warn);
            List<string> w2 = new List<string>();
            if (hits.Count > 0)
            {
                var plan = CrossProject.PointMarks(hits, po);
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out w2);
                    tr.Commit();
                }
            }
            return hits.Count + " puntos proyectados de " + points.Count + "." + Warn(warn.Concat(w2).ToList());
        }

        [CommandMethod("ITCP", "ITTRAPROYPUN", CommandFlags.Modal)]
        public void ProjectPointsCmd()
        {
            try
            {
                var o = Cfg.ProjPun;
                if (!OptionsForm.Edit("Proyectar puntos en los perfiles", ref o, "Proyecta al eje los puntos designados, calcula su P.K. y los dibuja en el perfil que tenga ese P.K. (dentro de la tolerancia) y esté a menos de la distancia máxima del eje; con rótulos opcionales. Avisa de los puntos que no proyectan.")) return;
                Cfg.ProjPun = o;
                string key; int n;
                var link = PickProfileLink(out key, out n);
                if (link == null) return;
                var axis = AxisOf(link);
                var ids = Prompts.Select("Designe los puntos (puntos de IM-Terra, POINT o bloques con cota): ", "POINT,INSERT");
                if (ids == null || ids.Length == 0) return;
                var pts = new List<ProjectablePoint>();
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in ids)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead);
                        var br = e as BlockReference;
                        if (br != null && PointService.IsPoint(tr, br))
                        {
                            var r = PointService.Read(tr, br);
                            pts.Add(new ProjectablePoint { Number = r.Name ?? "", X = r.X, Y = r.Y, Z = r.Z, HasZ = r.HasZ, Code = r.Code ?? "" });
                        }
                        else if (br != null) pts.Add(new ProjectablePoint { Number = br.Name, X = br.Position.X, Y = br.Position.Y, Z = br.Position.Z });
                        else { var dp = e as DBPoint; if (dp != null) pts.Add(new ProjectablePoint { X = dp.Position.X, Y = dp.Position.Y, Z = dp.Position.Z }); }
                    }
                    tr.Commit();
                }
                CadUtil.Msg(RunProjectPoints(o, link, axis, pts));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Rotular distancia y cota

        internal static string RunAnnotate(CrossAnnotateCadOptions o, CrossLink link, XYZ pick)
        {
            var drawn = link.ToDrawn();
            DrawnProfile best = null; double bd = double.MaxValue;
            foreach (var p in drawn)
            {
                double half = link.CellLength / 2;
                if (Math.Abs(pick.X - p.AxisX) > half + 0.001) continue;
                double dy = Math.Abs(pick.Y - p.AxisY);
                if (dy < bd) { bd = dy; best = p; }
            }
            if (best == null) throw new InvalidOperationException("El punto no está sobre ningún perfil de la matriz.");
            var ao = new AnnotateOptions { Vertical = o.Vertical, Distance = o.Distance, Elevation = o.Elevation, DistancePrefix = o.DistancePrefix ?? "", ElevationPrefix = o.ElevationPrefix ?? "", TextHeight = o.TextHeight, Decimals = o.Decimals };
            var plan = CrossProject.Annotate(best, pick, ao);
            List<string> warnings;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out warnings);
                tr.Commit();
            }
            return "Perfil P.K. " + CrossDrawer.F(best.Pk, 3) + ": distancia " + CrossDrawer.F(best.OffsetOf(pick.X), o.Decimals) + ", cota " + CrossDrawer.F(best.ZOf(pick.Y), o.Decimals) + ".";
        }

        [CommandMethod("ITCP", "ITTRAROTULAR", CommandFlags.Modal)]
        public void AnnotateCmd()
        {
            try
            {
                var o = Cfg.Annotate;
                if (!OptionsForm.Edit("Rotular distancia y cota en un perfil", ref o, "Escribe junto a cada punto designado de un perfil dibujado su distancia al eje y su cota (con prefijos, altura y decimales a elegir).")) return;
                Cfg.Annotate = o;
                string key; int n;
                var link = PickProfileLink(out key, out n);
                if (link == null) return;
                Point3d pt;
                while (Prompts.Point("Designe un punto del perfil (Intro para terminar): ", out pt))
                    CadUtil.Msg(RunAnnotate(o, link, new XYZ(pt.X, pt.Y, 0)));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Buscar y borrar

        internal static string RunFind(CrossFindOptions o, out List<CrossLink> found)
        {
            var db = CadUtil.Doc.Database;
            Point3d mn = Point3d.Origin, mx = Point3d.Origin; bool zoom = false;
            string text;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                found = CrossLink.Find(CrossDrawService.LoadLinks(tr, db).Values, o.Title);
                if (found.Count == 0) { tr.Commit(); return "No hay ninguna matriz de perfiles" + (string.IsNullOrWhiteSpace(o.Title) ? "" : " con el título «" + o.Title + "»") + " en el dibujo."; }
                var lines = found.Select(l => "«" + l.Title + "»: " + l.Profiles.Count + " perfiles (P.K. " + CrossDrawer.F(l.Profiles.Min(p => p.Pk), 3) + " a " + CrossDrawer.F(l.Profiles.Max(p => p.Pk), 3) + "), " + Path.GetFileName(l.TraPath));
                text = found.Count + " matriz(ces):\n  · " + string.Join("\n  · ", lines);
                if (o.Zoom) zoom = CrossDrawService.Extents(tr, db, found[0].Profiles.SelectMany(p => p.Handles), out mn, out mx);
                tr.Commit();
            }
            if (zoom) { try { Prompts.ZoomTo(mn, mx); } catch { } }
            return text;
        }

        [CommandMethod("ITCP", "ITTRABUSCAR", CommandFlags.Modal)]
        public void FindCmd()
        {
            try
            {
                var o = Cfg.Find;
                if (!OptionsForm.Edit("Buscar perfiles dibujados", ref o, "Lista las matrices de perfiles dibujadas con ITTRADIBUJAR (título, P.K. y fichero) y encuadra la primera. Se buscan por su título, no por su posición.")) return;
                Cfg.Find = o;
                List<CrossLink> f;
                CadUtil.Msg(RunFind(o, out f));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunDelete(CrossDeleteOptions o)
        {
            var pks = new List<double>();
            foreach (string s in (o.Pks ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double v;
                if (!double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v)) throw new FormatException("P.K. no válido: «" + s + "».");
                pks.Add(v);
            }
            var db = CadUtil.Doc.Database;
            int erased = 0, perfiles = 0, matrices = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var links = CrossDrawService.LoadLinks(tr, db);
                foreach (var kv in links.Where(k => string.IsNullOrWhiteSpace(o.Title) ? false : string.Equals(k.Value.Title, o.Title.Trim(), StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    var link = kv.Value;
                    int before = link.Profiles.Count;
                    var handles = link.Remove(pks, 0.001);
                    perfiles += before - link.Profiles.Count;
                    erased += CrossDrawService.EraseHandles(tr, db, handles);
                    if (link.Profiles.Count == 0)
                    {
                        erased += CrossDrawService.EraseHandles(tr, db, link.General);
                        CrossDrawService.DeleteLink(tr, db, kv.Key);
                        matrices++;
                    }
                    else CrossDrawService.UpdateLink(tr, db, kv.Key, link);
                }
                tr.Commit();
            }
            if (string.IsNullOrWhiteSpace(o.Title)) throw new FormatException("Indique el título de la matriz (ITTRABUSCAR los lista).");
            if (perfiles == 0 && matrices == 0) return "No se ha borrado nada: no hay una matriz con ese título y esos P.K.";
            return perfiles + " perfiles borrados (" + erased + " entidades)" + (matrices > 0 ? "; la matriz quedó vacía y se quitó." : ".");
        }

        [CommandMethod("ITCP", "ITTRABORRAR", CommandFlags.Modal)]
        public void DeleteCmd()
        {
            try
            {
                var o = Cfg.Delete;
                if (!OptionsForm.Edit("Borrar perfiles dibujados", ref o, "Borra los perfiles dibujados de una matriz (por su título y, si se indican, por sus P.K.) con todas sus entidades; si no queda ninguno, se quita también el vínculo. Un solo U lo deshace.")) return;
                Cfg.Delete = o;
                CadUtil.Msg(RunDelete(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
