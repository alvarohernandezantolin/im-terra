using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// El eje en planta dentro del dibujo (spec 006a): polilínea 2D con un vértice por recta o curva (arco = bulge) y datos extendidos <c>INGEMISUR_TCP</c>
    /// de tipo «EJE» (versión, nombre, PK inicial, azimut inicial, velocidad, categoría, ruta del .EJE, número de elementos y suma de control de los vértices).
    /// </summary>
    public static class AxisService
    {
        public const string Kind = "EJE";
        public const string ErrorLayer = "ERROR_EJE";
        const int Version = 1;

        /// <summary>Vértices de una polilínea: X, Y y el bulge del segmento que parte de cada vértice.</summary>
        public sealed class AxisVertices
        {
            public List<double> X = new List<double>(), Y = new List<double>(), Bulge = new List<double>();
            public bool Closed;
            public double Elevation;
        }

        /// <summary>Lee los vértices de una polilínea (LWPOLYLINE o POLYLINE 2D sin ajuste) en un plano horizontal.</summary>
        /// <exception cref="InvalidOperationException">Entidad que no es una polilínea de rectas y arcos, o no está en un plano horizontal.</exception>
        public static AxisVertices ReadVertices(Transaction tr, ObjectId id)
        {
            var o = tr.GetObject(id, OpenMode.ForRead);
            var v = new AxisVertices();
            var pl = o as Polyline;
            if (pl != null)
            {
                if (!pl.Normal.IsEqualTo(Vector3d.ZAxis)) throw new InvalidOperationException("La polilínea no está en un plano horizontal (su normal no es Z).");
                int n = pl.NumberOfVertices;
                for (int i = 0; i < n; i++)
                {
                    var p = pl.GetPoint2dAt(i);
                    v.X.Add(p.X); v.Y.Add(p.Y); v.Bulge.Add(pl.GetBulgeAt(i));
                }
                v.Closed = pl.Closed; v.Elevation = pl.Elevation;
                return v;
            }
            var p2 = o as Polyline2d;
            if (p2 != null)
            {
                if (p2.PolyType != Poly2dType.SimplePoly) throw new InvalidOperationException("La polilínea 2D tiene ajuste de curva o spline: solo se admiten rectas y arcos.");
                if (!p2.Normal.IsEqualTo(Vector3d.ZAxis)) throw new InvalidOperationException("La polilínea no está en un plano horizontal (su normal no es Z).");
                foreach (ObjectId vid in p2)
                {
                    var vx = (Vertex2d)tr.GetObject(vid, OpenMode.ForRead);
                    if (vx.VertexType == Vertex2dType.SplineControlVertex || vx.VertexType == Vertex2dType.SplineFitVertex) continue;
                    v.X.Add(vx.Position.X); v.Y.Add(vx.Position.Y); v.Bulge.Add(vx.Bulge);
                }
                v.Closed = p2.Closed; v.Elevation = p2.Elevation;
                return v;
            }
            throw new InvalidOperationException("Designe una polilínea de rectas y arcos.");
        }

        /// <summary>True si la entidad lleva los datos de un eje de IM-Terra.</summary>
        public static bool IsAxis(Transaction tr, ObjectId id)
        {
            var o = tr.GetObject(id, OpenMode.ForRead);
            return CadUtil.XKind(o) == Kind;
        }

        /// <summary>Vértices (con bulge) del eje: un vértice por elemento y el final del último.</summary>
        public static AxisVertices VerticesOf(PlanAxis axis, double elevation)
        {
            var v = new AxisVertices { Elevation = elevation };
            foreach (var e in axis.Elements)
            {
                v.X.Add(e.X); v.Y.Add(e.Y);
                v.Bulge.Add(e.Kind == AxisKind.Line ? 0 : (e.Radius < 0 ? 1 : -1) * Math.Tan(e.Length / Math.Abs(e.Radius) / 4));
            }
            double x, y; axis.EndPoint(out x, out y);
            v.X.Add(x); v.Y.Add(y); v.Bulge.Add(0);
            return v;
        }

        /// <summary>Crea la polilínea del eje con sus datos extendidos y devuelve su identificador. <paramref name="ejePath"/> es la ruta del .EJE exportado ("" si no hay).</summary>
        public static ObjectId Create(Transaction tr, Database db, PlanAxis axis, string layer, double elevation, string ejePath)
        {
            CadUtil.EnsureRegApp(tr, db);
            CadUtil.EnsureLayer(tr, db, string.IsNullOrWhiteSpace(layer) ? "EJE" : layer, 1);
            var v = VerticesOf(axis, elevation);
            var pl = new Polyline { Elevation = elevation, Layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(layer) ? "EJE" : layer) };
            for (int i = 0; i < v.X.Count; i++) pl.AddVertexAt(i, new Point2d(v.X[i], v.Y[i]), v.Bulge[i], 0, 0);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            var id = CadUtil.Add(tr, ms, pl);
            var first = axis.Elements[0];
            CadUtil.SetXData(pl, Kind,
                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)Version),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, axis.Name ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataReal, axis.StartPk),
                new TypedValue((int)DxfCode.ExtendedDataReal, first.Azimuth),
                new TypedValue((int)DxfCode.ExtendedDataReal, axis.Speed),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, axis.Category ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, ejePath ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)Math.Min(axis.Elements.Count, short.MaxValue)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, AxisChecksum.Compute(v.X, v.Y, v.Bulge)));
            return id;
        }

        /// <summary>
        /// Reconstruye el eje de una polilínea. Si lleva datos de eje se usan su nombre, PK inicial, velocidad y categoría, y se avisa en
        /// <paramref name="warning"/> de la «Inconsistencia entre los vértices» si ya no coinciden con la suma de control; si no, se usa PK inicial 0 y se avisa.
        /// </summary>
        public static PlanAxis Load(Transaction tr, ObjectId id, out string warning)
        {
            warning = null;
            var v = ReadVertices(tr, id);
            var o = tr.GetObject(id, OpenMode.ForRead);
            var xd = CadUtil.XKind(o) == Kind ? CadUtil.GetXData(o) : null;
            double startPk = 0, speed = 80; string name = "Eje1", cat = AxisEje.DefaultCategory;
            if (xd != null && xd.Length >= 11)
            {
                name = xd[3].Value as string ?? name;
                startPk = ToDouble(xd[4].Value, 0);
                speed = ToDouble(xd[6].Value, 80);
                cat = xd[7].Value as string ?? cat;
                string sum = xd[10].Value as string;
                if (sum != null && sum != AxisChecksum.Compute(v.X, v.Y, v.Bulge))
                    warning = "Inconsistencia entre los vértices: la polilínea del eje se ha modificado respecto de sus datos (PK, azimut, radio). Se recalcula con los vértices actuales.";
            }
            else warning = "La polilínea no tiene datos de eje de IM-Terra: se toma como eje con PK inicial 0.";
            var axis = AxisBuilder.FromVertices(v.X, v.Y, v.Bulge, startPk, v.Closed);
            axis.Name = name; axis.Speed = speed; axis.Category = cat;
            return axis;
        }

        static double ToDouble(object o, double def)
        {
            try { return o == null ? def : Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { return def; }
        }

        /// <summary>Ruta del .EJE exportado guardada en los datos del eje ("" si no hay).</summary>
        public static string EjePath(Transaction tr, ObjectId id)
        {
            var o = tr.GetObject(id, OpenMode.ForRead);
            var xd = CadUtil.XKind(o) == Kind ? CadUtil.GetXData(o) : null;
            return xd != null && xd.Length >= 9 ? xd[8].Value as string ?? "" : "";
        }

        /// <summary>Marca cada aviso con un círculo en la capa ERROR_EJE (rojo); devuelve el número de marcas.</summary>
        public static int MarkIssues(Transaction tr, Database db, IEnumerable<AxisIssue> issues, double radius)
        {
            int n = 0;
            ObjectId layer = ObjectId.Null; BlockTableRecord ms = null;
            foreach (var i in issues)
            {
                if (i.Vertex < 0 && double.IsNaN(i.Pk)) continue; // avisos sin posición
                if (ms == null) { layer = CadUtil.EnsureLayer(tr, db, ErrorLayer, 1); ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite); }
                CadUtil.Add(tr, ms, new Circle(new Point3d(i.X, i.Y, 0), Vector3d.ZAxis, radius) { Layer = ErrorLayer });
                n++;
            }
            return n;
        }
    }
}
