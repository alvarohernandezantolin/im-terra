using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // ------------------------------------------------------------------ volcados de el programa de referencia (Paso 0 de la 049)

        static string K049(string file) { return Pruebas25(Path.Combine("curvado_049", file)); }

        sealed class Dump049
        {
            public string Type, Handle, Layer, Color;
            public double Z;
            public CurveLine Line;
        }

        /// <summary>Lee un volcado de <c>vol.lsp</c> (solo las polilíneas): tipo|manejador|capa|color|elevación|cerrada|vértices|texto|xdata.</summary>
        static List<Dump049> ReadDump049(string file)
        {
            var res = new List<Dump049>();
            foreach (string raw in File.ReadAllLines(K049(file)))
            {
                var f = raw.Split('|');
                if (f.Length < 7 || f[0] != "LWPOLYLINE") continue;
                double z = double.Parse(f[4].Substring(1), CultureInfo.InvariantCulture);
                var pts = new List<XYZ>();
                foreach (string v in f[6].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (v[0] == 'b') continue;
                    var c = v.Split(',');
                    pts.Add(new XYZ(double.Parse(c[0], CultureInfo.InvariantCulture), double.Parse(c[1], CultureInfo.InvariantCulture), z));
                }
                res.Add(new Dump049 { Type = f[0], Handle = f[1], Layer = f[2], Color = f[3].Substring(1), Z = z, Line = new CurveLine(pts, f[5] == "f1", f[2]) });
            }
            return res;
        }

        // ------------------------------------------------------------------ T1: detectar errores

        /// <summary>Curvas verticales en x = 0, 2, 4… con las cotas dadas, de y = 0 a y = 10.</summary>
        static List<CurveLine> Series049(params double[] zs)
        {
            return zs.Select((z, i) => new CurveLine(new[] { new XYZ(2 * i, 0, z), new XYZ(2 * i, 10, z) })).ToList();
        }

        static ContourCheckResult RunSeries049(double interval, bool reverse, params double[] zs)
        {
            XYZ a = new XYZ(-1, 5, 0), b = new XYZ(2 * zs.Length, 5, 0);
            return ContourCheck.Run(reverse ? b : a, reverse ? a : b, Series049(zs), interval);
        }

        static string Ids049(IEnumerable<int> ids) { return string.Join(",", ids.OrderBy(i => i)); }

        static void TestContourCheck()
        {
            // las tres series de §65 (índices de curva marcados)
            var s1 = new double[] { 100, 101, 102, 105, 104, 105, 106, 108, 108.5 };
            var r = RunSeries049(1, false, s1);
            Check(r.Cuts.Count == 9 && r.CurvesCut == 9 && r.NotFlat == 0, "nueve cortadas: " + r.Cuts.Count);
            Check(r.Cuts.Select(c => c.Curve).SequenceEqual(Enumerable.Range(0, 9)), "en orden desde el punto inicial");
            Check(Ids049(r.Marked) == "3,4,7,8", "serie 1 (105, 104, 108 y 108,5): " + Ids049(r.Marked));
            r = RunSeries049(1, true, s1);
            Check(r.Cuts[0].Curve == 8, "al revés empieza por la última");
            Check(Ids049(r.Marked) == "2,3,6,7", "serie 1 al revés (108, 106, el segundo 105 y 102): " + Ids049(r.Marked));
            r = RunSeries049(1, false, 101, 100, 101, 102, 103);
            Check(Ids049(r.Marked) == "1" && r.Sense == 1, "serie 3, sentido de la mayoría (D-2): solo la de 100: " + Ids049(r.Marked));

            // sentido: empate = el primer salto que no sea cero; ceros no votan
            r = RunSeries049(1, false, 5, 6, 5);
            Check(r.Sense == 1 && Ids049(r.Marked) == "2", "empate: manda el primero (+)");
            r = RunSeries049(1, false, 5, 5, 4, 5);
            Check(r.Sense == -1 && Ids049(r.Marked) == "1,3", "empate con un cero delante: manda el primero no nulo (−): " + Ids049(r.Marked));
            r = RunSeries049(1, false, 7, 7, 7);
            Check(Ids049(r.Marked) == "1,2", "todas a la misma cota: se marcan desde la segunda");

            // intervalo decimal y tolerancia de 0,0001 m
            r = RunSeries049(0.25, false, 10, 10.25, 10.5, 10.75009, 11.0);
            Check(r.Marked.Count == 0, "dentro de la tolerancia: " + Ids049(r.Marked));
            r = RunSeries049(0.25, false, 10, 10.25, 10.5, 10.7503, 11.0);
            Check(Ids049(r.Marked) == "3,4", "fuera de la tolerancia: " + Ids049(r.Marked));
            bool threw = false;
            try { RunSeries049(0, false, 1, 2); } catch (ArgumentException) { threw = true; }
            Check(threw, "intervalo cero: error");

            // nada cortado y una sola
            r = ContourCheck.Run(new XYZ(100, 5, 0), new XYZ(200, 5, 0), Series049(1, 2), 1);
            Check(r.Cuts.Count == 0 && r.Marked.Count == 0 && r.CurvesCut == 0, "no corta nada");
            r = RunSeries049(1, false, 3);
            Check(r.CurvesCut == 1 && r.Marked.Count == 0, "una sola no se marca");

            // una curva cortada dos veces cuenta en sus dos sitios de la serie
            var u = new List<CurveLine>
            {
                new CurveLine(new[] { new XYZ(0, 0, 1), new XYZ(0, 10, 1), new XYZ(8, 10, 1), new XYZ(8, 0, 1) }),
                new CurveLine(new[] { new XYZ(2, 0, 2), new XYZ(2, 8, 2) }),
                new CurveLine(new[] { new XYZ(4, 0, 3), new XYZ(4, 8, 3) })
            };
            r = ContourCheck.Run(new XYZ(-1, 5, 0), new XYZ(9, 5, 0), u, 1);
            Check(r.Cuts.Select(c => c.Curve).SequenceEqual(new[] { 0, 1, 2, 0 }) && r.CurvesCut == 3, "cortada dos veces");
            Check(Ids049(r.Marked) == "0", "la vuelta de la U falla (1 después de 3)");

            // un corte justo en un vértice cuenta una vez
            var vertex = new List<CurveLine> { new CurveLine(new[] { new XYZ(0, 0, 1), new XYZ(0, 5, 1), new XYZ(0, 10, 1) }) };
            Check(ContourCheck.Run(new XYZ(-1, 5, 0), new XYZ(1, 5, 0), vertex, 1).Cuts.Count == 1, "corte en un vértice");

            // curvas sin cota constante: no cuentan y se dice; el tramo de cierre sí corta
            var mixed = Series049(1, 2, 3);
            mixed.Insert(1, new CurveLine(new[] { new XYZ(1, 0, 4), new XYZ(1, 10, 9) }));
            mixed.Add(new CurveLine(new[] { new XYZ(6, 8, 4), new XYZ(6, 0, 4), new XYZ(20, 0, 4), new XYZ(20, 8, 4) }, true));
            r = ContourCheck.Run(new XYZ(-1, 5, 0), new XYZ(7, 5, 0), mixed, 1);
            Check(r.NotFlat == 1 && r.CurvesCut == 4 && r.Marked.Count == 0, "una sin cota constante: " + r.NotFlat + ", " + r.CurvesCut + ", " + Ids049(r.Marked));
        }

        static void TestContourCheckOracle()
        {
            // cada ensayo: volcado, línea de comprobación y curvas que deben quedar en rojo
            var cases = new[]
            {
                Tuple.Create("v2_errores.txt", 2010.0, false, "ref"), Tuple.Create("v3_errores_inv.txt", 2010.0, true, "ref"),
                Tuple.Create("v4_errores_serie.txt", 2070.0, false, "d2")
            };
            foreach (var k in cases)
            {
                var all = ReadDump049(k.Item1).Where(d => d.Layer == "CV-TEST").ToList();
                XYZ a = new XYZ(1068, k.Item2, 0), b = new XYZ(1088, k.Item2, 0);
                var res = ContourCheck.Run(k.Item3 ? b : a, k.Item3 ? a : b, all.Select(d => d.Line).ToList(), 1);
                string mine = string.Join(" ", res.Marked.Select(i => all[i].Line.Pts[0].X + "=" + all[i].Z.ToString(CultureInfo.InvariantCulture)).OrderBy(s => s));
                string ref = string.Join(" ", all.Where(d => d.Color == "1" && Math.Abs(d.Line.Pts[0].Y - (k.Item2 < 2040 ? 2000 : 2064)) < 1).Select(d => d.Line.Pts[0].X + "=" + d.Z.ToString(CultureInfo.InvariantCulture)).OrderBy(s => s));
                Console.WriteLine("       {0}: cortadas {1}; IM-Terra [{2}]; el programa de referencia [{3}]", k.Item1, res.CurvesCut, mine, ref);
                if (k.Item4 == "ref") Check(mine == ref && res.CurvesCut == 9, k.Item1 + ": las mismas que el programa de referencia");
                else Check(res.CurvesCut == 5 && mine == "1072=100" && ref.Split(' ').Length == 3, k.Item1 + ": solo la de 100 (D-2); el programa de referencia marca tres");
            }
        }
    }
}
