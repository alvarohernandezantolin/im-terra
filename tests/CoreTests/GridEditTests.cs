using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de la edición de mallas (spec 022a).</summary>
    static partial class Program
    {
        static string G022(string file) { return Pruebas25(Path.Combine("mallas022a", file)); }

        static GridDem Rampa(int cols, int rows, double dx = 1, double a = 0.5, double b = 0.2)
        {
            var d = new float[cols * rows];
            // fila 0 = norte; la cota depende de la X y la Y del nodo
            var g = new GridDem(cols, rows, 1000 - dx / 2, 2000 + rows * dx - dx / 2, dx, dx, d);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) d[r * cols + c] = (float)(100 + a * (g.CellX(c) - 1000) + b * (g.CellY(r) - 2000));
            g.UpdateStats();
            return g;
        }

        /// <summary>Compara dos mallas: mismas dimensiones y origen, mismo patrón de sin dato y diferencia máxima.</summary>
        static void CheckGridsEqual(GridDem a, GridDem b, double tol, string what)
        {
            Check(a.Cols == b.Cols && a.Rows == b.Rows && Math.Abs(a.X0 - b.X0) < 1e-6 && Math.Abs(a.Y0 - b.Y0) < 1e-6 && Math.Abs(a.Dx - b.Dx) < 1e-9,
                what + ": dimensiones " + a.Cols + "×" + a.Rows + " frente a " + b.Cols + "×" + b.Rows);
            double max = 0; int pat = 0;
            for (int i = 0; i < a.Data.Length; i++)
            {
                bool na = float.IsNaN(a.Data[i]), nb = float.IsNaN(b.Data[i]);
                if (na != nb) { pat++; continue; }
                if (!na) max = Math.Max(max, Math.Abs(a.Data[i] - b.Data[i]));
            }
            Check(pat == 0 && max <= tol, what + ": patrón de sin dato distinto en " + pat + " nodos, dif. máx " + max.ToString("G4"));
        }

        static void TestGridOraclesPresent()
        {
            var missing = new List<string>();
            foreach (string f in new[] { "in_impulso.MDE", "in_impulso_c2.MDE", "in_variada.MDE", "in_picos.MDE", "in_huecos.MDE", "in_fusA.MDE", "in_fusB.MDE",
                "out_suav_r1_i1b.MDE", "out_suav_r2_i1.MDE", "out_suav_c2_r2_i1.MDE", "out_suav_var_r1_i1.MDE", "out_picos_r1_i1_t5.MDE", "out_picos_r2_i1_t5.MDE", "out_huecos.MDE", "out_fus_AB.MDE" })
                if (!File.Exists(G022(f))) missing.Add(f);
            Check(missing.Count == 0, "faltan oráculos de la spec 022a en _pruebas\\mallas022a: " + string.Join(", ", missing));
        }

        /// <summary>T1.1 y T1.2 (RF-4): suavizar.</summary>
        static void TestGridSmooth()
        {
            // impulso a mano: 11 × 11 a 100 con un nodo a 110; radio 1 → 3×3 de 1,1111
            var d = new float[121]; for (int i = 0; i < 121; i++) d[i] = 100; d[5 * 11 + 5] = 110;
            var g = new GridDem(11, 11, 0, 11, 1, 1, d);
            var s = GridSmooth.Apply(g, 1, 1, out var rep);
            Check(Math.Abs(s.Data[5 * 11 + 5] - 101.1111) < 1e-3 && Math.Abs(s.Data[4 * 11 + 4] - 101.1111) < 1e-3 && s.Data[3 * 11 + 3] == 100, "radio 1: ventana 3×3");
            Check(rep.Modified == 121, "informe: 121 vértices modificados por iteración (" + rep.Modified + ")");
            var s2 = GridSmooth.Apply(g, 2, 1, out _);
            Check(Math.Abs(s2.Data[5 * 11 + 5] - 100.4) < 1e-4 && Math.Abs(s2.Data[3 * 11 + 3] - 100.4) < 1e-4 && s2.Data[2 * 11 + 2] == 100, "radio 2: ventana 5×5");
            double sum = 0; var s4 = GridSmooth.Apply(g, 1, 4, out var r4); foreach (float v in s4.Data) sum += v - 100;
            Check(Math.Abs(sum - 10) < 1e-3 && r4.Modified == 484, "las iteraciones conservan la masa; 4 × 121 modificados");
            // celda de 2 m: radio 2 m = 3×3
            var g2 = new GridDem(11, 11, 0, 22, 2, 2, (float[])d.Clone());
            Check(Math.Abs(GridSmooth.Apply(g2, 2, 1, out _).Data[4 * 11 + 4] - 101.1111) < 1e-3, "con celda de 2 m, radio 2 m = ventana 3×3");
            // un hueco queda sin dato y no cuenta
            var dh = (float[])d.Clone(); dh[2 * 11 + 8] = float.NaN;
            var sh = GridSmooth.Apply(new GridDem(11, 11, 0, 11, 1, 1, dh), 1, 1, out var rh);
            Check(float.IsNaN(sh.Data[2 * 11 + 8]) && rh.Modified == 120, "el nodo sin dato sigue sin dato");
            // bordes: ventana recortada
            var db = new float[9]; db[0] = 90;
            Check(Math.Abs(GridSmooth.Apply(new GridDem(3, 3, 0, 3, 1, 1, db), 1, 1, out _).Data[0] - 22.5) < 1e-4, "esquina: media de los 4 nodos de su ventana recortada");
            // contorno: solo se suaviza dentro
            var ring = new List<XYZ> { new XYZ(3, 3, 0), new XYZ(8, 3, 0), new XYZ(8, 8, 0), new XYZ(3, 8, 0) };
            var sc = GridSmooth.Apply(g, 1, 1, out _, new List<IList<XYZ>> { ring });
            Check(Math.Abs(sc.Data[5 * 11 + 5] - 101.1111) < 1e-3 && sc.Data[1 * 11 + 1] == 100 && sc.Data[5 * 11 + 1] == 100, "con contorno solo se suaviza el interior");
            bool bad = false; try { GridSmooth.Apply(g, 0, 1, out _); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "radio nulo = error");
        }

        static void TestGridSmoothOracle()
        {
            Func<string, string, double, int, GridDem> run = (inp, outp, radius, it) =>
            {
                var g = GridDem.ReadMde(G022(inp));
                var s = GridSmooth.Apply(g, radius, it, out var rep);
                CheckGridsEqual(s, GridDem.ReadMde(G022(outp)), 1e-5, outp);
                return s;
            };
            run("in_impulso.MDE", "out_suav_r1_i1b.MDE", 1, 1);
            run("in_impulso.MDE", "out_suav_r2_i1.MDE", 2, 1);
            run("in_impulso_c2.MDE", "out_suav_c2_r2_i1.MDE", 2, 1);
            run("in_variada.MDE", "out_suav_var_r1_i1.MDE", 1, 1);
            var big = GridDem.ReadMde(Ex25(@"Ejemplo04\1066_LID_X8.MDE"));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            GridSmooth.Apply(big, 40, 2, out _);
            Check(sw.ElapsedMilliseconds <= 5000, "363 852 nodos, radio 1 celda, 2 iteraciones en ≤ 5 s (" + sw.ElapsedMilliseconds + " ms)");
        }

        /// <summary>T1.3 y T1.4 (RF-1): crear desde superficie.</summary>
        static void TestGridFromSurface()
        {
            // plano z = x + 2y en un TIN de dos triángulos
            var tin = new Tin(new double[] { 1.2, 9.7, 9.7, 1.2 }, new double[] { 2.1, 2.1, 7.4, 7.4 }, new double[] { 1.2 + 4.2, 9.7 + 4.2, 9.7 + 14.8, 1.2 + 14.8 }, new[] { 0, 1, 2, 0, 2, 3 });
            var g = GridFromSurface.Create(tin, 2);
            Check(g.CellX(0) == 0 && g.CellX(g.Cols - 1) == 10 && g.CellY(g.Rows - 1) == 2 && g.CellY(0) == 8, "nodos en múltiplos de la celda: x de 0 a 10 e y de 2 a 8");
            Check(g.Cols == 6 && g.Rows == 4, "6 × 4 nodos");
            int ix = 3, iy = 1;    // x = 6, y = 6
            Check(Math.Abs(g.Data[iy * g.Cols + ix] - (6 + 12)) < 1e-4, "cota del plano en (6, 6)");
            Check(float.IsNaN(g.Data[0]) && g.ValidCount > 0, "fuera del TIN: sin dato (x = 0)");
            // contorno
            var ring = new List<XYZ> { new XYZ(4, 3, 0), new XYZ(8, 3, 0), new XYZ(8, 7, 0), new XYZ(4, 7, 0) };
            var gc = GridFromSurface.Create(tin, 2, new List<IList<XYZ>> { ring });
            Check(gc.ValidCount < g.ValidCount && gc.ValidCount > 0, "con contorno quedan menos nodos (" + gc.ValidCount + " de " + g.ValidCount + ")");
            // extrapolar el perímetro
            var ge = GridFromSurface.Create(tin, 2, null, true);
            Check(ge.ValidCount > g.ValidCount, "extrapolar añade nodos en el perímetro");
            bool bad = false; try { GridFromSurface.Create(tin, 0); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "celda nula = error");
            // sobre otra malla
            var rampa = Rampa(21, 21, 1);
            var g2 = GridFromSurface.Create(rampa, 5);
            int ci = (int)Math.Round((1005 - g2.CellX(0)) / 5), ri = (int)Math.Round((g2.CellY(0) - 2010) / 5);
            Check(g2.Dx == 5 && Math.Abs(g2.CellX(ci) - 1005) < 1e-9 && Math.Abs(g2.Data[ri * g2.Cols + ci] - (100 + 0.5 * 5 + 0.2 * 10)) < 1e-3, "desde una malla de 1 m a 5 m (nodo en 1005, 2010 = 104,5)");
        }

        static void TestGridFromSurfaceOracle()
        {
            var tin = SupFile.Read(Path.Combine(Pruebas25Dir, "prueba_puntos.SUP"));
            var g = GridFromSurface.Create(tin, 5);
            var oracle = GridDem.ReadMde(Pruebas25(Path.Combine("mapas023", "prueba_puntos_5m.MDE")));
            CheckGridsEqual(g, oracle, 1e-3, "malla de 5 m desde prueba_puntos.SUP (224 nodos)");
            Check(g.ValidCount == 224, "224 nodos con dato (" + g.ValidCount + ")");
        }

        /// <summary>T2.1 (RF-6): rellenar huecos.</summary>
        static void TestGridFillHoles()
        {
            var g = Rampa(15, 15);
            var d = (float[])g.Data.Clone();
            for (int r = 3; r < 6; r++) for (int c = 3; c < 6; c++) d[r * 15 + c] = float.NaN;
            d[10 * 15 + 10] = float.NaN;
            d[0] = d[1] = float.NaN;                                        // hueco abierto en el borde
            var h = new GridDem(15, 15, g.X0, g.Y0, 1, 1, d);
            var f = GridFillHoles.Apply(h, out int filled);
            Check(filled == 10, "10 nodos rellenados (9 + 1): " + filled);
            Check(float.IsNaN(f.Data[0]) && float.IsNaN(f.Data[1]), "el hueco abierto no se toca");
            Check(Math.Abs(f.Data[10 * 15 + 10] - g.Data[10 * 15 + 10]) < 1e-3, "el nodo aislado vuelve al valor de la rampa");
            Check(Math.Abs(f.Data[4 * 15 + 4] - g.Data[4 * 15 + 4]) < 1e-3, "el centro del hueco simétrico es exacto");
            Check(f.ValidCount == h.ValidCount + 10, "contador de nodos");
        }

        static void TestGridFillHolesOracle()
        {
            var g = GridDem.ReadMde(G022("in_huecos.MDE"));
            var f = GridFillHoles.Apply(g, out int filled);
            Check(filled == 10, "el programa de referencia rellena 10 vértices (" + filled + ")");
            CheckGridsEqual(f, GridDem.ReadMde(G022("out_huecos.MDE")), 0.15, "out_huecos");
        }

        /// <summary>T2.2 y T2.3 (RF-10): fusionar.</summary>
        static void TestGridMerge()
        {
            Func<double, double, double, int, GridDem> mk = (x0, y0, z, n) =>
            {
                var d = new float[n * n]; for (int i = 0; i < d.Length; i++) d[i] = (float)z;
                return new GridDem(n, n, x0 - 0.5, y0 + n - 0.5, 1, 1, d);
            };
            var a = mk(0, 0, 100, 8); var b = mk(4, 4, 200, 8);
            var m = GridMerge.Apply(new List<GridDem> { a, b });
            Check(m.Cols == 12 && m.Rows == 12, "unión de extensiones 12 × 12");
            Check(m.Data[7 * 12 + 2] == 100 && m.Data[4 * 12 + 6] == 200 && float.IsNaN(m.Data[0]), "A donde solo hay A, B en el solape y sin dato donde no hay ninguna");
            var m2 = GridMerge.Apply(new List<GridDem> { b, a });
            Check(m2.Data[4 * 12 + 6] == 100, "prevalece la última de la lista");
            // celdas distintas: la de la primera por defecto, o la indicada
            var big = new GridDem(5, 5, 8, 20, 2, 2, Enumerable.Repeat(300f, 25).ToArray());
            var mm = GridMerge.Apply(new List<GridDem> { a, big }, 1);
            Check(mm.Dx == 1 && mm.ValidCount > 64, "celdas distintas: se remuestrea a la celda elegida (" + mm.ValidCount + ")");
            bool bad = false; try { GridMerge.Apply(new List<GridDem> { a }); } catch (ArgumentException e) { bad = e.Message.Contains("al menos dos"); }
            Check(bad, "una sola malla = error");
        }

        static void TestGridMergeOracle()
        {
            var m = GridMerge.Apply(new List<GridDem> { GridDem.ReadMde(G022("in_fusA.MDE")), GridDem.ReadMde(G022("in_fusB.MDE")) });
            CheckGridsEqual(m, GridDem.ReadMde(G022("out_fus_AB.MDE")), 1e-6, "out_fus_AB");
        }

        /// <summary>T2.4 (RF-5): eliminar picos.</summary>
        static void TestGridDespike()
        {
            var g = Rampa(15, 15, 1, 0.1, 0);
            var d = (float[])g.Data.Clone(); d[7 * 15 + 7] += 20;
            d[3 * 15 + 3] += 15; d[3 * 15 + 4] += 15; d[4 * 15 + 3] += 15; d[4 * 15 + 4] += 15;
            var h = new GridDem(15, 15, g.X0, g.Y0, 1, 1, d);
            var o = GridDespike.Apply(h, 1, 1, 5, out int mod);
            Check(mod == 1 && Math.Abs(o.Data[7 * 15 + 7] - g.Data[7 * 15 + 7]) < 1e-4, "radio 1: el pico de un nodo vuelve al plano (" + mod + " modificados)");
            Check(o.Data[3 * 15 + 3] == h.Data[3 * 15 + 3] && o.Data[4 * 15 + 4] == h.Data[4 * 15 + 4], "el grupo de 2 × 2 se queda");
            var o2 = GridDespike.Apply(h, 2, 1, 5, out int mod2);
            Check(mod2 == 1 && Math.Abs(o2.Data[7 * 15 + 7] - g.Data[7 * 15 + 7]) < 1e-4 && o2.Data[3 * 15 + 3] == h.Data[3 * 15 + 3], "radio 2 igual");
            Check(Math.Abs(GridDespike.DefaultTolerance(h) - 0.05 * (h.MaxZ - h.MinZ)) < 1e-9, "tolerancia por defecto: 5 % del rango");
            var o3 = GridDespike.Apply(h, 1, 1, 100, out int mod3);
            Check(mod3 == 0, "tolerancia mayor que el pico: sin cambios");
            // un valle de un nodo también
            var dv = (float[])g.Data.Clone(); dv[7 * 15 + 7] -= 20;
            Check(GridDespike.Apply(new GridDem(15, 15, g.X0, g.Y0, 1, 1, dv), 1, 1, 5, out _).Data[7 * 15 + 7] > 100, "un hoyo de un nodo también se corrige");
        }

        static void TestGridDespikeOracle()
        {
            var g = GridDem.ReadMde(G022("in_picos.MDE"));
            CheckGridsEqual(GridDespike.Apply(g, 1, 1, 5, out int m1), GridDem.ReadMde(G022("out_picos_r1_i1_t5.MDE")), 1e-3, "out_picos_r1_i1_t5");
            CheckGridsEqual(GridDespike.Apply(g, 2, 1, 5, out int m2), GridDem.ReadMde(G022("out_picos_r2_i1_t5.MDE")), 1e-3, "out_picos_r2_i1_t5");
            Check(Math.Abs(GridDespike.DefaultTolerance(g) - 1.035) < 1e-3, "tolerancia por defecto 1,035 como el cuadro de el programa de referencia (" + GridDespike.DefaultTolerance(g) + ")");
        }

        /// <summary>T3.1 a T3.5 (RF-7 a RF-9, RF-11, RF-12).</summary>
        static void TestGridTools()
        {
            // filtrar: intervalo de cotas y diferencia con la mediana
            var g = Rampa(12, 12, 1, 0.1, 0);
            var d = (float[])g.Data.Clone(); d[2 * 12 + 2] = 130; d[9 * 12 + 9] = 70;
            var h = new GridDem(12, 12, g.X0, g.Y0, 1, 1, d);
            var f1 = GridFilter.Apply(h, 90, 120, 0, 1, out int rm1);
            Check(rm1 == 2 && float.IsNaN(f1.Data[2 * 12 + 2]) && float.IsNaN(f1.Data[9 * 12 + 9]), "intervalo de cotas válidas 90-120");
            var f2 = GridFilter.Apply(h, -1e9, 1e9, 5, 1, out int rm2);
            Check(rm2 == 2, "diferencia con la mediana del entorno (" + rm2 + ")");
            bool bad = false; try { GridFilter.Apply(h, 5, 1, 0, 1, out _); } catch (ArgumentException) { bad = true; }
            Check(bad, "intervalo invertido = error");

            // remuestrear: una rampa sigue siendo la rampa
            var r = Rampa(21, 21, 1);
            var rs = GridResample.Apply(r, 0.5);
            Check(rs.Cols == 41 && rs.Rows == 41 && Math.Abs(rs.Data[10 * 41 + 7] - (100 + 0.5 * rs.CellX(7) - 500 + 0.2 * (rs.CellY(10) - 2000))) < 1e-3 + 0, "celda 0,5: 41 × 41 y la misma rampa");
            var rw = GridResample.Apply(r, 2, 1005, 2005, 1015, 2015);
            Check(rw.Cols == 6 && rw.Rows == 6 && Math.Abs(rw.CellX(0) - 1005) < 1e-9, "ventana 10 × 10 a 2 m: 6 × 6 nodos");
            string e1 = "", e2 = "", e3 = "";
            try { GridResample.Apply(r, 1, 990, 2000, 1010, 2010); } catch (ArgumentException e) { e1 = e.Message; }
            try { GridResample.Apply(r, 1, 1000, 2000, 1000, 2010); } catch (ArgumentException e) { e2 = e.Message; }
            try { GridResample.Apply(r, 0, 1000, 2000, 1010, 2010); } catch (ArgumentOutOfRangeException e) { e3 = e.Message; }
            Check(e1.StartsWith("La coordenada X mínima no puede ser menor que 1000.000") && e2.Contains("anchura") && e3.Contains("Dimensión de celda"), "validaciones del manual: «" + e1 + "»");

            // vaciado
            var ring = new List<XYZ> { new XYZ(1003, 2003, 0), new XYZ(1010, 2003, 0), new XYZ(1010, 2010, 0), new XYZ(1003, 2010, 0) };
            var hole = new List<XYZ> { new XYZ(1005, 2005, 0), new XYZ(1007, 2005, 0), new XYZ(1007, 2007, 0), new XYZ(1005, 2007, 0) };
            var co = GridCutOut.Apply(r, new List<IList<XYZ>> { ring }, out int cut);
            Check(cut > 30 && float.IsNaN(co.Data[(21 - 1 - 5) * 21 + 5]) && !float.IsNaN(co.Data[0]), "vaciado: el interior queda sin dato (" + cut + ")");
            var co2 = GridCutOut.Apply(r, new List<IList<XYZ>> { ring, hole }, out int cut2);
            Check(cut2 < cut && !float.IsNaN(co2.Data[(21 - 1 - 6) * 21 + 6]), "una isla dentro conserva sus nodos (par-impar)");
            bool bad2 = false; try { GridCutOut.Apply(r, new List<IList<XYZ>>(), out _); } catch (ArgumentException) { bad2 = true; }
            Check(bad2, "sin polilínea = error");

            // desplazar
            var sh = GridShift.Apply(r, 10, -5, 2.5);
            Check(Math.Abs(sh.CellX(0) - 1010) < 1e-9 && Math.Abs(sh.CellY(0) - (2020 - 5)) < 1e-9 && Math.Abs(sh.Data[0] - (r.Data[0] + 2.5)) < 1e-4, "desplazar en X, Y y Z");

            // información: rampa de pendiente conocida
            var info = GridInfo.Compute(Rampa(11, 11, 1, 0.3, 0.4));
            Check(info.ValidCells == 100 && Math.Abs(info.Area2D - 100) < 1e-9, "100 celdas y 100 m² en planta");
            Check(Math.Abs(info.Area3D - 100 * Math.Sqrt(1 + 0.3 * 0.3 + 0.4 * 0.4)) < 1e-3, "área 3D = área × √(1 + a² + b²) (" + info.Area3D + ")");
            Check(info.Histogram.Sum() == 121 && Math.Abs(info.Width - 10) < 1e-9 && info.NoDataNodes == 0, "histograma y dimensiones");
            var plana = GridInfo.Compute(new GridDem(3, 3, 0, 3, 1, 1, Enumerable.Repeat(5f, 9).ToArray()));
            Check(plana.Histogram[0] == 9 && plana.Depth == 0, "malla plana: todo en el primer intervalo");
        }

        /// <summary>T3.6 (RF-13): cada resultado se escribe y se lee de vuelta; rendimiento.</summary>
        static void TestGridWriteBack()
        {
            var g = Rampa(30, 20, 2);
            var ops = new Dictionary<string, GridDem>
            {
                ["suavizada"] = GridSmooth.Apply(g, 2, 1, out _),
                ["remuestreada"] = GridResample.Apply(g, 1),
                ["desplazada"] = GridShift.Apply(g, 5, 5, 1),
                ["rellena"] = GridFillHoles.Apply(g, out _)
            };
            foreach (var kv in ops)
            {
                string p = Path.Combine(_out, "malla_" + kv.Key + ".MDE");
                MdeWriter.Write(p, kv.Value);
                var back = GridDem.ReadMde(p);
                CheckGridsEqual(back, kv.Value, 1e-5, "ida y vuelta " + kv.Key);
            }
        }

        static void TestGridPerformance()
        {
            string src = Ex25(@"Ejemplo04\1066_LID_X8.MDE");
            if (!File.Exists(src)) return;
            var g = GridDem.ReadMde(src);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            GridFillHoles.Apply(g, out _); long t1 = sw.ElapsedMilliseconds; sw.Restart();
            GridDespike.Apply(g, 1, 1, 5, out _); long t2 = sw.ElapsedMilliseconds; sw.Restart();
            GridFilter.Apply(g, 0, 2000, 20, 1, out _); long t3 = sw.ElapsedMilliseconds; sw.Restart();
            GridMerge.Apply(new List<GridDem> { g, GridShift.Apply(g, 400, 0, 0) }); long t4 = sw.ElapsedMilliseconds; sw.Restart();
            GridResample.Apply(g, 60); long t5 = sw.ElapsedMilliseconds; sw.Restart();
            GridInfo.Compute(g); long t6 = sw.ElapsedMilliseconds;
            Console.WriteLine("       363 852 nodos: huecos {0} ms, picos {1} ms, filtrar {2} ms, fusionar {3} ms, remuestrear {4} ms, información {5} ms", t1, t2, t3, t4, t5, t6);
            Check(Math.Max(Math.Max(t1, t2), Math.Max(Math.Max(t3, t4), Math.Max(t5, t6))) <= 5000, "cada operación en ≤ 5 s");
        }

        /// <summary>T4.1 a T4.3 (RF-2, RF-3).</summary>
        static void TestGridFromPoints()
        {
            // puntos de un plano z = 2x + y en una rejilla irregular
            var pts = new List<XYZ>();
            var rnd = new Random(7);
            for (int i = 0; i < 80; i++) { double x = rnd.NextDouble() * 20, y = rnd.NextDouble() * 20; pts.Add(new XYZ(x, y, 2 * x + y)); }
            foreach (var c in new[] { new[] { 0.0, 0 }, new[] { 20.0, 0 }, new[] { 0.0, 20 }, new[] { 20.0, 20 } }) pts.Add(new XYZ(c[0], c[1], 2 * c[0] + c[1]));
            var g = GridFromPoints.Create(pts, 5);
            Check(g.ValidCount > 10, "malla con datos (" + g.ValidCount + ")");
            bool ok = true;
            for (int r = 0; r < g.Rows; r++)
                for (int c = 0; c < g.Cols; c++)
                {
                    float z = g.Data[r * g.Cols + c];
                    if (!float.IsNaN(z) && Math.Abs(z - (2 * g.CellX(c) + g.CellY(r))) > 1e-3) ok = false;
                }
            Check(ok, "un plano dado por puntos da el plano en los nodos");
            var lim = GridFromPoints.Create(pts, 5, 1.5);
            Check(lim.ValidCount < g.ValidCount, "el límite de interpolación deja nodos sin dato (" + lim.ValidCount + " de " + g.ValidCount + ")");
            // curvas de un cono: z = 10 − distancia, curvas cada 2 m
            var cone = new List<XYZ>();
            for (int k = 0; k <= 4; k++)
            {
                double rad = k * 2.5;
                for (int a = 0; a < 48; a++) cone.Add(new XYZ(rad * Math.Cos(a * Math.PI / 24), rad * Math.Sin(a * Math.PI / 24), 10 - rad));
            }
            var gc = GridFromPoints.Create(cone, 1);
            int iz = (gc.Rows - 1) / 2, ic = (gc.Cols - 1) / 2;
            Check(Math.Abs(gc.Data[iz * gc.Cols + ic] - 10) < 0.5, "desde los vértices de las curvas de un cono, la cima ≈ 10 (" + gc.Data[iz * gc.Cols + ic] + ")");
        }

        static void TestGridFromFaces()
        {
            // malla de 3 × 3 nodos como 4 caras cuadradas de lado 2, con la cota z = x + y
            var faces = new List<XYZ[]>();
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    Func<int, int, XYZ> p = (a, b) => new XYZ(100 + 2 * a, 200 + 2 * b, 2 * a + 2 * b);
                    faces.Add(new[] { p(i, j), p(i + 1, j), p(i + 1, j + 1), p(i, j + 1) });
                }
            var g = GridFromFaces.Create(faces);
            Check(g.Cols == 3 && g.Rows == 3 && g.Dx == 2 && Math.Abs(g.CellX(0) - 100) < 1e-9 && Math.Abs(g.CellY(2) - 200) < 1e-9, "3 × 3 nodos de 2 m");
            Check(g.Data[0] == 4 + 0 + 0 + 0 && Math.Abs(g.Data[0] - (2 * 0 + 2 * 2)) < 1e-9 && g.Data[2 * 3 + 0] == 0 && g.Data[0 * 3 + 2] == 8, "cotas en su sitio (fila 0 = norte)");
            // con un hueco (falta una cara)
            var gh = GridFromFaces.Create(faces.Take(3).ToList());
            Check(gh.Cols == 3 && gh.ValidCount == 8, "una cara menos: 8 nodos con dato");
            bool bad1 = false, bad2 = false;
            try { GridFromFaces.Create(new List<XYZ[]> { new[] { new XYZ(0, 0, 0), new XYZ(3, 0, 0), new XYZ(3, 2, 0), new XYZ(0, 2, 0) } }); } catch (ArgumentException e) { bad1 = e.Message.Contains("mismo lado"); }
            try { var bad = new List<XYZ[]>(faces); bad[1] = new[] { new XYZ(102, 200, 99), new XYZ(104, 200, 99), new XYZ(104, 202, 99), new XYZ(102, 202, 99) }; GridFromFaces.Create(bad); } catch (ArgumentException e) { bad2 = e.Message.Contains("compartir"); }
            Check(bad1 && bad2, "caras no cuadradas o con cotas no compartidas: error claro");
        }
    }
}
