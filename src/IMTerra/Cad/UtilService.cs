using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    internal sealed class ElevReport
    {
        public int Lines, Polylines, Arcs, Polylines3D, Skipped, Skipped3D, Points, Outside, Untouched;
        public int Total { get { return Lines + Polylines + Arcs + Polylines3D; } }
    }

    internal sealed class LengthRow
    {
        public int N;
        public ObjectId Id;
        public string Layer = "0";
        public double L2, L3;
        public Point3d Start;
    }

    /// <summary>
    /// Servicio del CAD para las utilidades de dibujo (spec 029b): elevar entidades a la superficie, medir y rotular polilíneas, aislar y limpiar capas.
    /// El cálculo está en <c>IMTerra.Core\Utilities</c>; aquí se leen y se modifican las entidades.
    /// </summary>
    internal static class UtilService
    {
        // ------------------------------------------------------------------ Elevar a la superficie

        static PolyVertex[] Verts(IList<Point2d> p) { return p.Select(q => new PolyVertex(q.X, q.Y, 0)).ToArray(); }

        /// <summary>Eleva a la superficie las líneas, polilíneas y arcos dados (D-C: un vértice fuera de la superficie conserva su cota y se cuenta).</summary>
        public static ElevReport Elevate(Transaction tr, ISurface s, IEnumerable<ObjectId> ids, ElevOptions o)
        {
            var rep = new ElevReport();
            short color = (short)Math.Max(1, Math.Min(255, o.ColorIndex));
            foreach (ObjectId id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null || e.IsErased) { rep.Skipped++; continue; }
                var ln = e as Line;
                if (ln != null)
                {
                    var r = Elevation.Polyline(s, new List<PolyVertex> { new PolyVertex(ln.StartPoint.X, ln.StartPoint.Y, 0), new PolyVertex(ln.EndPoint.X, ln.EndPoint.Y, 0) }, new[] { ln.StartPoint.Z, ln.EndPoint.Z }, false, o.MaxSag);
                    ln.UpgradeOpen();
                    ln.StartPoint = new Point3d(ln.StartPoint.X, ln.StartPoint.Y, r.Points[0].Z);
                    ln.EndPoint = new Point3d(ln.EndPoint.X, ln.EndPoint.Y, r.Points[1].Z);
                    if (o.ChangeColor) ln.ColorIndex = color;
                    Count(rep, r); rep.Lines++;
                    continue;
                }
                var pl = e as Polyline;
                if (pl != null)
                {
                    if (pl.Normal.Z < 0.999999) { rep.Skipped++; continue; }
                    var v = new List<PolyVertex>();
                    for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); v.Add(new PolyVertex(p.X, p.Y, pl.GetBulgeAt(i))); }
                    var z = Enumerable.Repeat(pl.Elevation, v.Count).ToArray();
                    var r = Elevation.Polyline(s, v, z, pl.Closed, o.MaxSag);
                    var p3 = ToPolyline3d(tr, pl, r, pl.Closed, o, color);
                    Count(rep, r); rep.Polylines++;
                    continue;
                }
                var p3d = e as Polyline3d;
                if (p3d != null)
                {
                    if (!o.Include3D || p3d.PolyType != Poly3dType.SimplePoly) { rep.Skipped3D++; continue; }
                    var vids = new List<ObjectId>();
                    foreach (ObjectId vid in p3d) vids.Add(vid);
                    var v = new List<PolyVertex>(); var z = new List<double>();
                    foreach (var vid in vids) { var vx = (PolylineVertex3d)tr.GetObject(vid, OpenMode.ForRead); v.Add(new PolyVertex(vx.Position.X, vx.Position.Y, 0)); z.Add(vx.Position.Z); }
                    var r = Elevation.Polyline(s, v, z, p3d.Closed, o.MaxSag);
                    for (int i = 0; i < vids.Count && i < r.Points.Count; i++)
                    {
                        var vx = (PolylineVertex3d)tr.GetObject(vids[i], OpenMode.ForWrite);
                        vx.Position = new Point3d(vx.Position.X, vx.Position.Y, r.Points[i].Z);
                    }
                    if (o.ChangeColor) { p3d.UpgradeOpen(); p3d.ColorIndex = color; }
                    Count(rep, r); rep.Polylines3D++;
                    continue;
                }
                var ar = e as Arc;
                if (ar != null)
                {
                    if (ar.Normal.Z < 0.999999) { rep.Skipped++; continue; }
                    var pts = Elevation.DiscretizeArc(ar.Center.X, ar.Center.Y, ar.Radius, ar.StartAngle, ar.EndAngle, o.MaxSag);
                    var v = pts.Select(p => new PolyVertex(p.X, p.Y, 0)).ToList();
                    var r = Elevation.Polyline(s, v, Enumerable.Repeat(ar.Center.Z, v.Count).ToArray(), false, o.MaxSag);
                    ToPolyline3d(tr, ar, r, false, o, color);
                    Count(rep, r); rep.Arcs++;
                    continue;
                }
                rep.Skipped++;
            }
            return rep;
        }

        static void Count(ElevReport rep, ElevatedLine r)
        {
            rep.Points += r.Total; rep.Outside += r.Outside;
            if (r.Total > 0 && r.Outside == r.Total) rep.Untouched++;
        }

        /// <summary>Sustituye la entidad por una polilínea 3D con sus puntos (conserva capa, color, tipo de línea y datos extendidos).</summary>
        static Polyline3d ToPolyline3d(Transaction tr, Entity orig, ElevatedLine r, bool closed, ElevOptions o, short color)
        {
            var pts = new Point3dCollection();
            foreach (var p in r.Points) pts.Add(new Point3d(p.X, p.Y, p.Z));
            var p3 = new Polyline3d(Poly3dType.SimplePoly, pts, closed);
            p3.SetPropertiesFrom(orig);
            var xd = orig.XData;
            if (xd != null) p3.XData = xd;
            if (o.ChangeColor) p3.ColorIndex = color;
            var owner = (BlockTableRecord)tr.GetObject(orig.BlockId, OpenMode.ForWrite);
            owner.AppendEntity(p3);
            tr.AddNewlyCreatedDBObject(p3, true);
            orig.UpgradeOpen();
            orig.Erase();
            return p3;
        }

        // ------------------------------------------------------------------ Longitud de polilíneas

        /// <summary>Longitud 2D y 3D de las polilíneas (y líneas) dadas, numeradas por orden de designación.</summary>
        public static List<LengthRow> Measure(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var rows = new List<LengthRow>();
            foreach (ObjectId id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null || e.IsErased) continue;
                var v = new List<PolyVertex>(); var z = new List<double>(); bool closed = false;
                var ln = e as Line; var pl = e as Polyline; var p3 = e as Polyline3d; var p2 = e as Polyline2d;
                if (ln != null)
                {
                    v.Add(new PolyVertex(ln.StartPoint.X, ln.StartPoint.Y, 0)); z.Add(ln.StartPoint.Z);
                    v.Add(new PolyVertex(ln.EndPoint.X, ln.EndPoint.Y, 0)); z.Add(ln.EndPoint.Z);
                }
                else if (pl != null)
                {
                    for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); v.Add(new PolyVertex(p.X, p.Y, pl.GetBulgeAt(i))); z.Add(pl.Elevation); }
                    closed = pl.Closed;
                }
                else if (p3 != null)
                {
                    foreach (ObjectId vid in p3) { var vx = tr.GetObject(vid, OpenMode.ForRead) as PolylineVertex3d; if (vx != null) { v.Add(new PolyVertex(vx.Position.X, vx.Position.Y, 0)); z.Add(vx.Position.Z); } }
                    closed = p3.Closed;
                }
                else if (p2 != null)
                {
                    foreach (ObjectId vid in p2) { var vx = tr.GetObject(vid, OpenMode.ForRead) as Vertex2d; if (vx != null) { v.Add(new PolyVertex(vx.Position.X, vx.Position.Y, vx.Bulge)); z.Add(vx.Position.Z); } }
                    closed = p2.Closed;
                }
                else continue;
                if (v.Count == 0) continue;
                var m = PolyMeasure.Of(v, z, closed);
                rows.Add(new LengthRow { N = rows.Count + 1, Id = id, Layer = e.Layer, L2 = m.L2, L3 = m.L3, Start = new Point3d(v[0].X, v[0].Y, z[0]) });
            }
            return rows;
        }

        /// <summary>Dibuja un texto multilínea en el primer vértice de cada polilínea; devuelve cuántos.</summary>
        public static int DrawLengthLabels(Transaction tr, Database db, IList<LengthRow> rows, LengthOptions o)
        {
            if (rows.Count == 0) return 0;
            var space = ViewportService.CurrentSpace(tr, db, OpenMode.ForWrite);
            bool d2 = o.Show != RotuloLongitud.L3D, d3 = o.Show != RotuloLongitud.L2D;
            int n = 0;
            foreach (var r in rows)
            {
                string lay = string.IsNullOrWhiteSpace(o.Layer) ? r.Layer : o.Layer;
                CadUtil.EnsureLayer(tr, db, lay);
                string text = PolyMeasure.LengthText("Pol " + r.N, r.L2, r.L3, d2, d3, o.ShowName);
                var mt = new MText { Contents = text.Replace("\n", "\\P"), TextHeight = o.TextHeight, Location = new Point3d(r.Start.X, r.Start.Y, r.Start.Z), Layer = CadUtil.CleanSymbolName(lay) };
                CadUtil.Add(tr, space, mt);
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ Rotular pendiente

        /// <summary>Tramos (x0, y0, z0, x1, y1, z1) de las líneas y polilíneas dadas; en los tramos curvos se usa la cuerda.</summary>
        public static List<double[]> SlopeSegments(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var res = new List<double[]>();
            foreach (ObjectId id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null || e.IsErased) continue;
                var pts = new List<Point3d>(); bool closed = false;
                var ln = e as Line; var pl = e as Polyline; var p3 = e as Polyline3d;
                if (ln != null) { pts.Add(ln.StartPoint); pts.Add(ln.EndPoint); }
                else if (pl != null) { for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); pts.Add(new Point3d(p.X, p.Y, pl.Elevation)); } closed = pl.Closed; }
                else if (p3 != null) { foreach (ObjectId vid in p3) { var vx = tr.GetObject(vid, OpenMode.ForRead) as PolylineVertex3d; if (vx != null) pts.Add(vx.Position); } closed = p3.Closed; }
                else continue;
                int n = pts.Count, segs = closed ? n : n - 1;
                for (int i = 0; i < segs; i++) { var a = pts[i]; var b = pts[(i + 1) % n]; res.Add(new[] { a.X, a.Y, a.Z, b.X, b.Y, b.Z }); }
            }
            return res;
        }

        /// <summary>Dibuja el texto (y la flecha) de la pendiente de cada tramo en las capas de pendientes positivas y negativas; devuelve los rótulos y cuántos tramos se saltan.</summary>
        public static int DrawSlopes(Transaction tr, Database db, IList<double[]> segs, SlopeMarkOptions o, out int skipped)
        {
            skipped = 0;
            if (segs.Count == 0) return 0;
            var space = ViewportService.CurrentSpace(tr, db, OpenMode.ForWrite);
            string up = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(o.LayerUp) ? "FLECHAS+" : o.LayerUp);
            string down = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(o.LayerDown) ? "FLECHAS-" : o.LayerDown);
            CadUtil.EnsureLayer(tr, db, up, 5);
            CadUtil.EnsureLayer(tr, db, down, 1);
            int n = 0;
            foreach (var s in segs)
            {
                var m = SlopeMark.Of(s[0], s[1], s[2], s[3], s[4], s[5], o.TextHeight);
                if (m == null) { skipped++; continue; }
                string lay = m.Up ? up : down;
                double zm = (s[2] + s[5]) / 2;
                var mt = new MText { Contents = m.Text, TextHeight = o.TextHeight, Location = new Point3d(m.Tx, m.Ty, zm), Rotation = m.TextAngle, Attachment = AttachmentPoint.MiddleCenter, Layer = lay };
                CadUtil.Add(tr, space, mt);
                if (o.Arrow)
                {
                    var pts = m.Arrow.Select(p => new Point2d(p.X, p.Y)).ToList();
                    CadUtil.AddPolyline(tr, space, lay, pts, true, zm);
                }
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ Capas

        public static List<string> ExistingLayers(Transaction tr, Database db)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var res = new List<string>();
            foreach (ObjectId id in lt) res.Add(((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name);
            return res;
        }

        /// <summary>Capas de las entidades dadas.</summary>
        public static List<string> LayersOf(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var res = new List<string>();
            foreach (ObjectId id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e != null && !res.Contains(e.Layer, StringComparer.OrdinalIgnoreCase)) res.Add(e.Layer);
            }
            return res;
        }

        /// <summary>
        /// Aislar: deja descongeladas las capas elegidas y congela las demás, salvo la «0» (D-F). Si la capa actual no está entre las elegidas, pasa a ser la primera.
        /// Devuelve cuántas capas se han congelado.
        /// </summary>
        public static int Isolate(Transaction tr, Database db, IList<string> names, out string current)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var set = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            current = null;
            foreach (ObjectId id in lt)
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (set.Contains(l.Name) && l.IsFrozen) { l.UpgradeOpen(); l.IsFrozen = false; }
            }
            var cur = (LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead);
            if (!set.Contains(cur.Name) && names.Count > 0 && lt.Has(names[0])) { db.Clayer = lt[names[0]]; current = names[0]; }
            int n = 0;
            foreach (ObjectId id in lt)
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (set.Contains(l.Name) || l.Name == "0" || l.Name.IndexOf('|') >= 0 || l.IsFrozen || id == db.Clayer) continue;
                l.UpgradeOpen(); l.IsFrozen = true; n++;
            }
            return n;
        }

        /// <summary>Limpiar: borra todas las entidades de las capas dadas (modelo y presentaciones, también en capas congeladas o bloqueadas) y deja las capas como estaban.</summary>
        public static int Clean(Transaction tr, Database db, IList<string> names)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var set = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            var relock = new List<ObjectId>();
            foreach (ObjectId id in lt)
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (set.Contains(l.Name) && l.IsLocked) { l.UpgradeOpen(); l.IsLocked = false; relock.Add(id); }
            }
            int n = 0;
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId bid in bt)
            {
                var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                if (!btr.IsLayout) continue;
                var victims = new List<ObjectId>();
                foreach (ObjectId id in btr)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || e.IsErased || !set.Contains(e.Layer)) continue;
                    var vp = e as Viewport;
                    if (vp != null && vp.Number == 1) continue;
                    victims.Add(id);
                }
                foreach (var id in victims) { tr.GetObject(id, OpenMode.ForWrite).Erase(); n++; }
            }
            foreach (var id in relock) ((LayerTableRecord)tr.GetObject(id, OpenMode.ForWrite)).IsLocked = true;
            return n;
        }
    }
}
