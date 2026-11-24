using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.SegmentCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Segmento de vial propio (spec 032a): definir un <c>.ITSEG</c> que agrupa por referencia los ficheros de un vial, informe por PK y verificación.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Segment</c>); aquí se piden los datos y se escribe o muestra el resultado.
    /// Los comandos no modifican el dibujo.
    /// </summary>
    public class SegmentCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static SegmentSettings Cfg { get { return AppSettings.Current.Segmentos; } }

        static string RequireFile(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return path.Trim();
        }

        /// <summary>Lee un .ITSEG y devuelve su segmento y su carpeta.</summary>
        internal static RoadSegment LoadSegment(string file, out string folder)
        {
            file = Path.GetFullPath(RequireFile(file, "fichero .ITSEG"));
            if (!File.Exists(file)) throw new FileNotFoundException("No existe el segmento: " + file, file);
            folder = Path.GetDirectoryName(file);
            var seg = SegmentText.Read(file);
            if (string.IsNullOrWhiteSpace(seg.Name)) seg.Name = Path.GetFileNameWithoutExtension(file);
            return seg;
        }

        static string Describe(RoadSegment seg)
        {
            var sb = new StringBuilder();
            foreach (var c in seg.Components)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(c.Kind.ToString().ToLowerInvariant());
                if (c.PkEnd > c.PkStart) sb.Append(" ").Append(F(c.PkStart)).Append("-").Append(F(c.PkEnd));
            }
            return sb.ToString();
        }

        static string IssuesText(IList<SegmentIssue> issues, int max = 12)
        {
            if (issues.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var i in issues.Take(max)) sb.Append("\n  · ").Append(i);
            if (issues.Count > max) sb.Append("\n  · … y ").Append(issues.Count - max).Append(" más");
            return sb.ToString();
        }

        static string StateText(SegmentState s)
        {
            return s == SegmentState.NoGenerado ? "No generado (hay errores)" : s == SegmentState.GeneradoConAvisos ? "Generado con avisos" : "Generado sin errores";
        }

        // ------------------------------------------------------------------ Definir

        /// <summary>Crea el .ITSEG (spec 032a, RF-1 a RF-3, RF-11) y devuelve el mensaje de resultado.</summary>
        internal static string RunDefine(SegmentDefineOptions o)
        {
            string file = Path.GetFullPath(RequireFile(o.SegmentFile, "fichero .ITSEG de salida"));
            if (!string.Equals(Path.GetExtension(file), ".itseg", StringComparison.OrdinalIgnoreCase)) file += ".ITSEG";
            if (File.Exists(file) && !o.Overwrite) throw new IOException("El segmento ya existe y no se ha pedido sobrescribirlo: " + file);
            string folder = Path.GetDirectoryName(file);
            string name = Path.GetFileNameWithoutExtension(file);
            Directory.CreateDirectory(folder);

            var files = new Dictionary<SegmentComponentKind, string>();
            if (o.Automatic)
            {
                var auto = SegmentAuto.Build(folder, name);
                foreach (var c in auto.Components) files[c.Kind] = SegmentFiles.FullPath(folder, c);
            }
            Action<SegmentComponentKind, string> set = (k, p) => { if (!string.IsNullOrWhiteSpace(p)) files[k] = p.Trim(); };
            set(SegmentComponentKind.Eje, o.AxisFile); set(SegmentComponentKind.Longitudinal, o.ProfileFile); set(SegmentComponentKind.Transversales, o.CrossFile);
            set(SegmentComponentKind.Rasante, o.GradeFile); set(SegmentComponentKind.Peraltes, o.PeralFile); set(SegmentComponentKind.Sobreanchos, o.WideningFile);
            set(SegmentComponentKind.Seccion, o.SectionFile);

            var seg = SegmentFiles.FromFiles(name, folder, files);
            string why;
            if (!seg.IsValid(out why)) throw new InvalidOperationException(why + " Indique el fichero o use Automático con ficheros que se llamen «" + name + "».");
            SegmentText.Write(file, seg);
            var issues = new List<SegmentIssue>();
            var state = SegmentVerify.Check(seg, folder, issues);
            return "Segmento «" + name + "» guardado en " + file + ": " + Describe(seg) + ".\nEstado: " + StateText(state) + "." + IssuesText(issues);
        }

        [CommandMethod("ITCP", "ITSEGDEFINIR", CommandFlags.Modal)]
        public void DefineCmd()
        {
            try
            {
                var o = Cfg.Define;
                if (!OptionsForm.Edit("Definir segmento", ref o, "Reúne el eje, la longitudinal, las transversales, la rasante, los peraltes, los sobreanchos y la sección tipo de un vial en un fichero .ITSEG de IM-Terra (con rutas relativas, para poder moverlo). No lee ni escribe el .SEG de el programa de referencia.")) return;
                Cfg.Define = o;
                CadUtil.Msg(RunDefine(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Informe

        /// <summary>Genera el informe del segmento; si hay fichero de salida lo escribe. Devuelve el mensaje y deja la tabla en <paramref name="table"/>.</summary>
        internal static string RunReport(SegmentReportCadOptions o, out ListingTable table)
        {
            string folder;
            var seg = LoadSegment(o.SegmentFile, out folder);
            var eje = seg.Find(SegmentComponentKind.Eje);
            if (eje == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            double p1 = o.PkEnd > 0 ? o.PkEnd : eje.PkEnd;
            table = SegmentReport.Build(seg, folder, new SegmentReportOptions { PkStart = o.PkStart, PkEnd = p1, Interval = o.Interval, Singular = o.Singular });
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = o.OutputFile.Trim();
                if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) ListingCsv.Write(path, table, FieldSeparator.PuntoYComa, false, true);
                else ListingText.Write(path, table, false);
                saved = " Escrito en " + path + ".";
            }
            return "Informe del segmento «" + seg.Name + "»: " + table.Rows.Count + " filas entre PK " + F(o.PkStart) + " y " + F(p1) + "." + saved;
        }

        [CommandMethod("ITCP", "ITSEGINFORME", CommandFlags.Modal)]
        public void ReportCmd()
        {
            try
            {
                var o = Cfg.Report;
                if (!OptionsForm.Edit("Informe del segmento", ref o, "Posición, azimut, radio, cota y pendiente de la rasante, peralte y sobreancho de cada PK de un rango: por intervalo y/o en los puntos singulares.")) return;
                Cfg.Report = o;
                ListingTable table;
                string msg = RunReport(o, out table);
                var lines = ListingText.Render(table, false).Replace("\r\n", "\n").Split('\n');
                CadUtil.Msg(msg + "\n" + string.Join("\n", lines.Take(14)) + (lines.Length > 14 ? "\n… (use un fichero de salida para ver todo el informe)" : ""));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Verificar

        /// <summary>Verifica el segmento y devuelve el estado y el texto de resultado.</summary>
        internal static string RunVerify(SegmentVerifyCadOptions o, out SegmentState state)
        {
            string folder;
            var seg = LoadSegment(o.SegmentFile, out folder);
            var issues = new List<SegmentIssue>();
            state = SegmentVerify.Check(seg, folder, issues);
            return "Segmento «" + seg.Name + "»: " + StateText(state) + " (" + issues.Count(i => i.IsError) + " errores, " + issues.Count(i => !i.IsError) + " avisos)." + IssuesText(issues);
        }

        [CommandMethod("ITCP", "ITSEGVERIFICAR", CommandFlags.Modal)]
        public void VerifyCmd()
        {
            try
            {
                var o = Cfg.Verify;
                if (!OptionsForm.Edit("Verificar segmento", ref o, "Comprueba que los componentes del segmento existen, se leen y no son más nuevos que el segmento, y que cubren el eje.")) return;
                Cfg.Verify = o;
                SegmentState st;
                CadUtil.Msg(RunVerify(o, out st));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
