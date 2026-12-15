using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Datos de un elemento de alineación leído del dibujo: el elemento, sus vecinos de la cadena y de dónde salen.</summary>
    public sealed class TraceData
    {
        public TraceElement Element;
        public string Prev, Next;
        /// <summary>true si los datos son de IM-Terra (<c>INGEMISUR_TCP</c>/<c>ALIN</c>); false si son de el programa de referencia (XDATA <c>REF</c>).</summary>
        public bool Own;
    }

    /// <summary>
    /// Elementos de alineación en el dibujo (spec 056, RF-13 y RF-18): recta <c>LINE</c>, curva <c>ARC</c> y clotoide <c>LWPOLYLINE</c> en la
    /// capa y con los colores de la configuración, con sus datos en <c>INGEMISUR_TCP</c> (tipo <c>ALIN</c>; P-2): versión, tipo, origen, azimut,
    /// longitud, radio, Re, Rs, A, PK y los manejadores (1005) del anterior y del siguiente. Lee también los elementos de el programa de referencia (XDATA
    /// <c>REF</c>) y los <c>LINE</c>/<c>ARC</c>/polilíneas de un tramo sin datos como referencias, y aplica una solución en una transacción.
    /// </summary>
    public static class TraceService
    {
        public const string Kind = "ALIN";
        public const string RefApp = RefProgram.Code;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string F(double v) { return v.ToString("0.###", Inv); }

        // ------------------------------------------------------------- datos

        static string TypeCode(TraceKind k) { return k == TraceKind.Line ? "R" : k == TraceKind.Arc ? "C" : "K"; }

        /// <summary>Escribe los datos propios (y quita el XDATA <c>REF</c> de el programa de referencia si lo había; P-5). Devuelve true si se quitó.</summary>
        public static bool WriteData(Transaction tr, Database db, DBObject o, TraceElement e, string prev, string next)
        {
            CadUtil.EnsureRegApp(tr, db);
            var v = new List<TypedValue>
            {
                new TypedValue(1070, (short)1), new TypedValue(1000, TypeCode(e.Kind)),
                new TypedValue(1040, e.X), new TypedValue(1040, e.Y), new TypedValue(1040, e.Azimuth), new TypedValue(1040, e.Length),
                new TypedValue(1040, e.Radius), new TypedValue(1040, e.Re), new TypedValue(1040, e.Rs), new TypedValue(1040, e.A), new TypedValue(1040, e.Pk),
                new TypedValue(1000, "ANT"),
            };
            if (!string.IsNullOrEmpty(prev)) v.Add(new TypedValue(1005, prev));
            v.Add(new TypedValue(1000, "SIG"));
            if (!string.IsNullOrEmpty(next)) v.Add(new TypedValue(1005, next));
            CadUtil.SetXData(o, Kind, v.ToArray());
            bool hadRef = o.GetXDataForApplication(RefApp) != null;
            if (hadRef) o.XData = new ResultBuffer(new TypedValue(1001, RefApp));
            return hadRef;
        }

        /// <summary>Datos del elemento (propios o de el programa de referencia); null si la entidad no los tiene.</summary>
        public static TraceData ReadData(DBObject o)
        {
            if (CadUtil.XKind(o) == Kind)
            {
                var v = CadUtil.GetXData(o);
                try
                {
                    int i = 3; // 0 app, 1 tipo ALIN, 2 versión
                    string t = (string)v[i++].Value;
                    Func<double> D = () => Convert.ToDouble(v[i++].Value, Inv);
                    var e = new TraceElement
                    {
                        Kind = t == "R" ? TraceKind.Line : t == "C" ? TraceKind.Arc : TraceKind.Clothoid,
                        X = D(), Y = D(), Azimuth = D(), Length = D(), Radius = D(), Re = D(), Rs = D(), A = D(), Pk = D(),
                    };
                    var d = new TraceData { Element = e, Own = true };
                    for (; i < v.Length; i++)
                    {
                        if (v[i].TypeCode == 1000 && (string)v[i].Value == "ANT" && i + 1 < v.Length && v[i + 1].TypeCode != 1000) d.Prev = Convert.ToString(v[i + 1].Value, Inv);
                        if (v[i].TypeCode == 1000 && (string)v[i].Value == "SIG" && i + 1 < v.Length && v[i + 1].TypeCode != 1000) d.Next = Convert.ToString(v[i + 1].Value, Inv);
                    }
                    return d;
                }
                catch { return null; }
            }
            var rb = o.GetXDataForApplication(RefApp);
            if (rb == null) return null;
            var a = rb.AsArray();
            var ints = a.Where(x => x.TypeCode == 1070).Select(x => Convert.ToInt32(x.Value, Inv)).ToList();
            var reals = a.Where(x => x.TypeCode == 1040).Select(x => Convert.ToDouble(x.Value, Inv)).ToList();
            var strs = a.Where(x => x.TypeCode == 1000).Select(x => (string)x.Value).ToList();
            if (ints.Count == 0) return null;
            var td = new TraceData { Own = false, Prev = strs.Count > 0 ? strs[0] : null, Next = strs.Count > 1 ? strs[1] : null };
            if (ints[0] == 8772 && o is Line ln && reals.Count >= 1)
            {
                td.Element = TraceElement.NewLine(ln.StartPoint.X, ln.StartPoint.Y, AxisMath.AzimuthGon(ln.EndPoint.X - ln.StartPoint.X, ln.EndPoint.Y - ln.StartPoint.Y), ln.Length);
                td.Element.Pk = reals[0];
                return td;
            }
            if (ints[0] == 8771 && o is Arc arc && ints.Count >= 2 && reals.Count >= 1)
            {
                // sentido −1: se recorre al revés que el ARC (horario, radio +); +1: como el ARC
                bool cw = ints[1] < 0;
                double a0 = cw ? arc.EndAngle : arc.StartAngle;
                var p = new Point3d(arc.Center.X + arc.Radius * Math.Cos(a0), arc.Center.Y + arc.Radius * Math.Sin(a0), 0);
                double span = TraceBuildSpan(arc.StartAngle, arc.EndAngle);
                td.Element = TraceBuild.FromCenter(p.X, p.Y, arc.Center.X, arc.Center.Y, arc.Radius, cw, span);
                td.Element.Pk = reals[0];
                return td;
            }
            if (ints[0] == 8769 && reals.Count >= 6)
            {
                // clotoide: Re, Rs, A, azimut inicial, azimut de la cuerda, PK; el origen es el primer vértice
                var c = o as Curve;
                if (c == null) return null;
                var st = c.StartPoint;
                td.Element = TraceElement.NewClothoid(st.X, st.Y, reals[3], reals[0], reals[1], reals[2]);
                td.Element.Pk = reals[5];
                return td;
            }
            return null;
        }

        static double TraceBuildSpan(double a0, double a1)
        {
            double s = (a1 - a0) % (2 * Math.PI);
            if (s <= 0) s += 2 * Math.PI;
            return s;
        }

        // ------------------------------------------------------------- referencias

        /// <summary>
        /// La entidad como referencia (RF-17): elemento propio o de el programa de referencia (recta o curva), <c>LINE</c>, <c>ARC</c> o polilínea ligera de un
        /// tramo. null si no vale (clotoide, polilínea de varios tramos, otro tipo, fuera del plano XY).
        /// </summary>
        public static TraceRef ReadRef(Transaction tr, ObjectId id, Point3d pick, out TraceData data)
        {
            data = null;
            var o = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (o == null) return null;
            data = ReadData(o);
            if (data != null && data.Element != null)
            {
                if (data.Element.Kind == TraceKind.Clothoid) return null;
                if (o is Line || o is Arc || o is Polyline)
                {
                    var r = GeometryRef(o, pick);
                    if (r != null && !r.IsLine && data.Element.Kind == TraceKind.Arc) r.PreferredSign = Math.Sign(data.Element.Radius);
                    return r;
                }
                return null;
            }
            return GeometryRef(o, pick);
        }

        static TraceRef GeometryRef(Entity o, Point3d pick)
        {
            if (o is Line ln) return ln.Length > 1e-9 ? TraceRef.Line(ln.StartPoint.X, ln.StartPoint.Y, ln.EndPoint.X, ln.EndPoint.Y, pick.X, pick.Y) : null;
            if (o is Arc arc)
            {
                if (Math.Abs(arc.Normal.Z - 1) > 1e-9) return null;
                return TraceRef.Arc(arc.Center.X, arc.Center.Y, arc.Radius, arc.StartAngle, arc.EndAngle, pick.X, pick.Y);
            }
            if (o is Polyline pl && pl.NumberOfVertices == 2 && !pl.Closed)
            {
                var p1 = pl.GetPoint2dAt(0); var p2 = pl.GetPoint2dAt(1);
                double b = pl.GetBulgeAt(0);
                if (Math.Abs(b) < 1e-12) return TraceRef.Line(p1.X, p1.Y, p2.X, p2.Y, pick.X, pick.Y);
                double cx, cy, r;
                BulgeCircle(p1.X, p1.Y, p2.X, p2.Y, b, out cx, out cy, out r);
                double t1 = Math.Atan2(p1.Y - cy, p1.X - cx), t2 = Math.Atan2(p2.Y - cy, p2.X - cx);
                // la polilínea tiene sentido: es el preferido
                return b > 0 ? TraceRef.Arc(cx, cy, r, t1, t2, pick.X, pick.Y, -1) : TraceRef.Arc(cx, cy, r, t2, t1, pick.X, pick.Y, 1);
            }
            return null;
        }

        /// <summary>Centro y radio del tramo en arco de p1 a p2 con abombamiento b (b &gt; 0 antihorario).</summary>
        public static void BulgeCircle(double x1, double y1, double x2, double y2, double b, out double cx, out double cy, out double r)
        {
            double dx = x2 - x1, dy = y2 - y1, d = Math.Sqrt(dx * dx + dy * dy);
            double ux = dx / d, uy = dy / d, nx = -uy, ny = ux;
            double h = d * (1 - b * b) / (4 * b);
            cx = (x1 + x2) / 2 + nx * h; cy = (y1 + y2) / 2 + ny * h;
            r = Math.Abs(d * (1 + b * b) / (4 * b));
        }

        // ------------------------------------------------------------- dibujo

        internal static int ColorFor(TraceKind k, TraceConfig c)
        {
            if (c.ByLayer) return 256;
            return k == TraceKind.Line ? c.LineColor : k == TraceKind.Arc ? c.ArcColor : c.ClothoidColor;
        }

        /// <summary>La entidad de un elemento: <c>LINE</c>, <c>ARC</c> o <c>LWPOLYLINE</c> (un vértice cada intervalo).</summary>
        public static Entity MakeEntity(TraceElement e, TraceConfig c)
        {
            double ex, ey; e.EndPoint(out ex, out ey);
            Entity ent;
            if (e.Kind == TraceKind.Line) ent = new Line(new Point3d(e.X, e.Y, 0), new Point3d(ex, ey, 0));
            else if (e.Kind == TraceKind.Arc)
            {
                double cx, cy; e.Center(out cx, out cy);
                double a0 = Math.Atan2(e.Y - cy, e.X - cx), a1 = Math.Atan2(ey - cy, ex - cx);
                ent = e.Radius > 0 ? new Arc(new Point3d(cx, cy, 0), Math.Abs(e.Radius), a1, a0) : new Arc(new Point3d(cx, cy, 0), Math.Abs(e.Radius), a0, a1);
            }
            else
            {
                var pl = new Polyline();
                int i = 0;
                foreach (var p in e.Sample(c.Interval)) pl.AddVertexAt(i++, new Point2d(p[0], p[1]), 0, 0, 0);
                ent = pl;
            }
            ent.ColorIndex = ColorFor(e.Kind, c);
            return ent;
        }

        /// <summary>Cambia la geometría de una referencia en el sitio (conserva su manejador; P-3).</summary>
        public static void Reshape(Entity o, TraceElement e)
        {
            double ex, ey; e.EndPoint(out ex, out ey);
            if (o is Line ln)
            {
                ln.StartPoint = new Point3d(e.X, e.Y, ln.StartPoint.Z);
                ln.EndPoint = new Point3d(ex, ey, ln.EndPoint.Z);
                return;
            }
            if (o is Arc arc)
            {
                double cx, cy; e.Center(out cx, out cy);
                double a0 = Math.Atan2(e.Y - cy, e.X - cx), a1 = Math.Atan2(ey - cy, ex - cx);
                arc.Center = new Point3d(cx, cy, arc.Center.Z);
                arc.Radius = Math.Abs(e.Radius);
                if (e.Radius > 0) { arc.StartAngle = a1; arc.EndAngle = a0; } else { arc.StartAngle = a0; arc.EndAngle = a1; }
                return;
            }
            if (o is Polyline pl)
            {
                while (pl.NumberOfVertices > 2) pl.RemoveVertexAt(pl.NumberOfVertices - 1);
                pl.SetPointAt(0, new Point2d(e.X, e.Y));
                pl.SetPointAt(1, new Point2d(ex, ey));
                double b = 0;
                if (e.Kind == TraceKind.Arc) b = -Math.Sign(e.Radius) * Math.Tan(e.Length / Math.Abs(e.Radius) / 4);
                pl.SetBulgeAt(0, b);
                pl.SetBulgeAt(1, 0);
                return;
            }
            throw new InvalidOperationException("No se puede modificar la referencia: " + o.GetType().Name);
        }

        /// <summary>Dibuja elementos sueltos o encadenados entre sí (PK desde 0) y devuelve sus ids.</summary>
        public static List<ObjectId> Draw(Transaction tr, Database db, IList<TraceElement> elements, TraceConfig c, bool chain)
        {
            var layer = CadUtil.EnsureLayer(tr, db, c.Layer, 7);
            var ms = CadUtil.ModelSpace(tr, db);
            var ids = new List<ObjectId>();
            var ents = new List<Entity>();
            foreach (var e in elements)
            {
                var ent = MakeEntity(e, c);
                ent.LayerId = layer;
                ids.Add(CadUtil.Add(tr, ms, ent));
                ents.Add(ent);
            }
            if (chain) TraceFit.AssignPk(elements, 0);
            for (int i = 0; i < ents.Count; i++)
            {
                if (!chain) elements[i].Pk = 0;
                WriteData(tr, db, ents[i], elements[i], chain && i > 0 ? ids[i - 1].Handle.ToString() : null, chain && i + 1 < ids.Count ? ids[i + 1].Handle.ToString() : null);
            }
            return ids;
        }

        /// <summary>
        /// Aplica una solución (RF-18): dibuja los nuevos y, con *Modificar elementos* (D-5) y una solución que agrupa, cambia las referencias
        /// en el sitio y escribe la cadena con el PK (desde el de la primera referencia si ya estaba en una cadena). Si el extremo de una
        /// referencia ya está unido a otro elemento, no se tocan las referencias y se avisa (D-3). Devuelve el mensaje.
        /// </summary>
        public static string Apply(Transaction tr, Database db, TraceSolution s, ObjectId ref1, ObjectId ref2, TraceConfig c, out List<ObjectId> created)
        {
            var msg = new StringBuilder(s.Message ?? "");
            bool modify = c.ModifyReferences && s.Chain && (s.Ref1 != null || s.Ref2 != null);
            Entity e1 = null, e2 = null;
            TraceData d1 = null, d2 = null;
            if (modify)
            {
                if (s.Ref1 != null && !ref1.IsNull) { e1 = (Entity)tr.GetObject(ref1, OpenMode.ForRead); d1 = ReadData(e1); }
                if (s.Ref2 != null && !ref2.IsNull) { e2 = (Entity)tr.GetObject(ref2, OpenMode.ForRead); d2 = ReadData(e2); }
                // D-3: solo se une por extremos libres
                bool busy1 = d1 != null && d1.Own && !string.IsNullOrEmpty(d1.Next), busy2 = d2 != null && d2.Own && !string.IsNullOrEmpty(d2.Prev);
                if (busy1 || busy2)
                {
                    msg.Append("\n** ").Append(busy1 ? "La primera referencia" : "La segunda referencia")
                       .Append(" ya está unida a otro elemento por ese extremo: no se modifican las referencias ni se agrupan.");
                    modify = false;
                }
            }
            if (!modify)
            {
                created = Draw(tr, db, s.New, c, s.New.Count > 1);
                if (!c.ModifyReferences && (s.Ref1 != null || s.Ref2 != null)) msg.Append("\nReferencias sin modificar (configuración).");
                return msg.ToString();
            }

            // cadena [ref1, nuevos…, ref2]: PK desde el de ref1 si tenía anterior
            var chain = new List<TraceElement>();
            var ids = new List<ObjectId>();
            if (e1 != null) { chain.Add(s.Ref1); ids.Add(ref1); }
            var layer = CadUtil.EnsureLayer(tr, db, c.Layer, 7);
            var ms = CadUtil.ModelSpace(tr, db);
            created = new List<ObjectId>();
            foreach (var n in s.New)
            {
                var ent = MakeEntity(n, c);
                ent.LayerId = layer;
                var id = CadUtil.Add(tr, ms, ent);
                created.Add(id);
                chain.Add(n); ids.Add(id);
            }
            if (e2 != null) { chain.Add(s.Ref2); ids.Add(ref2); }
            double pk0 = d1 != null && d1.Own && !string.IsNullOrEmpty(d1.Prev) ? d1.Element.Pk : 0;
            TraceFit.AssignPk(chain, pk0);
            bool refRemoved = false;
            for (int i = 0; i < chain.Count; i++)
            {
                var o = (Entity)tr.GetObject(ids[i], OpenMode.ForWrite);
                bool isRef = ids[i] == ref1 || ids[i] == ref2;
                if (isRef) { Reshape(o, chain[i]); o.LayerId = layer; o.ColorIndex = ColorFor(chain[i].Kind, c); } // como el programa de referencia: pasan a la capa y el color de los elementos
                string prev = i > 0 ? ids[i - 1].Handle.ToString() : (ids[i] == ref1 && d1 != null && d1.Own ? d1.Prev : null);
                string next = i + 1 < ids.Count ? ids[i + 1].Handle.ToString() : (ids[i] == ref2 && d2 != null && d2.Own ? d2.Next : null);
                refRemoved |= WriteData(tr, db, o, chain[i], prev, next);
            }
            // PK de lo que sigue a la segunda referencia en su cadena
            if (d2 != null && d2.Own && !string.IsNullOrEmpty(d2.Next)) Renumber(tr, db, ref2, chain[chain.Count - 1].EndPk);
            if (refRemoved) msg.Append("\nSe han quitado los datos de el programa de referencia (XDATA REF) de las referencias modificadas: su PK y sus enlaces ya no valían.");
            return msg.ToString();
        }

        /// <summary>Recalcula el PK de los elementos que siguen a <paramref name="from"/> por sus enlaces «siguiente».</summary>
        static void Renumber(Transaction tr, Database db, ObjectId from, double pk)
        {
            var seen = new HashSet<ObjectId> { from };
            var o = (DBObject)tr.GetObject(from, OpenMode.ForRead);
            var d = ReadData(o);
            for (int guard = 0; guard < 100000 && d != null && d.Own && !string.IsNullOrEmpty(d.Next); guard++)
            {
                ObjectId nid;
                if (!TryId(db, d.Next, out nid) || !seen.Add(nid)) return;
                var n = (DBObject)tr.GetObject(nid, OpenMode.ForWrite);
                var nd = ReadData(n);
                if (nd == null || !nd.Own) return;
                nd.Element.Pk = pk;
                WriteData(tr, db, n, nd.Element, nd.Prev, nd.Next);
                pk += nd.Element.Length;
                d = nd;
            }
        }

        public static bool TryId(Database db, string handle, out ObjectId id)
        {
            id = ObjectId.Null;
            try
            {
                var h = new Handle(Convert.ToInt64(handle, 16));
                return db.TryGetObjectId(h, out id) && !id.IsErased;
            }
            catch { return false; }
        }
    }
}
