using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.ContourEditCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Edición de curvado (spec 049): cotas especiales, detectar errores, modificar curvas, añadir vértices y borrar el curvado. Cada orden tiene su
    /// rutina sin cuadros ni clics, que usa también la sonda ITPRUEBA049; todo lo que hace una orden se deshace con un solo U.
    /// </summary>
    public class ContourEditCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static void LabelsNote()
        {
            var note = CurveService.LabelsNote(AppSettings.Current.Labels.Layer);
            if (note != null) CadUtil.Msg(note);
        }

        // ------------------------------------------------------------------ cotas especiales

        internal static string RunSpecial(Database db, ISurface surface, SpecialContourOptions o, out int drawn)
        {
            drawn = 0;
            if (!SpecialContour.InRange(surface, o.Level)) throw new InvalidOperationException("Cota no definida en modelo digital.");
            var lines = SpecialContour.Lines(surface, o.Level);
            string layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(o.Layer) ? "CV-ESPECIAL" : o.Layer);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (lines.Count > 0) CadUtil.EnsureLayer(tr, db, layer, 2);
                var ms = CadUtil.ModelSpace(tr, db);
                foreach (var line in lines)
                {
                    var e = ContourService.CreateCurve(line, o.Level, o.Entity);
                    e.Layer = layer;
                    CadUtil.Add(tr, ms, e);
                    drawn++;
                }
                tr.Commit();
            }
            return drawn + (drawn == 1 ? " curva dibujada" : " curvas dibujadas") + " en la cota " + F(o.Level) + ".";
        }

        [CommandMethod("ITCP", "ITCURVAESP", CommandFlags.Modal)]
        public void SpecialCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var surface = Prompts.CurrentSurface(db);
                if (surface == null) return;
                SpecialContourOptions.PreviewMinZ = surface.MinZ;
                SpecialContourOptions.PreviewMaxZ = surface.MaxZ;
                string help = string.Format(Inv, "Superficie: {0}   Cota mínima {1:0.000}, máxima {2:0.000}. Tras dibujar, el cuadro vuelve a salir; Cancelar termina.", surface.Name, surface.MinZ, surface.MaxZ);
                while (true)
                {
                    var o = AppSettings.Current.EdicionCurvado.Special;
                    if (!OptionsForm.Edit("Curvar cotas especiales", ref o, help)) return;
                    AppSettings.Current.EdicionCurvado.Special = o;
                    AppSettings.Save();
                    try { CadUtil.Msg(RunSpecial(db, surface, o, out int n)); }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                    // que se vea lo dibujado antes de volver a pedir la cota
                    CadUtil.Ed.UpdateScreen();
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ detectar errores

        internal static string RunCheck(Database db, Point3d a, Point3d b, double interval, out ContourCheckResult result, out List<ObjectId> marked)
        {
            marked = new List<ObjectId>();
            int locked = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                var lines = new List<CurveLine>();
                ContourEditService.CurvesNear(tr, db, a, b, ids, lines);
                result = ContourCheck.Run(new XYZ(a.X, a.Y, 0), new XYZ(b.X, b.Y, 0), lines, interval);
                foreach (int i in result.Marked)
                {
                    if (ContourEditService.MarkRed(tr, ids[i])) marked.Add(ids[i]);
                    else locked++;
                }
                tr.Commit();
            }
            var sb = new StringBuilder();
            sb.Append(result.CurvesCut).Append(result.CurvesCut == 1 ? " curva cortada" : " curvas cortadas");
            if (result.Cuts.Count != result.CurvesCut) sb.Append(" (").Append(result.Cuts.Count).Append(" cortes)");
            sb.Append("; ").Append(marked.Count).Append(marked.Count == 1 ? " marcada" : " marcadas").Append(" en rojo");
            if (result.Cuts.Count > 1) sb.Append(" con intervalo ").Append(F(interval)).Append(result.Sense > 0 ? " y cotas crecientes" : " y cotas decrecientes");
            sb.Append(".");
            if (result.NotFlat > 0) sb.Append("\n  ").Append(result.NotFlat).Append(" curva(s) cortada(s) sin cota constante no cuentan.");
            if (locked > 0) sb.Append("\n  ** ").Append(locked).Append(" curva(s) con error en capas bloqueadas: no se han marcado.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITCVERRORES", CommandFlags.Modal)]
        public void CheckCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                if (!Prompts.Point("Punto inicial: ", out var a)) return;
                if (!Prompts.Point("Punto final: ", out var b, a)) return;
                double def = AppSettings.Current.EdicionCurvado.CheckInterval > 0 ? AppSettings.Current.EdicionCurvado.CheckInterval : 1;
                double interval;
                while (true)
                {
                    var pdo = new PromptDoubleOptions("\nIntervalo de cota <" + F(def) + ">: ") { AllowNone = true };
                    var r = CadUtil.Ed.GetDouble(pdo);
                    if (r.Status == PromptStatus.None) { interval = def; break; }
                    if (r.Status != PromptStatus.OK) return;
                    interval = r.Value;
                    if (interval > 0) break;
                    CadUtil.Msg("** El intervalo de cota debe ser mayor que cero.");
                }
                AppSettings.Current.EdicionCurvado.CheckInterval = interval;
                AppSettings.Save();
                CadUtil.Msg(RunCheck(db, a, b, interval, out var result, out var marked));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ modificar curvas

        /// <summary>Sustituye por la polilínea de referencia el trozo de curva entre los vértices más cercanos a sus extremos y borra la referencia.</summary>
        internal static string RunModifyByReference(Database db, ObjectId id, ObjectId reference)
        {
            if (id == reference) throw new InvalidOperationException("La referencia no puede ser la propia curva.");
            VertexEdit edit;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                var other = tr.GetObject(reference, OpenMode.ForRead) as Curve;
                if (!(other is Polyline || other is Polyline2d || other is Polyline3d || other is Line)) throw new InvalidOperationException("La referencia debe ser una polilínea o una línea.");
                if (ContourEditService.IsLocked(tr, other)) throw new InvalidOperationException("La polilínea de referencia está en una capa bloqueada.");
                var points = other is Line ? ContourEditService.RealVertices(tr, other) : ContourEditService.ReadEditable(tr, reference).Line.Pts;
                edit = CurveVertexEdit.ReplaceByReference(poly.Line, points, poly.Lengths);
                ContourEditService.Apply(tr, id, edit);
                tr.GetObject(reference, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            return "Curva modificada: " + edit.Removed + " vértices quitados y " + edit.Added + " de la referencia, que se ha borrado.";
        }

        /// <summary>Quita los vértices que quedan entre los dos puntos señalados sobre la curva; <paramref name="tolerance"/> es la distancia que cuenta como «sobre».</summary>
        internal static string RunModifyByPoints(Database db, ObjectId id, Point3d a, Point3d b, double tolerance)
        {
            VertexEdit edit;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                if (ContourEditService.PlanDistance(tr, id, a) > tolerance || ContourEditService.PlanDistance(tr, id, b) > tolerance)
                    throw new InvalidOperationException("Algún punto no pertenece a la polilínea.");
                edit = CurveVertexEdit.RemoveBetween(poly.Line, CurveVertexEdit.NearestVertex(poly.Line, new XYZ(a.X, a.Y, 0)),
                    CurveVertexEdit.NearestVertex(poly.Line, new XYZ(b.X, b.Y, 0)), poly.Lengths);
                ContourEditService.Apply(tr, id, edit);
                tr.Commit();
            }
            return "Curva modificada: " + edit.Removed + (edit.Removed == 1 ? " vértice quitado." : " vértices quitados.");
        }

        internal static PromptEntityResult PickPolyline(string message, string keywords = null, bool allowLine = false)
        {
            var o = new PromptEntityOptions("\n" + message);
            if (keywords != null) o.SetMessageAndKeywords("\n" + message, keywords);
            o.AllowNone = true;
            o.SetRejectMessage("\nDebe ser una polilínea.");
            o.AddAllowedClass(typeof(Polyline), true);
            o.AddAllowedClass(typeof(Polyline2d), true);
            o.AddAllowedClass(typeof(Polyline3d), true);
            if (allowLine) o.AddAllowedClass(typeof(Line), true);
            // las de capa bloqueada se dejan designar para decir por qué no se editan
            o.AllowObjectOnLockedLayer = true;
            return CadUtil.Ed.GetEntity(o);
        }

        [CommandMethod("ITCP", "ITCVMODIFICAR", CommandFlags.Modal)]
        public void ModifyCmd()
        {
            int done = 0;
            try
            {
                var doc = CadUtil.Doc;
                var db = doc.Database;
                while (true)
                {
                    bool byReference = AppSettings.Current.EdicionCurvado.ModifyByReference;
                    var r = PickPolyline("Modificar " + (byReference ? "con polilínea de referencia" : "por dos puntos") + ". Designe la curva o [Puntos/Referencia]: ", "Puntos Referencia");
                    if (r.Status == PromptStatus.Keyword)
                    {
                        AppSettings.Current.EdicionCurvado.ModifyByReference = r.StringResult == "Referencia";
                        AppSettings.Save();
                        continue;
                    }
                    if (r.Status != PromptStatus.OK) break;
                    try
                    {
                        // los motivos para no editarla, antes de pedir nada más
                        using (var tr = db.TransactionManager.StartOpenCloseTransaction()) ContourEditService.ReadEditable(tr, r.ObjectId);
                        if (byReference)
                        {
                            var rf = PickPolyline("Designe la polilínea de referencia: ", null, true);
                            if (rf.Status != PromptStatus.OK) break;
                            CadUtil.Msg(RunModifyByReference(db, r.ObjectId, rf.ObjectId));
                        }
                        else
                        {
                            if (!Prompts.Point("Punto inicial: ", out var a)) break;
                            if (!Prompts.Point("Punto final: ", out var b, a)) break;
                            CadUtil.Msg(RunModifyByPoints(db, r.ObjectId, a, b, ContourEditService.PickDistance()));
                        }
                        done++;
                    }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                }
                if (done > 0) LabelsNote();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ añadir vértices

        internal static string RunAddVertex(Database db, ObjectId id, int segment, Point3d at)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                var edit = CurveVertexEdit.Insert(poly.Line, segment, new XYZ(at.X, at.Y, at.Z));
                ContourEditService.Apply(tr, id, edit);
                tr.Commit();
                return "Vértice añadido entre los vértices " + (segment + 1) + " y " + ((segment + 1) % poly.Line.Count + 1) + ".";
            }
        }

        [CommandMethod("ITCP", "ITCVVERTICE", CommandFlags.Modal)]
        public void AddVertexCmd()
        {
            int done = 0;
            try
            {
                var doc = CadUtil.Doc;
                var db = doc.Database;
                while (true)
                {
                    var r = PickPolyline("Designe la curva por el tramo donde va el vértice (Intro para terminar): ");
                    if (r.Status != PromptStatus.OK) break;
                    try
                    {
                        EditablePolyline poly;
                        int segment;
                        var pick = r.PickedPoint.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                        {
                            poly = ContourEditService.ReadEditable(tr, r.ObjectId);
                            segment = ContourEditService.SegmentAt(tr, poly, pick);
                        }
                        bool added = false;
                        using (var marks = new TempGraphics())
                            while (true)
                            {
                                List<XYZ> path;
                                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) path = ContourEditService.SegmentPath(tr, poly, segment);
                                marks.RemoveLast();
                                marks.AddPolyline(path, 6, false, path[0].Z, ContourEditService.HighlightWidth());
                                const string msg = "\nPunto del vértice nuevo o [Siguiente/Anterior]: ";
                                var ppo = new PromptPointOptions(msg) { AllowNone = true };
                                ppo.SetMessageAndKeywords(msg, "Siguiente Anterior");
                                var p = doc.Editor.GetPoint(ppo);
                                if (p.Status == PromptStatus.Keyword)
                                {
                                    segment = CurveVertexEdit.Step(poly.Line, segment, p.StringResult == "Anterior" ? -1 : 1);
                                    continue;
                                }
                                if (p.Status != PromptStatus.OK) break;
                                CadUtil.Msg(RunAddVertex(db, r.ObjectId, segment, p.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem)));
                                done++;
                                added = true;
                                break;
                            }
                        // Intro o Esc al pedir el punto terminan la orden
                        if (!added) break;
                    }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                }
                if (done > 0) LabelsNote();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ borrar curvado

        /// <summary>Las capas que se proponen: las normales y directoras de «Curvar» y la de cotas especiales.</summary>
        internal static List<string> DefaultEraseLayers()
        {
            var s = AppSettings.Current;
            return new[] { s.Contours.LayerNormal, s.Contours.LayerMaster, s.EdicionCurvado.Special.Layer }
                .Where(l => !string.IsNullOrWhiteSpace(l)).Select(CadUtil.CleanSymbolName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static bool SameLayers(IEnumerable<string> a, IEnumerable<string> b)
        {
            return new HashSet<string>(a, StringComparer.OrdinalIgnoreCase).SetEquals(b);
        }

        internal static string EraseSummary(ContourEditService.ContourContents what)
        {
            var parts = what.PerLayer.Select(p => p.Key + ": " + p.Value + (p.Value == 1 ? " curva" : " curvas")).ToList();
            if (what.Labels.Entities.Count > 0)
                parts.Add("rótulos: " + what.Labels.Entities.Count + (what.Labels.Foreign.Count > 0 ? " (" + what.Labels.Foreign.Count + " de otros programas)" : ""));
            return string.Join("; ", parts);
        }

        /// <summary>
        /// Busca el curvado y lo borra si <paramref name="confirm"/> lo acepta. <paramref name="includeForeign"/> recibe cuántos rótulos de otros programas
        /// hay y dice si se borran también.
        /// </summary>
        internal static string RunErase(Database db, ContourEraseOptions o, Func<int, bool> includeForeign, Func<ContourEditService.ContourContents, bool> confirm)
        {
            var layers = LayerListEditor.SplitLayers(o.Layers);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var what = ContourEditService.FindContours(tr, db, layers, o.Labels, false);
                if (o.Labels)
                {
                    var all = ContourEditService.FindContours(tr, db, layers, true, true);
                    if (all.Labels.Foreign.Count > 0 && includeForeign(all.Labels.Foreign.Count)) what = all;
                }
                string locked = what.Locked > 0 ? "\n  ** " + what.Locked + " entidad(es) en capas bloqueadas se quedan." : "";
                if (what.Empty) return "No hay curvado." + locked;
                if (!confirm(what)) return "No se ha borrado nada.";
                int curves = what.Curves.Count, labels = what.Labels.Entities.Count;
                ContourEditService.Erase(tr, what);
                tr.Commit();
                return "Curvado borrado: " + curves + (curves == 1 ? " curva y " : " curvas y ") + labels + (labels == 1 ? " rótulo." : " rótulos.") + locked;
            }
        }

        [CommandMethod("ITCP", "ITCVBORRAR", CommandFlags.Modal)]
        public void EraseCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var settings = AppSettings.Current.EdicionCurvado;
                var o = AppSettings.Clone(settings.Erase);
                if (string.IsNullOrWhiteSpace(o.Layers)) o.Layers = string.Join(",", DefaultEraseLayers());
                if (!OptionsForm.Edit("Borrar curvado", ref o, "Se borran las curvas de las capas indicadas y, si se quiere, los rótulos de curvas. Antes se dice cuántas hay y se pide confirmación.")) return;
                // la lista solo se recuerda si se ha cambiado: si no, sigue a las capas de «Curvar» y de cotas especiales
                settings.Erase = new ContourEraseOptions { Labels = o.Labels, Layers = SameLayers(LayerListEditor.SplitLayers(o.Layers), DefaultEraseLayers()) ? "" : o.Layers };
                AppSettings.Save();
                CadUtil.Msg(RunErase(db, o,
                    n => Prompts.YesNo(n + " textos de otros programas (p. ej. de el programa de referencia) están sobre una curva de su cota. ¿Borrarlos también como rótulos?", false),
                    what => Prompts.YesNo("¿Seguro que desea borrar el curvado? (" + EraseSummary(what) + ")", false)));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
