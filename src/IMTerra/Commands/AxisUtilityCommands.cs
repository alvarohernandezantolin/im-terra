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

[assembly: CommandClass(typeof(IMTerra.Commands.AxisUtilityCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Ejes ▸ Utilidades (spec 062): <i>Distancias entre Ejes</i>, <i>Intersecciones entre Ejes…</i> y <i>Convertir Eje a Polilínea</i>. Lo último elegido se
    /// guarda en <c>config.xml</c> (D-8); el listado va en la ventana de listados de IM-Terra (D-2).
    /// </summary>
    public class AxisUtilityCommands
    {
        static AxisUtilSettings Cfg { get { return AppSettings.Current.Axis.Util; } }

        static void Fail(System.Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static bool IsAxis(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = (tr.GetObject(id, OpenMode.ForRead) is Polyline || tr.GetObject(id, OpenMode.ForRead) is Polyline2d) && AxisService.IsAxis(tr, id);
                tr.Commit();
                return ok;
            }
        }

        /// <summary>Designa un eje; <see cref="ObjectId.Null"/> si se anula o no es un eje.</summary>
        static ObjectId PickAxis(Database db, string msg)
        {
            var po = new PromptEntityOptions("\n" + msg) { AllowNone = false };
            po.SetRejectMessage("\nLa entidad no es un eje");
            po.AddAllowedClass(typeof(Polyline), false); po.AddAllowedClass(typeof(Polyline2d), false);
            var pr = CadUtil.Ed.GetEntity(po);
            if (pr.Status != PromptStatus.OK) return ObjectId.Null;
            if (!IsAxis(db, pr.ObjectId)) { CadUtil.Msg("La entidad no es un eje"); return ObjectId.Null; }
            return pr.ObjectId;
        }

        // ------------------------------------------------------------- Distancias entre Ejes

        [CommandMethod("ITCP", "ITEJEDISTANCIAS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void DistancesCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var a = PickAxis(db, "Eje Principal\nSeleccione eje: ");
                if (a.IsNull) return;
                var b = PickAxis(db, "Eje Secundario\nSeleccione eje: ");
                if (b.IsNull) return;
                if (a == b) { CadUtil.Msg("Los ejes deben ser diferentes"); return; }
                var main = AxisCreateCommands.LoadAxis(db, a, null);
                var sec = AxisCreateCommands.LoadAxis(db, b, null);
                var c = Cfg;
                var last = new DistanceRequest { StartPk = main.StartPk, EndPk = main.EndPk, Interval = c.DistInterval, MainOffset = c.DistMainOffset, SecondaryOffset = c.DistSecondaryOffset, Mode = c.DistMode == 1 ? DistanceMode.Secondary : DistanceMode.Principal };
                DistanceRequest req;
                using (var f = new AxisDistancesForm(main.StartPk, main.EndPk, sec.StartPk, sec.EndPk, last))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    req = f.Request;
                }
                c.DistMode = req.Mode == DistanceMode.Secondary ? 1 : 0; c.DistInterval = req.Interval; c.DistMainOffset = req.MainOffset; c.DistSecondaryOffset = req.SecondaryOffset;
                AppSettings.Save();
                var table = RunDistances(main, sec, req);
                if (table == null) { CadUtil.Msg("No hay puntos con solución para esos ejes y PK."); return; }
                using (var f = new ListingForm(table, AppSettings.Current.Listing)) AcApp.ShowModalDialog(null, f, false);
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Rutina del comando y de la sonda: el listado de distancias, o null si no hay ninguna fila.</summary>
        internal static ListingTable RunDistances(PlanAxis main, PlanAxis sec, DistanceRequest req)
        {
            var rows = AxisDistances.Compute(main, sec, req);
            return rows.Count == 0 ? null : AxisDistances.ToTable(rows);
        }

        // ------------------------------------------------------------- Intersecciones entre Ejes

        [CommandMethod("ITCP", "ITEJEINTERSEC", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void IntersectionsCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var items = new List<AxisSetItem>();
                while (true)
                {
                    using (var f = new AxisSetForm(items) { FileLoader = CrossCommands.LoadAxisFile })
                    {
                        var dr = AcApp.ShowModalDialog(null, f, false);
                        if (f.Action == AxisSetAction.Cancel || (dr != DialogResult.OK && f.Action != AxisSetAction.AddFromDrawing)) return;
                        if (f.Action == AxisSetAction.Ok) break;
                    }
                    var sel = Prompts.Select("Seleccione ejes: ", "LWPOLYLINE,POLYLINE");
                    if (sel == null) continue;
                    foreach (var id in sel.Where(i => IsAxis(db, i)))
                    {
                        string key = "H" + id.Handle.Value.ToString("X");
                        if (items.Any(i => i.Key == key)) continue;
                        var axis = AxisCreateCommands.LoadAxis(db, id, null);
                        items.Add(new AxisSetItem { Axis = axis, Key = key, Source = "Dibujo (" + key.Substring(1) + ")" });
                    }
                }
                if (items.Count < 2) { CadUtil.Msg("Se necesitan al menos dos ejes."); return; }
                var axes = items.OrderBy(i => i.Axis.Name, StringComparer.OrdinalIgnoreCase).Select(i => i.Axis).ToList();
                var crossings = AxisIntersections.All(axes);
                if (crossings.Count == 0) { CadUtil.Msg("No hay intersecciones"); return; }
                var table = AxisIntersections.ToTable(axes, crossings);
                while (true)
                {
                    int selected;
                    AxisInterAction act;
                    using (var f = new AxisInterResultForm(table))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        act = f.Action; selected = f.Selected;
                    }
                    if (act == AxisInterAction.Close) return;
                    if (act == AxisInterAction.Locate)
                    {
                        var c = crossings[selected];
                        Prompts.ZoomCenter(c.X, c.Y, 100);
                        CadUtil.Msg("Intersección " + axes[c.First].Name + "/" + axes[c.Second].Name + " en (" + c.X.ToString("0.000", CultureInfo.InvariantCulture) + ", " + c.Y.ToString("0.000", CultureInfo.InvariantCulture) + ").");
                        continue;
                    }
                    var u = Cfg;
                    AxisInterDrawForm d;
                    using (d = new AxisInterDrawForm(u, AxisUtilityService.LayerNames(db)))
                    {
                        if (AcApp.ShowModalDialog(null, d, false) != DialogResult.OK) continue;
                        u.DrawScale = d.Scale; u.DrawTextHeight = d.TextHeight; u.DrawLayer = d.Layer; u.DrawEraseOld = d.EraseOld; u.DrawIncludeEnds = d.IncludeEnds;
                    }
                    AppSettings.Save();
                    CadUtil.Msg(RunDrawIntersections(db, axes, act == AxisInterAction.Draw ? new List<AxisCrossing> { crossings[selected] } : crossings, act == AxisInterAction.DrawAll && u.DrawIncludeEnds, u));
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Rutina del comando y de la sonda: dibuja los rótulos de los cruces dados (y de los extremos). Devuelve el mensaje.</summary>
        internal static string RunDrawIntersections(Database db, IList<PlanAxis> axes, IList<AxisCrossing> crossings, bool includeEnds, AxisUtilSettings u)
        {
            var labels = AxisIntersections.Labels(axes, crossings, includeEnds, u.DrawTextHeight, u.DrawScale);
            int erased;
            int n = AxisUtilityService.DrawIntersections(db, labels, u.DrawLayer, u.DrawEraseOld, out erased);
            return "Intersecciones dibujadas: " + n + (n == 1 ? " rótulo" : " rótulos") + " en la capa " + u.DrawLayer
                + (erased == 1 ? " (borrado 1 anterior)." : erased > 1 ? " (borrados " + erased + " anteriores)." : ".");
        }

        // ------------------------------------------------------------- Convertir Eje a Polilínea

        [CommandMethod("ITCP", "ITEJEAPOLI", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ToPolylineCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "Convertir Eje a Polilínea\nSeleccione eje: ");
                if (id.IsNull) return;
                double iv;
                while (true)
                {
                    if (!Prompts.Double("Intervalo de discretización de clotoides <" + Cfg.PolyInterval.ToString("0.0000", CultureInfo.InvariantCulture) + ">: ", Cfg.PolyInterval, out iv)) return;
                    if (iv > 0) break;
                    CadUtil.Msg("** Intervalo no válido.");
                }
                Cfg.PolyInterval = iv; AppSettings.Save();
                int n, erased; ObjectId created;
                CadUtil.Msg(AxisUtilityService.RunToPolyline(db, id, iv, out n, out erased, out created));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
