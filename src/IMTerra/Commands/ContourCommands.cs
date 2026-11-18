using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.ContourCommands))]

namespace IMTerra.Commands
{
    public class ContourCommands
    {
        [CommandMethod("ITCP", "ITCURVAR", CommandFlags.Modal)]
        public void Contour()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var o = AppSettings.Current.Contours;
                if (!OptionsForm.Edit("Curvar", ref o, string.Format("Superficie: {0}   Z[{1:F2} .. {2:F2}]", s.Name, s.MinZ, s.MaxZ))) return;
                AppSettings.Current.Contours = o;
                AppSettings.Save();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = ContourService.Draw(tr, db, s, o, out int masters);
                    tr.Commit();
                    CadUtil.Msg(string.Format("{0} curvas de nivel dibujadas ({1} directoras).", n, masters));
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITETIQ", CommandFlags.Modal)]
        public void Label()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                var o = AppSettings.Current.Labels;
                if (!OptionsForm.Edit("Etiquetas de curvas de nivel", ref o,
                    "Automático: todas las curvas de las capas indicadas. Manual: designando la curva en el punto de la etiqueta. Líneas de dirección: curvas cortadas por una línea.")) return;
                AppSettings.Current.Labels = o;
                AppSettings.Save();
                var layers = LayerListEditor.SplitLayers(o.CurveLayers);
                var surf = o.Uphill ? SurfaceManager.Get(db) : null;

