using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Dibujo de viales delineados: bordes izquierdo y derecho (y eje opcional).</summary>
    public static class TrackService
    {
        public const string KindEdge = "VIAL_BORDE";
        public const string KindAxis = "VIAL_EJE";

        /// <summary>Analizador con la ortofoto que cubra el punto (si se pide usarla).</summary>
        public static TrackAnalyzer Analyzer(Transaction tr, Database db, ISurface s, TrackSettings o, XYZ near, out string imageName)
        {
            RgbRaster raster = null;
            imageName = null;
            if (o.UseImage)
            {
                var img = ImageService.FindImageAt(tr, db, near.X, near.Y);
                if (img != null)
                {
                    try
                    {
                        raster = ImageService.LoadRaster(tr, img, 0.15);
                        imageName = System.IO.Path.GetFileName(ImageService.ImagePath(tr, img));
                    }
                    catch (System.Exception ex) { CadUtil.Msg("No se pudo leer la imagen para los bordes: " + ex.Message); }
                }
            }
            return new TrackAnalyzer(s, o.ToCore(), raster);
        }

        /// <summary>
        /// Bordes que se dibujan: [izquierdo, derecho]. "Más cercano" vota con los puntos marcados en Seguir pista
        /// (los que están junto a este tramo); sin puntos se dibujan los dos.
        /// </summary>
        public static bool[] Sides(TrackEdges e, TrackSettings o, IList<XYZ> clicks)
        {
            switch (o.Sides)
            {
                case BordesVial.Izquierdo: return new[] { true, false };
                case BordesVial.Derecho: return new[] { false, true };
                case BordesVial.MasCercano:
                    if (clicks == null || clicks.Count == 0 || e.Left.Count < 2 || e.Right.Count < 2) return new[] { true, true };
                    double Near(IList<XYZ> l, XYZ p)
                    {
                        double best = double.MaxValue;
                        for (int i = 1; i < l.Count; i++) best = Math.Min(best, RasterOps.SegDist(p, l[i - 1], l[i]));
                        return best;
                    }
                    var mine = clicks.Where(c => Near(e.Axis, c) <= Math.Max(o.MaxWidth, 2 * o.DefaultWidth)).ToList();
                    if (mine.Count == 0) mine = clicks.ToList();
                    int left = mine.Count(c => Near(e.Left, c) <= Near(e.Right, c));
                    return left * 2 >= mine.Count ? new[] { true, false } : new[] { false, true };
                default: return new[] { true, true };
            }
        }

        /// <summary>Bordes de viales ya dibujados cerca de los dados (para unir los extremos en cruces).</summary>
        static List<IList<XYZ>> NearbyEdges(Transaction tr, Database db, TrackEdges e, double margin)
        {
            var res = new List<IList<XYZ>>();
            var all = e.Left.Concat(e.Right).ToList();
            if (all.Count == 0) return res;
            double minX = all.Min(p => p.X) - margin, maxX = all.Max(p => p.X) + margin, minY = all.Min(p => p.Y) - margin, maxY = all.Max(p => p.Y) + margin;
            foreach (ObjectId oid in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (!oid.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Curve)))) continue;
                var c = (Curve)tr.GetObject(oid, OpenMode.ForRead);
                if (CadUtil.XKind(c) != KindEdge) continue;
                Extents3d ext;
                try { ext = c.GeometricExtents; } catch { continue; }
                if (ext.MaxPoint.X < minX || ext.MinPoint.X > maxX || ext.MaxPoint.Y < minY || ext.MinPoint.Y > maxY) continue;
                res.Add(CadUtil.CurveVertices(c, 0.5));
            }
            return res;
        }

        /// <summary>Uniones hechas en el último dibujo (para el mensaje del comando).</summary>
        public static int LastSnapped;

        public static int Draw(Transaction tr, Database db, TrackEdges e, TrackSettings o, IList<XYZ> clicks = null)
        {
            var sides = Sides(e, o, clicks);
            LastSnapped = 0;
            if (o.SnapDistance > 0)
            {
                var near = NearbyEdges(tr, db, e, o.SnapDistance + 1);
                if (near.Count > 0)
                {
                    if (sides[0]) LastSnapped += PolylineTools.SnapEnds(e.Left, near, o.SnapDistance);
                    if (sides[1]) LastSnapped += PolylineTools.SnapEnds(e.Right, near, o.SnapDistance);
                }
            }
            var ms = CadUtil.ModelSpace(tr, db);
            CadUtil.EnsureRegApp(tr, db);
            bool paved = o.ClassifySurface && e.Paved == true;
            string le = CadUtil.CleanSymbolName(paved ? o.LayerPaved : o.LayerEdges), la = CadUtil.CleanSymbolName(o.LayerAxis);
            CadUtil.EnsureLayer(tr, db, le, paved ? o.ColorPaved : o.ColorEdges);
            string id = Guid.NewGuid().ToString("N"); // agrupa los bordes de un mismo vial
            int n = 0;
            if (sides[0]) n += Add(tr, ms, e.Left, le, o, KindEdge, "IZQUIERDO", id);
            if (sides[1]) n += Add(tr, ms, e.Right, le, o, KindEdge, "DERECHO", id);
            if (o.DrawAxis)
            {
                CadUtil.EnsureLayer(tr, db, la, 1);
                n += Add(tr, ms, e.Axis, la, o, KindAxis, "", id);
            }
            return n;
        }

        static int Add(Transaction tr, BlockTableRecord ms, List<XYZ> pts, string layer, TrackSettings o, string kind, string side, string id)
        {
            var clean = FillZ(pts);
            if (clean.Count < 2) return 0;
            double tol = Math.Max(0.01, o.Simplify);
            Entity ent;
            if (o.Finish == AcabadoVial.Polilinea3D)
            {
                var simple = RasterOps.Simplify(clean, tol);
                ent = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(simple.Select(CadUtil.P).ToArray()), false);
            }
            else
            {
                // Rectas y arcos (como polilínea - arco - segundo punto) o sólo rectas
                var segs = o.Finish == AcabadoVial.Arcos
                    ? PolylineTools.FitTangentArcs(clean, tol)
                    : Lines(RasterOps.Simplify(clean, tol));
                var pl = new Polyline(segs.Count + 1);
                for (int i = 0; i < segs.Count; i++) pl.AddVertexAt(i, new Point2d(segs[i].Start.X, segs[i].Start.Y), segs[i].Bulge, 0, 0);
                var last = segs[segs.Count - 1].End;
                pl.AddVertexAt(segs.Count, new Point2d(last.X, last.Y), 0, 0, 0);
                ent = pl;
            }
            ent.Layer = layer;
            CadUtil.Add(tr, ms, ent);
            CadUtil.SetXData(ent, kind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, side),
                                        new TypedValue((int)DxfCode.ExtendedDataAsciiString, id));
            return 1;
        }

        static List<ArcSegment> Lines(List<XYZ> p)
        {
            var res = new List<ArcSegment>();
            for (int i = 1; i < p.Count; i++) res.Add(new ArcSegment { Start = p[i - 1], End = p[i] });
            return res;
        }

        /// <summary>
        /// Polígonos de los viales ya delineados (borde izquierdo + borde derecho invertido) cuya extensión
        /// toca la ventana dada; sirven para no volver a dibujar tramos ya hechos.
        /// </summary>
        public static List<IList<XYZ>> ExistingPolygons(Transaction tr, Database db, double minX, double minY, double maxX, double maxY)
        {
            var lefts = new Dictionary<string, List<XYZ>>();
            var rights = new Dictionary<string, List<XYZ>>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            foreach (ObjectId oid in ms)
            {
                if (!oid.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Curve)))) continue;
                var c = (Curve)tr.GetObject(oid, OpenMode.ForRead);
                var x = CadUtil.GetXData(c);
                if (x == null || x.Length < 4 || (x[1].Value as string) != KindEdge) continue;
                Extents3d ext;
                try { ext = c.GeometricExtents; } catch { continue; }
                if (ext.MaxPoint.X < minX || ext.MinPoint.X > maxX || ext.MaxPoint.Y < minY || ext.MinPoint.Y > maxY) continue;
                string id = x[3].Value as string, side = x[2].Value as string;
                if (string.IsNullOrEmpty(id)) continue;
                (side == "IZQUIERDO" ? lefts : rights)[id] = CadUtil.CurveVertices(c, 1.0);
            }
            var res = new List<IList<XYZ>>();
            foreach (var kv in lefts)
            {
                if (!rights.TryGetValue(kv.Key, out var right)) continue;
                var poly = new List<XYZ>(kv.Value);
                poly.AddRange(Enumerable.Reverse(right));
                res.Add(poly);
            }
            return res;
        }

        /// <summary>
        /// Trocea el recorrido quitando lo que vuelve sobre sí mismo o cae en viales ya dibujados.
        /// </summary>
        public static List<List<XYZ>> NewPieces(Transaction tr, Database db, List<XYZ> axis, TrackSettings o, out double removed)
        {
            removed = 0;
            if (!o.AvoidExisting) return new List<List<XYZ>> { axis };
            double m = o.MaxWidth;
            var existing = ExistingPolygons(tr, db, axis.Min(p => p.X) - m, axis.Min(p => p.Y) - m, axis.Max(p => p.X) + m, axis.Max(p => p.Y) + m);
            double corridor = Math.Max(2, o.DefaultWidth / 2);
            return PolylineTools.SplitCovered(axis, corridor, existing, Math.Max(3, 2 * o.Step), out removed);
        }

        /// <summary>Rellena cotas sin dato con las vecinas (o 0 si no hay ninguna).</summary>
        static List<XYZ> FillZ(List<XYZ> pts)
        {
            var res = new List<XYZ>(pts);
            int first = res.FindIndex(p => !double.IsNaN(p.Z));
            if (first < 0) return res.Select(p => new XYZ(p.X, p.Y, 0)).ToList();
            double last = res[first].Z;
            for (int i = 0; i < res.Count; i++)
            {
                if (double.IsNaN(res[i].Z)) res[i] = new XYZ(res[i].X, res[i].Y, last);
                else last = res[i].Z;
            }
            return res;
        }
    }
}
