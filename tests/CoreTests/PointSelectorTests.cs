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
        static List<PointRecord> NamedPoints(params string[] names)
        {
            var l = new List<PointRecord>();
            for (int i = 0; i < names.Length; i++) l.Add(new PointRecord { Name = names[i], X = i, Y = 0, Z = 0, Code = "C" });
            return l;
        }

        static string SetText(PointSelection s) => string.Join(" ; ", s.Sets.Select(x => (x.Numeric ? "#" : x.Prefix + ":") + string.Join(",", x.Points.Select(p => p.Name))));

        /// <summary>Spec 010, RF-3 y RF-5: rango de puntos, orden numérico de los nombres y conjuntos alfanuméricos.</summary>
        static void TestPointSelector()
        {
            // Orden numérico (no alfabético) aunque vengan desordenados; nombres repetidos y con ceros se conservan (estable)
            var s = PointSelector.Select(NamedPoints("10", "2", "33", "007", "7", "2"), null, null, false);
            Check(SetText(s) == "#2,2,007,7,10,33" && s.Sets.Count == 1 && s.Sets[0].Numeric, "orden numérico: " + SetText(s));

            // Con alfanuméricos y sin rango: los números primero y después un conjunto por prefijo, cada uno en su orden natural
            s = PointSelector.Select(NamedPoints("A10", "B1", "10", "A2", "a1", "2", "B02"), null, null, false);
            Check(SetText(s) == "#2,10 ; A:a1,A2,A10 ; B:B1,B02", "sin rango entran los alfanuméricos en conjuntos propios: " + SetText(s));
            Check(s.Sets.Skip(1).All(x => !x.Numeric), "los conjuntos de prefijo no son numéricos");

            // Rango numérico sin la opción: solo nombres numéricos del rango
            var pts = NamedPoints("1", "5", "7", "007", "10", "20", "21", "A5", "B1", "");
            s = PointSelector.Select(pts, "5", "20", false);
            Check(SetText(s) == "#5,7,007,10,20" && s.Excluded == 5, "rango 5-20 sin alfanuméricos: " + SetText(s) + " (excluidos " + s.Excluded + ")");

            // Rango numérico con la opción: además los conjuntos alfanuméricos completos
            s = PointSelector.Select(pts, "5", "20", true);
            Check(SetText(s) == "#5,7,007,10,20 ; : ; A:A5 ; B:B1" && s.Sets.Count == 4, "rango 5-20 con alfanuméricos: " + SetText(s));
            Check(!s.Sets[1].Numeric && s.Sets[1].Prefix == "" && s.Sets[1].Points.Count == 1 && s.Sets[1].Points[0].Name == "", "el punto sin nombre va a un conjunto propio sin prefijo");

            // Solo límite inferior o superior, y rango que incluye los extremos
            Check(SetText(PointSelector.Select(pts, "10", null, false)) == "#10,20,21", "solo inicial");
            Check(SetText(PointSelector.Select(pts, "", "5", false)) == "#1,5", "solo final");
            Check(SetText(PointSelector.Select(pts, "20", "20", false)) == "#20", "rango de un punto");
            Check(PointSelector.Select(pts, "100", "200", false).Sets.Count == 0, "rango sin puntos");

            // Rango invertido: se interpreta al revés; no numérico: se ignora con aviso
            Check(SetText(PointSelector.Select(pts, "20", "5", false)) == "#5,7,007,10,20", "rango invertido");
            s = PointSelector.Select(pts, "A1", "B2", false);
            Check(s.Warnings.Count == 2 && s.Sets[0].Points.Count == 7, "rango no numérico: se ignora y avisa (" + s.Warnings.Count + " avisos)");

            // Prefijos: sin distinguir mayúsculas; nombre que empieza por dígito sin ser numérico va al conjunto «#»
            s = PointSelector.Select(NamedPoints("pt3", "PT1", "12A", "12B", "3"), null, null, false);
            Check(SetText(s) == "#3 ; #:12A,12B ; PT:PT1,pt3", "prefijos sin mayúsculas y conjunto #: " + SetText(s));
            Check(s.Sets[1].Prefix == "#" && !s.Sets[1].Numeric, "prefijo # de los nombres que empiezan por dígito");

            // Números enormes y ceros a la izquierda se comparan por valor sin convertir
            s = PointSelector.Select(NamedPoints("99999999999999999999", "100000000000000000000", "0", "000", "9"), null, null, false);
            Check(SetText(s) == "#0,000,9,99999999999999999999,100000000000000000000", "números muy grandes: " + SetText(s));

            // Nulos y vacíos
            Check(PointSelector.Select(null, null, null, false).Sets.Count == 0, "lista nula");
            s = PointSelector.Select(new List<PointRecord> { null, new PointRecord { Name = null, X = 1 }, new PointRecord { Name = "4" } }, null, null, false);
            Check(SetText(s) == "#4 ; :" && s.Sets[1].Points[0].Name == null, "elementos nulos y nombre nulo: " + SetText(s));

            // Con los ficheros de el programa de referencia: orden de 70-73 desordenados y rango 40-135
            string dir = Pruebas25("codigos010");
            var lines = PointFile.ReadLines(Path.Combine(dir, "codigos_prueba.pun"));
            var todos = PointFile.Parse(lines, PointFile.Guess(lines), null);
            Check(todos.Count == 63, "codigos_prueba.pun: " + todos.Count + " puntos");
            var orden = PointSelector.Select(todos, null, null, false);
            var nums = orden.Sets[0].Points.Select(p => int.Parse(p.Name)).ToList();
            Check(orden.Sets.Count == 2 && orden.Sets[0].Numeric && orden.Sets[1].Prefix == "A" && orden.Sets[1].Points.Select(p => p.Name).SequenceEqual(new[] { "A1", "A2", "A3" }), "conjuntos de codigos_prueba.pun: " + orden.Sets.Count);
            Check(nums.SequenceEqual(nums.OrderBy(x => x)) && nums.Count == 60, "60 puntos numéricos ordenados");
            int i70 = orden.Sets[0].Points.FindIndex(p => p.Name == "70");
            Check(orden.Sets[0].Points.Skip(i70).Take(4).Select(p => p.Name).SequenceEqual(new[] { "70", "71", "72", "73" }), "70-73 en su sitio aunque el fichero los traiga como 72, 70, 73, 71");
            int esperados = lines.Select(l => l.Trim().Split(' ')[0]).Count(n => n.All(char.IsDigit) && long.Parse(n) >= 40 && long.Parse(n) <= 135);
            var rango = PointSelector.Select(todos, "40", "135", false);
            Check(rango.Sets.Count == 1 && rango.Sets[0].Points.Count == esperados && esperados > 0, "rango 40-135: " + rango.Sets[0].Points.Count + " de " + esperados + " esperados");
            Check(rango.Sets[0].Points.All(p => long.Parse(p.Name) >= 40 && long.Parse(p.Name) <= 135), "todos dentro del rango");

            // Rendimiento: 50.000 puntos desordenados
            var rnd = new Random(7);
            var grandes = Enumerable.Range(1, 50000).OrderBy(x => rnd.Next()).Select(x => new PointRecord { Name = x.ToString(), X = x, Y = 0 }).ToList();
            var sw = Stopwatch.StartNew();
            var g = PointSelector.Select(grandes, null, null, false);
            sw.Stop();
            Check(g.Sets[0].Points.Count == 50000 && g.Sets[0].Points[0].Name == "1" && g.Sets[0].Points[49999].Name == "50000" && sw.ElapsedMilliseconds < 1000, "50.000 puntos en " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
