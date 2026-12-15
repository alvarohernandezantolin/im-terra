using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.AlignEditorProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 058 (<c>ITPRUEBA058</c>): el editor por sus <c>Run…</c> con el <c>Eje1.EJE</c> de Ejemplo13 (abrir, fijar, dibujar,
    /// aceptar creando y sustituyendo el eje, guardar .EJE y .ALN, abrir un eje sin alineaciones y un grupo de elementos) y la librería en un fichero
    /// de pruebas (crear, guardar un grupo, dibujarlo, importar la de el programa de referencia copiada en <c>ITCP_PRUEBAS25</c>); pinta los cuadros y mira el menú,
    /// la cinta y la ayuda. Borra el dibujo abierto: se lanza en uno de pruebas. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr058_probe.txt</c>).
    /// </summary>
    public class AlignEditorProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        Database _db;

        void Line(string text) { File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false)); }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail.Replace("\n", " / ")));
            if (!ok) _bad++;
        }

        void Section(string name, System.Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        static string F(double v) { return v.ToString("0.####", Inv); }
        static bool Near(double a, double b, double tol = 1e-3) { return Math.Abs(a - b) <= tol; }

        [CommandMethod("ITCP", "ITPRUEBA058", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "alineaciones_058");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr058_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA058", Line, _src, "Eje1.EJE")) return;
            Section("dibujo vacío", EraseAll);
            Section("editor con Eje1.EJE: abrir, dibujar, aceptar, fijar y sustituir", Editor);
            Section("editor: guardar .EJE y .ALN", Files);
            Section("editor: eje sin alineaciones y grupo de elementos", FromElements);
            Section("librería: crear, guardar un grupo, dibujar e importar", Library);
            Section("cuadros, menú, cinta y ayuda", Interface);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA058: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        void EraseAll()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        string Eje1 { get { return Path.Combine(_src, "Eje1.EJE"); } }

        PlanAxis LoadAxis(ObjectId id)
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                string w; var a = AxisService.Load(tr, id, out w);
                tr.Commit();
                return a;
            }
        }

        ObjectId _axis;

        void Editor()
        {
            if (!File.Exists(Eje1)) { Check("Existe " + Eje1 + " (variable ITCP_PRUEBAS25)", false); return; }
            var s = new AlignEditorState();
            s.Editor = AlignEditorFiles.Open(Eje1, s);
            var sol = s.Editor.Evaluate();
            Check("Abrir Eje1.EJE: 9 alineaciones calculadas, 13 elementos", s.Editor.Rows.Count == 9 && sol.Ok && sol.Axis.Elements.Count == 13, sol.Message);
            // Dibujar: 13 elementos sueltos en EJE-ALINEACIONES con datos ALIN
            var ids = AlignEditorCommands.RunDraw(_db, s.Editor);
            bool loose = true;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids) { var d = TraceGroupService.Data(tr, id); loose &= d != null && d.Own && string.IsNullOrEmpty(d.Prev) && string.IsNullOrEmpty(d.Next); }
                tr.Commit();
            }
            Check("Dibujar: 13 elementos sueltos con datos ALIN (D-5)", ids.Count == 13 && loose);
            // Aceptar: eje nuevo con sus alineaciones
            string msg = AlignEditorCommands.RunAccept(_db, s.Editor, "Eje1", 0, 80, "Carretera general", ObjectId.Null, "", out _axis);
            var ax = LoadAxis(_axis);
            Check("Aceptar: eje nuevo con 9 alineaciones y 13 elementos (versión 3)", ax.Alignments.Count == 9 && ax.Elements.Count == 13 && Near(ax.Length, 751.5, 0.05), msg + " L " + F(ax.Length));
            // abrir el eje del dibujo, fijar la giratoria 3 y sustituirlo
            bool isAxis;
            var s2 = new AlignEditorState();
            s2.Editor = AlignEditorCommands.RunOpen(_db, _axis, s2, out isAxis);
            string fm;
            bool fixedOk = s2.Editor.Fix(2, out fm);
            var r = s2.Editor.Rows[2];
            Check("Fijar la giratoria 3: fija R 45 con P1 418609,456 / 4167267,556", isAxis && fixedOk && r.Kind == AlignmentKind.Fixed && Near(r.X1, 418609.456, 5e-3) && Near(r.Y1, 4167267.556, 5e-3), fm);
            ObjectId replaced;
            msg = AlignEditorCommands.RunAccept(_db, s2.Editor, "Eje1", 0, 80, "Carretera general", _axis, "", out replaced);
            var ax2 = LoadAxis(replaced);
            Check("Aceptar sobre el eje de partida: lo sustituye (D-6)", _axis.IsErased && !replaced.IsErased && ax2.Alignments[2].Kind == AlignmentKind.Fixed && ax2.Elements.Count == 13, msg);
            _axis = replaced;
        }

        void Files()
        {
            var s = new AlignEditorState();
            s.Editor = AlignEditorFiles.Open(Eje1, s);
            string eje = Path.Combine(_out, "pr058_eje.EJE"), aln = Path.Combine(_out, "pr058_tipos.ALN");
            foreach (var f in new[] { eje, aln }) if (File.Exists(f)) File.Delete(f);
            string m = AlignEditorFiles.Save(eje, s);
            var back = AxisEje.Read(eje);
            Check("Guardar .EJE: se lee con sus 9 alineaciones", back.Alignments.Count == 9 && back.Elements.Count == 13, m);
            s.Editor.Insert(5, AlignmentKind.Link);
            s.Editor.Evaluate();
            bool threw = false;
            try { AlignEditorFiles.Save(Path.Combine(_out, "pr058_no.EJE"), s); } catch (InvalidOperationException) { threw = true; }
            Check("Con un enlace no se calcula: el .EJE se niega y se ofrece .ALN", threw && s.Editor.State(5) == AlignmentRowState.Error);
            AlignEditorFiles.Save(aln, s);
            var t = File.ReadAllText(aln);
            Check("Guardar .ALN con el enlace (código 50)", t.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Length == 10 && t.Contains("\r\n50\t"));
            var refData = Path.Combine(_src, "tipos_valores.ALN");
            if (File.Exists(refData))
            {
                var s3 = new AlignEditorState(); s3.Editor = AlignEditorFiles.Open(refData, s3);
                Check("Abrir el .ALN de el programa de referencia con los 11 tipos (tipos_valores.ALN)", s3.Editor.Rows.Count == 11 && s3.Editor.Rows[6].Kind == AlignmentKind.CoupledP1 && s3.Editor.Rows[6].CoupledLength == 44);
            }
        }

        void FromElements()
        {
            // eje sin alineaciones (vértice con clotoides) → fijas
            var l1 = TraceRef.Line(420000, 0, 420100, 0, 420050, 0);
            var l2 = TraceRef.Line(420100, 0, 420170.710678, 70.710678, 420135, 35);
            var chain = TraceClothoids.CurveClothoidLines(l1, l2, 50, 40, 30).ChainElements(0);
            var axis = new PlanAxis { Name = "Vertice" };
            foreach (var e in chain) axis.Elements.Add(e.ToAxisElement());
            ObjectId id;
            using (var tr = _db.TransactionManager.StartTransaction()) { id = AxisService.Create(tr, _db, axis, "EJE", 0, "", 1.0); tr.Commit(); }
            var s = new AlignEditorState(); bool isAxis;
            s.Editor = AlignEditorCommands.RunOpen(_db, id, s, out isAxis);
            var sol = s.Editor.Evaluate();
            Check("Eje sin alineaciones → 3 fijas que dan el mismo eje (D-2)", isAxis && s.Editor.Rows.Count == 3 && sol.Ok && sol.Axis.Elements.Count == 5 && Near(sol.Axis.Length, axis.Length, 1e-4), sol.Message);
            // grupo de elementos de trazado → fijas
            List<ObjectId> gids;
            using (var tr = _db.TransactionManager.StartTransaction()) { gids = TraceGroupService.Draw(tr, _db, chain.Select(e => { var c = e.Clone(); c.Y += 500; return c; }).ToList(), AppSettings.Current.Axis.AlignDraw.Config); tr.Commit(); }
            var s2 = new AlignEditorState();
            s2.Editor = AlignEditorCommands.RunOpen(_db, gids[2], s2, out isAxis);
            Check("Grupo de elementos de trazado → 3 fijas", !isAxis && s2.Editor.Rows.Count == 3 && s2.Editor.Evaluate().Ok);
        }

        void Library()
        {
            string path = Path.Combine(_out, "pr058_libAlin.ini");
            foreach (var f in new[] { path, Path.ChangeExtension(path, ".BAK") }) if (File.Exists(f)) File.Delete(f);
            var lib = new TraceLibrary();
            lib.AddCategory("Prueba");
            lib.Write(path);
            Check("Categoría nueva: el fichero tiene 12 bytes como el de el programa de referencia", new FileInfo(path).Length == 12);
            // un grupo de la sonda: recta, clotoide, curva, clotoide, recta (056)
            var l1 = TraceRef.Line(420000, 1000, 420100, 1000, 420050, 1000);
            var l2 = TraceRef.Line(420100, 1000, 420170.710678, 1070.710678, 420135, 1035);
            var chain = TraceClothoids.CurveClothoidLines(l1, l2, 50, 40, 30).ChainElements(0);
            List<ObjectId> gids;
            using (var tr = _db.TransactionManager.StartTransaction()) { gids = TraceGroupService.Draw(tr, _db, chain, AppSettings.Current.Axis.AlignDraw.Config); tr.Commit(); }
            List<TraceJoint> joints;
            var pieces = TraceLibraryCommands.RunPieces(_db, gids[1], out joints);
            lib.AddItem("Prueba", "CCC", pieces);
            lib.Write(path);
            Check("Guardar un grupo: 5 piezas, .BAK del anterior", pieces.Count == 5 && joints.Count == 0 && File.Exists(Path.ChangeExtension(path, ".BAK")));
            var read = TraceLibrary.Read(path);
            var it = read.Categories[0].Items[0];
            var ids = TraceLibraryCommands.RunDraw(_db, it, 421000, 1000, 100, 50);
            var g = TraceEditCommands.Load(_db, ids[0]);
            Check("Dibujar el elemento: 5 agrupados con PK desde 50 y la misma longitud", ids.Count == 5 && g.Ids.Count == 5 && Near(g.Group.StartPk, 50, 1e-9)
                && Near(g.Group.Length, chain.Sum(e => e.Length), 1e-6) && TraceGroup.Continuity(g.Group.Elements).Count == 0);
            bool notGrouped = false;
            using (var tr = _db.TransactionManager.StartTransaction()) { var loose = TraceService.Draw(tr, _db, new[] { TraceElement.NewLine(0, 0, 0, 10) }, AppSettings.Current.Axis.AlignDraw.Config, false); tr.Commit();
                try { TraceLibraryCommands.RunPieces(_db, loose[0], out joints); } catch (TraceException ex) { notGrouped = ex.Message == "El elemento no esta agrupado"; } }
            Check("Un elemento suelto: «El elemento no esta agrupado»", notGrouped);
            // importar la de el programa de referencia (copia en _pruebas)
            string refData = Path.Combine(_src, "libAlin_ref.ini"), own = Path.Combine(_out, "pr058_importada.ini");
            if (File.Exists(refData))
            {
                if (File.Exists(own)) File.Delete(own);
                var imp = TraceLibraryCommands.RunImport(refData, own);
                Check("Importar la librería de el programa de referencia: «Ovoide» y «Vertice», mismo texto", imp.Categories.Count == 1 && imp.Categories[0].Items.Count == 2
                    && File.ReadAllText(own) == File.ReadAllText(refData) && File.ReadAllText(refData).Length > 0);
            }
            else Check("Existe " + refData, false);
        }

        void Save(Bitmap bmp, string name, int minColors)
        {
            string f = Path.Combine(_out, "pr058_" + name + ".png");
            bmp.Save(f, System.Drawing.Imaging.ImageFormat.Png);
            var colors = new HashSet<int>();
            for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
            Check("Cuadro pintado: " + name, colors.Count >= minColors, colors.Count + " colores");
        }

        void Interface()
        {
            var s = new AlignEditorState();
            s.Editor = File.Exists(Eje1) ? AlignEditorFiles.Open(Eje1, s) : new AlignmentEditor(null, 0);
            s.Editor.Insert(5, AlignmentKind.CoupledP1);
            s.Row = 5;
            using (var f = new AlignEditorForm(s)) using (var bmp = f.Snapshot()) Save(bmp, "dlg_editor", 12);
            s.Editor.Remove(5); s.Tab = 1; s.Row = 2;
            using (var f = new AlignEditorForm(s)) using (var bmp = f.Snapshot()) Save(bmp, "dlg_editor_eje", 12);
            var lib = TraceLibrary.Parse("[Prueba]\r\n* Ovoide\r\n\t1, -100.000000, 132.583351\r\n\t2, 100.000000, 50.000000, 70.137479\r\n\t1, -50.000000, 53.893534\r\n\r\n");
            using (var f = new TraceLibraryForm(lib, () => { }, "Prueba", "Ovoide")) using (var bmp = f.Snapshot()) Save(bmp, "dlg_libreria", 12);
            using (var f = new TraceLibraryDrawForm(420000, 4168500, 100, 50)) using (var bmp = f.Snapshot()) Save(bmp, "dlg_libreria_dibujar", 6);
            using (var f = new TraceAxisForm("Eje1", 0, 751.5, 80, "Carretera general", false, "Calcular Alineaciones")) using (var bmp = f.Snapshot()) Save(bmp, "dlg_calcular", 6);

            var cmds = new[] { "ITALINCALCULAR", "ITALINLIBRERIA" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Alineaciones")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }
    }
}
