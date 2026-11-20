using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Nube aleatoria en un cuadrado de lado 100 con una cota que es un plano (z = x + 2y), para comprobar interpolaciones exactas.</summary>
        static List<XYZ> SurfPlane(int n, int seed, double ox, double oy)
        {
            var rnd = new Random(seed);
            var l = new List<XYZ>();
            // las cuatro esquinas aseguran que la envolvente cubre todo el cuadrado
            foreach (var c in new[] { new[] { 0.0, 0 }, new[] { 100.0, 0 }, new[] { 100.0, 100 }, new[] { 0.0, 100 } })
                l.Add(new XYZ(ox + c[0], oy + c[1], c[0] + 2 * c[1]));
            for (int i = 0; i < n; i++)
            {
                double x = rnd.NextDouble() * 100, y = rnd.NextDouble() * 100;
                l.Add(new XYZ(ox + x, oy + y, x + 2 * y));
            }
            return l;
        }

        static double SurfArea(TriMesh m)
        {
            double a = 0;
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int p = m.V[3 * t], q = m.V[3 * t + 1], r = m.V[3 * t + 2];
                a += ((m.X[q] - m.X[p]) * (m.Y[r] - m.Y[p]) - (m.Y[q] - m.Y[p]) * (m.X[r] - m.X[p])) / 2;
            }
            return a;
        }

        static SurfaceBreakline SurfPoly(params double[] xy)
        {
            var l = new SurfaceBreakline { Closed = true };
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Points.Add(new XYZ(xy[i], xy[i + 1], double.NaN));
            return l;
        }

        static bool SurfInPoly(IList<double> poly, double x, double y)
        {
            bool inside = false;
            int n = poly.Count / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = poly[2 * i], yi = poly[2 * i + 1], xj = poly[2 * j], yj = poly[2 * j + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        static void TestSurfaceContourIslands()
        {
            double ox = 330000, oy = 4080000;
            var pts = SurfPlane(500, 31, ox, oy);
            Func<double, double, double> X = (x, y) => ox + x;
            Func<double, double, double> Y = (x, y) => oy + y;
            Func<double[], double[]> shift = p => p.Select((v, i) => v + (i % 2 == 0 ? ox : oy)).ToArray();

            // Sin contorno ni islas: referencia
            var full = SurfaceBuilder.Build(pts, null);
            double fullArea = SurfArea(full.Mesh);
            Check(Math.Abs(fullArea - 10000) < 1e-6, "la nube cubre el cuadrado de 100 x 100: área " + fullArea);

            // Contorno cuadrado: el área es la del polígono y todo queda dentro
            var sq = shift(new double[] { 20, 20, 80, 20, 80, 80, 20, 80 });
            var r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq) } });
            Check(Math.Abs(SurfArea(r.Mesh) - 3600) < 1e-6, "contorno cuadrado: área 3600 (" + SurfArea(r.Mesh) + ")");
            Check(r.Mesh.Validate().Count == 0, "malla válida con contorno: " + string.Join(" | ", r.Mesh.Validate()));
            Check(r.RemovedOutsideContour > 0 && r.RemovedInIslands == 0, "triángulos descartados fuera del contorno: " + r.RemovedOutsideContour);
            bool allInside = true;
            for (int t = 0; t < r.Mesh.TriangleCount; t++)
            {
                double cx = (r.Mesh.X[r.Mesh.V[3 * t]] + r.Mesh.X[r.Mesh.V[3 * t + 1]] + r.Mesh.X[r.Mesh.V[3 * t + 2]]) / 3;
                double cy = (r.Mesh.Y[r.Mesh.V[3 * t]] + r.Mesh.Y[r.Mesh.V[3 * t + 1]] + r.Mesh.Y[r.Mesh.V[3 * t + 2]]) / 3;
                if (!SurfInPoly(sq, cx, cy)) allInside = false;
            }
            Check(allInside, "todos los triángulos quedan dentro del contorno");
            Check(r.Mesh.CountBoundaryLoops() == 1, "un único contorno");
            bool contourOnBorder = true;
            foreach (var e in r.Mesh.FlaggedEdges())
            {
                int t, i;
                if ((e[2] & TriMesh.EdgeContour) != 0 && (!(r.Mesh.FindEdge(e[0], e[1], out t, out i) || r.Mesh.FindEdge(e[1], e[0], out t, out i)) || r.Mesh.N[3 * t + i] >= 0)) contourOnBorder = false;
            }
            Check(contourOnBorder, "las aristas de contorno son el borde de la malla");
            int c0 = SurfVertexAt(r.Mesh, X(20, 20), Y(20, 20));
            Check(c0 >= 0 && Math.Abs(r.Mesh.Z[c0] - (20 + 2 * 20)) < 1e-6, "el vértice del contorno toma la cota de la superficie de los puntos (60): " + (c0 >= 0 ? r.Mesh.Z[c0].ToString() : "no existe"));
            Check(r.Mesh.EdgeCount() == r.Mesh.VertexCount + r.Mesh.TriangleCount - 1, "Euler con contorno");

            // Contorno cóncavo en L: 100 x 100 menos un cuadrado de 40 x 40 -> área 60*60 - 25*25... L = (10,10)-(90,10)-(90,40)-(40,40)-(40,90)-(10,90)
            var el = shift(new double[] { 10, 10, 90, 10, 90, 40, 40, 40, 40, 90, 10, 90 });
            double areaL = 80 * 30 + 30 * 50;
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(el) } });
            Check(Math.Abs(SurfArea(r.Mesh) - areaL) < 1e-6 && r.Mesh.Validate().Count == 0, "contorno en L: área " + areaL + " (" + SurfArea(r.Mesh) + ")");

            // Isla dentro del contorno
            var isl = shift(new double[] { 40, 40, 60, 40, 60, 60, 40, 60 });
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq) }, Islands = new[] { SurfPoly(isl) } });
            Check(Math.Abs(SurfArea(r.Mesh) - (3600 - 400)) < 1e-6, "contorno con isla: área 3200 (" + SurfArea(r.Mesh) + ")");
            Check(r.Mesh.Validate().Count == 0 && r.Mesh.CountBoundaryLoops() == 2 && r.RemovedInIslands > 0, "malla válida con un hueco: " + string.Join(" | ", r.Mesh.Validate()));
            Check(r.Mesh.EdgeCount() == r.Mesh.VertexCount + r.Mesh.TriangleCount, "Euler con un hueco: aristas = vértices + triángulos");

            // Islas que se solapan: se tratan como una (unión 1025)
            var ia = shift(new double[] { 30, 30, 55, 30, 55, 50, 30, 50 });
            var ib = shift(new double[] { 45, 40, 70, 40, 70, 65, 45, 65 });
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq) }, Islands = new[] { SurfPoly(ia), SurfPoly(ib) } });
            // La isla B sobresale del cuadrado (hasta 70 en x, dentro; hasta 65 en y, dentro): todo dentro del contorno
            Check(Math.Abs(SurfArea(r.Mesh) - (3600 - 1025)) < 1e-6, "dos islas solapadas: área 3600 - 1025 (" + SurfArea(r.Mesh) + ")");
            Check(r.Mesh.Validate().Count == 0, "malla válida con islas solapadas: " + string.Join(" | ", r.Mesh.Validate()));

            // Isla fuera del contorno: aviso y sin efecto
            var far = shift(new double[] { 85, 85, 95, 85, 95, 95, 85, 95 });
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq) }, Islands = new[] { SurfPoly(far) } });
            Check(Math.Abs(SurfArea(r.Mesh) - 3600) < 1e-6 && r.Warnings.Any(w => w.Contains("fuera del contorno")), "isla fuera del contorno: aviso y área 3600");

            // Isla sin contorno: se resta de la superficie completa
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Islands = new[] { SurfPoly(isl) } });
            Check(Math.Abs(SurfArea(r.Mesh) - (10000 - 400)) < 1e-6 && r.Mesh.Validate().Count == 0, "isla sin contorno: área 9600 (" + SurfArea(r.Mesh) + ")");

            // Roturas dentro del contorno y que lo cruzan
            var brk = SurfLine(false, X(10, 50), Y(10, 50), 0, X(50, 50), Y(50, 50), 0, X(90, 50), Y(90, 50), 0);
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq) }, Breaklines = new[] { brk } });
            Check(Math.Abs(SurfArea(r.Mesh) - 3600) < 1e-6 && r.Mesh.Validate().Count == 0, "contorno cruzado por una rotura: área 3600 y malla válida");
            Check(r.Crossings.Count == 0 || r.Crossings.Count == 2, "cruces del contorno con la rotura: " + r.Crossings.Count);
            Check(r.Mesh.FlaggedEdges().Any(e => (e[2] & TriMesh.EdgeBreak) != 0), "quedan aristas de rotura dentro del contorno");

            // Contorno que sale de la nube por un lado: se avisa y se descartan los triángulos que usan vértices fuera de la nube
            var partial = shift(new double[] { 50, 20, 150, 20, 150, 80, 50, 80 });
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(partial) } });
            double ap = SurfArea(r.Mesh);
            Check(ap > 0 && ap <= 3000 + 1e-6 && r.Mesh.Validate().Count == 0, "contorno que sale de la nube: superficie válida de área ≤ 3000 (" + ap + ")");
            Check(r.Warnings.Any(w => w.Contains("fuera de la nube")), "aviso de vértices del contorno fuera de la nube");

            // Errores
            Check(SurfThrows(() => SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(shift(new double[] { 200, 200, 300, 200, 300, 300 })) } })), "contorno fuera de la nube: error (no queda ningún triángulo)");
            string msg = null;
            try { SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq), SurfPoly(isl) } }); } catch (SurfaceException ex) { msg = ex.Message; }
            Check(msg != null && msg.Contains("2 líneas de contorno"), "dos contornos: error con el recuento (" + msg + ")");
            var open = new SurfaceBreakline();
            open.Points.Add(new XYZ(ox + 20, oy + 20, double.NaN)); open.Points.Add(new XYZ(ox + 80, oy + 20, double.NaN)); open.Points.Add(new XYZ(ox + 80, oy + 80, double.NaN));
            Check(SurfThrows(() => SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { open } })), "contorno abierto: error");
            Check(SurfThrows(() => SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Islands = new[] { open } })), "isla abierta: error");
            var closedByPoints = new SurfaceBreakline();
            foreach (var p in new[] { new[] { 20.0, 20 }, new[] { 80.0, 20 }, new[] { 80.0, 80 }, new[] { 20.0, 80 }, new[] { 20.0, 20 } }) closedByPoints.Points.Add(new XYZ(ox + p[0], oy + p[1], double.NaN));
            r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { closedByPoints } });
            Check(Math.Abs(SurfArea(r.Mesh) - 3600) < 1e-6, "contorno cerrado repitiendo el primer vértice: área 3600");
            Check(SurfThrows(() => SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(ox + 1, oy + 1, ox + 2, oy + 2) } })), "contorno de 2 vértices: error");
        }
    }
}
