using System;
using System.Collections.Generic;
using System.Globalization;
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

[assembly: CommandClass(typeof(IMTerra.Commands.TraceCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Alineaciones ▸ Dibujo de elementos (spec 056): recta, curva y clotoide aisladas (cuadros), curva por origen y centro y por tres
    /// puntos, curva tangente a dos rectas o curvas, recta entre curvas, las clotoides entre rectas y entre curvas, las clotoides tangentes y
    /// la paleta. La geometría está en el núcleo (<see cref="TraceBuild"/>, <see cref="TraceCurves"/>, <see cref="TraceClothoids"/>); aquí
    /// se designan las referencias, se piden los datos como el programa de referencia (P-6) y se dibuja en una transacción (<see cref="TraceService"/>).
    /// Cada orden tiene un <c>Run…</c> sin preguntas que usa también la sonda <c>ITPRUEBA056</c>.
    /// </summary>
    public class TraceCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static TraceDrawSettings Cfg { get { return AppSettings.Current.Axis.AlignDraw; } }

        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is TraceException || ex is InvalidOperationException || ex is ArgumentException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        // ------------------------------------------------------------- ejecución sin preguntas (también para la sonda)

        /// <summary>Dibuja elementos aislados (sueltos, PK 0).</summary>
        internal static List<ObjectId> RunDraw(Database db, IList<TraceElement> elements, TraceConfig c)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TraceService.Draw(tr, db, elements, c, false);
                tr.Commit();
                return ids;
            }
        }

        /// <summary>Aplica una solución «entre» con sus dos referencias (cualquiera puede ser nula).</summary>
        internal static string RunSolution(Database db, TraceSolution s, ObjectId ref1, ObjectId ref2, TraceConfig c, out List<ObjectId> created)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string msg = TraceService.Apply(tr, db, s, ref1, ref2, c, out created);
                tr.Commit();
                return msg;
            }
        }

        /// <summary>La entidad como referencia (para la sonda y las órdenes); null si no vale.</summary>
        internal static TraceRef Ref(Database db, ObjectId id, Point3d pick)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                TraceData d;
                var r = TraceService.ReadRef(tr, id, pick, out d);
                tr.Commit();
                return r;
            }
        }

        // ------------------------------------------------------------- designación (RF-17)

        enum Want { Any, Line, Curve }

        /// <summary>Designa una recta o una curva con un clic; repite la pregunta si no vale. false si se cancela.</summary>
        static bool PickRef(string msg, Want want, out ObjectId id, out TraceRef r)
        {
            id = ObjectId.Null; r = null;
            var ed = CadUtil.Ed;
            while (true)
            {
                var o = new PromptEntityOptions("\n" + msg);
                var res = ed.GetEntity(o);
                if (res.Status != PromptStatus.OK) return false;
                var pick = res.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem);
                var rr = Ref(CadUtil.Doc.Database, res.ObjectId, pick);
                bool ok = rr != null && (want == Want.Any || (want == Want.Line) == rr.IsLine);
                if (ok) { id = res.ObjectId; r = rr; return true; }
                CadUtil.Msg(want == Want.Line ? "Seleccione una recta" : want == Want.Curve ? "Seleccione una curva" : "Seleccione una recta o una curva");
            }
        }

        static bool Positive(string msg, double def, out double v)
        {
            while (true)
            {
                if (!Prompts.Double(msg + " <" + F(def) + ">: ", def, out v)) return false;
                if (v > 0) return true;
                CadUtil.Msg("El valor debe ser mayor que 0");
            }
        }

        static void Finish(TraceSolution s, ObjectId r1, ObjectId r2)
        {
            List<ObjectId> created;
            CadUtil.Msg(RunSolution(CadUtil.Doc.Database, s, r1, r2, Cfg.Config, out created));
            AppSettings.Save();
        }

        // ------------------------------------------------------------- aislados (RF-15, P-4)

        static TraceFormState NewState(TraceKind k)
        {
            var c = Cfg;
            var s = new TraceFormState { Kind = k };
            if (k == TraceKind.Line) { s.Azimuth = c.LineAzimuth; s.Length = c.LineLength; }
            else if (k == TraceKind.Arc) { s.Azimuth = c.ArcAzimuth; s.Radius = c.ArcRadius; s.Length = c.ArcLength; }
            else { s.Azimuth = c.ClothoidAzimuth; s.Re = c.ClothoidRe; s.Rs = c.ClothoidRs; s.A = c.ClothoidA; }
            return s;
        }

        static void Remember(TraceFormState s)
        {
            var c = Cfg;
            if (s.Kind == TraceKind.Line) { c.LineAzimuth = s.Azimuth; c.LineLength = s.Length; }
            else if (s.Kind == TraceKind.Arc) { c.ArcAzimuth = s.Azimuth; c.ArcRadius = s.Radius; c.ArcLength = s.Length; }
            else { c.ClothoidAzimuth = s.Azimuth; c.ClothoidRe = s.Re; c.ClothoidRs = s.Rs; c.ClothoidA = s.A; }
        }

        /// <summary>El cuadro en bucle: «&lt;» y *Aplicar* lo cierran, la orden designa o dibuja y lo vuelve a abrir (P-4).</summary>
        static void Isolated(TraceKind kind)
        {
            var db = CadUtil.Doc.Database;
            var s = NewState(kind);
            Point3d o;
            if (!Prompts.Point("Origen: ", out o)) return;
            s.X = o.X; s.Y = o.Y;
            while (true)
            {
                TraceFormAction act;
                using (var f = new TraceElementForm(s))
                {
                    AcApp.ShowModalDialog(null, f, false);
                    act = f.Action; s = f.State;
                }
                Point3d p;
                switch (act)
                {
                    case TraceFormAction.Cancel: return;
                    case TraceFormAction.PickOrigin:
                        if (Prompts.Point("Origen: ", out p)) { s.X = p.X; s.Y = p.Y; }
                        break;
                    case TraceFormAction.PickAzimuth:
                        if (Prompts.Point("Punto que da el azimut: ", out p, new Point3d(s.X, s.Y, 0)) && (Math.Abs(p.X - s.X) > 1e-9 || Math.Abs(p.Y - s.Y) > 1e-9))
                            s.Azimuth = AxisMath.AzimuthGon(p.X - s.X, p.Y - s.Y);
                        break;
                    case TraceFormAction.PickLength:
                        if (Prompts.Point("Punto que da la longitud: ", out p, new Point3d(s.X, s.Y, 0)))
                            s.Length = Math.Sqrt((p.X - s.X) * (p.X - s.X) + (p.Y - s.Y) * (p.Y - s.Y));
                        break;
                    case TraceFormAction.Apply:
                    case TraceFormAction.Ok:
                        var e = s.Build();
                        RunDraw(db, new[] { e }, Cfg.Config);
                        CadUtil.Msg(Report(e));
                        Remember(s);
                        AppSettings.Save();
                        if (act == TraceFormAction.Ok) return;
                        break;
                }
            }
        }

        internal static string Report(TraceElement e)
        {
            if (e.Kind == TraceKind.Line) return "Recta L=" + F(e.Length) + " Az=" + e.Azimuth.ToString("0.####", Inv);
            if (e.Kind == TraceKind.Arc) return "Curva R=" + F(e.Radius) + " L=" + F(e.Length);
            return "Clotoide Re=" + F(e.Re) + " Rs=" + F(e.Rs) + " A=" + F(e.A) + " L=" + F(e.Length);
        }

        [CommandMethod("ITCP", "ITALINRECTA", CommandFlags.Modal)]
        public void LineCmd() { try { Isolated(TraceKind.Line); } catch (System.Exception ex) { Fail(ex); } }

        [CommandMethod("ITCP", "ITALINCURVA", CommandFlags.Modal)]
        public void ArcCmd() { try { Isolated(TraceKind.Arc); } catch (System.Exception ex) { Fail(ex); } }

        [CommandMethod("ITCP", "ITALINCLOT", CommandFlags.Modal)]
        public void ClothoidCmd() { try { Isolated(TraceKind.Clothoid); } catch (System.Exception ex) { Fail(ex); } }

        // ------------------------------------------------------------- curvas por puntos (RF-4)

        [CommandMethod("ITCP", "ITALINCURVACENTRO", CommandFlags.Modal)]
        public void ArcCenterCmd()
        {
            try
            {
                Point3d o, c, f;
                if (!Prompts.Point("Origen de la curva: ", out o)) return;
                if (!Prompts.Point("Centro de la curva: ", out c, o)) return;
                if (!Prompts.Point("Punto final aproximado: ", out f, c)) return;
                var e = TraceBuild.ArcOriginCenter(o.X, o.Y, c.X, c.Y, f.X, f.Y);
                RunDraw(CadUtil.Doc.Database, new[] { e }, Cfg.Config);
                CadUtil.Msg(Report(e));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCURVATRESP", CommandFlags.Modal)]
        public void Arc3PCmd()
        {
            try
            {
                Point3d a, b, c;
                if (!Prompts.Point("Primer punto: ", out a)) return;
                if (!Prompts.Point("Segundo punto: ", out b, a)) return;
                if (!Prompts.Point("Tercer punto: ", out c, b)) return;
                var e = TraceBuild.ArcThreePoints(a.X, a.Y, b.X, b.Y, c.X, c.Y);
                RunDraw(CadUtil.Doc.Database, new[] { e }, Cfg.Config);
                CadUtil.Msg(Report(e));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- curvas y rectas entre elementos (RF-5 a RF-7)

        static readonly string[] CurveKeys = { "Radio", "Longitud", "Cuerda", "Tangente", "Flecha", "Punto" };

        [CommandMethod("ITCP", "ITALINCURVATAN", CommandFlags.Modal)]
        public void ArcTangentCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera recta o curva: ", Want.Any, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda recta o curva: ", Want.Any, out i2, out r2)) return;
                if (i1 == i2) { CadUtil.Msg("Las curvas deben ser distintas"); return; }
                var c = Cfg;
                TraceSolution s;
                if (r1.IsLine && r2.IsLine)
                {
                    string k = Prompts.Keyword("Curva según", CurveKeys[(int)c.CurveBy], CurveKeys);
                    if (k == null) return;
                    var by = (TraceCurveBy)Array.IndexOf(CurveKeys, k);
                    if (by == TraceCurveBy.Point)
                    {
                        Point3d p;
                        if (!Prompts.Point("Punto de paso: ", out p)) return;
                        s = TraceCurves.ArcTangent(r1, r2, by, 0, p.X, p.Y);
                    }
                    else
                    {
                        double v;
                        string what = by == TraceCurveBy.Radius ? "Radio" : by == TraceCurveBy.Length ? "Longitud" : by == TraceCurveBy.Chord ? "Cuerda" : by == TraceCurveBy.Tangent ? "Tangente" : "Flecha (sagita)";
                        if (!Positive(what, by == c.CurveBy ? c.CurveValue : c.CurveRadius, out v)) return;
                        s = TraceCurves.ArcTangent(r1, r2, by, v);
                        c.CurveValue = v;
                    }
                    c.CurveBy = by;
                }
                else
                {
                    double rad;
                    if (!Positive("Radio", c.CurveRadius, out rad)) return;
                    c.CurveRadius = rad;
                    var all = TraceCurves.ArcBetweenCandidates(r1, r2, rad);
                    s = all[0];
                    if (!r1.IsLine && !r2.IsLine && all.Count > 1)
                    {
                        // D-4: cuadro de 4 soluciones con *Automático*
                        using (var f = new TraceSolutionsForm(all, new List<TraceElement> { TraceProcedures.RefElement(r1), TraceProcedures.RefElement(r2) }))
                        {
                            if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK || f.Chosen < 0) return;
                            s = all[f.Chosen];
                        }
                    }
                }
                Finish(s, i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINRECTACURVAS", CommandFlags.Modal)]
        public void LineBetweenCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera curva: ", Want.Curve, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda curva: ", Want.Curve, out i2, out r2)) return;
                if (i1 == i2) { CadUtil.Msg("Las curvas deben ser distintas"); return; }
                Finish(TraceCurves.LineBetween(r1, r2), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- clotoides (RF-8 a RF-10)

        /// <summary>Pide A1 y A2 (o L1 y L2 con la opción Longitud) para el radio dado; devuelve los parámetros.</summary>
        static bool Parameters(double radius1, double radius2, ref double a1, ref double a2, ref bool byLength)
        {
            string k = Prompts.Keyword("Clotoides según", byLength ? "Longitud" : "Parametro", "Parametro", "Longitud");
            if (k == null) return false;
            byLength = k == "Longitud";
            if (byLength)
            {
                double l1, l2;
                if (!Positive("Longitud de la primera clotoide", a1 * a1 / radius1, out l1)) return false;
                if (!Positive("Longitud de la segunda clotoide", a2 * a2 / radius2, out l2)) return false;
                a1 = AxisClothoid.ParameterFromLength(l1, radius1); a2 = AxisClothoid.ParameterFromLength(l2, radius2);
            }
            else
            {
                if (!Positive("Parámetro de la primera clotoide", a1, out a1)) return false;
                if (!Positive("Parámetro de la segunda clotoide", a2, out a2)) return false;
            }
            return true;
        }

        [CommandMethod("ITCP", "ITALINCLCURCL", CommandFlags.Modal)]
        public void CccCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera recta: ", Want.Line, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda recta: ", Want.Line, out i2, out r2)) return;
                var c = Cfg;
                double rad, a1 = c.CccA1, a2 = c.CccA2; bool byL = c.CccByLength;
                if (!Positive("Radio de la curva", c.CccRadius, out rad)) return;
                if (!Parameters(rad, rad, ref a1, ref a2, ref byL)) return;
                c.CccRadius = rad; c.CccA1 = a1; c.CccA2 = a2; c.CccByLength = byL;
                Finish(TraceClothoids.CurveClothoidLines(r1, r2, rad, a1, a2), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCLCL", CommandFlags.Modal)]
        public void CcCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera recta: ", Want.Line, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda recta: ", Want.Line, out i2, out r2)) return;
                double rad;
                if (!Positive("Radio en el vértice", Cfg.CcRadius, out rad)) return;
                Cfg.CcRadius = rad;
                Finish(TraceClothoids.ClothoidClothoidLines(r1, r2, rad), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCLRECCL", CommandFlags.Modal)]
        public void CrcCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera curva: ", Want.Curve, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda curva: ", Want.Curve, out i2, out r2)) return;
                if (i1 == i2) { CadUtil.Msg("Las curvas deben ser distintas"); return; }
                var c = Cfg;
                double a1 = c.CrcA1, a2 = c.CrcA2; bool byL = c.CrcByLength;
                if (!Parameters(r1.R, r2.R, ref a1, ref a2, ref byL)) return;
                c.CrcA1 = a1; c.CrcA2 = a2; c.CrcByLength = byL;
                Finish(TraceClothoids.ClothoidLineClothoid(r1, r2, a1, a2), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCLCLCURVAS", CommandFlags.Modal)]
        public void CcCurvesCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera curva: ", Want.Curve, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda curva: ", Want.Curve, out i2, out r2)) return;
                if (i1 == i2) { CadUtil.Msg("Las curvas deben ser distintas"); return; }
                Finish(TraceClothoids.ClothoidClothoidCurves(r1, r2), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCLCURVAS", CommandFlags.Modal)]
        public void ClothoidCurvesCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione la primera curva: ", Want.Curve, out i1, out r1)) return;
                if (!PickRef("Seleccione la segunda curva: ", Want.Curve, out i2, out r2)) return;
                if (i1 == i2) { CadUtil.Msg("Las curvas deben ser distintas"); return; }
                Finish(TraceClothoids.ClothoidBetweenCurves(r1, r2), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCLTANCURVA", CommandFlags.Modal)]
        public void TangentCurveCmd()
        {
            try
            {
                ObjectId i1, i2; TraceRef r1, r2;
                if (!PickRef("Seleccione una recta: ", Want.Line, out i1, out r1)) return;
                if (!PickRef("Seleccione una curva: ", Want.Curve, out i2, out r2)) return;
                Finish(TraceClothoids.ClothoidLineCurve(r1, r2), i1, i2);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITALINCLTANPUNTO", CommandFlags.Modal)]
        public void TangentPointCmd()
        {
            try
            {
                ObjectId i1; TraceRef r1;
                if (!PickRef("Seleccione una recta (cerca del extremo): ", Want.Line, out i1, out r1)) return;
                Point3d p;
                if (!Prompts.Point("Punto final: ", out p)) return;
                Finish(TraceClothoids.ClothoidLineEndPoint(r1, p.X, p.Y), ObjectId.Null, ObjectId.Null);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- paleta (RF-16)

        static readonly Dictionary<string, Action<TraceCommands>> Dispatch = new Dictionary<string, Action<TraceCommands>>
        {
            { "ITALINRECTA", t => t.LineCmd() }, { "ITALINRECTACURVAS", t => t.LineBetweenCmd() },
            { "ITALINCURVA", t => t.ArcCmd() }, { "ITALINCURVACENTRO", t => t.ArcCenterCmd() }, { "ITALINCURVATRESP", t => t.Arc3PCmd() },
            { "ITALINCURVATAN", t => t.ArcTangentCmd() }, { "ITALINCLOT", t => t.ClothoidCmd() }, { "ITALINCLCURCL", t => t.CccCmd() },
            { "ITALINCLCL", t => t.CcCmd() }, { "ITALINCLRECCL", t => t.CrcCmd() }, { "ITALINCLCLCURVAS", t => t.CcCurvesCmd() },
            { "ITALINCLCURVAS", t => t.ClothoidCurvesCmd() }, { "ITALINCLTANCURVA", t => t.TangentCurveCmd() }, { "ITALINCLTANPUNTO", t => t.TangentPointCmd() },
        };

        /// <summary>Abre la configuración del módulo (capa, colores, intervalo, tolerancias y *Modificar elementos*).</summary>
        internal static void EditConfig()
        {
            var o = Cfg.Config;
            if (!OptionsForm.Edit("Configuración de alineaciones", ref o, "Capa y colores de las rectas, curvas y clotoides, intervalo de dibujo de la clotoide y si los procedimientos «entre» modifican las rectas y curvas designadas (como Modificar Elementos de el programa de referencia).")) return;
            Cfg.Config = o;
            AppSettings.Save();
        }

        [CommandMethod("ITCP", "ITALINDIBUJAR", CommandFlags.Modal)]
        public void PaletteCmd()
        {
            try
            {
                string cmd;
                using (var f = new TracePaletteForm(Cfg.PaletteIndex) { EditConfig = EditConfig })
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK || f.ChosenCommand == null) return;
                    cmd = f.ChosenCommand;
                    Cfg.PaletteIndex = f.ChosenIndex;
                }
                AppSettings.Save();
                Dispatch[cmd](this);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
