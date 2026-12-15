using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.TraceEditCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Alineaciones ▸ Edición y agrupación (spec 057): Editar, Borrar, Partir, Unir, Copiar, Desplazar, Girar, Sustituir, Adaptar a Rectas,
    /// Conectar, Agrupar, Desagrupar y Convertir a Eje. La geometría está en el núcleo (<see cref="TraceGroupOps"/>, <see cref="TraceAxis"/>);
    /// aquí se designa, se pregunta como el programa de referencia (<c>alin.msg</c> 9-19) y se aplica en una transacción (<see cref="TraceGroupService"/>), así
    /// que un solo <c>U</c> deshace cada orden. Cada orden tiene un <c>Run…</c> sin preguntas que usa también la sonda <c>ITPRUEBA057</c>.
    /// </summary>
    public class TraceEditCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string NotTrace = "La entidad seleccionada no es un elemento de trazado";
        const string TraceTypes = "LINE,ARC,LWPOLYLINE,POLYLINE";
        static TraceConfig Cfg { get { return AppSettings.Current.Axis.AlignDraw.Config; } }

        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is TraceException || ex is InvalidOperationException || ex is ArgumentException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        // ------------------------------------------------------------- lectura y aplicación

        /// <summary>La agrupación del elemento (null si no es un elemento de trazado).</summary>
        internal static TraceGroupData Load(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var g = TraceGroupService.Read(tr, db, id);
                tr.Commit();
                return g;
            }
        }

        static string Done(string msg, bool refData, IEnumerable<string> warnings = null)
        {
            var parts = new List<string>();
            if (warnings != null) parts.AddRange(warnings.Select(w => "** " + w));
            if (!string.IsNullOrEmpty(msg)) parts.Add(msg);
            if (refData) parts.Add("Se han quitado los datos de el programa de referencia (XDATA REF) de los elementos modificados: ahora llevan los de IM-Terra.");
            return string.Join("\n", parts);
        }

        /// <summary>Aplica una operación sobre la agrupación del elemento <paramref name="id"/> y devuelve el mensaje.</summary>
        internal static string RunEdit(Database db, ObjectId id, Func<TraceGroupData, TraceEdit> op, out List<ObjectId> result)
        {
            var g = Load(db, id);
            if (g == null) throw new TraceException(NotTrace);
            var ed = op(g);
            bool refData;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                result = TraceGroupService.Apply(tr, db, g.Ids, ed, Cfg, out refData);
                tr.Commit();
            }
            return Done(ed.Message, refData, g.Warnings);
        }

        static TraceEdit Same(TraceGroup g)
        {
            var ed = new TraceEdit();
            for (int i = 0; i < g.Count; i++) ed.Add(g.Elements[i], i);
            return ed;
        }

        // ------------------------------------------------------------- designación (RF-12)

        /// <summary>Designa un elemento de trazado con un clic; repite si no lo es. false si se cancela.</summary>
        static bool PickElement(string msg, out ObjectId id, out Point3d pick)
        {
            id = ObjectId.Null; pick = Point3d.Origin;
            var ed = CadUtil.Ed;
            while (true)
            {
                var res = ed.GetEntity(new PromptEntityOptions("\n" + msg));
                if (res.Status != PromptStatus.OK) return false;
                pick = res.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem);
                id = res.ObjectId;
                using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    bool ok = TraceGroupService.Data(tr, id) != null;
                    tr.Commit();
                    if (ok) return true;
                }
                CadUtil.Msg(NotTrace);
            }
        }

        /// <summary>Punto o palabra clave: 1 = punto, 2 = palabra clave, 0 = cancelado.</summary>
        static int PointOrKeyword(string msg, string keyword, out Point3d p)
        {
            var o = new PromptPointOptions("\n" + msg) { AllowNone = false };
            o.Keywords.Add(keyword);
            var r = CadUtil.Ed.GetPoint(o);
            p = Point3d.Origin;
            if (r.Status == PromptStatus.Keyword) return 2;
            if (r.Status != PromptStatus.OK) return 0;
            p = r.Value.TransformBy(CadUtil.Ed.CurrentUserCoordinateSystem);
            return 1;
        }

        static double D2(double x1, double y1, double x2, double y2) { return (x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2); }

        /// <summary>true si el punto está más cerca del final que del inicio de los elementos (en orden).</summary>
        static bool NearEnd(IList<TraceElement> els, Point3d p)
        {
            var l = els[els.Count - 1];
            double ex, ey; l.EndPoint(out ex, out ey);
            return D2(ex, ey, p.X, p.Y) < D2(els[0].X, els[0].Y, p.X, p.Y);
        }

        /// <summary>«Referencia»: el extremo del elemento designado más próximo a la designación, con su azimut (D-6).</summary>
        static bool PickReference(out double x, out double y, out double az)
        {
            x = y = az = 0;
            ObjectId id; Point3d p;
            if (!PickElement("Seleccione elemento:", out id, out p)) return false;
            var g = Load(CadUtil.Doc.Database, id);
            var e = g.Group.Elements[g.Picked];
            Reference(e, p, out x, out y, out az);
            return true;
        }

        internal static void Reference(TraceElement e, Point3d p, out double x, out double y, out double az)
        {
            double ex, ey; e.EndPoint(out ex, out ey);
            if (D2(ex, ey, p.X, p.Y) < D2(e.X, e.Y, p.X, p.Y)) { x = ex; y = ey; az = e.EndAzimuth; }
            else { x = e.X; y = e.Y; az = e.Azimuth; }
        }

        // ------------------------------------------------------------- Borrar (RF-15)

        internal static int RunErase(Database db, ObjectId id)
        {
            var g = Load(db, id);
            if (g == null) throw new TraceException(NotTrace);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var i in g.Ids) tr.GetObject(i, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            return g.Ids.Count;
        }

        [CommandMethod("ITCP", "ITALINBORRAR", CommandFlags.Modal)]
        public void EraseCmd()
        {
            try
            {
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione elemento:", out id, out p)) return;
                int n = RunErase(CadUtil.Doc.Database, id);
                CadUtil.Msg(n + (n == 1 ? " elemento borrado" : " elementos borrados (toda la agrupación)"));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Partir y Unir (RF-14)

        /// <summary>Parte el elemento a la distancia <paramref name="s"/> de su inicio; con <paramref name="breakGroup"/>, también la agrupación.</summary>
        internal static string RunSplit(Database db, ObjectId id, double s, bool breakGroup, out List<ObjectId> result)
        {
            return RunEdit(db, id, g => TraceGroupOps.SplitGroup(g.Group, g.Picked, s, breakGroup), out result);
        }

        [CommandMethod("ITCP", "ITALINPARTIR", CommandFlags.Modal)]
        public void SplitCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione elemento:", out id, out p)) return;
                var g = Load(db, id);
                var e = g.Group.Elements[g.Picked];
                double s;
                string key = g.Grouped ? "pK" : "Longitud";
                int r = PointOrKeyword(g.Grouped ? "Punto de Corte <Punto>/pK: " : "Punto de Corte <Punto>/Longitud: ", key, out p);
                if (r == 0) return;
                if (r == 1) s = TraceGroupOps.Project(e, p.X, p.Y);
                else if (g.Grouped)
                {
                    CadUtil.Msg("PK Inicial = " + e.Pk.ToString("0.000", Inv) + ", PK Final = " + e.EndPk.ToString("0.000", Inv));
                    double pk;
                    if (!Prompts.Double("Partir en PK :", (e.Pk + e.EndPk) / 2, out pk)) return;
                    s = pk - e.Pk;
                }
                else
                {
                    CadUtil.Msg("Longitud = " + e.Length.ToString("0.000", Inv));
                    if (!Prompts.Double("Partir en longitud :", e.Length / 2, out s)) return;
                }
                bool brk = g.Grouped && Prompts.YesNo("Elemento partido. ¿Partir agrupacion", true);
                List<ObjectId> res;
                CadUtil.Msg(RunSplit(db, id, s, brk, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Une dos elementos (RF-3): del mismo grupo y consecutivos, o el último de un grupo con el primero de otro (los grupos se juntan).</summary>
        internal static string RunJoin(Database db, ObjectId ida, ObjectId idb, out List<ObjectId> result)
        {
            if (ida == idb) throw new TraceException("Ambos elementos deben ser distintos");
            var ga = Load(db, ida); var gb = Load(db, idb);
            if (ga == null || gb == null) throw new TraceException(NotTrace);
            string msg;
            var ea = ga.Group.Elements[ga.Picked]; var eb = gb.Group.Elements[gb.Picked];
            var joined = TraceGroupOps.Join(ea, eb, out msg);
            // orden: el que acaba donde empieza el otro va primero
            double ax, ay; ea.EndPoint(out ax, out ay);
            bool aFirst = D2(ax, ay, eb.X, eb.Y) <= TraceFit.Tol * TraceFit.Tol;
            var g1 = aFirst ? ga : gb; var g2 = aFirst ? gb : ga;
            var ed = new TraceEdit { Message = msg };
            var inputs = new List<ObjectId>();
            bool same = ga.Ids.Contains(idb);
            if (same)
            {
                int i1 = g1.Picked, i2 = g1.Ids.IndexOf(g2.Ids[g2.Picked]);
                if (i2 != i1 + 1) throw new TraceException("Los elementos no son consecutivos en la agrupación");
                inputs.AddRange(g1.Ids);
                for (int k = 0; k < g1.Group.Count; k++)
                {
                    if (k == i2) continue;
                    ed.Add(k == i1 ? joined : g1.Group.Elements[k].Clone(), k);
                }
            }
            else
            {
                if (g1.Picked != g1.Group.Count - 1 || g2.Picked != 0)
                    throw new TraceException("Para unir elementos de dos agrupaciones deben ser el final de una y el inicio de la otra");
                inputs.AddRange(g1.Ids); inputs.AddRange(g2.Ids);
                for (int k = 0; k < g1.Group.Count; k++) ed.Add(k == g1.Picked ? joined : g1.Group.Elements[k].Clone(), k);
                for (int k = 1; k < g2.Group.Count; k++) ed.Add(g2.Group.Elements[k].Clone(), g1.Ids.Count + k);
            }
            TraceFit.AssignPk(ed.Elements, ed.Elements[0].Pk);
            bool refData;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                result = TraceGroupService.Apply(tr, db, inputs, ed, Cfg, out refData);
                tr.Commit();
            }
            return Done(msg, refData);
        }

        [CommandMethod("ITCP", "ITALINUNIR", CommandFlags.Modal)]
        public void JoinCmd()
        {
            try
            {
                ObjectId a, b; Point3d p;
                if (!PickElement("Seleccione elemento:", out a, out p)) return;
                if (!PickElement("Seleccione elemento a unir:", out b, out p)) return;
                List<ObjectId> res;
                CadUtil.Msg(RunJoin(CadUtil.Doc.Database, a, b, out res));
            }
            catch (TraceException ex) { CadUtil.Msg("** " + ex.Message); MessageBox.Show(ex.Message, "IM-Terra", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Copiar, Desplazar y Girar (RF-16)

        /// <summary>
        /// Copia la agrupación (o el tramo entre los elementos <paramref name="i"/> y <paramref name="j"/>) con su origen en (x, y), agrupada y con
        /// sus PK; la copia parcial dibuja las dos líneas de marca en la capa actual (D-7). Devuelve las entidades nuevas (las marcas al final).
        /// </summary>
        internal static List<ObjectId> RunCopy(Database db, ObjectId id, int i, int j, double x, double y, bool partial)
        {
            var g = Load(db, id);
            if (g == null) throw new TraceException(NotTrace);
            var copy = partial ? TraceGroupOps.CopyRange(g.Group, i, j) : TraceGroupOps.CopyRange(g.Group, 0, g.Group.Count - 1);
            double ox = copy[0].X, oy = copy[0].Y, oex, oey;
            copy[copy.Count - 1].EndPoint(out oex, out oey);
            TraceGroupOps.Translate(copy, x - ox, y - oy);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TraceGroupService.Draw(tr, db, copy, Cfg);
                if (partial)
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    double cex, cey; copy[copy.Count - 1].EndPoint(out cex, out cey);
                    foreach (var seg in new[] { new[] { ox, oy, copy[0].X, copy[0].Y }, new[] { oex, oey, cex, cey } })
                    {
                        var ln = new Line(new Point3d(seg[0], seg[1], 0), new Point3d(seg[2], seg[3], 0));
                        ln.SetDatabaseDefaults(db);
                        ids.Add(CadUtil.Add(tr, ms, ln));
                    }
                }
                tr.Commit();
                return ids;
            }
        }

        [CommandMethod("ITCP", "ITALINCOPIAR", CommandFlags.Modal)]
        public void CopyCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione un grupo de elementos de trazado:", out id, out p)) return;
                var g = Load(db, id);
                string kind = Prompts.Keyword("Tipo de copia <Total>/Parcial:", "Total", "Total", "Parcial");
                if (kind == null) return;
                int i = 0, j = g.Group.Count - 1;
                bool partial = kind == "Parcial";
                if (partial)
                {
                    ObjectId a, b;
                    if (!PickElement("Seleccione un elemento de la agrupacion:", out a, out p)) return;
                    if (!PickElement("Seleccione otro elemento de la agrupacion:", out b, out p)) return;
                    i = g.Ids.IndexOf(a); j = g.Ids.IndexOf(b);
                    if (i < 0 || j < 0) throw new TraceException("Los elementos deben ser de la agrupación designada");
                }
                double x, y;
                if (!Destination(out x, out y)) return;
                RunCopy(db, id, i, j, x, y, partial);
                CadUtil.Msg((partial ? Math.Abs(j - i) + 1 : g.Group.Count) + " elementos copiados");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>«Seleccione Referencia/&lt;Coordenadas&gt;:»: un punto, o el extremo más próximo de otro elemento.</summary>
        static bool Destination(out double x, out double y)
        {
            x = y = 0;
            Point3d p;
            int r = PointOrKeyword("Seleccione Referencia/<Coordenadas>:", "Referencia", out p);
            if (r == 0) return false;
            if (r == 1) { x = p.X; y = p.Y; return true; }
            double az;
            return PickReference(out x, out y, out az);
        }

        /// <summary>Lleva el origen de la agrupación a (x, y).</summary>
        internal static string RunMove(Database db, ObjectId id, double x, double y, out List<ObjectId> result)
        {
            return RunEdit(db, id, g =>
            {
                var ed = Same(g.Group.Clone());
                TraceGroupOps.Translate(ed.Elements, x - ed.Elements[0].X, y - ed.Elements[0].Y);
                ed.Message = "Agrupación desplazada";
                return ed;
            }, out result);
        }

        [CommandMethod("ITCP", "ITALINDESPLAZAR", CommandFlags.Modal)]
        public void MoveCmd()
        {
            try
            {
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione agrupacion:", out id, out p)) return;
                double x, y;
                if (!Destination(out x, out y)) return;
                List<ObjectId> res;
                CadUtil.Msg(RunMove(CadUtil.Doc.Database, id, x, y, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Gira la agrupación alrededor de su origen hasta que el primer elemento tenga el azimut dado (absoluto).</summary>
        internal static string RunRotate(Database db, ObjectId id, double azimuth, out List<ObjectId> result)
        {
            return RunEdit(db, id, g =>
            {
                var ed = Same(g.Group.Clone());
                TraceGroupOps.RotateTo(ed.Elements, azimuth);
                ed.Message = "Agrupación girada a azimut " + azimuth.ToString("0.####", Inv);
                return ed;
            }, out result);
        }

        [CommandMethod("ITCP", "ITALINGIRAR", CommandFlags.Modal)]
        public void RotateCmd()
        {
            try
            {
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione agrupacion:", out id, out p)) return;
                var g = Load(CadUtil.Doc.Database, id);
                var o = new PromptDoubleOptions("\nSeleccione Referencia/<Azimut>: ") { AllowNone = true, DefaultValue = g.Group.Elements[0].Azimuth, UseDefaultValue = true };
                o.Keywords.Add("Referencia");
                var r = CadUtil.Ed.GetDouble(o);
                double az;
                if (r.Status == PromptStatus.Keyword) { double x, y; if (!PickReference(out x, out y, out az)) return; }
                else if (r.Status == PromptStatus.OK) az = r.Value;
                else return;
                List<ObjectId> res;
                CadUtil.Msg(RunRotate(CadUtil.Doc.Database, id, az, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Sustituir, Adaptar y Conectar (RF-17)

        /// <summary>Sustituye en la agrupación destino, desde el nudo más próximo a <paramref name="pick"/>, el tramo por la agrupación a insertar (P-5).</summary>
        internal static string RunSubstitute(Database db, ObjectId insertId, ObjectId destId, Point3d pick, out List<ObjectId> result)
        {
            var gi = Load(db, insertId); var gd = Load(db, destId);
            if (gi == null || gd == null) throw new TraceException(NotTrace);
            if (gd.Ids.Contains(insertId)) throw new TraceException("La agrupación a insertar y el destino deben ser distintos");
            int node = 0; double best = double.MaxValue;
            for (int k = 0; k <= gd.Group.Count; k++)
            {
                double x, y, az; TraceGroupOps.Node(gd.Group, k, out x, out y, out az);
                double d = D2(x, y, pick.X, pick.Y);
                if (d < best) { best = d; node = k; }
            }
            var ed = TraceGroupOps.Substitute(gd.Group, node, gi.Group.Elements);
            var inputs = new List<ObjectId>(gd.Ids); inputs.AddRange(gi.Ids);
            bool refData;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                result = TraceGroupService.Apply(tr, db, inputs, ed, Cfg, out refData);
                tr.Commit();
            }
            return Done(ed.Message, refData);
        }

        [CommandMethod("ITCP", "ITALINSUSTITUIR", CommandFlags.Modal)]
        public void SubstituteCmd()
        {
            try
            {
                ObjectId a, b; Point3d p, q;
                if (!PickElement("Seleccione la agrupacion a insertar", out a, out p)) return;
                if (!PickElement("Seleccione el destino", out b, out q)) return;
                List<ObjectId> res;
                CadUtil.Msg(RunSubstitute(CadUtil.Doc.Database, a, b, q, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunAdapt(Database db, ObjectId ida, ObjectId idb, out List<ObjectId> result)
        {
            return RunEdit(db, ida, g =>
            {
                int j = g.Ids.IndexOf(idb);
                if (j < 0) throw new TraceException("Seleccione otro elemento de la misma agrupación");
                return TraceGroupOps.AdaptToLines(g.Group, g.Picked, j);
            }, out result);
        }

        [CommandMethod("ITCP", "ITALINADAPTAR", CommandFlags.Modal)]
        public void AdaptCmd()
        {
            try
            {
                var ed = CadUtil.Ed;
                var r = ed.GetEntity(new PromptEntityOptions("\nSeleccione agrupacion o eje"));
                if (r.Status != PromptStatus.OK) return;
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    bool axis = AxisService.IsAxis(tr, r.ObjectId);
                    tr.Commit();
                    if (axis) { CadUtil.Msg("Es un eje: use Adaptar a Recta de Ejes (ITEJERECTA)."); return; }
                }
                if (Load(db, r.ObjectId) == null) { CadUtil.Msg(NotTrace); return; }
                ObjectId b; Point3d p;
                if (!PickElement("Seleccione otro elemento de la agrupacion:", out b, out p)) return;
                List<ObjectId> res;
                CadUtil.Msg(RunAdapt(db, r.ObjectId, b, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Conecta el elemento (o su agrupación) por su extremo más próximo a <paramref name="pickMoving"/> con el extremo del destino más próximo a <paramref name="pickDest"/>.</summary>
        internal static string RunConnect(Database db, ObjectId movingId, Point3d pickMoving, ObjectId destId, Point3d pickDest, out List<ObjectId> result)
        {
            var gd = Load(db, destId);
            if (gd == null) throw new TraceException(NotTrace);
            var dest = gd.Group.Elements[gd.Picked];
            bool toEnd = NearEnd(new[] { dest }, pickDest);
            return RunEdit(db, movingId, g =>
            {
                if (g.Ids.Contains(destId)) throw new TraceException("El elemento destino es de la misma agrupación");
                bool pickedEnd = NearEnd(g.Group.Elements, pickMoving);
                bool reversed = toEnd ? pickedEnd : !pickedEnd;
                var els = TraceGroupOps.Connect(g.Group.Elements, pickedEnd, dest, toEnd);
                var ed = new TraceEdit { Message = "Elemento conectado" };
                for (int k = 0; k < els.Count; k++) ed.Add(els[k], reversed ? els.Count - 1 - k : k);
                return ed;
            }, out result);
        }

        [CommandMethod("ITCP", "ITALINCONECTAR", CommandFlags.Modal)]
        public void ConnectCmd()
        {
            try
            {
                while (true)
                {
                    ObjectId a, b; Point3d p, q;
                    if (!PickElement("Seleccione elemento a conectar:", out a, out p)) return;
                    if (!PickElement("Seleccione elemento destino:", out b, out q)) return;
                    try { List<ObjectId> res; CadUtil.Msg(RunConnect(CadUtil.Doc.Database, a, p, b, q, out res)); }
                    catch (TraceException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Agrupar y Desagrupar (RF-18)

        /// <summary>
        /// Agrupa los elementos desde el origen con el PK inicial (RF-5). Los que no entran quedan sueltos. Devuelve el mensaje y el resultado
        /// del encadenamiento. Los elementos que ya estaban agrupados deben venir con todo su grupo (la orden lo pregunta).
        /// </summary>
        internal static string RunGroup(Database db, IList<ObjectId> ids, double ox, double oy, double pk0, out TraceChain chain, out List<ObjectId> result)
        {
            var els = new List<TraceElement>();
            var inputs = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var d = TraceGroupService.Data(tr, id);
                    if (d == null || inputs.Contains(id)) continue;
                    inputs.Add(id); els.Add(d.Element);
                }
                tr.Commit();
            }
            if (els.Count == 0) throw new TraceException("No hay elementos de trazado en la selección");
            chain = TraceGroupOps.Chain(els, ox, oy, pk0);
            var ed = new TraceEdit();
            for (int k = 0; k < chain.Group.Count; k++) ed.Add(chain.Group.Elements[k], chain.Source[k]);
            bool refData;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                result = TraceGroupService.Apply(tr, db, inputs, ed, Cfg, out refData, true);
                tr.Commit();
            }
            return Done(TraceGroupOps.ChainMessage(chain), refData, chain.Warnings);
        }

        [CommandMethod("ITCP", "ITALINAGRUPAR", CommandFlags.Modal)]
        public void GroupCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var sel = Prompts.Select("Seleccione los elementos a agrupar:", TraceTypes);
                if (sel == null) return;
                var ids = new List<ObjectId>();
                bool anyGrouped = false;
                var groups = new List<TraceGroupData>();
                foreach (var id in sel)
                {
                    var g = Load(db, id);
                    if (g == null) continue;
                    ids.Add(id);
                    if (g.Grouped) { anyGrouped = true; groups.Add(g); }
                }
                if (ids.Count == 0) { CadUtil.Msg("No hay elementos de trazado en la selección"); return; }
                if (anyGrouped)
                {
                    if (Prompts.YesNo("Ha elegido elementos que ya estan agrupados. Quiere incluir todos los elementos del grupo", true))
                    {
                        foreach (var g1 in groups) foreach (var i in g1.Ids) if (!ids.Contains(i)) ids.Add(i);
                    }
                    else
                    {
                        // sin el resto de su grupo: se sueltan antes para no dejar enlaces colgando
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            foreach (var gr in groups) TraceGroupService.Ungroup(tr, db, gr, gr.Ids.Where(ids.Contains).ToList());
                            tr.Commit();
                        }
                    }
                }
                Point3d o;
                if (!Prompts.Point("Seleccione origen:", out o)) return;
                double pk;
                if (!Prompts.Double("PK inicial <0>: ", 0, out pk)) return;
                // primero se calcula, para preguntar antes de cambiar nada
                var els = new List<TraceElement>();
                foreach (var id in ids) { var g = Load(db, id); els.Add(g.Group.Elements[g.Picked]); }
                var test = TraceGroupOps.Chain(els, o.X, o.Y, pk);
                if (test.Rejected.Count > 0)
                {
                    foreach (var r in test.Rejected) CadUtil.Msg("** " + Handle(ids[r.Index]) + ": " + r.Message);
                    if (MessageBox.Show("No todos los elementos seleccionados se pueden agrupar ¿Quiere continuar?", "Agrupar Elementos", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                }
                TraceChain chain; List<ObjectId> res;
                CadUtil.Msg(RunGroup(db, ids, o.X, o.Y, pk, out chain, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        static string Handle(ObjectId id) { return "elemento " + id.Handle; }

        /// <summary>Desagrupa: todos (<paramref name="release"/> null) o los designados. Devuelve el número de elementos sueltos.</summary>
        internal static int RunUngroup(Database db, ObjectId id, ICollection<ObjectId> release)
        {
            var g = Load(db, id);
            if (g == null) throw new TraceException(NotTrace);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int n = TraceGroupService.Ungroup(tr, db, g, release);
                tr.Commit();
                return n;
            }
        }

        /// <summary>*Desagrupar* un eje de IM-Terra (D-8, P-6): dibuja sus elementos agrupados con sus PK y borra el eje.</summary>
        internal static List<ObjectId> RunFromAxis(Database db, ObjectId axisId, out string warning)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var axis = AxisService.Load(tr, axisId, out warning);
                if (axis.Alignments.Count > 0)
                    warning = (warning == null ? "" : warning + "\n") + "El eje tenía " + axis.Alignments.Count + " alineaciones tipadas (fijas, móviles…): se pierden al desagrupar.";
                var g = TraceAxis.FromAxis(axis);
                var ids = TraceGroupService.Draw(tr, db, g.Elements, Cfg);
                tr.GetObject(axisId, OpenMode.ForWrite).Erase();
                tr.Commit();
                return ids;
            }
        }

        [CommandMethod("ITCP", "ITALINDESAGRUPAR", CommandFlags.Modal)]
        public void UngroupCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var r = CadUtil.Ed.GetEntity(new PromptEntityOptions("\nSeleccione alineacion o eje:"));
                if (r.Status != PromptStatus.OK) return;
                bool axis;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { axis = AxisService.IsAxis(tr, r.ObjectId); tr.Commit(); }
                if (axis)
                {
                    string w;
                    var ids = RunFromAxis(db, r.ObjectId, out w);
                    if (!string.IsNullOrEmpty(w)) CadUtil.Msg("** " + w);
                    CadUtil.Msg(ids.Count + " elementos creados");
                    return;
                }
                var g = Load(db, r.ObjectId);
                if (g == null) { CadUtil.Msg(NotTrace); return; }
                if (!g.Grouped) { CadUtil.Msg("El elemento no esta agrupado"); return; }
                string k = Prompts.Keyword("Desagrupar elementos Ninguno/Seleccionar/<Todos>: ", "Todos", "Ninguno", "Seleccionar", "Todos");
                if (k == null || k == "Ninguno") return;
                ICollection<ObjectId> release = null;
                if (k == "Seleccionar")
                {
                    var sel = Prompts.Select("Seleccione los elementos a soltar:", TraceTypes);
                    if (sel == null) return;
                    release = sel.Where(g.Ids.Contains).ToList();
                    if (release.Count == 0) { CadUtil.Msg("Ninguno de los designados es de la agrupación"); return; }
                }
                int n = RunUngroup(db, r.ObjectId, release);
                CadUtil.Msg("Conexiones eliminadas\n" + n + " elementos independientes");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Convertir a Eje (RF-19)

        /// <summary>
        /// Crea el eje de los elementos (ya encadenados y en orden) en la capa de ejes, borra los elementos (D-8) y, si se pide, escribe el
        /// .EJE (una clotoide entre radios no se escribe: P-1). Devuelve el eje y el mensaje.
        /// </summary>
        internal static string RunToAxis(Database db, IList<ObjectId> ids, IList<TraceElement> elements, string name, double startPk, double speed, string category, string ejePath, out ObjectId axisId)
        {
            List<TraceJoint> joints;
            var axis = TraceAxis.ToAxis(elements, name, startPk, speed, category, out joints);
            string note = null;
            if (!string.IsNullOrEmpty(ejePath))
            {
                try { AxisEje.Write(axis, ejePath, true); }
                catch (ArgumentException ex) { note = ex.Message; ejePath = ""; }
            }
            var o = AppSettings.Current.Axis.Convert;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                axisId = AxisService.Create(tr, db, axis, o.Layer, 0, ejePath ?? "", Cfg.Interval);
                foreach (var id in ids) if (!id.IsErased) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            string msg = elements.Count + " Alineaciones convertidas a eje. Longitud total " + axis.Length.ToString("0.000", Inv);
            if (note != null) msg += "\n** " + note;
            return msg;
        }

        [CommandMethod("ITCP", "ITALINEJE", CommandFlags.Modal)]
        public void ToAxisCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione elemento:", out id, out p)) return;
                var g = Load(db, id);
                var ids = new List<ObjectId>(g.Ids);
                List<TraceElement> els = g.Group.Elements;
                double pk0 = g.Group.StartPk;
                if (!g.Grouped)
                {
                    var more = Prompts.SelectOrAll("Seleccione elementos adicionales", TraceTypes);
                    if (more == null) return;
                    var loose = new List<TraceElement> { g.Group.Elements[0] };
                    foreach (var m in more)
                    {
                        if (ids.Contains(m)) continue;
                        var gm = Load(db, m);
                        if (gm == null) continue;
                        if (gm.Grouped) { CadUtil.Msg("** " + Handle(m) + " está agrupado: se omite (convierta su agrupación aparte)"); continue; }
                        ids.Add(m); loose.Add(gm.Group.Elements[0]);
                    }
                    if (loose.Count > 1)
                    {
                        Point3d o;
                        if (!Prompts.Point("Seleccione origen:", out o)) return;
                        var chain = TraceGroupOps.Chain(loose, o.X, o.Y, 0);
                        foreach (var r in chain.Rejected) CadUtil.Msg("** " + Handle(ids[r.Index]) + ": " + r.Message);
                        if (chain.Rejected.Count > 0 && MessageBox.Show("No todos los elementos seleccionados se pueden incluir en el eje\n¿Quiere continuar?", "Convertir a Eje", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                        ids = chain.Source.Select(k => ids[k]).ToList();
                        els = chain.Group.Elements;
                        pk0 = 0;
                    }
                }
                if (els.Count < 2) { CadUtil.Msg("Un eje necesita al menos dos elementos"); return; }
                var joints = TraceGroup.Continuity(els);
                if (joints.Count > 0)
                {
                    bool cont, draw;
                    using (var f = new TraceJointsForm(joints, "No todos los elementos seleccionados se pueden incluir en el eje ¿Quiere continuar?"))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        cont = f.Continue; draw = f.DrawMarks;
                    }
                    if (draw)
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            AxisService.MarkIssues(tr, db, joints.Select(j => new AxisIssue { Pk = j.Pk, X = j.X, Y = j.Y, Message = j.Message }), 1.0);
                            tr.Commit();
                        }
                    if (!cont) return;
                }
                var opt = AppSettings.Current.Axis.Convert;
                double len = els.Sum(e => e.Length);
                string name, cat; double pk, speed; bool export, dimension;
                var dc = AppSettings.Current.Axis.Dimension;
                using (var f = new TraceAxisForm(string.IsNullOrWhiteSpace(opt.Name) ? "Eje1" : opt.Name, pk0, len, opt.Speed, opt.Category, opt.Export, "Convertir a Eje", dc.OnConvert))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    name = f.AxisName; pk = f.StartPk; speed = f.Speed; cat = f.Category; export = f.Export; dimension = f.Dimension;
                }
                opt.Name = name; opt.Speed = speed; opt.Category = cat; opt.Export = export; dc.OnConvert = dimension;
                AppSettings.Save();
                string path = "";
                if (export)
                {
                    string dwg = db.Filename;
                    using (var dlg = new SaveFileDialog { Title = "Fichero de eje", Filter = "Eje de REF (*.EJE)|*.EJE", DefaultExt = "EJE",
                        FileName = string.IsNullOrEmpty(dwg) ? name : Path.GetFileNameWithoutExtension(dwg),
                        InitialDirectory = string.IsNullOrEmpty(dwg) ? "" : Path.GetDirectoryName(dwg) })
                    {
                        if (dlg.ShowDialog() == DialogResult.OK) path = dlg.FileName;
                    }
                }
                ObjectId axisId;
                string made = RunToAxis(db, ids, els, name, pk, speed, cat, path, out axisId);
                CadUtil.Msg(dimension && !axisId.IsNull ? made + "\n" + AxisDimensionService.RunDimension(db, axisId, dc.ToOptions()) : made);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Editar (RF-13)

        [CommandMethod("ITCP", "ITALINMODIFICAR", CommandFlags.Modal)]
        public void EditCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                ObjectId id; Point3d p;
                if (!PickElement("Seleccione elemento:", out id, out p)) return;
                var g = Load(db, id);
                foreach (var w in g.Warnings) CadUtil.Msg("** " + w);
                List<ObjectId> res;
                if (g.Grouped)
                {
                    TraceEdit result;
                    using (var f = new TraceGroupForm(g.Group, g.Picked))
                    {
                        if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                        result = f.Result;
                    }
                    if (result == null) return;
                    CadUtil.Msg(RunEdit(db, id, gg => result, out res));
                    CadUtil.Msg("Agrupación modificada: " + result.Elements.Count + " elementos, longitud " + result.Elements.Sum(e => e.Length).ToString("0.000", Inv));
                    return;
                }
                // suelto: el cuadro de la 056 con Aceptar/Aplicar, que cambia la misma entidad
                var e0 = g.Group.Elements[0];
                var st = new TraceFormState { Kind = e0.Kind, X = e0.X, Y = e0.Y, Azimuth = e0.Azimuth, Length = e0.Length, Radius = e0.Radius, Re = e0.Re, Rs = e0.Rs, A = e0.A };
                while (true)
                {
                    TraceFormAction act;
                    using (var f = new TraceElementForm(st))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        act = f.Action; st = f.State;
                    }
                    Point3d q;
                    switch (act)
                    {
                        case TraceFormAction.Cancel: return;
                        case TraceFormAction.PickOrigin:
                            if (Prompts.Point("Origen: ", out q)) { st.X = q.X; st.Y = q.Y; }
                            break;
                        case TraceFormAction.PickAzimuth:
                            if (Prompts.Point("Punto que da el azimut: ", out q, new Point3d(st.X, st.Y, 0)) && (Math.Abs(q.X - st.X) > 1e-9 || Math.Abs(q.Y - st.Y) > 1e-9))
                                st.Azimuth = AxisMath.AzimuthGon(q.X - st.X, q.Y - st.Y);
                            break;
                        case TraceFormAction.PickLength:
                            if (Prompts.Point("Punto que da la longitud: ", out q, new Point3d(st.X, st.Y, 0)))
                                st.Length = Math.Sqrt((q.X - st.X) * (q.X - st.X) + (q.Y - st.Y) * (q.Y - st.Y));
                            break;
                        default:
                            var ne = st.Build(); ne.Pk = 0;
                            CadUtil.Msg(RunEdit(db, id, gg => TraceGroupOps.EditElement(gg.Group, 0, ne), out res));
                            CadUtil.Msg(TraceCommands.Report(ne));
                            if (act == TraceFormAction.Ok) return;
                            break;
                    }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
