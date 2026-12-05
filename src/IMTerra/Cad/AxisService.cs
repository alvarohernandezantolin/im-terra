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
        const int Version = 1;          // eje de rectas y arcos: se reconstruye desde los vértices (spec 006a)
        const int VersionClothoid = 2;  // con clotoides: los elementos van en los datos (spec 006b)
        const int VersionAlign = 3;     // con alineaciones tipadas: elementos y alineaciones (spec 006d)
        /// <summary>Máximos que se guardan en el dibujo en un eje con alineaciones (límite de 16 KB de los datos extendidos).</summary>
        public const int MaxAlignElements = 200, MaxAlignments = 100;
        /// <summary>Máximo de elementos que se guardan en el dibujo en un eje con clotoides (límite de 16 KB de los datos extendidos).</summary>
        public const int MaxElements = 400;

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
        public static AxisVertices VerticesOf(PlanAxis axis, double elevation, double clothoidInterval = 1.0)
        {
            var v = new AxisVertices { Elevation = elevation };
            if (!(clothoidInterval > 0)) clothoidInterval = 1.0;
            foreach (var e in axis.Elements)
            {
                if (e.Kind == AxisKind.Clothoid)
                {
                    // clotoide discretizada: un vértice cada intervalo (al menos 2 tramos) y el siguiente elemento cierra el último
                    int n = (int)Math.Max(2, Math.Ceiling(e.Length / clothoidInterval));
                    for (int k = 0; k < n; k++)
                    {
                        double px, py, pa; e.PointAt(e.Length * k / n, out px, out py, out pa);
                        v.X.Add(px); v.Y.Add(py); v.Bulge.Add(0);
                    }
                    continue;
                }
                v.X.Add(e.X); v.Y.Add(e.Y);
                v.Bulge.Add(e.Kind == AxisKind.Line ? 0 : (e.Radius < 0 ? 1 : -1) * Math.Tan(e.Length / Math.Abs(e.Radius) / 4));
            }
            double x, y; axis.EndPoint(out x, out y);
            v.X.Add(x); v.Y.Add(y); v.Bulge.Add(0);
            return v;
        }

        /// <summary>Crea la polilínea del eje con sus datos extendidos y devuelve su identificador. <paramref name="ejePath"/> es la ruta del .EJE exportado ("" si no hay).</summary>
        public static ObjectId Create(Transaction tr, Database db, PlanAxis axis, string layer, double elevation, string ejePath, double clothoidInterval = 1.0)
        {
            CadUtil.EnsureRegApp(tr, db);
            CadUtil.EnsureLayer(tr, db, string.IsNullOrWhiteSpace(layer) ? "EJE" : layer, 1);
            bool hasAlign = axis.Alignments.Count > 0;
            bool hasClothoid = hasAlign || axis.Elements.Any(e => e.Kind == AxisKind.Clothoid);
            if (hasAlign && (axis.Elements.Count > MaxAlignElements || axis.Alignments.Count > MaxAlignments))
                throw new InvalidOperationException("El eje tiene " + axis.Elements.Count + " elementos y " + axis.Alignments.Count + " alineaciones; el máximo que se guarda en el dibujo con alineaciones es " + MaxAlignElements + " y " + MaxAlignments + ". Exporte el eje a .EJE.");
            if (hasClothoid && axis.Elements.Count > MaxElements)
                throw new InvalidOperationException("El eje tiene " + axis.Elements.Count + " elementos; el máximo que se guarda en el dibujo con clotoides es " + MaxElements + ". Exporte el eje a .EJE.");
            var v = VerticesOf(axis, elevation, clothoidInterval);
            var pl = new Polyline { Elevation = elevation, Layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(layer) ? "EJE" : layer) };
            for (int i = 0; i < v.X.Count; i++) pl.AddVertexAt(i, new Point2d(v.X[i], v.Y[i]), v.Bulge[i], 0, 0);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            var id = CadUtil.Add(tr, ms, pl);
            var first = axis.Elements[0];
            var xd = new List<TypedValue> {
                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(hasAlign ? VersionAlign : hasClothoid ? VersionClothoid : Version)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, axis.Name ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataReal, axis.StartPk),
                new TypedValue((int)DxfCode.ExtendedDataReal, first.Azimuth),
                new TypedValue((int)DxfCode.ExtendedDataReal, axis.Speed),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, axis.Category ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, ejePath ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)Math.Min(axis.Elements.Count, short.MaxValue)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, AxisChecksum.Compute(v.X, v.Y, v.Bulge)) };
            if (hasClothoid)
            {
                xd.Add(new TypedValue((int)DxfCode.ExtendedDataReal, first.X)); xd.Add(new TypedValue((int)DxfCode.ExtendedDataReal, first.Y));
                foreach (var e in axis.Elements)
                {
                    // tipos 4 y 5: clotoide entre dos radios de entrada y de salida (spec 057, P-1); su R2 se deduce de L, A y R
                    xd.Add(new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(e.Kind == AxisKind.Line ? 0 : e.Kind == AxisKind.Arc ? 1 : (e.Entering ? 2 : 3) + (e.IsBetweenRadii ? 2 : 0))));
                    xd.Add(new TypedValue((int)DxfCode.ExtendedDataReal, e.Length));
                    xd.Add(new TypedValue((int)DxfCode.ExtendedDataReal, e.Radius));
                    xd.Add(new TypedValue((int)DxfCode.ExtendedDataReal, e.ClothoidA));
                }
            }
            if (hasAlign)
            {
                xd.Add(new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)axis.Alignments.Count));
                foreach (var a in axis.Alignments)
                {
                    // los tipos de la spec 058 (11, 21, 31, 40-43, 50) van como el texto de su línea, igual que una desconocida
                    bool asText = a.Kind != AlignmentKind.Fixed && a.Kind != AlignmentKind.Rotating && a.Kind != AlignmentKind.Mobile;
                    xd.Add(new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(int)(asText ? AlignmentKind.Unknown : a.Kind)));
                    if (asText) { xd.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, a.Kind == AlignmentKind.Unknown ? a.RawLine ?? "" : AlignmentCodes.FormatLine(a))); continue; }
                    foreach (double d in new[] { a.X1, a.Y1, a.X2, a.Y2, a.Radius, a.A1, a.A2, a.Offset }) xd.Add(new TypedValue((int)DxfCode.ExtendedDataReal, d));
                }
            }
            CadUtil.SetXData(pl, Kind, xd.ToArray());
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
            if (xd != null && xd.Length >= 11 && Convert.ToInt32(xd[2].Value, CultureInfo.InvariantCulture) >= VersionClothoid)
            {
                // versión 2 (con clotoides): los elementos van en los datos y se encadenan desde el primer punto
                if (warning != null) warning = warning.Replace("Se recalcula con los vértices actuales.", "Se usan los datos guardados (vuelva a dibujar el eje para recuperar la coincidencia).");
                var chain = ChainFromData(xd, startPk, ToDouble(xd[5].Value, 0));
                chain.Name = name; chain.Speed = speed; chain.Category = cat;
                if (Convert.ToInt32(xd[2].Value, CultureInfo.InvariantCulture) >= VersionAlign) ReadAlignments(xd, chain);
                return chain;
            }
            var axis = AxisBuilder.FromVertices(v.X, v.Y, v.Bulge, startPk, v.Closed);
            axis.Name = name; axis.Speed = speed; axis.Category = cat;
            return axis;
        }

        /// <summary>Eje de los elementos guardados en los datos de la versión 2 (tipo, longitud, radio y A de cada uno), encadenados desde el primer punto y azimut.</summary>
        static PlanAxis ChainFromData(TypedValue[] xd, double startPk, double az0)
        {
            int n = Convert.ToInt32(xd[9].Value, CultureInfo.InvariantCulture);
            if (xd.Length < 13 + 4 * n) throw new InvalidOperationException("Los datos del eje están incompletos.");
            var axis = new PlanAxis();
            double x = ToDouble(xd[11].Value, 0), y = ToDouble(xd[12].Value, 0), az = az0, pk = startPk;
            for (int i = 0; i < n; i++)
            {
                int p = 13 + 4 * i;
                int kind = Convert.ToInt32(xd[p].Value, CultureInfo.InvariantCulture);
                double len = ToDouble(xd[p + 1].Value, 0), radius = ToDouble(xd[p + 2].Value, 0), a = ToDouble(xd[p + 3].Value, 0);
                AxisElement e = kind == 0 ? AxisElement.NewLine(pk, x, y, az, len)
                    : kind == 1 ? AxisElement.NewArc(pk, x, y, az, len, radius)
                    : AxisElement.NewClothoid(pk, x, y, az, len, a, radius, kind == 2 || kind == 4, kind >= 4 ? AxisElement.Radius2From(radius, len, a) : 0);
                axis.Elements.Add(e);
                e.EndPoint(out x, out y); az = e.EndAzimuth; pk = e.EndPk;
            }
            return axis;
        }

        /// <summary>Alineaciones de los datos de la versión 3 (tras los elementos): tipo y ocho reales por alineación, o el texto de una línea de otro tipo.</summary>
        static void ReadAlignments(TypedValue[] xd, PlanAxis axis)
        {
            int n = Convert.ToInt32(xd[9].Value, CultureInfo.InvariantCulture);
            int p = 13 + 4 * n;
            if (p >= xd.Length) throw new InvalidOperationException("Los datos del eje están incompletos.");
            int count = Convert.ToInt32(xd[p++].Value, CultureInfo.InvariantCulture);
            for (int i = 0; i < count; i++)
            {
                if (p >= xd.Length) throw new InvalidOperationException("Los datos de las alineaciones están incompletos.");
                var kind = (AlignmentKind)Convert.ToInt32(xd[p++].Value, CultureInfo.InvariantCulture);
                var a = new AxisAlignment { Kind = kind };
                if (kind == AlignmentKind.Unknown) { axis.Alignments.Add(AlignmentCodes.ParseLine(xd[p++].Value as string ?? "")); continue; }
                if (p + 7 >= xd.Length) throw new InvalidOperationException("Los datos de las alineaciones están incompletos.");
                a.X1 = ToDouble(xd[p].Value, 0); a.Y1 = ToDouble(xd[p + 1].Value, 0); a.X2 = ToDouble(xd[p + 2].Value, 0); a.Y2 = ToDouble(xd[p + 3].Value, 0);
                a.Radius = ToDouble(xd[p + 4].Value, 0); a.A1 = ToDouble(xd[p + 5].Value, 0); a.A2 = ToDouble(xd[p + 6].Value, 0); a.Offset = ToDouble(xd[p + 7].Value, 0);
                p += 8; axis.Alignments.Add(a);
            }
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
