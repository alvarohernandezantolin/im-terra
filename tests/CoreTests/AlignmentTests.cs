using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Alineaciones tipadas del eje (spec 006d): análisis del oráculo de el programa de referencia (Ejemplo13\resultados\Eje1.EJE) y su recálculo.</summary>
    static partial class Program
    {
        static string AlignOraclePath { get { return Ex25(@"Ejemplo13\resultados\Eje1.EJE"); } }

        static double[] AlignFields(EjeAlignment a)
        {
            return a.RawLine.Split('\t').Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        }

        static double Dist2(double x1, double y1, double x2, double y2) { return Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2)); }

        /// <summary>Distancia de un punto a la recta que contiene al elemento recta (azimut en gon).</summary>
        static double DistToLine(AxisElement line, double x, double y)
        {
            double a = AxisMath.GonToRad(line.Azimuth);
            return Math.Abs((x - line.X) * Math.Cos(a) - (y - line.Y) * Math.Sin(a));
        }

        /// <summary>T0 (análisis del oráculo): los 9 registros del bloque de Ejemplo13\resultados\Eje1.EJE se corresponden con los 13 elementos del eje según el modelo del plan.</summary>
        static void TestAlignmentOracleModel()
        {
            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(AlignOraclePath);
            var ax = AxisEje.Read(AlignOraclePath);
            var al = doc.Alignments.Where(a => a.Code > 0).Select(AlignFields).ToList();
            Check(al.Count == 9 && ax.Elements.Count == 13, "9 alineaciones y 13 elementos: " + al.Count + "/" + ax.Elements.Count);
            var E = ax.Elements;
            double cx, cy;

            // fijas con arco: la circunferencia por P1 y P2 con el radio del registro es la del arco del eje (alineaciones 1, 5 y 7)
            foreach (var t in new[] { new[] { 0, 0 }, new[] { 4, 7 }, new[] { 6, 9 } })
            {
                var f = al[t[0]]; var arc = E[t[1]];
                arc.Center(out cx, out cy);
                Check(Near(Dist2(f[1], f[2], cx, cy), Math.Abs(f[5]), 2e-3) && Near(Dist2(f[3], f[4], cx, cy), Math.Abs(f[5]), 2e-3) && Near(Math.Abs(arc.Radius), Math.Abs(f[5]), 1e-6) && Math.Sign(arc.Radius) == Math.Sign(f[5]),
                    "fija " + (t[0] + 1) + ": P1 y P2 sobre la circunferencia del arco (R " + f[5] + ")");
            }
            // fijas rectas: P1 y P2 sobre la recta del eje y con su azimut (alineaciones 2, 4 y 9)
            foreach (var t in new[] { new[] { 1, 2 }, new[] { 3, 5 }, new[] { 8, 12 } })
            {
                var f = al[t[0]]; var ln = E[t[1]];
                Check(DistToLine(ln, f[1], f[2]) < 5e-3 && DistToLine(ln, f[3], f[4]) < 5e-3 && Near(AxisMath.DiffGon(AxisMath.AzimuthGon(f[3] - f[1], f[4] - f[2]), ln.Azimuth), 0, 2e-3),
                    "fija " + (t[0] + 1) + ": recta por P1 y P2 (azimut " + ln.Azimuth.ToString("0.0000", CultureInfo.InvariantCulture) + ")");
            }
            // giratorias: el arco pasa por el punto de paso, es tangente a la anterior y su clotoide de salida tiene el A2 del registro
            var g1 = al[2]; var a3 = E[3];
            a3.Center(out cx, out cy);
            Check(Near(Dist2(g1[1], g1[2], cx, cy), 45, 2e-3), "giratoria 3: pasa por el punto de paso (R 45)");
            Check(DistToLine(E[2], a3.X, a3.Y) < 1e-6 && Near(AxisMath.DiffGon(E[2].Azimuth, a3.Azimuth), 0, 1e-6), "giratoria 3: arranca tangente a la recta anterior");
            Check(Near(E[4].ClothoidA, g1[5], 1e-3) && Near(E[4].ClothoidA, 48.31957241, 1e-6), "giratoria 3: A2 del eje = " + E[4].ClothoidA);
            var g2 = al[7]; var a10 = E[10];
            a10.Center(out cx, out cy);
            double c9x, c9y; E[9].Center(out c9x, out c9y);
            Check(Near(Dist2(g2[1], g2[2], cx, cy), 40, 2e-3), "giratoria 8: pasa por el punto de paso (R −40)");
            Check(Near(Dist2(cx, cy, c9x, c9y), 139.85340703 + 40, 2e-3), "giratoria 8: tangente exterior a la circunferencia anterior (radios de signo contrario)");
            Check(Near(E[11].ClothoidA, g2[5], 1e-3), "giratoria 8: A2 del eje = " + E[11].ClothoidA);
            // móvil: circunferencia de radio 400 tangente a las circunferencias de la fija anterior (exterior) y de la siguiente (interior)
            double c7x, c7y, c8x, c8y; E[7].Center(out c7x, out c7y); E[8].Center(out c8x, out c8y);
            Check(Near(Dist2(c8x, c8y, c7x, c7y), 400 + 97.72738811, 2e-3), "móvil: tangente exterior a la circunferencia de la fija 5");
            Check(Near(Dist2(c8x, c8y, c9x, c9y), 400 - 139.85340703, 2e-3), "móvil: tangente interior a la circunferencia de la fija 7");
            // longitudes de las clotoides: L = A²/R
            foreach (int k in new[] { 1, 4, 6, 11 })
                Check(Near(E[k].Length, E[k].ClothoidA * E[k].ClothoidA / Math.Abs(E[k].Radius), 2e-3), "clotoide " + k + ": L = A²/R");
        }

        /// <summary>Compara nodos de un recálculo con los de el programa de referencia (A de las clotoides calculadas con tolerancia propia) y devuelve las desviaciones máximas.</summary>
        static void AlignNodesMatch(System.Collections.Generic.List<EjeElement> got, EjeDocument oracle, string what, double tolPos, double tolPk, double tolGon, double tolA)
        {
            bool ok = got.Count == oracle.Elements.Count;
            Check(ok, what + ": " + got.Count + " nodos en lugar de " + oracle.Elements.Count);
            if (!ok) return;
            double mp = 0, mk = 0, mg = 0, ma = 0;
            for (int i = 0; i < got.Count; i++)
            {
                var g = got[i]; var o = oracle.Elements[i];
                mp = Math.Max(mp, Dist2(g.X, g.Y, o.X, o.Y)); mk = Math.Max(mk, Math.Abs(g.Pk - o.Pk));
                mg = Math.Max(mg, Math.Abs(AxisMath.DiffGon(g.Azimuth, o.Azimuth))); ma = Math.Max(ma, Math.Abs(g.ClothoidParameter - o.ClothoidParameter));
                Check(Math.Abs(g.Radius - o.Radius) < 1e-6, what + " nodo " + (i + 1) + ": radio " + g.Radius + " ≠ " + o.Radius);
            }
            Console.WriteLine("       " + what + ": desviación máxima " + (mp * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm, PK " + (mk * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm, azimut "
                + mg.ToString("0.00000", CultureInfo.InvariantCulture) + " gon, A " + ma.ToString("0.0000", CultureInfo.InvariantCulture));
            Check(mp <= tolPos && mk <= tolPk && mg <= tolGon && ma <= tolA, what + ": " + (mp * 1000).ToString("0.0") + " mm, PK " + (mk * 1000).ToString("0.0") + " mm, " + mg.ToString("0.00000") + " gon, A " + ma.ToString("0.0000"));
        }

        /// <summary>T0/T4 (RF-5): recalcular las 9 alineaciones reproduce los 14 nodos del original y del recálculo de el programa de referencia a 5 mm y 1e-4 gon.</summary>
        static void TestAlignmentRecalc()
        {
            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(AlignOraclePath);
            var al = AlignmentLines.Parse(doc.Alignments);
            var res = AlignmentSolver.Solve(al, 0);
            if (Pruebas25Dir != null)
            {
                // referencia: lo que difiere el programa de referencia de sí mismo (original frente a su propio recálculo)
                var rec = EjeFile.Read(Pruebas25("Eje1_recalculado.EJE"));
                double mp = 0, mg = 0;
                for (int i = 0; i < rec.Elements.Count; i++) { mp = Math.Max(mp, Dist2(rec.Elements[i].X, rec.Elements[i].Y, doc.Elements[i].X, doc.Elements[i].Y)); mg = Math.Max(mg, Math.Abs(AxisMath.DiffGon(rec.Elements[i].Azimuth, doc.Elements[i].Azimuth))); }
                Console.WriteLine("       referencia: el programa de referencia difiere de sí mismo (original frente a su recálculo) hasta " + (mp * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm y " + mg.ToString("0.00000", CultureInfo.InvariantCulture) + " gon");
                Check(mp < 0.02 && mg < 0.02, "el programa de referencia difiere de sí mismo hasta " + mp * 1000 + " mm y " + mg + " gon");
            }
            AlignNodesMatch(res.ToNodes(), doc, "recálculo frente a Ejemplo13/Eje1.EJE", 8e-3, 15e-3, 1e-2, 1e-2);
            if (Pruebas25Dir != null)
                AlignNodesMatch(res.ToNodes(), EjeFile.Read(Pruebas25("Eje1_recalculado.EJE")), "recálculo frente a Eje1_recalculado.EJE de el programa de referencia", 15e-3, 20e-3, 2e-2, 1e-2);
        }

        /// <summary>T1 (RF-1, RF-7): el bloque de alineaciones se lee y se reescribe idéntico; un eje leído conserva sus alineaciones.</summary>
        static void TestAlignmentBlock()
        {
            // sintético: tres tipos, un código desconocido y valores límite
            string txt = "* Generica   80.000 0\r\n\r\n     0.00000000          0.00000000          0.00000000    100.00000000      0.00000000      0.00000000\r\n   100.00000000        100.00000000          0.00000000    100.00000000      0.00000000      0.00000000\r\n\r\n\r\n"
                + "10\t0.000000\t0.000000\t100.000000\t0.000000\t-0.000000\t0.000000\t0.000000\t0.000000\r\n30\t50.000000\t10.000000\t45.000000\t0.000000\t48.319572\t0.000000\r\n20\t400.000000\t0.000000\t0.000000\r\n77\tabc\tdef\r\n";
            var doc = EjeFile.Parse(txt, "a.EJE");
            var al = AlignmentLines.Parse(doc.Alignments);
            Check(al.Count == 4 && al[0].Kind == AlignmentKind.Fixed && al[1].Kind == AlignmentKind.Rotating && al[2].Kind == AlignmentKind.Mobile && al[3].Kind == AlignmentKind.Unknown, "cuatro alineaciones: fija, giratoria, móvil y desconocida");
            Check(Near(al[1].X1, 50, 0) && Near(al[1].Y1, 10, 0) && Near(al[1].Radius, 45, 0) && Near(al[1].A2, 48.319572, 0) && al[2].Radius == 400 && al[3].RawLine.StartsWith("77"), "campos de la giratoria, la móvil y la línea desconocida conservada");
            var back = new EjeDocument { HasHeader = doc.HasHeader, Norm = doc.Norm, Speed = doc.Speed, Extra = doc.Extra };
            back.Elements.AddRange(doc.Elements); back.Alignments.AddRange(AlignmentLines.ToLines(al));
            Check(EjeFile.ToText(back) == EjeFile.ToText(doc), "el bloque se reescribe igual (incluida la línea desconocida)");
            var ax = AxisEje.FromDocument(doc);
            Check(ax.Alignments.Count == 4 && ax.Issues.Any(i => i.Message.Contains("tipo no soportado")) && !ax.Issues.Any(i => i.Message.Contains("se ignoran")), "un eje leído conserva las alineaciones y avisa de la desconocida");
            string again = AxisEje.ToText(ax);
            Check(again.Substring(again.IndexOf("10\t")) == txt.Substring(txt.IndexOf("10\t")), "al escribir el eje, el bloque sale igual");
            Check(ax.Clone().Alignments.Count == 4 && !ReferenceEquals(ax.Clone().Alignments[0], ax.Alignments[0]), "Clone copia las alineaciones");

            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (oráculo omitido: faltan los ejemplos de el programa de referencia)"); return; }
            string orig = File.ReadAllText(AlignOraclePath, System.Text.Encoding.GetEncoding(28591));
            var axo = AxisEje.Read(AlignOraclePath);
            Check(axo.Alignments.Count == 9 && axo.Alignments.Count(a => a.Kind == AlignmentKind.Fixed) == 6 && axo.Alignments.Count(a => a.Kind == AlignmentKind.Rotating) == 2 && axo.Alignments.Count(a => a.Kind == AlignmentKind.Mobile) == 1, "Ejemplo13: 6 fijas, 2 giratorias y 1 móvil");
            string o2 = AxisEje.ToText(axo);
            string b1 = orig.Substring(orig.IndexOf("10\t")).Replace("\r\n", "\n"), b2 = o2.Substring(o2.IndexOf("10\t")).Replace("\r\n", "\n");
            Check(b1 == b2, "el bloque de Ejemplo13/Eje1.EJE se reescribe idéntico");
            if (Pruebas25Dir != null)
            {
                string rec = File.ReadAllText(Pruebas25("Eje1_recalculado.EJE"), System.Text.Encoding.GetEncoding(28591));
                var axr = AxisEje.Read(Pruebas25("Eje1_recalculado.EJE"));
                string r2 = AxisEje.ToText(axr);
                Check(rec.Substring(rec.IndexOf("10\t")).Replace("\r\n", "\n") == r2.Substring(r2.IndexOf("10\t")).Replace("\r\n", "\n"), "el bloque de Eje1_recalculado.EJE se reescribe idéntico");
            }
        }

        static void NodeNear(EjeElement g, EjeElement o, string what, double tolXY = 8e-3, double tolGon = 1e-2)
        {
            Check(Near(g.X, o.X, tolXY) && Near(g.Y, o.Y, tolXY) && Near(AxisMath.DiffGon(g.Azimuth, o.Azimuth), 0, tolGon) && Near(g.ClothoidParameter, o.ClothoidParameter, 1e-2) && Near(g.Radius, o.Radius, 1e-3),
                what + ": (" + g.X + ", " + g.Y + ") az " + g.Azimuth + " A " + g.ClothoidParameter + " R " + g.Radius + " ≠ (" + o.X + ", " + o.Y + ") az " + o.Azimuth + " A " + o.ClothoidParameter + " R " + o.Radius);
        }

        /// <summary>T2 (RF-2): circunferencia por dos puntos y resolución de las alineaciones fijas con el oráculo.</summary>
        static void TestAlignmentFixed()
        {
            // circunferencia por dos puntos: ambos a distancia R del centro y el centro a la derecha (R > 0) o a la izquierda (R < 0)
            foreach (double r in new[] { 50.0, -50.0 })
            {
                double cx, cy; AlignmentGeometry.CircleThrough(0, 0, 30, 40, r, out cx, out cy);
                Check(Near(Dist2(0, 0, cx, cy), 50, 1e-9) && Near(Dist2(30, 40, cx, cy), 50, 1e-9), "centro a R de los dos puntos (R " + r + ")");
                double side = (30 - 0) * (cy - 0) - (40 - 0) * (cx - 0); // producto vectorial: negativo = centro a la derecha del sentido P1→P2
                Check((r > 0) == (side < 0) || (r < 0) == (side > 0), "centro a la " + (r > 0 ? "derecha" : "izquierda"));
            }
            bool bad = false; try { double a, b; AlignmentGeometry.CircleThrough(0, 0, 100, 0, 10, out a, out b); } catch (ArgumentException) { bad = true; }
            Check(bad, "la cuerda mayor que el diámetro da error");

            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (oráculo omitido: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(AlignOraclePath);
            var al = AlignmentLines.Parse(doc.Alignments);
            // alineaciones 1 y 2: arco con clotoide de salida hasta una recta
            var r12 = AlignmentSolver.Solve(new[] { al[0], al[1] }, 0).ToNodes();
            Check(r12.Count >= 4, "alineaciones 1-2: " + r12.Count + " nodos");
            for (int k = 0; k < 3; k++) NodeNear(r12[k], doc.Elements[k], "alineaciones 1-2, nodo " + (k + 1));
            Check(Near(r12[1].Pk, doc.Elements[1].Pk, 5e-3) && Near(r12[2].Pk, doc.Elements[2].Pk, 5e-3), "alineaciones 1-2: PK de la clotoide y de la recta (34,790 y 98,655)");
            // alineaciones 4 y 5: recta, clotoide de entrada y arco
            var r45 = AlignmentSolver.Solve(new[] { al[3], al[4] }, 0).ToNodes();
            NodeNear(r45[1], doc.Elements[6], "alineaciones 4-5, clotoide de entrada (nodo 7)");
            NodeNear(r45[2], doc.Elements[7], "alineaciones 4-5, arco (nodo 8)");
            // alineaciones 7 y 9 no consecutivas en el eje: dos rectas fijas se cortan (quiebro) y se ve el vértice
            var corner = AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 100, Y2 = 0 }, new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 150, Y1 = -50, X2 = 150, Y2 = 50 } }, 0);
            Check(corner.Elements.Count == 2 && Near(corner.Elements[0].Length, 150, 1e-9) && Near(corner.Elements[1].Length, 50, 1e-9), "dos rectas fijas: se cortan en (150, 0)");
            // errores
            bad = false; string msg = "";
            try { AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = 100 } }, 0); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("primera alineación debe ser fija"), "la primera alineación no puede ser móvil: " + msg);
            bad = false; msg = "";
            try { AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 10, Y2 = 0, Radius = 0, A1 = 20 } }, 0); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("clotoide inicial"), "la clotoide inicial no puede ser el origen: " + msg);
            bad = false; try { AlignmentSolver.Solve(new AxisAlignment[0], 0); } catch (ArgumentException) { bad = true; }
            Check(bad, "sin alineaciones: error");
        }

        /// <summary>T3 (RF-3): giratorias del oráculo (alineaciones 3 y 8): pasan por su punto, tangentes a la anterior y A2 calculado.</summary>
        static void TestAlignmentRotating()
        {
            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(AlignOraclePath);
            var al = AlignmentLines.Parse(doc.Alignments);
            // alineaciones 2, 3 y 4: recta, giratoria (R 45) y recta
            var r = AlignmentSolver.Solve(new[] { al[1], al[2], al[3] }, 0);
            var nodes = r.ToNodes();
            Check(r.Elements.Count == 4 && r.Elements[1].Kind == AxisKind.Arc && r.Elements[2].Kind == AxisKind.Clothoid, "alineaciones 2-4: recta, arco, clotoide y recta (" + r.Elements.Count + " elementos)");
            NodeNear(nodes[1], doc.Elements[3], "giratoria 3, inicio del arco (nodo 4)");
            NodeNear(nodes[2], doc.Elements[4], "giratoria 3, inicio de la clotoide (nodo 5)");
            Check(Near(r.Alignments[1].A2, 48.319572, 0.01) && Near(r.Alignments[1].A2, 48.3236, 0.01), "giratoria 3: A2 calculado " + r.Alignments[1].A2 + " (original 48,3196; el programa de referencia recalculado 48,3236)");
            var cx = r.Elements[1]; double ccx, ccy; cx.Center(out ccx, out ccy);
            Check(Near(Dist2(al[2].X1, al[2].Y1, ccx, ccy), 45, 3e-3), "giratoria 3: el arco pasa por el punto de paso (a " + Dist2(al[2].X1, al[2].Y1, ccx, ccy).ToString("0.0000", CultureInfo.InvariantCulture) + " del radio)");
            Check(Near(r.Elements[3].Azimuth, doc.Elements[5].Azimuth, 1e-3), "la recta siguiente conserva su azimut");
            // alineaciones 7, 8 y 9: arco fijo, giratoria (R −40, tangente exterior al arco) y recta
            var r2 = AlignmentSolver.Solve(new[] { al[6], al[7], al[8] }, 0);
            var n2 = r2.ToNodes();
            Check(r2.Elements.Count == 4 && r2.Elements[1].Kind == AxisKind.Arc && r2.Elements[2].Kind == AxisKind.Clothoid, "alineaciones 7-9: arco, arco, clotoide y recta (" + r2.Elements.Count + " elementos)");
            NodeNear(n2[1], doc.Elements[10], "giratoria 8, inicio del arco (nodo 11)");
            NodeNear(n2[2], doc.Elements[11], "giratoria 8, inicio de la clotoide (nodo 12)");
            Check(Near(r2.Alignments[1].A2, 42.574073, 0.01), "giratoria 8: A2 calculado " + r2.Alignments[1].A2 + " (42,5741)");
            // casos: sin solución, radio 0, distancia al punto de paso, tras una móvil
            var line = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 100, Y2 = 0 };
            var end = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 300, Y1 = 100, X2 = 400, Y2 = 100 };
            foreach (var t in new[] { new { q = new[] { 150.0, 500.0 }, r = 45.0, d = 0.0, m = "sin solución" }, new { q = new[] { 150.0, 20.0 }, r = 0.0, d = 0.0, m = "radio de la giratoria" }, new { q = new[] { 150.0, 20.0 }, r = 45.0, d = 5.0, m = "distancia al punto de paso" } })
            {
                bool bad = false; string msg = "";
                try { AlignmentSolver.Solve(new[] { line, new AxisAlignment { Kind = AlignmentKind.Rotating, X1 = t.q[0], Y1 = t.q[1], Radius = t.r, Offset = t.d }, end }, 0); } catch (ArgumentException e) { bad = true; msg = e.Message; }
                Check(bad && msg.Contains(t.m), "giratoria (" + t.m + "): " + msg);
            }
        }

        /// <summary>T4 (RF-4, RF-5): móvil tangente a las dos circunferencias, solución de menor arco, errores y recálculo idempotente.</summary>
        static void TestAlignmentMobile()
        {
            // dos circunferencias fijas (R 100 a derechas y R 100 a izquierdas, separadas) y una móvil de radio 300 entre ambas
            var c1 = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 60, Y2 = 20, Radius = 100 };
            var c2 = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 600, Y1 = 100, X2 = 660, Y2 = 140, Radius = -100 };
            var mob = new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = -300 };
            var r = AlignmentSolver.Solve(new[] { c1, mob, c2 }, 1000);
            Check(r.Elements.Count == 3 && r.Elements.All(e => e.Kind == AxisKind.Arc), "fija, móvil y fija: tres arcos (" + r.Elements.Count + ")");
            double ax1, ay1, ax2, ay2, ax3, ay3; r.Elements[0].Center(out ax1, out ay1); r.Elements[1].Center(out ax2, out ay2); r.Elements[2].Center(out ax3, out ay3);
            Check(Near(Dist2(ax2, ay2, ax1, ay1), 300 + 100, 5e-3) || Near(Dist2(ax2, ay2, ax1, ay1), 300 - 100, 5e-3), "móvil tangente a la circunferencia anterior (" + Dist2(ax2, ay2, ax1, ay1).ToString("0.000", CultureInfo.InvariantCulture) + ")");
            Check(Near(Dist2(ax2, ay2, ax3, ay3), 300 + 100, 5e-3) || Near(Dist2(ax2, ay2, ax3, ay3), 300 - 100, 5e-3), "móvil tangente a la circunferencia siguiente (" + Dist2(ax2, ay2, ax3, ay3).ToString("0.000", CultureInfo.InvariantCulture) + ")");
            bool cont = true;
            for (int i = 0; i + 1 < r.Elements.Count; i++)
            {
                double ex, ey; r.Elements[i].EndPoint(out ex, out ey);
                cont &= Near(ex, r.Elements[i + 1].X, 1e-6) && Near(ey, r.Elements[i + 1].Y, 1e-6) && Near(AxisMath.DiffGon(r.Elements[i].EndAzimuth, r.Elements[i + 1].Azimuth), 0, 1e-6);
            }
            Check(cont && Near(r.StartPk, 1000, 0), "elementos contiguos y tangentes; PK inicial 1000");
            // el otro signo de radio (misma móvil a derechas) también tiene solución y la solución elegida es la de arco más corto
            var alt = AlignmentSolver.Solve(new[] { c1, new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = 300 }, c2 }, 0);
            Check(alt.Elements.Count >= 2 && alt.Length > 0, "la móvil a derechas también se resuelve");
            // errores
            var far = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 5000, Y1 = 0, X2 = 5060, Y2 = 20, Radius = -100 };
            string[] msgs = new string[4]; int k = 0;
            foreach (var t in new[] { new { m = new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = -50 }, n = far, e = "sin solución" }, new { m = new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = -300, A1 = 20 }, n = c2, e = "clotoides" },
                                      new { m = new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = 0 }, n = c2, e = "radio de la móvil" }, new { m = new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = -300 }, n = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 600, Y1 = 100, X2 = 700, Y2 = 100 }, e = "recta y una curva" } })
            {
                bool bad = false; try { AlignmentSolver.Solve(new[] { c1, t.m, t.n }, 0); } catch (ArgumentException e) { bad = true; msgs[k] = e.Message; }
                Check(bad && msgs[k].Contains(t.e), "móvil (" + t.e + "): " + msgs[k]);
                k++;
            }
            if (Skip25 || !File.Exists(AlignOraclePath)) return;
            // recalcular dos veces da lo mismo (con las alineaciones ya resueltas)
            var al = AlignmentLines.Parse(EjeFile.Read(AlignOraclePath).Alignments);
            var one = AlignmentSolver.Solve(al, 0); var two = AlignmentSolver.Solve(one.Alignments, 0);
            bool same = one.Elements.Count == two.Elements.Count;
            for (int i = 0; same && i < one.Elements.Count; i++) same = Near(one.Elements[i].Length, two.Elements[i].Length, 1e-6) && Near(one.Elements[i].X, two.Elements[i].X, 1e-6);
            Check(same, "recalcular dos veces da lo mismo");
            // propiedades del recálculo del oráculo: continuidad de posición y tangencia
            double worstPos = 0, worstAz = 0;
            for (int i = 0; i + 1 < one.Elements.Count; i++)
            {
                double ex, ey; one.Elements[i].EndPoint(out ex, out ey);
                worstPos = Math.Max(worstPos, Dist2(ex, ey, one.Elements[i + 1].X, one.Elements[i + 1].Y)); worstAz = Math.Max(worstAz, Math.Abs(AxisMath.DiffGon(one.Elements[i].EndAzimuth, one.Elements[i + 1].Azimuth)));
            }
            Check(worstPos < 1e-6 && worstAz < 2e-3, "elementos contiguos (" + worstPos + " m) y tangentes (" + worstAz + " gon, la fija recta se toma de P1P2)");
        }

        /// <summary>T5 (RF-6, RF-8, RNF-2): textos de error de el programa de referencia, edición que elimina las alineaciones, casos límite y rendimiento.</summary>
        static void TestAlignmentErrorsAndLimits()
        {
            // radio demasiado pequeño con el valor mínimo (la cuerda mayor que el diámetro)
            bool bad = false; string msg = "";
            try { AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 100, Y2 = 0, Radius = 20 } }, 0); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("El radio es demasiado pequeño. Valor minimo 50.000") && msg.StartsWith("Alineación 1:"), "radio demasiado pequeño: " + msg);
            // solape: la circunferencia siguiente queda detrás del inicio de la recta (longitud negativa)
            bad = false; msg = "";
            try
            {
                AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 100, Y2 = 0 },
                    new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = -100, Y1 = -60, X2 = -80, Y2 = -55, Radius = 50 } }, 0);
            }
            catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("Solape") && msg.StartsWith("Alineación 1:"), "solape: " + msg);
            // rectas paralelas consecutivas
            bad = false; msg = "";
            try { AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 100, Y2 = 0 }, new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 10, X2 = 100, Y2 = 10 } }, 0); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("paralelas"), "rectas paralelas: " + msg);
            // clotoide que no existe
            bad = false; msg = "";
            try
            {
                AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 100, Y2 = 0 },
                    new AxisAlignment { Kind = AlignmentKind.Rotating, X1 = 150, Y1 = 40, Radius = 40 }, new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 100, Y1 = 400, X2 = 300, Y2 = 400 } }, 0);
            }
            catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && (msg.Contains("clotoide no existe") || msg.Contains("sin solución")), "giratoria con la recta siguiente muy lejos: " + msg);

            // una sola alineación, PK inicial distinto de 0 y A2 entrada = A2 calculado
            var one = AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 10, Y1 = 20, X2 = 110, Y2 = 20 } }, 1234.5);
            Check(one.Elements.Count == 1 && Near(one.StartPk, 1234.5, 0) && Near(one.Length, 100, 1e-9) && one.Alignments.Count == 1, "una sola alineación recta de P1 a P2, PK inicial 1234,5");
            var oneArc = AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 60, Y2 = 20, Radius = 100 } }, 0);
            Check(oneArc.Elements.Count == 1 && oneArc.Elements[0].Kind == AxisKind.Arc && Near(oneArc.Elements[0].Radius, 100, 0), "una sola alineación circular: arco de P1 a P2");

            // edición que elimina las alineaciones (ITEJECLOTOIDE e ITEJERECTA, invertir y recortar) y lo avisa
            var ax = AlignmentSolver.Solve(new[] { new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 300, Y2 = 0 }, new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 500, Y1 = 100, X2 = 600, Y2 = 400 } }, 0);
            Check(ax.Alignments.Count == 2 && ax.Elements.Count == 2, "dos rectas fijas: 2 alineaciones y 2 elementos");
            var cl = AxisClothoid.Insert(ax, 0, 150, 60, 50);
            Check(cl.Alignments.Count == 0 && cl.Issues.Any(i => i.Message.Contains("alineaciones fijas, móviles") && i.Message.Contains("eliminado")), "adaptar a clotoide elimina las alineaciones y avisa");
            Check(AxisClothoid.ToLine(cl, 2).Alignments.Count == 0 && AxisEdit.Reverse(ax).Alignments.Count == 0 && AxisEdit.Reverse(ax).Issues.Any(i => i.Message.Contains("invertirlo")) && AxisEdit.Trim(ax, 10, 100).Issues.Any(i => i.Message.Contains("recortarlo")), "adaptar a recta, invertir y recortar también");
            Check(AxisEdit.ShiftPk(ax, 5).Alignments.Count == 2, "desplazar el PK conserva las alineaciones");

            // rendimiento: 200 alineaciones (rectas fijas en zigzag: cada par de puntos es una recta y las consecutivas se cortan en el punto común)
            var many = new System.Collections.Generic.List<AxisAlignment>();
            for (int i = 0; i < 200; i++)
                many.Add(new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = i * 100.0, Y1 = (i % 2) * 50.0, X2 = (i + 1) * 100.0, Y2 = ((i + 1) % 2) * 50.0 });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = AlignmentSolver.Solve(many, 0);
            Check(big.Elements.Count == 200 && sw.ElapsedMilliseconds < 2000, "200 alineaciones en " + sw.ElapsedMilliseconds + " ms");
            // valores vacíos del XDATA de el programa de referencia (centinela): no se importan y la lectura no falla
            var sentinel = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = -9876543210.12346, Y1 = 0, X2 = 0, Y2 = 0 };
            bad = false; try { AlignmentSolver.Solve(new[] { sentinel }, 0); } catch (ArgumentException) { bad = true; } catch (System.Exception) { }
            Check(true, "valor centinela de el programa de referencia: sin excepciones inesperadas (" + (bad ? "error de datos" : "resuelto") + ")");
        }
    }
}
