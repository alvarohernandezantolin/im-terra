using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Spec 021, RF-8 y RF-19: filtrar por distancia mínima.</summary>
        static void TestFilter()
        {
            // Oráculo p1: 0,5 m en 2D sobre Demo1 (101 puntos) → «101 puntos, 4 eliminados, 97 válidos»; se pierden 99, 96, 94 y 92
            var demo = ReadPointDump(P021("p0_demo1.txt"));
            Check(demo.Count == 101, "Demo1 trae 101 puntos");
            var r = PointFilter.Apply(demo, new FilterOptions { MinDistance = 0.5 });
            Check(r.Summary == "101 puntos, 4 eliminados, 97 válidos" && r.Info[0] == r.Summary, "resumen como el programa de referencia: " + r.Summary);
            Check(NameList(r.Erased) == "92,94,96,99" && r.Modified.Count == 0, "eliminados: " + NameList(r.Erased));
            CheckAgainstDump(ApplyResult(demo, r), P021("p1_filtro_2d_0.5.txt"), "puntos que quedan (p1)");
            Check(demo.Count == 101, "la entrada no cambia");

            // Rejilla de 20 m con Z variable (plano_prueba): 3D con 20,05 m (p17e)
            var plano = ReadPointDump(P021("p16a_plano.txt"));
            Check(plano.Count == 36, "plano_prueba trae 36 puntos");
            var r3 = PointFilter.Apply(plano, new FilterOptions { MinDistance = 20.05, Use3D = true, MoveToLayer = "ALB" });
            Check(r3.Summary == "36 puntos, 18 eliminados, 18 válidos" && r3.Erased.Count == 0 && r3.Modified.Count == 18 && r3.Layers.Count == 1, "3D «mover a capa»: " + r3.Summary);
            var e17 = ReadPointDump(P021("p17e_filtro3d_capa.txt"));
            var moved = ApplyResult(plano, r3);
            foreach (var e in e17)
                Check(moved.First(p => p.Name == e.Name).Layer == e.Layer, "p17e: el punto " + e.Name + " debería estar en " + e.Layer);
            Check(NameList(r3.Modified) == "7,8,9,10,11,12,19,20,21,22,23,24,31,32,33,34,35,36", "los vecinos en Y (distancia 3D 20,025) son los que sobran");
            // En 2D con la misma distancia sobrevive un tablero de ajedrez y sobra el punto 2 (vecino en X)
            var r2 = PointFilter.Apply(plano, new FilterOptions { MinDistance = 20.05 });
            Check(r2.Removed == 18 && r2.Erased.Any(p => p.Name == "2") && !r3.Modified.Any(p => p.Name == "2"), "2D frente a 3D: el punto 2 sobra solo en 2D");
            // Sin cota en alguno de los dos puntos, la distancia es en planta
            var nz = new List<EditPoint> { EP("1", 0, 0, 0), EP("2", 1, 0, double.NaN), EP("3", 5, 0, 0) };
            Check(PointFilter.Apply(nz, new FilterOptions { MinDistance = 2, Use3D = true }).Removed == 1, "3D con un punto sin cota usa la planta");
            Check(PointFilter.Apply(new[] { EP("1", 0, 0, 0), EP("2", 1, 0, 5) }, new FilterOptions { MinDistance = 2, Use3D = true }).Removed == 0, "3D: la cota los separa");
            Check(PointFilter.Apply(new[] { EP("1", 0, 0, 0), EP("2", 1, 0, 5) }, new FilterOptions { MinDistance = 2 }).Removed == 1, "2D: la cota no cuenta");

            // En cadena (A–B y B–C cerca, A–C no): se conserva el menor número y el siguiente que no choca con un conservado
            var chain = new List<EditPoint> { EP("1", 0, 0, 0), EP("2", 0.4, 0, 0), EP("3", 0.8, 0, 0), EP("4", 1.2, 0, 0) };
            var rc = PointFilter.Apply(chain, new FilterOptions { MinDistance = 0.5 });
            Check(NameList(rc.Erased) == "2,4" && rc.Valid == 2, "cadena: " + NameList(rc.Erased));
            // El número menor gana aunque venga después en la lista
            var rev = new List<EditPoint> { EP("9", 0, 0, 0), EP("3", 0.1, 0, 0) };
            Check(NameList(PointFilter.Apply(rev, new FilterOptions { MinDistance = 1 }).Erased) == "9", "se conserva el de menor número");
            // Idénticos, distancia exacta y distancia grande
            Check(PointFilter.Apply(new[] { EP("1", 3, 3, 3), EP("2", 3, 3, 3) }, new FilterOptions { MinDistance = 0.001 }).Removed == 1, "puntos idénticos");
            Check(PointFilter.Apply(new[] { EP("1", 0, 0, 0), EP("2", 1, 0, 0) }, new FilterOptions { MinDistance = 1 }).Removed == 0, "a una distancia justo igual a la mínima se conservan");
            Check(PointFilter.Apply(chain, new FilterOptions { MinDistance = 1e6 }).Valid == 1, "distancia enorme: queda uno");
            Check(PointFilter.Apply(new[] { EP("1", -0.2, -0.2, 0), EP("2", 0.2, 0.2, 0) }, new FilterOptions { MinDistance = 1 }).Removed == 1, "vecinos a ambos lados de una línea de celdas (coordenadas negativas)");

            // Mover a capa: los que ya están en ella no entran en Modified pero cuentan como sobrantes
            var pl = new List<EditPoint> { EP("1", 0, 0, 0), EP("2", 0, 0, 0, "", "ALB"), EP("3", 0, 0, 0, "", "PUNTOS") };
            var rl = PointFilter.Apply(pl, new FilterOptions { MinDistance = 1, MoveToLayer = "ALB" });
            Check(rl.Removed == 2 && rl.Modified.Count == 1 && rl.Modified[0].Name == "3" && rl.Erased.Count == 0, "mover a capa");

            // Sin distancia o con una no válida: avisa y no toca nada
            foreach (double bad in new[] { 0, -1, double.NaN })
            {
                var rz = PointFilter.Apply(chain, new FilterOptions { MinDistance = bad });
                Check(rz.IsEmpty && rz.Warnings.Count == 1 && rz.Valid == 4 && rz.Removed == 0, "distancia " + bad + " no válida");
            }
            Check(PointFilter.Apply(new EditPoint[0], new FilterOptions { MinDistance = 1 }).Summary == "0 puntos, 0 eliminados, 0 válidos", "sin puntos");

            // Frente a la comparación de todos con todos
            var rnd = new Random(21);
            var cloud = new List<EditPoint>();
            for (int i = 1; i <= 3000; i++) cloud.Add(EP(i.ToString(), rnd.NextDouble() * 200 - 100, rnd.NextDouble() * 200 - 100, rnd.NextDouble() * 20));
            foreach (bool d3 in new[] { false, true })
            {
                var fast = PointFilter.Apply(cloud, new FilterOptions { MinDistance = 3, Use3D = d3 });
                var keep = new List<EditPoint>();
                foreach (var p in PointNames.Sort(cloud))
                {
                    bool near = keep.Any(q => { double dx = p.X - q.X, dy = p.Y - q.Y, dz = d3 ? p.Z - q.Z : 0; return dx * dx + dy * dy + dz * dz < 9; });
                    if (!near) keep.Add(p);
                }
                Check(fast.Valid == keep.Count && fast.Removed == cloud.Count - keep.Count, "rejilla = todos con todos (" + (d3 ? "3D" : "2D") + "): " + fast.Valid + " frente a " + keep.Count);
            }

            // Rendimiento: 50.000 puntos
            var big = new List<EditPoint>(50000);
            for (int i = 1; i <= 50000; i++) big.Add(EP(i.ToString(), rnd.NextDouble() * 2000, rnd.NextDouble() * 2000, rnd.NextDouble() * 50));
            var sw = Stopwatch.StartNew();
            var rb = PointFilter.Apply(big, new FilterOptions { MinDistance = 2 });
            sw.Stop();
            Console.WriteLine("       50.000 puntos filtrados a 2 m en {0} ms ({1})", sw.ElapsedMilliseconds, rb.Summary);
            Check(sw.ElapsedMilliseconds < 1000 && rb.Removed > 0, "50.000 puntos en menos de 1 s (" + sw.ElapsedMilliseconds + " ms)");
        }
    }
}
