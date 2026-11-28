using System;
using System.IO;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.MassCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Diagrama de masas (spec 044): ITMASAS calcula los volúmenes por tramo (dos <c>.TRA</c> o un segmento) o abre un <c>.DMS</c>, dibuja la curva por tramos o
    /// los bloques rectangulares con las capas de el programa de referencia y abre el cuadro de movimientos de tierras con vertederos, acopios y costes. El cálculo está en
    /// <c>IMTerra.Core/Masas</c>; aquí se piden los datos y se resuelven los clics sobre el dibujo.
    /// </summary>
    public class MassCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException || ex is MassException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static MassSettings Cfg { get { return AppSettings.Current.Masas; } }

        /// <summary>Eje del cuadro de opciones (opcional); nulo si no se indicó.</summary>
        static PlanAxis AxisOf(MassCadOptions o)
        {
            return string.IsNullOrWhiteSpace(o.AxisFile) ? null : CrossCommands.LoadAxisFile(o.AxisFile);
        }

        /// <summary>Dibuja y guarda con un origen dado; devuelve el resumen para la línea de comandos. Es lo que ejerce la sonda sin pedir clics.</summary>
        internal static string DrawAndSave(MassProject p, MassCadOptions o, double ox, double oy)
        {
            int n = MassService.Draw(p, o, ox, oy);
            string saved = MassService.Save(p, o);
            return "Dibujado el diagrama " + (o.Diagram == MasasTipo.Lineal ? "lineal" : "acumulado") + " (" + n + " entidades)." + (saved != null ? " Escrito en " + saved + "." : "");
        }

        /// <summary>«Aplicar»: redibuja los bloques con lo que queda tras los movimientos.</summary>
        internal static string Apply(MassProject p, MassCadOptions o, double ox, double oy)
        {
            var blocks = AppSettings.Clone(o);
            blocks.Diagram = MasasTipo.Acumulado;
            int n = MassService.Draw(p, blocks, ox, oy);
            return "Redibujados los bloques con lo que queda (" + n + " entidades).";
        }

        /// <summary>
        /// El cuadro de movimientos en bucle: se cierra para designar un bloque o una posición en el dibujo (clic sobre el borde del bloque), redibujar o
        /// encuadrar, y se vuelve a abrir con el mismo estado. Guarda el <c>.DMS</c> tras cada cambio.
        /// </summary>
        internal static void MovementsLoop(MassProject p, MassCadOptions o, string title, double ox, double oy)
        {
            var axis = AxisOf(o);
            var st = new MassFormState();
            while (true)
            {
                var act = MassForm.Show(p, st, axis != null, title);
                if (st.Changed)
                {
                    string saved = MassService.Save(p, o);
                    if (saved != null) CadUtil.Msg("Guardado " + saved + ".");
                    st.Changed = false;
                }
                switch (act)
                {
                    case MassAction.Close: return;
                    case MassAction.PickFrom: { string n = MassService.PickBlock("Seleccione el bloque de origen"); if (n != null) st.From = n; break; }
                    case MassAction.PickTo: { string n = MassService.PickBlock("Seleccione el bloque de destino"); if (n != null) st.To = n; break; }
                    case MassAction.PickSite:
                        {
                            double pk, off;
                            if (axis != null && MassService.PickPosition(axis, "Designe la posición del " + (st.PickingDump ? "vertedero" : "acopio") + ": ", out pk, out off)) { st.HasPending = true; st.PendingPk = pk; st.PendingOffset = off; }
                            break;
                        }
                    case MassAction.Apply: CadUtil.Msg(Apply(p, o, ox, oy)); break;
                    case MassAction.Locate: if (!MassService.Locate(st.LocateName)) CadUtil.Msg("** El bloque " + st.LocateName + " no está dibujado."); break;
                }
            }
        }

        [CommandMethod("ITCP", "ITMASAS", CommandFlags.Modal)]
        public void MassCmd()
        {
            try
            {
                var o = Cfg.Options;
                if (!OptionsForm.Edit("Diagrama de masas", ref o, "Diagrama de masas como el de el programa de referencia: volumen de desmonte y terraplén por tramo entre dos .TRA con los mismos P.K. (o de un segmento), con factores de esponjamiento y compactación. Dibuja la curva por tramos o los bloques rectangulares D1, T1… y abre el cuadro de movimientos de tierras: vertederos, acopios y tabla de costes, con la distancia y el coste de cada movimiento. El estado se guarda en un .DMS.")) return;
                Cfg.Options = o;
                if (!o.OpenExisting && !string.IsNullOrWhiteSpace(o.DmsFile) && File.Exists(Path.GetFullPath(o.DmsFile.Trim())) && !Prompts.YesNo("El fichero .DMS ya existe y se sobrescribirá con el nuevo cálculo (se pierden sus vertederos y movimientos). ¿Continuar?", false)) return;
                string title;
                var p = MassService.Compute(o, out title);
                CadUtil.Msg(MassService.Summary(p));
                double ox, oy;
                Point3d pt;
                if (Prompts.Point("Origen del diagrama de masas (o Intro para el último): ", out pt)) { ox = pt.X; oy = pt.Y; }
                else if (!MassService.LastOrigin(out ox, out oy)) { var tl = CrossDrawCommands.ViewTopLeftPublic(); ox = tl.X; oy = tl.Y; }
                CadUtil.Msg(DrawAndSave(p, o, ox, oy));
                AppSettings.Save();
                if (o.OpenMovements) MovementsLoop(p, o, title, ox, oy);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
