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

[assembly: CommandClass(typeof(IMTerra.Commands.AxisDimensionCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Ejes ▸ Acotar y rotular (spec 061): <i>Acotar Eje</i>, <i>Borrar acotación</i>, <i>Rotular Alineaciones</i> y <i>Dibujar Diagrama Curvatura</i>.
    /// Cada salida tiene su <c>Run…</c> en <see cref="AxisDimensionService"/> para la sonda; lo último elegido se guarda en <c>config.xml</c> (D-3).
    /// </summary>
    public class AxisDimensionCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static AxisDimSettings Cfg { get { return AppSettings.Current.Axis.Dimension; } }

        static void Fail(System.Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static bool IsAxis(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = tr.GetObject(id, OpenMode.ForRead) is Polyline && AxisService.IsAxis(tr, id);
                tr.Commit();
                return ok;
            }
        }

        static PromptEntityOptions AxisOptions(string msg)
        {
            var po = new PromptEntityOptions("\n" + msg) { AllowNone = false };
            po.SetRejectMessage("\nLa entidad no es un eje");
            po.AddAllowedClass(typeof(Polyline), false); po.AddAllowedClass(typeof(Polyline2d), false);
            return po;
        }

        /// <summary>Designa un eje; <see cref="ObjectId.Null"/> si se anula o no es un eje.</summary>
        static ObjectId PickAxis(Database db, string msg)
        {
            var pr = CadUtil.Ed.GetEntity(AxisOptions(msg));
            if (pr.Status != PromptStatus.OK) return ObjectId.Null;
            if (!IsAxis(db, pr.ObjectId)) { CadUtil.Msg("La entidad no es un eje"); return ObjectId.Null; }
            return pr.ObjectId;
        }

        // ------------------------------------------------------------- Acotar Eje

        [CommandMethod("ITCP", "ITEJEACOTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void DimensionCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var po = AxisOptions("Acotar eje\nSeleccione un eje");
                po.Keywords.Add("Varios"); po.Keywords.Add("Todos");
                var pr = CadUtil.Ed.GetEntity(po);
                var ids = new List<ObjectId>();
                if (pr.Status == PromptStatus.OK)
                {
                    if (!IsAxis(db, pr.ObjectId)) { CadUtil.Msg("La entidad no es un eje"); return; }
                    ids.Add(pr.ObjectId);
                }
                else if (pr.Status == PromptStatus.Keyword && pr.StringResult == "Todos") ids.AddRange(AxisCreateCommands.FindAxes(db).Select(r => (ObjectId)r.Id));
                else if (pr.Status == PromptStatus.Keyword)
                {
                    var sel = Prompts.Select("Seleccione eje: ", "LWPOLYLINE,POLYLINE");
                    if (sel != null) ids.AddRange(sel.Where(i => IsAxis(db, i)));
                }
                else return;
                if (ids.Count == 0) { CadUtil.Msg("No hay ejes que acotar."); return; }
                PlanAxis one = ids.Count == 1 ? AxisCreateCommands.LoadAxis(db, ids[0], null) : null;
                var o = Cfg.ToOptions();
                using (var f = new AxisDimForm(o, CadUtil.TextStyleNames(), ids.Count == 1))
                {
                    if (one != null) f.EditPks = cur => EditPks(one, cur);
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK || f.Action != AxisDimAction.Ok) return;
                    o = f.Options;
                }
                if (ids.Count > 1) { o.UseSpecific = false; }
                Cfg.Set(o); AppSettings.Save();
                var sb = new StringBuilder();
                foreach (var id in ids) sb.Append(sb.Length > 0 ? "\n" : "").Append(AxisDimensionService.RunDimension(db, id, o.Clone()));
                CadUtil.Msg(sb.ToString());
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>«PKs del eje»: la lista de distancias; <i>Designar &lt;</i> toma el PK de un punto del dibujo y reabre el cuadro. Null si se anula.</summary>
        static List<double> EditPks(PlanAxis axis, List<double> current)
        {
            var pks = new List<double>(current);
            while (true)
                using (var f = new AxisPkListForm(pks))
                {
                    AcApp.ShowModalDialog(null, f, false);
                    if (f.Action == AxisPkListAction.Ok) return f.Pks;
                    if (f.Action != AxisPkListAction.Pick) return null;
                    pks = f.Pks;
                    Point3d p;
                    if (Prompts.Point("Designe un punto del eje: ", out p)) pks.Add(Math.Round(AxisQuery.Project(axis, p.X, p.Y).Pk, 3));
                }
        }

        // ------------------------------------------------------------- Borrar acotación

        [CommandMethod("ITCP", "ITEJEDESACOTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ClearCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var pr = CadUtil.Ed.GetEntity(AxisOptions("Borrar acotación\nSeleccione eje"));
                if (pr.Status != PromptStatus.OK) return;
                if (!IsAxis(db, pr.ObjectId))
                {
                    // como el programa de referencia, con una polilínea que no es un eje se ofrece convertirla
                    if (Prompts.YesNo("La polilínea designada no es un eje. ¿Desea convertirla?", true)) CadUtil.Msg("Convierta la polilínea con «Convertir Polilínea a Eje» (ITEJE) y vuelva a ejecutar el comando.");
                    return;
                }
                int n;
                CadUtil.Msg(AxisDimensionService.RunClear(db, pr.ObjectId, out n));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Rotular Alineaciones

        [CommandMethod("ITCP", "ITEJEROTULAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void TablesCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "Rotular alineaciones\nSeleccione eje: ");
                if (id.IsNull) return;
                using (var f = new AxisTableStyleForm())
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    if (f.MopChile) { CadUtil.Msg("El estilo «MOP Chile» queda pendiente en IM-Terra (spec 061, D-6): use el estilo REF."); return; }
                }
                double scale = 1;
                Point3d p;
                while (true)
                {
                    var o = new PromptPointOptions("\nDesigne una posicion para el <vertice inicial>/Escala: ") { AllowNone = false };
                    o.Keywords.Add("Escala");
                    var r = CadUtil.Ed.GetPoint(o);
                    if (r.Status == PromptStatus.Keyword) { if (!Prompts.Double("Escala <" + scale.ToString("0.###", Inv) + ">: ", scale, out scale) || !(scale > 0)) scale = 1; continue; }
                    if (r.Status != PromptStatus.OK) return;
                    p = r.Value.TransformBy(CadUtil.Ed.CurrentUserCoordinateSystem);
                    break;
                }
                CadUtil.Msg(AxisDimensionService.RunTables(db, id, p.X, p.Y, scale));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Dibujar Diagrama Curvatura

        [CommandMethod("ITCP", "ITEJECURVATURA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void CurvatureCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "Diagrama de curvatura\nSeleccione eje: ");
                if (id.IsNull) return;
                var axis = AxisCreateCommands.LoadAxis(db, id, null);
                double a, b, fa, h;
                using (var f = new AxisCurvatureForm(axis.StartPk, CurvatureDiagram.DefaultPkEnd(axis), Cfg.CurvatureFactor, Cfg.CurvatureTextHeight))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    a = f.PkStart; b = f.PkEnd; fa = f.Factor; h = f.TextHeight;
                }
                Cfg.CurvatureFactor = fa; Cfg.CurvatureTextHeight = h; AppSettings.Save();
                Point3d p;
                if (!Prompts.Point("Punto de inserción: ", out p)) return;
                CadUtil.Msg(AxisDimensionService.RunCurvature(db, id, a, b, fa, h, p.X, p.Y));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
