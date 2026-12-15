using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 059 (Alineaciones ▸ cálculo de los tipos restantes) con los oráculos de el programa de referencia (§75 de Funciones_probadas.md):
        // .EJE guardados por el editor de el programa de referencia en _pruebas\alineaciones_059\, recalculados aquí desde su bloque de alineaciones.

        static string Pr059(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "alineaciones_059", name); }

        static readonly string[] Oracles059 = {
            "Eje1.EJE", "t21_movil_especial.EJE", "t31_retrogiratoria.EJE", "t31_retrogiratoria_d5.EJE",
            "t40_acoplada_p1.EJE", "t40_acoplada_p1_LA100.EJE", "t40_acoplada_p1_L100_LA100.EJE",
            "t41_acoplada_p2_L100_LA100b.EJE", "t42_retroacoplada_p1_L100_LA50.EJE", "t43_retroacoplada_p2_L100_LA50.EJE",
            "t50_enlace_R200_L100.EJE" };

        /// <summary>
        /// Nodos que construye el tipo nuevo de cada oráculo (1…) y su tolerancia: el arco de apoyo y la acoplada o el enlace, a 2 mm; la retrogiratoria,
        /// a 1 cm como la giratoria de la 058. El resto del eje se compara a 3 cm y 0,011 gon: es lo que varía el propio el programa de referencia al recalcular una móvil
        /// (P-5; §75: t40_LA100 y t40_L100_LA100 son la misma geometría y el programa de referencia da 28 mm de diferencia; en t31 mueve 11 mm la tangencia de la móvil
        /// con la fija 7, que en el Eje1.EJE original IM-Terra clava a 0,0 mm).
        /// </summary>
        static readonly Dictionary<string, Tuple<int[], double>> Strict059 = new Dictionary<string, Tuple<int[], double>> {
            { "t31_retrogiratoria.EJE", Tuple.Create(new[] { 4, 5, 6 }, 0.010) },
            { "t31_retrogiratoria_d5.EJE", Tuple.Create(new[] { 4, 5, 6 }, 0.010) },
            { "t40_acoplada_p1.EJE", Tuple.Create(new[] { 8, 9 }, 0.002) },
            { "t40_acoplada_p1_LA100.EJE", Tuple.Create(new[] { 8, 9 }, 0.002) },
            { "t40_acoplada_p1_L100_LA100.EJE", Tuple.Create(new[] { 8, 9 }, 0.002) },
            { "t41_acoplada_p2_L100_LA100b.EJE", Tuple.Create(new[] { 8, 9, 10, 11 }, 0.002) },
            { "t42_retroacoplada_p1_L100_LA50.EJE", Tuple.Create(new[] { 10, 11, 12 }, 0.002) },
            { "t43_retroacoplada_p2_L100_LA50.EJE", Tuple.Create(new[] { 11, 12 }, 0.002) },
            { "t50_enlace_R200_L100.EJE", Tuple.Create(new[] { 8, 9, 10 }, 0.002) } };

        /// <summary>Diferencias máximas entre los nodos calculados y los del oráculo; null si no tienen el mismo número.</summary>
        static int WorstNode, WorstXyNode, WorstAzNode; static double WorstXy, WorstAz;

        static string CompareNodes(List<EjeElement> mine, List<EjeElement> refData, out double dxy, out double daz)
        {
            dxy = 0; daz = 0; WorstNode = 0; WorstXy = 0; WorstAz = 0; WorstXyNode = 0; WorstAzNode = 0;
            if (mine.Count != refData.Count) return "nodos: " + mine.Count + " frente a " + refData.Count + " de el programa de referencia";
            string bad = null;
            for (int i = 0; i < refData.Count; i++)
            {
                var a = mine[i]; var b = refData[i];
                double z = Math.Abs(AxisMath.DiffGon(a.Azimuth, b.Azimuth));
                double d = Math.Max(Math.Max(Math.Abs(a.Pk - b.Pk), Math.Abs(a.X - b.X)), Math.Abs(a.Y - b.Y));
                double dp = Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
                if (dp > WorstXy) { WorstXy = dp; WorstXyNode = i + 1; }
                if (z > WorstAz) { WorstAz = z; WorstAzNode = i + 1; }
                if (Environment.GetEnvironmentVariable("ITCP_DEBUG059") != null)
                    Console.WriteLine("         nodo {0}: PK {1:0.0000}/{2:0.0000} dX {3:0.0} dY {4:0.0} mm dAz {5:0.00000}", i + 1, a.Pk, b.Pk, (a.X - b.X) * 1000, (a.Y - b.Y) * 1000, AxisMath.DiffGon(a.Azimuth, b.Azimuth));
                if (d > dxy) WorstNode = i + 1;
                dxy = Math.Max(dxy, d); daz = Math.Max(daz, z);
                if (bad == null && (Math.Abs(a.Radius - b.Radius) > 1e-4 || Math.Abs(a.ClothoidParameter - b.ClothoidParameter) > 0.02))
                    bad = "nodo " + (i + 1) + ": R " + a.Radius.ToString("0.###", CultureInfo.InvariantCulture) + "/" + b.Radius.ToString("0.###", CultureInfo.InvariantCulture)
                        + " A " + a.ClothoidParameter.ToString("0.###", CultureInfo.InvariantCulture) + "/" + b.ClothoidParameter.ToString("0.###", CultureInfo.InvariantCulture);
            }
            return bad;
        }

        static void TestOracles059()
        {
            if (Pruebas25Dir == null || !File.Exists(Pr059(Oracles059[0]))) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\alineaciones_059)"); return; }
            var fails = new List<string>();
            foreach (var name in Oracles059)
            {
                var doc = EjeFile.Read(Pr059(name));
                var axis = AxisEje.FromDocument(doc);
                var sol = AlignmentSolver.TrySolve(axis.Alignments, axis.StartPk);
                if (!sol.Ok) { fails.Add(name + ": no se calcula (fila " + (sol.FailedIndex + 1) + ", " + sol.Message + ")"); continue; }
                var mine = AxisEje.ToDocument(sol.Axis).Elements;
                double dxy, daz;
                string bad = CompareNodes(mine, doc.Elements, out dxy, out daz);
                string res = name + ": nodos a " + (dxy * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm (nodo " + WorstNode + "; X/Y " + (WorstXy * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm en el " + WorstXyNode + ") y " + daz.ToString("0.00000", CultureInfo.InvariantCulture) + " gon (nodo " + WorstAzNode + ")";
                Console.WriteLine("       " + res + (bad == null ? "" : " — " + bad));
                if (bad != null || dxy > 0.030 || daz > 0.011) fails.Add(res + (bad == null ? "" : " — " + bad));
                Tuple<int[], double> st;
                if (bad == null && Strict059.TryGetValue(name, out st))
                    foreach (int k in st.Item1)
                    {
                        var a = mine[k - 1]; var b = doc.Elements[k - 1];
                        double d = Math.Max(Math.Max(Math.Abs(a.Pk - b.Pk), Math.Abs(a.X - b.X)), Math.Abs(a.Y - b.Y));
                        if (d > st.Item2) fails.Add(name + ": el nodo " + k + " del tipo nuevo está a " + (d * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm (≤ " + (st.Item2 * 1000) + ")");
                    }
            }
            Check(fails.Count == 0, "oráculos de §75:\n" + string.Join("\n", fails));
        }

        static void TestFixed3P059()
        {
            if (Pruebas25Dir == null || !File.Exists(Pr059("t11_fija3p.ALN"))) { Console.WriteLine("       (omitida: falta t11_fija3p.ALN)"); return; }
            string text = File.ReadAllText(Pr059("t11_fija3p.ALN"));
            var al = AlnFile.Parse(text);
            var f = al[7];
            Check(f.Kind == AlignmentKind.Fixed3P && f.X1 == 418939.386 && f.X2 == 419000.994 && f.X3 == 418976.08 && f.Y3 == 4167179.632,
                "Fija 3P: P1 inicial, P2 final y el punto de paso en los dos últimos campos");
            var c = AlignmentSolver.ThreePointsToFixed(f);
            Check(c.Kind == AlignmentKind.Fixed && Math.Abs(c.Radius - 139.866305) < 1e-3 && c.X1 == f.X1 && c.X2 == f.X2, "R deducido " + c.Radius.ToString("0.000000", CultureInfo.InvariantCulture) + " (el programa de referencia)");
            Check(AlnFile.ToText(al) == text, "ida y vuelta del .ALN con la Fija 3P");
            // en un eje: la fija 7 de Eje1 dada por tres puntos da el mismo eje y la alineación sale como Fija 3P con su punto de paso (D-4)
            var eje = Eje1Alignments();
            var f7 = eje[6]; var loc = AlignmentGeometry.FixedLocus(f7);
            double r1 = Math.Atan2(f7.X1 - loc.Px, f7.Y1 - loc.Py), r2 = Math.Atan2(f7.X2 - loc.Px, f7.Y2 - loc.Py);
            double rm = r1 + AlignmentGeometry.Wrap((r2 - r1) * loc.Side) / 2 * loc.Side;
            var p3 = f7.Clone(); p3.Kind = AlignmentKind.Fixed3P; p3.Radius = double.NaN; p3.X3 = loc.Px + loc.R * Math.Sin(rm); p3.Y3 = loc.Py + loc.R * Math.Cos(rm);
            var base1 = AlignmentSolver.TrySolve(eje, 0);
            eje[6] = p3;
            var s3 = AlignmentSolver.TrySolve(eje, 0);
            Check(s3.Ok && Math.Abs(s3.Axis.Length - base1.Axis.Length) < 1e-6, "Eje1 con la fija 7 por tres puntos: el mismo eje (" + s3.Message + (s3.Ok ? " L " + s3.Axis.Length + " frente a " + base1.Axis.Length + " R " + s3.Alignments[6].Radius : "") + ")");
            Check(s3.Alignments[6].Kind == AlignmentKind.Fixed3P && s3.Axis.Alignments[6].Kind == AlignmentKind.Fixed3P && Math.Abs(s3.Alignments[6].Radius - f7.Radius) < 1e-6
                && s3.Alignments[6].X3 == p3.X3, "la alineación calculada sigue siendo Fija 3P con su radio y su punto de paso");
            // en el editor sigue siendo Fija 3P (D-4)
            var ed = new AlignmentEditor(al, 0);
            ed.Evaluate();
            Check(ed.Rows[7].Kind == AlignmentKind.Fixed3P, "el editor la conserva como Fija 3P");
        }

        static List<AxisAlignment> Eje1Alignments()
        {
            var eje = Eje1Oracle();
            return eje.Alignments.Select(a => a.Clone()).ToList();
        }

        static AxisAlignment Coupled(AlignmentKind k, double r, double len, double coupled)
        {
            var a = AxisAlignment.New(k); a.Radius = r; a.A1 = 0; a.A2 = 0; a.Length = len; a.CoupledLength = coupled; return a;
        }

        static void ExpectFail(List<AxisAlignment> al, int index, string text, string what)
        {
            var sol = AlignmentSolver.TrySolve(al, 0);
            Check(!sol.Ok && sol.FailedIndex == index && sol.Message.Contains(text), what + ": fila " + (sol.FailedIndex + 1) + " «" + sol.Message + "»");
        }

        static void TestMessages059()
        {
            // acoplada tras la fija 5 y antes de una fija (sin la móvil)
            var al = Eje1Alignments(); al.RemoveAt(5); al.Insert(5, Coupled(AlignmentKind.CoupledP1, 200, 100, 20));
            ExpectFail(al, 5, "Acoplada sin solución (la siguiente deberia ser móvil)", "acoplada sin móvil");
            al = Eje1Alignments(); al.Insert(5, Coupled(AlignmentKind.CoupledP1, 200, 100, double.NaN));
            ExpectFail(al, 5, "No se ha introducido la longitud de la acoplada", "acoplada sin longitud");
            al = Eje1Alignments(); al.Insert(5, Coupled(AlignmentKind.CoupledP1, 200, 100, -10));
            ExpectFail(al, 5, "La longitud de la acoplada no puede ser negativa", "acoplada con longitud negativa");
            // retroacoplada antes de la fija 7 cuando la anterior no es móvil
            al = Eje1Alignments(); al.RemoveAt(5); al.Insert(5, Coupled(AlignmentKind.RetroCoupledP2, 200, 100, 50));
            ExpectFail(al, 5, "Retroacoplada sin solución (la anterior deberia ser móvil)", "retroacoplada sin móvil");
            var link = Coupled(AlignmentKind.Link, 200, double.NaN, double.NaN);
            al = Eje1Alignments(); al.Insert(5, link);
            ExpectFail(al, 5, "No se ha especificado la longitud del enlace.", "enlace sin longitud");
            // enlace sin móvil detrás
            al = Eje1Alignments(); al.RemoveAt(5); al.Insert(5, Coupled(AlignmentKind.Link, 200, 100, double.NaN));
            ExpectFail(al, 5, "Enlace sin solución", "enlace sin móvil");
            // las acopladas y el enlace se pueden fijar
            al = Eje1Alignments(); al.Insert(5, Coupled(AlignmentKind.Link, 200, 100, double.NaN));
            var ed = new AlignmentEditor(al, 0);
            string msg = "";
            Check(ed.Evaluate().Ok && ed.Fix(5, out msg) && ed.Rows[5].Kind == AlignmentKind.Fixed && ed.Evaluate().Ok, "Fijar el enlace: " + msg);
        }

        static void TestLongArcs059()
        {
            if (Pruebas25Dir == null || !File.Exists(Pr059("t21_movil_especial.EJE"))) { Console.WriteLine("       (omitida: falta t21_movil_especial.EJE)"); return; }
            var axis = AxisEje.Read(Pr059("t21_movil_especial.EJE"));
            var sol = AlignmentSolver.TrySolve(axis.Alignments, 0);
            Check(sol.Ok, "Móvil Especial calculada (" + sol.Message + ")");
            var nodes = sol.Axis.ToNodes();
            int arcs = sol.Axis.Elements.Count(e => e.Kind == AxisKind.Arc && e.Length / Math.Abs(e.Radius) > Math.PI);
            Check(arcs >= 1 && nodes.Count == sol.Axis.Elements.Count + 1 + arcs, "un arco de más de 200 gon da dos nodos (" + arcs + " arcos largos, " + nodes.Count + " nodos)");
            string text = AxisEje.ToText(sol.Axis);
            var back = AxisEje.FromDocument(EjeFile.Parse(text, "t21.EJE"));
            double x1, y1, x2, y2;
            sol.Axis.Elements.Last().EndPoint(out x1, out y1);
            back.Elements.Last().EndPoint(out x2, out y2);
            Check(Math.Abs(back.Length - sol.Axis.Length) < 1e-6 && Math.Abs(x1 - x2) < 1e-6 && Math.Abs(y1 - y2) < 1e-6, "ida y vuelta del .EJE con el arco partido: mismo eje");
        }

        static void TestSpeed059()
        {
            if (Pruebas25Dir == null || !File.Exists(Pr059("t50_enlace_R200_L100.EJE"))) { Console.WriteLine("       (omitida: faltan los oráculos)"); return; }
            var sets = Oracles059.Select(n => AxisEje.Read(Pr059(n)).Alignments).ToList();
            var sw = Stopwatch.StartNew();
            for (int k = 0; k < 10; k++) foreach (var s in sets) AlignmentSolver.TrySolve(s, 0);
            sw.Stop();
            double each = sw.Elapsed.TotalMilliseconds / (10 * sets.Count);
            Check(each <= 30, "cada eje de 10 alineaciones con los tipos nuevos en " + each.ToString("0.0", CultureInfo.InvariantCulture) + " ms (≤ 30)");
        }
    }
}
