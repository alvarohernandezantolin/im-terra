using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.TraceProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 056 (<c>ITPRUEBA056</c>): dibuja con los <c>Run…</c> de las órdenes (sin cuadros ni clics) la geometría
    /// de §72 y comprueba entidades, capa, colores, datos <c>INGEMISUR_TCP</c>/<c>ALIN</c> (con los manejadores 1005), recortes en el sitio
    /// (mismo manejador), la cadena con su PK, *Modificar elementos* apagado y el extremo ya unido (D-3); lee los elementos de el programa de referencia de
    /// una **copia** de <c>paso0_056.dwg</c> (base de datos aparte) y les quita el XDATA <c>REF</c> al recortarlos (P-5); pinta los cuadros
    /// y las vistas previas, y mira el menú, la cinta y la ayuda. Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>pr056_probe.txt</c>).
    /// </summary>
    public class TraceProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        Database _db;
        TraceConfig _cfg;

        void Line(string text) { File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false)); }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail.Replace("\n", " / ")));
            if (!ok) _bad++;
        }

        void Section(string name, Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        static string F(double v) { return v.ToString("0.####", Inv); }
        static bool Near(double a, double b, double tol = 1e-3) { return Math.Abs(a - b) <= tol; }
        static bool NearP(Point3d p, double x, double y, double tol = 1e-3) { return Near(p.X, x, tol) && Near(p.Y, y, tol); }
        static string P(Point3d p) { return "(" + F(p.X) + ", " + F(p.Y) + ")"; }

        [CommandMethod("ITCP", "ITPRUEBA056", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "alineaciones_056");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr056_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;
            _cfg = new TraceConfig();

            Section("dibujo vacío", EraseAll);
            Section("aislados (§72)", Isolated);
            Section("curva tangente a dos rectas: recorte en el sitio y cadena", ArcTangent);
            Section("recta entre curvas", LineBetween);
            Section("clotoides entre rectas", ClothoidsLines);
            Section("clotoides entre curvas", ClothoidsCurves);
            Section("clotoides tangentes", ClothoidsTangent);
            Section("Modificar elementos apagado (D-5)", NoModify);
            Section("extremo ya unido (D-3)", Busy);
            Section("elementos de el programa de referencia (copia de paso0_056.dwg)", el programa de referencia);
            Section("cuadros, vistas previas y menú", Interface);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA056: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------------ utilidades

        void EraseAll()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        ObjectId AddLine(double x1, double y1, double x2, double y2)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, _db), new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)));
                tr.Commit();
                return id;
            }
        }

        ObjectId AddArc(double cx, double cy, double r, double a0, double a1)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, _db), new Arc(new Point3d(cx, cy, 0), r, a0, a1));
                tr.Commit();
                return id;
            }
        }

        T With<T>(ObjectId id, Func<Entity, T> f)
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var r = f((Entity)tr.GetObject(id, OpenMode.ForRead));
                tr.Commit();
                return r;
            }
        }

        TraceData Data(ObjectId id) { return With(id, e => TraceService.ReadData(e)); }

        TraceRef Ref(ObjectId id, double px, double py) { return TraceCommands.Ref(_db, id, new Point3d(px, py, 0)); }

        string Apply(TraceSolution s, ObjectId r1, ObjectId r2, out List<ObjectId> created, TraceConfig c = null)
        {
            return TraceCommands.RunSolution(_db, s, r1, r2, c ?? _cfg, out created);
        }

        /// <summary>Comprueba la cadena por los datos: anterior/siguiente con los manejadores y PK acumulado.</summary>
        void CheckChain(string what, IList<ObjectId> ids, double pk0 = 0)
        {
            double pk = pk0;
            for (int i = 0; i < ids.Count; i++)
            {
                var d = Data(ids[i]);
                if (d == null) { Check(what + ": datos del elemento " + i, false, "sin datos"); return; }
                string prev = i > 0 ? ids[i - 1].Handle.ToString() : null, next = i + 1 < ids.Count ? ids[i + 1].Handle.ToString() : null;
                Check(what + ": elemento " + i + " encadenado (anterior, siguiente y PK " + F(pk) + ")",
                    d.Own && (i == 0 || d.Prev == prev) && (i + 1 == ids.Count || d.Next == next) && Near(d.Element.Pk, pk),
                    "anterior " + d.Prev + " / " + prev + ", siguiente " + d.Next + " / " + next + ", PK " + F(d.Element.Pk));
                pk += d.Element.Length;
            }
        }

        void CheckEntity(string what, ObjectId id, string dxf, int color)
        {
            var info = With(id, e => Tuple.Create(id.ObjectClass.DxfName, e.Layer, e.ColorIndex));
            Check(what + ": " + dxf + " en EJE-ALINEACIONES con color " + color, info.Item1 == dxf && info.Item2 == "EJE-ALINEACIONES" && info.Item3 == color,
                info.Item1 + " / " + info.Item2 + " / " + info.Item3);
        }

        // ------------------------------------------------------------------ secciones

        void Isolated()
        {
            var ids = TraceCommands.RunDraw(_db, new[]
            {
                TraceBuild.Line(420300, 4173000, 50, 100),
                TraceBuild.ArcByLength(420400, 4173000, 0, 50, 40),
                TraceBuild.Clothoid(420500, 4173000, 100, 0, 100, 60),
                TraceBuild.Clothoid(420500, 4173000, 100, 0, 100, 60).Reversed(),
                TraceBuild.ArcThreePoints(420000, 4168000, 420050, 4168020, 420100, 4168000),
                TraceBuild.ArcOriginCenter(420000, 4168300, 420050, 4168300, 420050, 4168400),
            }, _cfg);
            CheckEntity("recta", ids[0], "LINE", 3); CheckEntity("curva", ids[1], "ARC", 2); CheckEntity("clotoide", ids[2], "LWPOLYLINE", 1);
            Check("Recta: final 420370,711 / 4173070,711", With(ids[0], e => NearP(((Line)e).EndPoint, 420370.711, 4173070.711)), With(ids[0], e => P(((Line)e).EndPoint)));
            var arc = With(ids[1], e => Tuple.Create(((Arc)e).Center, ((Arc)e).StartAngle, ((Arc)e).EndAngle));
            Check("Curva: ARC de centro 420450/4173000 y ángulos 2,34159 a 3,14159 (como el programa de referencia)", NearP(arc.Item1, 420450, 4173000) && Near(arc.Item2, 2.34159265, 1e-6) && Near(arc.Item3, Math.PI, 1e-6),
                P(arc.Item1) + " " + F(arc.Item2) + " " + F(arc.Item3));
            var pl = With(ids[2], e => Tuple.Create(((Polyline)e).NumberOfVertices, ((Polyline)e).GetPoint2dAt(((Polyline)e).NumberOfVertices - 1)));
            Check("Clotoide: 37 vértices hasta Ts 420535,884 / 4172997,845", pl.Item1 == 37 && Near(pl.Item2.X, 420535.884) && Near(pl.Item2.Y, 4172997.845), pl.Item1 + " " + pl.Item2);
            var d = Data(ids[2]);
            Check("Clotoide: datos Re 0, Rs 100, A 60, L 36, PK 0 y suelta", d != null && d.Own && d.Element.Re == 0 && d.Element.Rs == 100 && Near(d.Element.A, 60) && Near(d.Element.Length, 36) && d.Element.Pk == 0 && d.Prev == null && d.Next == null,
                d == null ? "sin datos" : d.Element + " " + d.Prev + " " + d.Next);
            var di = Data(ids[3]);
            Check("Invertida: Re −100, Rs 0, Az 311,459156", di != null && di.Element.Re == -100 && di.Element.Rs == 0 && Near(di.Element.Azimuth, 311.459156, 1e-5), di == null ? "" : di.Element.ToString());
            var a3 = With(ids[4], e => Tuple.Create(((Arc)e).Center, ((Arc)e).Radius, ((Arc)e).StartAngle, ((Arc)e).EndAngle));
            Check("Tres puntos: ARC como el programa de referencia (centro 420050/4167947,5, R 72,5, 0,80978 a 2,33181)", NearP(a3.Item1, 420050, 4167947.5) && Near(a3.Item2, 72.5) && Near(a3.Item3, 0.80978357, 1e-6) && Near(a3.Item4, 2.33180908, 1e-6),
                P(a3.Item1) + " " + F(a3.Item2) + " " + F(a3.Item3) + " " + F(a3.Item4));
            var d3 = Data(ids[4]);
            Check("Tres puntos: radio + en los datos (horario)", d3 != null && Near(d3.Element.Radius, 72.5));
            var oc = With(ids[5], e => Tuple.Create(((Arc)e).StartAngle, ((Arc)e).EndAngle));
            Check("Origen y centro: ARC de π/2 a π como el programa de referencia", Near(oc.Item1, Math.PI / 2, 1e-6) && Near(oc.Item2, Math.PI, 1e-6), F(oc.Item1) + " " + F(oc.Item2));
            Check("Datos con su tipo ALIN e INGEMISUR_TCP", With(ids[0], e => CadUtil.XKind(e)) == TraceService.Kind);
        }

        void ArcTangent()
        {
            double y = 4169000;
            var l1 = AddLine(420000, y, 420100, y);
            var l2 = AddLine(420100, y, 420170.710678, y + 70.710678);
            string h1 = l1.Handle.ToString(), h2 = l2.Handle.ToString();
            var s = TraceCurves.ArcTangent(Ref(l1, 420050, y), Ref(l2, 420135, y + 35), TraceCurveBy.Radius, 50);
            List<ObjectId> created;
            string msg = Apply(s, l1, l2, out created);
            Check("Mensaje «Curva R=50 L=…»", msg.StartsWith("Curva R=50", StringComparison.Ordinal), msg);
            Check("Las rectas conservan su manejador (P-3)", l1.Handle.ToString() == h1 && !l1.IsErased && !l2.IsErased);
            Check("Recta 1 recortada en 420079,289", With(l1, e => NearP(((Line)e).EndPoint, 420079.289321881, y)), With(l1, e => P(((Line)e).EndPoint)));
            Check("Recta 2 desde 420114,645 / 4169014,645", With(l2, e => NearP(((Line)e).StartPoint, 420114.644660941, 4169014.64466094)), With(l2, e => P(((Line)e).StartPoint)));
            Check("Una curva nueva", created.Count == 1);
            CheckEntity("curva tangente", created[0], "ARC", 2);
            CheckEntity("recta recortada", l1, "LINE", 3);
            var arc = With(created[0], e => Tuple.Create(((Arc)e).Center, ((Arc)e).StartAngle, ((Arc)e).EndAngle));
            Check("ARC como el programa de referencia: centro 420079,289 / 4169050, de 4,712389 a 5,497787", NearP(arc.Item1, 420079.289321881, 4169050) && Near(arc.Item2, 4.712388981, 1e-6) && Near(arc.Item3, 5.49778714, 1e-6),
                P(arc.Item1) + " " + F(arc.Item2) + " " + F(arc.Item3));
            CheckChain("recta-curva-recta", new[] { l1, created[0], l2 });
            Check("PK de la recta 2 = 118,559 (el programa de referencia)", Near(Data(l2).Element.Pk, 118.559230050961));
            // los manejadores van como 1005
            var codes = With(l1, e => CadUtil.GetXData(e).Select(v => v.TypeCode).ToList());
            Check("Enlaces guardados como manejadores (1005)", codes.Contains(1005), string.Join(",", codes));
        }

        void LineBetween()
        {
            double y = 4168600;
            var a = AddArc(420050, y, 30, 0, Math.PI);
            var b = AddArc(420250, y, 30, 0, Math.PI);
            List<ObjectId> created;
            Apply(TraceCurves.LineBetween(Ref(a, 420050, y + 30), Ref(b, 420250, y + 30)), a, b, out created);
            var aa = With(a, e => Tuple.Create(((Arc)e).StartAngle, ((Arc)e).EndAngle));
            var ba = With(b, e => Tuple.Create(((Arc)e).StartAngle, ((Arc)e).EndAngle));
            Check("Curvas recortadas en π/2 como el programa de referencia (π/2-π y 0-π/2)", Near(aa.Item1, Math.PI / 2, 1e-6) && Near(aa.Item2, Math.PI, 1e-6) && Near(ba.Item1, 0, 1e-6) && Near(ba.Item2, Math.PI / 2, 1e-6),
                F(aa.Item1) + "-" + F(aa.Item2) + " / " + F(ba.Item1) + "-" + F(ba.Item2));
            Check("Recta de 420050/4168630 a 420250/4168630", With(created[0], e => NearP(((Line)e).StartPoint, 420050, y + 30) && NearP(((Line)e).EndPoint, 420250, y + 30)));
            CheckChain("curva-recta-curva", new[] { a, created[0], b });
            Check("Curva 1 recorrida a derechas (radio + en los datos)", Data(a).Element.Radius > 0);
        }

        void ClothoidsLines()
        {
            double y = 4170200;
            var l1 = AddLine(420000, y, 420100, y);
            var l2 = AddLine(420100, y, 420170.710678, y + 70.710678);
            List<ObjectId> created;
            Apply(TraceClothoids.CurveClothoidLines(Ref(l1, 420050, y), Ref(l2, 420135, y + 35), 50, 40, 40), l1, l2, out created);
            Check("C-C-C: clotoide, curva y clotoide", created.Count == 3);
            CheckEntity("C-C-C: clotoide 1", created[0], "LWPOLYLINE", 1);
            CheckEntity("C-C-C: curva", created[1], "ARC", 2);
            Check("C-C-C: clotoide de 33 vértices (L 32)", With(created[0], e => ((Polyline)e).NumberOfVertices) == 33);
            Check("C-C-C: recta 1 recortada en 420062,9916", With(l1, e => NearP(((Line)e).EndPoint, 420062.991607756, y)));
            CheckChain("C-C-C", new[] { l1, created[0], created[1], created[2], l2 });
            var d = Data(created[0]);
            Check("C-C-C: datos de la clotoide 0 → −50, A 40", d != null && d.Element.Re == 0 && d.Element.Rs == -50 && Near(d.Element.A, 40));

            y = 4170400;
            l1 = AddLine(420000, y, 420100, y);
            l2 = AddLine(420100, y, 420170.710678, y + 70.710678);
            Apply(TraceClothoids.ClothoidClothoidLines(Ref(l1, 420050, y), Ref(l2, 420135, y + 35), 50), l1, l2, out created);
            Check("C-C: dos clotoides de A 44,311", created.Count == 2 && Near(Data(created[0]).Element.A, 44.3113462784238));
            Check("C-C: recta 1 recortada en 420059,2255", With(l1, e => NearP(((Line)e).EndPoint, 420059.225482764, y)));
            CheckChain("C-C", new[] { l1, created[0], created[1], l2 });
        }

        void ClothoidsCurves()
        {
            double y = 4170800;
            var a = AddArc(420050, y, 30, 0, Math.PI);
            var b = AddArc(420250, y, 40, 0, Math.PI);
            List<ObjectId> created;
            Apply(TraceClothoids.ClothoidLineClothoid(Ref(a, 420050, y + 30), Ref(b, 420250, y + 40), 25, 30), a, b, out created);
            Check("C-R-C: clotoide, recta y clotoide", created.Count == 3);
            Check("C-R-C: recta de 420058,844/4170831,077 a 420236,782/4170839,919 (el programa de referencia)",
                With(created[1], e => NearP(((Line)e).StartPoint, 420058.843527449, 4170831.07740992) && NearP(((Line)e).EndPoint, 420236.782201101, 4170839.91907133)));
            var aa = With(a, e => ((Arc)e).StartAngle);
            Check("C-R-C: curva 1 desde 1,967667 como el programa de referencia", Near(aa, 1.967667088314, 1e-5), F(aa));
            CheckChain("C-R-C", new[] { a, created[0], created[1], created[2], b });

            y = 4172700;
            var big = AddArc(420100, y, 100, -Math.PI / 2, Math.PI / 2);
            var small = AddArc(420149, y, 50, -Math.PI / 2, Math.PI / 2);
            Apply(TraceClothoids.ClothoidBetweenCurves(Ref(big, 420100 + 100 * Math.Cos(0.5), y + 100 * Math.Sin(0.5)), Ref(small, 420149 + 50 * Math.Cos(-0.8), y + 50 * Math.Sin(-0.8))), big, small, out created);
            var d = Data(created[0]);
            Check("Clotoide entre dos curvas: 100 → 50, A 70,137 (tolerancia de el programa de referencia)", d != null && d.Element.Re == 100 && d.Element.Rs == 50 && Near(d.Element.A, 70.1374789747376), d == null ? "" : d.Element.ToString());
            Check("Clotoide entre dos curvas: 51 vértices (L 49,19)", With(created[0], e => ((Polyline)e).NumberOfVertices) == 51);
            CheckChain("clotoide entre dos curvas", new[] { big, created[0], small });

            y = 4171000;
            a = AddArc(420050, y, 30, 0, Math.PI);
            b = AddArc(420160, y, 40, 0, Math.PI);
            Apply(TraceClothoids.ClothoidClothoidCurves(Ref(a, 420050, y + 30), Ref(b, 420160, y + 40)), a, b, out created);
            Check("C-C entre curvas: dos clotoides encadenadas", created.Count == 2);
            CheckChain("C-C entre curvas", new[] { a, created[0], created[1], b });
        }

        void ClothoidsTangent()
        {
            double y = 4172300;
            var l = AddLine(420000, y, 420200, y);
            var c = AddArc(420150, y + 51, 50, Math.PI, 2 * Math.PI);
            List<ObjectId> created;
            Apply(TraceClothoids.ClothoidLineCurve(Ref(l, 420090, y), Ref(c, 420150, y + 1)), l, c, out created);
            Check("Tangente a recta y curva: recta recortada en 420132,713 (tolerancia de el programa de referencia)", With(l, e => NearP(((Line)e).EndPoint, 420132.713103888, y, 2e-3)), With(l, e => P(((Line)e).EndPoint)));
            CheckChain("recta-clotoide-curva", new[] { l, created[0], c });

            y = 4172000;
            l = AddLine(420000, y, 420100, y);
            Apply(TraceClothoids.ClothoidLineEndPoint(Ref(l, 420090, y), 420160, y + 20), l, ObjectId.Null, out created);
            var pl = With(created[0], e => ((Polyline)e).GetPoint2dAt(((Polyline)e).NumberOfVertices - 1));
            Check("Tangente a recta y punto: termina en el punto", Near(pl.X, 420160, 1e-6) && Near(pl.Y, y + 20, 1e-6), pl.ToString());
            var d = Data(created[0]);
            Check("Tangente a recta y punto: Rs −33,898, A 47,293, suelta", d != null && Near(d.Element.Rs, -33.8979226356232) && Near(d.Element.A, 47.2931075385431) && d.Prev == null && d.Next == null);
            Check("Tangente a recta y punto: la recta no cambia ni se agrupa (como el programa de referencia)", With(l, e => NearP(((Line)e).EndPoint, 420100, y)) && Data(l) == null);
        }

        void NoModify()
        {
            double y = 4175000;
            var l1 = AddLine(420000, y, 420100, y);
            var l2 = AddLine(420100, y, 420170.710678, y + 70.710678);
            List<ObjectId> created;
            string msg = Apply(TraceCurves.ArcTangent(Ref(l1, 420050, y), Ref(l2, 420135, y + 35), TraceCurveBy.Radius, 50), l1, l2, out created,
                new TraceConfig { ModifyReferences = false });
            Check("Sin modificar: las rectas siguen enteras y sin datos", With(l1, e => NearP(((Line)e).EndPoint, 420100, y)) && Data(l1) == null && Data(l2) == null, msg);
            Check("Sin modificar: la curva se dibuja suelta", created.Count == 1 && Data(created[0]).Prev == null && Data(created[0]).Next == null);
            var c2 = new TraceConfig { ByLayer = true, Layer = "PRB-ALIN" };
            var ids = TraceCommands.RunDraw(_db, new[] { TraceBuild.Line(0, 0, 0, 10) }, c2);
            Check("Color por capa y otra capa", With(ids[0], e => e.ColorIndex == 256 && e.Layer == "PRB-ALIN"));
        }

        void Busy()
        {
            // una curva tangente deja l1 → arco → l2; otra construcción que pida unir el final de l1 no la modifica
            double y = 4176000;
            var l1 = AddLine(420000, y, 420100, y);
            var l2 = AddLine(420100, y, 420170.710678, y + 70.710678);
            List<ObjectId> created;
            Apply(TraceCurves.ArcTangent(Ref(l1, 420050, y), Ref(l2, 420135, y + 35), TraceCurveBy.Radius, 50), l1, l2, out created);
            var before = With(l1, e => ((Line)e).EndPoint);
            var l3 = AddLine(420050, y - 100, 420050, y + 100);
            string msg = Apply(TraceCurves.ArcTangent(Ref(l1, 420020, y), Ref(l3, 420050, y + 50), TraceCurveBy.Radius, 10), l1, l3, out created);
            Check("Extremo ya unido: se avisa y no se tocan las referencias", msg.Contains("ya está unida") && With(l1, e => ((Line)e).EndPoint) == before && Data(l3) == null, msg);
        }

        void el programa de referencia()
        {
            string src = Path.Combine(_src, "paso0_056.dwg");
            if (!File.Exists(src)) { Line("OMITIDO No está ITCP_PRUEBAS25\\alineaciones_056\\paso0_056.dwg (dibujo de el programa de referencia)."); return; }
            string copy = Path.Combine(_out, "pr056_paso0_copia.dwg");
            File.Copy(src, copy, true);
            using (var side = new Database(false, true))
            {
                side.ReadDwgFile(copy, FileOpenMode.OpenForReadAndAllShare, true, "");
                side.CloseInput(true);
                int lines = 0, arcs = 0, clots = 0, refs = 0;
                ObjectId isoLine = ObjectId.Null, isoArc = ObjectId.Null;
                using (var tr = side.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in CadUtil.ModelSpace(tr, side, OpenMode.ForRead))
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        var d = e == null ? null : TraceService.ReadData(e);
                        if (d == null || d.Own || d.Element == null) continue;
                        if (d.Element.Kind == TraceKind.Line) lines++; else if (d.Element.Kind == TraceKind.Arc) arcs++; else clots++;
                        TraceData dd;
                        if (TraceService.ReadRef(tr, id, Point3d.Origin, out dd) != null) refs++;
                        if (id.Handle.ToString() == "1DE6") isoLine = id;
                        if (id.Handle.ToString() == "1DE7") isoArc = id;
                    }
                    tr.Commit();
                }
                Line("   el programa de referencia: " + lines + " rectas, " + arcs + " curvas y " + clots + " clotoides con XDATA REF; " + refs + " valen como referencia");
                Check("Se leen las rectas, curvas y clotoides de el programa de referencia", lines >= 20 && arcs >= 20 && clots >= 14, lines + "/" + arcs + "/" + clots);
                Check("Las rectas y curvas de el programa de referencia valen como referencias", refs == lines + arcs, refs + " de " + (lines + arcs));
                // la curva aislada de el programa de referencia (sentido −1) se lee horaria con su geometría
                using (var tr = side.TransactionManager.StartOpenCloseTransaction())
                {
                    var d = TraceService.ReadData(tr.GetObject(isoArc, OpenMode.ForRead));
                    Check("Curva aislada de el programa de referencia (sentido −1): Az 0, R +50, L 40 desde 420400/4173000",
                        d != null && Near(d.Element.Radius, 50) && Near(d.Element.Length, 40) && Near(d.Element.X, 420400) && Near(d.Element.Y, 4173000) && Math.Abs(AxisMath.DiffGon(d.Element.Azimuth, 0)) < 1e-5,
                        d == null ? "" : d.Element.ToString());
                    tr.Commit();
                }
                // curva de R 40 tangente a la recta y a la curva aisladas de el programa de referencia, en la base de datos aparte: pierden el XDATA REF (P-5)
                TraceRef r1, r2;
                using (var tr = side.TransactionManager.StartOpenCloseTransaction())
                {
                    TraceData d;
                    r1 = TraceService.ReadRef(tr, isoLine, new Point3d(420330, 4173030, 0), out d);
                    r2 = TraceService.ReadRef(tr, isoArc, new Point3d(420405, 4173020, 0), out d);
                    tr.Commit();
                }
                var sol = TraceCurves.ArcBetween(r1, r2, 40);
                using (var tr = side.TransactionManager.StartTransaction())
                {
                    List<ObjectId> created;
                    string msg = TraceService.Apply(tr, side, sol, isoLine, isoArc, _cfg, out created);
                    var a = tr.GetObject(isoLine, OpenMode.ForRead);
                    Check("Al recortarlas pierden el XDATA REF y llevan los datos propios (P-5)",
                        a.GetXDataForApplication(TraceService.refApp) == null && CadUtil.XKind(a) == TraceService.Kind && msg.Contains("el programa de referencia"), msg);
                    tr.Commit();
                }
            }
            try { File.Delete(copy); } catch { }
        }

        static int Colours(Bitmap bmp)
        {
            var seen = new HashSet<int>();
            for (int y = 0; y < bmp.Height; y += 3)
                for (int x = 0; x < bmp.Width; x += 3)
                    seen.Add(bmp.GetPixel(x, y).ToArgb());
            return seen.Count;
        }

        void Save(Bitmap bmp, string name, int minColours)
        {
            bmp.Save(Path.Combine(_out, "pr056_" + name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            Check("Cuadro " + name + " pintado", Colours(bmp) >= minColours, bmp.Width + " × " + bmp.Height + ", " + Colours(bmp) + " colores");
        }

        void Interface()
        {
            var draw = Previews.For(typeof(TraceConfig));
            Check("Hay vista previa para la configuración", draw != null);
            foreach (var c in new[] { new TraceConfig(), new TraceConfig { ModifyReferences = false, ByLayer = true } })
                using (var bmp = new Bitmap(314, 455))
                {
                    using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), c);
                    Save(bmp, "config" + (c.ByLayer ? "_capa" : ""), 8);
                }
            for (int i = 0; i < TraceProcedures.All.Length; i++) Check("Icono de la paleta: " + TraceProcedures.All[i][0], TraceProcedures.Demo(i) != null);
            foreach (var st in new[]
            {
                new TraceFormState { Kind = TraceKind.Line, X = 420300, Y = 4173000, Azimuth = 50, Length = 100 },
                new TraceFormState { Kind = TraceKind.Arc, X = 420400, Y = 4173000, Azimuth = 0, Radius = 50, Length = 40 },
                new TraceFormState { Kind = TraceKind.Clothoid, X = 420500, Y = 4173000, Azimuth = 100, Re = 0, Rs = 100, A = 60 },
            })
                using (var f = new TraceElementForm(st))
                using (var bmp = f.Snapshot()) Save(bmp, "dlg_" + st.Kind, 12);
            foreach (var e in new[] { TraceBuild.ArcByLength(420400, 4173000, 0, 50, 40), TraceBuild.Clothoid(420500, 4173000, 100, 0, 100, 60) })
                using (var f = new TraceDetailsForm(e))
                using (var bmp = f.Snapshot()) Save(bmp, "detalles_" + e.Kind, 12);
            var r1 = TraceRef.Arc(420330, 0, 30, 0, Math.PI, 420330, 30); var r2 = TraceRef.Arc(420450, 0, 30, 0, Math.PI, 420450, 30);
            using (var f = new TraceSolutionsForm(TraceCurves.ArcBetweenCandidates(r1, r2, 40), new List<TraceElement> { TraceProcedures.RefElement(r1), TraceProcedures.RefElement(r2) }))
            using (var bmp = f.Snapshot()) Save(bmp, "dlg_soluciones", 12);
            using (var f = new TracePaletteForm(0))
            using (var bmp = f.Snapshot()) Save(bmp, "dlg_paleta", 12);

            // la configuración se guarda y se lee (sección opcional)
            var copy = AppSettings.Clone(new TraceDrawSettings { CurveBy = TraceCurveBy.Sagitta, Config = new TraceConfig { LineColor = 4 } });
            Check("Ajustes de la 056 en config.xml (copia por XML)", copy.CurveBy == TraceCurveBy.Sagitta && copy.Config.LineColor == 4);

            var cmds = TraceProcedures.All.Select(p => p[1]).Concat(new[] { "ITALINDIBUJAR" }).ToList();
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Alineaciones")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }
    }
}
