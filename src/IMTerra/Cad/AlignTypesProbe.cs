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

[assembly: CommandClass(typeof(IMTerra.Cad.AlignTypesProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 059 (<c>ITPRUEBA059</c>): el editor «Cálculo de Alineaciones» con los oráculos de el programa de referencia de §75 copiados en
    /// <c>ITCP_PRUEBAS25\alineaciones_059</c> (Móvil Especial, Retrogiratoria, las cuatro acopladas, Enlace y Fija 3P): abrir, calcular, comparar los
    /// nodos, aceptar el eje con una acoplada, guardar el .EJE con el arco largo en dos nodos, y las capturas del editor. Borra el dibujo abierto: se
    /// lanza en uno de pruebas. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr059_probe.txt</c>).
    /// </summary>
    public class AlignTypesProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        Database _db;

        static readonly string[] Oracles = {
            "t21_movil_especial.EJE", "t31_retrogiratoria.EJE", "t31_retrogiratoria_d5.EJE", "t40_acoplada_p1.EJE", "t40_acoplada_p1_LA100.EJE",
            "t41_acoplada_p2_L100_LA100b.EJE", "t42_retroacoplada_p1_L100_LA50.EJE", "t43_retroacoplada_p2_L100_LA50.EJE", "t50_enlace_R200_L100.EJE" };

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

        static string Mm(double v) { return (v * 1000).ToString("0.0", Inv) + " mm"; }

        [CommandMethod("ITCP", "ITPRUEBA059", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "alineaciones_059");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr059_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA059", Line, _src, "t11_fija3p.ALN", "t21_movil_especial.EJE", "t31_retrogiratoria.EJE", "t31_retrogiratoria_d5.EJE", "t40_acoplada_p1.EJE",
                "t40_acoplada_p1_LA100.EJE", "t41_acoplada_p2_L100_LA100b.EJE", "t42_retroacoplada_p1_L100_LA50.EJE",
                "t43_retroacoplada_p2_L100_LA50.EJE", "t50_enlace_R200_L100.EJE")) return;
            Section("dibujo vacío", EraseAll);
            Section("editor con los oráculos de el programa de referencia (§75)", OraclesInEditor);
            Section("aceptar y guardar un eje con acoplada", AcceptAndSave);
            Section("Fija 3P en el editor", Fixed3P);
            Section("cuadros", Interface);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA059: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        void EraseAll()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        /// <summary>Mayor diferencia (PK, X, Y) entre dos listas de nodos; NaN si no tienen el mismo número.</summary>
        static double MaxDiff(List<EjeElement> a, List<EjeElement> b)
        {
            if (a.Count != b.Count) return double.NaN;
            double m = 0;
            for (int i = 0; i < a.Count; i++)
                m = Math.Max(m, Math.Max(Math.Abs(a[i].Pk - b[i].Pk), Math.Max(Math.Abs(a[i].X - b[i].X), Math.Abs(a[i].Y - b[i].Y))));
            return m;
        }

        void OraclesInEditor()
        {
            foreach (var name in Oracles)
            {
                string path = Path.Combine(_src, name);
                if (!File.Exists(path)) { Check("Existe " + path + " (variable ITCP_PRUEBAS25)", false); continue; }
                var s = new AlignEditorState();
                s.Editor = AlignEditorFiles.Open(path, s);
                var sol = s.Editor.Evaluate();
                if (!sol.Ok) { Check(name + ": se calcula", false, "fila " + (sol.FailedIndex + 1) + ": " + sol.Message); continue; }
                double d = MaxDiff(AxisEje.ToDocument(sol.Axis).Elements, EjeFile.Read(path).Elements);
                Check(name + ": calculado en el editor, nodos de el programa de referencia a ≤ 3 cm", !double.IsNaN(d) && d <= 0.03, double.IsNaN(d) ? "otro número de nodos" : Mm(d));
            }
        }

        void AcceptAndSave()
        {
            string path = Path.Combine(_src, "t40_acoplada_p1.EJE");
            if (!File.Exists(path)) { Check("Existe " + path, false); return; }
            var s = new AlignEditorState();
            s.Editor = AlignEditorFiles.Open(path, s);
            var sol = s.Editor.Evaluate();
            ObjectId axisId;
            string msg = AlignEditorCommands.RunAccept(_db, s.Editor, "Acoplada", 0, 80, "Carretera general", ObjectId.Null, "", out axisId);
            PlanAxis ax;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction()) { string w; ax = AxisService.Load(tr, axisId, out w); tr.Commit(); }
            Check("Aceptar: eje con 10 alineaciones, la acoplada a P1 entre ellas, y los mismos elementos", ax.Alignments.Count == 10 && ax.Alignments[5].Kind == AlignmentKind.CoupledP1
                && ax.Alignments[5].CoupledLength == 20 && ax.Elements.Count == sol.Axis.Elements.Count && Math.Abs(ax.Length - sol.Axis.Length) < 1e-3, msg);
            // abrir el eje del dibujo en el editor: se vuelve a calcular igual
            bool isAxis;
            var s2 = new AlignEditorState();
            s2.Editor = AlignEditorCommands.RunOpen(_db, axisId, s2, out isAxis);
            var sol2 = s2.Editor.Evaluate();
            Check("Abrir ese eje en el editor: se calcula igual", isAxis && sol2.Ok && Math.Abs(sol2.Axis.Length - sol.Axis.Length) < 1e-6);
            // guardar .EJE: el arco largo de la acoplada en dos nodos, como el programa de referencia
            string outEje = Path.Combine(_out, "pr059_acoplada.EJE");
            if (File.Exists(outEje)) File.Delete(outEje);
            string m = AlignEditorFiles.Save(outEje, s);
            var written = EjeFile.Read(outEje);
            var refData = EjeFile.Read(path);
            Check("Guardar .EJE: los mismos nodos que el programa de referencia (el arco largo en dos) y la línea 40", written.Elements.Count == refData.Elements.Count
                && written.Alignments.Any(a => a.Code == 40), m + " — " + written.Elements.Count + " nodos");
        }

        void Fixed3P()
        {
            string path = Path.Combine(_src, "t11_fija3p.ALN");
            if (!File.Exists(path)) { Check("Existe " + path, false); return; }
            var s = new AlignEditorState();
            s.Editor = AlignEditorFiles.Open(path, s);
            s.Editor.Evaluate();
            var r = s.Editor.Rows[7];
            Check("Fija 3P: sigue como Fija 3P en la tabla, con R 139,866 y el punto de paso", r.Kind == AlignmentKind.Fixed3P && Math.Abs(r.Radius - 139.866) < 1e-3
                && Math.Abs(r.X3 - 418976.08) < 1e-6 && Math.Abs(r.Y3 - 4167179.632) < 1e-6, "R " + r.Radius.ToString("0.000", Inv));
            // aceptar un eje con una Fija 3P (la fija 7 de Eje1 por tres puntos) y volver a leerlo: sigue siendo Fija 3P con su punto de paso (D-4)
            string eje1 = Path.Combine(_src, "Eje1.EJE");
            if (File.Exists(eje1))
            {
                var se = new AlignEditorState();
                se.Editor = AlignEditorFiles.Open(eje1, se);
                var f7 = se.Editor.Rows[6]; var loc = AlignmentGeometry.FixedLocus(f7);
                double r1 = Math.Atan2(f7.X1 - loc.Px, f7.Y1 - loc.Py), r2 = Math.Atan2(f7.X2 - loc.Px, f7.Y2 - loc.Py);
                double rm = r1 + AlignmentGeometry.Wrap((r2 - r1) * loc.Side) / 2 * loc.Side;
                f7.Kind = AlignmentKind.Fixed3P; f7.X3 = loc.Px + loc.R * Math.Sin(rm); f7.Y3 = loc.Py + loc.R * Math.Cos(rm);
                var sol = se.Editor.Evaluate();
                ObjectId id;
                string msg = AlignEditorCommands.RunAccept(_db, se.Editor, "Tres puntos", 0, 80, "Carretera general", ObjectId.Null, "", out id);
                PlanAxis ax;
                using (var tr = _db.TransactionManager.StartOpenCloseTransaction()) { string w; ax = AxisService.Load(tr, id, out w); tr.Commit(); }
                var b = ax.Alignments.Count > 6 ? ax.Alignments[6] : null;
                Check("Aceptar un eje con Fija 3P: al leerlo sigue siendo Fija 3P con su punto de paso", sol.Ok && b != null && b.Kind == AlignmentKind.Fixed3P
                    && Math.Abs(b.X3 - f7.X3) < 1e-5 && Math.Abs(b.Radius - 139.853407) < 1e-4, msg);
            }
            string outAln = Path.Combine(_out, "pr059_fija3p.ALN");
            if (File.Exists(outAln)) File.Delete(outAln);
            AlignEditorFiles.Save(outAln, s);
            Check("Guardar .ALN: la línea 11 con el punto de paso al final", File.Exists(outAln) && File.ReadAllLines(outAln).Any(l => l.StartsWith("11\t") && l.EndsWith("418976.080000\t4167179.632000")));
        }

        void Save(Bitmap bmp, string name, int minColors)
        {
            string f = Path.Combine(_out, "pr059_" + name + ".png");
            bmp.Save(f, System.Drawing.Imaging.ImageFormat.Png);
            var colors = new HashSet<int>();
            for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
            Check("Cuadro pintado: " + name, colors.Count >= minColors, colors.Count + " colores");
        }

        void Interface()
        {
            foreach (var t in new[] { Tuple.Create("t21_movil_especial.EJE", 5, 0, "dlg_movil_especial"), Tuple.Create("t40_acoplada_p1.EJE", 5, 0, "dlg_acoplada"),
                Tuple.Create("t50_enlace_R200_L100.EJE", 5, 1, "dlg_enlace_eje") })
            {
                string path = Path.Combine(_src, t.Item1);
                if (!File.Exists(path)) { Check("Existe " + path, false); continue; }
                var s = new AlignEditorState();
                s.Editor = AlignEditorFiles.Open(path, s);
                s.Editor.Evaluate();
                s.Row = t.Item2; s.Tab = t.Item3;
                using (var f = new AlignEditorForm(s)) using (var bmp = f.Snapshot()) Save(bmp, t.Item4, 12);
            }
        }
    }
}
