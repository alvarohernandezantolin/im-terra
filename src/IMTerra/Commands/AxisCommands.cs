using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.AxisCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Eje en planta de rectas y arcos (spec 006a): convertir una polilínea en eje, consultar PK/azimut/radio/desplazamiento, listar, exportar e importar .EJE.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Axis</c>); aquí se piden los datos y se escribe el resultado en una transacción.
    /// </summary>
    public class AxisCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static AxisSettings Cfg { get { return AppSettings.Current.Axis; } }

        // ------------------------------------------------------------------ Convertir polilínea a eje

        /// <summary>Convierte una polilínea en eje (rutina del comando y de la sonda). Devuelve el mensaje de resultado y el identificador del eje creado.</summary>
        internal static string RunConvert(Database db, ObjectId source, AxisConvertOptions o, out ObjectId created)
        {
            if (string.IsNullOrWhiteSpace(o.Name)) throw new FormatException("Indique el nombre del eje.");
            if (o.Export && string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .EJE de salida.");
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = AxisService.ReadVertices(tr, source);
                int inserted = 0; var issues = new List<AxisIssue>();
                List<double> xs = v.X, ys = v.Y, bs = v.Bulge;
                if (o.InsertCurves)
                {
                    List<double> ox, oy, ob; List<AxisIssue> ci;
                    AxisBuilder.InsertCurves(v.X, v.Y, v.Bulge, o.Radius, out ox, out oy, out ob, out ci, out inserted);
                    xs = ox; ys = oy; bs = ob; issues.AddRange(ci);
                    sb.Append("Insertadas ").Append(inserted).Append(" curvas de radio ").Append(F(o.Radius)).Append(". ");
                }
                var axis = AxisBuilder.FromVertices(xs, ys, bs, o.StartPk, v.Closed);
                axis.Name = o.Name.Trim(); axis.Speed = o.Speed; axis.Category = string.IsNullOrWhiteSpace(o.Category) ? AxisEje.DefaultCategory : o.Category.Trim();
                issues.AddRange(axis.Issues);
                string path = o.Export ? o.File.Trim() : "";
                if (o.Export) AxisEje.Write(axis, path, true);
                created = AxisService.Create(tr, db, axis, o.Layer, v.Elevation, path);
                if (!o.KeepOriginal)
                {
                    var orig = tr.GetObject(source, OpenMode.ForWrite);
                    orig.Erase();
                }
                int marks = AxisService.MarkIssues(tr, db, issues, Math.Max(1.0, axis.Length / 200.0));
                tr.Commit();
                sb.Append("Eje «").Append(axis.Name).Append("» creado: ").Append(axis.Elements.Count).Append(" elementos, longitud total ").Append(F(axis.Length))
                  .Append(" m (PK ").Append(F(axis.StartPk)).Append(" a ").Append(F(axis.EndPk)).Append(").");
                if (o.Export) sb.Append(" Exportado a ").Append(path).Append(".");
                if (marks > 0) sb.Append(" ").Append(marks).Append(" avisos marcados en la capa ").Append(AxisService.ErrorLayer).Append(".");
                foreach (var i in issues.Take(8)) sb.Append("\n  · ").Append(i.Message);
                if (issues.Count > 8) sb.Append("\n  · … y ").Append(issues.Count - 8).Append(" avisos más");
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITEJE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ConvertCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Convert;
                if (!OptionsForm.Edit("Convertir polilínea a eje", ref o, "Convierte una polilínea de rectas y arcos en un eje con PK, azimut y radio. El eje se guarda en el dibujo (polilínea con un vértice por recta o curva y datos propios de IM-Terra) y, si se pide, en un .EJE de el programa de referencia. Por defecto se conserva la polilínea original.")) return;
                Cfg.Convert = o;
                var ids = Prompts.Select("Designe la polilínea del eje: ", "LWPOLYLINE,POLYLINE");
                if (ids == null || ids.Length == 0) return;
                ObjectId created;
                CadUtil.Msg(RunConvert(db, ids[0], o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Información

        internal static string DescribePoint(PlanAxis axis, double x, double y)
        {
            var p = AxisQuery.Project(axis, x, y);
            var sb = new StringBuilder();
            sb.Append("PK ").Append(F(p.Pk)).Append(" · desplazamiento ").Append(F(p.Offset)).Append(p.Offset > 0 ? " (derecha)" : p.Offset < 0 ? " (izquierda)" : "")
              .Append(" · azimut ").Append(F(p.Azimuth, 4)).Append(" gon · radio ").Append(p.Radius == 0 ? "recta" : F(p.Radius) + (p.Radius < 0 ? " (izquierda)" : " (derecha)"))
              .Append(" · punto del eje (").Append(F(p.X)).Append(", ").Append(F(p.Y)).Append(")");
            if (p.Excess != 0) sb.Append(" · fuera del eje ").Append(F(Math.Abs(p.Excess))).Append(" m (prolongación)");
            return sb.ToString();
        }

        internal static string DescribePk(PlanAxis axis, double pk)
        {
            var p = AxisQuery.PointAt(axis, pk);
            var sb = new StringBuilder();
            sb.Append("PK ").Append(F(p.Pk)).Append(" · punto (").Append(F(p.X)).Append(", ").Append(F(p.Y)).Append(") · azimut ").Append(F(p.Azimuth, 4))
              .Append(" gon · radio ").Append(p.Radius == 0 ? "recta" : F(p.Radius) + (p.Radius < 0 ? " (izquierda)" : " (derecha)"));
            if (p.Excess != 0) sb.Append(" · fuera del eje ").Append(F(Math.Abs(p.Excess))).Append(" m (prolongación)");
            return sb.ToString();
        }

        /// <summary>Selecciona un eje y lo reconstruye; null si se cancela.</summary>
        static PlanAxis PickAxis(Database db, string prompt, out ObjectId id)
        {
            id = ObjectId.Null;
            var ids = Prompts.Select(prompt, "LWPOLYLINE,POLYLINE");
            if (ids == null || ids.Length == 0) return null;
            id = ids[0];
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string warn;
                var axis = AxisService.Load(tr, id, out warn);
                if (warn != null) CadUtil.Msg("** " + warn);
                tr.Commit();
                return axis;
            }
        }

        [CommandMethod("ITCP", "ITEJEINFO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void InfoCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Info;
                if (!OptionsForm.Edit("Información de un eje", ref o, "Consulta un eje: para cada punto designado, su PK, desplazamiento (positivo a la derecha), azimut y radio; o, dado un PK, el punto, el azimut y el radio.")) return;
                Cfg.Info = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                CadUtil.Msg("Eje «" + axis.Name + "»: PK " + F(axis.StartPk) + " a " + F(axis.EndPk) + ", longitud " + F(axis.Length) + " m.");
                if (o.Mode == ModoConsultaEje.Pk) CadUtil.Msg(DescribePk(axis, o.Pk));
                else
                {
                    Point3d p;
                    while (Prompts.Point("Designe un punto (Intro para terminar): ", out p)) CadUtil.Msg(DescribePoint(axis, p.X, p.Y));
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Listar

        internal static string RunList(PlanAxis axis, AxisListOptions o)
        {
            var sb = new StringBuilder();
            if (o.Elements) sb.Append(AxisReport.Elements(axis));
            if (o.Points)
            {
                double a = o.WholeAxis ? axis.StartPk : o.FromPk, b = o.WholeAxis ? axis.EndPk : o.ToPk;
                if (sb.Length > 0) sb.Append("\r\n");
                sb.Append(AxisReport.Points(axis, a, b, o.Step));
            }
            if (sb.Length == 0) throw new InvalidOperationException("Elija listar elementos, puntos o ambos.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITEJELISTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ListCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.List;
                if (!OptionsForm.Edit("Listar un eje", ref o, "Lista los elementos del eje (rectas y arcos) y/o sus puntos a intervalos de PK; el listado va a la línea de comandos y, si se indica, a un fichero de texto.")) return;
                Cfg.List = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                string text = RunList(axis, o);
                CadUtil.Msg("\n" + text.Replace("\r\n", "\n"));
                if (!string.IsNullOrWhiteSpace(o.File))
                {
                    File.WriteAllText(o.File.Trim(), text, new UTF8Encoding(false));
                    CadUtil.Msg("Listado guardado en " + o.File.Trim() + ".");
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Exportar e importar

        internal static string RunExport(PlanAxis axis, AxisExportOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .EJE de salida.");
            AxisEje.Write(axis, o.File.Trim(), o.Overwrite);
            return "Eje «" + axis.Name + "» exportado a " + o.File.Trim() + " (" + (axis.Elements.Count + 1) + " nodos, longitud " + F(axis.Length) + " m).";
        }

        [CommandMethod("ITCP", "ITEJEEXPORTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ExportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Export;
                if (!OptionsForm.Edit("Exportar eje a .EJE", ref o, "Escribe el eje en un fichero .EJE de el programa de referencia (cabecera «* categoría velocidad 0» y un nodo por elemento).")) return;
                Cfg.Export = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                CadUtil.Msg(RunExport(axis, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunImport(Database db, AxisImportOptions o, out ObjectId created)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .EJE.");
            var axis = AxisEje.Read(o.File.Trim());
            using (var tr = db.TransactionManager.StartTransaction())
            {
                created = AxisService.Create(tr, db, axis, o.Layer, 0, o.File.Trim());
                int marks = AxisService.MarkIssues(tr, db, axis.Issues, Math.Max(1.0, axis.Length / 200.0));
                tr.Commit();
                var sb = new StringBuilder("Eje «" + axis.Name + "» importado: " + axis.Elements.Count + " elementos, longitud " + F(axis.Length) + " m (PK " + F(axis.StartPk) + " a " + F(axis.EndPk) + ").");
                if (marks > 0) sb.Append(" ").Append(marks).Append(" avisos marcados en la capa ").Append(AxisService.ErrorLayer).Append(".");
                foreach (var i in axis.Issues.Take(8)) sb.Append("\n  · ").Append(i.Message);
                return sb.ToString();
            }
        }

        [CommandMethod("ITCP", "ITEJEIMPORTAR", CommandFlags.Modal)]
        public void ImportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Import;
                if (!OptionsForm.Edit("Importar eje desde .EJE", ref o, "Dibuja como eje un fichero .EJE de el programa de referencia de rectas y arcos (polilínea con un vértice por elemento y datos propios de IM-Terra). Los ejes con clotoides se rechazan.")) return;
                Cfg.Import = o;
                ObjectId created;
                CadUtil.Msg(RunImport(db, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
