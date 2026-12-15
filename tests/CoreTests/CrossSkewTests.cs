using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de los transversales esviados (spec 037a). Oráculos de referencia en <c>_pruebas\transversales_037</c> (§48).</summary>
    static partial class Program
    {
        static string T037(string file) { return Pruebas25(Path.Combine("transversales_037", file)); }

        /// <summary>Un corte de un .TRE leído solo para las pruebas (T0): esviaje, vértices y PK de cada vértice.</summary>
        sealed class OracleCut
        {
            public double Skew;
            public int Declared;
            public double Pk;
            public readonly List<TraPoint> Points = new List<TraPoint>();
        }

        /// <summary>Lector mínimo e independiente de <c>TreFile</c>: línea «n,esviaje» y vértices «PK distancia cota código».</summary>
        static List<OracleCut> ReadOracleTre(string path)
        {
            var cuts = new List<OracleCut>();
            OracleCut cur = null;
            foreach (string raw in File.ReadAllLines(path, System.Text.Encoding.GetEncoding(28591)))
            {
                string l = raw.Trim();
                if (l.Length == 0) continue;
                if (l.IndexOf(',') >= 0)
                {
                    string[] h = l.Split(',');
                    cur = new OracleCut { Declared = int.Parse(h[0], CultureInfo.InvariantCulture), Skew = double.Parse(h[1], CultureInfo.InvariantCulture) };
                    cuts.Add(cur);
                }
                else
                {
                    string[] p = l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    cur.Pk = double.Parse(p[0], CultureInfo.InvariantCulture);
                    cur.Points.Add(new TraPoint { Offset = double.Parse(p[1], CultureInfo.InvariantCulture), Elevation = double.Parse(p[2], CultureInfo.InvariantCulture), Layer = p.Length > 3 ? p[3] : "" });
                }
            }
            return cuts;
        }

        /// <summary>T0.1 (RF-3): los dos oráculos de referencia tienen los cortes, esviajes y vértices anotados en §48.1.</summary>
        static void TestSkewOracleFiles()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_a_cortar.TRE"))) return;
                var a = ReadOracleTre(T037("esv_a_cortar.TRE"));
                Check(a.Select(c => c.Pk).SequenceEqual(new[] { 10.0, 20, 30, 40, 45, 50 }), "A: PK " + string.Join(" ", a.Select(c => c.Pk)));
                Check(a.Select(c => c.Skew).SequenceEqual(new[] { 20.0, 20, 20, -30, -30, -30 }), "A: esviajes");
                Check(a.Select(c => c.Points.Count).SequenceEqual(new[] { 20, 21, 23, 23, 19, 21 }), "A: vértices " + string.Join(" ", a.Select(c => c.Points.Count)));
                Check(a.All(c => c.Declared == c.Points.Count), "A: el n de cada cabecera coincide con sus vértices");
                var b = ReadOracleTre(T037("esv_b_repetir.TRE"));
                Check(b.Select(c => c.Pk).SequenceEqual(new[] { 10.0, 11, 20, 21, 30, 31 }), "B: PK " + string.Join(" ", b.Select(c => c.Pk)));
                Check(b.Select(c => c.Skew).SequenceEqual(new[] { 0.0, 0, 60, 60, 100, 100 }), "B: esviajes");
                Check(b.Select(c => c.Points.Count).SequenceEqual(new[] { 21, 21, 24, 26, 28, 28 }), "B: vértices " + string.Join(" ", b.Select(c => c.Points.Count)));
                Check(b.All(c => c.Declared == c.Points.Count), "B: el n de cada cabecera coincide con sus vértices");
            });
        }

        /// <summary>
        /// Candidato de generación de T0.2: la recta del corte es la normal al eje girada <paramref name="skewGon"/> × <paramref name="sign"/>
        /// (sentido antihorario con signo +1); distancias sobre la recta, la izquierda negativa. Devuelve (distancia, cota) de cada cruce con el TIN.
        /// </summary>
        static List<TraPoint> SkewCandidate(PlanAxis axis, ISurface sup, double pk, double skewGon, int sign, double left, double right)
        {
            AxisPoint ap = AxisQuery.PointAt(axis, pk);
            double az = AxisMath.GonToRad(ap.Azimuth);
            double dx = Math.Sin(az), dy = Math.Cos(az);
            double nx = -dy, ny = dx;
            double th = AxisMath.GonToRad(skewGon) * sign;
            double c = Math.Cos(th), s = Math.Sin(th);
            double mx = nx * c - ny * s, my = nx * s + ny * c;
            var line = new Alignment(new[]
            {
                new XYZ(ap.X + mx * left, ap.Y + my * left, 0),
                new XYZ(ap.X - mx * right, ap.Y - my * right, 0)
            });
            var list = new List<TraPoint>();
            foreach (var p in line.Sample(sup, 0, true))
            {
                if (double.IsNaN(p.Z) || double.IsInfinity(p.Z)) continue;
                list.Add(new TraPoint { Offset = p.Dist - left, Elevation = p.Z, Layer = RefProgram.Code });
            }
            for (int i = 1; i < list.Count; ) { if (list[i].Offset - list[i - 1].Offset < 0.0006) list.RemoveAt(i); else i++; }
            return list;
        }

        /// <summary>Error máximo (m) entre un candidato y un corte del oráculo; 1e9 si no tienen los mismos vértices (descontando el del eje añadido).</summary>
        static double SkewMismatch(List<TraPoint> got, OracleCut want)
        {
            var w = want.Points;
            // la referencia garantiza un vértice en el eje; el candidato no lo añade: se ignoran los vértices a menos de 1 mm del eje en ambos lados
            Func<TraPoint, bool> notAxis = p => Math.Abs(p.Offset) >= 0.001;
            var g2 = got.Where(notAxis).ToList(); var w2 = w.Where(notAxis).ToList();
            if (g2.Count != w2.Count) return 1e9;
            double m = 0;
            for (int i = 0; i < w2.Count; i++)
                m = Math.Max(m, Math.Max(Math.Abs(g2[i].Offset - w2[i].Offset), Math.Abs(g2[i].Elevation - w2[i].Elevation)));
            return m;
        }

        /// <summary>T1.1 (RF-1): leer y escribir un .TRE de referencia lo deja idéntico byte a byte; incoherencias y errores de formato.</summary>
        static void TestTreRoundTrip()
        {
            // Casos sin oráculo: siempre se ejecutan
            const string ok = "2,20.000\r\n  10.000   -1.000  100.000 " + RefProgram.Code + "\r\n  10.000    0.000  100.500 " + RefProgram.Code + "\r\n1,-30.000\r\n  10.000   -0.000  101.000\r\n";
            var d = TreFile.Parse(ok, null);
            Check(d.Profiles.Count == 2, "dos cortes con el mismo PK y distinto esviaje: " + d.Profiles.Count);
            Check(d.Profiles[0].Skew == 20 && d.Profiles[1].Skew == -30 && d.Profiles[0].Pk == 10 && d.Profiles[1].Pk == 10, "PK y esviaje");
            Check(d.Profiles[1].Points[0].Layer == null, "vértice sin código");
            Check(d.Issues.Count == 0, "sin incidencias");
            Check(TreFile.ToText(d) == ok, "idéntico: " + TreFile.ToText(d));
            var bad = TreFile.Parse("3,20.000\r\n  10.000   -1.000  100.000 " + RefProgram.Code + "\r\n  10.000    0.000  100.500 " + RefProgram.Code + "\r\n", "x.TRE");
            Check(bad.Issues.Count == 1 && bad.Profiles[0].Points.Count == 2, "n incoherente: una incidencia y los vértices reales");
            Check(TreFile.ToText(bad).StartsWith("2,20.000"), "al escribir n es el número real de vértices");
            Check(ThrowsFormat(() => TreFile.Parse("  10.000   -1.000  100.000 " + RefProgram.Code + "\r\n", "x.TRE")), "vértice antes de la cabecera");
            Check(ThrowsFormat(() => TreFile.Parse("a,b\r\n  10.000   -1.000  100.000\r\n", "x.TRE")), "cabecera no numérica");
            Check(ThrowsFormat(() => TreFile.Parse("1,20.000\r\n", "x.TRE")), "fichero sin vértices");
            Check(ThrowsFormat(() => TreFile.Parse("1,20.000\r\n  10.000   -1.000\r\n", "x.TRE")), "vértice incompleto");
            Check(ThrowsArg(() => TreFile.ToText(new TraDocument())), "documento vacío");
            var nan = new TraDocument(); var pr = new TraProfile { Pk = 1, Skew = double.NaN }; pr.Points.Add(new TraPoint { Offset = 0, Elevation = 1 }); nan.Profiles.Add(pr);
            Check(ThrowsArg(() => TreFile.ToText(nan)), "esviaje no finito");

            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_a_cortar.TRE"))) return;
                foreach (string f in new[] { "esv_a_cortar.TRE", "esv_b_repetir.TRE" })
                {
                    string path = T037(f);
                    var doc = TreFile.Read(path);
                    Check(doc.Issues.Count == 0, f + ": incidencias " + doc.Issues.Count);
                    Check(doc.HeaderLines.Count == 0, f + ": sin cabecera");
                    string text = TreFile.ToText(doc);
                    var want = File.ReadAllBytes(path); var got = RoadText.Latin1.GetBytes(text);
                    Check(got.SequenceEqual(want), f + ": ida y vuelta idéntica byte a byte (" + got.Length + " frente a " + want.Length + ")");
                }
                var a = TreFile.Read(T037("esv_a_cortar.TRE"));
                Check(a.Profiles.Select(p => p.Skew).SequenceEqual(new[] { 20.0, 20, 20, -30, -30, -30 }), "A: esviajes");
                Check(a.Profiles.Select(p => p.Points.Count).SequenceEqual(new[] { 20, 21, 23, 23, 19, 21 }), "A: vértices");
            });
        }

        /// <summary>T1.2 (RF-1): las operaciones de CrossEdit que copian perfiles conservan el esviaje de cada corte.</summary>
        static void TestSkewKeptByEdit()
        {
            var doc = new TraDocument();
            double[] skews = { 20, -30, 0 };
            for (int i = 0; i < 3; i++)
            {
                var p = new TraProfile { Pk = 10 * (i + 1), Skew = skews[i] };
                p.Points.Add(new TraPoint { Offset = -2, Elevation = 100, Layer = RefProgram.Code });
                p.Points.Add(new TraPoint { Offset = 0, Elevation = 101, Layer = RefProgram.Code });
                p.Points.Add(new TraPoint { Offset = 2, Elevation = 100, Layer = RefProgram.Code });
                doc.Profiles.Add(p);
            }
            Func<TraDocument, double[]> sk = d => d.Profiles.Select(p => p.Skew).ToArray();
            Check(sk(CrossEdit.Clone(doc)).SequenceEqual(skews), "Clone");
            Check(sk(CrossEdit.ShiftPk(doc, 100)).SequenceEqual(skews), "ShiftPk");
            Check(sk(CrossEdit.ShiftAxis(doc, 1)).SequenceEqual(skews), "ShiftAxis");
            Check(sk(CrossEdit.ShiftElevation(doc, 1)).SequenceEqual(skews), "ShiftElevation");
            Check(sk(CrossEdit.Invert(doc, false, true)).SequenceEqual(skews), "Invert (distancias): el esviaje se conserva tal cual");
            Check(sk(CrossEdit.Invert(doc, true, false)).SequenceEqual(skews.Reverse()), "Invert (avance): los cortes se invierten con su esviaje");
            Check(sk(CrossEdit.Extend(doc, 5, true, true, false, 0, 100)).SequenceEqual(skews), "Extend");
            Check(sk(CrossEdit.FilterByPk(doc, new double[] { 10, 30 }, 0.001)).SequenceEqual(new[] { 20.0, 0 }), "FilterByPk");
        }

        /// <summary>T2.1 (RF-2): lista de PK esviados .TED: ida y vuelta del oráculo y expansión a cortes.</summary>
        static void TestTedRoundTripExpand()
        {
            var g = TedFile.Parse("10.000,11.000,1,0.000\r\n20.000,21.000,1,60.000\r\n\r\n30.000,31.000,1,100.000\r\n", null);
            Check(g.Count == 3 && g[1].PkStart == 20 && g[1].PkEnd == 21 && g[1].Interval == 1 && g[1].Skew == 60 && g[2].Skew == 100, "lectura de tres grupos");
            Check(TedFile.ToText(g) == "10.000,11.000,1,0.000\r\n20.000,21.000,1,60.000\r\n30.000,31.000,1,100.000\r\n", "escritura: " + TedFile.ToText(g));
            Check(TedFile.ToText(new[] { new SkewGroup(0, 10, 2.5, -30) }) == "0.000,10.000,2.5,-30.000\r\n", "intervalo decimal");
            Check(ThrowsFormat(() => TedFile.Parse("10.000,11.000,1\r\n", "x.TED")), "faltan campos");
            Check(ThrowsFormat(() => TedFile.Parse("10.000,a,1,0.000\r\n", "x.TED")), "campo no numérico");
            Check(ThrowsFormat(() => TedFile.Parse("\r\n\r\n", "x.TED")) || TedFile.Parse("\r\n\r\n", "x.TED").Count == 0, "fichero vacío: sin grupos o error de formato");

            // Expansión: PK inicial + n × intervalo y el PK final, sin duplicar
            Func<IList<SkewGroup>, string> show = l => string.Join(" ", SkewGroups.Expand(l).Select(c => c.Pk.ToString("0.###", CultureInfo.InvariantCulture) + "@" + c.Skew.ToString("0.###", CultureInfo.InvariantCulture)));
            Check(show(new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(40, 50, 5, -30) }) == "10@20 20@20 30@20 40@-30 45@-30 50@-30", "oráculo A: " + show(new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(40, 50, 5, -30) }));
            Check(show(new[] { new SkewGroup(10, 11, 1, 0) }) == "10@0 11@0", "dos cortes");
            Check(show(new[] { new SkewGroup(0, 10, 3, 5) }) == "0@5 3@5 6@5 9@5 10@5", "el final no cae en la malla");
            Check(SkewGroups.Expand(new[] { new SkewGroup(0, 1, 0.1, 0) }).Count == 11, "0,1 en 0,1: once cortes sin deriva de redondeo");

            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("pks_b.TED"))) return;
                var b = TedFile.Read(T037("pks_b.TED"));
                Check(RoadText.Latin1.GetBytes(TedFile.ToText(b)).SequenceEqual(File.ReadAllBytes(T037("pks_b.TED"))), "pks_b.TED idéntico byte a byte");
                var tre = ReadOracleTre(T037("esv_b_repetir.TRE"));
                var cuts = SkewGroups.Expand(b);
                Check(cuts.Select(c => c.Pk).SequenceEqual(tre.Select(c => c.Pk)) && cuts.Select(c => c.Skew).SequenceEqual(tre.Select(c => c.Skew)), "los cortes de pks_b.TED son los de esv_b_repetir.TRE");
            });
        }

        /// <summary>T7.1 (RF-10): CrossFiles elige el lector por la extensión (.TRE o .TRA).</summary>
        static void TestCrossFilesByExtension()
        {
            Check(CrossFiles.IsSkewFile("a.TRE") && CrossFiles.IsSkewFile(@"C:\x\a.tre") && CrossFiles.IsSkewFile(" a.Tre ") && !CrossFiles.IsSkewFile("a.TRA") && !CrossFiles.IsSkewFile("") && !CrossFiles.IsSkewFile(null), "extensión");
            string dir = Path.Combine(Path.GetTempPath(), "itt_cf_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            try
            {
                string tre = Path.Combine(dir, "x.TRE"), tra = Path.Combine(dir, "x.TRA");
                File.WriteAllText(tre, "2,20.000\r\n  10.000   -1.000  100.000 " + RefProgram.Code + "\r\n  10.000    1.000  100.500 " + RefProgram.Code + "\r\n", RoadText.Latin1);
                File.WriteAllText(tra, "  10.000   -1.000  100.000 " + RefProgram.Code + "\r\n  10.000    1.000  100.500 " + RefProgram.Code + "\r\n", RoadText.Latin1);
                var a = CrossFiles.Read(tre); var b = CrossFiles.Read(tra);
                Check(a.Profiles.Count == 1 && a.Profiles[0].Skew == 20 && a.Profiles[0].Points.Count == 2, ".TRE con TreFile");
                Check(b.Profiles.Count == 1 && b.Profiles[0].Skew == 0 && b.Profiles[0].Points.Count == 2, ".TRA con TraFile");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        /// <summary>T6.1 (RF-8): los grupos viajan en una línea de texto (configuración del comando).</summary>
        static void TestSkewGroupsText()
        {
            var g = new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(40.5, 50, 2.5, -30) };
            string t = SkewGroups.FormatText(g);
            Check(t == "10,30,10,20;40.5,50,2.5,-30", "formato: " + t);
            var b = SkewGroups.ParseText(t);
            Check(b.Count == 2 && b[1].PkStart == 40.5 && b[1].Interval == 2.5 && b[1].Skew == -30 && SkewGroups.FormatText(b) == t, "ida y vuelta");
            Check(SkewGroups.ParseText("").Count == 0 && SkewGroups.ParseText("  ").Count == 0 && SkewGroups.FormatText(null) == "", "vacío");
            Check(ThrowsFormat(() => SkewGroups.ParseText("1,2,3")), "faltan campos");
            Check(ThrowsFormat(() => SkewGroups.ParseText("1,2,3,x")), "campo no numérico");
        }

        /// <summary>T2.1 (RF-5): validación de los grupos con los mensajes de referencia (§48.1).</summary>
        static void TestSkewValidation()
        {
            Func<SkewGroup[], string> v = l => SkewGroups.Validate(l);
            Check(v(new SkewGroup[0]) == "No ha introducido cortes a procesar", "sin grupos: " + v(new SkewGroup[0]));
            Check(v(new[] { new SkewGroup(10, 30, 10, 20) }) == null, "grupo correcto");
            Check(v(new[] { new SkewGroup(10, 10, 1, 0) }) == "ERROR: Pks incorrectos", "PK final = inicial");
            Check(v(new[] { new SkewGroup(30, 10, 1, 0) }) == "ERROR: Pks incorrectos", "PK final menor");
            Check(v(new[] { new SkewGroup(10, 30, 0, 0) }) == "ERROR: Intervalo incorrecto", "intervalo 0");
            Check(v(new[] { new SkewGroup(10, 30, -5, 0) }) == "ERROR: Intervalo incorrecto", "intervalo negativo");
            Check(v(new[] { new SkewGroup(10, 30, double.NaN, 0) }) == "ERROR: Intervalo incorrecto", "intervalo no finito");
            Check(v(new[] { new SkewGroup(10, 30, 10, 100.001) }) == "ERROR: Esviaje incorrecto", "esviaje > 100");
            Check(v(new[] { new SkewGroup(10, 30, 10, -100.5) }) == "ERROR: Esviaje incorrecto", "esviaje < -100");
            Check(v(new[] { new SkewGroup(10, 30, 10, 100), new SkewGroup(0, 10, 5, -100) }) == null, "±100 se aceptan");
            Check(v(new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(20, 40, 10, 20) }) == "ERROR: Existen pks con esviaje duplicado", "mismo PK y mismo esviaje");
            Check(v(new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(20, 40, 10, -20) }) == null, "mismo PK con otro esviaje es válido");
            Check(ThrowsArg(() => SkewGroups.Expand(new[] { new SkewGroup(10, 10, 1, 0) })), "Expand valida");
        }

        static CrossGenOptions SkewOptions(CrossEnds ends)
        {
            return new CrossGenOptions { Left = 30, Right = 30, Ends = ends };
        }

        static string SkewDiff(TraDocument got, TraDocument want, int takeFirst)
        {
            var g = new TraDocument(); var w = new TraDocument();
            for (int i = 0; i < takeFirst; i++) { g.Profiles.Add(got.Profiles[i]); w.Profiles.Add(want.Profiles[i]); }
            for (int i = 0; i < takeFirst; i++)
                if (Math.Abs(got.Profiles[i].Skew - want.Profiles[i].Skew) > 1e-9) return "corte " + (i + 1) + ": esviaje " + got.Profiles[i].Skew + " frente a " + want.Profiles[i].Skew;
            return DiffTra(g, w, 0.0015);
        }

        /// <summary>T3.1 (RF-3): oráculo A (Cortar; esviajes +20 y −30) de referencia, vértice a vértice (±1,5 mm).</summary>
        static void TestSkewOracleA()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_a_cortar.TRE"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var groups = new[] { new SkewGroup(10, 30, 10, 20), new SkewGroup(40, 50, 5, -30) };
                var got = CrossGenerate.GenerateSkewed(axis, sup, groups, SkewOptions(CrossEnds.Cut));
                var want = TreFile.Read(T037("esv_a_cortar.TRE"));
                Check(got.Profiles.Count == 6, "seis cortes: " + got.Profiles.Count);
                string d = SkewDiff(got, want, want.Profiles.Count);
                Check(d == null, "oráculo A: " + d);
            });
        }

        /// <summary>T3.1 (RF-3): oráculo B con Repetir; solo los cortes de esviaje 0 y 60 (el 100 se estudia en T3.3).</summary>
        static void TestSkewOracleB()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_b_repetir.TRE"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var groups = TedFile.Read(T037("pks_b.TED"));
                var got = CrossGenerate.GenerateSkewed(axis, sup, groups, SkewOptions(CrossEnds.Repeat));
                var want = TreFile.Read(T037("esv_b_repetir.TRE"));
                Check(got.Profiles.Count == 6, "seis cortes: " + got.Profiles.Count);
                string d = SkewDiff(got, want, 4);
                Check(d == null, "oráculo B (esviaje 0 y 60): " + d);
            });
        }

        /// <summary>T3.3 (RF-3): esviaje 100 gon (corte paralelo al eje) frente a los dos últimos cortes del oráculo B (28 vértices cada uno).</summary>
        static void TestSkewParallel()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_b_repetir.TRE"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var got = CrossGenerate.GenerateSkewed(axis, sup, TedFile.Read(T037("pks_b.TED")), SkewOptions(CrossEnds.Repeat));
                var want = TreFile.Read(T037("esv_b_repetir.TRE"));
                for (int i = 4; i < 6; i++)
                {
                    var g = new TraDocument(); g.Profiles.Add(got.Profiles[i]);
                    var w = new TraDocument(); w.Profiles.Add(want.Profiles[i]);
                    string d = DiffTra(g, w, 0.0015);
                    Check(d == null && got.Profiles[i].Skew == 100, "esviaje 100, corte " + (i + 1) + ": " + d);
                }
            });
        }

        /// <summary>T3.3 (RNF-2): 500 cortes esviados de un eje de 2 km en menos de 3 s.</summary>
        static void TestSkewPerformance()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("Solera.EJE"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var groups = new[] { new SkewGroup(0, axis.EndPk, axis.EndPk / 499.0, 25) };
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var doc = CrossGenerate.GenerateSkewed(axis, sup, groups, SkewOptions(CrossEnds.Cut));
                sw.Stop();
                Console.WriteLine("       " + doc.Profiles.Count + " cortes esviados en " + sw.ElapsedMilliseconds + " ms");
                Check(doc.Profiles.Count >= 490 && sw.ElapsedMilliseconds < 3000, doc.Profiles.Count + " cortes en " + sw.ElapsedMilliseconds + " ms");
            });
        }

        /// <summary>Volcado del segundo dibujo de §48.2 sin las entidades del primero (el volcado b es acumulado).</summary>
        static string SkewDrawOnlySecond()
        {
            var a = new Dictionary<string, int>();
            foreach (string l in File.ReadAllLines(T037("dib_esv_a.csv"), System.Text.Encoding.GetEncoding(1252)))
            { int n; a.TryGetValue(l, out n); a[l] = n + 1; }
            var rest = new List<string>();
            foreach (string l in File.ReadAllLines(T037("dib_esv_b.csv"), System.Text.Encoding.GetEncoding(1252)))
            {
                int n; if (a.TryGetValue(l, out n) && n > 0) { a[l] = n - 1; continue; }
                rest.Add(l);
            }
            string tmp = Path.Combine(Path.GetTempPath(), "dib_esv_segundo_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".csv");
            File.WriteAllLines(tmp, rest.ToArray(), System.Text.Encoding.GetEncoding(1252));
            return tmp;
        }

        /// <summary>T5.1 (RF-7): el dibujo de un .TRE coincide con los volcados de referencia (sin y con «Esviaje»), a 1 cm.</summary>
        static void TestSkewDrawMatch()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("dib_esv_a.csv"))) return;
                var doc = TreFile.Read(T037("esv_a_cortar.TRE"));
                var oa = new CrossDrawOptions { Rows = 4, Columns = 2, SkewLayout = true };
                var planA = CrossDrawer.Build(doc, oa, new XYZ(456.6522, 132.0844, 0), "esv_a_cortar");
                string rep = CompareToOracle(planA, T037("dib_esv_a.csv"), p => p.Layer.StartsWith("PERTRAN-", StringComparison.Ordinal), 0.01);
                Check(rep == null, "dibujo del .TRE sin esviaje (dib_esv_a): " + rep);

                var ob = new CrossDrawOptions { Rows = 4, Columns = 2, SkewLayout = true, ShowSkew = true, TerrainDecimals = 1 };
                var planB = CrossDrawer.Build(doc, ob, new XYZ(581.4811, -71.3057, 0), "esv_a_cortar");
                string second = SkewDrawOnlySecond();
                try
                {
                    // El segundo dibujo de referencia salió con la guitarra alterada por el cuadro de Elementos re-guardado (§48.2): se comparan los textos, el eje, el terreno y «Zt=»
                    rep = CompareToOracle(planB, second, p => p.Layer == "PERTRAN-TEXTO" || p.Layer == "PERTRAN-EJE" || p.Layer == "PERTRAN-TERRENO" || (p.Layer == "PERTRAN-GUITARRA_N" && p.Kind == DrawKind.Text), 0.01);
                    Check(rep == null, "dibujo del .TRE con «Esviaje» (dib_esv_b, solo el segundo): " + rep);
                }
                finally { try { File.Delete(second); } catch { } }
                Check(planB.OnLayer("PERTRAN-TEXTO").Count(p => p.Text.StartsWith("Esv=")) == 6, "seis rótulos Esv=");
                Check(!planA.OnLayer("PERTRAN-TEXTO").Any(p => p.Text.StartsWith("Esv=")), "sin la opción no hay rótulos Esv=");
            });
        }

        /// <summary>T4.1 (RF-6): listado P.K./Esviaje de un .TRE (seis filas del oráculo A), texto y CSV.</summary>
        static void TestSkewListing()
        {
            var d = new TraDocument();
            foreach (var pk in new[] { new[] { 10.0, 20 }, new[] { 20.0, 20 }, new[] { 40.0, -30 } })
            {
                var p = new TraProfile { Pk = pk[0], Skew = pk[1] };
                p.Points.Add(new TraPoint { Offset = 0, Elevation = 1 });
                d.Profiles.Add(p);
            }
            var t = CrossListing.Skews(d);
            Check(t.Columns.Count == 2 && t.Rows.Count == 3, "dos columnas y una fila por corte");
            Check(t.Columns[0].Header == "P.K." && t.Columns[1].Header == "Esviaje", "cabeceras");
            Check(Convert.ToDouble(t.Rows[2][0]) == 40 && Convert.ToDouble(t.Rows[2][1]) == -30, "fila 3");
            string txt = ListingText.Render(t, false);
            Check(txt.Contains("LISTADO DE TRANSVERSALES CON ESVIAJE") && txt.Contains("40.000") && txt.Contains("-30.000") && txt.Contains("20.000"), "texto con tres decimales: " + txt);
            Check(ListingCsv.ToText(t, FieldSeparator.PuntoYComa, false, true).Split('\n').Length >= 4, "CSV");
            Check(ThrowsArgNull(() => CrossListing.Skews(null)), "documento nulo");
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_a_cortar.TRE"))) return;
                var s = CrossListing.Skews(TreFile.Read(T037("esv_a_cortar.TRE")));
                Check(s.Rows.Count == 6, "oráculo A: seis filas");
                Check(Enumerable.Range(0, 6).All(i => Convert.ToDouble(s.Rows[i][0]) == new[] { 10.0, 20, 30, 40, 45, 50 }[i] && Convert.ToDouble(s.Rows[i][1]) == new[] { 20.0, 20, 20, -30, -30, -30 }[i]), "oráculo A: PK y esviajes de la ventana de referencia");
            });
        }

        static bool ThrowsArgNull(Action a) { try { a(); return false; } catch (ArgumentNullException) { return true; } }

        /// <summary>T3.1 (RF-4): esviaje 0 es exactamente el corte normal de Profile y el de Solera.TRA.</summary>
        static void TestSkewZeroIsNormal()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("Solera.TRA"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var o = SkewOptions(CrossEnds.Cut);
                var wholeTra = TraFile.Read(T037("Solera.TRA"));
                foreach (double pk in new[] { 0.0, 10, 19.458, 60, 100 })
                {
                    var a = CrossGenerate.Profile(axis, sup, pk, o);
                    var b = CrossGenerate.ProfileSkewed(axis, sup, pk, 0, o);
                    Check(b.Skew == 0 && b.Points.Count == a.Points.Count && b.Points.Zip(a.Points, (x, y) => x.Offset == y.Offset && x.Elevation == y.Elevation && x.Layer == y.Layer).All(t => t), "PK " + pk + ": esviaje 0 = Profile");
                }
                var one = new TraDocument(); one.Profiles.Add(CrossGenerate.ProfileSkewed(axis, sup, 10, 0, o));
                var two = new TraDocument(); two.Profiles.Add(wholeTra.Profiles.First(p => Math.Abs(p.Pk - 10) < 1e-6));
                Check(DiffTra(one, two, 0.0015) == null, "PK 10 con esviaje 0 = el de Solera.TRA: " + DiffTra(one, two, 0.0015));
            });
        }

        /// <summary>T3.1 (RF-3): propiedad geométrica: cada vértice está sobre la recta esviada y su cota es la de la superficie en ese punto.</summary>
        static void TestSkewGeometry()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("Solera.EJE"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var o = SkewOptions(CrossEnds.Cut);
                foreach (double skew in new[] { 20.0, -30, 60, -75 })
                    foreach (double pk in new[] { 10.0, 60, 100 })
                    {
                        var prof = CrossGenerate.ProfileSkewed(axis, sup, pk, skew, o);
                        Check(prof.Points.Count > 3 && prof.Skew == skew && prof.Pk == pk, "corte PK " + pk + " esviaje " + skew + ": datos");
                        AxisPoint ap = AxisQuery.PointAt(axis, pk);
                        double az = AxisMath.GonToRad(ap.Azimuth);
                        double nx = -Math.Cos(az), ny = Math.Sin(az); // normal izquierda
                        double th = -AxisMath.GonToRad(skew); // sentido horario
                        double mx = nx * Math.Cos(th) - ny * Math.Sin(th), my = nx * Math.Sin(th) + ny * Math.Cos(th);
                        foreach (var p in prof.Points)
                        {
                            double x = ap.X - p.Offset * mx, y = ap.Y - p.Offset * my, z;
                            Check(sup.TryGetZ(x, y, out z) && Math.Abs(z - p.Elevation) < 2e-3, "PK " + pk + " esviaje " + skew + " distancia " + p.Offset + ": cota " + p.Elevation + " frente a " + z);
                        }
                        var axisV = prof.Points.FirstOrDefault(p => Math.Abs(p.Offset) < 0.001);
                        double za; Check(axisV != null && sup.TryGetZ(ap.X, ap.Y, out za) && Math.Abs(za - axisV.Elevation) < 2e-3, "el corte pasa por el eje con su cota");
                    }
            });
        }

        /// <summary>T0.2 (RF-3): con cuál de los dos signos se reproduce el oráculo A (esviajes +20 y −30).</summary>
        static void TestSkewSignDeduction()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("esv_a_cortar.TRE"))) return;
                var axis = AxisEje.Read(T037("Solera.EJE"));
                var sup = SupFile.Read(T037("Solera.SUP"));
                var a = ReadOracleTre(T037("esv_a_cortar.TRE"));
                int[] signs = { +1, -1 };
                var worst = new Dictionary<int, double> { { +1, 0 }, { -1, 0 } };
                foreach (int sg in signs)
                    foreach (var cut in a)
                    {
                        double e = SkewMismatch(SkewCandidate(axis, sup, cut.Pk, cut.Skew, sg, 30, 30), cut);
                        worst[sg] = Math.Max(worst[sg], e);
                        Console.WriteLine("       signo " + (sg > 0 ? "+" : "-") + " PK " + cut.Pk + " esviaje " + cut.Skew + ": error " + (e > 1e8 ? "otros vértices" : e.ToString("0.0000")));
                    }
                bool plus = worst[+1] < 0.0015, minus = worst[-1] < 0.0015;
                Check(plus ^ minus, "Debe reproducir el oráculo A exactamente uno de los dos signos (+: " + worst[+1].ToString("0.####") + ", -: " + worst[-1].ToString("0.####") + ")");
            });
        }
    }
}
