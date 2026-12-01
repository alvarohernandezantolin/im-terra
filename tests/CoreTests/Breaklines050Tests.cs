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
        // ------------------------------------------------------------------ datos y volcados de el programa de referencia (Paso 0 de la 050)

        static string K050(string file) { return Pruebas25(Path.Combine("roturas_050", file)); }

        static double N050(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Los puntos de <c>Demo1.pun</c> tal como los tenía el programa de referencia: <c>nombre|código|x y z|nivel</c>.</summary>
        static List<PointRecord> Points050()
        {
            var res = new List<PointRecord>();
            foreach (string raw in File.ReadAllLines(K050("puntos050.txt")))
            {
                var f = raw.Split('|');
                var c = f[2].Split(' ');
                res.Add(new PointRecord { Name = f[0], Code = f[1], X = N050(c[0]), Y = N050(c[1]), Z = N050(c[2]) });
            }
            return res;
        }

        sealed class Dump050
        {
            public string Type, Layer;
            public bool Closed;
            public List<XYZ> Pts = new List<XYZ>();
        }

        /// <summary>Lee un volcado de <c>util050.lsp</c>: una línea de cabecera por entidad y una sangrada por vértice (<c>x y [z|-]</c>).</summary>
        static List<Dump050> ReadDump050(string name)
        {
            var res = new List<Dump050>();
            double elevation = 0;
            foreach (string raw in File.ReadAllLines(K050(name + ".txt")))
            {
                if (raw.Trim().Length == 0) continue;
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (!raw.StartsWith("    ", StringComparison.Ordinal))
                {
                    Func<string, string> field = key => f.Where(x => x.StartsWith(key + "=", StringComparison.Ordinal)).Select(x => x.Substring(key.Length + 1)).FirstOrDefault();
                    elevation = field("elev") == null ? 0 : N050(field("elev"));
                    res.Add(new Dump050 { Type = f[0], Layer = field("capa"), Closed = field("flags") != null && (int.Parse(field("flags"), CultureInfo.InvariantCulture) & 1) != 0 });
                    continue;
                }
                double z = f.Length > 2 && f[2] != "-" && !f[2].StartsWith("bulge", StringComparison.Ordinal) ? N050(f[2]) : elevation;
                res[res.Count - 1].Pts.Add(new XYZ(N050(f[0]), N050(f[1]), z));
            }
            return res;
        }

        static void Same050(IList<XYZ> got, IList<XYZ> want, string what, double tol = 0.001, bool z = true)
        {
            string text = " (IM-Terra: " + string.Join(" · ", got.Select(p => p.ToString())) + ")";
            Check(got.Count == want.Count, what + ": " + got.Count + " vértices y el programa de referencia tiene " + want.Count + text);
            for (int i = 0; i < got.Count; i++)
                Check(Math.Abs(got[i].X - want[i].X) <= tol && Math.Abs(got[i].Y - want[i].Y) <= tol && (!z || Math.Abs(got[i].Z - want[i].Z) <= tol),
                    what + ", vértice " + i + ": " + got[i] + " y el programa de referencia " + want[i]);
        }

        static string Names050(IEnumerable<PointRecord> pts) { return string.Join(",", pts.Select(p => p.Name)); }

        static PointRecord Pt050(string name, double x, double y, double z = 0, string code = "") { return new PointRecord { Name = name, X = x, Y = y, Z = z, Code = code }; }

        // ------------------------------------------------------------------ T1: puntos, números, intervalo y arco

        static void TestPointSequence()
        {
            var pts = new[] { 2, 3, 5, 6, 8, 9, 10, 11, 12 }.Select(n => Pt050(n.ToString(), n, 0, 100 + n)).ToList();

            Check(PointSequence.Nearest(pts, 5.4, 1).Name == "5", "el más cercano en planta");
            Check(PointSequence.Nearest(pts, 5000, 0).Name == "12", "a cualquier distancia");
            Check(PointSequence.Nearest(new List<PointRecord>(), 0, 0) == null, "sin puntos");

            var twice = new List<PointRecord> { Pt050("a1", 0, 0), Pt050("A1", 1, 0), Pt050("7", 2, 0) };
            int repeated;
            Check(PointSequence.ByName(twice, " A1 ", out repeated) == twice[0] && repeated == 1, "por nombre: el primero, sin distinguir mayúsculas, y dice cuántos más hay");
            Check(PointSequence.ByName(twice, "99", out repeated) == null, "un nombre que no existe");

            var r = PointSequence.Interval(pts, "2", "7", 1);
            Check(r.Error == null && Names050(r.Points) == "2,3,5,6", "huecos y final que falta: " + Names050(r.Points));
            Check(Names050(PointSequence.Interval(pts, "12", "8", -2).Points) == "12,10,8", "intervalo negativo");
            Check(Names050(PointSequence.Interval(pts, "4", "9", 1).Points) == "5,6,8,9", "inicial que falta");
            var wrong = PointSequence.Interval(pts, "2", "9", -1);
            Check(wrong.Error != null && wrong.Points.Count == 0, "signo al revés");
            Check(PointSequence.Interval(pts, "2", "9", 0).Error != null, "intervalo cero");
            Check(PointSequence.Interval(pts, "12", "40", 1).Error != null, "con un solo punto no hay línea");
            Check(PointSequence.Interval(pts, "ABC", "9", 1).Error != null && PointSequence.Interval(pts, "2", "x", 1).Error != null, "sin número");
            Check(PointSequence.DefaultStep("12", "8") == -1 && PointSequence.DefaultStep("2", "7") == 1, "intervalo propuesto");

            var named = new List<PointRecord> { Pt050("TPS1", 0, 0), Pt050("TPS2", 1, 0), Pt050("3", 2, 0), Pt050("TPS16", 3, 0), Pt050("TPS007", 4, 0), Pt050("TPS008", 5, 0) };
            Check(Names050(PointSequence.Interval(named, "TPS1", "16", 1).Points) == "TPS1,TPS2,TPS16", "con el prefijo del inicial: el «3» sin prefijo no entra");
            Check(Names050(PointSequence.Interval(named, "tps1", "TPS16", 1).Points) == "TPS1,TPS2,TPS16", "el final también puede llevar el prefijo");
            Check(Names050(PointSequence.Interval(named, "TPS007", "8", 1).Points) == "TPS007,TPS008", "con ceros a la izquierda");

            var line = new List<PointRecord>();
            Check(PointSequence.Append(line, pts[0]) && !PointSequence.Append(line, pts[0]) && PointSequence.Append(line, pts[1]) && PointSequence.Append(line, pts[0]), "no repite el punto seguido; sí más tarde");
            Check(line.Count == 3, "tres vértices");
            var v = PointSequence.Vertex(Pt050("z", 1, 2, double.NaN));
            Check(v.X == 1 && v.Y == 2 && v.Z == 0, "un punto sin cota va a 0");
        }

        static void TestPointSequenceOracle()
        {
            var pts = Points050();
            var line = new List<PointRecord>();
            int repeated;
            foreach (string name in new[] { "2", "3", "80", "80", "10" }) PointSequence.Append(line, PointSequence.ByName(pts, name, out repeated));
            var typed = ReadDump050("v2_numeros");
            Check(typed.Count == 1 && typed[0].Closed, "v2: una polilínea cerrada");
            Same050(line.Select(PointSequence.Vertex).ToList(), typed[0].Pts, "v2, por números");

            var interval = ReadDump050("v3_intervalo");
            Same050(PointSequence.Interval(pts, "2", "7", 1).Points.Select(PointSequence.Vertex).ToList(), interval[1].Pts, "v3 (2, 7, 1)");
            Same050(PointSequence.Interval(pts, "12", "8", -2).Points.Select(PointSequence.Vertex).ToList(), interval[2].Pts, "v3 (12, 8, -2)");
            Same050(PointSequence.Interval(pts, "4", "9", 1).Points.Select(PointSequence.Vertex).ToList(), interval[3].Pts, "v3 (4, 9, 1)");

            // el más cercano a lo que se tecleó en el programa de referencia (v8: cerca de los puntos 8 y 9)
            var near = new[] { PointSequence.Nearest(pts, 266, 301), PointSequence.Nearest(pts, 270, 311) };
            Same050(near.Select(PointSequence.Vertex).ToList(), ReadDump050("v8_cercano_recto")[1].Pts, "v8, punto más cercano");
        }

        static void TestThreePointArc()
        {
            XYZ a = new XYZ(0, 0, 10), m = new XYZ(5, 5, 12), b = new XYZ(10, 0, 20);
            foreach (var way in new[] { Tuple.Create(a, m, b), Tuple.Create(b, m, a) })
            {
                var arc = ThreePointArc.Build(way.Item1, way.Item2, way.Item3, 0.05);
                Check(CurveGeom.Dist(arc[0], way.Item1) < 1e-9 && CurveGeom.Dist(arc[arc.Count - 1], way.Item3) < 1e-9, "empieza y acaba en sus puntos");
                Check(arc.All(p => Math.Abs(CurveGeom.Dist(p, new XYZ(5, 0, 0)) - 5) < 1e-9), "todos en la circunferencia (centro 5,0 y radio 5)");
                for (int i = 1; i < arc.Count; i++)
                    Check(5 - CurveGeom.Dist(CurveGeom.Lerp(arc[i - 1], arc[i], 0.5), new XYZ(5, 0, 0)) <= 0.05 + 1e-9, "flecha de 0,05 como mucho");
                int at = arc.FindIndex(p => CurveGeom.Dist(p, m) < 1e-9);
                Check(at > 0 && Math.Abs(arc[at].Z - 12) < 1e-9, "pasa por el punto medio, con su cota");
                Check(arc.All(p => p.Y >= -1e-9), "por el lado del punto de paso");
                Check(Math.Abs(arc[0].Z - way.Item1.Z) < 1e-9 && Math.Abs(arc[arc.Count - 1].Z - way.Item3.Z) < 1e-9, "cotas de los extremos");
                // las cotas se reparten por la longitud del arco: a media longitud de un cuarto, media diferencia
                var half = arc[at / 2];
                double share = Math.Acos(Math.Max(-1, Math.Min(1, ((way.Item1.X - 5) * (half.X - 5) + way.Item1.Y * half.Y) / 25))) / (Math.PI / 2);
                Check(Math.Abs(half.Z - (way.Item1.Z + (12 - way.Item1.Z) * share)) < 1e-9, "cota según la longitud recorrida");
            }
            var straight = ThreePointArc.Build(new XYZ(0, 0, 1), new XYZ(1, 0, 2), new XYZ(2, 0, 3), 0.05);
            Check(straight.Count == 3 && straight[1].Z == 2, "alineados: dos tramos rectos");
            Check(ThreePointArc.Build(a, a, b, 0.05).Count == 2, "punto de paso repetido: un tramo recto");
        }

        // ------------------------------------------------------------------ T2: líneas por código

        static string Lines050(CodeBreaklineResult r)
        {
            return string.Join(" | ", r.Lines.Select(l => Names050(l.Points) + (l.Closed ? " (cerrada)" : "")));
        }

        static void CheckCode050(string codes, string code, string expected, string what, bool consecutive = false)
        {
            var pts = codes.Split(';').Select((c, i) => Pt050((i + 1).ToString(), i, 0, 0, c)).ToList();
            string got = Lines050(CodeBreaklines.Build(pts, code, consecutive));
            Check(got == expected, what + ": " + got);
        }

        static void TestCodeBreaklines()
        {
            CheckCode050("A;A;B;A", "A", "1,2,4", "sin marcas se une todo, en orden de número");
            CheckCode050("A I;A;A I;A", "A", "1,2 | 3,4", "cada I empieza una línea");
            CheckCode050("A;A F;A;A", "A", "1,2 | 3,4", "F termina; el siguiente sin marca abre otra");
            CheckCode050("A I;A;A C;A;A", "A", "1,2,3 (cerrada) | 4,5", "C cierra");
            CheckCode050("A;A C", "A", "1,2", "con dos vértices no se puede cerrar");
            CheckCode050("A F;A;A;A I", "A", "2,3", "las líneas de un punto no se dibujan");
            CheckCode050("X,A I;A,Y;Z,A F", "a", "1,2,3", "compuestos y sin distinguir mayúsculas");
            CheckCode050("A B;A;AB;A", "A", "2,4", "el código tiene que ser exacto");
            CheckCode050("A CI;A CC;A CF;A CP", "A", "1,2,3,4 (cerrada)", "marcas de arco: rectas, y CP cierra (D-7)");

            var gaps = new[] { "1", "2", "3", "5", "6", "9", "P7", "P8" }.Select((n, i) => Pt050(n, i, 0, 0, "A")).ToList();
            Check(Lines050(CodeBreaklines.Build(gaps, "A", true)) == "1,2,3 | 5,6 | P7,P8", "solo consecutivos: " + Lines050(CodeBreaklines.Build(gaps, "A", true)));
            var shuffled = new[] { "10", "2", "1" }.Select((n, i) => Pt050(n, i, 0, 0, "A")).ToList();
            Check(Lines050(CodeBreaklines.Build(shuffled, "A", false)) == "1,2,10", "orden por número, no de lista ni alfabético");

            var r = CodeBreaklines.Build(new List<PointRecord> { Pt050("1", 0, 0, 0, "A CI"), Pt050("2", 1, 0, 0, "A"), Pt050("3", 2, 0, 0, "B") }, "A", false);
            Check(r.Matched == 2 && r.ArcMarks == 1 && r.Singles == 0, "cuenta los puntos y las marcas de arco");
            r = CodeBreaklines.Build(new List<PointRecord> { Pt050("1", 0, 0, 0, "A") }, "A", false);
            Check(r.Lines.Count == 0 && r.Matched == 1 && r.Singles == 1, "un solo punto");
            Check(CodeBreaklines.Build(new List<PointRecord>(), "A", false).Matched == 0 && CodeBreaklines.Build(shuffled, "  ", false).Matched == 0, "sin puntos o sin código");
            var list = CodeBreaklines.CodesIn(new[] { Pt050("1", 0, 0, 0, "b I, a"), Pt050("2", 0, 0, 0, "A CI,B"), Pt050("3", 0, 0, 0, ""), Pt050("4", 0, 0, 0, null) });
            Check(string.Join(",", list) == "a,b", "lista de códigos: separa, quita las marcas y no repite: " + string.Join(",", list));
        }

        static void TestCodeBreaklinesOracle()
        {
            var pts = Points050();
            Check(string.Join(",", CodeBreaklines.CodesIn(pts)) == "AES,ALB,ARBOL,BMU,BT,CAS,CMI,EXP,LBD,LBI,LEL,LTE,PTE", "la lista de códigos de el programa de referencia: " + string.Join(",", CodeBreaklines.CodesIn(pts)));

            var lte = CodeBreaklines.Build(pts, "LTE", false);
            Check(Lines050(lte) == "40,42,46,47", "LTE: " + Lines050(lte));
            Same050(lte.Lines[0].Points.Skip(1).Select(PointSequence.Vertex).ToList(), ReadDump050("v6_codigo_LTE")[0].Pts, "v6 más el punto de inicio (D-1)");

            var bt = CodeBreaklines.Build(pts, "BT", false);
            Check(bt.Lines.Count == 3 && Names050(bt.Lines.Select(l => l.Points[0])) == "29,48,93", "BT: tres líneas que empiezan en sus I: " + Lines050(bt));
            var withoutStarts = bt.Lines.SelectMany(l => l.Points.Skip(1)).Select(PointSequence.Vertex).ToList();
            Same050(withoutStarts, ReadDump050("v5_codigo_BT_no")[0].Pts, "v5, quitando los inicios");

            // con «solo consecutivos» el programa de referencia dibujó 30-38 y 54-62; aquí entran además los inicios (29, y 48 con el 49)
            var runs = CodeBreaklines.Build(pts, "BT", true);
            Check(Lines050(runs) == "29,30,31,32,33,34,35,36,37,38 | 48,49 | 54,55,56,57,58,59,60,61,62", "consecutivos: " + Lines050(runs));
            var v4 = ReadDump050("v4_codigo_BT_si");
            var ours = new[] { runs.Lines[0].Points.Skip(1).ToList(), runs.Lines[2].Points };
            Same050(ours[0].Select(PointSequence.Vertex).ToList(), v4[v4.Count - 2].Pts, "v4, primera serie sin su inicio");
            Same050(ours[1].Select(PointSequence.Vertex).ToList(), v4[v4.Count - 1].Pts, "v4, segunda serie");
        }

        // ------------------------------------------------------------------ T3: desplazada paralela

        static List<XYZ> Base050()
        {
            return new List<XYZ> { new XYZ(280, 270, 46), new XYZ(280, 300, 48), new XYZ(300, 320, 50), new XYZ(330, 320, 50) };
        }

        static ParallelResult Parallel050(bool left, double sep, ParallelHeights mode = ParallelHeights.Repeat, double value = 0)
        {
            return ParallelLine.Build(Base050(), false, new ParallelOptions { Left = left, StartSeparation = sep, EndSeparation = sep, Heights = mode, Value = value });
        }

        static void TestBulgeFlatten()
        {
            var arc = ThreePointArc.FromBulge(new XYZ(0, 0, 1), new XYZ(10, 0, 3), 1, 0.05);
            Check(arc.All(p => Math.Abs(CurveGeom.Dist(p, new XYZ(5, 0, 0)) - 5) < 1e-9) && arc.Skip(1).Take(arc.Count - 2).All(p => p.Y < 0), "bulge positivo: antihorario, por debajo");
            Check(arc.Count > 4 && arc[0].Z == 1 && arc[arc.Count - 1].Z == 3, "con las cotas de los extremos");
            Check(ThreePointArc.FromBulge(new XYZ(0, 0, 0), new XYZ(10, 0, 0), -1, 0.05).Skip(1).First().Y > 0, "bulge negativo: por arriba");
            var flat = ThreePointArc.Flatten(new[] { new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(10, 10, 0) }, new[] { 0.0, 0.0, 0.0 }, true, 0.05);
            Check(flat.Count == 3, "sin arcos no cambia, y una cerrada no repite el primero");
            var closed = ThreePointArc.Flatten(new[] { new XYZ(0, 0, 0), new XYZ(10, 0, 0) }, new[] { 0.0, 1.0 }, true, 0.05);
            Check(closed.Count > 4 && closed[0].X == 0 && closed[closed.Count - 1].X < 10.001 && CurveGeom.Dist(closed[closed.Count - 1], closed[0]) > 1e-6, "el arco del tramo de cierre");
        }

        static void TestParallelLine()
        {
            var b = Base050();
            Check(!ParallelLine.IsLeft(b, false, new XYZ(290, 285, 0)) && ParallelLine.IsLeft(b, false, new XYZ(260, 285, 0)), "el lado lo da el punto");

            var r = Parallel050(false, 5);
            Check(r.Points.Count == 4 && r.Bevels == 0 && string.Join(",", r.Source) == "0,1,2,3", "un vértice por vértice");
            r = Parallel050(false, -5);
            Check(Math.Abs(r.Points[0].X - 285) < 1e-9, "el signo de la separación no cuenta");
            Check(Parallel050(true, 0).Points.Select((p, i) => CurveGeom.Dist(p, b[i])).Max() < 1e-9, "separación cero");

            Check(Parallel050(true, 2, ParallelHeights.Constant, 45).Points.All(p => p.Z == 45), "cota constante");
            var codes = ParallelLine.Build(b, false, new ParallelOptions { Left = true, StartSeparation = 2, EndSeparation = 2, Heights = ParallelHeights.Codes, Codes = new[] { "25", "BORDE", "-10", "MURO,5" } });
            Check(Math.Abs(codes.Points[0].Z - 46.25) < 1e-9 && codes.Points[1].Z == 48 && Math.Abs(codes.Points[2].Z - 49.9) < 1e-9 && Math.Abs(codes.Points[3].Z - 50.05) < 1e-9 && codes.WithoutNumber == 1,
                "por códigos: centímetros sobre la cota original; sin número, cero y se cuenta");
            var manual = ParallelLine.Build(b, false, new ParallelOptions { Left = true, StartSeparation = 2, EndSeparation = 2, Heights = ParallelHeights.Manual, Manual = new[] { 40, double.NaN, 41, double.NaN } });
            Check(manual.Points.Select(p => p.Z).SequenceEqual(new double[] { 40, 48, 41, 50 }), "manual: la dada o la original");

            // «Extremos» con pendiente: la separación crece con la longitud y cada vértice suma su tanto por ciento (D-3)
            var ends = ParallelLine.Build(b, false, new ParallelOptions { Left = true, StartSeparation = 2, EndSeparation = 6, Heights = ParallelHeights.Slope, Value = 10 });
            double total = 60 + Math.Sqrt(800);
            Check(Math.Abs(ends.Points[1].Z - (48 + 0.1 * (2 + 4 * 30 / total))) < 1e-9 && Math.Abs(ends.Points[2].Z - (50 + 0.1 * (2 + 4 * (total - 30) / total))) < 1e-9, "pendiente en los vértices intermedios");

            // esquina muy aguda: chaflán a partir de 10 veces la separación (D-5)
            var sharp = new List<XYZ> { new XYZ(0, 0, 1), new XYZ(100, 0, 2), new XYZ(0, 2, 3) };
            var cut = ParallelLine.Build(sharp, false, new ParallelOptions { Left = false, StartSeparation = 1, EndSeparation = 1 });
            Check(cut.Bevels == 1 && cut.Points.Count == 4 && cut.Points[1].Z == 2 && cut.Points[2].Z == 2 && cut.Points.All(p => p.X < 112), "chaflán por fuera de la punta: " + string.Join(" ", cut.Points));
            Check(string.Join(",", cut.Source) == "0,1,1,2", "los dos del chaflán son del mismo vértice");
            var back = ParallelLine.Build(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(0, 0, 0) }, false, new ParallelOptions { StartSeparation = 1, EndSeparation = 1 });
            Check(back.Bevels == 1 && back.Points.Count == 4, "media vuelta");

            var square = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(10, 10, 0), new XYZ(0, 10, 0) };
            var inner = ParallelLine.Build(square, true, new ParallelOptions { Left = true, StartSeparation = 1, EndSeparation = 1 });
            Check(inner.Closed && inner.Points.Count == 4 && inner.Points.All(p => (Math.Abs(p.X - 1) < 1e-9 || Math.Abs(p.X - 9) < 1e-9) && (Math.Abs(p.Y - 1) < 1e-9 || Math.Abs(p.Y - 9) < 1e-9)), "cerrada, por dentro");
            var doubled = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(20, 0, 0) };
            var straight = ParallelLine.Build(doubled, false, new ParallelOptions { Left = true, StartSeparation = 1, EndSeparation = 1 });
            Check(straight.Points.Count == 3 && straight.Points.All(p => Math.Abs(p.Y - 1) < 1e-9), "vértices repetidos y tramos alineados");
            Check(ThrowsInv(() => ParallelLine.Build(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(0, 0, 5) }, false, new ParallelOptions { StartSeparation = 1, EndSeparation = 1 })), "sin longitud en planta");
        }

        static void TestParallelLineOracle()
        {
            Same050(Parallel050(false, 5).Points, ReadDump050("v12_paralela_repetir")[1].Pts, "v12, repetir 5 a la derecha");
            Same050(Parallel050(true, 3, ParallelHeights.Shift, 0.5).Points, ReadDump050("v13_paralela_desplazar")[1].Pts, "v13, desplazar 0,5 a la izquierda");
            var ends = ParallelLine.Build(Base050(), false, new ParallelOptions { Left = true, StartSeparation = 2, EndSeparation = 6, Heights = ParallelHeights.Slope, Value = 10 });
            var v14 = ReadDump050("v14_paralela_pendiente_extremos")[1].Pts;
            Same050(new[] { ends.Points[0], ends.Points[3] }, new[] { v14[0], v14[3] }, "v14, los extremos");
            var negative = Parallel050(false, -5, ParallelHeights.Slope, 10).Points;
            var v15 = ReadDump050("v15_paralela_pendiente_negativa")[1].Pts;
            Same050(new[] { negative[0], negative[1], negative[3] }, new[] { v15[0], v15[1], v15[3] }, "v15, vértices 1, 2 y 4 (el 3 de el programa de referencia es incoherente)");
        }

        // ------------------------------------------------------------------ T4: cotas, 2D, 3D y aristas

        static List<XYZ> Flat050(params double[] xy)
        {
            var res = new List<XYZ>();
            for (int i = 0; i < xy.Length; i += 2) res.Add(new XYZ(xy[i], xy[i + 1], 0));
            return res;
        }

        static string Z050(double[] z) { return string.Join(" ", z.Select(v => double.IsNaN(v) ? "-" : v.ToString("0.###", CultureInfo.InvariantCulture))); }

        static void TestElevationAssign()
        {
            var points = new PointIndex(new[] { Pt050("1", 0, 0, 10), Pt050("2", 30, 0, 40), Pt050("3", 40, 0, double.NaN), Pt050("4", 50.0008, 0, 7) }, 0.001);
            double z;
            Check(points.TryZ(0.0005, 0, out z) && z == 10 && !points.TryZ(0.002, 0, out z), "coincide a 1 mm o menos");
            Check(!points.TryZ(40, 0, out z) && points.TryZ(50, 0, out z) && z == 7, "un punto sin cota no la da");
            Check(points.AllOn(Flat050(0, 0, 40, 0)) && !points.AllOn(Flat050(0, 0, 20, 0)), "todos los vértices sobre puntos (tengan cota o no)");

            var line = Flat050(0, 0, 10, 0, 30, 0, 45, 0);
            var r = ElevationAssign.Assign(line, false, points, null, false);
            Check(Z050(r.Z) == "10 - 40 -" && r.Missing == 2 && r.FromPoints == 2, "solo puntos: " + Z050(r.Z));
            SurfaceZ surface = delegate (double x, double y, out double h) { h = 100 + x; return x < 20; };
            r = ElevationAssign.Assign(line, false, points, surface, false);
            Check(Z050(r.Z) == "10 110 40 -" && r.FromSurface == 1 && r.Missing == 1, "el punto manda sobre la superficie: " + Z050(r.Z));
            r = ElevationAssign.Assign(line, false, points, null, true);
            Check(Z050(r.Z) == "10 20 40 55" && r.Interpolated == 2 && r.Missing == 0, "interpola y prolonga: " + Z050(r.Z));
            r = ElevationAssign.Assign(Flat050(0, 0, 10, 0, 20, 0), false, points, null, true);
            Check(r.Missing == 2, "con una sola cota no se interpola: " + Z050(r.Z));
            r = ElevationAssign.Assign(Flat050(0, 0, 10, 0, 30, 0, 30, 10, 0, 10), true, points, null, true);
            double back = 10 + 10 + 30 + 10; // de (30,0) a (0,0) dando la vuelta
            Check(r.Missing == 0 && Math.Abs(r.Z[1] - 20) < 1e-9 && Math.Abs(r.Z[3] - (40 - 30 * 10 / (back - 10))) < 1e-9, "cerrada: también dando la vuelta: " + Z050(r.Z));
            Check(ElevationAssign.Assign(line, false, null, null, false).Missing == 4, "sin fuentes");
        }

        static void TestSurfaceDrape()
        {
            // plano z = x + y partido por la diagonal de (10,0) a (0,10)
            var tin = new Tin(new double[] { 0, 10, 10, 0 }, new double[] { 0, 0, 10, 10 }, new double[] { 0, 10, 20, 10 }, new[] { 0, 1, 3, 1, 2, 3 });
            var r = SurfaceDrape.Drape(tin, new[] { new XYZ(-5, 4, 1), new XYZ(15, 4, 3) }, false);
            Check(r.Points.Count == 5 && string.Join(" ", r.Points.Select(p => p.X.ToString("0.#", CultureInfo.InvariantCulture))) == "-5 0 6 10 15", "vértices en los bordes y en la diagonal: " + string.Join(" ", r.Points));
            Check(r.Points[0].Z == 1 && r.Points[4].Z == 3 && Math.Abs(r.Points[1].Z - 4) < 1e-9 && Math.Abs(r.Points[2].Z - 10) < 1e-9 && Math.Abs(r.Points[3].Z - 14) < 1e-9, "fuera conserva la suya; dentro, la de la superficie");
            Check(r.Outside == 2 && r.Added == 3 && r.Inside == 0, "cuenta");
            r = SurfaceDrape.Drape(tin, new[] { new XYZ(5, 5, 0), new XYZ(10, 0.0004, 0) }, false);
            Check(r.Points.Count == 2 && Math.Abs(r.Points[0].Z - 10) < 1e-9 && r.Inside == 2, "un corte pegado a un vértice no se repite");
            r = SurfaceDrape.Drape(tin, new[] { new XYZ(1, 1, 0), new XYZ(9, 1, 0), new XYZ(9, 9, 0) }, true);
            Check(r.Points.Count > 3 && CurveGeom.Dist(r.Points[0], r.Points[r.Points.Count - 1]) > 0.5 && r.Points.All(p => Math.Abs(p.Z - p.X - p.Y) < 1e-9), "cerrada: con el tramo de cierre y sin repetir el primero");
        }

        static void TestElevationOracle()
        {
            var tin = SupFile.Read(K050("base050.SUP"));
            var after = ReadDump050("v18_cotas_superficie");
            foreach (var line in ReadDump050("v17_antes_cotas"))
            {
                var got = SurfaceDrape.Drape(tin, line.Pts, line.Closed);
                var want = after.First(d => CurveGeom.Dist(d.Pts[0], line.Pts[0]) < 0.001);
                Same050(got.Points, want.Pts, "v18, desde " + line.Pts[0]);
            }

            var points = new PointIndex(Points050(), 0.001);
            var flat = ReadDump050("v19_antes_2d");
            var flattened = ReadDump050("v20_despues_2d");
            var onPoints = flat.Where(l => points.AllOn(l.Pts)).ToList();
            Check(onPoints.Count == 1 && flattened.Count(l => l.Type == "LWPOLYLINE") == 1, "v20: solo la que pasa por puntos");
            Same050(onPoints[0].Pts, flattened.First(l => l.Type == "LWPOLYLINE").Pts, "v20, en planta", 0.001, false);

            SurfaceZ z = delegate (double x, double y, out double h) { return tin.TryGetZ(x, y, out h); };
            var before = ReadDump050("v21_antes_3d");
            var converted = ReadDump050("v22_despues_3d");
            foreach (var line in before)
            {
                var r = ElevationAssign.Assign(line.Pts, line.Closed, points, z, true);
                Check(r.Missing == 0, "v22: todos los vértices con cota");
                var want = converted.First(d => CurveGeom.Dist(d.Pts[0], line.Pts[0]) < 0.001);
                Same050(line.Pts.Select((p, i) => new XYZ(p.X, p.Y, r.Z[i])).ToList(), want.Pts, "v22, desde " + line.Pts[0]);
            }

            var interpolated = ReadDump050("v23_antes_3d_interp")[0];
            var ri = ElevationAssign.Assign(interpolated.Pts, false, points, null, true);
            Same050(interpolated.Pts.Select((p, i) => new XYZ(p.X, p.Y, ri.Z[i])).ToList(), ReadDump050("v24_despues_3d_interp")[0].Pts, "v24, puntos e interpolar");
        }

        // ------------------------------------------------------------------ T5: edición de vértices

        static string Edit050(VertexEdit e)
        {
            return string.Join(" ", e.Items.Select(i => (i.Source < 0 ? "+" : i.Source.ToString()) + "(" + i.Point.X.ToString("0.#", CultureInfo.InvariantCulture) + "," + i.Point.Z.ToString("0.#", CultureInfo.InvariantCulture) + ")" + (i.Straight ? "r" : "") + (i.Bulge.HasValue ? "b" + i.Bulge.Value.ToString("0.##", CultureInfo.InvariantCulture) : "")));
        }

        static CurveLine Row050(bool closed, params double[] xs)
        {
            return new CurveLine(xs.Select(x => new XYZ(x, 0, x / 10)), closed);
        }

        static void TestBreaklineVertexEdit()
        {
            var line = Row050(false, 0, 10, 20, 30);
            var moved = CurveVertexEdit.Move(line, 2, new XYZ(25, 0, 99));
            Check(Edit050(moved) == "0(0,0) 1(10,1)r +(25,99)r 3(30,3)" && moved.Removed == 1 && moved.Added == 1, "mover: con la cota del punto y rectos sus dos tramos: " + Edit050(moved));
            var inserted = CurveVertexEdit.InsertVertex(line, 1, new XYZ(15, 0, 99));
            Check(Edit050(inserted) == "0(0,0) 1(10,1)r +(15,99)r 2(20,2) 3(30,3)", "insertar con su cota: " + Edit050(inserted));
            var removed = CurveVertexEdit.RemoveAt(line, 1);
            Check(Edit050(removed) == "0(0,0)r 2(20,2) 3(30,3)" && removed.Removed == 1, "quitar: " + Edit050(removed));
            Check(CurveVertexEdit.RemoveAt(line, 0).Items.Count == 3, "también un extremo");
            Check(ThrowsInv(() => CurveVertexEdit.RemoveAt(Row050(false, 0, 10), 0)), "no deja menos de dos");
            Check(ThrowsInv(() => CurveVertexEdit.RemoveAt(Row050(true, 0, 10, 20), 0)), "una cerrada no baja de tres");

            var other = new[] { new XYZ(30, 0, 3), new XYZ(40, 0, 4), new XYZ(50, 0, 5) };
            var bulges = new[] { 0.5, -0.25, 0.0 };
            var tail = CurveVertexEdit.Join(line, other, bulges, 0.001);
            Check(Edit050(tail) == "0(0,0) 1(10,1) 2(20,2) 3(30,3)b0.5 +(40,4)b-0.25 +(50,5)b0" && tail.Added == 2, "unir al final, con sus arcos: " + Edit050(tail));
            var reversed = CurveVertexEdit.Join(line, other.Reverse().ToArray(), new[] { 0.25, -0.5, 0.0 }, 0.001);
            Check(Edit050(reversed) == Edit050(tail), "al final y al revés da lo mismo: " + Edit050(reversed));
            var ahead = new[] { new XYZ(-20, 0, -2), new XYZ(-10, 0, -1), new XYZ(0, 0, 0) };
            var head = CurveVertexEdit.Join(line, ahead, new[] { 0.5, -0.25, 0.0 }, 0.001);
            Check(Edit050(head) == "+(-20,-2)b0.5 +(-10,-1)b-0.25 0(0,0) 1(10,1) 2(20,2) 3(30,3)", "unir al principio: " + Edit050(head));
            var headReversed = CurveVertexEdit.Join(line, ahead.Reverse().ToArray(), new[] { 0.25, -0.5, 0.0 }, 0.001);
            Check(Edit050(headReversed) == Edit050(head), "al principio y al revés: " + Edit050(headReversed));
            Check(CurveVertexEdit.Join(line, new[] { new XYZ(30.0009, 0, 7), new XYZ(40, 0, 4) }, null, 0.001).Items.Count == 5, "a menos de 1 mm se tocan (manda el vértice de la primera)");
            Check(ThrowsInv(() => CurveVertexEdit.Join(line, new[] { new XYZ(30.002, 0, 3), new XYZ(40, 0, 4) }, null, 0.001)), "sin tocarse no se unen");
            Check(ThrowsInv(() => CurveVertexEdit.Join(Row050(true, 0, 10, 20), other, null, 0.001)), "una cerrada no admite uniones");
        }

        static void TestBreaklineVertexEditOracle()
        {
            var pts = Points050();
            int repeated;
            Func<string, XYZ> at = name => PointSequence.Vertex(PointSequence.ByName(pts, name, out repeated));
            var line = ReadDump050("v25_antes_mod")[0].Pts;

            var edit = CurveVertexEdit.Move(new CurveLine(line, false), 3, at("8"));
            edit = CurveVertexEdit.InsertVertex(edit.ToLine(), 2, at("6"));
            Same050(edit.ToLine().Pts, ReadDump050("v26_despues_mod")[0].Pts, "v26, mover e insertar");

            edit = CurveVertexEdit.RemoveAt(edit.ToLine(), 1);
            Same050(edit.ToLine().Pts, ReadDump050("v27_despues_borrar")[0].Pts, "v27, borrar");

            var other = ReadDump050("v28_antes_unir").First(d => d.Layer == "ROT-LINEAS" && d.Pts.Count == 2).Pts;
            edit = CurveVertexEdit.Join(edit.ToLine(), other, null, 0.001);
            Same050(edit.ToLine().Pts, ReadDump050("v29_despues_unir").First(d => d.Layer == "ROT-LINEAS").Pts, "v29, unir");
        }
    }
}
