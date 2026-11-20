using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static double SurfPolyArea(List<XYZ> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var u = p[i]; var v = p[(i + 1) % p.Count];
                a += (u.X - p[0].X) * (v.Y - p[0].Y) - (v.X - p[0].X) * (u.Y - p[0].Y);
            }
            return a / 2;
        }

        static void TestSurfaceOutline()
        {
            // Rejilla 4 x 4: 12 vértices en el contorno, antihorario, área 9
            var g = SurfGridMesh(4, 4);
            var o = ContourFinder.Find(g);
            Check(o.Outer.Count == 1 && o.Holes.Count == 0 && o.Outer[0].Count == 12, "rejilla 4 x 4: un contorno de 12 vértices (" + (o.Outer.Count > 0 ? o.Outer[0].Count : 0) + ")");
            Check(Math.Abs(SurfPolyArea(o.Outer[0]) - 9) < 1e-12, "contorno antihorario de área 9 (" + SurfPolyArea(o.Outer[0]) + ")");
            Check(o.Outer[0][0].X == 0 && o.Outer[0][0].Y == 0 && o.Outer[0][0].Z == 0, "empieza en el vértice 0");
            Check(o.Outer[0].All(p => p.Z == p.X + p.Y), "cada vértice conserva su cota");

            // Con un hueco: contorno exterior y hueco horario
            var hole = SurfGridMesh(5, 5, (i, j) => i == 1 && j == 1);
            o = ContourFinder.Find(hole);
            Check(o.Outer.Count == 1 && o.Holes.Count == 1, "malla con hueco: un contorno y un hueco");
            Check(Math.Abs(SurfPolyArea(o.Outer[0]) - 16) < 1e-12 && Math.Abs(SurfPolyArea(o.Holes[0]) + 1) < 1e-12, "áreas 16 y -1 (" + SurfPolyArea(o.Outer[0]) + ", " + SurfPolyArea(o.Holes[0]) + ")");
            Check(Math.Abs(SurfArea(hole) - (SurfPolyArea(o.Outer[0]) + SurfPolyArea(o.Holes[0]))) < 1e-12, "área de la malla = área exterior - área del hueco");

            // Dos zonas separadas: dos contornos exteriores
            var two = TriMesh.FromTriangles(new double[] { 0, 1, 0, 5, 6, 5 }, new double[] { 0, 0, 1, 5, 5, 6 }, new double[6], new[] { 0, 1, 2, 3, 4, 5 });
            o = ContourFinder.Find(two);
            Check(o.Outer.Count == 2 && o.Holes.Count == 0, "dos zonas: dos contornos exteriores");

            // Superficie sin triángulos
            Check(SurfThrows(() => ContourFinder.Find(TriMesh.FromTriangles(new double[0], new double[0], new double[0], new int[0]))), "malla vacía: error");

            // Coordenadas UTM grandes: el área no pierde precisión
            var pts = SurfPlane(200, 3, 330000, 4080000);
            var r = SurfaceBuilder.Build(pts, null);
            o = ContourFinder.Find(r.Mesh);
            Check(o.Outer.Count == 1 && Math.Abs(SurfPolyArea(o.Outer[0]) - 10000) < 1e-6, "cuadrado UTM de 100 x 100: área " + SurfPolyArea(o.Outer[0]));
        }

        /// <summary>
        /// «Hallar Contorno» de el programa de referencia sobre la superficie de prueba_rotura dio una polilínea 3D cerrada de 19 vértices (incluye el
        /// extremo de la rotura (254, 280, 47)); la superficie de prueba_puntos sola tiene 22 en el borde. Y el contorno de los .SUP de
        /// ejemplo cierra el área de la malla.
        /// </summary>
        static void TestSurfaceOutlinePuntos()
        {
            var src = SupFile.Read(Pruebas25("prueba_rotura.SUP"));
            var m = TriMesh.FromTin(src);
            var o = ContourFinder.Find(m);
            Check(o.Outer.Count == 1 && o.Holes.Count == 0, "prueba_rotura: un contorno");
            Check(o.Outer[0].Count == 19, "prueba_rotura: 19 vértices, como el programa de referencia (" + o.Outer[0].Count + ")");
            Check(o.Outer[0].Any(p => p.X == 254 && p.Y == 280 && p.Z == 47), "el contorno incluye el extremo de la rotura (254, 280, 47)");
            Check(Math.Abs(SurfPolyArea(o.Outer[0]) - SurfArea(m)) < 1e-6, "el área del contorno es la de la malla");

            // La superficie de IM-Terra con los mismos puntos y roturas tiene el mismo contorno que la de el programa de referencia
            var pts = new List<XYZ>();
            var p101 = SupFile.Read(Pruebas25("prueba_puntos.SUP"));
            for (int i = 0; i < p101.VertexCount; i++) pts.Add(new XYZ(p101.X[i], p101.Y[i], p101.Z[i]));
            var r2d = SurfLine(false, 254, 280, 47, 266, 280, 47);
            var r3d = SurfLine(false, 257.836, 264.781, 46.57, 258.914, 274.491, 46.76, 260.736, 284.925, 47.13, 262.893, 293.434, 47.43);
            var mine = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = new List<SurfaceBreakline> { r2d, r3d }, MaxEdgeLength = 50 }).Mesh;
            var mo = ContourFinder.Find(mine);
            var a1 = new HashSet<string>(o.Outer[0].Select(p => p.X.ToString("0.000") + "," + p.Y.ToString("0.000") + "," + p.Z.ToString("0.000")));
            var a2 = new HashSet<string>(mo.Outer[0].Select(p => p.X.ToString("0.000") + "," + p.Y.ToString("0.000") + "," + p.Z.ToString("0.000")));
            Check(a1.SetEquals(a2), "el contorno de IM-Terra coincide con el de el programa de referencia (" + a2.Count + " frente a " + a1.Count + " vértices)");
            var plain = TriMesh.FromTin(p101);
            Check(ContourFinder.Find(plain).Outer[0].Count == 22, "prueba_puntos sola: 22 vértices en el borde");
            Console.WriteLine("       contorno de prueba_rotura: " + o.Outer[0].Count + " vértices, área " + SurfArea(m).ToString("0.000"));

            int checkedFiles = 0;
            foreach (string f in FilesWithExt(Examples25Dir, ".SUP", true))
            {
                Tin t;
                try { t = SupFile.Read(f); } catch (Exception) { continue; }
                TriMesh mm;
                try { mm = TriMesh.FromTin(t); } catch (SurfaceException) { continue; }
                if (mm.Validate(true).Count > 0) continue;
                var oo = ContourFinder.Find(mm);
                double outerArea = oo.Outer.Sum(p => SurfPolyArea(p)), holeArea = oo.Holes.Sum(p => SurfPolyArea(p));
                Check(Math.Abs(SurfArea(mm) - (outerArea + holeArea)) < 1e-6 * Math.Max(1, SurfArea(mm)), System.IO.Path.GetFileName(f) + ": área de la malla = contorno - huecos (" + SurfArea(mm) + " frente a " + (outerArea + holeArea) + ")");
                checkedFiles++;
            }
            Check(checkedFiles >= 10, "se comprobaron al menos 10 .SUP de ejemplo (" + checkedFiles + ")");
        }
    }
}
