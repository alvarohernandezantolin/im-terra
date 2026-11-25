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
        static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Texto comparable de una línea: capa|cerrada|2D o 3D|vértices x,y,z(bulge).</summary>
        static string LineText(CodeLine l, bool bulges = false)
            => l.Entry.Layer + "|" + (l.Closed ? "C" : "-") + "|" + (l.ConstantZ ? "2D" : "3D") + "|"
               + string.Join(";", l.Vertices.Select(v => N(v.X) + "," + N(v.Y) + "," + N(v.Z) + (bulges && Math.Abs(v.Bulge) > 1e-9 ? "(" + v.Bulge.ToString("0.0000", CultureInfo.InvariantCulture) + ")" : "")));

        static List<string> SortedLines(IEnumerable<CodeLine> lines, bool bulges = false) => lines.Select(l => LineText(l, bulges)).OrderBy(x => x, StringComparer.Ordinal).ToList();

        static void CheckLines(IEnumerable<CodeLine> got, string[] expected, string what, bool bulges = false)
        {
            var g = SortedLines(got, bulges);
            var e = expected.OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(g.SequenceEqual(e), what + ":\n  obtenidas:\n   " + string.Join("\n   ", g) + "\n  esperadas:\n   " + string.Join("\n   ", e));
        }

        /// <param name="arcs">Con false no se construyen arcos (como en las pruebas anteriores a T2.4).</param>
        /// <param name="skipPoint">Nombre de un punto que se quita (el programa de referencia rechaza al importar un punto con coordenadas repetidas).</param>
        static List<CodeLine> BuildLines(string pun, bool suffixes, bool prefixes, bool alphaSets, string from = null, string to = null, string bdc = "es_REF.BDC", bool arcs = false, string skipPoint = null)
        {
            string dir = Pruebas25("codigos010");
            var lines = PointFile.ReadLines(Path.Combine(dir, pun));
            var pts = PointFile.Parse(lines, PointFile.Guess(lines), null).Where(p => p.Name != skipPoint).ToList();
            var table = BdcFile.Read(Path.Combine(dir, "bdc", bdc)).Entries;
            var resolver = new CodeResolver(table, new CodeSuffixes(), prefixes);
            var res = new List<CodeLine>();
            foreach (var set in PointSelector.Select(pts, from, to, alphaSets).Sets)
                res.AddRange(LineBuilder.Build(set.Points, resolver, new LineBuildOptions { UseSuffixes = suffixes, BuildArcs = arcs }));
            return res;
        }

        /// <summary>Spec 010, RF-6: líneas con sufijos ` I` y ` F` frente al dibujo de el programa de referencia (volcados de codigos_prueba.pun).</summary>
        static void TestLineBuilderSuffix()
        {
            // codigos_prueba.pun con sufijos y prefijos (salida_3 de el programa de referencia). Los arcos llegan en T2.4: aquí EXP queda recta.
            var got = BuildLines("codigos_prueba.pun", true, true, true);
            var esperadas = new[]
            {
                "BAJO_TALUD|-|2D|0,0,10;10,0,10;20,5,10;30,0,10",
                "BAJO_TALUD|-|2D|0,120,0;10,120,0;20,120,0",
                "BAJO_TALUD|-|2D|0,130,0;10,130,0;30,130,0",
                "EJE|-|3D|0,60,1;10,60,2;30,60,4",
                "LBI|-|2D|0,80,0;10,80,0;20,80,0;30,80,0",
                "LBI|-|2D|5,95,0;15,95,0",
                "LBD|-|2D|0,90,0;10,90,0;20,90,0",
                "LBD|-|2D|0,160,0;10,160,0",
                "LBD|-|2D|0,150,0;10,150,0;20,150,0",
                "CAMINO|-|2D|0,100,0;10,100,0;20,105,0;30,100,0",
                "ALTO_TALUD|-|2D|10,140,0;20,140,0",
                "EXP|-|2D|0,40,0;10,40,0;15,45,0;20,50,0;25,45,0;35,45,0",
                "CT|C|2D|0,20,5;10,20,5;10,30,5;0,30,5",
            };
            CheckLines(got, esperadas, "codigos_prueba.pun con sufijos");
        }

        /// <summary>Spec 010, RF-8: sin sufijos, una línea por código con todos sus puntos y prefijos numéricos (salida_2 de el programa de referencia).</summary>
        static void TestLineBuilderNoSuffix()
        {
            // codigos_prueba.pun sin sufijos, con prefijos, sin alfanuméricos y con el rango por defecto de el programa de referencia (1 a 141)
            var got = BuildLines("codigos_prueba.pun", false, true, false, "1", "141");
            var esperadas = new[]
            {
                "CAMINO|-|2D|10,115,0;30,115,0",
                "CAMINO|-|2D|0,110,0;20,110,0;40,110,0",
                "CAMINO|-|2D|0,100,0;10,100,0;20,105,0;30,100,0",
                "EJE|-|3D|0,60,1;10,60,2;30,60,4",
                "LBI|-|2D|0,80,0;10,80,0;20,80,0;30,80,0;5,95,0;15,95,0",
                "LBD|-|2D|0,90,0;10,90,0;20,90,0;0,160,0;10,160,0",
                "EXP|-|2D|0,40,0;10,40,0;15,45,0;20,50,0;25,45,0;35,45,0",
                "CT|-|2D|0,20,5;10,20,5;10,30,5;0,30,5",
                "BAJO_TALUD|-|3D|0,0,10;10,0,10;20,5,10;30,0,10;40,0,10;50,0,10;0,120,0;10,120,0;20,120,0;0,130,0;10,130,0;30,130,0",
                "ALTO_TALUD|-|2D|0,140,0;10,140,0;20,140,0",
            };
            CheckLines(got, esperadas, "codigos_prueba.pun sin sufijos");

            // Sin prefijos, 1CAMINO y 2CAMINO no están en la BDC: no hay líneas con ellos
            var sinPref = BuildLines("codigos_prueba.pun", false, false, false, "1", "141").Where(l => l.Entry.Layer == "CAMINO").ToList();
            CheckLines(sinPref, new[] { "CAMINO|-|2D|0,100,0;10,100,0;20,105,0;30,100,0" }, "sin prefijos solo CAMINO");

            // Casos sintéticos
            var table = new List<CodeEntry>
            {
                new CodeEntry { Code = "BT", Kind = CodeKind.Line, Layer = "BT" },
                new CodeEntry { Code = "EJE*", Kind = CodeKind.Line, Layer = "EJE" },
                new CodeEntry { Code = "ARBOL", Kind = CodeKind.Block, Layer = "ARBOLES" },
            };
            Func<string[], List<CodeLine>> build = codes =>
            {
                var pts = new List<PointRecord>();
                for (int i = 0; i < codes.Length; i++) pts.Add(new PointRecord { Name = (i + 1).ToString(), X = i * 10, Y = 0, Z = 1, Code = codes[i] });
                return LineBuilder.Build(pts, new CodeResolver(table, new CodeSuffixes(), true), new LineBuildOptions { UseSuffixes = false });
            };
            Func<IList<CodeLine>, string> xs = l => string.Join(" | ", l.Select(x => x.Entry.Layer + (x.Prefix.Length > 0 ? "#" + x.Prefix : "") + ":" + string.Join(",", x.Vertices.Select(v => N(v.X)))));

            // I, F, C y los de arco no se interpretan: el punto cuenta como del código
            var l1 = build(new[] { "BT I", "BT", "BT F", "BT C", "BT CI", "BT CC", "BT CF", "BT CP" });
            Check(xs(l1) == "BT:0,10,20,30,40,50,60,70" && !l1[0].Closed && l1[0].Vertices.All(v => v.Mark == SuffixKind.None), "los sufijos no se interpretan: " + xs(l1));

            // Sin sufijos y sin cierre; sin I tampoco hace falta; un solo punto no es línea
            Check(xs(build(new[] { "BT", "BT" })) == "BT:0,10" && build(new[] { "BT" }).Count == 0, "sin I basta con 2 puntos");

            // Un grupo por código real y por prefijo, por orden de aparición
            var l2 = build(new[] { "EJE2", "EJE1", "EJE2", "1BT", "EJE1", "2BT", "1BT", "ARBOL", "XXX", "" });
            Check(xs(l2) == "EJE:0,20 | EJE:10,40 | BT#1:30,60", "grupos por código real y prefijo: " + xs(l2));
        }

        /// <summary>Spec 010, RF-7 y RF-9: cierre con ` C` y tipo de elevación.</summary>
        static void TestLineBuilderClose()
        {
            var table = new List<CodeEntry> { new CodeEntry { Code = "CT", Kind = CodeKind.Line, Layer = "CT" }, new CodeEntry { Code = "BT", Kind = CodeKind.Line, Layer = "BT" } };
            Func<PointRecord[], List<CodeLine>> build = pts => LineBuilder.Build(pts, new CodeResolver(table, new CodeSuffixes(), true), new LineBuildOptions());
            Func<string, double, double, double, PointRecord> pt = (c, x, y, z) => new PointRecord { Name = "1", Code = c, X = x, Y = y, Z = z };

            // Cuadrado cerrado: el último vértice es el del punto con C, sin repetir el primero
            var l = build(new[] { pt("CT I", 0, 0, 5), pt("CT", 10, 0, 5), pt("CT", 10, 10, 5), pt("CT C", 0, 10, 5) });
            Check(l.Count == 1 && l[0].Closed && l[0].Vertices.Count == 4 && l[0].ConstantZ && l[0].Vertices[3].X == 0 && l[0].Vertices[3].Y == 10, "cuadrado cerrado");
            Check(LineText(l[0]) == "CT|C|2D|0,0,5;10,0,5;10,10,5;0,10,5", "texto del cuadrado: " + LineText(l[0]));

            // Triángulo (3 vértices) es el mínimo para cerrar; con 2 vértices se queda abierta
            l = build(new[] { pt("CT I", 0, 0, 0), pt("CT", 5, 0, 0), pt("CT C", 0, 5, 0) });
            Check(l.Count == 1 && l[0].Closed && l[0].Vertices.Count == 3, "triángulo cerrado");
            l = build(new[] { pt("CT I", 0, 0, 0), pt("CT C", 5, 0, 0) });
            Check(l.Count == 1 && !l[0].Closed && l[0].Vertices.Count == 2, "con 2 vértices no se cierra (queda abierta)");

            // Cierre en 3D
            l = build(new[] { pt("CT I", 0, 0, 1), pt("CT", 10, 0, 2), pt("CT", 10, 10, 3), pt("CT C", 0, 10, 4) });
            Check(l.Count == 1 && l[0].Closed && !l[0].ConstantZ, "cerrada 3D");

            // C sin línea abierta se ignora; después de C los puntos sin I no entran; otro I abre una nueva
            Check(build(new[] { pt("CT C", 0, 0, 0), pt("CT", 1, 0, 0) }).Count == 0, "C sin I");
            l = build(new[] { pt("CT I", 0, 0, 0), pt("CT", 1, 0, 0), pt("CT C", 1, 1, 0), pt("CT", 9, 9, 9), pt("CT I", 20, 0, 0), pt("CT", 21, 0, 0), pt("CT", 21, 1, 0) });
            Check(l.Count == 2 && l[0].Closed && l[0].Vertices.Count == 3 && !l[1].Closed && l[1].Vertices.Count == 3, "tras C: nueva línea con I");

            // Líneas de códigos distintos intercaladas
            l = build(new[] { pt("CT I", 0, 0, 0), pt("BT I", 0, 5, 0), pt("CT", 1, 0, 0), pt("BT", 1, 5, 0), pt("CT C", 1, 1, 0), pt("BT F", 2, 5, 0) });
            Check(l.Count == 2 && l[0].Entry.Layer == "CT" && l[0].Closed && l[1].Entry.Layer == "BT" && !l[1].Closed, "CT cerrada y BT abierta");
        }

        /// <summary>Casos sintéticos de las reglas de ` I` y ` F`.</summary>
        static void TestLineBuilderSuffixRules()
        {
            var table = new List<CodeEntry>
            {
                new CodeEntry { Code = "BT", Kind = CodeKind.Line, Layer = "BT" },
                new CodeEntry { Code = "LB", Kind = CodeKind.Line, Layer = "LB" },
                new CodeEntry { Code = "EJE*", Kind = CodeKind.Line, Layer = "EJE" },
                new CodeEntry { Code = "ARBOL", Kind = CodeKind.Block, Layer = "ARBOLES" },
                new CodeEntry { Code = "CAS", Kind = CodeKind.Block, Layer = "ELEC" },
            };
            Func<string[], bool, List<CodeLine>> build = (codes, suf) =>
            {
                var pts = new List<PointRecord>();
                for (int i = 0; i < codes.Length; i++) pts.Add(new PointRecord { Name = (i + 1).ToString(), X = i * 10, Y = 0, Z = 5, Code = codes[i] });
                return LineBuilder.Build(pts, new CodeResolver(table, new CodeSuffixes(), true), new LineBuildOptions { UseSuffixes = suf });
            };
            Func<IList<CodeLine>, string> xs = l => string.Join(" | ", l.Select(x => x.Entry.Layer + ":" + string.Join(",", x.Vertices.Select(v => N(v.X)))));

            // Sin ` I` no se inicia; un punto del mismo código después de ` F` tampoco
            Check(build(new[] { "BT", "BT", "BT" }, true).Count == 0, "sin I no hay línea");
            var l1 = build(new[] { "BT I", "BT", "BT F", "BT", "BT" }, true);
            Check(xs(l1) == "BT:0,10,20", "I…F y los siguientes sin I no se dibujan: " + xs(l1));

            // ` F` sin línea abierta se ignora; ` I` repetido: la línea de 1 vértice se descarta
            Check(build(new[] { "BT F", "BT" }, true).Count == 0, "F sin I");
            var l2 = build(new[] { "BT I", "BT I", "BT" }, true);
            Check(xs(l2) == "BT:10,20", "dos I seguidos: " + xs(l2));

            // Otro ` I` del mismo código termina la anterior y abre otra
            var l3 = build(new[] { "BT I", "BT", "BT I", "BT", "BT" }, true);
            Check(xs(l3) == "BT:0,10 | BT:20,30,40", "tres líneas con I: " + xs(l3));

            // Intercalado: cada código su línea; puntos sin código o sin definición en medio no cortan
            var l4 = build(new[] { "BT I", "LB I", "BT", "", "XXX", "LB", "BT" }, true);
            Check(xs(l4) == "BT:0,20,60 | LB:10,50", "códigos intercalados: " + xs(l4));

            // Mayúsculas y compuestos
            var l5 = build(new[] { "bt i", "BT", "Bt", "LB I,CAS", "LB,CAS", "ARBOL" }, true);
            Check(xs(l5) == "BT:0,10,20 | LB:30,40", "minúsculas y compuestos: " + xs(l5));

            // Grupos por código real aunque casen con el mismo comodín
            var l6 = build(new[] { "EJE1 I", "EJE1", "EJE2", "EJE1", "EJE2 I", "EJE2" }, true);
            Check(xs(l6) == "EJE:0,10,30 | EJE:40,50", "EJE1 y EJE2: " + xs(l6));

            // Prefijos: una línea por prefijo
            var l7 = build(new[] { "1BT I", "2BT I", "1BT", "2BT", "1BT F", "2BT" }, true);
            Check(xs(l7) == "BT:0,20,40 | BT:10,30,50", "prefijos con sufijos: " + xs(l7));

            // Un punto, ninguno y lista nula
            Check(build(new[] { "BT I" }, true).Count == 0 && build(new string[0], true).Count == 0, "un punto o ninguno");
            Check(LineBuilder.Build(null, new CodeResolver(table, new CodeSuffixes(), true), new LineBuildOptions()).Count == 0, "lista nula");

            // Z: constante = 2D; variable = 3D; punto sin cota = 0
            var pz = new List<PointRecord>
            {
                new PointRecord { Name = "1", X = 0, Y = 0, Z = 5, Code = "BT I" }, new PointRecord { Name = "2", X = 1, Y = 0, Z = 5, Code = "BT" },
                new PointRecord { Name = "3", X = 0, Y = 5, Z = 1, Code = "LB I" }, new PointRecord { Name = "4", X = 1, Y = 5, Z = 2, Code = "LB" },
                new PointRecord { Name = "5", X = 0, Y = 9, Code = "EJE1 I" }, new PointRecord { Name = "6", X = 1, Y = 9, Z = 0, Code = "EJE1" },
            };
            var lz = LineBuilder.Build(pz, new CodeResolver(table, new CodeSuffixes(), true), new LineBuildOptions());
            Check(lz.Count == 3 && lz[0].ConstantZ && !lz[1].ConstantZ && lz[2].ConstantZ && lz[2].Vertices[0].Z == 0, "Z constante, variable y sin cota");

            // Sufijos propios
            var sf = new CodeSuffixes { Start = "ini", End = "fin" };
            var pp = new List<PointRecord>
            {
                new PointRecord { Name = "1", X = 0, Code = "BT ini" }, new PointRecord { Name = "2", X = 1, Code = "BT" }, new PointRecord { Name = "3", X = 2, Code = "BT fin" }, new PointRecord { Name = "4", X = 3, Code = "BT" },
            };
            var lp = LineBuilder.Build(pp, new CodeResolver(table, sf, true), new LineBuildOptions());
            Check(lp.Count == 1 && lp[0].Vertices.Count == 3, "sufijos propios ini y fin");
        }
    }
}
