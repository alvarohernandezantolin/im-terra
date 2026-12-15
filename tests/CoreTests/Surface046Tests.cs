using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 046: A partir de Malla, Caída de Gota, Rellenar Huecos. Oráculos de el programa de referencia en _pruebas\superficies_046 (§62).
    static partial class Program
    {
        /// <summary>
        /// Retícula de n × n nodos (celda 10) con la diagonal SO-NE en cada celda; <paramref name="keep"/> decide qué triángulo de cada celda
        /// queda (columna, fila, mitad 0 = SE o 1 = NO). Los nodos sin uso se quitan.
        /// </summary>
        static TriMesh Reticle(int n, Func<int, int, double> z, Func<int, int, int, bool> keep)
        {
            var x = new double[n * n]; var y = new double[n * n]; var zz = new double[n * n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++) { int k = r * n + c; x[k] = 10 * c; y[k] = 10 * r; zz[k] = z(c, r); }
            var t = new List<int>();
            for (int r = 0; r < n - 1; r++)
                for (int c = 0; c < n - 1; c++)
                {
                    int a = r * n + c, b = a + 1, d = a + n, e = d + 1;
                    if (keep(c, r, 0)) t.AddRange(new[] { a, b, e });
                    if (keep(c, r, 1)) t.AddRange(new[] { a, e, d });
                }
            var m = TriMesh.FromTriangles(x, y, zz, t.ToArray());
            m.RemoveUnusedVertices();
            return m;
        }

        /// <summary>Índice del vértice en (x, y), o −1.</summary>
        static int VertexAt(TriMesh m, double x, double y)
        {
            for (int v = 0; v < m.VertexCount; v++) if (Math.Abs(m.X[v] - x) < 1e-6 && Math.Abs(m.Y[v] - y) < 1e-6) return v;
            return -1;
        }

        static double LoopArea(TriMesh m, int[] loop)
        {
            double a = 0, x0 = m.X[loop[0]], y0 = m.Y[loop[0]];
            for (int i = 0; i < loop.Length; i++)
            {
                int p = loop[i], q = loop[(i + 1) % loop.Length];
                a += (m.X[p] - x0) * (m.Y[q] - y0) - (m.X[q] - x0) * (m.Y[p] - y0);
            }
            return a / 2;
        }

        /// <summary>La malla de m2 con 2 triángulos por celda: hueco de 2 × 2 celdas y muesca en la esquina, unidos solo por el vértice (30, 30).</summary>
        static TriMesh Pinched()
        {
            return Reticle(5, (c, r) => 100 + c * c + 2 * r, (c, r, h) => !((c == 1 || c == 2) && (r == 1 || r == 2)) && !(c == 3 && r == 3));
        }

        /// <summary>T1 (RF-7): una malla con dos zonas unidas por un solo vértice se valida si se pide, se escribe, se relee y se edita.</summary>
        static void TestPinchedMesh()
        {
            var m = Pinched();
            Check(m.TriangleCount == 22 && m.VertexCount == 23, "m2: 22 triángulos y 23 vértices (" + m.TriangleCount + ", " + m.VertexCount + ")");
            int pin = VertexAt(m, 30, 30);
            Check(pin >= 0 && m.IsPinch(pin), "el vértice (30, 30) es de pinza");
            Check(Enumerable.Range(0, m.VertexCount).Count(m.IsPinch) == 1, "solo hay una pinza");
            Check(SurfHasProblem(m, "un solo punto"), "la validación estricta la sigue rechazando");
            var errs = m.Validate(false, true);
            Check(errs.Count == 0, "admitiendo pinzas es válida: " + string.Join(" | ", errs));

            // Los dos abanicos de la pinza
            var around = m.TrianglesAround(pin);
            int brute = Enumerable.Range(0, m.TriangleCount).Count(t => m.IndexOf(t, pin) >= 0);
            Check(brute == 2 && around.Count == brute && around.Distinct().Count() == brute, "triángulos alrededor de la pinza: " + around.Count + " de " + brute);
            foreach (int t in around)
                for (int k = 1; k < 3; k++)
                {
                    int i = m.IndexOf(t, pin), a = m.V[3 * t + i], b = m.V[3 * t + (i + 1) % 3], c = m.V[3 * t + (i + 2) % 3];
                    int tri, index;
                    Check(m.FindEdge(a, b, out tri, out index) || m.FindEdge(b, a, out tri, out index), "arista pinza–" + b);
                    Check(m.FindEdge(a, c, out tri, out index) || m.FindEdge(c, a, out tri, out index), "arista pinza–" + c);
                }

            // Contornos simples: el exterior (antihorario) y el hueco (horario, 8 vértices)
            var loops = m.SimpleBoundaryLoops();
            Check(loops.Count == 2, "dos contornos simples (" + loops.Count + ")");
            var hole = loops.Single(l => LoopArea(m, l) < 0);
            Check(hole.Length == 8 && Math.Abs(LoopArea(m, hole) + 400) < 1e-6, "el hueco es el cuadrado de 20 × 20 (" + hole.Length + " vértices, " + LoopArea(m, hole) + ")");
            Check(Math.Abs(loops.Sum(l => LoopArea(m, l)) - 22 * 50) < 1e-6, "el área de los contornos es la de los triángulos");
            var outline = ContourFinder.Find(m);
            Check(outline.Outer.Count == 1 && outline.Holes.Count == 1, "Hallar contorno: 1 exterior y 1 hueco (" + outline.Outer.Count + ", " + outline.Holes.Count + ")");

            // Ida y vuelta por el .SUP
            string path = Path.Combine(Path.GetTempPath(), "it046_pinza.SUP");
            try
            {
                SupWriter.Write(path, m, new SupWriteOptions { Name = "pinza", Overwrite = true });
                var back = SupFile.ReadMesh(path).Mesh;
                Check(back.TriangleCount == 22 && back.VertexCount == 23 && back.Validate(false, true).Count == 0, "se relee igual");
            }
            finally { if (File.Exists(path)) File.Delete(path); }

            // Edición a su alrededor: forzar una arista desde la pinza en cada abanico
            foreach (var target in new[] { new[] { 20.0, 40.0 }, new[] { 40.0, 20.0 } })
            {
                var ed = new MeshEditor(m.Clone());
                int a = VertexAt(ed.Mesh, 30, 30), b = VertexAt(ed.Mesh, target[0], target[1]);
                ed.InsertLine(a, b);
                int tri, index;
                Check(ed.Mesh.FindEdge(a, b, out tri, out index) || ed.Mesh.FindEdge(b, a, out tri, out index), "línea desde la pinza a (" + target[0] + ", " + target[1] + ")");
                Check(ed.Mesh.TriangleCount == 22 && ed.Mesh.Validate(false, true).Count == 0, "la malla sigue siendo válida");
            }
            var other = new MeshEditor(m.Clone());
            other.SetVertexZ(VertexAt(other.Mesh, 30, 30), 200, false);
            Check(other.Mesh.Z[VertexAt(other.Mesh, 30, 30)] == 200, "se puede cambiar la cota de la pinza");
            Check(SurfThrowsWith(() => other.DeleteVertex(VertexAt(other.Mesh, 30, 30)), "un solo punto"), "borrar la pinza se rechaza con su motivo");

            // Dos triángulos que solo comparten un vértice (dos zonas)
            var two = TriMesh.FromTriangles(new double[] { 0, 10, 10, 20, 20 }, new double[] { 0, 0, 10, 10, 20 }, new double[5], new[] { 0, 1, 2, 2, 3, 4 });
            Check(two.IsPinch(2) && two.Validate(false, true).Count == 0, "dos zonas unidas por un vértice");
            Check(two.SimpleBoundaryLoops().Count == 2, "dos contornos");

            // Una malla corriente no cambia
            var plain = Reticle(4, (c, r) => c + r, (c, r, h) => true);
            Check(!Enumerable.Range(0, plain.VertexCount).Any(plain.IsPinch) && plain.Validate(false).Count == 0 && plain.SimpleBoundaryLoops().Count == 1, "sin pinzas todo sigue igual");
        }

        static string K046(string file) { return Pruebas25(Path.Combine("superficies_046", file)); }

        /// <summary>Malla de celda 10 con los nodos en (1000 + 10c, 2000 + 10r); r crece hacia el norte; NaN = sin dato.</summary>
        static GridDem Grid046(int cols, int rows, Func<int, int, double> z, double cell = 10, double x0 = 1000, double y0 = 2000)
        {
            var d = new float[cols * rows];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) d[(rows - 1 - r) * cols + c] = (float)z(c, r);
            return new GridDem(cols, rows, x0 - cell / 2, y0 - cell / 2 + rows * cell, cell, cell, d);
        }

        /// <summary>Triángulos que no tienen pareja en la otra superficie (mismas esquinas a ≤ 1 mm en planta y cota).</summary>
        static int UnmatchedTriangles(Tin a, Tin b)
        {
            Func<Tin, int, double[][]> corners = (t, k) => Enumerable.Range(0, 3).Select(i => { int v = t.T[3 * k + i]; return new[] { t.X[v], t.Y[v], t.Z[v] }; })
                .OrderBy(p => Math.Round(p[0], 2)).ThenBy(p => Math.Round(p[1], 2)).ToArray();
            Func<double[][], string> key = c => Math.Round((c[0][0] + c[1][0] + c[2][0]) / 3, 1).ToString("0.0", CultureInfo.InvariantCulture) + ";" +
                Math.Round((c[0][1] + c[1][1] + c[2][1]) / 3, 1).ToString("0.0", CultureInfo.InvariantCulture);
            var index = new Dictionary<string, double[][]>();
            for (int k = 0; k < b.TriangleCount; k++) { var c = corners(b, k); index[key(c)] = c; }
            int missing = 0;
            for (int k = 0; k < a.TriangleCount; k++)
            {
                var c = corners(a, k);
                double[][] o;
                bool same = index.TryGetValue(key(c), out o);
                for (int i = 0; same && i < 3; i++)
                    for (int j = 0; j < 3; j++) if (Math.Abs(c[i][j] - o[i][j]) > 0.0011) same = false;
                if (!same) missing++;
            }
            return missing;
        }

        /// <summary>T2 (RF-1 a RF-6): reglas de la triangulación de una malla, sin datos externos.</summary>
        static void TestGridTriangulation()
        {
            // Celda alabeada: diagonal SO-NE y, con 4, centro a la media de las esquinas
            var g = Grid046(2, 2, (c, r) => 100 + c + 2 * r + 5 * c * r);
            var two = GridTriangulation.Create(g, new GridTriangulationOptions());
            int sw = VertexAt(two, 1000, 2000), ne = VertexAt(two, 1010, 2010);
            int t0, i0;
            Check(two.TriangleCount == 2 && (two.FindEdge(sw, ne, out t0, out i0) || two.FindEdge(ne, sw, out t0, out i0)), "2 triángulos con la diagonal SO-NE");
            var four = GridTriangulation.Create(g, new GridTriangulationOptions { PerCell = 4 });
            int mid = VertexAt(four, 1005, 2005);
            Check(four.TriangleCount == 4 && mid >= 0 && Math.Abs(four.Z[mid] - (100 + 101 + 102 + 108) / 4.0) < 1e-6, "4 triángulos con el centro a la media");

            // Una celda con una esquina sin dato no se triangula, aunque tres basten para un triángulo
            var hole = Grid046(4, 3, (c, r) => c == 1 && r == 1 ? double.NaN : c + r);
            var h = GridTriangulation.Create(hole, new GridTriangulationOptions());
            Check(h.TriangleCount == 4, "quedan las 2 celdas completas (" + h.TriangleCount + " triángulos)");

            // Recuento previo = lo que se crea
            var count = GridTriangulation.Count(hole, new GridTriangulationOptions { PerCell = 4 });
            Check(count.SourceCell == 10 && count.SourceCells == 2 && count.Cells == 2 && count.Triangles == 8, "recuento: " + count.SourceCells + " celdas, " + count.Cells + " nuevas, " + count.Triangles + " triángulos");

            // Otra dimensión: nodos en múltiplos, cota bilineal; un nodo que coincide no se pierde por un vecino vacío
            var big = Grid046(5, 5, (c, r) => c == 4 && r == 4 ? double.NaN : 100 + c * r, 10, 1005, 2005);
            var re = GridTriangulation.Create(big, new GridTriangulationOptions { CellSize = 5 });
            Check(Enumerable.Range(0, re.VertexCount).All(v => Math.Abs(re.X[v] / 5 - Math.Round(re.X[v] / 5)) < 1e-9 && Math.Abs(re.Y[v] / 5 - Math.Round(re.Y[v] / 5)) < 1e-9), "nodos en múltiplos de 5");
            int q = VertexAt(re, 1020, 2020);   // a media celda de cuatro nodos: media de 1, 2, 2 y 4
            Check(q >= 0, "hay nodo en (1020, 2020)");
            Check(Math.Abs(re.Z[q] - (101 + 102 + 102 + 104) / 4.0) < 1e-6, "cota bilineal en (1020, 2020): " + re.Z[q]);
            Check(VertexAt(re, 1035, 2045) >= 0, "un nodo que cae sobre uno original se mantiene aunque el vecino no tenga dato");

            // Contorno: los nodos de fuera no cuentan y no se recorta nada
            var flat = Grid046(5, 5, (c, r) => 10);
            var box = new List<XYZ> { new XYZ(999, 1999, 0), new XYZ(1022, 1999, 0), new XYZ(1022, 2031, 0), new XYZ(999, 2031, 0) };
            var cut = GridTriangulation.Create(flat, new GridTriangulationOptions { Contour = new List<IList<XYZ>> { box } });
            Check(cut.TriangleCount == 12 && cut.X.Take(cut.VertexCount).Max() == 1020 && cut.Y.Take(cut.VertexCount).Max() == 2030, "contorno: 2 x 3 celdas (" + cut.TriangleCount + ")");

            // Errores
            Check(SurfThrowsWith(() => GridTriangulation.Create(flat, new GridTriangulationOptions { CellSize = 500 }), "ninguna celda"), "celda mayor que la malla");
            Check(SurfThrowsWith(() => GridTriangulation.Create(flat, new GridTriangulationOptions { CellSize = -1 }), "dimensión"), "dimensión negativa");
            Check(SurfThrowsWith(() => GridTriangulation.Create(flat, new GridTriangulationOptions { PerCell = 3 }), "2 o 4"), "triángulos por celda");
        }

        /// <summary>T2, criterio 1: las siete superficies que creó el programa de referencia con sus mallas.</summary>
        static void TestGridTriangulationOracle()
        {
            var contour = new List<IList<XYZ>> { new List<XYZ> { new XYZ(262, 232, 0), new XYZ(303, 232, 0), new XYZ(303, 300, 0), new XYZ(262, 348, 0) } };
            var cases = new[]
            {
                Tuple.Create("m1_2tri", "m1_alabeada", new GridTriangulationOptions()),
                Tuple.Create("m1_4tri", "m1_alabeada", new GridTriangulationOptions { PerCell = 4 }),
                Tuple.Create("m2b_2tri", "m2_sindato", new GridTriangulationOptions()),
                Tuple.Create("m2b_4tri", "m2_sindato", new GridTriangulationOptions { PerCell = 4 }),
                Tuple.Create("p10_2tri", "puntos_5m", new GridTriangulationOptions { CellSize = 10 }),
                Tuple.Create("p25_2tri", "puntos_5m", new GridTriangulationOptions { CellSize = 2.5 }),
                Tuple.Create("p5_contorno", "puntos_5m", new GridTriangulationOptions { Contour = contour })
            };
            foreach (var k in cases)
            {
                var grid = GridDem.ReadMde(K046(k.Item2 + ".MDE"));
                var mine = GridTriangulation.Create(grid, k.Item3).ToTin();
                var refData = SupFile.Read(K046(k.Item1 + ".SUP"));
                // el programa de referencia deja algún nodo suelto (en p5_contorno, uno dentro del contorno sin celda completa); IM-Terra no lo guarda
                int used = refData.T.Distinct().Count();
                Check(mine.TriangleCount == refData.TriangleCount && mine.VertexCount == used && refData.VertexCount - used <= 1,
                    k.Item1 + ": " + mine.TriangleCount + " triángulos y " + mine.VertexCount + " vértices (el programa de referencia " + refData.TriangleCount + " y " + used + " usados de " + refData.VertexCount + ")");
                int missing = UnmatchedTriangles(mine, refData);
                Check(missing == 0, k.Item1 + ": " + missing + " triángulos distintos de los de el programa de referencia");
                Check(GridTriangulation.Count(grid, k.Item3).Triangles == refData.TriangleCount, k.Item1 + ": el recuento previo es el de lo creado");
                Console.WriteLine("       " + k.Item1 + ": " + mine.TriangleCount + " triángulos iguales a los de el programa de referencia");
            }
        }

        static bool Near(XYZ p, double x, double y, double z, double tol = 0.0011)
        {
            return Math.Abs(p.X - x) <= tol && Math.Abs(p.Y - y) <= tol && Math.Abs(p.Z - z) <= tol;
        }

        /// <summary>T3 (RF-17, RF-19): reglas del recorrido de la gota sobre superficies conocidas.</summary>
        static void TestDropPath()
        {
            // Plano inclinado hacia -X: recto hasta el borde, con un vértice en cada arista cruzada
            var plane = Reticle(4, (c, r) => 100 + 2 * c, (c, r, h) => true);
            var d = DropPath.Trace(plane, 25, 15);
            Check(d.End == DropEnd.Border && d.Path.Count > 3 && Near(d.Path[0], 25, 15, 105) && Near(d.Path.Last(), 0, 15, 100), "plano: hasta el borde");
            Check(d.Path.All(p => Math.Abs(p.Y - 15) < 1e-9) && Math.Abs(d.Length2D - 25) < 1e-9 && Math.Abs(d.Length3D - Math.Sqrt(625 + 25)) < 1e-9, "plano: recta de 25 m (" + d.Length2D + ")");

            // Vaguada en V con pendiente a lo largo: baja a la arista central y la sigue hasta el borde
            var valley = Reticle(5, (c, r) => 100 + 3 * Math.Abs(c - 2) + 0.5 * r, (c, r, h) => true);
            var v = DropPath.Trace(valley, 33, 35);
            Check(v.End == DropEnd.Border && Near(v.Path.Last(), 20, 0, 100), "vaguada: termina al pie, en (20, 0)");
            Check(v.Path.Count(p => Math.Abs(p.X - 20) < 1e-6) >= 3 && v.Path.SkipWhile(p => Math.Abs(p.X - 20) > 1e-6).All(p => Math.Abs(p.X - 20) < 1e-6), "una vez en la vaguada no la deja");
            for (int i = 1; i < v.Path.Count; i++) Check(v.Path[i].Z < v.Path[i - 1].Z, "la cota baja en cada paso");

            // Hoyo, partiendo de un punto interior, de una arista y de un vértice
            var pit = Reticle(5, (c, r) => 100 + (c - 2) * (c - 2) + (r - 2) * (r - 2), (c, r, h) => true);
            foreach (var start in new[] { new[] { 33.0, 12.0 }, new[] { 30.0, 25.0 }, new[] { 30.0, 30.0 } })
            {
                var q = DropPath.Trace(pit, start[0], start[1]);
                Check(q.End == DropEnd.Pit && Near(q.Path.Last(), 20, 20, 100), "hoyo desde (" + start[0] + ", " + start[1] + "): " + q.End + " en (" + q.Path.Last().X + ", " + q.Path.Last().Y + ")");
            }
            var bottom = DropPath.Trace(pit, 20, 20);
            Check(bottom.Path.Count == 1 && bottom.Length3D == 0, "desde el fondo no se mueve");

            // Plana, fuera y escalón: rampa que acaba en un llano
            var flat = Reticle(4, (c, r) => 5, (c, r, h) => true);
            var f = DropPath.Trace(flat, 12, 13);
            Check(f.Path.Count == 1 && f.End == DropEnd.Flat, "superficie plana");
            Check(DropPath.Trace(flat, -5, 13) == null, "fuera de la superficie");
            var step = Reticle(5, (c, r) => c <= 2 ? 100 : 100 + 4 * (c - 2), (c, r, h) => true);
            var s = DropPath.Trace(step, 35, 15);
            Check(s.End == DropEnd.Flat && Near(s.Path.Last(), 20, 15, 100), "se detiene al llegar al llano (" + s.End + ", " + s.Path.Last().X + ")");

            // Empezar en el borde: entra en la superficie si puede bajar
            var edge = DropPath.Trace(plane, 30, 15);
            Check(edge.End == DropEnd.Border && Near(edge.Path.Last(), 0, 15, 100), "desde el borde alto cruza la superficie");
        }

        /// <summary>T3, criterio 2: los cuatro recorridos de el programa de referencia (§62), con sus superficies.</summary>
        static void TestDropPathOracle()
        {
            Action<string, double[], double[], double, double> check = (name, start, expected, len3, len2) =>
            {
                var mesh = SupFile.ReadMesh(K046(name + ".SUP")).Mesh;
                var d = DropPath.Trace(mesh, start[0], start[1]);
                string got = string.Join(" ", d.Path.Select(p => string.Format(CultureInfo.InvariantCulture, "({0:0.####},{1:0.####},{2:0.####})", p.X, p.Y, p.Z)));
                Check(d.Path.Count == expected.Length / 3, name + ": " + d.Path.Count + " vértices (el programa de referencia " + expected.Length / 3 + "): " + got);
                for (int i = 0; i < d.Path.Count; i++) Check(Near(d.Path[i], expected[3 * i], expected[3 * i + 1], expected[3 * i + 2]), name + ", vértice " + i + ": " + got);
                if (len3 > 0) Check(Math.Abs(d.Length3D - len3) <= 0.0006 && Math.Abs(d.Length2D - len2) <= 0.0006,
                    name + ": longitudes " + d.Length3D.ToString("0.000", CultureInfo.InvariantCulture) + " / " + d.Length2D.ToString("0.000", CultureInfo.InvariantCulture));
                Console.WriteLine("       gota en " + name + ": " + d.Path.Count + " vértices como el programa de referencia, " + d.Length3D.ToString("0.000", CultureInfo.InvariantCulture) + " / " + d.Length2D.ToString("0.000", CultureInfo.InvariantCulture) + " m (" + d.End + ")");
            };
            check("valle", new[] { 1062.5, 2064 }, new double[] {
                1062.5, 2064, 113.97, 1060, 2063.3333, 113.1667, 1050.9091, 2060.9091, 110.2455, 1050, 2060.6667, 109.9533, 1047.5, 2060, 109.15, 1040, 2058, 106.74, 1034, 2054, 105.7,
                1030, 2051.3333, 105.0067, 1030, 2050, 104.9, 1030, 2040, 104.1, 1030, 2030, 103.3, 1030, 2020, 102.5, 1030, 2010, 101.7, 1030, 2000, 100.9 }, 88.023, 86.638);
            check("valle", new[] { 1004.0, 2067 }, new double[] {
                1004, 2067, 114.06, 1006.3684, 2066.3684, 113.2989, 1010, 2065.4, 112.132, 1014.2632, 2064.2632, 110.7621, 1020, 2062.7333, 108.9187, 1022.1579, 2062.1579, 108.2253,
                1030, 2060.0667, 105.7053, 1030, 2060, 105.7, 1030, 2050, 104.9, 1030, 2040, 104.1, 1030, 2030, 103.3, 1030, 2020, 102.5, 1030, 2010, 101.7, 1030, 2000, 100.9 }, 0, 0);
            check("valle", new[] { 1047.0, 2025 }, new double[] {
                1047, 2025, 106.2, 1044.2727, 2024.2727, 105.3236, 1040, 2023.1333, 103.9507, 1035.3, 2020, 103.136, 1030, 2016.4667, 102.2173, 1030, 2010, 101.7, 1030, 2000, 100.9 }, 0, 0);
            check("hoyo", new[] { 1055.0, 2013 }, new double[] {
                1055, 2013, 104.8, 1053.75, 2013.75, 104.375, 1050, 2016, 103.1, 1048, 2018, 102.5, 1046, 2020, 101.9, 1041.5, 2021.5, 101.15, 1040, 2022, 100.9, 1036, 2026, 100.5,
                1032, 2030, 100.1, 1030, 2030, 100 }, 31.604, 31.126);
        }

        /// <summary>Todos los triángulos de <paramref name="before"/> siguen, con los mismos vértices, en <paramref name="after"/>.</summary>
        static bool KeepsTriangles(TriMesh before, TriMesh after)
        {
            Func<TriMesh, int, string> key = (m, t) => string.Join(",", new[] { m.V[3 * t], m.V[3 * t + 1], m.V[3 * t + 2] }.OrderBy(v => v));
            var all = new HashSet<string>(Enumerable.Range(0, after.TriangleCount).Select(t => key(after, t)));
            return Enumerable.Range(0, before.TriangleCount).All(t => all.Contains(key(before, t)));
        }

        static double PlanArea(TriMesh m)
        {
            double a = 0;
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int p = m.V[3 * t], q = m.V[3 * t + 1], r = m.V[3 * t + 2];
                a += ((m.X[q] - m.X[p]) * (m.Y[r] - m.Y[p]) - (m.Y[q] - m.Y[p]) * (m.X[r] - m.X[p])) / 2;
            }
            return a;
        }

        /// <summary>La retícula de huecos.SUP: hueco de 2 × 2 celdas, hueco de un triángulo y muesca en el borde.</summary>
        static TriMesh Holed()
        {
            return Reticle(7, (c, r) => 100 + 2 * c + r + 0.3 * c * r, (c, r, h) => !(((c == 1 || c == 2) && (r == 1 || r == 2)) || (c == 4 && r == 3 && h == 0) || (c == 2 && r == 5)));
        }

        /// <summary>T4 (RF-12 a RF-16): qué es un hueco, cómo se rellena y qué pasa con las islas.</summary>
        static void TestHoleFiller()
        {
            var m = Holed();
            var holes = HoleFiller.Find(m);
            Check(holes.Count == 2 && holes.Any(h => Math.Abs(h.Area - 400) < 1e-6) && holes.Any(h => Math.Abs(h.Area - 50) < 1e-6), "2 huecos (400 y 50 m²); la muesca no cuenta (" + holes.Count + ")");
            Check(holes.All(h => !h.IsIsland), "sin islas");
            var small = HoleFiller.Nearest(m, holes, 48, 31);
            Check(Math.Abs(small.Area - 50) < 1e-6 && Math.Abs(HoleFiller.Nearest(m, holes, 15, 12).Area - 400) < 1e-6, "el hueco más cercano a un punto");
            var full = m.Clone();
            var res = HoleFiller.Fill(full, HoleFiller.Find(full));
            Check(res.Filled == 2 && res.Failed.Count == 0 && res.NewTriangles == 7 && full.TriangleCount == m.TriangleCount + 7 && full.VertexCount == m.VertexCount, "7 triángulos nuevos y ningún vértice (" + res.NewTriangles + ")");
            Check(full.Validate(false).Count == 0 && KeepsTriangles(m, full), "malla válida y los triángulos de antes intactos");
            Check(Math.Abs(PlanArea(full) - PlanArea(m) - 450) < 1e-6 && HoleFiller.Find(full).Count == 0 && full.BoundaryLoops().Count == 1, "área +450 m², sin huecos y con la muesca");

            // Hueco alargado con vértices alineados en sus lados
            var strip = Reticle(7, (c, r) => c * r, (c, r, h) => !(r == 2 && c >= 1 && c <= 4));
            var sf = strip.Clone();
            var rs = HoleFiller.Fill(sf, HoleFiller.Find(sf));
            Check(rs.Filled == 1 && rs.NewTriangles == 8 && sf.Validate(false).Count == 0 && KeepsTriangles(strip, sf), "hueco de 4 × 1 celdas: 8 triángulos (" + rs.NewTriangles + " " + string.Join(" ", rs.Failed) + ")");

            // Hueco unido a la muesca por un vértice: se rellena y desaparece la pinza
            var pin = Pinched();
            var ph = HoleFiller.Find(pin);
            Check(ph.Count == 1 && Math.Abs(ph[0].Area - 400) < 1e-6, "pinza: 1 hueco");
            HoleFiller.Fill(pin, ph);
            Check(pin.TriangleCount == 28 && pin.PinchCount == 0 && pin.Validate(false).Count == 0, "pinza rellena (" + pin.TriangleCount + " triángulos)");

            // Una zona de terreno dentro de un hueco: no se rellena
            var ring = Reticle(8, (c, r) => 1, (c, r, h) => !(c >= 1 && c <= 5 && r >= 1 && r <= 5) || (c == 3 && r == 3));
            var rr = HoleFiller.Fill(ring, HoleFiller.Find(ring));
            Check(rr.Filled == 0 && rr.Failed.Count == 1 && rr.Failed[0].Contains("dentro"), "hueco con una zona dentro (" + rr.Filled + ", " + rr.Failed.Count + ")");

            // Islas por marca en la malla
            var flagged = Holed();
            var big = HoleFiller.Find(flagged).Single(h => h.Area > 100);
            for (int i = 0; i < big.Loop.Length; i++) flagged.AddEdgeFlags(big.Loop[i], big.Loop[(i + 1) % big.Loop.Length], TriMesh.EdgeIsland);
            var fh = HoleFiller.Find(flagged);
            Check(fh.Count(h => h.IsIsland) == 1 && fh.Single(h => h.IsIsland).Area > 100, "isla reconocida por la marca");
            HoleFiller.Fill(flagged, fh.Where(h => !h.IsIsland).ToList());
            Check(HoleFiller.Find(flagged).Count == 1 && HoleFiller.Find(flagged)[0].IsIsland, "«Todos» deja la isla");
            var again = HoleFiller.Fill(flagged, HoleFiller.Find(flagged));
            Check(again.Filled == 1 && flagged.TriangleCount == m.TriangleCount + 7 && flagged.FlaggedEdgeCount == 0, "rellenada a petición, deja de ser isla");

            // Islas por polilínea: con solo las esquinas (los otros vértices del hueco caen sobre sus lados)
            Func<double, IList<IList<XYZ>>> square = off => new List<IList<XYZ>> { new List<XYZ> { new XYZ(10, 10, 0), new XYZ(30 + off, 10, 0), new XYZ(30 + off, 30, 0), new XYZ(10, 30, 0) } };
            Check(HoleFiller.Find(m, square(0)).Count(h => h.IsIsland) == 1, "isla por polilínea");
            Check(HoleFiller.Find(m, square(0.005)).All(h => !h.IsIsland), "una polilínea a 5 mm no coincide");
            Check(HoleFiller.Find(m, new List<IList<XYZ>> { new List<XYZ> { new XYZ(0, 0, 0), new XYZ(60, 0, 0), new XYZ(60, 60, 0), new XYZ(0, 60, 0) } }).All(h => !h.IsIsland), "una polilínea que rodea el hueco no es su isla");
        }

        /// <summary>T4, criterio 3: huecos.SUP rellenado como en el programa de referencia.</summary>
        static void TestHoleFillerOracle()
        {
            var before = SupFile.ReadMesh(K046("huecos.SUP")).Mesh;
            var mine = before.Clone();
            var res = HoleFiller.Fill(mine, HoleFiller.Find(mine));
            var refData = SupFile.ReadMesh(K046("huecos_relleno.SUP")).Mesh;
            Check(res.Filled == 2 && mine.TriangleCount == 68 && refData.TriangleCount == 68 && mine.VertexCount == refData.VertexCount,
                "68 triángulos y " + refData.VertexCount + " vértices: " + mine.TriangleCount + " / " + mine.VertexCount);
            Check(Enumerable.Range(0, mine.VertexCount).All(v => Enumerable.Range(0, refData.VertexCount).Any(w => Math.Abs(mine.X[v] - refData.X[w]) < 0.001 && Math.Abs(mine.Y[v] - refData.Y[w]) < 0.001 && Math.Abs(mine.Z[v] - refData.Z[w]) < 0.001)), "mismos vértices");
            Check(Math.Abs(PlanArea(mine) - PlanArea(refData)) < 1e-6 && mine.BoundaryLoops().Count == 1 && refData.BoundaryLoops().Count == 1, "misma área en planta, un solo contorno (la muesca sigue)");
            Check(KeepsTriangles(before, mine), "los 61 triángulos originales no cambian");
            int different = UnmatchedTriangles(mine.ToTin(), refData.ToTin());
            Console.WriteLine("       huecos.SUP: 61 -> 68 triángulos como el programa de referencia (" + different + " con otra diagonal)");
        }

        static bool SurfThrowsWith(Action a, string containing)
        {
            try { a(); }
            catch (SurfaceException ex) { return ex.Message.IndexOf(containing, StringComparison.OrdinalIgnoreCase) >= 0; }
            return false;
        }
    }
}
