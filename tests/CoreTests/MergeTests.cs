using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Spec 021, RF-9: mezclar puntos al importar.</summary>
        static void TestMerge()
        {
            // Oráculo p13: el dibujo tiene 106 puntos (p12); mezcla_prueba.pun trae 5 y 15 (nombres que existen), 7000 (nuevo) y 7001 (misma X, Y que el 5)
            var existing = ReadPointDump(P021("p12_rejilla_10x10.txt"));
            var incoming = File.ReadAllLines(P021("mezcla_prueba.pun")).Where(l => l.Trim().Length > 0).Select(l =>
            {
                var t = l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                return new EditPoint { Name = t[0], X = double.Parse(t[1], CultureInfo.InvariantCulture), Y = double.Parse(t[2], CultureInfo.InvariantCulture), Z = double.Parse(t[3], CultureInfo.InvariantCulture), Code = t[4], Layer = "PUNTOS", Level = 1 };
            }).ToList();
            Check(existing.Count == 106 && incoming.Count == 4, "106 existentes y 4 en el fichero");
            var r = MergeOps.Apply(existing, incoming);
            Check(r.Read == 4 && r.Defined == 107 && r.Info[0] == "4 puntos leídos, 107 puntos definidos.", "resumen como el programa de referencia («4 puntos leídos, 107 puntos definidos»): " + r.Info[0]);
            Check(Names(r.Added) == "7000" && r.Added[0].X == 3 && r.Added[0].Code == "MZ", "solo se añade el 7000");
            Check(r.Skipped.Count == 3 && Names(r.Skipped.Select(s => s.Point)) == "5,15,7001", "descartados: " + Names(r.Skipped.Select(s => s.Point)));
            var s7001 = r.Skipped.First(s => s.Point.Name == "7001");
            Check(s7001.CoordinateExists && !s7001.NameExists && s7001.Reason == "Coordenada existente en el dibujo", "7001: coordenada existente (el texto de el programa de referencia)");
            var s5 = r.Skipped.First(s => s.Point.Name == "5");
            Check(s5.NameExists && !s5.CoordinateExists && s5.Reason == "Nombre existente en el dibujo", "5: nombre existente (el programa de referencia lo descarta sin avisar; aquí se informa)");
            Check(r.Warnings.Count == 3 && r.Warnings.Any(w => w.Contains("7001") && w.Contains("Coordenada existente")), "avisos por punto");
            // El resultado final es el volcado p13 (106 puntos de antes + el 7000), sin tocar los existentes
            var after = existing.Concat(r.Added).ToList();
            var p13 = ReadPointDump(P021("p13_mezclar.txt"));
            Check(after.Count == p13.Count && after.Select(p => p.Name).OrderBy(x => x).SequenceEqual(p13.Select(p => p.Name).OrderBy(x => x)), "los nombres son los de p13");
            Check(existing.Count == 106 && Math.Abs(existing.First(p => p.Name == "5").Z - 49.07) < 1e-9, "los puntos existentes no cambian");

            // Dos motivos a la vez; la misma coordenada con otra cota sigue siendo coordenada repetida (la Z no cuenta)
            var both = MergeOps.Apply(new[] { EP("1", 10, 10, 0) }, new[] { EP("1", 10, 10, 5), EP("2", 10, 10, 99), EP("3", 10.0005, 10, 0), EP("4", 10.002, 10, 0) });
            Check(both.Skipped[0].NameExists && both.Skipped[0].CoordinateExists && both.Skipped[0].Reason.StartsWith("Nombre y coordenada"), "nombre y coordenada a la vez");
            Check(both.Skipped.Count == 3 && Names(both.Added) == "4", "tolerancia de 0,001 en X e Y: el 3 choca y el 4 no");
            Check(MergeOps.Apply(new[] { EP("1", 10, 10, 0) }, new[] { EP("2", 10.002, 10, 0) }, 0.01).Added.Count == 0, "tolerancia configurable");

            // Repeticiones dentro del propio fichero: entra el primero
            var rep = MergeOps.Apply(new EditPoint[0], new[] { EP("A", 0, 0, 0), EP("a", 5, 5, 0), EP("B", 0, 0, 1), EP("C", 7, 7, 0) });
            Check(Names(rep.Added) == "A,C" && rep.Skipped.Count == 2 && rep.Defined == 2, "repetidos dentro del fichero (nombre sin mayúsculas y coordenada)");
            // Nombres vacíos no chocan por nombre (se numerarán después)
            var nn = MergeOps.Apply(new[] { EP("", 0, 0, 0) }, new[] { EP("", 1, 1, 0), EP("", 2, 2, 0) });
            Check(nn.Added.Count == 2, "sin nombre: solo cuenta la coordenada");
            // Vacíos y tolerancia no válida
            Check(MergeOps.Apply(new EditPoint[0], new EditPoint[0]).Defined == 0, "todo vacío");
            Check(MergeOps.Apply(new EditPoint[0], new[] { EP("1", 0, 0, 0), EP("2", 0.0005, 0, 0) }, -1).Added.Count == 1, "tolerancia no válida usa la de por defecto");
            // Coordenadas negativas y lejanas
            var neg = MergeOps.Apply(new[] { EP("1", -0.0004, -5.0004, 0) }, new[] { EP("2", 0.0004, -5.0004, 0), EP("3", 1e7, -1e7, 0) });
            Check(neg.Skipped.Count == 1 && neg.Skipped[0].Point.Name == "2" && neg.Added.Count == 1, "cerca del cero y coordenadas grandes");
            // Rendimiento: 50.000 puntos nuevos contra 50.000 existentes
            var rnd = new Random(9);
            var ex = Enumerable.Range(1, 50000).Select(i => EP(i.ToString(), rnd.NextDouble() * 5000, rnd.NextDouble() * 5000, 0)).ToList();
            var inc = Enumerable.Range(50001, 50000).Select(i => EP(i.ToString(), rnd.NextDouble() * 5000, rnd.NextDouble() * 5000, 0)).ToList();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = MergeOps.Apply(ex, inc);
            sw.Stop();
            Check(big.Read == 50000 && big.Defined == 50000 + big.Added.Count && sw.ElapsedMilliseconds < 2000, "50.000 contra 50.000 en " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
