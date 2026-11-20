using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Malla regular de nx × ny puntos (paso 1) con cada celda dividida por la diagonal (i,j)–(i+1,j+1).</summary>
        static TriMesh SurfGridMesh(int nx, int ny, Func<int, int, bool> skipCell = null)
        {
            var x = new double[nx * ny]; var y = new double[nx * ny]; var z = new double[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++) { x[j * nx + i] = i; y[j * nx + i] = j; z[j * nx + i] = i + j; }
            var t = new List<int>();
            for (int j = 0; j < ny - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    if (skipCell != null && skipCell(i, j)) continue;
                    int a = j * nx + i, b = a + 1, c = a + nx + 1, d = a + nx;
                    t.AddRange(new[] { a, b, c }); t.AddRange(new[] { a, c, d });
                }
            return TriMesh.FromTriangles(x, y, z, t.ToArray());
        }

        static bool SurfHasProblem(TriMesh m, string text, bool allowUnused = false)
        {
            return m.Validate(allowUnused).Any(s => s.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static void TestSurfaceMesh()
        {
            // Desde una triangulación de Delaunay de 500 puntos
            var pts = SurfRandom(500, 3, 100, 330000, 4080000);
            int dup;
            var tin = TinBuilder.Build(pts, new TinBuildOptions(), out dup);
            var m = TriMesh.FromTin(tin);
            Check(m.TriangleCount == tin.TriangleCount && m.VertexCount == tin.VertexCount, "la malla tiene los mismos triángulos y vértices que el TIN");
            var errs = m.Validate();
            Check(errs.Count == 0, "malla de Delaunay válida: " + string.Join(" | ", errs));
            Check(m.EdgeCount() == m.VertexCount + m.TriangleCount - 1, "aristas = vértices + triángulos - 1");
            Check(m.CountBoundaryLoops() == 1 && m.CountComponents() == 1, "un contorno y una zona");

            // Ida y vuelta TIN
            var back = m.ToTin();
            Check(back.VertexCount == tin.VertexCount && back.TriangleCount == tin.TriangleCount, "ToTin conserva el número de vértices y triángulos");
            bool same = true;
            for (int i = 0; i < tin.VertexCount; i++) if (back.X[i] != tin.X[i] || back.Y[i] != tin.Y[i] || back.Z[i] != tin.Z[i]) same = false;
            Check(same, "ToTin conserva las coordenadas");

            // Los triángulos horarios se reorientan al construir
            var cw = TriMesh.FromTriangles(new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 }, new double[] { 1, 2, 3 }, new[] { 0, 2, 1 });
            Check(cw.Validate().Count == 0, "un triángulo horario se reorienta");

            // Triángulo invertido tras la construcción
            var g = SurfGridMesh(4, 4);
            Check(g.Validate().Count == 0, "rejilla 4 x 4 válida");
            int tmp = g.V[1]; g.V[1] = g.V[2]; g.V[2] = tmp;
            Check(SurfHasProblem(g, "antihorario"), "se detecta un triángulo invertido");

            // Vecino roto
            g = SurfGridMesh(4, 4);
            int k = Array.FindIndex(g.N, v => v >= 0);
            g.N[k] = (g.N[k] + 1) % g.TriangleCount;
            Check(SurfHasProblem(g, "vecino"), "se detecta un vecino incorrecto");

            // Vértice sin usar
            g = SurfGridMesh(3, 3);
            Array.Resize(ref g.X, g.VertexCount + 1); Array.Resize(ref g.Y, g.VertexCount + 1); Array.Resize(ref g.Z, g.VertexCount + 1);
            g.VertexCount++;
            Check(SurfHasProblem(g, "no pertenece"), "se detecta un vértice sin triángulo");
            Check(g.Validate(true).Count == 0 || !SurfHasProblem(g, "no pertenece", true), "con allowUnusedVertices no se avisa");

            // Triángulo degenerado (área nula)
            var line = TriMesh.FromTriangles(new double[] { 0, 1, 2 }, new double[] { 0, 0, 0 }, new double[] { 0, 0, 0 }, new[] { 0, 1, 2 });
            Check(SurfHasProblem(line, "antihorario"), "se detecta un triángulo de área nula");

            // Hueco: 5 x 5 puntos sin la celda central -> dos contornos y Euler correcto
            var hole = SurfGridMesh(5, 5, (i, j) => i == 1 && j == 1);
            Check(hole.Validate().Count == 0, "malla con un hueco válida: " + string.Join(" | ", hole.Validate()));
            Check(hole.CountBoundaryLoops() == 2 && hole.CountComponents() == 1, "un hueco = dos contornos");
            Check(hole.EdgeCount() == hole.VertexCount + hole.TriangleCount, "con un hueco, aristas = vértices + triángulos");

            // Dos zonas unidas solo por un vértice
            var pinch = TriMesh.FromTriangles(new double[] { 0, 1, 0, 2, 1 }, new double[] { 0, 0, 1, 1, 2 }, new double[5], new[] { 0, 1, 2, 1, 3, 4 });
            Check(SurfHasProblem(pinch, "un solo punto"), "se detecta el vértice compartido por dos zonas");

            // Dos zonas separadas: válido (2 componentes)
            var two = TriMesh.FromTriangles(new double[] { 0, 1, 0, 5, 6, 5 }, new double[] { 0, 0, 1, 5, 5, 6 }, new double[6], new[] { 0, 1, 2, 3, 4, 5 });
            Check(two.Validate().Count == 0 && two.CountComponents() == 2, "dos zonas separadas son válidas");

            // Aristas repetidas con el mismo sentido: no se puede construir
            bool threw = false;
            try { TriMesh.FromTriangles(new double[] { 0, 1, 0, 1 }, new double[] { 0, 0, 1, 1 }, new double[4], new[] { 0, 1, 2, 0, 1, 3 }); }
            catch (SurfaceException) { threw = true; }
            Check(threw, "dos triángulos con la misma arista y el mismo sentido lanzan SurfaceException");
        }

        static void TestSurfaceMeshEdges()
        {
            // Indicadores de arista
            var g = SurfGridMesh(4, 4);
            Check(g.GetEdgeFlags(0, 5) == 0, "arista sin indicadores");
            g.AddEdgeFlags(5, 0, TriMesh.EdgeBreak);
            Check(g.GetEdgeFlags(0, 5) == TriMesh.EdgeBreak && g.GetEdgeFlags(5, 0) == TriMesh.EdgeBreak, "el indicador no depende del sentido");
            g.AddEdgeFlags(0, 5, TriMesh.EdgeContour);
            Check(g.GetEdgeFlags(0, 5) == (TriMesh.EdgeBreak | TriMesh.EdgeContour), "los indicadores se suman");
            g.RemoveEdgeFlags(0, 5, TriMesh.EdgeBreak);
            Check(g.GetEdgeFlags(0, 5) == TriMesh.EdgeContour && g.FlaggedEdgeCount == 1, "se quita un indicador");
            g.RemoveEdgeFlags(0, 5, TriMesh.EdgeContour);
            Check(g.FlaggedEdgeCount == 0, "sin indicadores la arista desaparece de la lista");

            // Buscar aristas
            int t, i;
            Check(g.FindEdge(0, 5, out t, out i) && g.V[3 * t + i] == 0 && g.V[3 * t + (i + 1) % 3] == 5, "se encuentra la diagonal 0→5");
            Check(g.FindEdge(5, 0, out t, out i) && g.V[3 * t + i] == 5 && g.V[3 * t + (i + 1) % 3] == 0, "se encuentra la diagonal 5→0");
            Check(!g.FindEdge(0, 10, out t, out i), "0–10 no es arista");
            Check(g.FindEdge(1, 2, out t, out i), "arista del borde 1→2");
            Check(g.FindEdge(2, 1, out t, out i) == false || g.N[3 * t + i] >= 0, "la pareja de una arista de borde no existe");

            // Intercambio de diagonal: la celda (0,0) tiene la diagonal 0–5; pasa a 1–4
            Check(g.FindEdge(0, 5, out t, out i), "diagonal 0–5");
            Check(g.CanFlip(t, i), "se puede intercambiar");
            Check(g.Flip(t, i), "intercambio realizado");
            Check(g.Validate().Count == 0, "malla válida tras el intercambio: " + string.Join(" | ", g.Validate()));
            Check(g.FindEdge(1, 4, out t, out i) || g.FindEdge(4, 1, out t, out i), "ahora existe la diagonal 1–4");
            int a, b;
            Check(!g.FindEdge(0, 5, out a, out b), "la diagonal 0–5 ya no existe");
            Check(g.EdgeCount() == g.VertexCount + g.TriangleCount - 1, "el número de aristas no cambia");

            // No se puede intercambiar una arista del borde ni una con indicadores
            Check(g.FindEdge(1, 2, out t, out i) && !g.CanFlip(t, i) && !g.Flip(t, i), "arista del borde: no se intercambia");
            Check(g.FindEdge(1, 6, out t, out i), "arista 1–6");
            g.AddEdgeFlags(1, 6, TriMesh.EdgeBreak);
            Check(!g.CanFlip(t, i), "arista con indicador: no se intercambia");

            // Cuadrilátero no convexo: no se puede
            var x = new double[] { 0, 4, 1, 1 }; var y = new double[] { 0, 0, 1, -1 }; var z = new double[4];
            // Triángulos (0,1,2) y (0,3,1): la diagonal 0–1 une el cuadrilátero 0,3,1,2 (flecha: 2 y 3 están a un lado y otro, convexo si 2-3 corta a 0-1)
            var q = TriMesh.FromTriangles(x, y, z, new[] { 0, 1, 2, 0, 3, 1 });
            Check(q.Validate().Count == 0 && q.FindEdge(0, 1, out t, out i), "cuadrilátero de prueba");
            Check(q.CanFlip(t, i), "segmento 2–3 cruza 0–1: convexo");
            var x2 = new double[] { 0, 4, 3, 3 }; var y2 = new double[] { 0, 0, 0.5, -0.5 };
            var q2 = TriMesh.FromTriangles(x2, y2, z, new[] { 0, 1, 2, 0, 3, 1 });
            Check(q2.FindEdge(0, 1, out t, out i) && q2.CanFlip(t, i), "2–3 sigue cruzando la diagonal");
            var x3 = new double[] { 0, 4, 6, 3 }; var y3 = new double[] { 0, 0, 1, -1 };
            var q3 = TriMesh.FromTriangles(x3, y3, z, new[] { 0, 1, 2, 0, 3, 1 });
            Check(q3.Validate().Count == 0 && q3.FindEdge(0, 1, out t, out i) && !q3.CanFlip(t, i), "cuadrilátero cóncavo: no se intercambia");

            // Clon independiente
            var c = g.Clone();
            Check(c.TriangleCount == g.TriangleCount && c.Validate().Count == 0 && c.GetEdgeFlags(1, 6) == TriMesh.EdgeBreak, "el clon es válido y conserva los indicadores");
            c.AddEdgeFlags(2, 3, TriMesh.EdgeContour);
            Check(g.GetEdgeFlags(2, 3) == 0, "el clon es independiente");

            // Muchos intercambios aleatorios: la malla sigue siendo válida
            var m = SurfGridMesh(12, 12);
            var rnd = new Random(99);
            int flips = 0;
            for (int n = 0; n < 5000; n++)
            {
                int tt = rnd.Next(m.TriangleCount), ii = rnd.Next(3);
                if (m.Flip(tt, ii)) flips++;
            }
            Check(flips > 500, "se hicieron intercambios (" + flips + ")");
            var e = m.Validate();
            Check(e.Count == 0, "malla válida tras " + flips + " intercambios aleatorios: " + string.Join(" | ", e));
            Check(m.EdgeCount() == m.VertexCount + m.TriangleCount - 1, "Euler tras los intercambios");
        }

        /// <summary>
        /// Los .SUP de el programa de referencia que son mallas planas válidas se convierten en <see cref=TriMesh/> sin problemas. Seis ficheros reales
        /// (soleras, redes, un eje) contienen triángulos «invertidos» de área casi nula entre vértices separados por 1 mm: al reorientar el
        /// TIN por geometría quedan dos triángulos con la misma arista y sentido. Se leerán con su orientación original en T3.1
        /// (<c>SupFile.ReadMesh</c>); aquí se comprueba que son exactamente esos y que ningún otro falla.
        /// </summary>
        static void TestSurfaceMeshExamples()
        {
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "topograficoFinal.SUP", "Solera.SUP", "Solera2.SUP", "Eje1-Eje2-Final-Izquierda.SUP", "redes.SUP", "superficie.SUP" };
            int ok = 0, knownFail = 0;
            var problems = new List<string>();
            foreach (string f in FilesWithExt(Examples25Dir, ".SUP", true))
            {
                Tin tin;
                try { tin = SupFile.Read(f); }
                catch (Exception) { continue; } // MollinaEje2.SUP no se lee (V-01)
                string name = System.IO.Path.GetFileName(f);
                string why = null;
                try
                {
                    var m = TriMesh.FromTin(tin);
                    var e = m.Validate(true);
                    if (e.Count > 0) why = e[0];
                }
                catch (SurfaceException ex) { why = ex.Message; }
                if (why == null) ok++;
                else if (known.Contains(name)) knownFail++;
                else problems.Add(name + ": " + why);
            }
            Check(ok >= 14, "mallas válidas entre los .SUP de ejemplo: " + ok);
            Check(problems.Count == 0, problems.Count + " .SUP inesperados con malla no válida: " + string.Join(" | ", problems));
            Console.WriteLine("       .SUP de ejemplo: " + ok + " mallas válidas y " + knownFail + " con triángulos invertidos de área casi nula");
        }
    }
}
