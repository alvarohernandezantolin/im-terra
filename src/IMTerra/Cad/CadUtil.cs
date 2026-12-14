using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace IMTerra.Cad
{
    /// <summary>Utilidades de base de datos de AutoCAD (sin dependencias de interfaz de usuario).</summary>
    public static class CadUtil
    {
        /// <summary>Nombre de aplicación registrada para los datos extendidos (XData).</summary>
        public const string App = "INGEMISUR_TCP";

        public static Document Doc => AcCore.DocumentManager.MdiActiveDocument;
        public static Editor Ed => Doc.Editor;

        public static void Msg(string s)
        {
            try { Ed.WriteMessage("\n" + s); } catch { Console.WriteLine(s); }
        }

        public static IEnumerable<string> LayerNames()
        {
            var res = new List<string>();
            try
            {
                var db = Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    foreach (ObjectId id in lt)
                    {
                        var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (!l.IsDependent) res.Add(l.Name);
                    }
                    tr.Commit();
                }
            }
            catch { }
            res.Sort(StringComparer.OrdinalIgnoreCase);
            return res;
        }

        /// <summary>Color de cada capa del dibujo (para las muestras de color de los diálogos).</summary>
        public static Dictionary<string, System.Drawing.Color> LayerColors()
        {
            var res = new Dictionary<string, System.Drawing.Color>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var db = Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    foreach (ObjectId id in lt)
                    {
                        var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (!l.IsDependent) res[l.Name] = l.Color.ColorValue;
                    }
                    tr.Commit();
                }
            }
            catch { }
            return res;
        }

        public static List<string> TextStyleNames()
        {
            var res = new List<string>();
            try
            {
                var db = Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var tt = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                    foreach (ObjectId id in tt)
                    {
                        var s = (TextStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (!s.IsDependent && !s.IsShapeFile && s.Name.Length > 0) res.Add(s.Name);
                    }
                    tr.Commit();
                }
            }
            catch { }
            res.Sort(StringComparer.OrdinalIgnoreCase);
            return res;
        }

        /// <summary>Color RGB de un índice ACI.</summary>
        public static System.Drawing.Color AciColor(short aci)
        {
            try { return Color.FromColorIndex(ColorMethod.ByAci, aci).ColorValue; }
            catch { return System.Drawing.Color.White; }
        }

        public static ObjectId EnsureLayer(Transaction tr, Database db, string name, short color = 7)
        {
            name = CleanSymbolName(name);
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(name))
            {
                var id = lt[name];
                if (id.IsErased) { /* raro */ }
                return id;
            }
            lt.UpgradeOpen();
            var ltr = new LayerTableRecord { Name = name, Color = Color.FromColorIndex(ColorMethod.ByAci, color) };
            var nid = lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
            return nid;
        }

        public static string CleanSymbolName(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "0";
            var bad = "<>/\\\":;?*|,=`";
            var chars = s.Trim().Select(c => bad.IndexOf(c) >= 0 ? '_' : c).ToArray();
            var r = new string(chars);
            return r.Length > 255 ? r.Substring(0, 255) : r;
        }

        public static ObjectId EnsureTextStyle(Transaction tr, Database db, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return db.Textstyle;
            var tt = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (tt.Has(name)) return tt[name];
            tt.UpgradeOpen();
            var ts = new TextStyleTableRecord { Name = CleanSymbolName(name), FileName = "arial.ttf" };
            var id = tt.Add(ts);
            tr.AddNewlyCreatedDBObject(ts, true);
            return id;
        }

        /// <summary>
        /// Ancho medio de un carácter de cifras en múltiplos de la altura, medido con un MText provisional
        /// del estilo dado (Arial ≈ 0,56; fuentes SHX más anchas). Sirve para calcular dónde caben los textos.
        /// </summary>
        public static double CharWidthFactor(Transaction tr, Database db, ObjectId style)
        {
            const string sample = "0123456789.";
            try
            {
                var ms = ModelSpace(tr, db);
                var mt = new MText { Contents = sample, TextHeight = 1, TextStyleId = style };
                ms.AppendEntity(mt);
                tr.AddNewlyCreatedDBObject(mt, true);
                double w = mt.ActualWidth;
                mt.Erase();
                if (w > 0) return w / sample.Length;
            }
            catch { }
            return 0.62;
        }

        public static void EnsureRegApp(Transaction tr, Database db) { EnsureRegApp(tr, db, App); }

        /// <summary>Registra otra aplicación de datos extendidos (p. ej. <c>ITCP_INC</c>, spec 054) si falta.</summary>
        public static void EnsureRegApp(Transaction tr, Database db, string name)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(name)) return;
            rat.UpgradeOpen();
            var r = new RegAppTableRecord { Name = name };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }

        public static BlockTableRecord ModelSpace(Transaction tr, Database db, OpenMode mode = OpenMode.ForWrite)
            => (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), mode);

        public static ObjectId Add(Transaction tr, BlockTableRecord owner, Entity e)
        {
            var id = owner.AppendEntity(e);
            tr.AddNewlyCreatedDBObject(e, true);
            return id;
        }

        /// <summary>Marca la entidad con datos extendidos: [tipo, valores...].</summary>
        public static void SetXData(DBObject o, string kind, params TypedValue[] values)
        {
            var rb = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                                      new TypedValue((int)DxfCode.ExtendedDataAsciiString, kind));
            foreach (var v in values) rb.Add(v);
            o.XData = rb;
        }

        public static TypedValue[] GetXData(DBObject o)
        {
            var rb = o.GetXDataForApplication(App);
            return rb?.AsArray();
        }

        public static string XKind(DBObject o)
        {
            var v = GetXData(o);
            return v != null && v.Length > 1 ? v[1].Value as string : null;
        }

        /// <summary>Selección de todas las entidades de espacio modelo que cumplen un filtro.</summary>
        public static ObjectId[] SelectAll(params TypedValue[] filter)
        {
            var res = Ed.SelectAll(new SelectionFilter(filter));
            return res.Status == PromptStatus.OK ? res.Value.GetObjectIds() : new ObjectId[0];
        }

        /// <summary>Cota de una curva de nivel (polilínea con elevación o 3D).</summary>
        public static double CurveZ(Curve c, Point3d at)
        {
            switch (c)
            {
                case Polyline pl: return pl.Elevation;
                case Polyline2d p2: return p2.Elevation;
                default: return at.Z;
            }
        }

        /// <summary>
        /// Vértices de una curva en coordenadas universales. Los tramos curvos se discretizan cada <paramref name="arcStep"/>;
        /// con <paramref name="densify"/> > 0 se añaden vértices intermedios en los tramos rectos.
        /// </summary>
        public static List<XYZ> CurveVertices(Curve c, double arcStep, double densify = 0)
        {
            var res = new List<XYZ>();
            if (arcStep <= 0) arcStep = 1;
            bool paramByVertex = c is Polyline || c is Polyline3d ||
                                 (c is Polyline2d p2 && (p2.PolyType == Poly2dType.SimplePoly));
            if (c is Line ln)
            {
                AddSegment(res, ln.StartPoint, ln.EndPoint, densify);
                AddPoint(res, ln.EndPoint);
                return res;
            }
            if (paramByVertex)
            {
                int n = (int)Math.Round(c.EndParam);
                for (int i = 0; i < n; i++)
                {
                    var p0 = c.GetPointAtParameter(i);
                    var p1 = c.GetPointAtParameter(i + 1);
                    var pm = c.GetPointAtParameter(i + 0.5);
                    var chordMid = new Point3d((p0.X + p1.X) / 2, (p0.Y + p1.Y) / 2, (p0.Z + p1.Z) / 2);
                    if (pm.DistanceTo(chordMid) > 1e-6)
                    {
                        // Tramo curvo
                        double d0 = c.GetDistanceAtParameter(i), d1 = c.GetDistanceAtParameter(i + 1);
                        double step = Math.Min(arcStep, densify > 0 ? densify : arcStep);
                        int k = Math.Max(2, (int)Math.Ceiling((d1 - d0) / step));
                        for (int j = 0; j < k; j++) AddPoint(res, c.GetPointAtDist(d0 + (d1 - d0) * j / k));
                    }
                    else AddSegment(res, p0, p1, densify);
                }
                AddPoint(res, c.GetPointAtParameter(n));
                return res;
            }
            // Resto de curvas (arcos, círculos, splines, polilíneas ajustadas): por distancia
            double len = c.GetDistanceAtParameter(c.EndParam);
            double st = densify > 0 ? Math.Min(densify, arcStep) : arcStep;
            int m = Math.Max(2, (int)Math.Ceiling(len / st));
            for (int j = 0; j <= m; j++) AddPoint(res, c.GetPointAtDist(Math.Min(len, len * j / m)));
            return res;
        }

        /// <summary>Eje para perfiles: vértices discretizados + distancias de los vértices reales.</summary>
        public static Alignment ToAlignment(Curve c, double arcStep)
        {
            var al = new Alignment(CurveVertices(c, arcStep));
            var keys = new List<double>();
            bool byVertex = c is Polyline || c is Polyline3d || (c is Polyline2d p2 && p2.PolyType == Poly2dType.SimplePoly);
            if (byVertex)
            {
                // Escalar a la longitud discretizada para que coincidan exactamente los extremos
                double len = c.GetDistanceAtParameter(c.EndParam), f = len > 0 ? al.Length / len : 1;
                int n = (int)Math.Round(c.EndParam);
                for (int i = 1; i < n; i++) keys.Add(c.GetDistanceAtParameter(i) * f);
            }
            al.KeyStations = keys;
            return al;
        }

        static void AddSegment(List<XYZ> res, Point3d a, Point3d b, double densify)
        {
            AddPoint(res, a);
            if (densify <= 0) return;
            double d = a.DistanceTo(b);
            int k = (int)Math.Ceiling(d / densify);
            for (int j = 1; j < k; j++)
            {
                double t = (double)j / k;
                AddPoint(res, new Point3d(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t));
            }
        }

        static void AddPoint(List<XYZ> res, Point3d p)
        {
            if (res.Count > 0)
            {
                var q = res[res.Count - 1];
                if (Math.Abs(q.X - p.X) < 1e-9 && Math.Abs(q.Y - p.Y) < 1e-9 && Math.Abs(q.Z - p.Z) < 1e-9) return;
            }
            res.Add(new XYZ(p.X, p.Y, p.Z));
        }

        /// <summary>Texto de una línea con justificación.</summary>
        public static DBText AddText(Transaction tr, Database db, BlockTableRecord owner, string layer, ObjectId style,
                                     string text, Point3d pos, double height, double rotation,
                                     TextHorizontalMode hm = TextHorizontalMode.TextLeft,
                                     TextVerticalMode vm = TextVerticalMode.TextBase)
        {
            var t = new DBText
            {
                TextString = text,
                Height = height,
                Rotation = rotation,
                Layer = layer,
                TextStyleId = style,
            };
            if (hm == TextHorizontalMode.TextLeft && vm == TextVerticalMode.TextBase)
            {
                t.Position = pos;
                Add(tr, owner, t);
            }
            else
            {
                t.HorizontalMode = hm;
                t.VerticalMode = vm;
                t.AlignmentPoint = pos;
                Add(tr, owner, t);
                var prev = HostApplicationServices.WorkingDatabase;
                HostApplicationServices.WorkingDatabase = db;
                try { t.AdjustAlignment(db); }
                finally { HostApplicationServices.WorkingDatabase = prev; }
            }
            return t;
        }

        public static Line AddLine(Transaction tr, BlockTableRecord owner, string layer, Point3d a, Point3d b)
        {
            var l = new Line(a, b) { Layer = layer };
            Add(tr, owner, l);
            return l;
        }

        public static Polyline AddPolyline(Transaction tr, BlockTableRecord owner, string layer, IList<Point2d> pts, bool closed = false, double elevation = 0)
        {
            var pl = new Polyline(pts.Count);
            for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, pts[i], 0, 0, 0);
            pl.Closed = closed;
            pl.Elevation = elevation;
            pl.Layer = layer;
            Add(tr, owner, pl);
            return pl;
        }

        /// <summary>Borra las entidades de espacio modelo en una capa que cumplan una condición.</summary>
        public static int EraseOnLayer(Transaction tr, Database db, string layer, Func<Entity, bool> predicate = null)
        {
            var ms = ModelSpace(tr, db, OpenMode.ForRead);
            int n = 0;
            foreach (ObjectId id in ms)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                if (predicate != null && !predicate(e)) continue;
                e.UpgradeOpen();
                e.Erase();
                n++;
            }
            return n;
        }

        public static string F(double v, int dec, bool comma = false) => GeomUtil.Fmt(v, dec, comma);

        public static Point3d P(XYZ p) => new Point3d(p.X, p.Y, p.Z);
    }
}
