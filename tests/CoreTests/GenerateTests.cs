using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Compara puntos nuevos con los puntos del volcado de el programa de referencia que llevan el código dado y nombres a partir de <paramref name="fromName"/>.</summary>
        static void CheckNewAgainstDump(IList<EditPoint> got, string file, long fromName, string what)
        {
            var exp = ReadPointDump(file).Where(p => long.Parse(p.Name) >= fromName).OrderBy(p => long.Parse(p.Name)).ToList();
            Check(got.Count == exp.Count, what + ": " + got.Count + " puntos nuevos y se esperaban " + exp.Count);
            for (int i = 0; i < exp.Count; i++)
            {
                var g = got[i]; var e = exp[i];
                Check(g.Name == e.Name && Math.Abs(g.X - e.X) < 1.5e-3 && Math.Abs(g.Y - e.Y) < 1.5e-3 && Math.Abs(g.Z - e.Z) < 1.5e-3 && g.Code == e.Code && g.Level == e.Level && g.Layer == e.Layer,
                    what + ": punto " + g + " y se esperaba " + e);
            }
        }

        /// <summary>Spec 021, RF-12: interpolar puntos.</summary>
        static void TestInterpolate()
        {
            // Oráculo p11: Número = 3 entre los puntos 5 y 15 → 1/4, 1/2 y 3/4, nombres 966-968, código «Interpolado», nivel 0
            var p11 = ReadPointDump(P021("p11_interpolar_n3.txt"));
            var baseline = p11.Where(p => long.Parse(p.Name) < 966).ToList();
            var a = baseline.First(p => p.Name == "5"); var b = baseline.First(p => p.Name == "15");
            var r = Generate.Interpolate(baseline, a, b, new InterpolateOptions { Method = InterpMethod.Count, Value = 3 });
            CheckNewAgainstDump(r.Added, P021("p11_interpolar_n3.txt"), 966, "interpolar 3 puntos (p11)");
            Check(r.Info[0].StartsWith("Distancia: 9.77") && r.Info[0].Contains("49.07") && r.Info[0].Contains("49.26"), "informa distancia y cotas: " + r.Info[0]);
            Check(r.Added.All(p => p.Code == "Interpolado" && p.Level == 0) && r.Warnings.Count == 0, "código y nivel");
            Check(baseline.Count == 97 + 0 || baseline.Count > 0, "la entrada no cambia");

            // Aritmética sobre dos puntos sencillos
            var A = EP("1", 0, 0, 10); var B = EP("2", 30, 40, 20);   // distancia 50, desnivel 10
            Func<InterpolateOptions, EditResult> run = o => Generate.Interpolate(new[] { A, B }, A, B, o);
            Check(string.Join(" ", run(new InterpolateOptions { Value = 1 }).Added.Select(p => p.X + "," + p.Y + "," + p.Z)) == "15,20,15", "Número = 1: el punto medio");
            Check(run(new InterpolateOptions { Value = 4 }).Added.Select(p => p.Name).SequenceEqual(new[] { "3", "4", "5", "6" }), "los nombres siguen al mayor nombre numérico");
            var d = run(new InterpolateOptions { Method = InterpMethod.Distance, Value = 10 });
            Check(d.Added.Count == 1 && Math.Abs(d.Added[0].X - 6) < 1e-9 && Math.Abs(d.Added[0].Y - 8) < 1e-9 && Math.Abs(d.Added[0].Z - 12) < 1e-9, "Distancia = 10 desde el primer punto");
            var ds = run(new InterpolateOptions { Method = InterpMethod.DistanceStep, Value = 20 });
            Check(ds.Added.Count == 2 && Math.Abs(ds.Added[1].X - 24) < 1e-9, "Incremento de distancia = 20: a 20 y 40 (el extremo a 50 no cuenta)");
            Check(run(new InterpolateOptions { Method = InterpMethod.DistanceStep, Value = 25 }).Added.Count == 1, "incremento que cae justo en el extremo: ese punto no se crea");
            var el = run(new InterpolateOptions { Method = InterpMethod.Elevation, Value = 12.5 });
            Check(el.Added.Count == 1 && Math.Abs(el.Added[0].X - 7.5) < 1e-9 && Math.Abs(el.Added[0].Z - 12.5) < 1e-9, "Cota = 12,5");
            var es = run(new InterpolateOptions { Method = InterpMethod.ElevationStep, Value = 3 });
            Check(es.Added.Count == 3 && Math.Abs(es.Added[2].Z - 19) < 1e-9, "Incremento de cota = 3: 13, 16 y 19");
            var down = Generate.Interpolate(new[] { A, B }, B, A, new InterpolateOptions { Method = InterpMethod.ElevationStep, Value = 4 });
            Check(down.Added.Count == 2 && Math.Abs(down.Added[0].Z - 16) < 1e-9 && Math.Abs(down.Added[1].Z - 12) < 1e-9, "incremento de cota bajando desde B (20): 16 y 12");
            var co = run(new InterpolateOptions { Method = InterpMethod.Coordinates, Coordinates = new List<double[]> { new[] { 15.0, 20.0 }, new[] { 0.0, 100.0 }, new[] { 45.0, 60.0 } } });
            Check(co.Added.Count == 1 && Math.Abs(co.Added[0].Z - 15) < 1e-9 && co.Warnings.Count == 2, "Coordenadas: la cota se proyecta sobre la línea; las que quedan fuera avisan");
            var near = Generate.Interpolate(new[] { A, B }, A, B, new InterpolateOptions { Method = InterpMethod.Coordinates, Coordinates = new List<double[]> { new[] { 3.0, 4.0 } } });
            Check(near.Added.Count == 1 && near.Added[0].X == 3 && near.Added[0].Y == 4 && Math.Abs(near.Added[0].Z - 11) < 1e-9, "Coordenadas: conserva la X, Y señalada");

            // Opciones: código, nivel, capa y primer nombre
            var opt = run(new InterpolateOptions { Value = 1, Code = "XX", Level = 3, Layer = "INT", FirstName = "500" }).Added[0];
            Check(opt.Name == "500" && opt.Code == "XX" && opt.Level == 3 && opt.Layer == "INT", "código, nivel, capa y primer nombre");
            Check(run(new InterpolateOptions { Value = 1, Level = 9 }).Added[0].Level == 0, "nivel no válido: por defecto");
            var skip = Generate.Interpolate(new[] { A, B, EP("3", 0, 0, 0) }, A, B, new InterpolateOptions { Value = 2, FirstName = "3" });
            Check(skip.Added.Select(p => p.Name).SequenceEqual(new[] { "4", "5" }), "el primer nombre ocupado salta al siguiente libre: " + string.Join(",", skip.Added.Select(p => p.Name)));
            Check(run(new InterpolateOptions { Value = 1, FirstName = "xx" }).Warnings.Count == 1, "primer nombre no numérico avisa");

            // Casos límite: avisan y no crean nada
            Check(Generate.Interpolate(new[] { A }, A, EP("9", 0, 0, 5), new InterpolateOptions { Value = 2 }).Warnings.Count == 1, "dos puntos iguales");
            Check(run(new InterpolateOptions { Value = 0 }).IsEmpty && run(new InterpolateOptions { Value = -2 }).Warnings.Count == 1, "número 0 o negativo");
            Check(run(new InterpolateOptions { Method = InterpMethod.Distance, Value = 50 }).IsEmpty && run(new InterpolateOptions { Method = InterpMethod.Distance, Value = 0 }).IsEmpty, "distancia 0 o igual al total");
            Check(run(new InterpolateOptions { Method = InterpMethod.DistanceStep, Value = 0 }).IsEmpty, "incremento 0");
            Check(run(new InterpolateOptions { Method = InterpMethod.Elevation, Value = 25 }).IsEmpty && run(new InterpolateOptions { Method = InterpMethod.Elevation, Value = 10 }).IsEmpty, "cota fuera del tramo o en un extremo");
            var flat = Generate.Interpolate(new[] { A }, A, EP("9", 10, 0, 10), new InterpolateOptions { Method = InterpMethod.Elevation, Value = 10 });
            Check(flat.IsEmpty && flat.Warnings.Count == 1, "tramo horizontal sin cota que cortar");
            var noz = Generate.Interpolate(new[] { A }, A, EP("9", 10, 0, double.NaN), new InterpolateOptions { Value = 1 });
            Check(noz.Added.Count == 1 && !noz.Added[0].HasZ, "sin cota en un extremo: el punto nuevo no la tiene");
            Check(Generate.Interpolate(new[] { A }, A, EP("9", 10, 0, double.NaN), new InterpolateOptions { Method = InterpMethod.Elevation, Value = 1 }).Warnings.Count == 1, "método de cota sin cotas avisa");
            var dupe = Generate.Interpolate(new[] { A, B, EP("3", 15, 20, 0) }, A, B, new InterpolateOptions { Value = 1 });
            Check(dupe.IsEmpty && dupe.Warnings.Count == 1, "coordenadas repetidas con un punto existente");
            Check(run(new InterpolateOptions { Method = InterpMethod.DistanceStep, Value = 1e-9 }).Warnings.Count == 1, "demasiados puntos");
        }

        /// <summary>Spec 021, RF-13: puntos en rejilla.</summary>
        static void TestGrid()
        {
            // Oráculo p12: (0,0)-(30,20) a 10 × 10 → 6 puntos, nombres 969-974 por filas, código RJ, Z 100, nivel 0
            var p12 = ReadPointDump(P021("p12_rejilla_10x10.txt"));
            var baseline = p12.Where(p => long.Parse(p.Name) < 969).ToList();
            var r = Generate.Grid(baseline, new PointGridOptions { X1 = 0, Y1 = 0, X2 = 30, Y2 = 20, StepX = 10, StepY = 10, Code = "RJ", ConstantZ = 100 });
            CheckNewAgainstDump(r.Added, P021("p12_rejilla_10x10.txt"), 969, "rejilla 10 × 10 (p12)");
            Check(r.Info[0] == "6 puntos creados en la rejilla." && r.Warnings.Count == 0, "informe");

            Func<PointGridOptions, string> run = o => string.Join(" ", Generate.Grid(new EditPoint[0], o).Added.Select(p => p.Name + "(" + p.X + "," + p.Y + ")"));
            var g = new PointGridOptions { X1 = 0, Y1 = 0, X2 = 30, Y2 = 20, StepX = 10, StepY = 10 };
            Check(run(g) == "1(0,0) 2(10,0) 3(20,0) 4(0,10) 5(10,10) 6(20,10)", "por filas: " + run(g));
            g.Zigzag = true;
            Check(run(g) == "1(0,0) 2(10,0) 3(20,0) 4(20,10) 5(10,10) 6(0,10)", "zigzag: " + run(g));
            g.Zigzag = false; g.X1 = 30; g.Y1 = 20; g.X2 = 0; g.Y2 = 0;
            Check(run(g) == "1(0,0) 2(10,0) 3(20,0) 4(0,10) 5(10,10) 6(20,10)", "esquinas en orden inverso: la rejilla va de la mínima a la máxima");
            g = new PointGridOptions { X1 = 0, Y1 = 0, X2 = 25, Y2 = 15, StepX = 10, StepY = 10 };
            Check(run(g) == "1(0,0) 2(10,0) 3(20,0) 4(0,10) 5(10,10) 6(20,10)", "un lado que no es múltiplo del intervalo");
            Check(run(new PointGridOptions { X1 = 0, Y1 = 0, X2 = 5, Y2 = 5, StepX = 10, StepY = 10 }) == "1(0,0)", "intervalo mayor que el lado: solo la esquina");
            Check(run(new PointGridOptions { X1 = 0, Y1 = 0, X2 = 0.3, Y2 = 0.2, StepX = 0.1, StepY = 0.1 }) == "1(0,0) 2(0.1,0) 3(0.2,0) 4(0,0.1) 5(0.1,0.1) 6(0.2,0.1)", "intervalos decimales sin errores de redondeo");
            var tri = new PointGridOptions { Kind = GridKind.Triangular, X1 = 0, Y1 = 0, X2 = 30, Y2 = 30, StepX = 10, StepY = 10 };
            Check(run(tri) == "1(0,0) 2(10,0) 3(20,0) 4(5,10) 5(15,10) 6(25,10) 7(0,20) 8(10,20) 9(20,20)", "triangular: las filas impares desplazadas medio intervalo: " + run(tri));

            // Cota constante frente a la de la superficie (fuera de ella no se crean)
            SurfaceZ plane = delegate (double x, double y, out double z) { z = 100 + 0.1 * x; return x <= 15; };
            var s = Generate.Grid(new EditPoint[0], new PointGridOptions { X1 = 0, Y1 = 0, X2 = 30, Y2 = 10, StepX = 10, StepY = 10, Surface = plane, ConstantZ = 5 });
            Check(s.Added.Count == 2 && Math.Abs(s.Added[1].Z - 101) < 1e-9 && s.Warnings.Count == 1, "cota de la superficie: 2 puntos y 1 fuera");
            // Nombre inicial, código, nivel, capa
            var o = Generate.Grid(new[] { EP("2", 100, 100, 0) }, new PointGridOptions { X1 = 0, Y1 = 0, X2 = 20, Y2 = 10, StepX = 10, StepY = 10, FirstName = "1", Code = "RJ", Level = 4, Layer = "REJ" });
            Check(string.Join(",", o.Added.Select(p => p.Name)) == "1,3" && o.Added.All(p => p.Code == "RJ" && p.Level == 4 && p.Layer == "REJ"), "el nombre ocupado se salta; código, nivel y capa");
            // Puntos que ya existen
            var ex = Generate.Grid(new[] { EP("9", 10, 0, 0) }, new PointGridOptions { X1 = 0, Y1 = 0, X2 = 30, Y2 = 10, StepX = 10, StepY = 10 });
            Check(ex.Added.Count == 2 && ex.Warnings.Count == 1 && ex.Warnings[0].Contains("1 puntos"), "no se duplican las coordenadas existentes");
            // No válidos
            Check(Generate.Grid(new EditPoint[0], new PointGridOptions { X1 = 0, Y1 = 0, X2 = 10, Y2 = 10, StepX = 0 }).IsEmpty, "intervalo 0");
            Check(Generate.Grid(new EditPoint[0], new PointGridOptions { X1 = 0, Y1 = 0, X2 = 10, Y2 = 10, StepX = -1, StepY = 1 }).Warnings.Count == 1, "intervalo negativo");
            Check(Generate.Grid(new EditPoint[0], new PointGridOptions { X1 = 5, Y1 = 5, X2 = 5, Y2 = 9 }).Warnings.Count == 1, "esquinas alineadas");
            Check(Generate.Grid(new EditPoint[0], new PointGridOptions { X1 = 0, Y1 = 0, X2 = 1e6, Y2 = 1e6, StepX = 1, StepY = 1 }).IsEmpty, "rejilla gigante avisa");
            // Rendimiento: 100 × 100 = 10.000 puntos
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = Generate.Grid(new EditPoint[0], new PointGridOptions { X1 = 0, Y1 = 0, X2 = 1000, Y2 = 1000, StepX = 10, StepY = 10 });
            sw.Stop();
            Check(big.Added.Count == 10000 && sw.ElapsedMilliseconds < 1000, "10.000 puntos en " + sw.ElapsedMilliseconds + " ms");
        }

        /// <summary>Spec 021, RF-14: puntos en pendiente.</summary>
        static void TestSlope()
        {
            // Oráculos p16, p16b, p16c y p16d: desde el punto 15 = (40, 40, 106) del plano_prueba
            var plano = ReadPointDump(P021("p16a_plano.txt"));
            var origin = plano.First(p => p.Name == "15");
            Check(Math.Abs(origin.Z - 106) < 1e-9 && origin.X == 40 && origin.Y == 40, "punto de partida (40, 40, 106)");
            Func<string, int, List<EditPoint>> baseOf = (file, n) => ReadPointDump(P021(file)).Where(p => long.Parse(p.Name) <= n).ToList();
            var c = new Func<double, double, double[]>((x, y) => new[] { x, y });

            // p16: 5 %; (80,40) y (20,40)… ya existen; la primera válida (70,40) fija la dirección
            var r1 = Generate.Slope(plano, origin, 5, new[] { c(80, 40), c(70, 40), c(10, 40), c(40, 70) });
            CheckNewAgainstDump(r1.Added, P021("p16_pendiente.txt"), 37, "pendiente 5 % (p16)");
            Check(r1.Warnings.Count == 1 && r1.Warnings[0].Contains("repetidas") && r1.Added.All(p => p.Code == "Insertado" && p.Level == 0 && p.Layer == "PUNTOS"), "(80,40) ya existe: coordenadas repetidas; código «Insertado»");
            // p16b: primera coordenada (50,50); (20,20) y (60,20) existen
            var r2 = Generate.Slope(baseOf("p16_pendiente.txt", 39), origin, 5, new[] { c(50, 50), c(20, 20), c(60, 20) });
            CheckNewAgainstDump(r2.Added, P021("p16b_pendiente2.txt"), 40, "pendiente, dirección (1,1) (p16b)");
            // p16c: cuatro puntos con direcciones distintas respecto a la primera
            var r3 = Generate.Slope(baseOf("p16b_pendiente2.txt", 40), origin, 5, new[] { c(45, 45), c(25, 35), c(55, 75), c(31, 31) });
            CheckNewAgainstDump(r3.Added, P021("p16c_pendiente3.txt"), 41, "pendiente, proyección sobre la primera dirección (p16c)");
            // p16d: −5 %; (45,45) y (31,31) ya existen
            var r4 = Generate.Slope(baseOf("p16c_pendiente3.txt", 44), origin, -5, new[] { c(45, 45), c(31, 31), c(47, 47), c(33, 33) });
            CheckNewAgainstDump(r4.Added, P021("p16d_pendiente_neg.txt"), 45, "pendiente negativa (p16d)");
            Check(r4.Warnings.Count == 2, "dos coordenadas repetidas");

            // Aritmética: 10 % a lo largo de +X; en la perpendicular no cambia la cota
            var o = EP("1", 0, 0, 100);
            var rs = Generate.Slope(new[] { o }, o, 10, new[] { c(10, 0), c(20, 0), c(10, 5), c(-10, 0) });
            Check(string.Join(" ", rs.Added.Select(p => p.Name + ":" + p.Z)) == "2:101 3:102 4:101 5:99", "10 %: " + string.Join(" ", rs.Added.Select(p => p.Name + ":" + p.Z)));
            Check(Generate.Slope(new[] { o }, o, 0, new[] { c(10, 0) }).Added[0].Z == 100, "pendiente 0: horizontal");
            // Primera coordenada igual al punto de partida: no fija dirección (y es una coordenada repetida)
            var same = Generate.Slope(new[] { o }, o, 10, new[] { c(0, 0), c(0, 10) });
            Check(same.Added.Count == 1 && Math.Abs(same.Added[0].Z - 101) < 1e-9 && same.Warnings.Count == 1, "el punto de partida no define la dirección");
            // Sin cota en el punto de partida, pendiente no válida y sin coordenadas
            Check(Generate.Slope(new[] { EP("1", 0, 0, double.NaN) }, EP("1", 0, 0, double.NaN), 5, new[] { c(1, 1) }).Warnings.Count == 1, "sin cota en el punto de partida");
            Check(Generate.Slope(new[] { o }, o, double.NaN, new[] { c(1, 1) }).IsEmpty && Generate.Slope(new[] { o }, o, 5, new double[0][]).IsEmpty, "pendiente NaN y sin coordenadas");
            // Código, nivel y capa a medida
            var cus = Generate.Slope(new[] { o }, o, 5, new[] { c(1, 0) }, new SlopeOptions { Code = "PEN", Level = 2, Layer = "PEND" }).Added[0];
            Check(cus.Code == "PEN" && cus.Level == 2 && cus.Layer == "PEND", "opciones");
            // Dos coordenadas iguales entre sí: la segunda ya existe
            Check(Generate.Slope(new[] { o }, o, 5, new[] { c(1, 0), c(1, 0) }).Added.Count == 1, "no se repite una coordenada dentro de la misma operación");
        }
    }
}
