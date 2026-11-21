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
        static void CheckBulge(double[] pts, double e1, double e2, string what)
        {
            bool ok = ArcBuilder.TryBulges(pts[0], pts[1], pts[2], pts[3], pts[4], pts[5], out double b1, out double b2);
            Check(ok && Math.Abs(b1 - e1) < 1e-4 && Math.Abs(b2 - e2) < 1e-4, what + ": " + b1.ToString("0.0000", CultureInfo.InvariantCulture) + " y " + b2.ToString("0.0000", CultureInfo.InvariantCulture) + " (esperados " + e1 + " y " + e2 + ")");
        }

        /// <summary>Compara vértices y curvaturas (x, y, bulge) de una línea con tolerancia <paramref name="tol"/>.</summary>
        static void CheckDetail(CodeLine l, double[][] exp, bool closed, string what, double tol = 3e-4)
        {
            Check(l != null, what + ": no hay línea");
            string got = string.Join(" ", l.Vertices.Select(v => "(" + N(v.X) + "," + N(v.Y) + ",b=" + v.Bulge.ToString("0.0000", CultureInfo.InvariantCulture) + ")"));
            bool ok = l.Closed == closed && l.Vertices.Count == exp.Length;
            for (int i = 0; ok && i < exp.Length; i++)
                ok = Math.Abs(l.Vertices[i].X - exp[i][0]) < tol && Math.Abs(l.Vertices[i].Y - exp[i][1]) < tol && Math.Abs(l.Vertices[i].Bulge - exp[i][2]) < tol;
            Check(ok, what + " (cerrada=" + closed + "): " + got + (l.Closed == closed ? "" : " [cerrada=" + l.Closed + "]"));
        }

        static CodeLine LineOf(IEnumerable<CodeLine> lines, string layer, int nth = 0) => lines.Where(l => l.Entry.Layer == layer).Skip(nth).FirstOrDefault();

        /// <summary>Spec 010, RF-10: curvatura de cada tramo de un arco por tres puntos.</summary>
        static void TestArcBulges()
        {
            // Semicircunferencia antihoraria por (10,0), (15,5), (10,10): dos tramos de 90°
            CheckBulge(new double[] { 10, 0, 15, 5, 10, 10 }, 0.4142, 0.4142, "semicircunferencia antihoraria");
            // Horaria: signo negativo
            CheckBulge(new double[] { 5, 65, 10, 65, 10, 60 }, -0.4142, -0.4142, "semicircunferencia horaria");
            // Barridos de el programa de referencia (punto medio en el centro del arco): bulge = tan(barrido/8)
            foreach (var par in new[] { new[] { 30.0, 0.0655 }, new[] { 45.0, 0.0985 }, new[] { 90.0, 0.1989 }, new[] { 120.0, 0.2679 }, new[] { 270.0, 0.6682 } })
            {
                double r = 10, sw = par[0] * Math.PI / 180;
                CheckBulge(new[] { r, 0, r * Math.Cos(sw / 2), r * Math.Sin(sw / 2), r * Math.Cos(sw), r * Math.Sin(sw) }, par[1], par[1], "barrido " + par[0] + "°");
            }
            // Punto medio fuera del centro del arco: cada tramo con su ángulo (centro (10,110), r 10: −90°, −30° y 90°)
            CheckBulge(new double[] { 10, 100, 18.66, 105, 10, 120 }, 0.2679, 0.5773, "CC fuera del medio");
            // Coordenadas grandes (UTM): mismo resultado trasladando
            CheckBulge(new double[] { 500010, 4100000, 500015, 4100005, 500010, 4100010 }, 0.4142, 0.4142, "coordenadas UTM");
            // Alineados o repetidos: tramos rectos
            Check(!ArcBuilder.TryBulges(0, 0, 5, 0, 10, 0, out double a, out double b) && a == 0 && b == 0, "tres puntos alineados");
            Check(!ArcBuilder.TryBulges(0, 0, 0, 0, 10, 0, out a, out b) && a == 0 && b == 0, "primer y segundo punto iguales");
            Check(!ArcBuilder.TryBulges(0, 0, 5, 5, 5, 5, out a, out b) && a == 0 && b == 0, "segundo y tercer punto iguales");
        }

        /// <summary>Spec 010, RF-10: arcos CI/CC/CF y cierre CP frente a los volcados de el programa de referencia (arcos_prueba, arcos2, arcos3 y huecos).</summary>
        static void TestArcsOracle()
        {
            // arcos2_prueba.pun (salida_7): LBD cerrada con CP (repite el primer vértice), CT cerrada con C, EXP abierta; LBI, AT y CAMINO sin arco
            var g = BuildLines("arcos2_prueba.pun", true, true, true, arcs: true, skipPoint: "34");
            CheckDetail(LineOf(g, "LBD"), new[] { new[] { 0.0, 0, 0 }, new[] { 10.0, 0, .4142 }, new[] { 15.0, 5, .4142 }, new[] { 10.0, 10, 0 }, new[] { 0.0, 10, 0 }, new[] { 0.0, 0, 0 } }, true, "arcos2 LBD con CP");
            CheckDetail(LineOf(g, "CT"), new[] { new[] { 0.0, 30, 0 }, new[] { 10.0, 30, .4142 }, new[] { 15.0, 35, .4142 }, new[] { 10.0, 40, 0 }, new[] { 0.0, 40, 0 } }, true, "arcos2 CT con C");
            CheckDetail(LineOf(g, "EXP"), new[] { new[] { 0.0, 60, 0 }, new[] { 10.0, 60, .4142 }, new[] { 15.0, 65, .4142 }, new[] { 10.0, 70, 0 }, new[] { 0.0, 70, 0 } }, false, "arcos2 EXP");
            CheckDetail(LineOf(g, "LBI"), new[] { new[] { 0.0, 110, 0 }, new[] { 10.0, 110, 0 }, new[] { 15.0, 115, 0 }, new[] { 10.0, 120, 0 } }, false, "arcos2 LBI (CI y CF sin CC: recto)");
            CheckDetail(LineOf(g, "ALTO_TALUD"), new[] { new[] { 0.0, 130, 0 }, new[] { 10.0, 130, 0 }, new[] { 10.0, 140, 0 } }, false, "arcos2 AT (CC suelto: recto)");
            CheckDetail(LineOf(g, "CAMINO"), new[] { new[] { 0.0, 90, 0 }, new[] { 10.0, 90, 0 }, new[] { 10.0, 100, 0 }, new[] { 15.0, 95, 0 }, new[] { 0.0, 100, 0 } }, false, "arcos2 CAMINO (CI y CC sin CF: recto)");

            // arcos3_prueba.pun (salida_8): seis barridos, CI a 0° y CC en el medio
            g = BuildLines("arcos3_prueba.pun", true, true, true, arcs: true);
            CheckDetail(LineOf(g, "EXP"), new[] { new[] { -5.0, 0, 0 }, new[] { 10.0, 0, .0655 }, new[] { 9.659, 2.588, .0655 }, new[] { 8.66, 5, 0 }, new[] { -5.0, -5, 0 } }, false, "arcos3 30°");
            CheckDetail(LineOf(g, "LBD"), new[] { new[] { -5.0, 40, 0 }, new[] { 10.0, 40, .1922 }, new[] { 7.254, 46.884, .1922 }, new[] { 0.523, 49.986, 0 }, new[] { -5.0, 35, 0 } }, false, "arcos3 87°");
            CheckDetail(LineOf(g, "CT"), new[] { new[] { -5.0, 80, 0 }, new[] { 10.0, 80, .1989 }, new[] { 7.071, 87.071, .1989 }, new[] { 0.0, 90, 0 }, new[] { -5.0, 75, 0 } }, false, "arcos3 90°");
            CheckDetail(LineOf(g, "LBI"), new[] { new[] { -5.0, 120, 0 }, new[] { 10.0, 120, .2679 }, new[] { 5.0, 128.66, .2679 }, new[] { -5.0, 128.66, 0 }, new[] { -5.0, 115, 0 } }, false, "arcos3 120°");
            CheckDetail(LineOf(g, "ALTO_TALUD"), new[] { new[] { -5.0, 160, 0 }, new[] { 10.0, 160, .6682 }, new[] { -7.071, 167.071, .6682 }, new[] { 0.0, 150, 0 }, new[] { -5.0, 155, 0 } }, false, "arcos3 270°");
            CheckDetail(LineOf(g, "CAMINO"), new[] { new[] { -5.0, 200, 0 }, new[] { 10.0, 200, .0985 }, new[] { 9.239, 203.827, .0985 }, new[] { 7.071, 207.071, 0 }, new[] { -5.0, 195, 0 } }, false, "arcos3 45°");

            // arcos_prueba.pun (salida_6): CT horaria con CP, 6 vértices y primer vértice repetido
            g = BuildLines("arcos_prueba.pun", true, true, true, arcs: true);
            CheckDetail(LineOf(g, "CT"), new[] { new[] { 0.0, 60, 0 }, new[] { 5.0, 65, -.4142 }, new[] { 10.0, 65, -.4142 }, new[] { 10.0, 60, 0 }, new[] { 5.0, 57, 0 }, new[] { 0.0, 60, 0 } }, true, "arcos_prueba CT horaria con CP");
            // CAMINO,CI y CAMINO,CF: el código compuesto «CAMINO,CI» no es un sufijo; los puntos siguen siendo de CAMINO y la línea queda recta
            CheckDetail(LineOf(g, "CAMINO"), new[] { new[] { 0.0, 40, 0 }, new[] { 5.0, 45, 0 }, new[] { 10.0, 40, 0 }, new[] { 15.0, 40, 0 } }, false, "arcos_prueba CAMINO,CI (recto)");

            // huecos_prueba.pun (salida_13): CC fuera del medio (0,2679 y 0,5773) y arcos horarios; un punto normal antes de CI no impide el arco
            g = BuildLines("huecos_prueba.pun", true, true, true, arcs: true);
            CheckDetail(LineOf(g, "EXP"), new[] { new[] { 0.0, 100, 0 }, new[] { 10.0, 100, .2679 }, new[] { 18.66, 105, .5773 }, new[] { 10.0, 120, 0 }, new[] { 30.0, 120, 0 } }, false, "huecos EXP: CC fuera del medio", 2e-4);
            CheckDetail(LineOf(g, "BAJO_TALUD"), new[] { new[] { 0.0, 160, 0 }, new[] { 10.0, 160, -.4078 }, new[] { 15.0, 165, -.357 }, new[] { 20.0, 161, 0 }, new[] { 30.0, 160, 0 } }, false, "huecos BT: horario", 2e-4);
            CheckDetail(LineOf(g, "CT"), new[] { new[] { 0.0, 180, 0 }, new[] { 5.0, 180, 0 }, new[] { 10.0, 180, -.4078 }, new[] { 15.0, 185, -.357 }, new[] { 20.0, 181, 0 }, new[] { 30.0, 180, 0 } }, false, "huecos CT: punto normal antes de CI", 2e-4);

            // DIFERENCIA CONOCIDA con el programa de referencia: con la cuerda CI–CF horizontal el programa de referencia no dibuja el arco y IM-Terra sí (semicircunferencia horaria)
            CheckDetail(LineOf(g, "LBI"), new[] { new[] { 0.0, 140, 0 }, new[] { 10.0, 140, -.4142 }, new[] { 15.0, 145, -.4142 }, new[] { 20.0, 140, 0 }, new[] { 30.0, 140, 0 } }, false, "huecos LBI: cuerda horizontal (el programa de referencia no la dibuja; IM-Terra sí)");
        }

        /// <summary>Reglas de los arcos con casos sintéticos.</summary>
        static void TestArcRules()
        {
            var table = new List<CodeEntry> { new CodeEntry { Code = "A", Kind = CodeKind.Line, Layer = "A" } };
            Func<string[], double[][], bool, bool, List<CodeLine>> build = (codes, xy, suf, arcs) =>
            {
                var pts = new List<PointRecord>();
                for (int i = 0; i < codes.Length; i++) pts.Add(new PointRecord { Name = (i + 1).ToString(), X = xy[i][0], Y = xy[i][1], Z = xy[i].Length > 2 ? xy[i][2] : 0, Code = codes[i] });
                return LineBuilder.Build(pts, new CodeResolver(table, new CodeSuffixes(), true), new LineBuildOptions { UseSuffixes = suf, BuildArcs = arcs });
            };
            var arc = new[] { "A I", "A CI", "A CC", "A CF", "A" };
            var xy = new[] { new[] { 0.0, 0 }, new[] { 10.0, 0 }, new[] { 15.0, 5 }, new[] { 10.0, 10 }, new[] { 0.0, 10 } };

            // BuildArcs = false: las marcas se conservan y no hay curvatura
            var l = build(arc, xy, true, false);
            Check(l.Count == 1 && l[0].Vertices.All(v => v.Bulge == 0) && l[0].ArcSegments == 0 && l[0].Vertices[1].Mark == SuffixKind.ArcStart, "sin BuildArcs no hay curvatura pero se conservan las marcas");
            // Sin sufijos no hay arcos
            l = build(arc, xy, false, true);
            Check(l.Count == 1 && l[0].Vertices.All(v => v.Bulge == 0) && l[0].Vertices.Count == 5, "sin sufijos no hay arcos");
            // Con arco: dos tramos con curvatura
            l = build(arc, xy, true, true);
            Check(l.Count == 1 && l[0].ArcSegments == 2 && l[0].Vertices[1].Bulge > 0.41 && l[0].Vertices[2].Bulge > 0.41 && l[0].Vertices[0].Bulge == 0 && l[0].Vertices[3].Bulge == 0, "arco con dos tramos");

            // Dos arcos seguidos y uno suelto después
            var codes2 = new[] { "A I", "A CI", "A CC", "A CF", "A CI", "A CC", "A CF", "A" };
            var xy2 = new[] { new[] { 0.0, 0 }, new[] { 10.0, 0 }, new[] { 15.0, 5 }, new[] { 10.0, 10 }, new[] { 10.0, 20 }, new[] { 15.0, 25 }, new[] { 10.0, 30 }, new[] { 0.0, 30 } };
            l = build(codes2, xy2, true, true);
            Check(l.Count == 1 && l[0].ArcSegments == 4 && l[0].Vertices[4].Bulge > 0.41 && l[0].Vertices[5].Bulge > 0.41, "dos arcos seguidos: " + l[0].ArcSegments + " tramos");

            // Marcas incompletas o desordenadas: ni CI-CF sin CC, ni CC-CF, ni CF-CC-CI
            foreach (var malo in new[] { new[] { "A I", "A CI", "A CF", "A", "A" }, new[] { "A I", "A", "A CC", "A CF", "A" }, new[] { "A I", "A CF", "A CC", "A CI", "A" }, new[] { "A I", "A CI", "A", "A CC", "A CF" } })
            {
                var xy5 = new[] { new[] { 0.0, 0 }, new[] { 10.0, 0 }, new[] { 15.0, 5 }, new[] { 10.0, 10 }, new[] { 0.0, 10 } };
                l = build(malo, xy5, true, true);
                Check(l.Count == 1 && l[0].ArcSegments == 0, "no es un arco: " + string.Join(",", malo));
            }

            // Tres puntos alineados: tramos rectos
            l = build(new[] { "A I", "A CI", "A CC", "A CF" }, new[] { new[] { 0.0, 0 }, new[] { 10.0, 0 }, new[] { 20.0, 0 }, new[] { 30.0, 0 } }, true, true);
            Check(l.Count == 1 && l[0].ArcSegments == 0, "alineados: sin arco");

            // CP cierra repitiendo el primer vértice; C cierra sin repetirlo
            l = build(new[] { "A I", "A CI", "A CC", "A CF", "A CP" }, xy, true, true);
            Check(l.Count == 1 && l[0].Closed && l[0].Vertices.Count == 6 && l[0].Vertices[5].X == 0 && l[0].Vertices[5].Y == 0 && l[0].Vertices[5].Bulge == 0, "CP cierra repitiendo el primer vértice");
            l = build(new[] { "A I", "A CI", "A CC", "A CF", "A C" }, xy, true, true);
            Check(l.Count == 1 && l[0].Closed && l[0].Vertices.Count == 5, "C cierra sin repetir");
            // CP con menos de 3 vértices: sin cierre
            l = build(new[] { "A I", "A CP" }, new[] { new[] { 0.0, 0 }, new[] { 5.0, 0 } }, true, true);
            Check(l.Count == 1 && !l[0].Closed && l[0].Vertices.Count == 2, "CP con 2 vértices no cierra");
            // CP sin línea abierta se ignora
            Check(build(new[] { "A CP", "A" }, new[] { new[] { 0.0, 0 }, new[] { 5.0, 0 } }, true, true).Count == 0, "CP sin I");

            // Arco en una línea 3D: la curvatura se calcula en planta y la línea sigue siendo 3D (el dibujo lo trata)
            var xz = new[] { new[] { 0.0, 0, 1 }, new[] { 10.0, 0, 2 }, new[] { 15.0, 5, 3 }, new[] { 10.0, 10, 4 }, new[] { 0.0, 10, 5 } };
            l = build(arc, xz, true, true);
            Check(l.Count == 1 && !l[0].ConstantZ && l[0].ArcSegments == 2, "arco en línea 3D");
        }
    }
}
