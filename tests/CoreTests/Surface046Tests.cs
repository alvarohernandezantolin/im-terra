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
                var ref = SupFile.Read(K046(k.Item1 + ".SUP"));
                // el programa de referencia deja algún nodo suelto (en p5_contorno, uno dentro del contorno sin celda completa); IM-Terra no lo guarda
                int used = ref.T.Distinct().Count();
                Check(mine.TriangleCount == ref.TriangleCount && mine.VertexCount == used && ref.VertexCount - used <= 1,
                    k.Item1 + ": " + mine.TriangleCount + " triángulos y " + mine.VertexCount + " vértices (el programa de referencia " + ref.TriangleCount + " y " + used + " usados de " + ref.VertexCount + ")");
                int missing = UnmatchedTriangles(mine, ref);
                Check(missing == 0, k.Item1 + ": " + missing + " triángulos distintos de los de el programa de referencia");
                Check(GridTriangulation.Count(grid, k.Item3).Triangles == ref.TriangleCount, k.Item1 + ": el recuento previo es el de lo creado");
                Console.WriteLine("       " + k.Item1 + ": " + mine.TriangleCount + " triángulos iguales a los de el programa de referencia");
            }
        }

        static bool SurfThrowsWith(Action a, string containing)
        {
            try { a(); }
            catch (SurfaceException ex) { return ex.Message.IndexOf(containing, StringComparison.OrdinalIgnoreCase) >= 0; }
            return false;
        }
    }
}
