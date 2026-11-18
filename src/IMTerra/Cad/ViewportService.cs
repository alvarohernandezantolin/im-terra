using System;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace IMTerra.Cad
{
    /// <summary>
    /// Ventanas gráficas de la presentación actual: localización con un clic en su interior (sin designar, como
    /// AUTOESC/RETICULA: ignora polilíneas de marco superpuestas y SELECTIONCYCLING), escala y giro de la vista.
    /// </summary>
    public static class ViewportService
    {
        public static bool InLayout => Convert.ToInt32(AcApp.GetSystemVariable("TILEMODE")) == 0;

        /// <summary>Espacio modelo flotante (se está trabajando dentro de una ventana de la presentación).</summary>
        public static bool InFloatingModel => InLayout && Convert.ToInt32(AcApp.GetSystemVariable("CVPORT")) > 1;

        /// <summary>Bloque de la presentación actual (o del espacio modelo en la pestaña Modelo).</summary>
        public static BlockTableRecord CurrentSpace(Transaction tr, Database db, OpenMode mode = OpenMode.ForRead)
        {
            var lm = LayoutManager.Current;
            var lay = (Layout)tr.GetObject(lm.GetLayoutId(lm.CurrentLayout), OpenMode.ForRead);
            return (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, mode);
        }

        public static string CurrentLayoutName => LayoutManager.Current.CurrentLayout;

        /// <summary>
        /// Ventana de la presentación actual que contiene el punto (en papel), con 0,1 de holgura para valer un clic
        /// sobre el borde. Se descarta la ventana de papel; si hay varias, la de menor área. Recortadas: su rectángulo.
        /// </summary>
        public static ObjectId FindAt(Transaction tr, Database db, Point3d p)
        {
            var space = CurrentSpace(tr, db);
            var lay = (Layout)tr.GetObject(space.LayoutId, OpenMode.ForRead);
            var vps = lay.GetViewports();
            ObjectId paper = vps != null && vps.Count > 0 ? vps[0] : ObjectId.Null;
            var rx = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Viewport));
            ObjectId best = ObjectId.Null;
            double bestA = double.MaxValue;
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(rx) || id == paper) continue;
                var vp = (Viewport)tr.GetObject(id, OpenMode.ForRead);
                if (vp.Number == 1) continue;
                var c = vp.CenterPoint;
                if (Math.Abs(p.X - c.X) <= vp.Width / 2 + 0.1 && Math.Abs(p.Y - c.Y) <= vp.Height / 2 + 0.1)
                {
                    double a = vp.Width * vp.Height;
                    if (a < bestA) { bestA = a; best = id; }
                }
            }
            return best;
        }

        public sealed class PickResult
        {
            public ObjectId Viewport = ObjectId.Null;
            /// <summary>Texto tecleado (si se permitió) o palabra clave elegida.</summary>
            public string Text;
            public bool Cancelled;
            /// <summary>Se pulsó Intro sin dar nada (Cancelled también es true).</summary>
            public bool Enter;
        }

        /// <summary>
        /// Pide un clic dentro de una ventana (con OSMODE a 0 mientras tanto, para que la referencia a objetos no desvíe
        /// el punto). Con <paramref name="allowText"/> el mismo prompt admite teclear un valor; las palabras clave se
        /// devuelven en Text. Si se está dentro de una ventana (modelo flotante) el clic es de esa ventana.
        /// </summary>
        public static PickResult Pick(Database db, string msg, bool allowText, params string[] keywords)
        {
            var ed = CadUtil.Ed;
            var res = new PickResult();
            object osm = AcApp.GetSystemVariable("OSMODE");
            try
            {
                AcApp.SetSystemVariable("OSMODE", 0);
                while (true)
                {
                    var o = new PromptPointOptions("\n" + msg) { AllowNone = true, AllowArbitraryInput = allowText };
                    foreach (var k in keywords) o.Keywords.Add(k);
                    if (keywords.Length > 0) o.AppendKeywordsToMessage = true;
                    var r = ed.GetPoint(o);
                    if (r.Status == PromptStatus.Keyword) { res.Text = r.StringResult; return res; }
                    if (r.Status != PromptStatus.OK) { res.Cancelled = true; res.Enter = r.Status == PromptStatus.None; return res; }
                    if (!InLayout) { CadUtil.Msg("** En la pestaña Modelo no hay ventanas gráficas." + (allowText ? " Teclee la escala." : "")); continue; }
                    if (InFloatingModel) { res.Viewport = ed.CurrentViewportObjectId; return res; }
                    var p = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        res.Viewport = FindAt(tr, db, p);
                        tr.Commit();
                    }
                    if (!res.Viewport.IsNull) return res;
                    CadUtil.Msg("** Ese punto no cae dentro de ninguna ventana gráfica. Repita" + (allowText ? ", o teclee la escala." : "."));
                }
            }
            finally
            {
                try { AcApp.SetSystemVariable("OSMODE", osm); } catch { }
            }
        }

        /// <summary>Escala 1:N de la ventana (N = altura de vista en modelo / altura en papel × factor), redondeada.</summary>
        public static long Scale(Viewport vp, double factor) => GridView.ScaleDenominator(vp.ViewHeight, vp.Height, factor);

        /// <summary>Matriz de coordenadas de la vista (DCS) a universales (WCS) de una ventana.</summary>
        public static Matrix3d DcsToWcs(Viewport vp) =>
            Matrix3d.Rotation(-vp.TwistAngle, vp.ViewDirection, vp.ViewTarget) *
            Matrix3d.Displacement(vp.ViewTarget - Point3d.Origin) *
            Matrix3d.PlaneToWorld(vp.ViewDirection);

        /// <summary>Punto de papel de la ventana pasado a coordenadas de modelo (WCS).</summary>
        public static XYZ PaperToModel(Viewport vp, double px, double py)
        {
            double sc = vp.Height / vp.ViewHeight;
            var c = vp.CenterPoint;
            var dcs = new Point3d(vp.ViewCenter.X + (px - c.X) / sc, vp.ViewCenter.Y + (py - c.Y) / sc, 0);
            var w = dcs.TransformBy(DcsToWcs(vp));
            return new XYZ(w.X, w.Y, w.Z);
        }

        /// <summary>
        /// Vista de la ventana para la retícula: giro y centro del modelo deducidos de tres esquinas reales del marco
        /// pasadas a modelo (no de la variable de giro, cuyo signo dio problemas en RETICULA.lsp).
        /// </summary>
        public static GridView View(Viewport vp)
        {
            var c = vp.CenterPoint;
            double x1 = c.X - vp.Width / 2, x2 = c.X + vp.Width / 2, y1 = c.Y - vp.Height / 2, y2 = c.Y + vp.Height / 2;
            GridView.FromCorners(PaperToModel(vp, x1, y1), PaperToModel(vp, x2, y1), PaperToModel(vp, x1, y2), out double th, out double mcx, out double mcy);
            return new GridView(c.X, c.Y, vp.Width, vp.Height, mcx, mcy, vp.ViewHeight, th);
        }

        /// <summary>true si la ventana mira en planta (dirección de vista = Z); con vistas 3D la retícula no vale.</summary>
        public static bool IsPlan(Viewport vp)
        {
            var d = vp.ViewDirection.GetNormal();
            return Math.Abs(d.X) < 1e-6 && Math.Abs(d.Y) < 1e-6 && d.Z > 0;
        }
    }
}
