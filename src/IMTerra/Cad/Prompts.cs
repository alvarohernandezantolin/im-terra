using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>Solicitudes en línea de comandos.</summary>
    public static class Prompts
    {
        public const string CurveTypes = "LWPOLYLINE,POLYLINE,LINE,ARC,SPLINE,CIRCLE,ELLIPSE";

        static Editor Ed => CadUtil.Ed;

        /// <summary>Pregunta con palabras clave. Devuelve la elegida, el valor por defecto con Intro, o null si se cancela.</summary>
        public static string Keyword(string msg, string def, params string[] keys)
        {
            var o = new PromptKeywordOptions("\n" + msg) { AllowNone = true };
            foreach (var k in keys) o.Keywords.Add(k);
            if (def != null) o.Keywords.Default = def;
            var r = Ed.GetKeywords(o);
            if (r.Status == PromptStatus.None) return def;
            return r.Status == PromptStatus.OK ? (string.IsNullOrEmpty(r.StringResult) ? def : r.StringResult) : null;
        }

        public static bool YesNo(string msg, bool def)
        {
            var k = Keyword(msg, def ? "Si" : "No", "Si", "No");
            if (k == null) return false;
            return k == "Si";
        }

        public static ObjectId[] Select(string msg, string types = null, bool allowEmpty = false)
        {
            var o = new PromptSelectionOptions { MessageForAdding = "\n" + msg };
            var res = types != null
                ? Ed.GetSelection(o, new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, types) }))
                : Ed.GetSelection(o);
            if (res.Status == PromptStatus.OK) return res.Value.GetObjectIds();
            return null;
        }

        /// <summary>
        /// Selección que además devuelve, para cada objeto designado con un clic, el punto donde se pinchó (en
        /// universales). Los designados con ventana o captura no tienen punto.
        /// </summary>
        public static ObjectId[] Select(string msg, string types, out Dictionary<ObjectId, Point3d> picks)
        {
            picks = new Dictionary<ObjectId, Point3d>();
            var o = new PromptSelectionOptions { MessageForAdding = "\n" + msg };
            var res = types != null
                ? Ed.GetSelection(o, new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, types) }))
                : Ed.GetSelection(o);
            if (res.Status != PromptStatus.OK) return null;
            foreach (SelectedObject so in res.Value)
                if (so is PickPointSelectedObject pp) picks[so.ObjectId] = pp.PickPoint.PointOnLine;
            return res.Value.GetObjectIds();
        }

        /// <summary>Selección donde Intro significa "todos". Devuelve null si se cancela y un array vacío si Intro.</summary>
        public static ObjectId[] SelectOrAll(string msg, string types = null)
        {
            var o = new PromptSelectionOptions { MessageForAdding = "\n" + msg };
            var res = types != null
                ? Ed.GetSelection(o, new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, types) }))
                : Ed.GetSelection(o);
            if (res.Status == PromptStatus.OK) return res.Value.GetObjectIds();
            if (res.Status == PromptStatus.Cancel) return null;
            return new ObjectId[0];
        }

        public static bool Point(string msg, out Point3d wcs, Point3d? basePoint = null)
        {
            var o = new PromptPointOptions("\n" + msg) { AllowNone = true };
            if (basePoint.HasValue)
            {
                o.UseBasePoint = true;
                o.BasePoint = basePoint.Value.TransformBy(Ed.CurrentUserCoordinateSystem.Inverse());
            }
            var r = Ed.GetPoint(o);
            wcs = r.Status == PromptStatus.OK ? r.Value.TransformBy(Ed.CurrentUserCoordinateSystem) : Point3d.Origin;
            return r.Status == PromptStatus.OK;
        }

        /// <summary>
        /// Pide un número. El mensaje ya incluye el valor por defecto entre &lt;&gt; (con los decimales adecuados);
        /// Intro devuelve <paramref name="def"/>.
        /// </summary>
        public static bool Double(string msg, double def, out double v)
        {
            var o = new PromptDoubleOptions("\n" + msg) { AllowNone = true };
            var r = Ed.GetDouble(o);
            v = r.Status == PromptStatus.OK ? r.Value : def;
            return r.Status == PromptStatus.OK || r.Status == PromptStatus.None;
        }

        /// <summary>Pide un número sin valor por defecto: Intro devuelve falso (omitir).</summary>
        public static bool DoubleOrSkip(string msg, out double v)
        {
            var o = new PromptDoubleOptions("\n" + msg) { AllowNone = true };
            var r = Ed.GetDouble(o);
            v = r.Status == PromptStatus.OK ? r.Value : double.NaN;
            return r.Status == PromptStatus.OK;
        }

        /// <summary>Zoom a una ventana (lo ejecuta AutoCAD al terminar el comando actual).</summary>
        public static void ZoomWindow(Point3d a, Point3d b, double margin = 0.05)
        {
            double dx = Math.Abs(b.X - a.X) * margin + 1e-3, dy = Math.Abs(b.Y - a.Y) * margin + 1e-3;
            string f(double x) => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            string cmd = string.Format("_.ZOOM _W {0},{1} {2},{3} ",
                f(Math.Min(a.X, b.X) - dx), f(Math.Min(a.Y, b.Y) - dy), f(Math.Max(a.X, b.X) + dx), f(Math.Max(a.Y, b.Y) + dy));
            CadUtil.Doc.SendStringToExecute(cmd, true, false, false);
        }

        /// <summary>Encuadra la vista actual en el rectángulo (en universales), sin pasar por el comando ZOOM.</summary>
        public static void ZoomTo(Point3d a, Point3d b, double margin = 0.05)
        {
            try
            {
                using (var view = Ed.GetCurrentView())
                {
                    var wcs2dcs = (Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) *
                                   Matrix3d.Displacement(view.Target - Point3d.Origin) *
                                   Matrix3d.PlaneToWorld(view.ViewDirection)).Inverse();
                    var ext = new Extents3d();
                    foreach (var p in new[] { a, b, new Point3d(a.X, b.Y, 0), new Point3d(b.X, a.Y, 0) }) ext.AddPoint(new Point3d(p.X, p.Y, 0).TransformBy(wcs2dcs));
                    double w = ext.MaxPoint.X - ext.MinPoint.X, h = ext.MaxPoint.Y - ext.MinPoint.Y;
                    view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                    view.Width = Math.Max(w, 1e-3) * (1 + 2 * margin);
                    view.Height = Math.Max(h, 1e-3) * (1 + 2 * margin);
                    Ed.SetCurrentView(view);
                }
            }
            catch { ZoomWindow(a, b, margin); }
        }

        /// <summary>
        /// Lleva la vista a un punto (en universales) con esa altura, conservando la relación de aspecto de la vista actual y sin pasar por el comando ZOOM
        /// (spec 051, «Siguiente error»). Devuelve falso si el CAD no deja cambiar la vista.
        /// </summary>
        public static bool ZoomCenter(double x, double y, double height, double z = 0)
        {
            try
            {
                using (var view = Ed.GetCurrentView())
                {
                    // el punto pasa a ser el destino de la vista y su centro, el origen de pantalla: vale con cualquier dirección de vista
                    double aspect = view.Height > 1e-12 ? view.Width / view.Height : 1;
                    view.Target = new Point3d(x, y, z);
                    view.CenterPoint = new Point2d(0, 0);
                    view.Height = height;
                    view.Width = height * aspect;
                    Ed.SetCurrentView(view);
                }
                return true;
            }
            catch (System.Exception ex) { ZoomError = ex.GetType().Name + ": " + ex.Message; return false; }
        }

        /// <summary>Último error de <see cref="ZoomCenter"/> (para las sondas).</summary>
        public static string ZoomError;

        public static string String(string msg, string def)
        {
            var o = new PromptStringOptions("\n" + msg + (string.IsNullOrEmpty(def) ? "" : " <" + def + ">") + ": ") { AllowSpaces = true };
            var r = Ed.GetString(o);
            if (r.Status != PromptStatus.OK) return null;
            return string.IsNullOrEmpty(r.StringResult) ? def : r.StringResult;
        }

        /// <summary>Superficie actual o aviso si no hay.</summary>
        public static ISurface CurrentSurface(Database db, bool warn = true)
        {
            var s = SurfaceManager.Get(db);
            if (s == null && warn) CadUtil.Msg("No hay superficie actual. Use ITSUPACT (superficie/malla de fichero) o ITSUPCREAR.");
            return s;
        }

        public static void Exception(Exception ex)
        {
            CadUtil.Msg("Error: " + ex.Message);
#if DEBUG
            CadUtil.Msg(ex.ToString());
#endif
        }

        /// <summary>
        /// Zona para situar cotas: polilínea cerrada existente, polígono marcando el perímetro con clics,
        /// lazo a mano alzada o ventana. Mientras se marca se ve el contorno (también al hacer zoom).
        /// </summary>
        public static List<XYZ> PickZone(Editor ed, Database db)
        {
            var peo = new PromptEntityOptions("\nDesigne la polilínea cerrada que delimita la zona o [Poligono/Lazo/Ventana] <Poligono>: ")
            {
                AllowNone = true,
                AppendKeywordsToMessage = false
            };
            peo.Keywords.Add("Poligono");
            peo.Keywords.Add("Lazo");
            peo.Keywords.Add("Ventana");
            peo.SetRejectMessage("\nDebe ser una polilínea, círculo o curva cerrada.");
            peo.AddAllowedClass(typeof(Curve), false);
            var r = ed.GetEntity(peo);
            if (r.Status == PromptStatus.OK)
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var c = (Curve)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                    if (!c.Closed) CadUtil.Msg("Aviso: la curva no está cerrada; se cierra entre sus extremos.");
                    var pts = CadUtil.CurveVertices(c, 1.0);
                    tr.Commit();
                    return pts.Count >= 3 ? pts : null;
                }
            }
            if (r.Status == PromptStatus.Keyword && r.StringResult == "Lazo") return PickLasso(ed);
            if (r.Status == PromptStatus.Keyword && r.StringResult == "Ventana") return PickWindow(ed);
            if (r.Status == PromptStatus.None || r.Status == PromptStatus.Keyword) return PickPolygon(ed);
            return null;
        }

        static List<XYZ> PickWindow(Editor ed)
        {
            if (!Prompts.Point("Primera esquina: ", out var a)) return null;
            var cr = ed.GetCorner("\nEsquina opuesta: ", a.TransformBy(ed.CurrentUserCoordinateSystem.Inverse()));
            if (cr.Status != PromptStatus.OK) return null;
            var b = cr.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            return new List<XYZ>
            {
                new XYZ(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), 0), new XYZ(Math.Max(a.X, b.X), Math.Min(a.Y, b.Y), 0),
                new XYZ(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), 0), new XYZ(Math.Min(a.X, b.X), Math.Max(a.Y, b.Y), 0)
            };
        }

        /// <summary>Polígono marcado con clics en el perímetro; Intro lo cierra. Se ve cerrado hasta el cursor.</summary>
        static List<XYZ> PickPolygon(Editor ed)
        {
            var pts = new List<XYZ>();
            using (var tg = new TempGraphics())
            {
                Autodesk.AutoCAD.DatabaseServices.Polyline preview = null;
                void Show(XYZ? cursor)
                {
                    var v = new List<XYZ>(pts);
                    if (cursor.HasValue) v.Add(cursor.Value);
                    if (v.Count < 2) return;
                    if (preview == null) preview = tg.AddPolyline(v, 3, v.Count >= 3);
                    else tg.Update(preview, v, v.Count >= 3);
                }
                PointMonitorEventHandler mon = (s, e) =>
                {
                    try { if (pts.Count > 0) Show(new XYZ(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y, 0)); }
                    catch { /* vista previa: se ignora */ }
                };
                ed.PointMonitor += mon;
                try
                {
                    while (true)
                    {
                        var ppo = new PromptPointOptions(pts.Count == 0
                            ? "\nPrimer punto del perímetro de la zona: "
                            : pts.Count < 3 ? "\nSiguiente punto del perímetro o [Deshacer]: "
                            : "\nSiguiente punto del perímetro o [Deshacer] (Intro para cerrar la zona): ")
                        { AllowNone = pts.Count >= 3, AppendKeywordsToMessage = false };
                        if (pts.Count > 0)
                        {
                            ppo.Keywords.Add("Deshacer");
                            ppo.UseBasePoint = true;
                            ppo.BasePoint = CadUtil.P(pts[pts.Count - 1]).TransformBy(ed.CurrentUserCoordinateSystem.Inverse());
                        }
                        var r = ed.GetPoint(ppo);
                        if (r.Status == PromptStatus.Keyword) { if (pts.Count > 0) pts.RemoveAt(pts.Count - 1); Show(null); continue; }
                        if (r.Status == PromptStatus.None) break;
                        if (r.Status != PromptStatus.OK) return null;
                        var p = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                        pts.Add(new XYZ(p.X, p.Y, 0));
                        Show(null);
                    }
                }
                finally { ed.PointMonitor -= mon; }
            }
            return pts.Count >= 3 ? pts : null;
        }

        /// <summary>Lazo a mano alzada: clic para empezar, se recorre el contorno con el ratón y clic para cerrarlo.</summary>
        static List<XYZ> PickLasso(Editor ed)
        {
            if (!Prompts.Point("Punto inicial del lazo: ", out var first)) return null;
            var pts = new List<XYZ> { new XYZ(first.X, first.Y, 0) };
            double step;
            try { step = Convert.ToDouble(Autodesk.AutoCAD.ApplicationServices.Core.Application.GetSystemVariable("VIEWSIZE")) / 150; }
            catch { step = 1; }
            using (var tg = new TempGraphics())
            {
                Autodesk.AutoCAD.DatabaseServices.Polyline preview = null;
                PointMonitorEventHandler mon = (s, e) =>
                {
                    try
                    {
                        var c = e.Context.ComputedPoint;
                        var last = pts[pts.Count - 1];
                        if ((c.X - last.X) * (c.X - last.X) + (c.Y - last.Y) * (c.Y - last.Y) < step * step) return;
                        pts.Add(new XYZ(c.X, c.Y, 0));
                        if (preview == null) preview = tg.AddPolyline(pts, 3, pts.Count >= 3);
                        else tg.Update(preview, pts, true);
                    }
                    catch { /* vista previa: se ignora */ }
                };
                ed.PointMonitor += mon;
                try
                {
                    var r = ed.GetPoint(new PromptPointOptions("\nRecorra con el ratón el contorno de la zona y haga clic para cerrar el lazo: "));
                    if (r.Status != PromptStatus.OK) return null;
                    var p = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    pts.Add(new XYZ(p.X, p.Y, 0));
                }
                finally { ed.PointMonitor -= mon; }
            }
            var simple = RasterOps.Simplify(pts, step / 4);
            if (simple.Count < 3) { CadUtil.Msg("El lazo es demasiado pequeño."); return null; }
            return simple;
        }

    }
}
