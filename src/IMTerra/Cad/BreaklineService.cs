using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Una polilínea leída para convertirla o darle cota: vértices en universales y los «bulges» en su sentido visto desde arriba.</summary>
    public sealed class BreakSource
    {
        public ObjectId Id;
        public List<XYZ> Pts = new List<XYZ>();
        /// <summary>Uno por vértice; ceros en las 3D.</summary>
        public List<double> Bulges = new List<double>();
        public bool Closed;
        public bool Is3D;

        public bool HasArcs { get { return Bulges.Any(b => Math.Abs(b) > 1e-12); } }

        /// <summary>Los vértices con los arcos divididos en tramos rectos.</summary>
        public List<XYZ> Flatten(double maxSag) { return ThreePointArc.Flatten(Pts, Bulges, Closed, maxSag); }
    }

    /// <summary>Servicios CAD de las líneas de rotura (spec 050).</summary>
    public static class BreaklineService
    {
        /// <summary>Flecha de los arcos que hay que dividir al pasar a 3D (la de «Elevar a la superficie»).</summary>
        public const double ArcSag = 0.05;

        // ------------------------------------------------------------------ puntos

        /// <summary>Los puntos topográficos del dibujo; con <paramref name="onlyVisible"/>, sin los de capas apagadas o inutilizadas (decisión D-6).</summary>
        public static List<PointRecord> ReadPoints(Transaction tr, Database db, bool onlyVisible)
        {
            var res = new List<PointRecord>();
            foreach (var id in PointService.AllPointIds(tr, db))
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (onlyVisible && !ContourEditService.IsVisible(tr, br)) continue;
                res.Add(PointService.Read(tr, br));
            }
            return res;
        }

        public static List<PointRecord> ReadPoints(Database db, bool onlyVisible)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) return ReadPoints(tr, db, onlyVisible);
        }

        // ------------------------------------------------------------------ dibujar

        /// <summary>
        /// El nombre de capa limpio; si no existe se crea con ese color y tipo de línea. <paramref name="warnings"/> recibe el aviso si el tipo de línea
        /// no se encuentra. Va antes de la transacción de dibujo.
        /// </summary>
        public static string EnsureBreakLayer(Database db, string name, int color, string linetype, List<string> warnings)
        {
            string layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(name) ? "ROT-LINEAS" : name);
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                if (((LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead)).Has(layer)) return layer;
            string wanted = string.IsNullOrWhiteSpace(linetype) ? "Continuous" : linetype.Trim();
            string resolved = CodeDrawService.ResolveLinetypes(db, new[] { wanted }, warnings)[wanted];
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = CadUtil.EnsureLayer(tr, db, layer, (short)Math.Max(1, Math.Min(255, color)));
                var types = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                if (types.Has(resolved)) ((LayerTableRecord)tr.GetObject(id, OpenMode.ForWrite)).LinetypeObjectId = types[resolved];
                tr.Commit();
            }
            return layer;
        }

        static Point3dCollection Collection(IEnumerable<XYZ> pts)
        {
            var res = new Point3dCollection();
            foreach (var p in pts) res.Add(new Point3d(p.X, p.Y, p.Z));
            return res;
        }

        /// <summary>Una polilínea 3D en el espacio modelo.</summary>
        public static ObjectId AddLine(Transaction tr, Database db, IList<XYZ> pts, bool closed, string layer)
        {
            var line = new Polyline3d(Poly3dType.SimplePoly, Collection(pts), closed) { Layer = layer };
            return CadUtil.Add(tr, CadUtil.ModelSpace(tr, db), line);
        }

        // ------------------------------------------------------------------ leer para convertir

        /// <summary>
        /// Lee una polilínea para convertirla o darle cota. Devuelve null y el motivo si no es una polilínea, está ajustada con PEDIT o en una capa
        /// bloqueada.
        /// </summary>
        public static BreakSource Read(Transaction tr, ObjectId id, out string why, bool allowLocked = false)
        {
            why = null;
            var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
            if (!(c is Polyline || c is Polyline2d || c is Polyline3d)) { why = "no son polilíneas"; return null; }
            if (!allowLocked && ContourEditService.IsLocked(tr, c)) { why = "están en capas bloqueadas"; return null; }
            if ((c is Polyline2d p2 && p2.PolyType != Poly2dType.SimplePoly) || (c is Polyline3d p3 && p3.PolyType != Poly3dType.SimplePoly))
            { why = "están ajustadas con PEDIT"; return null; }
            var res = new BreakSource { Id = id, Closed = c.Closed, Is3D = c is Polyline3d };
            res.Pts = ContourEditService.RealVertices(tr, c);
            if (res.Pts.Count < 2) { why = "tienen menos de dos vértices"; return null; }
            res.Bulges = Bulges(tr, c, res.Pts.Count);
            return res;
        }

        /// <summary>Los «bulges» vistos desde arriba: en una polilínea reflejada (normal hacia abajo) cambian de signo.</summary>
        static List<double> Bulges(Transaction tr, Curve c, int count)
        {
            var res = new List<double>();
            if (c is Polyline pl)
            {
                double sign = pl.Normal.Z < 0 ? -1 : 1;
                for (int i = 0; i < pl.NumberOfVertices; i++) res.Add(sign * pl.GetBulgeAt(i));
            }
            else if (c is Polyline2d p2)
            {
                double sign = p2.Normal.Z < 0 ? -1 : 1;
                foreach (object v in p2)
                {
                    var vertex = v as Vertex2d ?? (Vertex2d)tr.GetObject((ObjectId)v, OpenMode.ForRead);
                    res.Add(sign * vertex.Bulge);
                }
            }
            while (res.Count < count) res.Add(0);
            return res;
        }

        /// <summary>Las polilíneas del espacio modelo que están en esas capas.</summary>
        public static List<ObjectId> PolylinesOnLayers(Database db, IList<string> layers)
        {
            var wanted = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var res = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if ((e is Polyline || e is Polyline2d || e is Polyline3d) && wanted.Contains(e.Layer)) res.Add(id);
                }
            return res;
        }

        // ------------------------------------------------------------------ cambiar de tipo

        /// <summary>La entidad nueva copia capa, color, tipo de línea y datos extendidos de la antigua, que se borra.</summary>
        static ObjectId Replace(Transaction tr, ObjectId old, Entity fresh)
        {
            var orig = (Entity)tr.GetObject(old, OpenMode.ForWrite);
            fresh.SetPropertiesFrom(orig);
            var xdata = orig.XData;
            if (xdata != null) fresh.XData = xdata;
            var owner = (BlockTableRecord)tr.GetObject(orig.BlockId, OpenMode.ForWrite);
            var id = owner.AppendEntity(fresh);
            tr.AddNewlyCreatedDBObject(fresh, true);
            orig.Erase();
            return id;
        }

        public static ObjectId ReplaceWith3d(Transaction tr, ObjectId old, IList<XYZ> pts, bool closed)
        {
            return Replace(tr, old, new Polyline3d(Poly3dType.SimplePoly, Collection(pts), closed));
        }

        /// <summary>Deja la polilínea en 2D a cota 0. Devuelve falso si ya lo estaba.</summary>
        public static bool ToFlat(Transaction tr, BreakSource source)
        {
            var c = (Curve)tr.GetObject(source.Id, OpenMode.ForRead);
            if (c is Polyline pl)
            {
                if (Math.Abs(pl.Elevation) < 1e-12) return false;
                pl.UpgradeOpen();
                pl.Elevation = 0;
                return true;
            }
            if (c is Polyline2d p2)
            {
                if (Math.Abs(p2.Elevation) < 1e-12) return false;
                p2.UpgradeOpen();
                p2.Elevation = 0;
                return true;
            }
            var flat = new Polyline();
            for (int i = 0; i < source.Pts.Count; i++) flat.AddVertexAt(i, new Point2d(source.Pts[i].X, source.Pts[i].Y), 0, 0, 0);
            flat.Closed = source.Closed;
            Replace(tr, source.Id, flat);
            return true;
        }

        /// <summary>Cambia los vértices de una polilínea 3D en su sitio.</summary>
        public static void SetVertices3d(Transaction tr, ObjectId id, IList<XYZ> pts)
        {
            var edit = new VertexEdit();
            edit.Items.AddRange(pts.Select(p => new VertexItem { Point = p }));
            ContourEditService.Apply(tr, id, edit);
        }

        // ------------------------------------------------------------------ puntos nuevos

        /// <summary>Un punto en cada vértice, numerado a continuación del último, con su nivel y su código. Devuelve los números primero y último.</summary>
        public static Tuple<int, int> AddPoints(Transaction tr, Database db, IList<XYZ> pts, int level, string code)
        {
            int first = PointService.NextNumber(tr, db);
            var records = pts.Select((p, i) => new PointRecord { Name = (first + i).ToString(), X = p.X, Y = p.Y, Z = p.Z, Code = code ?? "" }).ToList();
            var ids = PointService.Insert(tr, db, records, AppSettings.Current.Points);
            if (Levels.Normalize(level) != Levels.Default)
                for (int i = 0; i < ids.Count; i++)
                {
                    var br = (BlockReference)tr.GetObject(ids[i], OpenMode.ForWrite);
                    PointService.WriteData(br, records[i].Name, true, records[i].Z, records[i].Code, level);
                }
            return Tuple.Create(first, first + pts.Count - 1);
        }
    }
}
