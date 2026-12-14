using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Lo que ha hecho <see cref="PointModifyService.SwapPolylines"/>.</summary>
    public class AxisSwapReport
    {
        public int Changed, Replaced, ArcsLost, Skipped;
    }

    /// <summary>
    /// Modificar y localizar puntos en el dibujo (spec 054): hipervínculos (los propios del CAD, D-1), incertidumbres (datos extendidos aparte
    /// <c>ITCP_INC</c>, D-2), escala del punto entero y de los bloques que coinciden (D-3), formato y símbolo (D-4, P-4) e intercambio de ejes en
    /// polilíneas (D-7, P-3). Todo dentro de la transacción que se le pasa: la orden hace un solo paso de deshacer.
    /// </summary>
    public static class PointModifyService
    {
        /// <summary>Aplicación de datos extendidos de las incertidumbres (aparte de <c>INGEMISUR_TCP</c>, que reescriben las órdenes de edición).</summary>
        public const string IncApp = "ITCP_INC";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------- Incertidumbres

        public static PointUncertainty ReadUncertainty(DBObject o)
        {
            var rb = o.GetXDataForApplication(IncApp);
            if (rb == null) return null;
            var v = rb.AsArray().Where(t => t.TypeCode == (int)DxfCode.ExtendedDataReal).Select(t => Convert.ToDouble(t.Value, Inv)).ToList();
            return v.Count >= 3 ? new PointUncertainty(v[0], v[1], v[2]) : null;
        }

        /// <summary>Escribe (o, con <c>null</c>, quita) las incertidumbres; el objeto debe estar abierto para escribir. No toca otros datos extendidos.</summary>
        public static void WriteUncertainty(Transaction tr, Database db, DBObject o, PointUncertainty u)
        {
            CadUtil.EnsureRegApp(tr, db, IncApp);
            if (u == null) { o.XData = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, IncApp)); return; }
            o.XData = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, IncApp),
                new TypedValue((int)DxfCode.ExtendedDataReal, u.X),
                new TypedValue((int)DxfCode.ExtendedDataReal, u.Y),
                new TypedValue((int)DxfCode.ExtendedDataReal, u.Z));
        }

        // ------------------------------------------------------------- Hipervínculos

        public static List<string> Links(Entity e)
        {
            var res = new List<string>();
            try { foreach (HyperLink h in e.Hyperlinks) if (!string.IsNullOrWhiteSpace(h.Name)) res.Add(h.Name); } catch { }
            return res;
        }

        /// <summary>Añade el enlace si no lo tiene ya (la entidad, abierta para escribir); devuelve si lo ha añadido.</summary>
        public static bool AddLink(Entity e, string target)
        {
            if (Links(e).Any(l => string.Equals(l, target, StringComparison.OrdinalIgnoreCase))) return false;
            var h = new HyperLink { Name = target, Description = Path.GetFileName(target) ?? target, SubLocation = "" };
            e.Hyperlinks.Add(h);
            return true;
        }

        /// <summary>Quita todos los enlaces; devuelve cuántos tenía.</summary>
        public static int RemoveLinks(Entity e)
        {
            int n = e.Hyperlinks.Count;
            for (int i = n - 1; i >= 0; i--) e.Hyperlinks.RemoveAt(i);
            return n;
        }

        static bool IsUrl(string s)
        {
            string t = s.Trim().ToLowerInvariant();
            return t.StartsWith("http://") || t.StartsWith("https://") || t.StartsWith("www.") || t.StartsWith("mailto:") || t.StartsWith("ftp://");
        }

        /// <summary>La ruta a abrir: una URL tal cual; una ruta relativa, desde la carpeta del dibujo.</summary>
        public static string Resolve(string link, Database db)
        {
            string s = (link ?? "").Trim();
            if (s.Length == 0 || IsUrl(s) || Path.IsPathRooted(s)) return s;
            string dir = "";
            try
            {
                if (!string.IsNullOrEmpty(db.Filename) && !db.Filename.EndsWith(".dwt", StringComparison.OrdinalIgnoreCase)) dir = Path.GetDirectoryName(db.Filename);
            }
            catch { }
            return string.IsNullOrEmpty(dir) ? Path.GetFullPath(s) : Path.GetFullPath(Path.Combine(dir, s));
        }

        /// <summary>Abre el enlace con la aplicación asociada; devuelve el mensaje de error o <c>null</c>.</summary>
        public static string Open(string target)
        {
            try
            {
                if (!IsUrl(target) && !File.Exists(target) && !Directory.Exists(target)) return "No se encuentra el fichero " + target + ".";
                string t = target.Trim().StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "http://" + target.Trim() : target;
                Process.Start(new ProcessStartInfo(t) { UseShellExecute = true });
                return null;
            }
            catch (System.Exception ex) { return "No se pudo abrir " + target + ": " + ex.Message; }
        }

        // ------------------------------------------------------------- Escala

        /// <summary>
        /// Escala la inserción (y sus atributos) un factor alrededor de su punto de inserción. Algunos CAD no arrastran los atributos con el bloque:
        /// se comprueba la altura de cada uno y, si no ha cambiado, se escala aparte.
        /// </summary>
        public static void ScaleInsert(Transaction tr, BlockReference br, double f)
        {
            if (!(f > 0) || Math.Abs(f - 1) < 1e-12) return;
            var pos = br.Position;
            var before = new List<Tuple<ObjectId, double>>();
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead, false, true);
                before.Add(Tuple.Create(aid, ar.Height));
            }
            if (!br.IsWriteEnabled) br.UpgradeOpen();
            br.TransformBy(Matrix3d.Scaling(f, pos));
            foreach (var b in before)
            {
                var ar = (AttributeReference)tr.GetObject(b.Item1, OpenMode.ForWrite, false, true);
                if (Math.Abs(ar.Height - b.Item2 * f) > 1e-9 * Math.Max(1, b.Item2 * f)) ar.TransformBy(Matrix3d.Scaling(f, pos));
            }
        }

        /// <summary>Las inserciones de bloque del espacio modelo que no son puntos de IM-Terra, para <see cref="PointScale.MatchBlocks"/>.</summary>
        public static List<BlockInsert> OtherInserts(Transaction tr, Database db)
        {
            var res = new List<BlockInsert>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var rxBr = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in ms)
            {
                if (!id.ObjectClass.IsDerivedFrom(rxBr)) continue;
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (PointService.IsPoint(tr, br)) continue;
                string name;
                try { name = ((BlockTableRecord)tr.GetObject(br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord, OpenMode.ForRead)).Name; }
                catch { name = br.Name; }
                res.Add(new BlockInsert
                {
                    Name = name, X = br.Position.X, Y = br.Position.Y,
                    ScaleX = br.ScaleFactors.X, ScaleY = br.ScaleFactors.Y, ScaleZ = br.ScaleFactors.Z,
                    Rotation = br.Rotation, Tag = id
                });
            }
            return res;
        }

        // ------------------------------------------------------------- Formato y símbolo

        static double RadToGon(double r) { return r * 200.0 / Math.PI; }

        /// <summary>El formato de un punto tal como está dibujado (para «punto modelo», P-2).</summary>
        public static PointStyle ReadStyle(Transaction tr, BlockReference br)
        {
            var st = PointStyle.Default();
            double h = Math.Abs(br.ScaleFactors.X) > 1e-12 ? Math.Abs(br.ScaleFactors.X) : 1;
            st.Color = br.ColorIndex;
            var p = PointService.Read(tr, br);
            st.Draw3D = !(p.HasZ && Math.Abs(br.Position.Z) < 1e-12 && Math.Abs(p.Z) > 1e-9);
            double c = Math.Cos(-br.Rotation), s = Math.Sin(-br.Rotation);
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                var a = st.ForTag(ar.Tag);
                if (a == null) continue;
                a.Visible = !ar.Invisible;
                a.Height = ar.Height / h;
                a.Width = ar.WidthFactor;
                a.Angle = Math.Round(RadToGon(ar.Rotation - br.Rotation), 4);
                a.Justify = ar.HorizontalMode == TextHorizontalMode.TextCenter || ar.HorizontalMode == TextHorizontalMode.TextMid ? AttrJustify.Centro
                    : ar.HorizontalMode == TextHorizontalMode.TextRight ? AttrJustify.Derecha : AttrJustify.Izquierda;
                var refPt = a.Justify == AttrJustify.Izquierda ? ar.Position : ar.AlignmentPoint;
                double dx = refPt.X - br.Position.X, dy = refPt.Y - br.Position.Y;
                a.DX = Math.Round((dx * c - dy * s) / h, 4);
                a.DY = Math.Round((dx * s + dy * c) / h, 4);
                a.Color = ar.ColorIndex;
                try { a.TextStyle = ((TextStyleTableRecord)tr.GetObject(ar.TextStyleId, OpenMode.ForRead)).Name; } catch { a.TextStyle = ""; }
                if (ar.Tag.Equals(PointService.TagZ, StringComparison.OrdinalIgnoreCase))
                {
                    string t = ar.TextString ?? ""; int dot = t.LastIndexOfAny(new[] { '.', ',' });
                    st.Decimals = dot < 0 ? (t.Length > 0 ? 0 : st.Decimals) : t.Length - dot - 1;
                }
            }
            return st;
        }

        /// <summary>
        /// Aplica el formato a un punto: color, 3D o en planta, texto de la cota con los decimales y, por texto, visibilidad, altura, anchura, giro,
        /// posición, justificación, color y estilo. No toca nombre, código, nivel, hipervínculo ni incertidumbres (D-5).
        /// </summary>
        public static void ApplyStyle(Transaction tr, Database db, BlockReference br, PointStyle st)
        {
            if (!br.IsWriteEnabled) br.UpgradeOpen();
            br.ColorIndex = st.Color;
            var p = PointService.Read(tr, br);
            // 3D o en planta: se mueve el bloque (y se comprueba que los atributos lo siguen, como PointEditService.Modify)
            double tz = st.Draw3D && p.HasZ ? p.Z : 0;
            if (Math.Abs(br.Position.Z - tz) > 1e-12)
            {
                var delta = new Vector3d(0, 0, tz - br.Position.Z);
                var ids = new List<ObjectId>(); var before = new List<Point3d>();
                foreach (ObjectId aid in br.AttributeCollection) { ids.Add(aid); before.Add(((AttributeReference)tr.GetObject(aid, OpenMode.ForRead, false, true)).Position); }
                br.TransformBy(Matrix3d.Displacement(delta));
                for (int i = 0; i < ids.Count; i++)
                {
                    var ar = (AttributeReference)tr.GetObject(ids[i], OpenMode.ForWrite, false, true);
                    var off = (before[i] + delta) - ar.Position;
                    if (off.Length > 1e-9) ar.TransformBy(Matrix3d.Displacement(off));
                }
            }
            double h = Math.Abs(br.ScaleFactors.X) > 1e-12 ? Math.Abs(br.ScaleFactors.X) : 1;
            double c = Math.Cos(br.Rotation), s = Math.Sin(br.Rotation);
            var styles = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForWrite, false, true);
                var a = st.ForTag(ar.Tag);
                if (a == null) continue;
                if (ar.Tag.Equals(PointService.TagZ, StringComparison.OrdinalIgnoreCase)) ar.TextString = p.HasZ ? CadUtil.F(p.Z, st.Decimals) : "";
                ar.Invisible = !a.Visible;
                ar.Height = a.Height * h;
                ar.WidthFactor = a.Width;
                ar.Rotation = br.Rotation + Transform.GonToRad(a.Angle);
                ar.ColorIndex = a.Color;
                if (!string.IsNullOrWhiteSpace(a.TextStyle) && styles.Has(a.TextStyle.Trim())) ar.TextStyleId = styles[a.TextStyle.Trim()];
                var at = new Point3d(br.Position.X + (a.DX * c - a.DY * s) * h, br.Position.Y + (a.DX * s + a.DY * c) * h, br.Position.Z);
                if (a.Justify == AttrJustify.Izquierda)
                {
                    ar.HorizontalMode = TextHorizontalMode.TextLeft;
                    ar.VerticalMode = TextVerticalMode.TextBase;
                    ar.Position = at;
                }
                else
                {
                    ar.HorizontalMode = a.Justify == AttrJustify.Centro ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextRight;
                    ar.VerticalMode = TextVerticalMode.TextBase;
                    ar.AlignmentPoint = at;
                    var prev = HostApplicationServices.WorkingDatabase;
                    HostApplicationServices.WorkingDatabase = db;
                    try { ar.AdjustAlignment(db); } finally { HostApplicationServices.WorkingDatabase = prev; }
                }
            }
        }

        const string SymbolKind = "SIMBOLO";

        /// <summary>Símbolo del dibujo guardado en la definición de <c>ITCP_PUNTO</c> (P-4); sin dato, el aspa de siempre.</summary>
        public static void ReadSymbol(Transaction tr, Database db, out int code, out double size)
        {
            code = PointSymbol.DefaultCode; size = PointSymbol.DefaultSize;
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (!bt.Has(PointService.BlockName)) return;
            var btr = tr.GetObject(bt[PointService.BlockName], OpenMode.ForRead);
            var x = CadUtil.GetXData(btr);
            if (x != null && x.Length >= 4 && (x[1].Value as string) == SymbolKind)
            {
                try { code = Convert.ToInt32(x[2].Value, Inv); size = Convert.ToDouble(x[3].Value, Inv); } catch { }
                if (!PointSymbol.IsValid(code)) code = PointSymbol.DefaultCode;
                if (!(size > 0)) size = PointSymbol.DefaultSize;
            }
        }

        /// <summary>Redefine el símbolo de <c>ITCP_PUNTO</c> (todas sus entidades que no son atributos) y lo apunta en la definición.</summary>
        public static void SetSymbol(Transaction tr, Database db, int code, double size)
        {
            var btrId = PointService.EnsureBlock(tr, db);
            CadUtil.EnsureRegApp(tr, db);
            var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForWrite);
            foreach (ObjectId eid in btr)
            {
                var e = tr.GetObject(eid, OpenMode.ForRead);
                if (e is AttributeDefinition) continue;
                e.UpgradeOpen();
                e.Erase();
            }
            void Ent(Entity e)
            {
                e.Layer = "0";
                e.ColorIndex = 0; // PorBloque
                btr.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
            }
            var g = PointSymbol.Geometry(code, size);
            foreach (var sgm in g.Segments) Ent(new Line(new Point3d(sgm[0], sgm[1], 0), new Point3d(sgm[2], sgm[3], 0)));
            foreach (double r in g.Circles) Ent(new Circle(Point3d.Origin, Vector3d.ZAxis, r));
            Ent(new DBPoint(Point3d.Origin));
            CadUtil.SetXData(btr, SymbolKind,
                new TypedValue((int)DxfCode.ExtendedDataInteger32, code),
                new TypedValue((int)DxfCode.ExtendedDataReal, size));
        }

        // ------------------------------------------------------------- Intercambio de ejes en polilíneas

        /// <summary>
        /// Aplica la operación a las polilíneas (ligeras, 2D y 3D) en el sitio (D-7). Si la planta se conserva, los arcos se conservan y cambian de signo con
        /// la simetría (P-3); si no, quedan los vértices. Una polilínea ligera o 2D cuyas cotas dejan de ser iguales se sustituye por una 3D en la misma capa.
        /// </summary>
        public static AxisSwapReport SwapPolylines(Transaction tr, IEnumerable<ObjectId> ids, AxisSwapOp op)
        {
            var rep = new AxisSwapReport();
            foreach (var id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForWrite) as Entity;
                if (e is Polyline lw) SwapLw(tr, lw, op, rep);
                else if (e is Polyline2d p2) Swap2d(tr, p2, op, rep);
                else if (e is Polyline3d p3) Swap3d(tr, p3, op, rep);
                else rep.Skipped++;
            }
            return rep;
        }

        static bool SameZ(IList<Point3d> pts)
        {
            return pts.Count == 0 || pts.All(p => Math.Abs(p.Z - pts[0].Z) < 1e-9);
        }

        static Point3d Ap(AxisSwapOp op, Point3d p)
        {
            double x, y, z; op.Apply(p.X, p.Y, p.Z, out x, out y, out z);
            return new Point3d(x, y, z);
        }

        static void SwapLw(Transaction tr, Polyline pl, AxisSwapOp op, AxisSwapReport rep)
        {
            int n = pl.NumberOfVertices;
            var pts = new List<Point3d>(); var bulges = new List<double>();
            for (int i = 0; i < n; i++) { pts.Add(Ap(op, pl.GetPoint3dAt(i))); bulges.Add(pl.GetBulgeAt(i)); }
            bool flat = pl.Normal.IsParallelTo(Vector3d.ZAxis) && pl.Normal.Z > 0;
            if (flat && SameZ(pts))
            {
                bool keepArcs = op.KeepsPlan;
                for (int i = 0; i < n; i++)
                {
                    pl.SetPointAt(i, new Point2d(pts[i].X, pts[i].Y));
                    double b = bulges[i];
                    if (b != 0) { if (!keepArcs) { pl.SetBulgeAt(i, 0); rep.ArcsLost++; } else if (op.MirrorsPlan) pl.SetBulgeAt(i, -b); }
                }
                if (n > 0) pl.Elevation = pts[0].Z;
                rep.Changed++;
                return;
            }
            rep.ArcsLost += bulges.Count(b => b != 0);
            Replace(tr, pl, pts, pl.Closed, rep);
        }

        static void Swap2d(Transaction tr, Polyline2d pl, AxisSwapOp op, AxisSwapReport rep)
        {
            var verts = new List<Vertex2d>();
            foreach (ObjectId vid in pl) { var v = tr.GetObject(vid, OpenMode.ForWrite) as Vertex2d; if (v != null && v.VertexType != Vertex2dType.SplineControlVertex) verts.Add(v); }
            // posición del vértice en el SCO de la polilínea, con la elevación, llevada a universales
            var pts = verts.Select(v => Ap(op, new Point3d(v.Position.X, v.Position.Y, pl.Elevation).TransformBy(pl.Ecs))).ToList();
            bool flat = pl.Normal.IsParallelTo(Vector3d.ZAxis) && pl.Normal.Z > 0;
            if (flat && SameZ(pts))
            {
                for (int i = 0; i < verts.Count; i++)
                {
                    verts[i].Position = new Point3d(pts[i].X, pts[i].Y, verts[i].Position.Z);
                    if (verts[i].Bulge != 0) { if (!op.KeepsPlan) { verts[i].Bulge = 0; rep.ArcsLost++; } else if (op.MirrorsPlan) verts[i].Bulge = -verts[i].Bulge; }
                }
                if (pts.Count > 0) pl.Elevation = pts[0].Z;
                rep.Changed++;
                return;
            }
            rep.ArcsLost += verts.Count(v => v.Bulge != 0);
            Replace(tr, pl, pts, pl.Closed, rep);
        }

        static void Swap3d(Transaction tr, Polyline3d pl, AxisSwapOp op, AxisSwapReport rep)
        {
            foreach (ObjectId vid in pl)
            {
                var v = tr.GetObject(vid, OpenMode.ForWrite) as PolylineVertex3d;
                if (v == null) continue;
                v.Position = Ap(op, v.Position);
            }
            rep.Changed++;
        }

        static void Replace(Transaction tr, Curve old, List<Point3d> pts, bool closed, AxisSwapReport rep)
        {
            var owner = (BlockTableRecord)tr.GetObject(old.OwnerId, OpenMode.ForWrite);
            var p3 = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(pts.ToArray()), closed);
            p3.SetPropertiesFrom(old);
            owner.AppendEntity(p3);
            tr.AddNewlyCreatedDBObject(p3, true);
            old.Erase();
            rep.Changed++;
            rep.Replaced++;
        }
    }
}
