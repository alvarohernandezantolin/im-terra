using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Resultado de transformar entidades: cuántas se convierten y por qué no las demás.</summary>
    public sealed class TransformEntityReport
    {
        public int Converted, Unconverted, MovedToLayer;
        public List<string> Messages = new List<string>();
        public Dictionary<string, int> Reasons = new Dictionary<string, int>();

        public void Fail(string layer, string type, string reason)
        {
            Unconverted++;
            string k = type + ": " + reason;
            Reasons[k] = Reasons.TryGetValue(k, out int n) ? n + 1 : 1;
            if (Messages.Count < 30) Messages.Add("Capa " + layer + ", " + type + ": " + reason);
        }
    }

    /// <summary>
    /// Transformación de entidades del dibujo con una <see cref="LocalTransform"/> (spec 024, RF-10, D-F): con una semejanza (traslación, Helmert, homotecia) se aplica
    /// la matriz a cualquier entidad; con otro método solo las entidades con vértices (línea, polilíneas, punto, cara 3D) se mueven vértice a vértice y las demás
    /// se consideran no convertidas.
    /// </summary>
    public static class TransformService
    {
        /// <summary>Identificadores del espacio modelo según el alcance elegido.</summary>
        public static List<ObjectId> Scope(Transaction tr, Database db, ElementosTransformar scope, string layers, ObjectId[] picked)
        {
            if (scope == ElementosTransformar.Entidades) return picked == null ? new List<ObjectId>() : picked.ToList();
            var set = new HashSet<string>(LayerListEditor.SplitLayers(layers), StringComparer.OrdinalIgnoreCase);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var res = new List<ObjectId>();
            foreach (ObjectId id in ms)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null || e.IsErased) continue;
                if (scope == ElementosTransformar.Capas && !set.Contains(e.Layer)) continue;
                res.Add(id);
            }
            return res;
        }

        /// <summary>Puntos representativos de las entidades (vértices, inserciones o el centro de la extensión) para calcular un centroide.</summary>
        public static List<XYZ> RepresentativePoints(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var pts = new List<XYZ>();
            foreach (var id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                try
                {
                    if (e is Line ln) { pts.Add(P(ln.StartPoint)); pts.Add(P(ln.EndPoint)); }
                    else if (e is Polyline pl) { for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint3dAt(i); pts.Add(P(p)); } }
                    else if (e is Polyline2d p2) { foreach (ObjectId v in p2) pts.Add(P(((Vertex2d)tr.GetObject(v, OpenMode.ForRead)).Position)); }
                    else if (e is Polyline3d p3) { foreach (ObjectId v in p3) pts.Add(P(((PolylineVertex3d)tr.GetObject(v, OpenMode.ForRead)).Position)); }
                    else if (e is DBPoint dp) pts.Add(P(dp.Position));
                    else if (e is BlockReference br) pts.Add(P(br.Position));
                    else if (e is Circle c) pts.Add(P(c.Center));
                    else
                    {
                        var ext = e.GeometricExtents;
                        pts.Add(new XYZ((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2, 0));
                    }
                }
                catch { }
            }
            return pts;
        }

        static XYZ P(Point3d p) { return new XYZ(p.X, p.Y, p.Z); }
        static Point3d Q(XYZ p) { return new Point3d(p.X, p.Y, p.Z); }

        /// <summary>Matriz 4×4 de una semejanza; <paramref name="zRef"/> es la cota que no cambia en las transformaciones 2D.</summary>
        public static Matrix3d SimilarityMatrix(LocalTransform t, double zRef)
        {
            switch (t.Method)
            {
                case TransformMethod.Translation2D: return Matrix3d.Displacement(new Vector3d(t.P[0], t.P[1], 0));
                case TransformMethod.Translation3D: return Matrix3d.Displacement(new Vector3d(t.P[0], t.P[1], t.P[2]));
                case TransformMethod.Helmert2D:
                    {
                        double s = t.P[2], a = s * Math.Cos(t.P[3]), b = s * Math.Sin(t.P[3]);
                        return new Matrix3d(new[] { a, -b, 0, t.P[0], b, a, 0, t.P[1], 0, 0, s, zRef * (1 - s), 0, 0, 0, 1 });
                    }
                case TransformMethod.Helmert3D:
                    {
                        var m = LocalTransform.RotationMatrix(t.P[3], t.P[4], t.P[5]); double s = t.P[6];
                        return new Matrix3d(new[] { s * m[0, 0], s * m[0, 1], s * m[0, 2], t.P[0], s * m[1, 0], s * m[1, 1], s * m[1, 2], t.P[1], s * m[2, 0], s * m[2, 1], s * m[2, 2], t.P[2], 0, 0, 0, 1 });
                    }
                default: throw new InvalidOperationException("La transformación no es una semejanza.");
            }
        }

        static double ZReference(Entity e)
        {
            try { var x = e.GeometricExtents; return (x.MinPoint.Z + x.MaxPoint.Z) / 2; }
            catch { return 0; }
        }

        static string TypeName(Entity e) { return e.GetType().Name; }

        /// <summary>Transforma las entidades en la transacción del comando. Las no convertidas quedan sin tocar (o pasan a la capa con prefijo).</summary>
        public static TransformEntityReport Apply(Transaction tr, Database db, IEnumerable<ObjectId> ids, LocalTransform t, bool moveUnconverted, string prefix)
        {
            var rep = new TransformEntityReport();
            foreach (var id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForWrite, false, true) as Entity;
                if (e == null || e.IsErased) continue;
                string layer = e.Layer, type = TypeName(e);
                string reason = null;
                try
                {
                    // Helmert 3D: la matriz sirve para todo (una polilínea plana puede quedar inclinada). En los demás métodos las entidades con vértices se
                    // mueven vértice a vértice (la cota no cambia en las 2D) y solo las demás usan la matriz si el método es una semejanza.
                    if (t.Method == TransformMethod.Helmert3D) e.TransformBy(SimilarityMatrix(t, 0));
                    else
                    {
                        reason = VertexWise(tr, e, t);
                        if (reason == NotVertexEntity)
                        {
                            if (t.IsSimilarity) { e.TransformBy(SimilarityMatrix(t, ZReference(e))); reason = null; }
                            else reason = "solo se transforma con una semejanza (traslación, Helmert, homotecia)";
                        }
                    }
                }
                catch (System.Exception ex) { reason = "no se pudo transformar (" + ex.Message + ")"; }
                if (reason == null) { rep.Converted++; continue; }
                rep.Fail(layer, type, reason);
                if (moveUnconverted && !string.IsNullOrEmpty(prefix))
                {
                    try
                    {
                        string name = CadUtil.CleanSymbolName(prefix + layer);
                        CadUtil.EnsureLayer(tr, db, name);
                        e.Layer = name; rep.MovedToLayer++;
                    }
                    catch { }
                }
            }
            return rep;
        }

        const string NotVertexEntity = "#sin-vértices";

        /// <summary>Devuelve null si se convierte, el motivo si no, o <see cref="NotVertexEntity"/> si la entidad no se transforma vértice a vértice.</summary>
        static string VertexWise(Transaction tr, Entity e, LocalTransform t)
        {
            Func<Point3d, Point3d> f = p =>
            {
                var q = t.Apply(P(p));
                if (double.IsNaN(q.X) || double.IsNaN(q.Y) || double.IsInfinity(q.X) || double.IsInfinity(q.Y)) throw new InvalidOperationException("el punto cae en el infinito de la proyectiva");
                return new Point3d(q.X, q.Y, double.IsNaN(q.Z) ? p.Z : q.Z);
            };
            if (e is Line ln) { ln.StartPoint = f(ln.StartPoint); ln.EndPoint = f(ln.EndPoint); return null; }
            if (e is DBPoint dp) { dp.Position = f(dp.Position); return null; }
            if (e is Polyline pl)
            {
                for (int i = 0; i < pl.NumberOfVertices; i++) if (!t.IsSimilarity && Math.Abs(pl.GetBulgeAt(i)) > 1e-12) return "tiene tramos curvos y la transformación no es una semejanza";
                double elev = pl.Elevation;
                var pts = new List<Point2d>();
                double z2 = elev;
                for (int i = 0; i < pl.NumberOfVertices; i++)
                {
                    var q = f(new Point3d(pl.GetPoint2dAt(i).X, pl.GetPoint2dAt(i).Y, elev));
                    pts.Add(new Point2d(q.X, q.Y));
                    if (i == 0) z2 = q.Z;
                }
                for (int i = 0; i < pts.Count; i++) pl.SetPointAt(i, pts[i]);
                pl.Elevation = z2;
                return null;
            }
            if (e is Polyline2d p2)
            {
                foreach (ObjectId v in p2) { var vx = (Vertex2d)tr.GetObject(v, OpenMode.ForWrite); vx.Position = f(vx.Position); }
                return null;
            }
            if (e is Polyline3d p3)
            {
                foreach (ObjectId v in p3) { var vx = (PolylineVertex3d)tr.GetObject(v, OpenMode.ForWrite); vx.Position = f(vx.Position); }
                return null;
            }
            if (e is Face fc)
            {
                for (short i = 0; i < 4; i++) fc.SetVertexAt(i, f(fc.GetVertexAt(i)));
                return null;
            }
            return NotVertexEntity;
        }
    }
}
