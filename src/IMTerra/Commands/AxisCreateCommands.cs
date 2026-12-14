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

[assembly: CommandClass(typeof(IMTerra.Commands.AxisCreateCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Ejes ▸ Crear y editar (spec 060): <i>Dibujar Eje</i>, <i>Entrada de Eje…</i>, <i>Eje Circular</i>, <i>Paralela a Eje</i>, <i>Buscar Eje…</i>,
    /// <i>Desplazar PK</i>, <i>Invertir Eje</i>, <i>Recortar Eje…</i>, <i>Adaptar a Curva</i> y <i>Editar Vértice…</i>. Los comandos que cambian un eje
    /// lo sustituyen en el sitio (P-2) y no enlazan el dibujo con un .EJE (D-6): ofrecen exportar. Cada salida tiene su <c>Run…</c> para la sonda.
    /// </summary>
    public class AxisCreateCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }
        const string AxisTypes = "LWPOLYLINE,POLYLINE";

        static void Fail(System.Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static double Interval { get { return AppSettings.Current.Axis.AlignDraw.Config.Interval; } }
        static AxisConvertOptions Opt { get { return AppSettings.Current.Axis.Convert; } }

        // ------------------------------------------------------------- lectura y escritura del eje

        internal static PlanAxis LoadAxis(Database db, ObjectId id, StringBuilder sb)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (!AxisService.IsAxis(tr, id)) throw new InvalidOperationException("La entidad no es un eje");
                string warn; var axis = AxisService.Load(tr, id, out warn);
                tr.Commit();
                if (warn != null && sb != null) sb.Append("** ").Append(warn).Append("\n");
                return axis;
            }
        }

        /// <summary>Sustituye el eje por el nuevo (mismo manejador de capa y cota) y devuelve el identificador.</summary>
        internal static ObjectId Replace(Database db, ObjectId id, PlanAxis axis, StringBuilder sb)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var created = AxisCommands.Redraw(tr, db, id, axis, Interval, false, sb);
                tr.Commit();
                return created;
            }
        }

        static string Summary(PlanAxis a)
        {
            return "Eje «" + a.Name + "»: " + a.Elements.Count + " elementos, longitud " + F(a.Length) + " m (PK " + F(a.StartPk) + " a " + F(a.EndPk) + ").";
        }

        static string Issues(PlanAxis a)
        {
            var sb = new StringBuilder();
            foreach (var i in a.Issues.Take(6)) sb.Append("\n  · ").Append(i.Message);
            return sb.ToString();
        }

        /// <summary>Crea el eje en la capa de ejes (y escribe el .EJE si se da la ruta). Devuelve su identificador.</summary>
        internal static ObjectId RunNewAxis(Database db, PlanAxis axis, string ejePath)
        {
            if (!string.IsNullOrEmpty(ejePath)) AxisEje.Write(axis, ejePath, true);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = AxisService.Create(tr, db, axis, Opt.Layer, 0, ejePath ?? "", Interval);
                tr.Commit();
                return id;
            }
        }

        static string AskSavePath(string name)
        {
            using (var dlg = new SaveFileDialog { Title = "Fichero de Eje", Filter = "Eje de MDT (*.EJE)|*.EJE", FileName = name + ".EJE", DefaultExt = "EJE", OverwritePrompt = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        static ObjectId PickAxis(Database db, string prompt)
        {
            var ids = Prompts.Select(prompt, AxisTypes);
            if (ids == null || ids.Length == 0) return ObjectId.Null;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = AxisService.IsAxis(tr, ids[0]);
                tr.Commit();
                if (!ok) { CadUtil.Msg("La entidad no es un eje"); return ObjectId.Null; }
            }
            return ids[0];
        }

        // ------------------------------------------------------------- Desplazar PK, Invertir y Recortar

        internal static string RunShiftPk(Database db, ObjectId id, double newStartPk, out ObjectId created)
        {
            var sb = new StringBuilder();
            var axis = LoadAxis(db, id, sb);
            var r = AxisEdit.ShiftPk(axis, newStartPk - axis.StartPk);
            created = Replace(db, id, r, sb);
            return "PK inicial " + F(newStartPk) + ". " + Summary(r) + sb;
        }

        internal static string RunReverse(Database db, ObjectId id, out ObjectId created)
        {
            var sb = new StringBuilder();
            var axis = LoadAxis(db, id, sb);
            var r = AxisEdit.Reverse(axis);
            created = Replace(db, id, r, sb);
            return "Eje invertido. " + Summary(r) + Issues(r) + sb;
        }

        internal static string RunTrim(Database db, ObjectId id, double pk1, double pk2, out ObjectId created)
        {
            var sb = new StringBuilder();
            var axis = LoadAxis(db, id, sb);
            var r = AxisEdit.Trim(axis, pk1, pk2);
            created = Replace(db, id, r, sb);
            return "Eje recortado. " + Summary(r) + Issues(r) + sb;
        }

        [CommandMethod("ITCP", "ITEJEPK", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ShiftCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "\nDesplaza P.K. de un eje\nSeleccione eje: ");
                if (id.IsNull) return;
                var axis = LoadAxis(db, id, null);
                double pk;
                if (!Prompts.Double("P.K. inicial: ", axis.StartPk, out pk)) return;
                ObjectId created;
                CadUtil.Msg(RunShiftPk(db, id, pk, out created));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITEJEINVERTIR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ReverseCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "\nInvertir eje\nSeleccione eje: ");
                if (id.IsNull) return;
                ObjectId created;
                CadUtil.Msg(RunReverse(db, id, out created));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITEJERECORTAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void TrimCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "\nRecortar eje\nSeleccione eje: ");
                if (id.IsNull) return;
                var axis = LoadAxis(db, id, null);
                double a = axis.StartPk, b = axis.EndPk;
                while (true)
                {
                    AxisTrimAction act; double na, nb;
                    using (var f = new AxisTrimForm(a, b))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        act = f.Action; na = f.StartPk; nb = f.EndPk;
                    }
                    a = na; b = nb;
                    if (act == AxisTrimAction.Cancel) return;
                    if (act == AxisTrimAction.PickStart || act == AxisTrimAction.PickEnd)
                    {
                        Point3d p;
                        if (Prompts.Point(act == AxisTrimAction.PickStart ? "P.K. inicial: " : "P.K. final: ", out p))
                        {
                            double pk = AxisQuery.Project(axis, p.X, p.Y).Pk;
                            if (act == AxisTrimAction.PickStart) a = pk; else b = pk;
                        }
                        continue;
                    }
                    try
                    {
                        ObjectId created;
                        CadUtil.Msg(RunTrim(db, id, a, b, out created));
                        return;
                    }
                    catch (ArgumentException ex) { CadUtil.Msg("** " + ex.Message); MessageBox.Show(ex.Message, "Recortar Eje", MessageBoxButtons.OK, MessageBoxIcon.Information); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Paralela

        /// <summary>Paralela a <paramref name="distance"/> m del eje (negativa a la izquierda): una polilínea con los vértices y bulges del eje en su capa.</summary>
        internal static ObjectId RunParallel(Database db, ObjectId id, double distance)
        {
            var axis = LoadAxis(db, id, null);
            var p = AxisPolyline.Offset(axis, Interval, distance);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                var pl = new Polyline();
                for (int i = 0; i < p.X.Count; i++) pl.AddVertexAt(i, new Point2d(p.X[i], p.Y[i]), p.Bulge[i], 0, 0);
                pl.Layer = src.Layer; pl.Elevation = src.Elevation;
                var created = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db), pl);
                tr.Commit();
                return created;
            }
        }

        [CommandMethod("ITCP", "ITEJEPARALELA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ParallelCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "\nConstruye paralelas a un eje\nSeleccione eje/Fichero: ");
                if (id.IsNull) return;
                double d;
                while (Prompts.DoubleOrSkip("Desplazamiento: ", out d))
                {
                    try { RunParallel(db, id, d); CadUtil.Msg("Paralela a " + F(d) + " m creada."); }
                    catch (ArgumentException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Eje circular

        [CommandMethod("ITCP", "ITEJECIRCULAR", CommandFlags.Modal)]
        public void CircularCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                Point3d c, o; double r;
                if (!Prompts.Point("Eje circular\nCentro: ", out c)) return;
                if (!Prompts.Double("Radio: ", 0, out r) || !(r > 0)) { CadUtil.Msg("** El radio debe ser un número positivo"); return; }
                if (!Prompts.Point("Origen: ", out o, c)) return;
                var axis = AxisCreate.Circular(c.X, c.Y, r, o.X, o.Y, Opt.StartPk, true);
                FinishNew(db, axis, "Eje Circular");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>El cuadro final de los comandos de creación (nombre, PK, velocidad, categoría y exportar) y la creación del eje.</summary>
        static void FinishNew(Database db, PlanAxis axis, string title)
        {
            bool circular = title == "Eje Circular";
            var dc = AppSettings.Current.Axis.Dimension;
            using (var f = new TraceAxisForm(string.IsNullOrWhiteSpace(Opt.Name) ? "Eje1" : Opt.Name, axis.StartPk, axis.Length, Opt.Speed, Opt.Category, Opt.Export, title, circular ? dc.OnCircular : dc.OnDraw))
            {
                if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                var shifted = Math.Abs(f.StartPk - axis.StartPk) > 1e-12 ? AxisEdit.ShiftPk(axis, f.StartPk - axis.StartPk) : axis;
                shifted.Name = f.AxisName; shifted.Speed = f.Speed; shifted.Category = f.Category;
                string path = f.Export ? AskSavePath(f.AxisName) : null;
                var created = RunNewAxis(db, shifted, path);
                Opt.Name = f.AxisName; Opt.Speed = f.Speed; Opt.Category = f.Category; Opt.Export = f.Export;
                if (circular) dc.OnCircular = f.Dimension; else dc.OnDraw = f.Dimension;
                AppSettings.Save();
                string dimMsg = f.Dimension ? "\n" + AxisDimensionService.RunDimension(db, created, dc.ToOptions()) : "";
                CadUtil.Msg(Summary(shifted) + (path != null ? " Exportado a " + path + "." : "") + dimMsg);
            }
        }

        // ------------------------------------------------------------- Dibujar Eje

        [CommandMethod("ITCP", "ITEJEDIBUJAR", CommandFlags.Modal)]
        public void DrawCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                Point3d p0, p1;
                if (!Prompts.Point("Designe origen de <Recta>/Curva/clotoide de Entrada: ", out p0)) return;
                if (!Prompts.Point("Designe el azimut de <Recta>/Curva/clotoide de Entrada: ", out p1, p0)) return;
                var d = new AxisDrawer();
                bool verify = true; string mode;
                var first = d.StartLine(p0.X, p0.Y, p1.X, p1.Y, Opt.StartPk);
                if (!Verify(d, first, ref verify)) return;
                mode = "Curva";
                while (true)
                {
                    string alt = mode == "Curva" ? "Recta" : "Curva";
                    var po = new PromptPointOptions("\nDesigne el punto final de <" + mode + ">/" + alt + "/clotoide de Entrada/clotoide de Salida/Verificar(Si)/Borrar/Terminar: ") { AllowNone = true };
                    foreach (var k in new[] { "Recta", "Curva", "Entrada", "Salida", "Verificar", "Borrar", "Terminar" }) po.Keywords.Add(k);
                    var r = CadUtil.Ed.GetPoint(po);
                    if (r.Status == PromptStatus.None) break;
                    if (r.Status != PromptStatus.OK && r.Status != PromptStatus.Keyword) { if (!Prompts.YesNo("¿Cancelar el dibujo del eje?", false)) continue; return; }
                    if (r.Status == PromptStatus.Keyword)
                    {
                        string k = r.StringResult;
                        if (k == "Terminar") break;
                        if (k == "Borrar") { d.Undo(); CadUtil.Msg("Tramo borrado: quedan " + d.Count); continue; }
                        if (k == "Verificar") { verify = !verify; CadUtil.Msg("Verificar " + (verify ? "Si" : "No")); continue; }
                        mode = k; continue;
                    }
                    var p = r.Value.TransformBy(CadUtil.Ed.CurrentUserCoordinateSystem);
                    try
                    {
                        DrawnPart part = mode == "Curva" ? d.AddArcToPoint(p.X, p.Y) : mode == "Recta" ? d.AddLineToPoint(p.X, p.Y)
                            : mode == "Entrada" ? d.AddClothoidEntryToPoint(p.X, p.Y) : d.AddClothoidExitToPoint(p.X, p.Y);
                        if (!Verify(d, part, ref verify)) continue;
                        mode = mode == "Curva" ? "Recta" : mode == "Recta" ? "Curva" : mode == "Entrada" ? "Recta" : "Recta";
                    }
                    catch (ArgumentException ex) { CadUtil.Msg("** " + ex.Message); }
                }
                if (d.Count == 0) return;
                FinishNew(db, d.Build("Eje1", Opt.Speed, Opt.Category), "Dibujar Eje");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        /// <summary>El cuadro «Dibujar Eje» de cada tramo; falso si se anula (el tramo se borra).</summary>
        static bool Verify(AxisDrawer d, DrawnPart part, ref bool verify)
        {
            CadUtil.Msg("Azimut " + part.Azimuth.ToString("0.0000", Inv) + " · radio " + F(part.Radius) + " · parámetro " + F(part.Parameter) + " · longitud " + F(part.Length));
            if (!verify) return true;
            using (var f = new AxisDrawForm(part))
            {
                bool ok = AcApp.ShowModalDialog(null, f, false) == DialogResult.OK;
                if (f.DontShow) verify = false;
                if (!ok) { d.Undo(); CadUtil.Msg("Tramo anulado."); }
                return ok;
            }
        }

        // ------------------------------------------------------------- Entrada de Eje

        /// <summary>El eje de la tabla (con sus nodos) creado nuevo o sustituyendo a <paramref name="source"/>; con <paramref name="ejePath"/> se escribe el .EJE.</summary>
        internal static string RunEntry(Database db, AxisEntryTable table, string name, ObjectId source, string ejePath, out ObjectId created)
        {
            var axis = table.ToAxis(name);
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(ejePath)) { AxisEje.Write(axis, ejePath, true); sb.Append(" Exportado a ").Append(ejePath).Append("."); }
            created = !source.IsNull && !source.IsErased ? Replace(db, source, axis, sb) : RunNewAxis(db, axis, null);
            return (source.IsNull ? "Eje creado. " : "Eje sustituido. ") + Summary(axis) + Issues(axis) + sb;
        }

        [CommandMethod("ITCP", "ITEJEENTRADA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EntryCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var po = new PromptEntityOptions("\nSeleccione eje/Fichero/Nuevo: ") { AllowNone = false };
                po.SetRejectMessage("\nLa entidad no es un eje"); po.AddAllowedClass(typeof(Polyline), false); po.AddAllowedClass(typeof(Polyline2d), false);
                po.Keywords.Add("Fichero"); po.Keywords.Add("Nuevo");
                var pr = CadUtil.Ed.GetEntity(po);
                AxisEntryTable table; ObjectId source = ObjectId.Null; string name = Opt.Name, savePath = null;
                if (pr.Status == PromptStatus.Keyword && pr.StringResult == "Nuevo")
                {
                    savePath = AskSavePath(string.IsNullOrWhiteSpace(name) ? "Eje1" : name);
                    if (savePath == null) return;
                    table = new AxisEntryTable { Speed = Opt.Speed, Category = Opt.Category };
                    name = Path.GetFileNameWithoutExtension(savePath);
                }
                else if (pr.Status == PromptStatus.Keyword)
                {
                    using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de MDT (*.EJE)|*.EJE|Todos (*.*)|*.*" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        var doc = EjeFile.Read(dlg.FileName);
                        table = AxisEntryTable.FromNodes(doc.Elements, doc.Speed > 0 ? doc.Speed : Opt.Speed, doc.Norm ?? Opt.Category);
                        name = Path.GetFileNameWithoutExtension(dlg.FileName);
                    }
                }
                else if (pr.Status == PromptStatus.OK)
                {
                    var sb = new StringBuilder();
                    var axis = LoadAxis(db, pr.ObjectId, sb);
                    if (axis.Alignments.Count > 0 && !Prompts.YesNo("El eje tiene asociadas alineaciones fijas, móviles, etc. Si continua con la edición, se eliminaran estas alineaciones. ¿Continuar?", false)) return;
                    table = AxisEntryTable.FromNodes(axis.ToNodes(), axis.Speed, axis.Category);
                    name = axis.Name; source = pr.ObjectId;
                }
                else return;
                using (var f = new AxisEntryForm(table))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    ObjectId created;
                    CadUtil.Msg(RunEntry(db, table, name, source, savePath, out created));
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Revisar Eje (spec 062c, RF-6)

        /// <summary>Lee un .EJE o un LandXML (con la alineación elegida) para revisarlo; null si se anula la elección de alineación.</summary>
        internal static EjeDocument ReadReviewFile(string path, Func<System.Collections.Generic.IList<string>, int> choose)
        {
            if (!Path.GetExtension(path).Equals(".xml", StringComparison.OrdinalIgnoreCase)) return EjeFile.Read(path);
            int i = choose(AxisConverter.AlignmentNames(path));
            return i < 0 ? null : AxisConverter.Read(path, AxisFormat.LandXml, i);
        }

        /// <summary>
        /// Guarda el eje revisado de un fichero como .EJE o LandXML (según la extensión). Sin cambios en los nodos (P-3) se guardan los del fichero con su
        /// bloque de alineaciones; con cambios, los de la tabla, sin alineaciones. La cabecera lleva la velocidad y la categoría de la tabla.
        /// </summary>
        internal static string RunReviewSave(EjeDocument original, AxisEntryTable table, bool modified, string path)
        {
            var doc = new EjeDocument { HasHeader = true, Speed = table.Speed, Norm = AxisConvertCommands.HeaderCategory(table.Category), Extra = original.HasHeader && original.Norm != null ? original.Extra : "0" };
            doc.Elements.AddRange(modified ? table.Nodes() : original.Elements);
            if (!modified) doc.Alignments.AddRange(original.Alignments);
            AxisEje.FromDocument(doc); // comprueba que sigue siendo un eje
            bool xml = Path.GetExtension(path).Equals(".xml", StringComparison.OrdinalIgnoreCase);
            if (xml) AxisConverter.Write(doc, AxisFormat.LandXml, path, true); else EjeFile.Write(doc, path, true);
            return "Eje guardado en " + path + (xml ? " (LandXML)" : "") + ": " + (doc.Elements.Count - 1) + " tramos"
                + (doc.Alignments.Count > 0 ? ", con sus " + doc.Alignments.Count + " alineaciones" : "") + ".";
        }

        [CommandMethod("ITCP", "ITEJEREVISAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ReviewCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var po = new PromptEntityOptions("\nRevisar Eje\nSeleccione eje/Fichero: ") { AllowNone = false };
                po.SetRejectMessage("\nLa entidad no es un eje"); po.AddAllowedClass(typeof(Polyline), false); po.AddAllowedClass(typeof(Polyline2d), false);
                po.Keywords.Add("Fichero");
                var pr = CadUtil.Ed.GetEntity(po);
                if (pr.Status == PromptStatus.Keyword)
                {
                    string path;
                    using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de MDT o LandXML (*.EJE;*.xml)|*.EJE;*.xml|Eje de MDT (*.EJE)|*.EJE|LandXML (*.xml)|*.xml|Todos (*.*)|*.*" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        path = dlg.FileName;
                    }
                    var doc = ReadReviewFile(path, names => AxisConvertForm.ChooseAlignment(null, names));
                    if (doc == null) return;
                    var table = AxisEntryTable.FromNodes(doc.Elements, doc.HasHeader && doc.Speed > 0 ? doc.Speed : Opt.Speed, doc.Norm ?? Opt.Category);
                    using (var f = new AxisEntryForm(table))
                    {
                        f.Text = "Revisar Eje - " + Path.GetFileName(path);
                        if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                        if (f.Modified && doc.Alignments.Count > 0
                            && !Prompts.YesNo("El eje tiene asociadas alineaciones fijas, móviles, etc. Al haber cambiado los nodos, se guardará sin ellas. ¿Continuar?", false)) return;
                        using (var dlg = new SaveFileDialog { Title = "Guardar eje", Filter = "Eje de MDT (*.EJE)|*.EJE|LandXML (*.xml)|*.xml", FileName = Path.GetFileNameWithoutExtension(path) + ".EJE", InitialDirectory = Path.GetDirectoryName(path), OverwritePrompt = true })
                        {
                            if (dlg.ShowDialog() != DialogResult.OK) return;
                            CadUtil.Msg(RunReviewSave(doc, table, f.Modified, dlg.FileName));
                        }
                    }
                    return;
                }
                if (pr.Status != PromptStatus.OK) return;
                var sb = new StringBuilder();
                var axis = LoadAxis(db, pr.ObjectId, sb);
                var t = AxisEntryTable.FromNodes(axis.ToNodes(), axis.Speed, axis.Category);
                using (var f = new AxisEntryForm(t))
                {
                    f.Text = "Revisar Eje - " + axis.Name;
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    if (!f.Modified && t.Speed == axis.Speed && t.Category == axis.Category) { CadUtil.Msg("Eje sin cambios."); return; }
                    if (axis.Alignments.Count > 0
                        && !Prompts.YesNo("El eje tiene asociadas alineaciones fijas, móviles, etc. Al sustituir el eje se eliminarán. ¿Continuar?", false)) return;
                    ObjectId created;
                    CadUtil.Msg(RunEntry(db, t, axis.Name, pr.ObjectId, null, out created) + sb);
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Buscar Eje

        internal static List<AxisSearchRow> FindAxes(Database db)
        {
            var rows = new List<AxisSearchRow>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline)) continue;
                    if (!AxisService.IsAxis(tr, id)) continue;
                    string warn; var a = AxisService.Load(tr, id, out warn);
                    rows.Add(new AxisSearchRow { Name = a.Name, StartPk = a.StartPk, EndPk = a.EndPk, Length = a.Length, Id = id });
                }
                tr.Commit();
            }
            return rows;
        }

        /// <summary><i>Zoom al Eje</i>: selecciona la polilínea y encuadra el dibujo en ella.</summary>
        internal static void ZoomToAxis(Database db, ObjectId id)
        {
            Extents3d ext;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { ext = tr.GetObject(id, OpenMode.ForRead) is Entity e ? e.GeometricExtents : new Extents3d(); tr.Commit(); }
            Prompts.ZoomTo(ext.MinPoint, ext.MaxPoint);
            try { CadUtil.Ed.SetImpliedSelection(new[] { id }); } catch (Autodesk.AutoCAD.Runtime.Exception) { }
        }

        /// <summary><i>Zoom al P.K.</i>: centra la vista en el punto del PK con el tamaño del radio.</summary>
        internal static AxisPoint ZoomToPk(Database db, ObjectId id, double pk, double radius)
        {
            var axis = LoadAxis(db, id, null);
            var p = AxisQuery.PointAt(axis, pk);
            Prompts.ZoomCenter(p.X, p.Y, radius);
            return p;
        }

        // Redraw: sin él, AutoCAD quita al terminar la orden la selección que deja «Zoom al Eje»
        [CommandMethod("ITCP", "ITEJEBUSCAR", CommandFlags.Modal | CommandFlags.Redraw)]
        public void FindCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var rows = FindAxes(db);
                if (rows.Count == 0) { CadUtil.Msg("No hay ejes en el dibujo"); return; }
                int sel = 0; double pk = rows[0].StartPk, radius = 20;
                while (true)
                {
                    AxisSearchAction act; double npk, nr; int ns;
                    using (var f = new AxisSearchForm(rows, sel, pk, radius))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        act = f.Action; npk = f.Pk; nr = f.ZoomRadius; ns = f.Selected;
                    }
                    if (act == AxisSearchAction.Close) return;
                    sel = ns; pk = npk; radius = nr;
                    var id = (ObjectId)rows[sel].Id;
                    try
                    {
                        if (act == AxisSearchAction.ZoomAxis) { ZoomToAxis(db, id); return; }
                        if (act == AxisSearchAction.ZoomPk) { ZoomToPk(db, id, pk, radius); return; }
                        if (act == AxisSearchAction.List)
                        {
                            CadUtil.Ed.SetImpliedSelection(new[] { id });
                            CadUtil.Doc.SendStringToExecute("ITEJELISTAR ", true, false, false);
                            return;
                        }
                    }
                    catch (ArgumentException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Adaptar a Curva y Editar Vértice

        internal static string RunCurve(Database db, ObjectId id, Point3d near, double radius, out ObjectId created)
        {
            var sb = new StringBuilder();
            var axis = LoadAxis(db, id, sb);
            int line = AxisClothoid.NearestVertex(axis, near.X, near.Y);
            if (line < 0) throw new InvalidOperationException("ERROR: No puede adaptarse a curva: no hay ningún vértice entre dos rectas en el eje");
            var r = AxisVertexEdit.AdaptToCurve(axis, line, radius);
            created = Replace(db, id, r, sb);
            return AxisVertexEdit.Inserted(radius) + ". " + Summary(r) + Issues(r) + sb;
        }

        internal static string RunEditVertex(Database db, ObjectId id, Point3d near, double radius, double a1, double a2, out ObjectId created)
        {
            var sb = new StringBuilder();
            var axis = LoadAxis(db, id, sb);
            var r = AxisVertexEdit.Edit(axis, CurveElementAt(axis, near), radius, a1, a2);
            created = Replace(db, id, r, sb);
            return "Vértice modificado. " + Summary(r) + Issues(r) + sb;
        }

        /// <summary>El elemento curvo (arco o clotoide) más cercano al punto.</summary>
        internal static int CurveElementAt(PlanAxis axis, Point3d p)
        {
            int e = AxisQuery.Project(axis, p.X, p.Y).Element;
            if (e < 0 || e >= axis.Elements.Count || axis.Elements[e].Kind == AxisKind.Line) throw new InvalidOperationException("Seleccione una curva o una clotoide del eje");
            return e;
        }

        /// <summary>Radio y parámetros A de entrada y de salida del grupo (clotoide, arco, clotoide) que contiene el elemento.</summary>
        internal static void CurveData(PlanAxis axis, int element, out double radius, out double a1, out double a2)
        {
            int i = element, j = element;
            while (i > 0 && axis.Elements[i - 1].Kind == AxisKind.Clothoid) i--;
            while (j + 1 < axis.Elements.Count && axis.Elements[j + 1].Kind == AxisKind.Clothoid) j++;
            var arc = axis.Elements.Skip(i).Take(j - i + 1).FirstOrDefault(e => e.Kind == AxisKind.Arc);
            radius = Math.Abs(arc != null ? arc.Radius : axis.Elements[element].Radius);
            a1 = axis.Elements[i].Kind == AxisKind.Clothoid ? axis.Elements[i].ClothoidA : 0;
            a2 = axis.Elements[j].Kind == AxisKind.Clothoid && j != i ? axis.Elements[j].ClothoidA : 0;
        }

        [CommandMethod("ITCP", "ITEJECURVA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void CurveCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "\nAdapta alineación a curva\nSeleccione eje: ");
                if (id.IsNull) return;
                while (true)
                {
                    Point3d p;
                    if (!Prompts.Point("Seleccione vértice: ", out p)) return;
                    double r;
                    if (!Prompts.Double("Radio: ", 100, out r)) return;
                    try { ObjectId c; CadUtil.Msg(RunCurve(db, id, p, r, out c)); id = c; }
                    catch (ArgumentException ex) { CadUtil.Msg("** " + ex.Message); }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITEJEEDITAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EditVertexCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var id = PickAxis(db, "\nEditar vértices de eje\nSeleccione eje: ");
                if (id.IsNull) return;
                while (true)
                {
                    Point3d p;
                    if (!Prompts.Point("Seleccione vértice (una curva o clotoide): ", out p)) return;
                    var axis = LoadAxis(db, id, null);
                    int e;
                    try { e = CurveElementAt(axis, p); } catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); continue; }
                    double r, a1, a2; CurveData(axis, e, out r, out a1, out a2);
                    if (axis.Alignments.Count > 0 && !Prompts.YesNo("El eje tiene asociadas alineaciones fijas, móviles, etc. Si continua con la edición, se eliminaran estas alineaciones. ¿Continuar?", false)) return;
                    using (var f = new AxisVertexForm(r, a1, a2))
                    {
                        if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) continue;
                        try { ObjectId c; CadUtil.Msg(RunEditVertex(db, id, p, f.Radius, f.A1, f.A2, out c)); id = c; }
                        catch (ArgumentException ex) { CadUtil.Msg("** " + ex.Message); MessageBox.Show(ex.Message, "Editar Vértice", MessageBoxButtons.OK, MessageBoxIcon.Information); }
                    }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
