using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.AlignEditorCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Alineaciones ▸ Calcular Alineaciones… (spec 058, RF-5 y RF-6): el editor «Cálculo de Alineaciones» sobre el modelo del 006d
    /// (<see cref="AlignmentEditor"/>). Se abre desde un eje, un grupo de elementos, un fichero o vacío; las designaciones cierran y reabren el cuadro
    /// (P-3); *Dibujar* deja elementos sueltos (D-5) y *Aceptar* crea el eje o sustituye el de partida (D-6). Cada salida tiene su <c>Run…</c>.
    /// </summary>
    public class AlignEditorCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is TraceException || ex is InvalidOperationException || ex is ArgumentException || ex is FormatException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        // ------------------------------------------------------------- abrir

        /// <summary>
        /// El editor de una entidad: un eje de IM-Terra (sus alineaciones o, si no tiene, sus elementos como fijas) o un elemento de trazado (su grupo
        /// como fijas). Rellena nombre, velocidad y categoría del eje.
        /// </summary>
        internal static AlignmentEditor RunOpen(Database db, ObjectId id, AlignEditorState s, out bool isAxis)
        {
            isAxis = false;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (AxisService.IsAxis(tr, id))
                {
                    isAxis = true;
                    string warn;
                    var axis = AxisService.Load(tr, id, out warn);
                    tr.Commit();
                    if (warn != null) CadUtil.Msg("** " + warn);
                    s.Name = axis.Name; s.Speed = axis.Speed; s.Category = axis.Category;
                    if (axis.Alignments.Count > 0) return new AlignmentEditor(axis.Alignments, axis.StartPk);
                    string msg; var ed = AlignmentEditor.FromAxis(axis, out msg);
                    if (ed == null) throw new InvalidOperationException(msg);
                    return ed;
                }
                var g = TraceGroupService.Read(tr, db, id);
                tr.Commit();
                if (g == null) throw new InvalidOperationException("Designe un eje o un elemento de trazado");
                List<TraceJoint> joints;
                var axis2 = TraceAxis.ToAxis(g.Group.Elements, "Eje1", g.Group.StartPk, s.Speed, s.Category, out joints);
                if (joints.Count > 0) throw new InvalidOperationException("La agrupación no es continua: " + joints[0].Message);
                string m2; var ed2 = AlignmentEditor.FromAxis(axis2, out m2);
                if (ed2 == null) throw new InvalidOperationException(m2);
                return ed2;
            }
        }

        // ------------------------------------------------------------- salidas

        /// <summary>*Dibujar* (D-5): los elementos del eje calculado como elementos de trazado sueltos. Devuelve las entidades.</summary>
        internal static List<ObjectId> RunDraw(Database db, AlignmentEditor ed)
        {
            var els = ed.DrawElements();
            if (els.Count == 0) throw new InvalidOperationException("El eje no se puede calcular: no hay nada que dibujar");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TraceService.Draw(tr, db, els, AppSettings.Current.Axis.AlignDraw.Config, false);
                tr.Commit();
                return ids;
            }
        }

        /// <summary>
        /// *Aceptar* (RF-6, D-6): el eje calculado con sus alineaciones, con nombre, PK, velocidad y categoría; sustituye al eje de partida si lo hay,
        /// o se crea en la capa de ejes. Con <paramref name="ejePath"/>, escribe el .EJE.
        /// </summary>
        internal static string RunAccept(Database db, AlignmentEditor ed, string name, double startPk, double speed, string category, ObjectId source, string ejePath, out ObjectId created)
        {
            ed.StartPk = startPk;
            var sol = ed.Evaluate();
            if (!sol.Ok) throw new InvalidOperationException("Alineación " + (sol.FailedIndex + 1) + ": " + sol.Message);
            var axis = sol.Axis;
            axis.Name = string.IsNullOrWhiteSpace(name) ? "Eje1" : name; axis.Speed = speed; axis.Category = category ?? "";
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(ejePath)) { AxisEje.Write(axis, ejePath, true); sb.Append(" Exportado a ").Append(ejePath).Append("."); }
            var o = AppSettings.Current.Axis.Convert;
            double interval = AppSettings.Current.Axis.AlignDraw.Config.Interval;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (!source.IsNull && !source.IsErased) created = AxisCommands.Redraw(tr, db, source, axis, interval, false, sb);
                else created = AxisService.Create(tr, db, axis, o.Layer, 0, ejePath ?? "", interval);
                tr.Commit();
            }
            return "Eje «" + axis.Name + "»" + (source.IsNull ? " creado" : " sustituido") + ": " + axis.Alignments.Count + " alineaciones, " + axis.Elements.Count + " elementos, longitud " + F(axis.Length) + " m." + sb;
        }

        // ------------------------------------------------------------- orden

        static TraceElement PickElement(Database db)
        {
            while (true)
            {
                var r = CadUtil.Ed.GetEntity(new PromptEntityOptions("\nSeleccione una recta o una curva:"));
                if (r.Status != PromptStatus.OK) return null;
                var pick = r.PickedPoint.TransformBy(CadUtil.Ed.CurrentUserCoordinateSystem);
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var d = TraceGroupService.Data(tr, r.ObjectId);
                    if (d != null && d.Element.Kind != TraceKind.Clothoid) { tr.Commit(); return d.Element; }
                    TraceData dd;
                    var rf = TraceService.ReadRef(tr, r.ObjectId, pick, out dd);
                    tr.Commit();
                    if (rf != null) return TraceProcedures.RefElement(rf);
                }
                CadUtil.Msg("Seleccione una recta o una curva");
            }
        }

        [CommandMethod("ITCP", "ITALINCALCULAR", CommandFlags.Modal)]
        public void EditorCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var opt = AppSettings.Current.Axis.Convert;
                var s = new AlignEditorState { Speed = opt.Speed, Category = opt.Category, Name = string.IsNullOrWhiteSpace(opt.Name) ? "Eje1" : opt.Name };
                ObjectId source = ObjectId.Null;
                var po = new PromptEntityOptions("\nSeleccione eje o alineacion/Fichero/Nuevo: ") { AllowNone = false };
                po.Keywords.Add("Fichero"); po.Keywords.Add("Nuevo");
                var pr = CadUtil.Ed.GetEntity(po);
                if (pr.Status == PromptStatus.Keyword && pr.StringResult == "Nuevo") s.Editor = new AlignmentEditor(null, 0);
                else if (pr.Status == PromptStatus.Keyword)
                {
                    using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de REF (*.EJE, *.ALN)|*.EJE;*.ALN|Todos (*.*)|*.*" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        s.Editor = AlignEditorFiles.Open(dlg.FileName, s);
                    }
                }
                else if (pr.Status == PromptStatus.OK)
                {
                    bool isAxis;
                    s.Editor = RunOpen(db, pr.ObjectId, s, out isAxis);
                    if (isAxis) source = pr.ObjectId;
                }
                else return;

                while (true)
                {
                    AlignEditorAction act;
                    using (var f = new AlignEditorForm(s))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        act = f.Action;
                    }
                    Point3d p;
                    switch (act)
                    {
                        case AlignEditorAction.Cancel: return;
                        case AlignEditorAction.InsertBeforePick:
                        case AlignEditorAction.InsertAfterPick:
                            var e = PickElement(db);
                            if (e != null)
                            {
                                int at = s.Editor.Rows.Count == 0 ? 0 : act == AlignEditorAction.InsertBeforePick ? s.Row : s.Row + 1;
                                s.Editor.InsertFrom(at, e); s.Row = at; s.Dirty = true;
                            }
                            break;
                        case AlignEditorAction.PickP1:
                        case AlignEditorAction.PickP2:
                        case AlignEditorAction.PickP3:
                            if (s.Row < s.Editor.Rows.Count && act == AlignEditorAction.PickP1 && s.Editor.Rows[s.Row].Kind == AlignmentKind.Fixed3P)
                            {
                                // Fija 3P: como el «...» de el programa de referencia, los tres puntos seguidos (spec 059, RF-7; §75.5)
                                Point3d p1, pp, p2;
                                if (Prompts.Point("Seleccione el punto inicial: ", out p1) && Prompts.Point("Seleccione un punto de paso: ", out pp) && Prompts.Point("Seleccione el punto final: ", out p2))
                                {
                                    var a = s.Editor.Rows[s.Row];
                                    a.X1 = p1.X; a.Y1 = p1.Y; a.X3 = pp.X; a.Y3 = pp.Y; a.X2 = p2.X; a.Y2 = p2.Y;
                                    s.Dirty = true;
                                }
                                break;
                            }
                            bool three = s.Row < s.Editor.Rows.Count && s.Editor.Rows[s.Row].Kind == AlignmentKind.Fixed3P;
                            if (s.Row < s.Editor.Rows.Count && Prompts.Point(act == AlignEditorAction.PickP1 ? "Punto P1: " : act == AlignEditorAction.PickP2 ? (three ? "Seleccione el punto final: " : "Punto P2: ")
                                : "Seleccione un punto de paso: ", out p))
                            {
                                var a = s.Editor.Rows[s.Row];
                                if (act == AlignEditorAction.PickP1) { a.X1 = p.X; a.Y1 = p.Y; }
                                else if (act == AlignEditorAction.PickP2) { a.X2 = p.X; a.Y2 = p.Y; }
                                else { a.X3 = p.X; a.Y3 = p.Y; }
                                s.Dirty = true;
                            }
                            break;
                        case AlignEditorAction.Draw:
                            try { CadUtil.Msg(RunDraw(db, s.Editor).Count + " elementos dibujados"); }
                            catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                            break;
                        case AlignEditorAction.Accept:
                            double len = s.Editor.Last != null && s.Editor.Last.Ok ? s.Editor.Last.Axis.Length : 0;
                            string name, cat; double pk, speed; bool export, dimension;
                            var dc = AppSettings.Current.Axis.Dimension;
                            using (var f = new TraceAxisForm(s.Name, s.Editor.StartPk, len, s.Speed, s.Category, opt.Export, "Calcular Alineaciones", dc.OnCalc))
                            {
                                if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) break;
                                name = f.AxisName; pk = f.StartPk; speed = f.Speed; cat = f.Category; export = f.Export; dimension = f.Dimension;
                            }
                            string path = "";
                            if (export)
                            {
                                string dwg = db.Filename;
                                using (var dlg = new SaveFileDialog { Title = "Fichero de eje", Filter = "Eje de REF (*.EJE)|*.EJE", DefaultExt = "EJE",
                                    FileName = string.IsNullOrEmpty(dwg) ? name : Path.GetFileNameWithoutExtension(dwg) })
                                    if (dlg.ShowDialog() == DialogResult.OK) path = dlg.FileName;
                            }
                            opt.Name = name; opt.Speed = speed; opt.Category = cat; opt.Export = export; dc.OnCalc = dimension;
                            AppSettings.Save();
                            ObjectId created;
                            string accepted = RunAccept(db, s.Editor, name, pk, speed, cat, source, path, out created);
                            CadUtil.Msg(dimension && !created.IsNull ? accepted + "\n" + AxisDimensionService.RunDimension(db, created, dc.ToOptions()) : accepted);
                            return;
                    }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
