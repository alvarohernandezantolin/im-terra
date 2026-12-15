using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 058 (Alineaciones ▸ Librería y editor tabular) con los oráculos de el programa de referencia (§74 de Funciones_probadas.md;
        // ficheros de _pruebas\alineaciones_058\ copiados aquí como texto) y el Eje1.EJE de Ejemplo13 (§15).

        const string S = "-9876543210.123457";

        // tipos_058.ALN: una alineación de cada tipo, vacía
        static readonly string Aln058Empty = string.Join("\r\n", new[] {
            "10\t" + S + "\t" + S + "\t" + S + "\t" + S + "\t" + S + "\t0.000000\t0.000000\t0.000000",
            "11\t" + S + "\t" + S + "\t" + S + "\t" + S + "\t" + S + "\t0.000000\t0.000000\t0.000000\t" + S + "\t" + S,
            "20\t" + S + "\t0.000000\t0.000000",
            "21\t" + S + "\t0.000000\t0.000000",
            "30\t" + S + "\t" + S + "\t" + S + "\t0.000000\t0.000000\t0.000000",
            "31\t" + S + "\t" + S + "\t" + S + "\t0.000000\t0.000000\t0.000000",
            "40\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "41\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "42\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "43\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "50\t" + S + "\t0.000000\t0.000000\t0.000000" }) + "\r\n";

        // tipos_valores.ALN: los mismos con un valor distinto en cada celda
        static readonly string Aln058Values = string.Join("\r\n", new[] {
            "10\t4.000000\t5.000000\t6.000000\t7.000000\t1.000000\t2.000000\t3.000000\t8.000000",
            "10\t24.000000\t25.000000\t26.000000\t27.000000\t21.000000\t22.000000\t23.000000\t28.000000",
            "20\t" + S + "\t0.000000\t0.000000",
            "21\t300.000000\t12.000000\t13.000000",
            "30\t" + S + "\t" + S + "\t" + S + "\t0.000000\t0.000000\t0.000000",
            "31\t17.000000\t18.000000\t400.000000\t14.000000\t15.000000\t16.000000",
            "40\t100.000000\t11.000000\t22.000000\t33.000000\t44.000000\t00",
            "41\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "42\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "43\t" + S + "\t0.000000\t0.000000\t0.000000\t0.000000\t00",
            "50\t200.000000\t55.000000\t66.000000\t77.000000" }) + "\r\n";

        // libAlin.ini de el programa de referencia tras crear «Vertice» y «Ovoide» en la categoría «Prueba» (§74.2)
        const string LibAlinRef = "[Prueba]\r\n* Ovoide\r\n\t1, -100.000000, 132.583351\r\n\t2, 100.000000, 50.000000, 70.137479\r\n\t1, -50.000000, 53.893534\r\n"
            + "* Vertice\r\n\t0, 62.328728\r\n\t2, 0.000000, -60.000000, 40.000000\r\n\t1, 60.000000, 175.162226\r\n\r\n";

        static PlanAxis Eje1Oracle() { return AxisEje.Read(Ex25(@"Ejemplo13\resultados\Eje1.EJE")); }

        static void TestAln058()
        {
            var empty = AlnFile.Parse(Aln058Empty);
            var kinds = new[] { AlignmentKind.Fixed, AlignmentKind.Fixed3P, AlignmentKind.Mobile, AlignmentKind.MobileSpecial, AlignmentKind.Rotating, AlignmentKind.RetroRotating,
                AlignmentKind.CoupledP1, AlignmentKind.CoupledP2, AlignmentKind.RetroCoupledP1, AlignmentKind.RetroCoupledP2, AlignmentKind.Link };
            Check(empty.Count == 11 && empty.Select(a => a.Kind).SequenceEqual(kinds), "los 11 tipos del .ALN: " + string.Join(",", empty.Select(a => a.Kind)));
            Check(double.IsNaN(empty[0].X1) && double.IsNaN(empty[0].Radius) && empty[0].A1 == 0, "centinela = vacío (NaN)");
            Check(AlnFile.ToText(empty) == Aln058Empty, "ida y vuelta del .ALN vacío:\n" + AlnFile.ToText(empty));
            var v = AlnFile.Parse(Aln058Values);
            Check(v.Count == 11, "11 alineaciones con valores");
            var f = v[0];
            Check(f.X1 == 4 && f.Y1 == 5 && f.X2 == 6 && f.Y2 == 7 && f.Radius == 1 && f.A1 == 2 && f.A2 == 3 && f.Offset == 8, "fija: X1 Y1 X2 Y2 R A1 A2 Retranqueo");
            Check(v[3].Kind == AlignmentKind.MobileSpecial && v[3].Radius == 300 && v[3].A1 == 12 && v[3].A2 == 13, "móvil especial: R A1 A2");
            Check(v[5].Kind == AlignmentKind.RetroRotating && v[5].X1 == 17 && v[5].Y1 == 18 && v[5].Radius == 400 && v[5].A1 == 14 && v[5].A2 == 15 && v[5].Offset == 16, "retrogiratoria: X Y R A1 A2 Distancia");
            Check(v[6].Kind == AlignmentKind.CoupledP1 && v[6].Radius == 100 && v[6].A1 == 11 && v[6].A2 == 22 && v[6].Length == 33 && v[6].CoupledLength == 44 && v[6].Flag == "00", "acoplada: R A1 A2 L LA 00");
            Check(v[10].Kind == AlignmentKind.Link && v[10].Radius == 200 && v[10].A1 == 55 && v[10].A2 == 66 && v[10].Length == 77, "enlace: R A1 A2 L");
            Check(AlnFile.ToText(v) == Aln058Values, "ida y vuelta del .ALN con valores");
            Check(AlignmentCodes.Code(AlignmentKind.Link) == 50 && AlignmentCodes.Name(AlignmentKind.RetroCoupledP2) == "Retroacoplada a P2" && AlignmentCodes.Name(AlignmentKind.Fixed) == "Fija 2P1R (dos puntos un radio)", "códigos y nombres de el programa de referencia");
            // en el bloque del .EJE (como texto en el fichero) se conservan con sus campos
            var lines = AlignmentLines.ToLines(v);
            var back = AlignmentLines.Parse(lines);
            Check(back.Count == 11 && back[6].Kind == AlignmentKind.CoupledP1 && back[6].CoupledLength == 44 && back[10].Length == 77, "bloque del .EJE con los tipos nuevos");
        }

        static void TestSolve058()
        {
            var eje = Eje1Oracle();
            var sol = AlignmentSolver.TrySolve(eje.Alignments, eje.StartPk);
            Check(sol.FailedIndex < 0 && sol.Axis.Elements.Count == 13, "Eje1: 13 elementos (" + sol.Message + ")");
            Check(sol.Owner.Count == 13 && sol.Owner[0] == 0 && sol.Owner[12] == 8 && sol.Owner.Distinct().Count() == 9, "alineación de cada elemento: " + string.Join(",", sol.Owner));
            Check(sol.Owner.Zip(sol.Owner.Skip(1), (a, b) => b >= a).All(x => x), "en orden");
            // la giratoria 3 da curva y clotoide de salida
            var g = Enumerable.Range(0, 13).Where(k => sol.Owner[k] == 2).Select(k => sol.Axis.Elements[k]).ToList();
            Check(g.Count == 2 && g[0].Kind == AxisKind.Arc && g[1].Kind == AxisKind.Clothoid, "giratoria 3: curva y clotoide");
            // una fila que falla
            var bad = eje.Alignments.Select(a => a.Clone()).ToList();
            bad[5].Radius = 1; // móvil imposible
            var sb = AlignmentSolver.TrySolve(bad, 0);
            Check(sb.FailedIndex == 5 && sb.Axis == null && sb.Message.Length > 0, "fila que falla: " + sb.FailedIndex + " " + sb.Message);
            // tipo no soportado (desde la 059 se calculan los 11 de el programa de referencia; queda el desconocido)
            var uns = eje.Alignments.Select(a => a.Clone()).ToList();
            uns[5] = new AxisAlignment { Kind = AlignmentKind.Unknown, Radius = 400 };
            var su = AlignmentSolver.TrySolve(uns, 0);
            Check(su.FailedIndex == 5 && su.Message.Contains("Alineación no soportada"), su.Message);
        }

        static void TestEditor058()
        {
            var eje = Eje1Oracle();
            var ed = new AlignmentEditor(eje.Alignments, eje.StartPk);
            var sol = ed.Evaluate();
            Check(sol.FailedIndex < 0 && ed.State(0) == AlignmentRowState.Ok && ed.State(8) == AlignmentRowState.Ok, "Eje1 calculado en el editor");
            // Fijar la giratoria 3 (§74.1)
            string msg;
            Check(ed.Fix(2, out msg), "fijar: " + msg);
            var r = ed.Rows[2];
            // A2: el solucionador del 006d da 48,317; el programa de referencia, 48,324 al recalcular y 48,320 en el propio Eje1.EJE (§15): tolerancia del cálculo iterativo
            Check(r.Kind == AlignmentKind.Fixed && Math.Abs(r.Radius - 45) < 1e-9 && Math.Abs(r.A2 - 48.3236) < 1e-2, "fija R 45, A2 48,324 (" + r.Radius + ", " + r.A2 + ")");
            Pt056(r.X1, r.Y1, 418609.456, 4167267.556, "P1 de la fijada", 5e-3);
            // P2 depende de la giratoria (iterativa): el programa de referencia da 418632,880 al recalcular y 418632,885 en el propio Eje1.EJE; IM-Terra, 418632,888
            Pt056(r.X2, r.Y2, 418632.880, 4167277.484, "P2 de la fijada", 1e-2);
            Check(ed.Evaluate().FailedIndex < 0, "sigue calculándose tras fijar");
            Check(!ed.Fix(0, out msg), "fijar una fija no hace nada: " + msg);
            // Invertir dos veces = igual
            var before = ed.Rows[4].Clone();
            ed.Invert(4);
            var inv = ed.Rows[4];
            Check(Math.Abs(inv.Radius + before.Radius) < 1e-12 && inv.X1 == before.X2 && inv.A1 == before.A2 && inv.A2 == before.A1, "invertir: −R, P1↔P2, A1↔A2 (D-3)");
            ed.Invert(4);
            Check(ed.Rows[4].X1 == before.X1 && ed.Rows[4].A1 == before.A1 && ed.Rows[4].Radius == before.Radius, "invertir dos veces");
            // subir, bajar, borrar, insertar
            ed.MoveDown(0); Check(ed.Rows[1].Kind == AlignmentKind.Fixed && ed.Rows[0].Radius == 0, "bajar");
            ed.MoveUp(1); Check(Math.Abs(ed.Rows[0].Radius + 95) < 1e-9, "subir");
            ed.Insert(1, AlignmentKind.Mobile); Check(ed.Rows.Count == 10 && ed.Rows[1].Kind == AlignmentKind.Mobile, "insertar una móvil");
            Check(ed.Evaluate().FailedIndex == 1 && ed.State(1) == AlignmentRowState.Error && ed.State(2) == AlignmentRowState.Pending, "la móvil vacía falla y lo siguiente queda pendiente");
            ed.Remove(1); Check(ed.Rows.Count == 9 && ed.Evaluate().FailedIndex < 0, "borrar");
            ed.InsertFrom(9, TraceElement.NewLine(419076.1648, 4167150.6459, 100, 50));
            Check(ed.Rows.Count == 10 && ed.Rows[9].Kind == AlignmentKind.Fixed && ed.Rows[9].Radius == 0 && Math.Abs(ed.Rows[9].X2 - 419126.1648) < 1e-6, "insertar desde una recta");
            ed.InsertFrom(0, TraceElement.NewArc(0, 0, 0, -50, 50));
            Check(Math.Abs(ed.Rows[0].Radius + 50) < 1e-9, "insertar desde una curva: su radio");
            // Dibujar Eje1 (§74.1): 13 elementos sueltos
            var e2 = new AlignmentEditor(eje.Alignments, eje.StartPk);
            var els = e2.DrawElements();
            Check(els.Count == 13 && els.All(e => e.Pk == 0), "dibujar: 13 elementos sueltos");
            // a la tolerancia del recálculo de el programa de referencia (§15: ≤ 3 mm)
            double cx0, cy0; els[0].Center(out cx0, out cy0);
            Pt056(cx0, cy0, 418406.7673, 4167226.3565, "dibujar: centro de la primera curva", 5e-3);
            var line = els.First(e => e.Kind == TraceKind.Line);
            double lx, ly; line.EndPoint(out lx, out ly);
            Pt056(line.X, line.Y, 418492.7699, 4167171.746, "dibujar: inicio de la primera recta", 5e-3);
            Pt056(lx, ly, 418609.4563, 4167267.5558, "dibujar: final de la primera recta", 5e-3);
            double fx, fy; els[12].EndPoint(out fx, out fy);
            Pt056(fx, fy, 419076.1648, 4167150.6459, "dibujar: final del eje", 5e-3);
            // Fija 3P: se calcula como 2P1R y, desde la 059 (D-4), se queda como Fija 3P en la tabla con su radio
            var p3 = new AlignmentEditor(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed3P, X1 = 0, Y1 = 100, X2 = 100, Y2 = 0, X3 = 70.710678, Y3 = 70.710678 } }, 0);
            p3.Evaluate();
            Check(p3.Rows[0].Kind == AlignmentKind.Fixed3P && Math.Abs(p3.Rows[0].Radius - 100) < 1e-4, "fija 3P a derechas R 100 (" + p3.Rows[0].Radius + ")");
        }

        static void TestEditorFromAxis058()
        {
            // vértice recta–clotoide–curva–clotoide–recta (056) → fijas, y el mismo eje
            var l1 = TraceRef.Line(420000, 0, 420100, 0, 420050, 0);
            var l2 = TraceRef.Line(420100, 0, 420170.710678, 70.710678, 420135, 35);
            var s = TraceClothoids.CurveClothoidLines(l1, l2, 50, 40, 30);
            var chain = s.ChainElements(0);
            var axis = new PlanAxis();
            foreach (var e in chain) axis.Elements.Add(e.ToAxisElement());
            string msg;
            var ed = AlignmentEditor.FromAxis(axis, out msg);
            Check(ed != null && ed.Rows.Count == 3 && ed.Rows[1].A1 == 40 && ed.Rows[1].A2 == 30 && Math.Abs(ed.Rows[1].Radius + 50) < 1e-9, "eje sin alineaciones → 3 fijas (" + msg + ")");
            var sol = ed.Evaluate();
            Check(sol.FailedIndex < 0 && sol.Axis.Elements.Count == 5, "recalculado: 5 elementos (" + sol.Message + ")");
            for (int i = 0; i < 5; i++)
            {
                double x1, y1, x2, y2; axis.Elements[i].EndPoint(out x1, out y1); sol.Axis.Elements[i].EndPoint(out x2, out y2);
                Pt056(x2, y2, x1, y1, "mismo eje, final del elemento " + i, 1e-4);
            }
            // invertir el eje entero (todas fijas): orden al revés e invertir cada una → el mismo trazado al revés
            var rev = new AlignmentEditor(ed.Rows.AsEnumerable().Reverse().Select(a => a.Clone()), 0);
            for (int i = 0; i < rev.Rows.Count; i++) rev.Invert(i);
            var sr = rev.Evaluate();
            Check(sr.FailedIndex < 0, "eje invertido calculado (" + sr.Message + ")");
            double ex, ey; sol.Axis.EndPoint(out ex, out ey);
            Pt056(sr.Axis.Elements[0].X, sr.Axis.Elements[0].Y, ex, ey, "el invertido empieza donde acababa", 1e-4);
            Near056(sr.Axis.Length, sol.Axis.Length, 1e-4, "misma longitud");
            // una clotoide entre dos radios no se puede pasar a fijas
            var ov = new PlanAxis();
            var c1 = TraceElement.NewArc(0, 0, 0, 100, 30); double ox, oy; c1.EndPoint(out ox, out oy);
            ov.Elements.Add(c1.ToAxisElement()); ov.Elements.Add(TraceElement.NewClothoid(ox, oy, c1.EndAzimuth, 100, 50, 70).ToAxisElement());
            Check(AlignmentEditor.FromAxis(ov, out msg) == null && msg.Contains("clotoide"), "ovoide: no se abre (" + msg + ")");
        }

        static void TestLibrary058()
        {
            // «Vertice» (grupo 1EEF-1F2A de §73-74) y «Ovoide» (1D7C-1D7D-1DE5)
            var vert = new List<TraceElement> { TraceElement.NewLine(420000, 4169000, 100, 62.328728) };
            double x, y; vert[0].EndPoint(out x, out y);
            vert.Add(TraceElement.NewClothoid(x, y, 100, 0, -60, 40)); vert[1].EndPoint(out x, out y);
            vert.Add(TraceElement.NewArc(x, y, vert[1].EndAzimuth, -60, 175.162226));
            var ov = new List<TraceElement> { TraceElement.NewArc(420100, 4172800, 100, 100, 132.583351) };
            ov[0].EndPoint(out x, out y);
            ov.Add(TraceElement.NewClothoid(x, y, ov[0].EndAzimuth, 100, 50, 70.137479)); ov[1].EndPoint(out x, out y);
            ov.Add(TraceElement.NewArc(x, y, ov[1].EndAzimuth, 50, 53.893534));
            var lib = new TraceLibrary();
            lib.AddCategory("Prueba");
            lib.AddItem("Prueba", "Vertice", vert);
            lib.AddItem("Prueba", "Ovoide", ov);
            Check(lib.ToText() == LibAlinRef, "el mismo libAlin.ini que el programa de referencia:\n" + lib.ToText());
            var one = new TraceLibrary(); one.AddCategory("Prueba");
            Check(one.ToText() == "[Prueba]\r\n\r\n", "categoría vacía: 12 bytes como el programa de referencia");
            // leerlo y dibujar «Vertice» en 420000 / 4168500, Az 100, PK 50 (§74.2)
            var read = TraceLibrary.Parse(LibAlinRef);
            Check(read.Categories.Count == 1 && read.Categories[0].Items.Count == 2 && read.Categories[0].Items[1].Name == "Vertice", "leído");
            Check(read.ToText() == LibAlinRef, "ida y vuelta de libAlin.ini");
            var it = read.Categories[0].Items[1];
            Check(it.Pieces[2].Kind == TraceKind.Arc && Math.Abs(it.Pieces[2].Radius + 60) < 1e-9 && Math.Abs(read.Categories[0].Items[0].Pieces[0].Radius - 100) < 1e-9, "signos: curva + a izquierdas en el fichero");
            var g = TraceLibrary.Draw(it.Pieces, 420000, 4168500, 100, 50);
            Check(g.Count == 3, "3 elementos");
            End056(g[0], 420062.3287, 4168500, "recta dibujada");
            End056(g[1], 420088.864, 4168501.9684, "clotoide dibujada");
            Center057(g[2], 420075.6401, 4168560.493, "centro de la curva dibujada");
            Near056(g[0].Pk, 50, 1e-9, "PK 50"); Near056(g[1].Pk, 112.328728, 1e-6, "PK 112,329"); Near056(g[2].Pk, 138.995394, 1e-5, "PK 138,995");
            Continuous056(g, "dibujado continuo");
            // cadena hasta el primer corte
            var broken = vert.Select(e => e.Clone()).ToList();
            double bx, by; broken[2].EndPoint(out bx, out by);
            broken.Add(TraceElement.NewLine(bx, by, 50, 50)); // azimut no tangente
            List<TraceJoint> joints;
            var pieces = TraceLibrary.PiecesOf(broken, out joints);
            Check(pieces.Count == 3 && joints.Count == 1, "cadena hasta el primer corte: 3 piezas y 1 aviso");
            // validaciones [MSG 21]
            Throws056(() => lib.AddCategory("Prueba"), "categoría repetida", "Ya existe una categoria con ese nombre");
            Throws056(() => lib.AddCategory("a[b"), "corchete", "No estan permitidos los caracteres '[', ']', y '*'");
            Throws056(() => lib.AddItem("Prueba", "vertice", vert), "elemento repetido", "Ya existe un elemento con ese nombre");
            Throws056(() => lib.AddItem("Prueba", "Nada", new List<TraceElement>()), "sin elementos", "Seleccione antes al menos un elemento de trazado");
            var many = Enumerable.Range(0, TraceLibrary.MaxPieces + 1).Select(i => TraceElement.NewLine(i, 0, 100, 1)).ToList();
            Throws056(() => lib.AddItem("Prueba", "Muchos", many), "demasiados", "Demasiados elementos");
            lib.RemoveItem("Prueba", "Ovoide");
            Check(lib.Categories[0].Items.Count == 1, "borrar un elemento");
            lib.RemoveCategory("Prueba");
            Check(lib.Categories.Count == 0, "borrar una categoría");
        }

        static void TestSpeed058()
        {
            // 100 fijas rectas en zigzag (cada una corta a la siguiente): recalcular ≤ 300 ms
            var al = new List<AxisAlignment>();
            for (int i = 0; i < 100; i++)
            {
                double x = i * 100, y = (i % 2) * 30;
                al.Add(new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = x, Y1 = y, X2 = x + 100, Y2 = 30 - y, Radius = 0 });
            }
            var ed = new AlignmentEditor(al, 0);
            var sw = Stopwatch.StartNew();
            var sol = ed.Evaluate();
            ed.Rows[50].Y1 += 1; var sol2 = ed.Evaluate();
            sw.Stop();
            Check(sol.FailedIndex < 0 && sol2.FailedIndex < 0 && sol.Axis.Elements.Count == 100, "100 alineaciones calculadas (" + sol.Message + ")");
            Check(sw.ElapsedMilliseconds <= 300, "rendimiento: " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
