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

        static bool SurfThrowsWith(Action a, string containing)
        {
            try { a(); }
            catch (SurfaceException ex) { return ex.Message.IndexOf(containing, StringComparison.OrdinalIgnoreCase) >= 0; }
            return false;
        }
    }
}
