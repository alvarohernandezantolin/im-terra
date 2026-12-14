using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace IMTerra.Cad
{
    /// <summary>Una polilínea que se puede editar vértice a vértice, con sus arcos y anchos intactos.</summary>
    public sealed class EditablePolyline
    {
        public ObjectId Id;
        /// <summary>Vértices reales en universales (los arcos no se discretizan).</summary>
        public CurveLine Line;
        /// <summary>Longitud en planta de cada tramo, arcos incluidos; null en las 3D, donde basta la cuerda.</summary>
        public double[] Lengths;
    }

    /// <summary>
    /// Servicios CAD de la edición de curvado (spec 049). A diferencia de <see cref="CurveService"/> (022b), no discretiza los arcos al leer: solo
    /// pasa a recto el tramo que se toca, y la polilínea se cambia en su sitio (misma entidad, con su capa, color, anchos y datos extendidos).
    /// </summary>
    public static class ContourEditService
    {
        const double ArcStep = 0.5;

        // ------------------------------------------------------------------ capas

        static LayerTableRecord LayerOf(Transaction tr, Entity e) { return (LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead); }

        public static bool IsLocked(Transaction tr, Entity e) { return LayerOf(tr, e).IsLocked; }

        public static bool IsVisible(Transaction tr, Entity e)
        {
            var layer = LayerOf(tr, e);
            return e.Visible && !layer.IsOff && !layer.IsFrozen;
        }

        // ------------------------------------------------------------------ detectar errores

        /// <summary>
        /// Las curvas visibles del espacio modelo (polilíneas, líneas y splines, de cualquier capa) cuya extensión toca la de la línea de comprobación,
        /// como trazados en universales.
        /// </summary>
        public static void CurvesNear(Transaction tr, Database db, Point3d a, Point3d b, List<ObjectId> ids, List<CurveLine> lines)
        {
            double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (!(c is Polyline || c is Polyline2d || c is Polyline3d || c is Line || c is Spline)) continue;
                if (!IsVisible(tr, c)) continue;
                try
                {
                    var box = c.GeometricExtents;
                    if (box.MaxPoint.X < x0 - 1e-6 || box.MinPoint.X > x1 + 1e-6 || box.MaxPoint.Y < y0 - 1e-6 || box.MinPoint.Y > y1 + 1e-6) continue;
                    var pts = CadUtil.CurveVertices(c, ArcStep);
                    if (pts.Count < 2) continue;
                    ids.Add(id);
                    lines.Add(new CurveLine(pts, false, c.Layer));
                }
                catch (Autodesk.AutoCAD.Runtime.Exception) { }   // curvas degeneradas: no cortan nada
            }
        }

        /// <summary>Pone el color propio de la entidad en rojo (como el programa de referencia; no toca la capa). Falso si está en una capa bloqueada.</summary>
        public static bool MarkRed(Transaction tr, ObjectId id)
        {
            var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
            if (IsLocked(tr, e)) return false;
            e.UpgradeOpen();
            e.ColorIndex = 1;
            return true;
        }

        // ------------------------------------------------------------------ leer

        /// <summary>Lee una polilínea para editarla; lanza <see cref="InvalidOperationException"/> con el motivo si no se puede.</summary>
        public static EditablePolyline ReadEditable(Transaction tr, ObjectId id)
        {
            var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
            if (!(c is Polyline || c is Polyline2d || c is Polyline3d)) throw new InvalidOperationException("Debe designar una polilínea.");
            if (IsLocked(tr, c)) throw new InvalidOperationException("La polilínea está en una capa bloqueada.");
            if ((c is Polyline2d p2 && p2.PolyType != Poly2dType.SimplePoly) || (c is Polyline3d p3 && p3.PolyType != Poly3dType.SimplePoly))
                throw new InvalidOperationException("La polilínea está ajustada (curva o spline de PEDIT) y sus vértices no son los que se ven: quite el ajuste antes de editarla.");
            var pts = RealVertices(tr, c);
            if (pts.Count < 2) throw new InvalidOperationException("La polilínea necesita al menos dos vértices.");
            var res = new EditablePolyline { Id = id, Line = new CurveLine(pts, c.Closed, c.Layer) };
            if (!(c is Polyline3d))
            {
                int segments = CurveVertexEdit.SegmentCount(res.Line);
                res.Lengths = new double[segments];
                for (int i = 0; i < segments; i++)
                    res.Lengths[i] = c.GetDistanceAtParameter(i + 1) - c.GetDistanceAtParameter(i);
            }
            return res;
        }

        /// <summary>Los vértices de una polilínea o línea en universales, sin discretizar los arcos.</summary>
        public static List<XYZ> RealVertices(Transaction tr, Curve c)
        {
            var res = new List<XYZ>();
            if (c is Polyline pl)
                for (int i = 0; i < pl.NumberOfVertices; i++) res.Add(ToXyz(pl.GetPoint3dAt(i)));
            else if (c is Line ln) { res.Add(ToXyz(ln.StartPoint)); res.Add(ToXyz(ln.EndPoint)); }
            else if (c is Polyline2d || c is Polyline3d)
            {
                int n = (int)Math.Round(c.EndParam) + (c.Closed ? 0 : 1);
                for (int i = 0; i < n; i++) res.Add(ToXyz(c.GetPointAtParameter(i)));
            }
            else throw new InvalidOperationException("Debe designar una polilínea.");
            return res;
        }

        static XYZ ToXyz(Point3d p) { return new XYZ(p.X, p.Y, p.Z); }

        // ------------------------------------------------------------------ escribir

        /// <summary>Cambia los vértices de la polilínea en su sitio.</summary>
        public static void Apply(Transaction tr, ObjectId id, VertexEdit edit)
        {
            var c = (Curve)tr.GetObject(id, OpenMode.ForWrite);
            if (c is Polyline pl) ApplyLight(pl, edit);
            else if (c is Polyline3d p3) Apply3d(tr, p3, edit);
            else if (c is Polyline2d p2) Apply2d(tr, p2, edit);
        }

        static void ApplyLight(Polyline pl, VertexEdit edit)
        {
            int old = pl.NumberOfVertices;
            // ancho único de la polilínea (si lo tiene) para los vértices nuevos
            double width = pl.GetStartWidthAt(0);
            for (int i = 0; i < old; i++)
                if (Math.Abs(pl.GetStartWidthAt(i) - width) > 1e-12 || Math.Abs(pl.GetEndWidthAt(i) - width) > 1e-12) { width = 0; break; }
            var toPlane = Matrix3d.WorldToPlane(pl.Normal);
            var points = new List<Point2d>();
            var bulges = new List<double>();
            var starts = new List<double>();
            var ends = new List<double>();
            foreach (var item in edit.Items)
            {
                if (item.Source >= 0)
                {
                    points.Add(pl.GetPoint2dAt(item.Source));
                    bulges.Add(item.Bulge ?? (item.Straight ? 0 : pl.GetBulgeAt(item.Source)));
                    starts.Add(pl.GetStartWidthAt(item.Source));
                    ends.Add(pl.GetEndWidthAt(item.Source));
                }
                else
                {
                    var q = new Point3d(item.Point.X, item.Point.Y, item.Point.Z).TransformBy(toPlane);
                    points.Add(new Point2d(q.X, q.Y));
                    bulges.Add(item.Bulge ?? 0); starts.Add(width); ends.Add(width);
                }
            }
            // BricsCAD no admite quitar todos los vértices (eDegenerateGeometry): primero se añaden los nuevos y después se quitan los antiguos
            for (int i = 0; i < points.Count; i++) pl.AddVertexAt(old + i, points[i], bulges[i], starts[i], ends[i]);
            for (int i = old - 1; i >= 0; i--) pl.RemoveVertexAt(i);
        }

        static List<ObjectId> VertexIds(System.Collections.IEnumerable polyline)
        {
            var res = new List<ObjectId>();
            foreach (object v in polyline)
            {
                var id = v is ObjectId o ? o : ((DBObject)v).ObjectId;
                if (!id.IsErased) res.Add(id); // AutoCAD también devuelve los vértices ya borrados en esta transacción
            }
            return res;
        }

        static void Apply3d(Transaction tr, Polyline3d pl, VertexEdit edit)
        {
            var old = VertexIds(pl);
            foreach (var item in edit.Items)
            {
                var v = new PolylineVertex3d(new Point3d(item.Point.X, item.Point.Y, item.Point.Z));
                pl.AppendVertex(v);
                tr.AddNewlyCreatedDBObject(v, true);
            }
            foreach (var id in old) tr.GetObject(id, OpenMode.ForWrite).Erase();
        }

        static void Apply2d(Transaction tr, Polyline2d pl, VertexEdit edit)
        {
            var old = VertexIds(pl);
            var olds = old.Select(id => (Vertex2d)tr.GetObject(id, OpenMode.ForRead)).ToList();
            var toPlane = Matrix3d.WorldToPlane(pl.Normal);
            double elevation = pl.Elevation;
            foreach (var item in edit.Items)
            {
                Vertex2d v;
                if (item.Source >= 0)
                {
                    var s = olds[item.Source];
                    v = new Vertex2d(s.Position, item.Bulge ?? (item.Straight ? 0 : s.Bulge), s.StartWidth, s.EndWidth, s.Tangent);
                }
                else
                {
                    var q = new Point3d(item.Point.X, item.Point.Y, item.Point.Z).TransformBy(toPlane);
                    v = new Vertex2d(new Point3d(q.X, q.Y, elevation), item.Bulge ?? 0, pl.DefaultStartWidth, pl.DefaultEndWidth, 0);
                }
                pl.AppendVertex(v);
                tr.AddNewlyCreatedDBObject(v, true);
            }
            foreach (var id in old) tr.GetObject(id, OpenMode.ForWrite).Erase();
        }

        // ------------------------------------------------------------------ puntos y tramos

        /// <summary>Distancia en planta que el CAD da por «sobre» una entidad: la caja de designación, en unidades del dibujo (mínimo 1 mm).</summary>
        public static double PickDistance()
        {
            try
            {
                double box = Convert.ToDouble(AcApp.GetSystemVariable("PICKBOX"));
                double height = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"));
                var screen = (Point2d)AcApp.GetSystemVariable("SCREENSIZE");
                if (screen.Y > 0) return Math.Max(0.001, box * height / screen.Y);
            }
            catch (System.Exception) { }
            return 0.001;
        }

        /// <summary>Grueso del resaltado de un tramo, para que se vea sea cual sea el zoom: una fracción de la altura de la vista (0 si no se sabe).</summary>
        public static double HighlightWidth()
        {
            try { return Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE")) * 0.005; }
            catch (System.Exception) { return 0; }
        }

        /// <summary>El punto de la polilínea más cercano en planta (con sus arcos).</summary>
        static Point3d ClosestInPlan(Curve c, Point3d p)
        {
            return c.GetClosestPointTo(new Point3d(p.X, p.Y, c.StartPoint.Z), Vector3d.ZAxis, false);
        }

        public static double PlanDistance(Transaction tr, ObjectId id, Point3d p)
        {
            var q = ClosestInPlan((Curve)tr.GetObject(id, OpenMode.ForRead), p);
            return Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
        }

        /// <summary>El tramo (arco o recta) donde cae el punto.</summary>
        public static int SegmentAt(Transaction tr, EditablePolyline poly, Point3d p)
        {
            var c = (Curve)tr.GetObject(poly.Id, OpenMode.ForRead);
            int count = CurveVertexEdit.SegmentCount(poly.Line);
            try
            {
                double param = c.GetParameterAtPoint(ClosestInPlan(c, p));
                return Math.Max(0, Math.Min(count - 1, (int)Math.Floor(param + 1e-9)));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception) { return CurveVertexEdit.NearestSegment(poly.Line, new XYZ(p.X, p.Y, p.Z)); }
        }

        /// <summary>Puntos de un tramo para resaltarlo (los arcos, discretizados).</summary>
        public static List<XYZ> SegmentPath(Transaction tr, EditablePolyline poly, int segment)
        {
            var c = (Curve)tr.GetObject(poly.Id, OpenMode.ForRead);
            var res = new List<XYZ>();
            for (int i = 0; i <= 16; i++) res.Add(ToXyz(c.GetPointAtParameter(segment + i / 16.0)));
            return res;
        }

        // ------------------------------------------------------------------ el curvado entero

        /// <summary>Lo que borra «Borrar curvado»: las curvas de las capas del curvado y los rótulos de curvas.</summary>
        public sealed class ContourContents
        {
            public List<ObjectId> Curves = new List<ObjectId>();
            /// <summary>Capa y número de curvas, en el orden de la lista de capas (solo las que tienen).</summary>
            public List<KeyValuePair<string, int>> PerLayer = new List<KeyValuePair<string, int>>();
            public ContourLabeler.FoundTexts Labels = new ContourLabeler.FoundTexts();
            /// <summary>Entidades en capas bloqueadas, que se quedan.</summary>
            public int Locked;
            public bool Empty { get { return Curves.Count == 0 && Labels.Entities.Count == 0; } }
        }

        /// <summary>Busca el curvado. Los textos de otros programas se clasifican por su posición sobre las curvas, así que se buscan antes de borrar nada.</summary>
        public static ContourContents FindContours(Transaction tr, Database db, IList<string> layers, bool labels, bool foreign)
        {
            var res = new ContourContents();
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var wanted = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var rx = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!wanted.Contains(e.Layer)) continue;
                if (IsLocked(tr, e)) { res.Locked++; continue; }
                res.Curves.Add(id);
                counts.TryGetValue(e.Layer, out int n);
                counts[e.Layer] = n + 1;
            }
            foreach (var l in layers.Distinct(StringComparer.OrdinalIgnoreCase))
                if (counts.TryGetValue(l, out int n)) res.PerLayer.Add(new KeyValuePair<string, int>(l, n));
            if (labels)
            {
                var found = ContourLabeler.FindTexts(tr, db, "", null, true, false, foreign);
                foreach (var t in found.Entities.ToList())
                {
                    if (!IsLocked(tr, t)) continue;
                    found.Entities.Remove(t);
                    found.Foreign.Remove(t.ObjectId);
                    res.Locked++;
                }
                res.Labels = found;
            }
            return res;
        }

        public static void Erase(Transaction tr, ContourContents what)
        {
            foreach (var t in what.Labels.Entities) { t.UpgradeOpen(); t.Erase(); }
            foreach (var id in what.Curves)
            {
                var e = tr.GetObject(id, OpenMode.ForWrite);
                e.Erase();
            }
        }
    }
}
