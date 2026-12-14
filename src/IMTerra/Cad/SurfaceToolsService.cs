using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Marca de lo que IM-Terra dibuja de una superficie (datos extendidos SUPDIB y el nombre de la superficie). «Borrar superficie» quita
    /// solo lo marcado con el nombre de la actual, esté en la capa que esté (spec 046, RF-22).
    /// </summary>
    public static class SurfaceMarks
    {
        public const string Kind = "SUPDIB";

        public static string Of(ISurface s) { return s == null || s.Name == null ? "" : s.Name; }

        public static void Tag(DBObject o, string name)
        {
            if (!o.IsWriteEnabled) o.UpgradeOpen();
            CadUtil.SetXData(o, Kind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, name.Length > 200 ? name.Substring(0, 200) : name));
        }

        public static ObjectId Add(Transaction tr, BlockTableRecord owner, Entity e, string name)
        {
            var id = CadUtil.Add(tr, owner, e);
            Tag(e, name);
            return id;
        }

        /// <summary>Borra lo marcado de la superficie y devuelve cuántas entidades ha quitado.</summary>
        public static int Erase(Transaction tr, Database db, string name)
        {
            int n = 0;
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                var data = CadUtil.GetXData(e);
                if (data == null || data.Length < 3 || !string.Equals(data[1].Value as string, Kind) || !string.Equals(data[2].Value as string, name.Length > 200 ? name.Substring(0, 200) : name)) continue;
                e.UpgradeOpen();
                e.Erase();
                n++;
            }
            return n;
        }
    }

    /// <summary>Dibujo de «Representar como», de las gotas y búsqueda de las polilíneas de isla (spec 046).</summary>
    public static class SurfaceToolsService
    {
        /// <summary>Vértices y caras que admite una malla policara (índices de 16 bits).</summary>
        const int PolyFaceLimit = 32767;

        public static string DefaultLayer(ISurface s)
        {
            string name = SurfaceMarks.Of(s);
            if (name.Length == 0) name = "superficie";
            if (name.StartsWith("SUP-", StringComparison.OrdinalIgnoreCase)) name = name.Substring(4);
            return CadUtil.CleanSymbolName("SUP-" + name + "-3D");
        }

        public sealed class DrawAsResult
        {
            public string Layer;
            public int Entities, Vertices, Triangles;
            public Point3d Min, Max;
        }

        /// <summary>Dibuja los triángulos de la superficie con las entidades pedidas (RF-9 a RF-11).</summary>
        public static DrawAsResult DrawAs(Transaction tr, Database db, TriMesh m, ISurface s, SurfaceAsOptions o)
        {
            var res = new DrawAsResult { Layer = string.IsNullOrWhiteSpace(o.Layer) ? DefaultLayer(s) : CadUtil.CleanSymbolName(o.Layer), Triangles = m.TriangleCount };
            var layerId = CadUtil.EnsureLayer(tr, db, res.Layer, 7);
            if (o.CleanLayer) CadUtil.EraseOnLayer(tr, db, res.Layer);
            CadUtil.EnsureRegApp(tr, db);
            var mark = SurfaceMarks.Of(s);
            var ms = CadUtil.ModelSpace(tr, db);
            var green = Color.FromColorIndex(ColorMethod.ByAci, 3);
            var ext = new Extents3d();
            Func<int, Point3d> p = v => new Point3d(m.X[v], m.Y[v], m.Z[v]);
            for (int v = 0; v < m.VertexCount; v++) ext.AddPoint(p(v));
            res.Min = ext.MinPoint; res.Max = ext.MaxPoint;

            if (o.Entity == EntidadSuperficie.Policara)
            {
                int t = 0;
                while (t < m.TriangleCount)
                {
                    // un trozo con los triángulos que quepan sin pasar de los límites de vértices y caras
                    var index = new Dictionary<int, int>();
                    var points = new List<int>();
                    var faces = new List<int[]>();
                    while (t < m.TriangleCount && faces.Count < PolyFaceLimit)
                    {
                        var tri = new[] { m.V[3 * t], m.V[3 * t + 1], m.V[3 * t + 2] };
                        if (points.Count + tri.Count(v => !index.ContainsKey(v)) > PolyFaceLimit) break;
                        foreach (int v in tri) if (!index.ContainsKey(v)) { points.Add(v); index[v] = points.Count; }
                        faces.Add(new[] { index[tri[0]], index[tri[1]], index[tri[2]] });
                        t++;
                    }
                    var mesh = new PolyFaceMesh { Layer = res.Layer };
                    SurfaceMarks.Add(tr, ms, mesh, mark);
                    foreach (int v in points)
                    {
                        var vertex = new PolyFaceMeshVertex(p(v));
                        mesh.AppendVertex(vertex);
                        tr.AddNewlyCreatedDBObject(vertex, true);
                    }
                    foreach (var f in faces)
                    {
                        var face = new FaceRecord((short)f[0], (short)f[1], (short)f[2], 0);
                        mesh.AppendFaceRecord(face);
                        tr.AddNewlyCreatedDBObject(face, true);
                    }
                    res.Entities++;
                    res.Vertices += points.Count;
                }
            }
            else
            {
                res.Vertices = m.VertexCount;
                for (int t = 0; t < m.TriangleCount; t++)
                {
                    var a = p(m.V[3 * t]); var b = p(m.V[3 * t + 1]); var c = p(m.V[3 * t + 2]);
                    Entity e;
                    if (o.Entity == EntidadSuperficie.Caras3D)
                        e = new Face(a, b, c, c, true, true, true, true) { Layer = res.Layer, Color = green };
                    else if (o.Entity == EntidadSuperficie.Solidos2D)
                        e = new Solid(new Point3d(a.X, a.Y, 0), new Point3d(b.X, b.Y, 0), new Point3d(c.X, c.Y, 0)) { Layer = res.Layer, Color = green };
                    else
                        e = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { a, b, c }), true) { Layer = res.Layer };
                    SurfaceMarks.Add(tr, ms, e, mark);
                    res.Entities++;
                }
            }

            if (o.Isolate)
            {
                db.Clayer = layerId;
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    if (id == layerId) continue;
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (l.IsOff) continue;
                    l.UpgradeOpen();
                    l.IsOff = true;
                }
            }
            return res;
        }

        /// <summary>Dibuja el recorrido de una gota y, si se pide, el círculo del inicio, agrupados (RF-18). Devuelve el nombre del grupo o null.</summary>
        public static string DrawDrop(Transaction tr, Database db, DropResult drop, DropOptions o)
        {
            string layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(o.Layer) ? "CAIDA_GOTA" : o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 4);
            var ms = CadUtil.ModelSpace(tr, db);
            var ids = new ObjectIdCollection();
            if (o.Polyline3D)
                ids.Add(CadUtil.Add(tr, ms, new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(drop.Path.Select(CadUtil.P).ToArray()), false) { Layer = layer }));
            else
                ids.Add(CadUtil.AddPolyline(tr, ms, layer, drop.Path.Select(q => new Point2d(q.X, q.Y)).ToList()).ObjectId);
            if (!o.Circle) return null;
            ids.Add(CadUtil.Add(tr, ms, new Circle(CadUtil.P(drop.Path[0]), Vector3d.ZAxis, Math.Max(0.001, o.Radius)) { Layer = layer }));
            if (!o.Group) return null;
            var groups = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForWrite);
            int k = 0;
            while (groups.Contains("CAIDA_GOTA" + k)) k++;
            var group = new Group("Recorrido de una gota de agua", true);
            groups.SetAt("CAIDA_GOTA" + k, group);
            tr.AddNewlyCreatedDBObject(group, true);
            group.Append(ids);
            return "CAIDA_GOTA" + k;
        }

        /// <summary>Capas en las que se buscan polilíneas de isla: las de los ajustes de creación, ROT-ISLAS y la que nombre el .SUP.</summary>
        public static List<string> IslandLayers(ISurface s)
        {
            var layers = SurfaceService.SplitLayers(AppSettings.Current.SurfaceCreate.IslandLayers);
            Action<string> add = name => { if (!string.IsNullOrWhiteSpace(name) && !layers.Contains(name, StringComparer.OrdinalIgnoreCase)) layers.Add(name.Trim()); };
            add("ROT-ISLAS");
            if (s != null && !string.IsNullOrEmpty(s.SourcePath) && string.Equals(Path.GetExtension(s.SourcePath), ".sup", StringComparison.OrdinalIgnoreCase) && File.Exists(s.SourcePath))
                try { add(SupFile.ReadMesh(s.SourcePath).IslandLayerName); }
                catch (SurfaceException) { }
            return layers;
        }

        /// <summary>Las polilíneas cerradas (o que acaban donde empiezan) de esas capas.</summary>
        public static IList<IList<XYZ>> IslandOutlines(Transaction tr, Database db, IList<string> layers)
        {
            var res = new List<IList<XYZ>>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (c == null || !layers.Contains(c.Layer, StringComparer.OrdinalIgnoreCase)) continue;
                var v = CadUtil.CurveVertices(c, AppSettings.Current.SurfaceCreate.ArcStep);
                if (v.Count > 3 && Math.Abs(v[0].X - v[v.Count - 1].X) < 1e-6 && Math.Abs(v[0].Y - v[v.Count - 1].Y) < 1e-6) v.RemoveAt(v.Count - 1);
                else if (!c.Closed) continue;
                if (v.Count >= 3) res.Add(v);
            }
            return res;
        }
    }
}
