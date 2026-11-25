using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>Una hoja dibujada en el dibujo: su marco, su texto y la hoja del núcleo que describe (con <c>Col</c> y <c>Row</c> por orden de coordenadas).</summary>
    internal sealed class SheetRec
    {
        public ObjectId Frame, Text;
        public int Id;
        public double Scale;
        public string Label = "";
        public Sheet Sheet;
    }

    /// <summary>Entidad del dibujo convertida a datos del núcleo (spec 029a, RF-3 y RF-4).</summary>
    internal sealed class SheetItem
    {
        public enum Kinds { Poly, Arc, Circle, Point }
        public ObjectId Id;
        public Kinds Kind;
        /// <summary>Se puede partir por los bordes (línea, polilínea, arco y círculo en planta); el resto va a la hoja de su centro y no se parte (D-E).</summary>
        public bool Splittable;
        public List<PolyVertex> Poly;
        public bool Closed;
        public double CX, CY, R, A0, A1;
        public double X, Y;
    }

    /// <summary>
    /// Servicio del CAD para las hojas (spec 029a): dibujar el esquema (marcos y números con datos extendidos propios), leerlo, renumerarlo y borrarlo,
    /// y convertir las entidades del dibujo a los datos del núcleo (<c>IMTerra.Core\Sheets</c>). El marco y el texto de cada hoja comparten un identificador
    /// en los datos extendidos (D-F); el esquema de el programa de referencia no se reconoce.
    /// </summary>
    internal static class SheetService
    {
        public const string Kind = "HOJA";
        public const string DefaultLayer = "ESQ_HOJAS";

        /// <summary>Identificador de hoja guardado en los datos extendidos, o −1 si la entidad no es parte de un esquema.</summary>
        public static int XId(DBObject o, out double scale)
        {
            scale = 0;
            var v = CadUtil.GetXData(o);
            if (v == null || v.Length < 4 || !(v[1].Value is string) || (string)v[1].Value != Kind) return -1;
            try { scale = Convert.ToDouble(v[3].Value, System.Globalization.CultureInfo.InvariantCulture); return Convert.ToInt32(v[2].Value); }
            catch { return -1; }
        }

        static int Rank(IList<double> sorted, double v)
        {
            for (int i = 0; i < sorted.Count; i++) if (Math.Abs(sorted[i] - v) < 1e-4) return i;
            return 0;
        }

        /// <summary>Lee el esquema de hojas del espacio modelo.</summary>
        public static List<SheetRec> Read(Transaction tr, Database db)
        {
            var frames = new Dictionary<int, SheetRec>();
            var texts = new Dictionary<int, ObjectId>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                var o = tr.GetObject(id, OpenMode.ForRead);
                var pl = o as Polyline; var tx = o as DBText;
                if (pl == null && tx == null) continue;
                double sc;
                int sid = XId(o, out sc);
                if (sid < 0) continue;
                if (pl != null)
                {
                    var e = pl.GeometricExtents;
                    frames[sid] = new SheetRec { Frame = id, Id = sid, Scale = sc, Sheet = new Sheet { Index = sid, X0 = e.MinPoint.X, Y0 = e.MinPoint.Y, X1 = e.MaxPoint.X, Y1 = e.MaxPoint.Y } };
                }
                else texts[sid] = id;
            }
            var res = frames.Values.OrderBy(r => r.Id).ToList();
            foreach (var r in res)
            {
                ObjectId t;
                if (texts.TryGetValue(r.Id, out t)) { r.Text = t; r.Label = ((DBText)tr.GetObject(t, OpenMode.ForRead)).TextString; }
            }
            var xs = res.Select(r => Math.Round(r.Sheet.X0, 4)).Distinct().OrderBy(v => v).ToList();
            var ys = res.Select(r => Math.Round(r.Sheet.Y0, 4)).Distinct().OrderBy(v => v).ToList();
            foreach (var r in res) { r.Sheet.Col = Rank(xs, Math.Round(r.Sheet.X0, 4)); r.Sheet.Row = Rank(ys, Math.Round(r.Sheet.Y0, 4)); }
            return res;
        }

        /// <summary>Dibuja el marco y el texto de cada hoja; devuelve las hojas creadas.</summary>
        public static int Draw(Transaction tr, Database db, IList<Sheet> sheets, IDictionary<int, int> numbers, string prefix, string layer, double textHeight, double scale)
        {
            if (sheets.Count == 0) return 0;
            CadUtil.EnsureRegApp(tr, db);
            string lay = string.IsNullOrWhiteSpace(layer) ? DefaultLayer : layer;
            CadUtil.EnsureLayer(tr, db, lay, 5);
            string layName = CadUtil.CleanSymbolName(lay);
            var style = CadUtil.EnsureTextStyle(tr, db, "Standard");
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            int next = 0;
            foreach (var r in Read(tr, db)) next = Math.Max(next, r.Id + 1);
            double th = SheetGrid.TextHeight(textHeight, scale);
            int n = 0;
            foreach (var s in sheets)
            {
                var pts = new List<Point2d> { new Point2d(s.X0, s.Y0), new Point2d(s.X1, s.Y0), new Point2d(s.X1, s.Y1), new Point2d(s.X0, s.Y1) };
                var pl = CadUtil.AddPolyline(tr, ms, layName, pts, true);
                int id = next++;
                CadUtil.SetXData(pl, Kind, new TypedValue((int)DxfCode.ExtendedDataInteger32, id), new TypedValue((int)DxfCode.ExtendedDataReal, scale));
                var p = s.LabelPoint();
                var tx = CadUtil.AddText(tr, db, ms, layName, style, SheetNumbering.Label(prefix, numbers[s.Index]), new Point3d(p.X, p.Y, 0), th, 0);
                CadUtil.SetXData(tx, Kind, new TypedValue((int)DxfCode.ExtendedDataInteger32, id), new TypedValue((int)DxfCode.ExtendedDataReal, scale));
                n++;
            }
            return n;
        }

        /// <summary>Renumera las hojas dadas (reescribe sus textos); si falta el texto de una hoja lo crea. <c>textHeight</c> 0 = mantener.</summary>
        public static int Renumber(Transaction tr, Database db, IList<SheetRec> recs, NumberingSense sense, string prefix, double textHeight)
        {
            var nums = SheetNumbering.Number(recs.Select(r => r.Sheet), sense);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            int n = 0;
            foreach (var r in recs)
            {
                string label = SheetNumbering.Label(prefix, nums[r.Sheet.Index]);
                if (!r.Text.IsNull && !r.Text.IsErased)
                {
                    var t = (DBText)tr.GetObject(r.Text, OpenMode.ForWrite);
                    t.TextString = label;
                    if (textHeight > 0) t.Height = SheetGrid.TextHeight(textHeight, r.Scale);
                }
                else
                {
                    var frame = (Entity)tr.GetObject(r.Frame, OpenMode.ForRead);
                    var p = r.Sheet.LabelPoint();
                    var tx = CadUtil.AddText(tr, db, ms, frame.Layer, CadUtil.EnsureTextStyle(tr, db, "Standard"), label, new Point3d(p.X, p.Y, 0), SheetGrid.TextHeight(textHeight > 0 ? textHeight : 10, r.Scale), 0);
                    CadUtil.SetXData(tx, Kind, new TypedValue((int)DxfCode.ExtendedDataInteger32, r.Id), new TypedValue((int)DxfCode.ExtendedDataReal, r.Scale));
                }
                n++;
            }
            return n;
        }

        /// <summary>Borra el marco y el texto de las hojas dadas.</summary>
        public static int Erase(Transaction tr, IEnumerable<SheetRec> recs)
        {
            int n = 0;
            foreach (var r in recs)
            {
                foreach (var id in new[] { r.Frame, r.Text })
                {
                    if (id.IsNull || id.IsErased) continue;
                    tr.GetObject(id, OpenMode.ForWrite).Erase();
                }
                n++;
            }
            return n;
        }

        /// <summary>Convierte las entidades del espacio modelo (o las indicadas) a datos del núcleo; no incluye los marcos y textos de un esquema.</summary>
        public static List<SheetItem> Items(Transaction tr, Database db, IEnumerable<ObjectId> only)
        {
            var ids = only != null ? only : CadUtil.ModelSpace(tr, db, OpenMode.ForRead).Cast<ObjectId>();
            var res = new List<SheetItem>();
            foreach (ObjectId id in ids)
            {
                var o = tr.GetObject(id, OpenMode.ForRead);
                var e = o as Entity;
                if (e == null || e.IsErased) continue;
                double sc;
                if (XId(e, out sc) >= 0) continue;
                var it = ToItem(tr, e);
                if (it != null) { it.Id = id; res.Add(it); }
            }
            return res;
        }

        static SheetItem ToItem(Transaction tr, Entity e)
        {
            var ln = e as Line;
            if (ln != null)
                return new SheetItem { Kind = SheetItem.Kinds.Poly, Splittable = true, Poly = new List<PolyVertex> { new PolyVertex(ln.StartPoint.X, ln.StartPoint.Y, 0), new PolyVertex(ln.EndPoint.X, ln.EndPoint.Y, 0) } };
            var pl = e as Polyline;
            if (pl != null)
            {
                var v = new List<PolyVertex>();
                for (int i = 0; i < pl.NumberOfVertices; i++)
                {
                    var p = pl.GetPoint2dAt(i);
                    v.Add(new PolyVertex(p.X, p.Y, pl.GetBulgeAt(i)));
                }
                return new SheetItem { Kind = SheetItem.Kinds.Poly, Splittable = pl.Normal.Z > 0.999999, Poly = v, Closed = pl.Closed };
            }
            var p3 = e as Polyline3d;
            if (p3 != null)
            {
                var v = new List<PolyVertex>();
                foreach (ObjectId vid in p3)
                {
                    var vx = tr.GetObject(vid, OpenMode.ForRead) as PolylineVertex3d;
                    if (vx != null) v.Add(new PolyVertex(vx.Position.X, vx.Position.Y, 0));
                }
                if (v.Count > 1) return new SheetItem { Kind = SheetItem.Kinds.Poly, Poly = v, Closed = p3.Closed };
            }
            var ar = e as Arc;
            if (ar != null) return new SheetItem { Kind = SheetItem.Kinds.Arc, Splittable = ar.Normal.Z > 0.999999, CX = ar.Center.X, CY = ar.Center.Y, R = ar.Radius, A0 = ar.StartAngle, A1 = ar.EndAngle };
            var ci = e as Circle;
            if (ci != null) return new SheetItem { Kind = SheetItem.Kinds.Circle, Splittable = ci.Normal.Z > 0.999999, CX = ci.Center.X, CY = ci.Center.Y, R = ci.Radius };
            try
            {
                var ex = e.GeometricExtents;
                return new SheetItem { Kind = SheetItem.Kinds.Point, X = (ex.MinPoint.X + ex.MaxPoint.X) / 2, Y = (ex.MinPoint.Y + ex.MaxPoint.Y) / 2 };
            }
            catch { return null; }
        }

        /// <summary>Índices de las hojas de la matriz que contiene alguna parte de alguna entidad (criterio geométrico exacto, D-C).</summary>
        public static HashSet<int> Touched(SheetGrid grid, IEnumerable<SheetItem> items)
        {
            var set = new HashSet<int>();
            foreach (var it in items)
            {
                switch (it.Kind)
                {
                    case SheetItem.Kinds.Poly: foreach (var p in SheetSplit.SplitPolyline(grid, it.Poly, it.Closed)) set.Add(p.Sheet); break;
                    case SheetItem.Kinds.Arc: foreach (var p in SheetSplit.SplitArc(grid, it.CX, it.CY, it.R, it.A0, it.A1)) set.Add(p.Sheet); break;
                    case SheetItem.Kinds.Circle: foreach (var p in SheetSplit.SplitCircle(grid, it.CX, it.CY, it.R)) set.Add(p.Sheet); break;
                    default: set.Add(SheetSplit.SheetIndexAt(grid, it.X, it.Y)); break;
                }
            }
            set.Remove(-1);
            return set;
        }
    }
}
