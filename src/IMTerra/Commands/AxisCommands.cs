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
                created = AxisService.Create(tr, db, axis, o.Layer, 0, o.File.Trim(), o.ClothoidInterval);
                int marks = AxisService.MarkIssues(tr, db, axis.Issues, Math.Max(1.0, axis.Length / 200.0));
                tr.Commit();
                var sb = new StringBuilder("Eje «" + axis.Name + "» importado: " + axis.Elements.Count + " elementos, longitud " + F(axis.Length) + " m (PK " + F(axis.StartPk) + " a " + F(axis.EndPk) + ").");
                if (marks > 0) sb.Append(" ").Append(marks).Append(" avisos marcados en la capa ").Append(AxisService.ErrorLayer).Append(".");
                foreach (var i in axis.Issues.Take(8)) sb.Append("\n  · ").Append(i.Message);
                return sb.ToString();
            }
        }

        // ------------------------------------------------------------------ Adaptar a clotoide y a recta (006b)

        /// <summary>Sustituye el eje por uno nuevo (misma capa, cota, nombre y ruta del .EJE) y, si se pide, reescribe el .EJE asociado. Devuelve el identificador del eje nuevo.</summary>
        internal static ObjectId Redraw(Transaction tr, Database db, ObjectId oldId, PlanAxis axis, double interval, bool updateFile, StringBuilder sb)
        {
            var old = (Polyline)tr.GetObject(oldId, OpenMode.ForWrite);
            string layer = old.Layer; double elevation = old.Elevation;
            string path = AxisService.EjePath(tr, oldId);
            // la acotación (spec 061) apunta al manejador del eje: al sustituirlo deja de valer y se borra
            int dimmed = AxisDimensionService.Clear(tr, db, oldId);
            if (dimmed > 0 && sb != null) sb.Append(" Se ha borrado la acotación del eje (").Append(dimmed).Append(" entidades): vuelva a acotarlo.");
            old.Erase();
            var id = AxisService.Create(tr, db, axis, layer, elevation, path, interval);
            if (updateFile && !string.IsNullOrWhiteSpace(path))
            {
                AxisEje.Write(axis, path, true);
                sb.Append(" Actualizado ").Append(path).Append(".");
            }
            return id;
        }

        /// <summary>Adaptar a clotoide: encaja clotoide de entrada, arco y clotoide de salida en el vértice entre dos rectas más cercano al punto (rutina del comando y de la sonda).</summary>
        internal static string RunClothoid(Database db, ObjectId axisId, Point3d near, AxisClothoidOptions o, out ObjectId created)
        {
            if (!(o.Radius > 0)) throw new FormatException("El radio debe ser positivo.");
            if (!(o.EntryValue > 0) || (!o.SameAsEntry && !(o.ExitValue > 0))) throw new FormatException("Los parámetros de las clotoides deben ser positivos.");
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string warn;
                var axis = AxisService.Load(tr, axisId, out warn);
                if (warn != null) sb.Append("** ").Append(warn).Append("\n");
                int line = AxisClothoid.NearestVertex(axis, near.X, near.Y);
                if (line < 0) throw new InvalidOperationException("No hay ningún vértice entre dos rectas en el eje.");
                double ev = o.EntryValue, xv = o.SameAsEntry ? o.EntryValue : o.ExitValue;
                double a1 = o.Input == ClotoideDato.Longitud ? AxisClothoid.ParameterFromLength(ev, o.Radius) : ev;
                double a2 = o.Input == ClotoideDato.Longitud ? AxisClothoid.ParameterFromLength(xv, o.Radius) : xv;
                double vx, vy; axis.Elements[line].EndPoint(out vx, out vy);
                var res = AxisClothoid.Insert(axis, line, o.Radius, a1, a2);
                created = Redraw(tr, db, axisId, res, o.ClothoidInterval, o.UpdateFile, sb);
                tr.Commit();
                foreach (var iss in res.Issues) sb.Append("\n  · ").Append(iss.Message);
                AxisElement c1 = null, c2 = null; double best = double.MaxValue;
                for (int i = 0; i + 1 < res.Elements.Count; i++)
                    if (res.Elements[i].Kind == AxisKind.Clothoid && res.Elements[i].Entering)
                    {
                        double d = (res.Elements[i].X - vx) * (res.Elements[i].X - vx) + (res.Elements[i].Y - vy) * (res.Elements[i].Y - vy);
                        if (d < best) { best = d; c1 = res.Elements[i]; c2 = null; for (int k = i + 1; k < res.Elements.Count && c2 == null; k++) if (res.Elements[k].Kind == AxisKind.Clothoid && !res.Elements[k].Entering) c2 = res.Elements[k]; }
                    }
                sb.Insert(0, "Adaptado a clotoide el vértice (" + F(vx) + ", " + F(vy) + "): clotoide de entrada A " + F(a1) + " (L " + F(a1 * a1 / o.Radius) + " m), arco R " + F(o.Radius)
                    + ", clotoide de salida A " + F(a2) + " (L " + F(a2 * a2 / o.Radius) + " m)."
                    + (c1 != null && c2 != null ? " TS en el PK " + F(c1.Pk) + " y ST en el PK " + F(c2.EndPk) + "." : "")
                    + " El eje queda con " + res.Elements.Count + " elementos y " + F(res.Length) + " m (antes " + F(axis.Length) + " m).");
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITEJECLOTOIDE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ClothoidCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Clothoid;
                if (!OptionsForm.Edit("Adaptar a clotoide", ref o, "Encaja una clotoide de entrada, un arco y una clotoide de salida en un vértice entre dos rectas de un eje, con el radio y el parámetro A (o la longitud) de cada clotoide; la de salida puede ser distinta. El eje se redibuja con las clotoides discretizadas.")) return;
                Cfg.Clothoid = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                Point3d p;
                if (!Prompts.Point("Designe un punto cerca del vértice: ", out p)) return;
                ObjectId created;
                CadUtil.Msg(RunClothoid(db, id, p, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Adaptar a recta: sustituye la curva o clotoide más cercana al punto por las dos rectas que se cortan en su vértice.</summary>
        internal static string RunToLine(Database db, ObjectId axisId, Point3d near, AxisToLineOptions o, out ObjectId created)
        {
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string warn;
                var axis = AxisService.Load(tr, axisId, out warn);
                if (warn != null) sb.Append("** ").Append(warn).Append("\n");
                var q = AxisQuery.Project(axis, near.X, near.Y);
                if (q.Element < 0) throw new InvalidOperationException("El punto no está sobre ningún elemento del eje.");
                var res = AxisClothoid.ToLine(axis, q.Element);
                created = Redraw(tr, db, axisId, res, o.ClothoidInterval, o.UpdateFile, sb);
                tr.Commit();
                foreach (var iss in res.Issues) sb.Append("\n  · ").Append(iss.Message);
                sb.Insert(0, "Curva adaptada a recta en el PK " + F(q.Pk) + ". El eje queda con " + res.Elements.Count + " elementos y " + F(res.Length) + " m (antes " + F(axis.Length) + " m).");
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITEJERECTA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ToLineCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.ToLine;
                if (!OptionsForm.Edit("Adaptar a recta", ref o, "Sustituye una curva o una clotoide (con su arco y su otra clotoide) por las dos rectas que se cortan en su vértice. Se designa un punto sobre la curva.")) return;
                Cfg.ToLine = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                Point3d p;
                if (!Prompts.Point("Designe un punto sobre la curva o clotoide: ", out p)) return;
                ObjectId created;
                CadUtil.Msg(RunToLine(db, id, p, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Alineaciones tipadas (006d)

        static string AlignIssues(PlanAxis res, StringBuilder sb)
        {
            foreach (var i in res.Issues.Take(8)) sb.Append("\n  · ").Append(i.Message);
            if (res.Issues.Count > 8) sb.Append("\n  · … y ").Append(res.Issues.Count - 8).Append(" avisos más");
            return sb.ToString();
        }

        /// <summary>Recalcula un eje con alineaciones (del dibujo o de un .EJE) con el solucionador y lo dibuja (rutina del comando y de la sonda).</summary>
        internal static string RunAlignCalc(Database db, ObjectId axisId, AlignCalcOptions o, out ObjectId created)
        {
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                PlanAxis axis; string path = "";
                if (o.FromFile)
                {
                    if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .EJE.");
                    path = o.File.Trim(); axis = AxisEje.Read(path);
                }
                else
                {
                    string warn; axis = AxisService.Load(tr, axisId, out warn);
                    if (warn != null) sb.Append("** ").Append(warn).Append("\n");
                }
                if (axis.Alignments.Count == 0) throw new InvalidOperationException("El eje no tiene alineaciones tipadas: no hay nada que recalcular.");
                var res = AlignmentSolver.Solve(axis.Alignments, axis.StartPk);
                res.Name = axis.Name; res.Speed = axis.Speed; res.Category = axis.Category;
                double before = axis.Length;
                if (o.FromFile)
                {
                    created = AxisService.Create(tr, db, res, o.Layer, 0, o.UpdateFile ? path : path, o.ClothoidInterval);
                    if (o.UpdateFile) { AxisEje.Write(res, path, true); sb.Append(" Actualizado ").Append(path).Append("."); }
                }
                else created = Redraw(tr, db, axisId, res, o.ClothoidInterval, o.UpdateFile, sb);
                tr.Commit();
                sb.Insert(0, "Eje «" + res.Name + "» recalculado: " + res.Alignments.Count + " alineaciones, " + res.Elements.Count + " elementos, " + F(res.Length) + " m (antes " + F(before) + " m).");
                AlignIssues(res, sb);
            }
            return sb.ToString();
        }

        /// <summary>Recálculo con el cuadro de opciones del 006d: ya no es una orden (spec 058: <c>ITALINCALCULAR</c> abre el editor); queda para la sonda.</summary>
        internal void AlignCalcCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.AlignCalc;
                if (!OptionsForm.Edit("Calcular alineaciones", ref o, "Recalcula un eje con alineaciones tipadas (fija 2P1R, giratoria y móvil): cada alineación es un lugar geométrico y el eje une rectas, arcos y clotoides entre ellos; la giratoria calcula su A2. Del eje designado en el dibujo o de un .EJE.")) return;
                Cfg.AlignCalc = o;
                ObjectId id = ObjectId.Null;
                if (!o.FromFile) { if (PickAxis(db, "Designe el eje: ", out id) == null) return; }
                ObjectId created;
                CadUtil.Msg(RunAlignCalc(db, id, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunAlignList(PlanAxis axis)
        {
            return AxisReport.Alignments(axis) + "\r\n" + AxisReport.Elements(axis);
        }

        [CommandMethod("ITCP", "ITALINLISTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AlignListCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.AlignList;
                if (!OptionsForm.Edit("Listar alineaciones", ref o, "Lista las alineaciones tipadas del eje (tipo, radio, A1, A2, puntos y retranqueo) y los elementos que resultan; por la línea de comandos y, si se indica, a un fichero de texto.")) return;
                Cfg.AlignList = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                string text = RunAlignList(axis);
                CadUtil.Msg("\n" + text.Replace("\r\n", "\n"));
                if (o.ToFile && !string.IsNullOrWhiteSpace(o.File))
                {
                    File.WriteAllText(o.File.Trim(), text, new UTF8Encoding(false));
                    CadUtil.Msg("Listado guardado en " + o.File.Trim() + ".");
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>Cambia un dato de una alineación (por número) y devuelve las alineaciones nuevas.</summary>
        internal static List<AxisAlignment> ApplyAlignEdit(IList<AxisAlignment> alignments, AlignEditOptions o)
        {
            if (o.Number < 1 || o.Number > alignments.Count) throw new ArgumentException("No hay alineación " + o.Number + " (el eje tiene " + alignments.Count + ").");
            var res = alignments.Select(a => a.Clone()).ToList();
            var a2 = res[o.Number - 1];
            if (a2.Kind == AlignmentKind.Unknown) throw new InvalidOperationException("La alineación " + o.Number + " es de un tipo que no se puede editar.");
            bool fixedOnly = o.Field == AlineacionCampo.X2 || o.Field == AlineacionCampo.Y2 || o.Field == AlineacionCampo.Retranqueo;
            if (fixedOnly && a2.Kind != AlignmentKind.Fixed) throw new InvalidOperationException("Ese dato solo existe en las alineaciones fijas.");
            if (a2.Kind == AlignmentKind.Mobile && (o.Field == AlineacionCampo.X1 || o.Field == AlineacionCampo.Y1)) throw new InvalidOperationException("La móvil no tiene puntos.");
            switch (o.Field)
            {
                case AlineacionCampo.Radio: a2.Radius = o.Value; break;
                case AlineacionCampo.A1: a2.A1 = o.Value; break;
                case AlineacionCampo.A2: a2.A2 = o.Value; break;
                case AlineacionCampo.X1: a2.X1 = o.Value; break;
                case AlineacionCampo.Y1: a2.Y1 = o.Value; break;
                case AlineacionCampo.X2: a2.X2 = o.Value; break;
                case AlineacionCampo.Y2: a2.Y2 = o.Value; break;
                default: a2.Offset = o.Value; break;
            }
            return res;
        }

        internal static string RunAlignEdit(Database db, ObjectId axisId, AlignEditOptions o, out ObjectId created)
        {
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string warn; var axis = AxisService.Load(tr, axisId, out warn);
                if (warn != null) sb.Append("** ").Append(warn).Append("\n");
                if (axis.Alignments.Count == 0) throw new InvalidOperationException("El eje no tiene alineaciones tipadas.");
                var edited = ApplyAlignEdit(axis.Alignments, o);
                var res = AlignmentSolver.Solve(edited, axis.StartPk);
                res.Name = axis.Name; res.Speed = axis.Speed; res.Category = axis.Category;
                double before = axis.Length;
                created = Redraw(tr, db, axisId, res, o.ClothoidInterval, o.UpdateFile, sb);
                tr.Commit();
                sb.Insert(0, "Alineación " + o.Number + " editada (" + o.Field + " = " + F(o.Value) + "); eje recalculado: " + res.Elements.Count + " elementos, " + F(res.Length) + " m (antes " + F(before) + " m).");
                AlignIssues(res, sb);
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITALINEDITAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AlignEditCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.AlignEdit;
                if (!OptionsForm.Edit("Editar alineación", ref o, "Cambia un dato de una alineación (radio, A1, A2, puntos o retranqueo) y recalcula el eje con el solucionador. Si no se puede calcular, el eje no cambia y se indica la alineación.")) return;
                Cfg.AlignEdit = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                ObjectId created;
                CadUtil.Msg(RunAlignEdit(db, id, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunAlignExport(PlanAxis axis, AlignExportOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .EJE de salida.");
            if (axis.Alignments.Count == 0) throw new InvalidOperationException("El eje no tiene alineaciones tipadas: use «Exportar a .EJE» de los ejes.");
            AxisEje.Write(axis, o.File.Trim(), o.Overwrite);
            return "Eje «" + axis.Name + "» exportado a " + o.File.Trim() + " con " + axis.Alignments.Count + " alineaciones (" + (axis.Elements.Count + 1) + " nodos, longitud " + F(axis.Length) + " m).";
        }

        [CommandMethod("ITCP", "ITALINEXPORTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AlignExportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.AlignExport;
                if (!OptionsForm.Edit("Exportar alineaciones a .EJE", ref o, "Escribe el eje en un .EJE de el programa de referencia con los nodos y, tras dos líneas en blanco, el bloque de alineaciones (códigos 10, 30 y 20).")) return;
                Cfg.AlignExport = o;
                ObjectId id;
                var axis = PickAxis(db, "Designe el eje: ", out id);
                if (axis == null) return;
                CadUtil.Msg(RunAlignExport(axis, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunAlignImport(Database db, AlignImportOptions o, out ObjectId created)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .EJE.");
            var axis = AxisEje.Read(o.File.Trim());
            if (axis.Alignments.Count == 0) throw new InvalidOperationException("El .EJE no tiene alineaciones tipadas: use «Importar .EJE» de los ejes.");
            var sb = new StringBuilder();
            if (o.Recalculate)
            {
                var res = AlignmentSolver.Solve(axis.Alignments, axis.StartPk);
                res.Name = axis.Name; res.Speed = axis.Speed; res.Category = axis.Category;
                axis = res;
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                created = AxisService.Create(tr, db, axis, o.Layer, 0, o.File.Trim(), o.ClothoidInterval);
                int marks = AxisService.MarkIssues(tr, db, axis.Issues, Math.Max(1.0, axis.Length / 200.0));
                tr.Commit();
                sb.Append("Eje «" + axis.Name + "» importado con " + axis.Alignments.Count + " alineaciones: " + axis.Elements.Count + " elementos, longitud " + F(axis.Length) + " m (PK " + F(axis.StartPk) + " a " + F(axis.EndPk) + ")" + (o.Recalculate ? ", recalculado." : "."));
                if (marks > 0) sb.Append(" ").Append(marks).Append(" avisos marcados en la capa ").Append(AxisService.ErrorLayer).Append(".");
                AlignIssues(axis, sb);
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITALINIMPORTAR", CommandFlags.Modal)]
        public void AlignImportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.AlignImport;
                if (!OptionsForm.Edit("Importar alineaciones desde .EJE", ref o, "Dibuja un eje de el programa de referencia con su bloque de alineaciones (fija, giratoria y móvil) y las guarda en el dibujo; opcionalmente recalcula los elementos.")) return;
                Cfg.AlignImport = o;
                ObjectId created;
                CadUtil.Msg(RunAlignImport(db, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITEJEIMPORTAR", CommandFlags.Modal)]
        public void ImportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Import;
                if (!OptionsForm.Edit("Importar eje desde .EJE", ref o, "Dibuja como eje un fichero .EJE de el programa de referencia de rectas, arcos y clotoides (polilínea con un vértice por recta o arco, las clotoides discretizadas, y datos propios de IM-Terra). Una clotoide entre dos curvas se rechaza.")) return;
                Cfg.Import = o;
                ObjectId created;
                CadUtil.Msg(RunImport(db, o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
