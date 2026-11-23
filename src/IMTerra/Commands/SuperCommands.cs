using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.SuperCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Peraltes y sobreanchos (spec 028): generar el .PER y el .SOB de un eje, listar y editar los ficheros e invertir el peralte.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Superelevation</c> y <c>Road</c>); aquí se piden los datos y se escribe el resultado.
    /// </summary>
    public class SuperCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static SuperSettings Cfg { get { return AppSettings.Current.Peraltes; } }

        static string WarningText(IList<string> warnings, int max = 6)
        {
            if (warnings.Count == 0) return "";
            var sb = new StringBuilder("\n** " + warnings.Count + " avisos:");
            foreach (string w in warnings.Take(max)) sb.Append("\n  · ").Append(w);
            if (warnings.Count > max) sb.Append("\n  · … y ").Append(warnings.Count - max).Append(" más");
            return sb.ToString();
        }

        /// <summary>Tabla de peraltes: el .dat indicado o, si no hay, la propia («velocidad radio peralte; …»).</summary>
        internal static PeralTable LoadPeralTable(string file, string own)
        {
            if (!string.IsNullOrWhiteSpace(file)) return PeralTable.Read(file.Trim());
            if (!string.IsNullOrWhiteSpace(own)) return PeralTable.Parse(own.Replace(';', '\n'), "tabla propia");
            throw new InvalidOperationException("Indique una tabla de peraltes (.dat de el programa de referencia) o escriba una tabla propia.");
        }

        internal static SobTable LoadSobTable(string file, string own)
        {
            if (!string.IsNullOrWhiteSpace(file)) return SobTable.Read(file.Trim());
            if (!string.IsNullOrWhiteSpace(own)) return SobTable.Parse(own.Replace(';', '\n'), "tabla propia");
            throw new InvalidOperationException("Indique una tabla de sobreanchos (.tsb de el programa de referencia) o escriba una tabla propia.");
        }

        static PlanAxis LoadAxis(Database db, ObjectId axisId, List<string> warnings)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string w;
                var axis = AxisService.Load(tr, axisId, out w);
                if (w != null) warnings.Add(w);
                tr.Commit();
                return axis;
            }
        }

        static bool Pick(out ObjectId axis)
        {
            axis = ObjectId.Null;
            var ax = Prompts.Select("Designe el eje: ", "LWPOLYLINE,POLYLINE");
            if (ax == null || ax.Length == 0) return false;
            axis = ax[0];
            return true;
        }

        // ------------------------------------------------------------------ Generar peralte

        internal static string RunPeralGen(Database db, ObjectId axisId, PeralGenOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.OutputFile)) throw new FormatException("Indique el fichero .PER de salida.");
            var warnings = new List<string>();
            var axis = LoadAxis(db, axisId, warnings);
            var table = LoadPeralTable(o.TableFile, o.OwnTable);
            var prm = table.HasParameters ? table.Parameters : new PeralParameters { Bombeo = o.Bombeo };
            var doc = PeralGenerator.Generate(axis, table, o.Speed, prm, warnings);
            PerFile.Write(doc, o.OutputFile.Trim(), o.Overwrite);
            return "Peralte generado: " + doc.Rows.Count + " vértices entre PK " + F(doc.Rows[0].Pk) + " y " + F(doc.Rows[doc.Rows.Count - 1].Pk) + " en " + o.OutputFile.Trim() + "." + WarningText(warnings);
        }

        [CommandMethod("ITCP", "ITPERALGEN", CommandFlags.Modal)]
        public void PeralGenCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.PeralGen;
                if (!OptionsForm.Edit("Generar peraltes de un eje", ref o, "Calcula el diagrama de peraltes de un eje (transiciones de 4·P metros centradas en el inicio de cada curva, curvas próximas y efecto diábolo) con una tabla de peraltes y lo guarda en un .PER de el programa de referencia.")) return;
                Cfg.PeralGen = o;
                if (!Pick(out var ax)) return;
                CadUtil.Msg(RunPeralGen(db, ax, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Generar sobreancho

        internal static string RunSobGen(Database db, ObjectId axisId, SobGenOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.OutputFile)) throw new FormatException("Indique el fichero .SOB de salida.");
            var warnings = new List<string>();
            var axis = LoadAxis(db, axisId, warnings);
            var table = LoadSobTable(o.TableFile, o.OwnTable);
            var doc = SobGenerator.Generate(axis, table, o.Speed, warnings);
            SobFile.Write(doc, o.OutputFile.Trim(), o.Overwrite);
            return "Sobreancho generado (" + (table.Name.Length > 0 ? table.Name : "tabla propia") + ", " + F(o.Speed) + " km/h): " + doc.Rows.Count + " vértices en " + o.OutputFile.Trim() + "." + WarningText(warnings);
        }

        [CommandMethod("ITCP", "ITSOBGEN", CommandFlags.Modal)]
        public void SobGenCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.SobGen;
                if (!OptionsForm.Edit("Generar sobreanchos de un eje", ref o, "Calcula el sobreancho de un eje para un vehículo (tabla radio → sobreancho por velocidad; rampas de 30 m) y lo guarda en un .SOB de el programa de referencia.")) return;
                Cfg.SobGen = o;
                if (!Pick(out var ax)) return;
                CadUtil.Msg(RunSobGen(db, ax, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Listar y editar

        static string Listing(IList<PerSobListing.Row> rows, bool per, IList<bool> marks)
        {
            var sb = new StringBuilder(per ? "     PK    Izq    Der" : "     PK    Izq    Der");
            int n = 0;
            foreach (var r in rows)
            {
                if (n++ >= 200) { sb.Append("\n… y ").Append(rows.Count - 200).Append(" filas más"); break; }
                sb.Append("\n").Append(RoadText.FormatFixed(r.Pk, 9, 3)).Append(RoadText.FormatFixed(r.Left, 7, 3)).Append(RoadText.FormatFixed(r.Right, 7, 3));
                if (per && marks != null && marks[n - 1]) sb.Append("  B");
            }
            return sb.ToString();
        }

        internal static string RunPeralEdit(PeralEditOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .PER.");
            var d = PerFile.Read(o.File.Trim());
            if (o.Operation == OperacionPeralte.Listar)
            {
                var rows = o.Interval > 0 ? PerSobListing.AtInterval(d, o.Interval) : PerSobListing.AtVertices(d);
                var marks = rows.Select(r => d.Rows.Any(x => Math.Abs(x.Pk - r.Pk) < 5e-4 && x.Mark == "B")).ToList();
                return "Peralte de " + o.File.Trim() + ": " + d.Rows.Count + " vértices, PK " + F(d.Rows[0].Pk) + " a " + F(d.Rows[d.Rows.Count - 1].Pk) + ".\n" + Listing(rows, true, marks);
            }
            switch (o.Operation)
            {
                case OperacionPeralte.Insertar: PerEdit.Insert(d, o.Pk, o.Left, o.Right, o.Bombeo); break;
                case OperacionPeralte.Borrar: PerEdit.Remove(d, o.Pk); break;
                case OperacionPeralte.Modificar: PerEdit.Modify(d, o.Pk, o.Left, o.Right, o.Bombeo); break;
                case OperacionPeralte.Desplazar: PerEdit.ShiftStart(d, o.NewStart); break;
            }
            PerEdit.Validate(d);
            string path = string.IsNullOrWhiteSpace(o.OutputFile) ? o.File.Trim() : o.OutputFile.Trim();
            PerFile.Write(d, path, string.IsNullOrWhiteSpace(o.OutputFile));
            return "Peralte editado (" + o.Operation + "): " + d.Rows.Count + " vértices guardados en " + path + ".";
        }

        [CommandMethod("ITCP", "ITPERALLIST", CommandFlags.Modal)]
        public void PeralListCmd()
        {
            try
            {
                var o = Cfg.PeralEdit;
                if (!OptionsForm.Edit("Listar y editar un .PER", ref o, "Lista los vértices del peralte (o un intervalo con interpolación) y permite insertar, borrar, modificar o desplazar vértices.")) return;
                Cfg.PeralEdit = o;
                CadUtil.Msg(RunPeralEdit(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunSobEdit(SobEditOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .SOB.");
            var d = SobFile.Read(o.File.Trim());
            if (o.Operation == OperacionPeralte.Listar)
            {
                var rows = o.Interval > 0 ? PerSobListing.AtInterval(d, o.Interval) : PerSobListing.AtVertices(d);
                return "Sobreancho de " + o.File.Trim() + ": " + d.Rows.Count + " vértices, PK " + F(d.Rows[0].Pk) + " a " + F(d.Rows[d.Rows.Count - 1].Pk) + ".\n" + Listing(rows, false, null);
            }
            switch (o.Operation)
            {
                case OperacionPeralte.Insertar: SobEdit.Insert(d, o.Pk, o.Left, o.Right); break;
                case OperacionPeralte.Borrar: SobEdit.Remove(d, o.Pk); break;
                case OperacionPeralte.Modificar: SobEdit.Modify(d, o.Pk, o.Left, o.Right); break;
                case OperacionPeralte.Desplazar: SobEdit.ShiftStart(d, o.NewStart); break;
            }
            SobEdit.Validate(d);
            string path = string.IsNullOrWhiteSpace(o.OutputFile) ? o.File.Trim() : o.OutputFile.Trim();
            SobFile.Write(d, path, string.IsNullOrWhiteSpace(o.OutputFile));
            return "Sobreancho editado (" + o.Operation + "): " + d.Rows.Count + " vértices guardados en " + path + ".";
        }

        [CommandMethod("ITCP", "ITSOBLIST", CommandFlags.Modal)]
        public void SobListCmd()
        {
            try
            {
                var o = Cfg.SobEdit;
                if (!OptionsForm.Edit("Listar y editar un .SOB", ref o, "Lista los vértices del sobreancho (o un intervalo con interpolación) y permite insertar, borrar, modificar o desplazar vértices.")) return;
                Cfg.SobEdit = o;
                CadUtil.Msg(RunSobEdit(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Invertir

        internal static string RunPeralInvert(PeralInvertOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .PER.");
            var d = PerFile.Read(o.File.Trim());
            PerEdit.Invert(d);
            string path = string.IsNullOrWhiteSpace(o.OutputFile) ? o.File.Trim() : o.OutputFile.Trim();
            PerFile.Write(d, path, string.IsNullOrWhiteSpace(o.OutputFile));
            return "Peralte invertido (izquierda y derecha intercambiadas, bombeo conservado): " + d.Rows.Count + " vértices en " + path + ".";
        }

        [CommandMethod("ITCP", "ITPERALINV", CommandFlags.Modal)]
        public void PeralInvertCmd()
        {
            try
            {
                var o = Cfg.PeralInvert;
                if (!OptionsForm.Edit("Invertir el peralte", ref o, "Intercambia el peralte izquierdo y derecho de un .PER manteniendo el bombeo.")) return;
                Cfg.PeralInvert = o;
                CadUtil.Msg(RunPeralInvert(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