                switch (o.Mode)
                {
                    case ModoEtiquetado.Automatico:
                        {
                            List<ObjectId> curves;
                            if (layers.Count == 0)
                            {
                                var sel = Prompts.Select("Seleccione las curvas de nivel a etiquetar: ", Prompts.CurveTypes);
                                if (sel == null) return;
                                curves = sel.ToList();
                            }
                            else
                            {
                                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                                    curves = ContourLabeler.CurvesOnLayers(tr, db, layers);
                            }
                            using (var tr = db.TransactionManager.StartTransaction())
                            {
                                var lab = new ContourLabeler(tr, db, o, surf) { AvoidOverlap = o.AvoidOverlap };
                                foreach (var id in curves)
                                {
                                    var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                                    var ds = lab.AutoDistances(c);
                                    if (ds.Count > 0) lab.LabelAt(id, ds);
                                }
                                tr.Commit();
                                CadUtil.Msg(string.Format("{0} etiquetas en {1} curvas{2}{3}.", lab.Count, curves.Count,
                                    lab.BrokenCurves > 0 ? " (" + lab.BrokenCurves + " curvas partidas)" : "",
                                    lab.Shifted + lab.Skipped > 0 ? string.Format("; {0} desplazadas y {1} omitidas para no tapar cotas u otros textos", lab.Shifted, lab.Skipped) : ""));
                            }
                            break;
                        }
                    case ModoEtiquetado.AutomaticoAlineado:
                        {
                            List<ObjectId> curves;
                            if (layers.Count == 0)
                            {
                                var sel = Prompts.Select("Seleccione las curvas de nivel a etiquetar: ", Prompts.CurveTypes);
                                if (sel == null) return;
                                curves = sel.ToList();
                            }
                            else
                            {
                                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                                    curves = ContourLabeler.CurvesOnLayers(tr, db, layers);
                            }
                            // Columnas por las líneas de máxima pendiente (necesita la superficie); si no, rectas paralelas
                            var terrain = surf ?? SurfaceManager.Get(db);
                            bool flow = Math.Abs(o.AlignAngle) < 1e-9 && terrain != null;
                            if (Math.Abs(o.AlignAngle) < 1e-9 && terrain == null)
                                CadUtil.Msg("Sin superficie actual no se pueden seguir las líneas de máxima pendiente: se usan rectas perpendiculares a las curvas.");
                            using (var tr = db.TransactionManager.StartTransaction())
                            {
                                List<IList<XYZ>> paths;
                                if (flow)
                                {
                                    CadUtil.Msg("Trazando líneas de máxima pendiente...");
                                    var area = ContourLabeler.CurvesExtent(tr, curves);
                                    paths = FlowLines.Trace(terrain, area, new FlowLines.Options { Spacing = o.AlignSpacing }).Cast<IList<XYZ>>().ToList();
                                }
                                else
                                    paths = ContourLabeler.AlignedLines(tr, curves, o.AlignSpacing, o.AlignAngle)
                                        .Select(l => (IList<XYZ>)new List<XYZ> { new XYZ(l[0].X, l[0].Y, 0), new XYZ(l[1].X, l[1].Y, 0) }).ToList();
                                // Ejes de caminos y pistas (entre sus dos bordes): se etiquetan antes que las columnas
                                var roads = new List<IList<XYZ>>();
                                if (o.LabelRoads)
                                {
                                    var area = ContourLabeler.CurvesExtent(tr, curves);
                                    var edges = ContourLabeler.EdgesOnLayers(tr, db, LayerListEditor.SplitLayers(o.RoadLayers), area);
                                    roads = RoadAxes.FromEdges(edges, terrain: terrain).Cast<IList<XYZ>>().ToList();
                                    CadUtil.Msg(string.Format("Ejes de caminos: {0} tramos ({1:F0} m) a partir de {2} bordes.", roads.Count, roads.Sum(r => RasterOps.Length(r)), edges.Count));
                                }
                                var sw = System.Diagnostics.Stopwatch.StartNew();
                                var lab = new ContourLabeler(tr, db, o, terrain ?? surf)
                                {
                                    AvoidOverlap = o.AvoidOverlap, ShiftOnOverlap = true, ShiftLimit = o.MaxShift,
                                    SameValueDistance = Math.Max(10, o.AlignSpacing / 2)
                                };
                                lab.LabelAligned(curves, roads, paths);
                                tr.Commit();
                                CadUtil.Msg(string.Format("{0} etiquetas: {1} a lo largo de caminos y {2} en {3} {4} cada {5} m{6}{7} ({8:F0} s).", lab.Count, lab.OnRoads, lab.Count - lab.OnRoads, paths.Count,
                                    flow ? "líneas de máxima pendiente" : "líneas de dirección", CadUtil.F(o.AlignSpacing, 0),
                                    lab.Repeated > 0 ? "; " + lab.Repeated + " no repetidas (misma cota cerca)" : "",
                                    lab.Skipped > 0 ? "; " + lab.Skipped + " omitidas por no haber sitio libre" : "", sw.Elapsed.TotalSeconds));
                            }
                            break;
                        }
                    case ModoEtiquetado.Manual:
                        {
                            int total = 0;
                            while (true)
                            {
                                var peo = new PromptEntityOptions("\nDesigne la curva en el punto de la etiqueta (Intro para terminar): ") { AllowNone = true };
                                peo.SetRejectMessage("\nDebe ser una curva.");
                                peo.AddAllowedClass(typeof(Curve), false);
                                var r = doc.Editor.GetEntity(peo);
                                if (r.Status != PromptStatus.OK) break;
                                var pick = r.PickedPoint.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                                using (var tr = db.TransactionManager.StartTransaction())
                                {
                                    var c = (Curve)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                                    var on = c.GetClosestPointTo(new Point3d(pick.X, pick.Y, CadUtil.CurveZ(c, pick)), Vector3d.ZAxis, false);
                                    var lab = new ContourLabeler(tr, db, o, surf);
                                    lab.LabelAt(r.ObjectId, new[] { c.GetDistAtPoint(on) });
                                    total += lab.Count;
                                    tr.Commit();
                                }
                            }
                            CadUtil.Msg(total + " etiquetas.");
                            break;
                        }
                    case ModoEtiquetado.LineasDeDireccion:
                        {
                            int total = 0;
                            while (Prompts.Point("Primer punto de la línea de dirección (Intro para terminar): ", out var p1))
                            {
                                if (!Prompts.Point("Segundo punto: ", out var p2, p1)) break;
                                using (var tr = db.TransactionManager.StartTransaction())
                                {
                                    var curves = ContourLabeler.CurvesOnLayers(tr, db, layers);
                                    var lab = new ContourLabeler(tr, db, o, surf);
                                    lab.LabelAlongLine(curves, p1, p2);
                                    total += lab.Count;
                                    tr.Commit();
                                    CadUtil.Msg(lab.Count + " etiquetas.");
                                }
                            }
                            if (total > 0) CadUtil.Msg("Total: " + total + " etiquetas.");
                            break;
                        }
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITBORRAETIQ", CommandFlags.Modal)]
        public void DeleteLabels()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                // Etiquetas de curvas y cotas se distinguen aunque estén en la misma capa (p. ej. CV-COTAS)
                var what = Prompts.Keyword("¿Qué desea borrar: etiquetas de curvas, cotas situadas o ambas?", "Etiquetas", "Etiquetas", "Cotas", "Ambas");
                if (what == null) return;
                var where = Prompts.Keyword("¿Dónde? Designe una zona (ventana, captura, lazo...) o en todo el dibujo", "Designar", "Designar", "Todo");
                if (where == null) return;
                ObjectId[] only = null;
                if (where == "Designar")
                {
                    only = Prompts.Select("Designe la zona con las " + (what == "Cotas" ? "cotas" : what == "Ambas" ? "etiquetas y cotas" : "etiquetas") + " a borrar: ",
                        "MTEXT,TEXT");
                    if (only == null || only.Length == 0) return;
                }
                bool foreign = false;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    int f = ContourLabeler.CountForeignNumbers(tr, db, only);
                    if (f > 0)
                        foreign = Prompts.YesNo(f + " textos numéricos no son de ITCP (p. ej. de el programa de referencia). ¿Incluirlos? Se toman como etiqueta si están sobre una curva de su cota y como cota si no", false);
                }
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = ContourLabeler.DeleteLabels(tr, db, "", only, what != "Cotas", what != "Etiquetas", foreign, out int spots, out int fc);
                    tr.Commit();
                    CadUtil.Msg(string.Format("{0} borradas: {1} etiquetas de curvas y {2} cotas{3}{4}.", n, n - spots, spots,
                        spots > 0 ? " (con sus marcadores)" : "", fc > 0 ? "; " + fc + " eran textos de otros programas" : ""));
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITCOTAS", CommandFlags.Modal)]
        public void SpotHeights()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                var o = AppSettings.Current.Spots;
                if (!OptionsForm.Edit("Situar cotas", ref o)) return;
                AppSettings.Current.Spots = o;
                AppSettings.Save();
                var surf = SurfaceManager.Get(db);
                if (surf == null) CadUtil.Msg("Aviso: no hay superficie actual; se pedirá la cota de cada punto.");
                int n = 0;
                using (var keeper = new PromptKeeper(doc))
                while (true)
                {
                    // Mensaje corto: en una línea de comandos estrecha se siguen viendo las opciones
                    const string msg = "Punto a acotar o [Rejilla/Zona/Auto/Pistas]: ";
                    var ppo = new PromptPointOptions("") { AllowNone = true };
                    ppo.SetMessageAndKeywords("\n" + msg, "Rejilla Zona Auto Pistas");
                    keeper.Text = msg;
                    var r = doc.Editor.GetPoint(ppo);
                    keeper.Text = null;
                    if (r.Status == PromptStatus.Keyword && r.StringResult == "Pistas")
                    {
                        if (surf == null) { CadUtil.Msg("Esta opción necesita superficie actual."); continue; }
                        var ids = Prompts.Select("Seleccione los ejes de pistas o caminos (polilíneas, líneas, arcos): ", Prompts.CurveTypes);
                        if (ids == null || ids.Length == 0) continue;
                        double defInt = o.AutoRoadSpacing > 0 ? o.AutoRoadSpacing : o.AutoSpacing;
                        if (!Prompts.Double("Distancia entre cotas a lo largo de la pista <" + CadUtil.F(defInt, 1) + ">: ", defInt, out double inter) || inter <= 0) continue;
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            int k = SpotService.PlaceAlong(tr, db, surf, ids, inter, o);
                            tr.Commit();
                            n += k;
                            CadUtil.Msg(k + " cotas situadas a lo largo de " + ids.Length + " ejes" + SpotService.LastAdjust + ".");
                        }
                        continue;
                    }
                    if (r.Status == PromptStatus.Keyword && (r.StringResult == "Zona" || r.StringResult == "Auto"))
                    {
                        if (surf == null) { CadUtil.Msg("Esta opción necesita superficie actual."); continue; }
                        List<XYZ> zone = null;
                        if (r.StringResult == "Zona")
                        {
                            zone = Prompts.PickZone(doc.Editor, db);
                            if (zone == null) continue;
                        }
                        n += PlaceFlat(db, surf, zone, o);
                        continue;
                    }
                    if (r.Status == PromptStatus.Keyword)
                    {
                        if (surf == null) { CadUtil.Msg("La rejilla necesita superficie actual."); continue; }
                        if (!Prompts.Point("Primera esquina: ", out var a)) continue;
                        var cr = doc.Editor.GetCorner("\nEsquina opuesta: ", a.TransformBy(doc.Editor.CurrentUserCoordinateSystem.Inverse()));
                        if (cr.Status != PromptStatus.OK) continue;
                        var b = cr.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                        if (!Prompts.Double("Separación de la rejilla <" + o.GridSpacing + ">: ", o.GridSpacing, out double sp)) continue;
                        o.GridSpacing = sp;
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            int k = SpotService.PlaceGrid(tr, db, surf, a, b, o);
                            tr.Commit();
                            n += k;
                            CadUtil.Msg(k + " cotas situadas en rejilla" + SpotService.LastAdjust + ".");
                        }
                        continue;
                    }
                    if (r.Status != PromptStatus.OK) break;
                    var p = r.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                    // Un clic: la cota se lee del terreno; sólo se pide si el punto cae fuera de la superficie
                    if (surf != null && surf.TryGetZ(p.X, p.Y, out double z)) { }
                    else
                    {
                        // Fuera de la superficie (o sin superficie): Intro omite el punto
                        string why = surf != null ? "Punto fuera de la superficie. " : "";
                        if (!Prompts.DoubleOrSkip(why + "Cota (Intro para omitir): ", out z)) continue;
                    }
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        SpotService.Place(tr, db, p, z, o);
                        tr.Commit();
                    }
                    n++;
                }
                if (n > 0) CadUtil.Msg(n + " cotas situadas.");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static int PlaceFlat(Database db, ISurface surf, List<XYZ> zone, SpotOptions o)
        {
            CadUtil.Msg(string.Format("Buscando zonas con pendiente ≤ {0} % (separación {1} m){2}...",
                CadUtil.F(o.AutoMaxSlope, 1), CadUtil.F(o.AutoSpacing, 1), zone == null ? " en toda la superficie" : ""));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int k = SpotService.PlaceAuto(tr, db, surf, zone, o, out int existing);
                tr.Commit();
                int roads = SpotService.LastRoadCount;
                CadUtil.Msg(k + " cotas situadas: " + (k - roads) + " en zonas llanas y " + roads + " en pistas" +
                            (existing > 0 ? " (respetando " + existing + " cotas existentes de la capa)" : "") + SpotService.LastAdjust + ".");
                if (k == 0) CadUtil.Msg("No se ha encontrado terreno suficientemente llano: aumente la pendiente máxima o reduzca el radio llano.");
                return k;
            }
        }
    }
}
