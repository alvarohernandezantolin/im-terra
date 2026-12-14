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

[assembly: CommandClass(typeof(IMTerra.Cad.TraceEditProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 057 (<c>ITPRUEBA057</c>): ejecuta los <c>Run…</c> de las 13 órdenes de edición y agrupación (sin cuadros ni
    /// clics) con la geometría de §73 y comprueba entidades, manejadores conservados (D-2), capa y colores, datos <c>ALIN</c> con PK y enlaces,
    /// el eje creado y su .EJE, y los grupos de el programa de referencia de una **copia** de <c>paso0_056.dwg</c> (base de datos aparte); pinta los cuadros y
    /// mira el menú, la cinta y la ayuda. Borra el dibujo abierto: se lanza en uno de pruebas. Informe en <c>ITCP_PRUEBA_SALIDA</c>
    /// (<c>pr057_probe.txt</c>).
    /// </summary>
    public class TraceEditProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly double Tan8 = Math.Tan(Math.PI / 8);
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
        static string H(ObjectId id) { return id.Handle.ToString(); }
        static string Hs(IEnumerable<ObjectId> ids) { return string.Join(",", ids.Select(H)); }

        [CommandMethod("ITCP", "ITPRUEBA057", CommandFlags.Modal)]
        public void Run()
        {
            _src = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "";
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr057_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;
            _cfg = AppSettings.Current.Axis.AlignDraw.Config;

            Section("dibujo vacío", EraseAll);
            Section("Borrar (toda la agrupación)", Erase);
            Section("Partir y Unir", SplitJoin);
            Section("Editar: vértice, elemento, borrar, P.K. e invertir", Edit);
            Section("Copiar, Desplazar y Girar", Transform);
            Section("Adaptar a Rectas y Conectar", AdaptConnect);
            Section("Agrupar y Desagrupar", GroupUngroup);
            Section("Sustituir", Substitute);
            Section("Convertir a Eje y Desagrupar un eje", Axis);
            Section("grupos de el programa de referencia (copia de paso0_056.dwg)", el programa de referencia);
            Section("cuadros, menú, cinta y ayuda", Interface);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA057: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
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

        static List<TraceElement> Vertex(double y, double r)
        {
            double t = r * Tan8;
            var l1 = TraceElement.NewLine(420000, y, 100, 100 - t);
            double x1, y1; l1.EndPoint(out x1, out y1);
            var arc = TraceElement.NewArc(x1, y1, 100, -r, r * Math.PI / 4);
            double x2, y2; arc.EndPoint(out x2, out y2);
            var list = new List<TraceElement> { l1, arc, TraceElement.NewLine(x2, y2, 50, 100 - t) };
            TraceFit.AssignPk(list, 0);
            return list;
        }

        List<ObjectId> Draw(IList<TraceElement> els, Database db = null)
        {
            db = db ?? _db;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TraceGroupService.Draw(tr, db, els, _cfg);
                tr.Commit();
                return ids;
            }
        }

        ObjectId DrawOne(TraceElement e) { return Draw(new[] { e })[0]; }

        TraceGroupData Group(ObjectId id, Database db = null) { return TraceEditCommands.Load(db ?? _db, id); }

        bool Exists(ObjectId id) { return !id.IsNull && !id.IsErased; }

        /// <summary>Capa y color de la configuración y datos propios en todas las entidades del grupo.</summary>
        bool Styled(TraceGroupData g, Database db = null)
        {
            db = db ?? _db;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = true;
                for (int i = 0; i < g.Ids.Count; i++)
                {
                    var e = (Entity)tr.GetObject(g.Ids[i], OpenMode.ForRead);
                    ok &= e.Layer == _cfg.Layer && e.ColorIndex == TraceService.ColorFor(g.Group.Elements[i].Kind, _cfg) && CadUtil.XKind(e) == TraceService.Kind;
                }
                tr.Commit();
                return ok;
            }
        }

        bool Continuous(TraceGroupData g) { return TraceGroup.Continuity(g.Group.Elements).Count == 0; }

        static bool PkChain(TraceGroupData g, double pk0)
        {
            double pk = pk0;
            foreach (var e in g.Group.Elements) { if (!Near(e.Pk, pk, 1e-6)) return false; pk += e.Length; }
            return true;
        }

        // ------------------------------------------------------------------ órdenes

        void Erase()
        {
            var ids = Draw(Vertex(4169000, 50));
            int n = TraceEditCommands.RunErase(_db, ids[1]);
            Check("ITALINBORRAR borra los 3 elementos del grupo", n == 3 && ids.All(i => i.IsErased));
        }

        void SplitJoin()
        {
            // §73 A: grupo 1715-1717 (R 52,2625), partir la curva en PK 98,876 sin partir la agrupación
            var ids = Draw(Vertex(4169400, 52.2625185821158));
            Check("Grupo dibujado: 3 elementos enlazados, capa y colores", Group(ids[0]).Ids.Count == 3 && Styled(Group(ids[0])));
            var g0 = Group(ids[1]);
            List<ObjectId> res;
            string msg = TraceEditCommands.RunSplit(_db, ids[1], 98.876 - g0.Group.Elements[1].Pk, false, out res);
            var g = Group(res[0]);
            Check("ITALINPARTIR (N): 4 elementos en un grupo", g.Ids.Count == 4, Hs(g.Ids) + " " + msg);
            Check("Partir conserva la recta, la curva (primera mitad) y la recta (D-2, P-4)", res[0] == ids[0] && res[1] == ids[1] && res[3] == ids[2] && !ids.Contains(res[2]), Hs(res));
            Check("Partir: PK 98,876 de la segunda mitad y PK encadenados", Near(g.Group.Elements[2].Pk, 98.876, 1e-6) && PkChain(g, 0) && Continuous(g) && Styled(g));
            // unir de vuelta
            msg = TraceEditCommands.RunJoin(_db, res[1], res[2], out res);
            g = Group(res[0]);
            Check("ITALINUNIR: «Dos curvas unidas», 3 elementos y la curva conserva su manejador", msg.Contains("Dos curvas unidas") && g.Ids.Count == 3 && res[1] == ids[1] && Continuous(g), msg + " " + Hs(res));
            // con S: dos grupos y la segunda parte conserva su PK
            msg = TraceEditCommands.RunSplit(_db, ids[1], 98.876 - g0.Group.Elements[1].Pk, true, out res);
            var ga = Group(res[0]); var gb = Group(res[3]);
            Check("Partir (S): dos grupos de 2", ga.Ids.Count == 2 && gb.Ids.Count == 2, Hs(ga.Ids) + " | " + Hs(gb.Ids));
            Check("Partir (S): el segundo grupo conserva el PK 98,876", Near(gb.Group.Elements[0].Pk, 98.876, 1e-6), F(gb.Group.Elements[0].Pk));
            // unir el final de un grupo con el inicio del otro: vuelven a ser uno
            msg = TraceEditCommands.RunJoin(_db, res[2], res[1], out res);
            g = Group(res[0]);
            Check("Unir el final de un grupo con el inicio de otro: un grupo de 3", g.Ids.Count == 3 && Continuous(g) && PkChain(g, 0), msg + " " + Hs(g.Ids));
            // errores
            bool threw = false;
            try { TraceEditCommands.RunJoin(_db, res[0], res[1], out res); } catch (TraceException ex) { threw = ex.Message == "Ambos elementos deben ser del mismo tipo"; }
            Check("Unir recta y curva: «Ambos elementos deben ser del mismo tipo»", threw);
        }

        void Edit()
        {
            var ids = Draw(Vertex(4169200, 50));
            List<ObjectId> res;
            // Edición de Curva: A1 40, R 60, A2 0
            string msg = TraceEditCommands.RunEdit(_db, ids[1], g => TraceGroupOps.EditVertex(g.Group, 1, 40, 60, 0), out res);
            var gg = Group(res[0]);
            Check("Edición de Curva (A1 40, R 60, A2 0): recta, clotoide nueva, curva y recta", gg.Ids.Count == 4 && res[0] == ids[0] && res[2] == ids[1] && res[3] == ids[2] && !ids.Contains(res[1]), Hs(res) + " " + msg);
            Check("La clotoide es una LWPOLYLINE roja, todo continuo y con su PK", With(res[1], e => e is Polyline && e.ColorIndex == _cfg.ClothoidColor) && Continuous(gg) && PkChain(gg, 0) && Styled(gg));
            // y vuelta a R 50 sin clotoide: se borra
            TraceEditCommands.RunEdit(_db, ids[1], g => TraceGroupOps.EditVertex(g.Group, 2, 0, 50, 0), out res);
            gg = Group(res[0]);
            Check("Sin clotoide: se borra la polilínea y queda recta-curva-recta", gg.Ids.Count == 3 && res.SequenceEqual(ids) && Near(gg.Group.Elements[0].Length, 100 - 50 * Tan8), Hs(res));
            // editar la recta 1 (L 70): los siguientes se mueven sin deformarse
            TraceEditCommands.RunEdit(_db, ids[0], g => TraceGroupOps.EditElement(g.Group, 0, TraceElement.NewLine(420000, 4169200, 100, 70)), out res);
            gg = Group(res[0]);
            Check("Editar un elemento: los siguientes se trasladan y siguen continuos", Continuous(gg) && Near(gg.Group.Elements[1].X, 420070) && Near(gg.Group.Elements[1].Radius, -50, 1e-9));
            // borrar desde la lista, P.K. e invertir
            TraceEditCommands.RunEdit(_db, ids[0], g => TraceGroupOps.Remove(g.Group, 1), out res);
            gg = Group(res[0]);
            Check("Borrar desde la lista: la curva se borra y la recta 2 llega al final de la 1", gg.Ids.Count == 2 && ids[1].IsErased && Near(gg.Group.Elements[1].X, 420070) && Continuous(gg));
            TraceEditCommands.RunEdit(_db, ids[0], g => { var c = g.Group.Clone(); TraceGroupOps.SetPk(c, 1, 500); var e = new TraceEdit(); for (int i = 0; i < c.Count; i++) e.Add(c.Elements[i], i); return e; }, out res);
            gg = Group(res[0]);
            Check("P.K.: la recta 2 en PK 500", Near(gg.Group.Elements[1].Pk, 500, 1e-9) && Near(gg.Group.StartPk, 430, 1e-9), F(gg.Group.StartPk));
            TraceEditCommands.RunEdit(_db, ids[0], g => { var r = g.Group.Reversed(); var e = new TraceEdit(); for (int i = 0; i < r.Count; i++) e.Add(r.Elements[i], r.Count - 1 - i); return e; }, out res);
            gg = Group(res[0]);
            Check("Invertir: el orden y el sentido cambian y se conservan las entidades", res[0] == ids[2] && res[1] == ids[0] && Math.Abs(AxisMath.DiffGon(gg.Group.Elements[0].Azimuth, 300)) < 1e-6 && Continuous(gg), Hs(res) + " Az " + F(gg.Group.Elements[0].Azimuth));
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

        void Transform()
        {
            var ids = Draw(Vertex(4169000, 50));
            // §73 F: copiar total a 420000, 4168900
            var copy = TraceEditCommands.RunCopy(_db, ids[0], 0, 2, 420000, 4168900, false);
            var gc = Group(copy[0]);
            double cx, cy; gc.Group.Elements[1].Center(out cx, out cy);
            Check("ITALINCOPIAR total: grupo de 3 nuevo, centro 420079,2893 / 4168950, mismos PK", copy.Count == 3 && gc.Ids.Count == 3 && Near(cx, 420079.2893) && Near(cy, 4168950)
                && Near(gc.Group.Elements[2].Pk, Group(ids[0]).Group.Elements[2].Pk, 1e-9) && Styled(gc), F(cx) + " " + F(cy));
            // parcial con las dos líneas de marca (D-7)
            var part = TraceEditCommands.RunCopy(_db, ids[0], 1, 2, 420300, 4168800, true);
            Check("Copia parcial: 2 elementos agrupados y 2 LINE de marca sin datos", part.Count == 4 && Group(part[0]).Ids.Count == 2
                && With(part[2], e => e is Line && string.IsNullOrEmpty(CadUtil.XKind(e))) && With(part[3], e => e is Line && string.IsNullOrEmpty(CadUtil.XKind(e))));
            // desplazar y girar la copia total
            List<ObjectId> res;
            TraceEditCommands.RunMove(_db, copy[1], 420000, 4168500, out res);
            var gm = Group(res[0]);
            gm.Group.Elements[1].Center(out cx, out cy);
            Check("ITALINDESPLAZAR: mismas entidades y centro 420079,2893 / 4168550", res.SequenceEqual(copy) && Near(cx, 420079.2893) && Near(cy, 4168550), F(cx) + " " + F(cy));
            TraceEditCommands.RunRotate(_db, copy[0], 50, out res);
            gm = Group(res[0]);
            double ex, ey; gm.Group.Elements[0].EndPoint(out ex, out ey);
            Check("ITALINGIRAR a 50 (absoluto): azimut 50 alrededor del origen y continuo", res.SequenceEqual(copy) && Math.Abs(AxisMath.DiffGon(gm.Group.Elements[0].Azimuth, 50)) < 1e-6
                && Near(gm.Group.Elements[0].X, 420000) && Near(gm.Group.Elements[0].Y, 4168500) && Continuous(gm), F(ex) + " " + F(ey));
        }

        void AdaptConnect()
        {
            // §73 K: recta-curva R135,327-recta
            var ids = Draw(Vertex(4170000, 135.327));
            List<ObjectId> res;
            string msg = TraceEditCommands.RunAdapt(_db, ids[0], ids[2], out res);
            var g = Group(res[0]);
            double ex, ey; g.Group.Elements[0].EndPoint(out ex, out ey);
            Check("ITALINADAPTAR: dos rectas al vértice 420100 / 4170000, PK 0 y 100, curva borrada", res.Count == 2 && res[0] == ids[0] && res[1] == ids[2] && ids[1].IsErased
                && Near(ex, 420100) && Near(ey, 4170000) && Near(g.Group.Elements[1].Pk, 100, 1e-6), msg);
            // §73 J: curva suelta 1E39 al final de la recta 1DE6
            var arc = DrawOne(TraceBuild.FromCenter(420650, 4173050, 420650, 4173000, 50, false, Math.PI / 2));
            var line = DrawOne(TraceElement.NewLine(420300, 4173000, 50, 100));
            msg = TraceEditCommands.RunConnect(_db, arc, new Point3d(420601, 4173001, 0), line, new Point3d(420369, 4173069, 0), out res);
            var ga = Group(arc);
            double cx, cy; ga.Group.Elements[0].Center(out cx, out cy);
            Check("ITALINCONECTAR: curva invertida, centro 420406,066 / 4173035,3553, mismo manejador y sin agrupar", res[0] == arc && ga.Ids.Count == 1 && ga.Group.Elements[0].Radius > 0
                && Near(cx, 420406.066) && Near(cy, 4173035.3553), F(cx) + " " + F(cy) + " " + msg);
        }

        void GroupUngroup()
        {
            double r = 27.20776542595 / Tan8;
            var v = Vertex(4169800, r);
            var l171F = DrawOne(v[0]); var a1720 = DrawOne(v[1]); var l1721 = DrawOne(v[2]);
            var far = DrawOne(TraceElement.NewArc(421000, 4169800, 0, 50, 50));
            TraceChain chain; List<ObjectId> res;
            string msg = TraceEditCommands.RunGroup(_db, new[] { l1721, l171F, a1720, far }, 420170.7107, 4169870.7107, 1000, out chain, out res);
            var g = Group(l1721);
            Check("ITALINAGRUPAR: «3 Elementos agrupados / Longitud total 197.174»", msg.Contains("3 Elementos agrupados\nLongitud total 197.174"), msg);
            Check("Agrupar: orden 1721-1720-171F, mismas entidades, invertidas, PK 1000; 1072,792; 1124,381", g.Ids.SequenceEqual(new[] { l1721, a1720, l171F })
                && Near(g.Group.Elements[1].Pk, 1072.79223457405, 1e-6) && Near(g.Group.Elements[2].Pk, 1124.3813924511, 1e-6) && Math.Abs(AxisMath.DiffGon(g.Group.Elements[0].Azimuth, 250)) < 1e-6 && Styled(g), Hs(g.Ids));
            Check("Agrupar: la curva lejana queda suelta, con su motivo", Exists(far) && Group(far).Ids.Count == 1 && chain.Rejected.Count == 1 && chain.Rejected[0].Message == "Hay elementos que no son conecutivos");
            // desagrupar los designados: la curva sale y quedan dos sueltas... y Todos
            int n = TraceEditCommands.RunUngroup(_db, l1721, new[] { a1720 });
            Check("ITALINDESAGRUPAR (Seleccionar la curva): 3 sueltos, cada uno con su manejador", n == 1 && Group(l1721).Ids.Count == 1 && Group(l171F).Ids.Count == 1 && Group(a1720).Ids.Count == 1);
            TraceEditCommands.RunGroup(_db, new[] { l1721, l171F, a1720 }, 420170.7107, 4169870.7107, 1000, out chain, out res);
            n = TraceEditCommands.RunUngroup(_db, l1721, null);
            var gu = Group(a1720);
            Check("Desagrupar (Todos): 3 independientes, mismos manejadores y PK 0", n == 3 && gu.Ids.Count == 1 && Near(gu.Group.Elements[0].Pk, 0, 1e-12) && Group(l1721).Ids.Count == 1);
        }

        void Substitute()
        {
            var dest = Draw(Vertex(4171000, 50));
            var g = Group(dest[0]);
            TraceElement a, b;
            TraceGroupOps.Split(g.Group.Elements[1], 10, out a, out b);
            var tramo = new List<TraceElement> { a, b };
            TraceGroupOps.Translate(tramo, 500, 300);
            var ins = Draw(tramo);
            List<ObjectId> res;
            string msg = TraceEditCommands.RunSubstitute(_db, ins[0], dest[2], new Point3d(420079, 4171001, 0), out res);
            var gd = Group(dest[0]);
            Check("ITALINSUSTITUIR: la curva se cambia por el tramo, que vuelve a su sitio con sus entidades", gd.Ids.SequenceEqual(new[] { dest[0], ins[0], ins[1], dest[2] }) && dest[1].IsErased
                && Continuous(gd) && PkChain(gd, 0) && Near(gd.Group.Elements[1].X, 420079.2893), msg + " " + Hs(gd.Ids));
        }

        void Axis()
        {
            var ids = Draw(Vertex(4169000, 50));
            var g = Group(ids[0]);
            string path = Path.Combine(_out, "pr057_eje.EJE");
            if (File.Exists(path)) File.Delete(path);
            ObjectId axisId;
            string msg = TraceEditCommands.RunToAxis(_db, g.Ids, g.Group.Elements, "Eje1", 0, 80, "Carretera general", path, out axisId);
            Check("ITALINEJE: «3 Alineaciones convertidas a eje. Longitud total 197.849» y los elementos borrados", msg.StartsWith("3 Alineaciones convertidas a eje. Longitud total 197.849") && ids.All(i => i.IsErased), msg);
            PlanAxis axis = null; string w = null;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                axis = AxisService.Load(tr, axisId, out w);
                Check("El eje está en la capa EJE y lo lee ITEJEINFO (AxisService.Load)", ((Entity)tr.GetObject(axisId, OpenMode.ForRead)).Layer == AppSettings.Current.Axis.Convert.Layer && axis.Elements.Count == 3 && Near(axis.Length, 197.849), w);
                tr.Commit();
            }
            Check("El .EJE existe y lo lee ITEJEIMPORTAR (AxisEje.Read) con los nodos de §73", File.Exists(path) && NodesOk(EjeFile.Read(path)) && AxisEje.Read(path).Elements.Count == 3);
            // desagrupar el eje: sus elementos agrupados con sus PK y el eje borrado
            var back = TraceEditCommands.RunFromAxis(_db, axisId, out w);
            var gb = Group(back[0]);
            Check("ITALINDESAGRUPAR un eje: «3 elementos creados» agrupados y el eje borrado", back.Count == 3 && gb.Ids.Count == 3 && axisId.IsErased && Near(gb.Group.Elements[2].Pk, 118.55923005, 1e-3) && Styled(gb));
            // eje con una clotoide entre radios (P-1): se crea y se lee; el .EJE no se escribe
            var o1 = TraceElement.NewArc(420000, 4175000, 100, 100, 30);
            double x, y; o1.EndPoint(out x, out y);
            var o2 = TraceElement.NewClothoid(x, y, o1.EndAzimuth, 100, 50, 70);
            var oids = Draw(new[] { o1, o2 });
            string opath = Path.Combine(_out, "pr057_ovoide.EJE");
            if (File.Exists(opath)) File.Delete(opath);
            msg = TraceEditCommands.RunToAxis(_db, oids, Group(oids[0]).Group.Elements, "Ovoide", 0, 80, "", opath, out axisId);
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var ax = AxisService.Load(tr, axisId, out w);
                Check("Eje con clotoide entre radios: se guarda y se lee (R 50, R2 100)", ax.Elements.Count == 2 && ax.Elements[1].IsBetweenRadii && Near(ax.Elements[1].Radius, 50) && Near(ax.Elements[1].Radius2, 100, 1e-6), ax.Elements.Count > 1 ? F(ax.Elements[1].Radius2) : "");
                double ex1, ey1, ex2, ey2; ax.Elements[1].EndPoint(out ex1, out ey1); o2.EndPoint(out ex2, out ey2);
                Check("…con el mismo final que la clotoide", Near(ex1, ex2, 1e-6) && Near(ey1, ey2, 1e-6));
                tr.Commit();
            }
            PlanAxis oread = File.Exists(opath) ? AxisEje.Read(opath) : null;
            Check("…y su .EJE se escribe como el programa de referencia (A y radio del final) y se vuelve a leer igual", oread != null && oread.Elements.Count == 2 && oread.Elements[1].IsBetweenRadii
                && Near(oread.Elements[1].Radius2, 100, 1e-6) && oread.Issues.Count == 0, msg);
        }

        static bool NodesOk(EjeDocument doc)
        {
            var exp = new[] {
                new[] { 0.0, 420000.0, 4169000.0, 100.0, 0.0 }, new[] { 79.28932188, 420079.28932191, 4169000.0, 100.0, -50.0 },
                new[] { 118.55923005, 420114.64466094, 4169014.64466094, 50.0, 0.0 }, new[] { 197.84855176, 420170.710678, 4169070.710678, 50.0, 0.0 } };
            if (doc.Elements.Count != 4) return false;
            for (int i = 0; i < 4; i++)
            {
                var n = doc.Elements[i];
                if (!Near(n.Pk, exp[i][0]) || !Near(n.X, exp[i][1]) || !Near(n.Y, exp[i][2]) || Math.Abs(AxisMath.DiffGon(n.Azimuth, exp[i][3])) > 1e-5 || !Near(n.Radius, exp[i][4], 1e-6)) return false;
            }
            return true;
        }

        void el programa de referencia()
        {
            string src = Path.Combine(_src, "alineaciones_056", "paso0_056.dwg");
            if (!File.Exists(src)) { Line("OMITIDO No está ITCP_PRUEBAS25\\alineaciones_056\\paso0_056.dwg (dibujo de el programa de referencia)."); return; }
            string copy = Path.Combine(_out, "pr057_paso0_copia.dwg");
            File.Copy(src, copy, true);
            using (var side = new Database(false, true))
            {
                side.ReadDwgFile(copy, FileOpenMode.OpenForReadAndAllShare, true, "");
                side.CloseInput(true);
                Func<string, ObjectId> id = h => { ObjectId o; TraceService.TryId(side, h, out o); return o; };
                // §73 A: el grupo 1715-1717 de el programa de referencia
                var g = Group(id("1716"), side);
                Check("Grupo de el programa de referencia-1717 leído por sus enlaces (XDATA REF)", g != null && g.Ids.Count == 3 && g.Anyref && Near(g.Group.Elements[1].Pk, 78.3521559991641, 1e-6), g == null ? "" : Hs(g.Ids));
                List<ObjectId> res;
                string msg = TraceEditCommands.RunSplit(side, id("1716"), 98.876 - 78.3521559991641, false, out res);
                var gs = Group(res[0], side);
                bool noMdt;
                using (var tr = side.TransactionManager.StartOpenCloseTransaction())
                {
                    noMdt = gs.Ids.All(i => tr.GetObject(i, OpenMode.ForRead).GetXDataForApplication(TraceService.refApp) == null);
                    tr.Commit();
                }
                Check("Partir un grupo de el programa de referencia: 4 elementos, mismos manejadores 1715/1716/1717, sin XDATA REF y con aviso", gs.Ids.Count == 4 && H(res[0]) == "1715" && H(res[1]) == "1716" && H(res[3]) == "1717"
                    && noMdt && msg.Contains("el programa de referencia") && Near(gs.Group.Elements[2].Pk, 98.876, 1e-6), Hs(gs.Ids));
                // C-C-C de el programa de referencia (clotoides POLYLINE): editar el vértice; las POLYLINE se sustituyen y los enlaces se rehacen
                var gc = Group(id("172A"), side);
                int arcIdx = gc == null ? -1 : gc.Group.Elements.FindIndex(e => e.Kind == TraceKind.Arc);
                Check("Grupo C-C-C de el programa de referencia leído (recta, clotoide, curva, clotoide, recta)", gc != null && gc.Ids.Count == 5 && arcIdx == 2, gc == null ? "" : Hs(gc.Ids));
                if (gc != null && arcIdx == 2)
                {
                    TraceEditCommands.RunEdit(side, gc.Ids[2], x => TraceGroupOps.EditVertex(x.Group, 2, 30, 50, 30), out res);
                    var ge = Group(res[0], side);
                    Check("Edición de Curva en el C-C-C de el programa de referencia (A 30/30): 5 elementos continuos, rectas y curva con su manejador", ge.Ids.Count == 5 && res[0] == gc.Ids[0] && res[2] == gc.Ids[2] && res[4] == gc.Ids[4]
                        && TraceGroup.Continuity(ge.Group.Elements).Count == 0 && Near(ge.Group.Elements[1].A, 30, 1e-9), Hs(res));
                }
            }
            try { File.Delete(copy); } catch { }
        }

        // ------------------------------------------------------------------ interfaz

        void Save(Bitmap bmp, string name, int minColors)
        {
            string f = Path.Combine(_out, "pr057_" + name + ".png");
            bmp.Save(f, System.Drawing.Imaging.ImageFormat.Png);
            var colors = new HashSet<int>();
            for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
            Check("Cuadro pintado: " + name, colors.Count >= minColors, colors.Count + " colores");
        }

        void Interface()
        {
            var g = new TraceGroup(Vertex(4169000, 50));
            using (var f = new TraceGroupForm(g, 1)) using (var bmp = f.Snapshot()) Save(bmp, "dlg_alineaciones", 12);
            using (var f = new TraceCurveForm(g, 1)) using (var bmp = f.Snapshot()) Save(bmp, "dlg_edicion_curva", 12);
            var e = g.Elements[1];
            using (var f = new TraceElementForm(new TraceFormState { Kind = e.Kind, X = e.X, Y = e.Y, Azimuth = e.Azimuth, Radius = e.Radius, Length = e.Length }, true, true))
            using (var bmp = f.Snapshot()) Save(bmp, "dlg_curva_ag", 12);
            using (var f = new TraceAxisForm("Eje1", 0, 197.849, 80, "Carretera general", true)) using (var bmp = f.Snapshot()) Save(bmp, "dlg_convertir_eje", 6);
            var broken = g.Clone(); broken.Elements[2].X += 0.5;
            using (var f = new TraceJointsForm(TraceGroup.Continuity(broken.Elements), "No todos los elementos seleccionados se pueden incluir en el eje ¿Quiere continuar?"))
            using (var bmp = f.Snapshot()) Save(bmp, "dlg_continuidad", 6);

            var cmds = new[] { "ITALINMODIFICAR", "ITALINBORRAR", "ITALINPARTIR", "ITALINUNIR", "ITALINCOPIAR", "ITALINDESPLAZAR", "ITALINGIRAR", "ITALINSUSTITUIR",
                "ITALINADAPTAR", "ITALINCONECTAR", "ITALINAGRUPAR", "ITALINDESAGRUPAR", "ITALINEJE" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Alineaciones")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }
    }
}
