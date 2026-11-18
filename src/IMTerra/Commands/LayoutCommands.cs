using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.LayoutCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Presentaciones: retícula de coordenadas sobre una ventana (RETICULA.lsp v6) y escala del cajetín
    /// (AUTOESC.lsp v11). Sin diálogo en cada ejecución: un clic dentro de la ventana y listo.
    /// </summary>
    public class LayoutCommands
    {
        const string GridKind = "RETICULA";

        // ------------------------------------------------------------------ Retícula

        [CommandMethod("ITCP", "ITRETICULA", CommandFlags.Modal)]
        public void Grid() => RunGrid();

        [CommandMethod("ITCP", "RETICULA", CommandFlags.Modal)]
        public void GridAlias() => RunGrid();

        static readonly Regex ThousandsDots = new Regex(@"^\d{1,3}(\.\d{3})+$");

        /// <summary>Paso tecleado: 500, 1000, 1.000 (punto de miles), 2,5...</summary>
        internal static double ParseStep(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            s = s.Trim().Replace(" ", "");
            if (ThousandsDots.IsMatch(s)) s = s.Replace(".", "");
            else if (s.Contains(",") && !s.Contains(".")) s = s.Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0 ? v : 0;
        }

        static void RunGrid()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                if (!ViewportService.InLayout) { CadUtil.Msg("** La retícula se dibuja en una presentación (layout), no en Modelo."); return; }
                var o = AppSettings.Current.Grid;
                double factor = AppSettings.Current.ScaleBar.Factor;

                var pick = ViewportService.Pick(db, "Pinche dentro de la ventana gráfica: ", false);
                if (pick.Viewport.IsNull) return;

                GridView v;
                string vpHandle;
                long scale;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var vp = (Viewport)tr.GetObject(pick.Viewport, OpenMode.ForRead);
                    if (!ViewportService.IsPlan(vp)) CadUtil.Msg("** Aviso: la ventana no está en vista en planta; la retícula sólo es correcta en planta.");
                    if (vp.Height <= 0 || vp.Width <= 0 || vp.ViewHeight <= 0) { CadUtil.Msg("** La ventana no tiene un tamaño válido."); return; }
                    v = ViewportService.View(vp);
                    vpHandle = vp.Handle.ToString();
                    scale = ViewportService.Scale(vp, factor);
                    tr.Commit();
                }

                double deg = v.Theta * 180 / Math.PI;
                CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "  Escala   : 1:{0}   Giro de la vista: {1:0.###}°", ScaleBar.Thousands(scale), deg));
                CadUtil.Msg("  Extensión: X " + CoordinateGrid.Format(Math.Floor(v.MxMin)) + " - " + CoordinateGrid.Format(Math.Ceiling(v.MxMax))
                    + "   Y " + CoordinateGrid.Format(Math.Floor(v.MyMin)) + " - " + CoordinateGrid.Format(Math.Ceiling(v.MyMax)));

                // Paso: obligatorio, sin valor por defecto
                double step = 0;
                while (step <= 0)
                {
                    var ko = new PromptKeywordOptions("\nPaso de la retícula en m (100, 200, 500, 1000, 2000, 5000 u otro) [Personalizado/Opciones]: ")
                    { AllowNone = false, AllowArbitraryInput = true, AppendKeywordsToMessage = false };
                    ko.Keywords.Add("Personalizado");
                    ko.Keywords.Add("Opciones");
                    var kr = CadUtil.Ed.GetKeywords(ko);
                    if (kr.Status != PromptStatus.OK) return;
                    if (kr.StringResult == "Opciones")
                    {
                        if (OptionsForm.Edit("Retícula de coordenadas", ref o, "Medidas en unidades de papel (mm). La escala se calcula con el factor de unidades de la escala del cajetín (AE).")) { AppSettings.Current.Grid = o; AppSettings.Save(); }
                        continue;
                    }
                    if (kr.StringResult == "Personalizado")
                    {
                        var dr = CadUtil.Ed.GetDouble(new PromptDoubleOptions("\nPaso (m): ") { AllowNegative = false, AllowZero = false, AllowNone = false });
                        if (dr.Status != PromptStatus.OK) return;
                        step = dr.Value;
                        continue;
                    }
                    step = ParseStep(kr.StringResult);
                    if (step <= 0) CadUtil.Msg("** Paso no válido. Repita.");
                }

                var ek = Prompts.Keyword("Bordes a marcar [Ambos/Horizontal/Vertical] (horizontal = superior e inferior)", "Ambos", "Ambos", "Horizontal", "Vertical");
                if (ek == null) return;
                var edges = ek == "Horizontal" ? GridEdges.Horizontal : ek == "Vertical" ? GridEdges.Vertical : GridEdges.Ambos;

                CoordinateGrid.EstimateTicks(v, step, out int nx, out int ny);
                if ((nx > o.WarnTicks || ny > o.WarnTicks) &&
                    !Prompts.YesNo(string.Format("Se dibujarían unas {0} marcas en X y {1} en Y. ¿Continuar?", nx, ny), true)) return;

                var res = DrawGrid(db, pick.Viewport, v, step, edges, o, out int removed);
                CadUtil.Ed.Regen();

                CadUtil.Msg("Retícula creada" + (removed > 0 ? " (sustituye a la anterior de esta ventana)" : "") + ":");
                CadUtil.Msg("  Paso      : " + CoordinateGrid.Format(step) + " m");
                CadUtil.Msg("  Bordes    : " + ek);
                CadUtil.Msg("  Ticks sup : " + res.CountTop);
                CadUtil.Msg("  Ticks izq : " + res.CountLeft);
                CadUtil.Msg("  Cruces    : " + res.Crosses);
                CadUtil.Msg("  Etiquetas : " + res.TopRightLabel + " (sup-der) / " + res.BottomLeftLabel + " (inf-izq)");
                CadUtil.Msg("  Capa      : " + o.Layer + (o.LockLayer ? " (BLOQUEADA)" : ""));
                CadUtil.Msg("  (BORRARETICULA o ITBORRARETICULA para borrarla)");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Dibuja la retícula de una ventana en su presentación (sustituye la anterior de esa ventana).</summary>
        internal static GridResult DrawGrid(Database db, ObjectId vpId, GridView v, double step, GridEdges edges, GridOptions o, out int removed)
        {
            GridResult res;
            string vpHandle = vpId.Handle.ToString();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var space = ViewportService.CurrentSpace(tr, db, OpenMode.ForWrite);
                var layerId = CadUtil.EnsureLayer(tr, db, o.Layer, 7);
                var ltr = (LayerTableRecord)tr.GetObject(layerId, OpenMode.ForWrite);
                ltr.IsLocked = false;
                var style = CadUtil.EnsureTextStyle(tr, db, o.TextStyle);
                CadUtil.EnsureRegApp(tr, db);

                // Si la ventana ya tenía retícula de Terra, se sustituye
                removed = EraseGrid(tr, space, vpHandle);

                var widths = new Dictionary<string, double>();
                double Width(string s, double h)
                {
                    if (widths.TryGetValue(s + "|" + h, out double w)) return w;
                    w = MeasureText(db, space, style, s, h);
                    widths[s + "|" + h] = w;
                    return w;
                }
                res = CoordinateGrid.Generate(v, step, edges, o.ToStyle(), Width);

                string layer = ltr.Name;
                foreach (var l in res.Lines)
                {
                    var e = CadUtil.AddLine(tr, space, layer, new Point3d(l.X1, l.Y1, 0), new Point3d(l.X2, l.Y2, 0));
                    CadUtil.SetXData(e, GridKind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, vpHandle));
                }
                foreach (var t in res.Texts)
                {
                    var hm = t.Jh == 0 ? TextHorizontalMode.TextLeft : t.Jh == 1 ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextRight;
                    var vm = t.Jv == 0 ? TextVerticalMode.TextBase : t.Jv == 1 ? TextVerticalMode.TextBottom : TextVerticalMode.TextVerticalMid;
                    var e = CadUtil.AddText(tr, db, space, layer, style, t.Text, new Point3d(t.X, t.Y, 0), t.Height, 0, hm, vm);
                    CadUtil.SetXData(e, GridKind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, vpHandle));
                }
                if (o.LockLayer) ltr.IsLocked = true;
                tr.Commit();
            }
            return res;
        }

        /// <summary>Anchura real del texto con su estilo (como textbox en LISP), con un texto provisional que no se guarda.</summary>
        static double MeasureText(Database db, BlockTableRecord space, ObjectId style, string s, double h)
        {
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var owner = (BlockTableRecord)tr.GetObject(space.ObjectId, OpenMode.ForWrite);
                    var t = new DBText { TextString = s, Height = h, TextStyleId = style, Position = Point3d.Origin };
                    owner.AppendEntity(t);
                    tr.AddNewlyCreatedDBObject(t, true);
                    var e = t.GeometricExtents;
                    double w = e.MaxPoint.X - Math.Min(0, e.MinPoint.X);
                    tr.Abort();
                    if (w > 0) return w;
                }
            }
            catch { }
            return CoordinateGrid.DefaultWidth(s, h);
        }

        /// <summary>Borra las entidades de retícula de Terra de una ventana (por su identificador) en este espacio.</summary>
        static int EraseGrid(Transaction tr, BlockTableRecord space, string vpHandle)
        {
            int n = 0;
            foreach (ObjectId id in space)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                var x = CadUtil.GetXData(e);
                if (x == null || x.Length < 3 || (x[1].Value as string) != GridKind || (x[2].Value as string) != vpHandle) continue;
                var ltr = (LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForWrite);
                if (ltr.IsLocked) ltr.IsLocked = false;
                e.UpgradeOpen();
                e.Erase();
                n++;
            }
            return n;
        }

        [CommandMethod("ITCP", "ITBORRARETICULA", CommandFlags.Modal)]
        public void EraseGridCmd() => RunEraseGrid();

        [CommandMethod("ITCP", "BORRARETICULA", CommandFlags.Modal)]
        public void EraseGridAlias() => RunEraseGrid();

        /// <summary>
        /// Como BORRARETICULA: desbloquea la capa y borra todo lo que hay en ella (Intro), o sólo la retícula de una
        /// ventana pinchando dentro de ella.
        /// </summary>
        static void RunEraseGrid()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Grid;
                ObjectId vpId = ObjectId.Null;
                if (ViewportService.InLayout)
                {
                    var pick = ViewportService.Pick(db, "Pinche dentro de la ventana cuya retícula se borra o <Intro = toda la capa " + o.Layer + ">: ", false);
                    if (pick.Cancelled && !pick.Enter) return;
                    vpId = pick.Viewport;
                }
                int n = 0;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    if (!vpId.IsNull)
                    {
                        string h = vpId.Handle.ToString();
                        n = EraseGrid(tr, ViewportService.CurrentSpace(tr, db, OpenMode.ForRead), h);
                        if (lt.Has(o.Layer) && o.LockLayer) ((LayerTableRecord)tr.GetObject(lt[o.Layer], OpenMode.ForWrite)).IsLocked = true;
                    }
                    else
                    {
                        if (!lt.Has(o.Layer)) { CadUtil.Msg("No existe la capa " + o.Layer + "."); return; }
                        var ltr = (LayerTableRecord)tr.GetObject(lt[o.Layer], OpenMode.ForWrite);
                        ltr.IsLocked = false;
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        foreach (ObjectId bid in bt)
                        {
                            var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                            if (!btr.IsLayout) continue;
                            foreach (ObjectId id in btr)
                            {
                                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                                if (e == null || e.LayerId != ltr.ObjectId) continue;
                                e.UpgradeOpen();
                                e.Erase();
                                n++;
                            }
                        }
                    }
                    tr.Commit();
                }
                CadUtil.Msg(n + " objetos de retícula borrados" + (vpId.IsNull ? " (capa " + o.Layer + " desbloqueada)." : " de la ventana."));
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        // ------------------------------------------------------------------ Escala del cajetín

        [CommandMethod("ITCP", "ITAUTOESCALA", CommandFlags.Modal)]
        public void ScaleBarCmd() => RunScaleBar();

        [CommandMethod("ITCP", "AUTOESCALA", CommandFlags.Modal)]
        public void ScaleBarAlias1() => RunScaleBar();

        [CommandMethod("ITCP", "AE", CommandFlags.Modal)]
        public void ScaleBarAlias2() => RunScaleBar();

        static void RunScaleBar()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.ScaleBar;
                long e = 0;
                while (e <= 0)
                {
                    var pick = ViewportService.Pick(db, "Pinche dentro de la ventana gráfica o teclee la escala 1:", true, "Opciones");
                    if (pick.Text == "Opciones")
                    {
                        if (OptionsForm.Edit("Escala del cajetín", ref o, "Bloque " + o.BlockName + " con los atributos ESC_NUM y M1...M6.")) { AppSettings.Current.ScaleBar = o; AppSettings.Save(); }
                        continue;
                    }
                    if (pick.Text != null)
                    {
                        e = ScaleBar.Parse(pick.Text);
                        if (e <= 0) CadUtil.Msg("** Escala no válida. Repita.");
                        continue;
                    }
                    if (pick.Cancelled || pick.Viewport.IsNull) { CadUtil.Msg("** Operación cancelada."); return; }
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        e = ViewportService.Scale((Viewport)tr.GetObject(pick.Viewport, OpenMode.ForRead), o.Factor);
                        tr.Commit();
                    }
                    if (e > 0) CadUtil.Msg("Escala leída de la ventana: 1:" + ScaleBar.Thousands(e));
                    else CadUtil.Msg("** La ventana no tiene escala válida. Repita, o teclee la escala.");
                }
                Update(db, e, o);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>
        /// Escribe la escala en todas las inserciones del bloque de la presentación actual (y sólo de ella), pasando la
        /// inserción y los atributos a la capa del cajetín. Una sola transacción: un H lo deshace todo.
        /// </summary>
        internal static void Update(Database db, long e, ScaleBarOptions o)
        {
            var vals = ScaleBar.Values(e);
            int cnt = 0, sinAtt = 0, sinTags = 0;
            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var relock = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var layerId = CadUtil.EnsureLayer(tr, db, o.Layer, 7);
                var space = ViewportService.CurrentSpace(tr, db);
                var rx = RXObject.GetClass(typeof(BlockReference));
                void Unlock(ObjectId lid)
                {
                    var l = (LayerTableRecord)tr.GetObject(lid, OpenMode.ForRead);
                    if (!l.IsLocked) return;
                    l.UpgradeOpen();
                    l.IsLocked = false;
                    relock.Add(lid);
                }
                var prev = HostApplicationServices.WorkingDatabase;
                HostApplicationServices.WorkingDatabase = db;
                try
                {
                    foreach (ObjectId id in space)
                    {
                        if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                        var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        var def = (BlockTableRecord)tr.GetObject(br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord, OpenMode.ForRead);
                        if (!string.Equals(def.Name, o.BlockName, StringComparison.OrdinalIgnoreCase)) continue;
                        Unlock(br.LayerId);
                        Unlock(layerId);
                        br.UpgradeOpen();
                        if (br.LayerId != layerId) br.LayerId = layerId;
                        if (br.AttributeCollection.Count == 0) { sinAtt++; continue; }
                        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (ObjectId aid in br.AttributeCollection)
                        {
                            var att = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                            if (!vals.TryGetValue(att.Tag, out string val)) continue;
                            Unlock(att.LayerId);
                            att.UpgradeOpen();
                            att.TextString = val;
                            att.LayerId = layerId;
                            if (!(att.HorizontalMode == TextHorizontalMode.TextLeft && att.VerticalMode == TextVerticalMode.TextBase))
                                att.AdjustAlignment(db);
                            found.Add(att.Tag);
                        }
                        if (found.Count == 0) { sinTags++; continue; }
                        cnt++;
                        foreach (var t in ScaleBar.Tags) if (!found.Contains(t)) missing.Add(t);
                    }
                }
                finally { HostApplicationServices.WorkingDatabase = prev; }
                foreach (var lid in relock) ((LayerTableRecord)tr.GetObject(lid, OpenMode.ForWrite)).IsLocked = true;
                tr.Commit();
            }

            string lay = ViewportService.CurrentLayoutName;
            if (cnt > 0)
            {
                CadUtil.Msg(">> Escala actualizada a 1:" + ScaleBar.Thousands(e) + " en " + cnt + " inserción(es) de esta presentación.");
                if (missing.Count > 0) CadUtil.Msg("** Aviso: a alguna inserción le faltan los atributos " + string.Join(", ", missing) + ".");
                if (sinAtt + sinTags > 0) CadUtil.Msg("** Aviso: " + (sinAtt + sinTags) + " inserción(es) de \"" + o.BlockName + "\" sin los atributos ESC_NUM, M1...M6 (no actualizadas).");
                if (relock.Count > 0) CadUtil.Msg("   (capas bloqueadas desbloqueadas durante la actualización y vueltas a bloquear)");
            }
            else if (sinAtt + sinTags > 0)
            {
                CadUtil.Msg("** El bloque \"" + o.BlockName + "\" existe (" + (sinAtt + sinTags) + " inserción(es)) pero NO tiene los atributos ESC_NUM, M1...M6.");
                CadUtil.Msg("** Revise que los textos sean ATTDEF y redefina el bloque (BEDIT + ATTSYNC).");
            }
            else CadUtil.Msg("** No se encontró ninguna inserción del bloque \"" + o.BlockName + "\" en la presentación actual (" + lay + ").");
        }
    }
}
