using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.AxisNormCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Ejes ▸ Utilidades ▸ <i>Comprobar Normativa…</i> (spec 062b): comprobación en planta con la norma 3.1-IC, con las preguntas de el programa de referencia por la
    /// línea de órdenes (D-3) y el resultado en la ventana de listados (RF-5). Velocidad, grupo y sentido se recuerdan en <c>config.xml</c> (D-6).
    /// </summary>
    public class AxisNormCommands
    {
        static AxisUtilSettings Cfg { get { return AppSettings.Current.Axis.Util; } }
        static string F4(double v) { return v.ToString("0.0000", CultureInfo.InvariantCulture); }

        static void Fail(System.Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>«Seleccione eje/Fichero:»: un eje del dibujo o un .EJE; null si se anula.</summary>
        internal static PlanAxis PickAxisOrFile(Database db, string msg)
        {
            var po = new PromptEntityOptions("\n" + msg) { AllowNone = false };
            po.SetRejectMessage("\nLa entidad no es un eje");
            po.AddAllowedClass(typeof(Polyline), false); po.AddAllowedClass(typeof(Polyline2d), false);
            po.Keywords.Add("Fichero");
            var pr = CadUtil.Ed.GetEntity(po);
            if (pr.Status == PromptStatus.Keyword)
            {
                using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de REF (*.EJE)|*.EJE|Todos (*.*)|*.*" })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return null;
                    return CrossCommands.LoadAxisFile(dlg.FileName);
                }
            }
            if (pr.Status != PromptStatus.OK) return null;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = AxisService.IsAxis(tr, pr.ObjectId);
                tr.Commit();
                if (!ok) { CadUtil.Msg("La entidad no es un eje"); return null; }
            }
            return AxisCreateCommands.LoadAxis(db, pr.ObjectId, null);
        }

        /// <summary>Rutina de la orden y de la sonda: comprueba el eje y devuelve el mensaje para la línea de órdenes.</summary>
        internal static string RunCheck(PlanAxis axis, NormRequest req, out NormReport rep)
        {
            rep = NormCheck31IC.Check(axis, req);
            if (rep.Rows.Count == 0) return "Sin errores de normativa";
            int errors = 0; foreach (var r in rep.Rows) if (!r.Warning) errors++;
            return "Comprobación de normativa (3.1-IC, " + F4(req.Speed) + " km/h, grupo " + req.Group + (req.OneWay ? ", sentido único" : ", doble sentido") + "): "
                + errors + " errores y " + (rep.Rows.Count - errors) + " advertencias.";
        }

        [CommandMethod("ITCP", "ITEJENORMATIVA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void NormCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var axis = PickAxisOrFile(db, "Comprobar Normativa\nSeleccione eje/Fichero: ");
                if (axis == null) return;
                double pki, pkf, vp;
                if (!Prompts.Double("P.K. Inicial <" + F4(axis.StartPk) + ">: ", axis.StartPk, out pki)) return;
                if (!Prompts.Double("P.K. Final <" + F4(axis.EndPk) + ">: ", axis.EndPk, out pkf)) return;
                while (true)
                {
                    if (!Prompts.Double("Velocidad de proyecto <" + F4(Cfg.NormSpeed) + ">: ", Cfg.NormSpeed, out vp)) return;
                    if (vp > 0) break;
                    CadUtil.Msg("** La velocidad de proyecto debe ser positiva.");
                }
                int group;
                while (true)
                {
                    double g;
                    if (!Prompts.Double("Grupo de carreteras <" + Cfg.NormGroup + ">: ", Cfg.NormGroup, out g)) return;
                    group = (int)Math.Round(g);
                    if (group >= 1 && group <= 3 && Math.Abs(g - group) < 1e-9) break;
                    CadUtil.Msg("** El grupo de carreteras debe ser 1, 2 o 3.");
                }
                var k = Prompts.Keyword("Sentido de circulación único?", Cfg.NormOneWay ? "Si" : "No", "Si", "No");
                if (k == null) return;
                bool oneWay = k == "Si";
                k = Prompts.Keyword("¿Mostrar también lo que se cumple?", Cfg.NormShowPassed ? "Si" : "No", "Si", "No");
                if (k == null) return;
                bool showPassed = k == "Si";
                Cfg.NormSpeed = vp; Cfg.NormGroup = group; Cfg.NormOneWay = oneWay; Cfg.NormShowPassed = showPassed; AppSettings.Save();

                NormReport rep;
                CadUtil.Msg(RunCheck(axis, new NormRequest { StartPk = pki, EndPk = pkf, Speed = vp, Group = group, OneWay = oneWay }, out rep));
                if (rep.Rows.Count > 0)
                    using (var f = new ListingForm(NormCheck31IC.ToTable(rep.Rows, false), AppSettings.Current.Listing)) AcApp.ShowModalDialog(null, f, false);
                if (showPassed && rep.Passed.Count > 0)
                    using (var f = new ListingForm(NormCheck31IC.ToTable(rep.Passed, true), AppSettings.Current.Listing)) AcApp.ShowModalDialog(null, f, false);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
