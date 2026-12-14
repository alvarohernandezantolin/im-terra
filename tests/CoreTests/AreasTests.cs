using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 038: mediciones de áreas (Listado de Áreas y Mediciones de Plataforma, de Transversales y de Taludes).
    static partial class Program
    {
        static TypicalSection AreasBaseSection()
        {
            var s = new TypicalSection();
            s.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
            s.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
            return s;
        }

        static string A038(string file) { return Pruebas25(Path.Combine("areas_038", file)); }

        /// <summary>Perfil del volcado de el programa de referencia (spec 038, §53): PK, subrasante (RASDEF), rasante (FIRMESALVA), terreno y eje, en coordenadas del dibujo.</summary>
        sealed class AreasDumpProfile
        {
            public double Pk, Eje;
            public List<double[]> Subgrade = new List<double[]>(), Grade = new List<double[]>(), Terrain = new List<double[]>();
        }

        static List<AreasDumpProfile> LoadAreasDump(string file)
        {
            var res = new List<AreasDumpProfile>();
            AreasDumpProfile cur = null; List<double[]> target = null;
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file))
            {
                if (l.StartsWith("PERTRAN-TEXTO;T;P.K.="))
                {
                    string t = l.Substring("PERTRAN-TEXTO;T;P.K.=".Length).Trim();
                    cur = new AreasDumpProfile { Pk = double.Parse(t.Substring(0, t.IndexOf(' ')), inv) };
                    res.Add(cur); target = null;
                }
                else if (l.StartsWith("PERTRAN-RASDEF;P")) target = cur.Subgrade;
                else if (l.StartsWith("PERTRAN-FIRMESALVA;P")) target = cur.Grade;
                else if (l.StartsWith("PERTRAN-TERRENO;P")) target = cur.Terrain;
                else if (l.StartsWith("PERTRAN-EJE;L;")) { cur.Eje = double.Parse(l.Substring("PERTRAN-EJE;L;".Length).Split(',')[0], inv); target = null; }
                else if (target != null && l.Length > 0 && (char.IsDigit(l[0]) || l[0] == '-'))
                {
                    string[] f = l.Split(',');
                    target.Add(new[] { double.Parse(f[0], inv), double.Parse(f[1], inv) });
                }
            }
            res.Sort((a, b) => a.Pk.CompareTo(b.Pk));
            return res;
        }

        static List<double[]> Rel(List<double[]> line, double eje) { return line.Select(p => new[] { p[0] - eje, p[1] }).ToList(); }

        static ProjectProfile ProfileOf(AreasDumpProfile d)
        {
            return ProjectProfile.FromPolylines(d.Pk, Rel(d.Grade, d.Eje), Rel(d.Subgrade, d.Eje), Rel(d.Terrain, d.Eje), 2, 0);
        }

        /// <summary>T2.1 (RF-1): perfil de proyecto desde los 115 perfiles del volcado de el programa de referencia y desde el solver.</summary>
        static void TestAreasProfile()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump != null && File.Exists(dump))
            {
                var all = LoadAreasDump(dump);
                Check(all.Count == 115 && all[0].Pk == 0 && Math.Abs(all[114].Pk - 505) < 1e-9, "115 perfiles de 0 a 505");
                var p0 = ProfileOf(all[0]);
                Check(Math.Abs(p0.PlanWidth - 27.581) < 0.002, "anchura en planta del PK 0 = 27,581 (la del listado de coronación)");
                Check(Math.Abs(ProfileOf(all[1]).PlanWidth - 27.873) < 0.002, "anchura del PK 5 = 27,873");
                var expected = new[] { StretchKind.CutSlope, StretchKind.Ditch, StretchKind.Ditch, StretchKind.FirmFace, StretchKind.Lane, StretchKind.Lane, StretchKind.FirmFace, StretchKind.FillSlope };
                Check(p0.Kinds.SequenceEqual(expected), "tramos del PK 0: " + string.Join(",", p0.Kinds));
                // todos: los tramos suman la anchura, hay dos carriles y las caras de firme son dos
                foreach (var d in all)
                {
                    var p = ProfileOf(d);
                    double sum = 0; for (int i = 0; i < p.StretchCount; i++) sum += p.Vertices[i + 1].X - p.Vertices[i].X;
                    Check(Math.Abs(sum - p.PlanWidth) < 1e-9 && p.Kinds.Count(k => k == StretchKind.Lane) == 2 && p.Kinds.Count(k => k == StretchKind.FirmFace) == 2, "estructura del PK " + d.Pk);
                }
            }
            // desde el solver: secciones con cuneta y taludes a cada lado, terreno plano a 102 (desmonte)
            var s = AreasBaseSection();
            foreach (var v in s.Left.Concat(s.Right)) { v.SlopePercent = 0; v.Superelevated = false; }
            s.DitchLeft.Add(new DitchPoint(0.8, -0.5)); s.DitchLeft.Add(new DitchPoint(1.8, 0.1));
            var prof = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60));
            Check(prof.Kinds.SequenceEqual(new[] { StretchKind.CutSlope, StretchKind.Ditch, StretchKind.Ditch, StretchKind.FirmFace, StretchKind.Lane, StretchKind.Lane, StretchKind.FirmFace, StretchKind.CutSlope }), "tramos desde el solver: " + string.Join(",", prof.Kinds));
            int ie = prof.Vertices.FindIndex(v => Math.Abs(v.X) < 1e-9);
            Check(ie > 0 && Math.Abs(prof.Vertices[ie].ZTop - 100) < 1e-9 && Math.Abs(prof.Vertices[ie].ZBottom - (100 - 0.4)) < 1e-9, "en el eje la rasante está 0,4 por encima de la subrasante");
            Check(Math.Abs(prof.Vertices.First().ZTop - prof.Vertices.First().ZBottom) < 1e-12, "fuera de la plataforma la cota es única");
            var fill = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, SecFlat(95, 60));
            Check(fill.Kinds[0] == StretchKind.FillSlope && fill.Kinds[fill.StretchCount - 1] == StretchKind.FillSlope && !fill.Kinds.Contains(StretchKind.Ditch), "en terraplén, taludes de terraplén y sin cuneta");
            Check(ThrowsArg(() => ProjectProfile.FromPolylines(0, new List<double[]> { new[] { 0.0, 1 }, new[] { 1.0, 1 } }, new List<double[]> { new[] { 0.0, 1 }, new[] { 1.0, 1 } }, null, 0, 0)), "sin plataforma");
        }

        /// <summary>Filas del Listado de Áreas de el programa de referencia (PK, T.Vegetal, Terraplén, Des.Tierra, Des.Tránsito, Des.Roca, Ocupación, Asiento).</summary>
        static List<double[]> LoadAreasOracle(string file)
        {
            var rows = new List<double[]>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.Default))
            {
                string[] f = l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double v;
                if (f.Length == 8 && double.TryParse(f[0], NumberStyles.Float, inv, out v)) rows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
            }
            return rows;
        }

        /// <summary>T2.2 (RF-4, RF-5): Listado de Áreas de Ejemplo10 con los perfiles del volcado.</summary>
        static void TestAreasListingOracle()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(A038("areas_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de areas_038)"); return; }
            var all = LoadAreasDump(dump);
            var oracle = LoadAreasOracle(A038("areas_ej10.txt"));
            Check(oracle.Count == 116, "116 filas del listado");
            var f = new AreaOptions(1.1, 0.9);
            var m = all.Select(d => AreaMeasure.Measure(ProfileOf(d), f)).ToList();
            double maxCut = 0, maxFill = 0, maxOcc = 0, maxSet = 0; double worstCutPk = 0, worstFillPk = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var o = oracle.First(r => Math.Abs(r[0] - all[i].Pk) < 1e-6);
                if (Math.Abs(m[i].Cut - o[5]) > maxCut) { maxCut = Math.Abs(m[i].Cut - o[5]); worstCutPk = all[i].Pk; }
                if (Math.Abs(m[i].Fill - o[2]) > maxFill) { maxFill = Math.Abs(m[i].Fill - o[2]); worstFillPk = all[i].Pk; }
                if (i > 0)
                {
                    double dpk = all[i].Pk - all[i - 1].Pk;
                    maxOcc = Math.Max(maxOcc, Math.Abs((m[i].PlanWidth + m[i - 1].PlanWidth) / 2 * dpk - o[6]));
                    maxSet = Math.Max(maxSet, Math.Abs((m[i].FillBaseWidth + m[i - 1].FillBaseWidth) / 2 * dpk - o[7]));
                }
            }
            Check(maxCut < 0.003 && maxFill < 0.003, "desmonte y terraplén de los 115 PK a 0,003 m2 (factores 1,1 y 0,9, superficie mínima 0,2): " + maxCut.ToString("0.000") + " y " + maxFill.ToString("0.000"));
            Check(maxOcc < 0.003, "ocupación = media de las anchuras en planta × distancia: " + maxOcc.ToString("0.000"));
            Check(maxSet < 0.01, "asiento = media de las bases del terraplén × distancia: " + maxSet.ToString("0.000"));
            Check(m.All(x => x.Topsoil == 0 && x.Earth == 0 && x.Transit == 0 && Math.Abs(x.Rock - x.Cut) < 1e-9), "sin geología ni tierra vegetal todo el desmonte es roca");
            double totOcc = 0, totSet = 0;
            for (int i = 1; i < all.Count; i++) { double dpk = all[i].Pk - all[i - 1].Pk; totOcc += (m[i].PlanWidth + m[i - 1].PlanWidth) / 2 * dpk; totSet += (m[i].FillBaseWidth + m[i - 1].FillBaseWidth) / 2 * dpk; }
            double oracleOcc = oracle.Where(r => r[0] > 0 && r[0] <= 505 + 1e-6).Sum(r => r[6]), oracleSet = oracle.Where(r => r[0] > 0 && r[0] <= 505 + 1e-6).Sum(r => r[7]);
            Check(Math.Abs(totOcc - oracleOcc) < 0.05 && Math.Abs(totSet - oracleSet) < 0.05, "totales de ocupación y asiento hasta el PK 505");
        }

        /// <summary>T2.2 (RF-5): superficie mínima por tramo elemental y factores, con un perfil construido.</summary>
        static void TestAreasMinimumAndFactors()
        {
            var s = AreasBaseSection();
            foreach (var v in s.Left.Concat(s.Right)) { v.SlopePercent = 0; v.Superelevated = false; }
            var ter = new List<TraPoint> { new TraPoint { Offset = -60, Elevation = 102 }, new TraPoint { Offset = 60, Elevation = 102 } };
            var p = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, ter);
            var a = AreaMeasure.Measure(p, new AreaOptions { MinArea = 0 });
            // desmonte a mano: terreno a 102 sobre la subrasante (la cota baja del firme 0,4 y 4 % hacia fuera), con taludes de desmonte
            Check(a.Cut > 0 && a.Fill == 0 && a.FillBaseWidth == 0, "perfil en desmonte: sin terraplén");
            var f = AreaMeasure.Measure(p, new AreaOptions(1.1, 0.9) { MinArea = 0 });
            Check(Math.Abs(f.Cut - a.Cut * 1.1) < 1e-9, "factor de desmonte");
            var big = AreaMeasure.Measure(p, new AreaOptions { MinArea = 1e6 });
            Check(big.Cut == 0, "con una superficie mínima enorme se descarta todo");
            // terraplén: terreno a 95
            var tf = new List<TraPoint> { new TraPoint { Offset = -60, Elevation = 95 }, new TraPoint { Offset = 60, Elevation = 95 } };
            var pf = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, tf);
            var af = AreaMeasure.Measure(pf, new AreaOptions(1.1, 0.9) { MinArea = 0 });
            Check(af.Cut == 0 && af.Fill > 0 && Math.Abs(af.FillBaseWidth - pf.PlanWidth) < 1e-9, "perfil en terraplén: toda la anchura es base del terraplén");
            var raw = AreaMeasure.Measure(pf, new AreaOptions { MinArea = 0 });
            Check(Math.Abs(af.Fill - raw.Fill * 0.9) < 1e-9, "factor de terraplén");
        }
        /// <summary>Perfil rectangular: plataforma de 10 m a la rasante 5 sobre la subrasante 4, caras de firme y subrasante plana a 4 entre −6 y 6.</summary>
        static ProjectProfile BoxProfile(double terrainLeft, double terrainRight)
        {
            var grade = new List<double[]> { new[] { -6.0, 4 }, new[] { -5.0, 5 }, new[] { 0.0, 5 }, new[] { 5.0, 5 }, new[] { 6.0, 4 } };
            var sub = new List<double[]> { new[] { -6.0, 4 }, new[] { -5.0, 4 }, new[] { 0.0, 4 }, new[] { 5.0, 4 }, new[] { 6.0, 4 } };
            var ter = new List<double[]> { new[] { -6.0, terrainLeft }, new[] { 6.0, terrainRight } };
            return ProjectProfile.FromPolylines(0, grade, sub, ter, 0, 0);
        }

        /// <summary>T2.3 (RF-6): geología (tierra, tránsito, roca) y tierra vegetal con perfiles de resultado analítico.</summary>
        static void TestAreasGeology()
        {
            var flat = AreaMeasure.Measure(BoxProfile(10, 10), new AreaOptions { MinArea = 0 }, 1, 2, 0.3);
            Check(Math.Abs(flat.Cut - 72) < 1e-9 && Math.Abs(flat.Earth - 12) < 1e-9 && Math.Abs(flat.Transit - 24) < 1e-9 && Math.Abs(flat.Rock - 36) < 1e-9, "desmonte plano de 6 m de profundidad: 12 + 24 + 36 = 72");
            Check(Math.Abs(flat.Topsoil - 0.3 * 12) < 1e-9, "tierra vegetal = espesor × anchura de la huella");
            // terreno inclinado: profundidad de 2 a 8 m (cruces de los límites de tierra y de tránsito dentro del perfil)
            var slope = AreaMeasure.Measure(BoxProfile(6, 12), new AreaOptions { MinArea = 0 }, 1, 2, 0);
            Check(Math.Abs(slope.Cut - 60) < 1e-9 && Math.Abs(slope.Earth - 12) < 1e-9 && Math.Abs(slope.Transit - 23) < 1e-9 && Math.Abs(slope.Rock - 25) < 1e-9, "terreno inclinado: tierra 12, tránsito 23, roca 25");
            Check(Math.Abs(slope.Earth + slope.Transit + slope.Rock - slope.Cut) < 1e-9, "tierra + tránsito + roca = desmonte");
            // con factor: las tres partes y el total se multiplican igual
            var f = AreaMeasure.Measure(BoxProfile(6, 12), new AreaOptions(1.1, 1) { MinArea = 0 }, 1, 2, 0);
            Check(Math.Abs(f.Earth + f.Transit + f.Rock - f.Cut) < 1e-9 && Math.Abs(f.Cut - 66) < 1e-9, "el factor de desmonte afecta a las tres partes");
            // sin geología todo es roca; espesor de tierra mayor que la profundidad: solo tierra
            var rock = AreaMeasure.Measure(BoxProfile(10, 10), new AreaOptions { MinArea = 0 });
            Check(rock.Earth == 0 && rock.Transit == 0 && Math.Abs(rock.Rock - 72) < 1e-9, "sin geología: todo roca");
            var earth = AreaMeasure.Measure(BoxProfile(10, 10), new AreaOptions { MinArea = 0 }, 20, 5, 0);
            Check(Math.Abs(earth.Earth - 72) < 1e-9 && earth.Transit == 0 && earth.Rock == 0, "tierra más gruesa que el desmonte: solo tierra");
            // en terraplén no hay geología ni desmonte
            var fill = AreaMeasure.Measure(BoxProfile(0, 0), new AreaOptions { MinArea = 0 }, 1, 2, 0.3);
            Check(fill.Cut == 0 && fill.Earth == 0 && Math.Abs(fill.Fill - 48) < 1e-9 && Math.Abs(fill.FillBaseWidth - 12) < 1e-9, "terraplén de 4 m sobre 12 m: 48 m2");
        }

        /// <summary>T2.4 (RF-7): anchuras de los vectores de la plataforma, planta y desarrollada.</summary>
        static void TestAreasPlatform()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump != null && File.Exists(dump) && File.Exists(A038("plataforma_planta_ej10.txt")))
            {
                var all = LoadAreasDump(dump);
                var inv = CultureInfo.InvariantCulture;
                var rows = File.ReadAllLines(A038("plataforma_planta_ej10.txt"), System.Text.Encoding.Default).Select(l => l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).Where(f => f.Length == 2 && f[0].Contains(".") && f[1].Contains(".")).ToList();
                double maxDiff = 0; int n = 0;
                for (int i = 0; i + 1 < all.Count; i++)
                {
                    var w = PlatformMeasure.Widths(ProfileOf(all[i]));
                    Check(w.Count == 2 && w.All(x => x.Kind == PlatformKind.Lane), "dos carriles en el PK " + all[i].Pk);
                    double tramo = w.Sum(x => x.Plan) * (all[i + 1].Pk - all[i].Pk);
                    var row = rows.First(r => Math.Abs(double.Parse(r[0], inv) - all[i].Pk) < 1e-6);
                    maxDiff = Math.Max(maxDiff, Math.Abs(tramo - double.Parse(row[1], inv))); n++;
                    Check(Math.Abs(w.Sum(x => x.Developed) - w.Sum(x => x.Plan)) < 1e-9, "alzado = planta en la plataforma plana de Ejemplo10 (PK " + all[i].Pk + ")");
                }
                Check(n == 114 && maxDiff < 0.0015, "114 tramos de plataforma a 1,5 mm (el listado redondea los PK a 3 decimales): " + maxDiff.ToString("0.0000"));
            }
            // vectores con pendiente y arcén: carril 3 con −2 %... construido a mano (dx 3, dz 0,06) y arcén 1 con dz −0,2 (alzado distinto de planta)
            var grade = new List<double[]> { new[] { -6.0, 3.8 }, new[] { -5.0, 4.0 }, new[] { -2.0, 4.06 }, new[] { 0.0, 4.06 }, new[] { 3.0, 4.0 }, new[] { 4.0, 3.8 }, new[] { 5.0, 3.8 } };
            var sub = grade.Select(v => new[] { v[0], v[1] - 0.5 }).ToList();
            sub[0][1] = grade[0][1]; sub[6][1] = grade[6][1];
            var prof = ProjectProfile.FromPolylines(0, grade, sub, new List<double[]> { new[] { -9.0, 3 }, new[] { 9.0, 3 } }, 0, 0);
            var w2 = PlatformMeasure.Widths(prof);
            Check(w2.Count == 4, "cuatro vectores: " + w2.Count);
            var arcenIzq = w2[3];
            Check(Math.Abs(arcenIzq.Plan - 1) < 1e-9 && Math.Abs(arcenIzq.Developed - Math.Sqrt(1 + 0.04)) < 1e-9, "vector de 1 m con desnivel 0,2: desarrollada = hipotenusa");
            Check(Math.Abs(w2[0].Developed - Math.Sqrt(9 + 0.0036)) < 1e-9 && w2[0].Side == -1 && w2[3].Side == 1, "vector de 3 m con desnivel 0,06 a la izquierda");
            Check(w2.Select(x => x.Name).Distinct().Count() == 4 && w2[1].Name == "Carril izq. 1" && w2[0].Name == "Carril izq. 2" && w2[2].Name == "Carril der. 1", "nombres distintos: " + string.Join(", ", w2.Select(x => x.Name)));
        }

        /// <summary>Filas de tramo (con PK) de un listado de el programa de referencia de dos filas por PK: PK → valores; y la última fila de acumulado.</summary>
        static Dictionary<double, double[]> LoadTramoRows(string file, int cols, out double[] lastCum)
        {
            var res = new Dictionary<double, double[]>();
            lastCum = null;
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.Default))
            {
                if (l.Length < 10) continue;
                string[] f = l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double dummy;
                if (!double.TryParse(f[0], NumberStyles.Float, inv, out dummy)) continue;
                bool hasPk = l.Substring(0, Math.Min(7, l.Length)).Trim().Length > 0;
                if (hasPk && f.Length == cols + 1) res[double.Parse(f[0], inv)] = f.Skip(1).Select(x => double.Parse(x, inv)).ToArray();
                else if (!hasPk && f.Length == cols) lastCum = f.Select(x => double.Parse(x, inv)).ToArray();
            }
            return res;
        }

        /// <summary>T2.5 (RF-8, RF-10): Mediciones de Transversales de Ejemplo10 (coronación, taludes, cuneta) en planta, desarrolladas y longitudes.</summary>
        static void TestAreasTransversals()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(A038("medtra_sup_planta_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de areas_038)"); return; }
            var all = LoadAreasDump(dump);
            var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList(); // el último tramo llega al PK final (el volcado no trae su perfil)
            foreach (var mode in new[] { new { File = "medtra_sup_planta_ej10.txt", Dev = false, Long = false }, new { File = "medtra_sup_desarrollada_ej10.txt", Dev = true, Long = false }, new { File = "medtra_long_planta_ej10.txt", Dev = false, Long = true } })
            {
                double[] cum;
                var rows = LoadTramoRows(A038(mode.File), 8, out cum);
                Check(rows.Count == 115 && cum != null, mode.File + ": 115 tramos");
                var maxd = new double[8]; var tot = new double[8]; double maxSum = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    var v = CoronationMeasure.Transversals(ProfileOf(all[i]), true, mode.Dev);
                    double dpk = mode.Long ? 1 : pks[i + 1] - pks[i];
                    double[] mine = { v.CoronationFill, v.CoronationCut, v.SlopeFill, v.SlopeCut, v.WallLeft, v.WallRight, v.DitchLeft, v.DitchRight };
                    var o = rows.First(r => Math.Abs(r.Key - all[i].Pk) < 1e-6).Value;
                    for (int c = 0; c < 8; c++) { double x = mine[c] * dpk; maxd[c] = Math.Max(maxd[c], Math.Abs(x - o[c])); tot[c] += x; }
                    maxSum = Math.Max(maxSum, Math.Abs(mine[0] * dpk + mine[1] * dpk - o[0] - o[1]));
                }
                Console.WriteLine("       {0}: máx por columna {1}; suma coronación {2:0.000}; totales {3} (listado {4})", mode.File, string.Join(" ", maxd.Select(x => x.ToString("0.000"))), maxSum, string.Join(" ", tot.Select(x => x.ToString("0.0"))), string.Join(" ", cum.Select(x => x.ToString("0.0"))));
                double k = mode.Long ? 5 : 1; // en longitudes la tolerancia es en m, no en m2
                Check(maxd[2] < 0.006 && maxd[3] < 0.006 && maxd[4] == 0 && maxd[5] == 0 && maxd[6] < 0.006 && maxd[7] < 0.006, mode.File + ": taludes, muros y cunetas por tramo a 0,006");
                Check(maxSum < 0.03, mode.File + ": la coronación entera (terraplén + desmonte) por tramo a 0,03: " + maxSum.ToString("0.000"));
                Check(maxd[0] < 0.8 && maxd[1] < 0.8, mode.File + ": el reparto terraplén/desmonte por tramo (sensible al cruce rasante-terreno casi paralelo): " + maxd[0].ToString("0.000"));
                for (int c = 2; c < 8; c++) Check(Math.Abs(tot[c] - cum[c]) < 0.35, mode.File + ": total de la columna (tolerancia 3 mm por tramo, los PK del listado van redondeados) " + c + ": " + tot[c].ToString("0.000") + " frente a " + cum[c].ToString("0.000"));
                Check(Math.Abs(tot[0] + tot[1] - cum[0] - cum[1]) < 0.5, mode.File + ": total de la coronación");
            }
        }

        /// <summary>T2.5 (RF-9): Mediciones de Taludes de Ejemplo10 en planta y desarrolladas.</summary>
        static void TestAreasSlopes()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(A038("medtal_sup_planta_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de areas_038)"); return; }
            var all = LoadAreasDump(dump);
            var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList();
            foreach (var mode in new[] { new { File = "medtal_sup_planta_ej10.txt", Dev = false }, new { File = "medtal_sup_desarrollada_ej10.txt", Dev = true } })
            {
                double[] cum;
                var rows = LoadTramoRows(A038(mode.File), 7, out cum);
                Check(rows.Count == 115 && cum != null, mode.File + ": 115 tramos");
                var maxd = new double[7]; var tot = new double[7];
                for (int i = 0; i < all.Count; i++)
                {
                    var v = CoronationMeasure.Slopes(ProfileOf(all[i]), mode.Dev, 0, 0);
                    double dpk = pks[i + 1] - pks[i];
                    double[] mine = { v.FillLeft, v.FillRight, v.CutLeft, v.CutRight, v.Earth, v.Transit, v.Rock };
                    var o = rows.First(r => Math.Abs(r.Key - all[i].Pk) < 1e-6).Value;
                    for (int c = 0; c < 7; c++) { double x = mine[c] * dpk; maxd[c] = Math.Max(maxd[c], Math.Abs(x - o[c])); tot[c] += x; }
                }
                Console.WriteLine("       {0}: máx por columna {1}; totales {2} (listado {3})", mode.File, string.Join(" ", maxd.Select(x => x.ToString("0.000"))), string.Join(" ", tot.Select(x => x.ToString("0.0"))), string.Join(" ", cum.Select(x => x.ToString("0.0"))));
                Check(maxd.All(x => x < 0.006), mode.File + ": taludes por tramo a 0,006: " + string.Join(" ", maxd.Select(x => x.ToString("0.000"))));
                for (int c = 0; c < 7; c++) Check(Math.Abs(tot[c] - cum[c]) < 0.35, mode.File + ": total de la columna " + c + ": " + tot[c].ToString("0.000") + " frente a " + cum[c].ToString("0.000"));
            }
            // reparto del desmonte por tipo de terreno: terreno plano a 102, taludes de desmonte 0,5 x/y (a mano: pie de firme en 100 − t, con t = 0,54 / 0,94)
            var s = AreasBaseSection();
            foreach (var vv in s.Left.Concat(s.Right)) { vv.SlopePercent = 0; vv.Superelevated = false; }
            var prof = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60));
            double rise = 102 - (100 - 0.54 / 0.94), dx = rise * 0.5;
            var sv = CoronationMeasure.Slopes(prof, false, 0.5, 0.5);
            Check(Math.Abs(sv.CutLeft - dx) < 1e-9 && Math.Abs(sv.CutRight - dx) < 1e-9 && sv.FillLeft == 0 && sv.FillRight == 0, "taludes de desmonte de cada lado: " + sv.CutLeft.ToString("0.0000"));
            Check(Math.Abs(sv.Earth - 2 * dx * 0.5 / rise) < 1e-9 && Math.Abs(sv.Transit - 2 * dx * 0.5 / rise) < 1e-9 && Math.Abs(sv.Earth + sv.Transit + sv.Rock - 2 * dx) < 1e-9, "tierra y tránsito son la parte del talud a menos de 0,5 y entre 0,5 y 1 m bajo el terreno");
            var dev = CoronationMeasure.Slopes(prof, true, 0, 0);
            Check(Math.Abs(dev.CutLeft - Math.Sqrt(dx * dx + rise * rise)) < 1e-9 && Math.Abs(dev.Rock - 2 * dev.CutLeft) < 1e-9, "desarrollado: hipotenusa; sin geología todo roca");
            var fillProf = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, SecFlat(95, 60));
            var fv = CoronationMeasure.Slopes(fillProf, false, 0.5, 0.5);
            Check(fv.CutLeft == 0 && fv.FillLeft > 0 && Math.Abs(fv.FillLeft - fv.FillRight) < 1e-9 && fv.Earth == 0, "en terraplén solo taludes de terraplén");
        }

        /// <summary>T3.1 (RF-3, RF-11): las cuatro tablas y sus listados con los 115 perfiles de Ejemplo10.</summary>
        static void TestAreasTablesAndListings()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump)) { Console.WriteLine("       (omitida: faltan los oráculos de areas_038)"); return; }
            var all = LoadAreasDump(dump);
            var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList();
            var profiles = all.Select(ProfileOf).ToList(); profiles.Add(profiles[profiles.Count - 1]); // el volcado no trae el perfil del PK final: se repite el último
            var inv = CultureInfo.InvariantCulture;
            // Mediciones de Plataforma: 10 634,136 en total y los dos carriles como columnas
            var plat = AreasTables.Platform(pks, profiles, false, null);
            Check(plat.Rows.Count == 115 && plat.Columns.Length == 2 && Math.Abs(plat.Totals.Sum() - 10634.136) < 0.05, "plataforma: 115 tramos y 10 634,136 en total: " + plat.Totals.Sum().ToString("0.000", inv));
            var one = AreasTables.Platform(pks, profiles, false, n => n == "Carril der. 1");
            Check(one.Columns.Length == 1 && Math.Abs(one.Totals[0] - 8.9492 * 507.067) < 0.05, "un solo vector elegido: " + one.Totals[0].ToString("0.000", inv));
            // Transversales y Taludes: totales del pie de el programa de referencia (planta) con la tolerancia de los PK redondeados
            var tr = AreasTables.Transversals(pks, profiles, AreaCalc.Plan, true);
            double[] want = { 4879.805, 9669.648, 550.911, 1756.750, 0, 0, 888.482, 0 };
            for (int c = 0; c < 8; c++) Check(Math.Abs(tr.Totals[c] - want[c]) < (c < 2 ? 1.0 : 0.4), "transversales, total " + tr.Columns[c] + ": " + tr.Totals[c].ToString("0.000", inv));
            Check(tr.Extras.Count == 4 && Math.Abs(tr.Extras[0].Value - 482.067) < 0.01 && tr.Extras[1].Value == 0 && tr.Extras[2].Value == 0 && tr.Extras[3].Value == 0, "longitud de cuneta izquierda en planta 482,067: " + tr.Extras[0].Value.ToString("0.000", inv));
            var sl = AreasTables.Slopes(pks, profiles, AreaCalc.Developed, 0, 0);
            Check(Math.Abs(sl.Totals[1] - 368.810) < 0.1 && Math.Abs(sl.Totals[2] - 2341.266) < 0.4 && sl.Totals[0] == 0 && Math.Abs(sl.Totals[6] - sl.Totals[2]) < 1e-6, "taludes desarrollados: 368,810 y 2341,266, todo roca: " + string.Join(" ", sl.Totals.Select(x => x.ToString("0.000", inv))));
            var ln = AreasTables.Transversals(pks, profiles, AreaCalc.Length, true);
            Check(Math.Abs(ln.Totals[3] - 398.345) < 0.1, "transversales en longitudes: " + ln.Totals[3].ToString("0.000", inv));
            // Listado de Áreas: 116 filas, la primera sin ocupación ni asiento
            var ar = AreasTables.Areas(pks, profiles, new AreaOptions(1.1, 0.9), 0, 0, 0);
            Check(ar.Rows.Count == 116 && ar.Rows[0].Occupation == 0 && ar.Rows[0].Settlement == 0 && Math.Abs(ar.Rows[1].Occupation - 138.636) < 0.005, "listado de áreas: 116 filas y ocupación del PK 5 = 138,636");
            Check(Math.Abs(ar.OccupationTotal - 14543.255) < 1.5 && Math.Abs(ar.SettlementTotal - 3273.369) < 1.5, "totales de ocupación y asiento (el último perfil se repite): " + ar.OccupationTotal.ToString("0.000", inv) + " y " + ar.SettlementTotal.ToString("0.000", inv));
            // propiedades: suma de tramos = acumulado final; planta ≤ desarrollada
            foreach (var t in new[] { plat, tr, sl })
                for (int c = 0; c < t.Columns.Length; c++)
                    Check(Math.Abs(t.Rows.Sum(r => r.Tramo[c]) - t.Rows[t.Rows.Count - 1].Acc[c]) < 1e-6 && Math.Abs(t.Rows[t.Rows.Count - 1].Acc[c] - t.Totals[c]) < 1e-9, "suma de tramos = acumulado: " + t.Title + " / " + t.Columns[c]);
            var trDev = AreasTables.Transversals(pks, profiles, AreaCalc.Developed, true);
            Check(trDev.Totals[0] + trDev.Totals[1] >= tr.Totals[0] + tr.Totals[1] - 1e-9, "desarrollada ≥ planta");
            // formatos
            string text = AreasListing.Text(tr);
            Check(text.Contains("Listado de Mediciones de Transversales en Planta - Superficie") && text.Contains("C.Terraplén") && text.Contains("Coronación de Terraplén (m2)") && text.Contains("Longitud de cuneta izquierda en planta (m)"), "texto de Transversales con cabecera, columnas y pie");
            Check(AreasListing.Text(ln).Contains("Listado de Mediciones de Transversales en Planta - Longitud") && AreasListing.Text(ln).Contains("Coronación de Terraplén (m)"), "texto de Transversales en longitudes");
            Check(AreasListing.Text(sl).Contains("Terraplén Izquierdo") && AreasListing.Text(sl).Contains("Roca") && AreasListing.Text(sl).Contains("Superficie"), "texto de Taludes");
            Check(AreasListing.Text(plat).Contains("Vectores de Plataforma") && AreasListing.Text(plat).Contains("Carril izq. 1") && AreasListing.Text(plat).Contains("Plataforma: Superficie en planta"), "texto de Plataforma");
            string at = AreasListing.Text(ar);
            Check(at.Contains("Superficie Ocupación") && at.Contains("Asiento de Terraplén") && at.Contains("Des. Tránsito"), "texto del Listado de Áreas");
            string[] lines = AreasListing.Csv(tr).TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(lines.Length == 1 + 115 + 1 + 4 && lines[0].StartsWith("PK;C.Terraplén;") && lines[116].StartsWith("TOTALES;"), "CSV de Transversales: cabecera, 115 tramos, totales y 4 extras");
            Check(AreasListing.Csv(ar).TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None).Length == 1 + 116 + 1, "CSV del Listado de Áreas");
            var lt = AreasListing.Table(tr);
            Check(lt.Rows.Count == 115 && lt.Columns.Count == 1 + 16, "ListingTable de Transversales: " + lt.Rows.Count + " filas y " + lt.Columns.Count + " columnas");
            Check(AreasListing.Table(ar).Rows.Count == 116, "ListingTable del Listado de Áreas");
            // errores
            Check(ThrowsArg(() => AreasTables.Platform(new[] { 0.0 }, new[] { profiles[0] }, false, null)), "un solo PK");
            Check(ThrowsArg(() => AreasTables.Slopes(pks, profiles.Take(3).ToList(), AreaCalc.Plan, 0, 0)), "perfiles que no coinciden con los PK");
        }

        /// <summary>T4.1 (RF-1, RF-12): mediciones de áreas de un segmento con el eje y la rasante reales de Ejemplo10, avisos y rendimiento.</summary>
        static void TestAreasSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(Path.Combine(ej, "firme.TRA"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "itareas_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), FirmeSection());
                    var files = new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") },
                        { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }, { SegmentComponentKind.Transversales, Path.Combine(dir, "firme.TRA") }
                    };
                    var seg = SegmentFiles.FromFiles("firme", dir, files);
                    var d = SegmentFiles.Load(seg, dir);
                    AreasProfiles info;
                    var plat = AreasSegment.Platform(d, new AreasSegmentOptions(), false, null, out info);
                    Check(info.Pks.Count == 116 && plat.Rows.Count == 115 && Math.Abs(plat.Totals.Sum() - 10634.136) < 0.08, "plataforma del segmento: 116 PK y 10 634,136: " + plat.Totals.Sum().ToString("0.000", CultureInfo.InvariantCulture));
                    var ar = AreasSegment.Areas(d, new AreasSegmentOptions { Area = new AreaOptions(1.1, 0.9) }, out info);
                    Check(ar.Rows.Count == 116 && ar.OccupationTotal > 1000, "listado de áreas del segmento: " + ar.Rows.Count + " filas");
                    var tr = AreasSegment.Transversals(d, new AreasSegmentOptions(), AreaCalc.Plan, out info);
                    var tl = AreasSegment.Slopes(d, new AreasSegmentOptions(), AreaCalc.Developed, out info);
                    Check(tr.Rows.Count == 115 && tl.Rows.Count == 115 && tr.Totals[0] + tr.Totals[1] > 0, "Transversales y Taludes del segmento");
                    Check(AreasSegment.Transversals(d, new AreasSegmentOptions { Subgrade = true }, AreaCalc.Plan, out info).Rows.Count == 115, "con la subrasante");
                    // sin transversales del terreno solo funciona Plataforma
                    var noTra = SegmentFiles.Load(seg, dir); noTra.Tra = null;
                    Check(Throws(() => { AreasProfiles x; AreasSegment.Areas(noTra, new AreasSegmentOptions(), out x); }), "sin .TRA no hay áreas");
                    Check(AreasSegment.Platform(noTra, new AreasSegmentOptions(), false, null, out info).Rows.Count == 115, "sin .TRA la plataforma sí se mide");
                    var noGrade = SegmentFiles.Load(seg, dir); noGrade.Grade = null;
                    Check(Throws(() => { AreasProfiles x; AreasSegment.Platform(noGrade, new AreasSegmentOptions(), false, null, out x); }), "sin rasante");
                    var noSec = SegmentFiles.Load(seg, dir); noSec.Section = null;
                    Check(Throws(() => { AreasProfiles x; AreasSegment.Platform(noSec, new AreasSegmentOptions(), false, null, out x); }), "sin sección");
                    Check(ThrowsArg(() => { AreasProfiles x; AreasSegment.Platform(d, new AreasSegmentOptions { PkStart = 400, PkEnd = 300 }, false, null, out x); }), "rango no válido");
                    Check(AreasSegment.VectorNames(d.Section).SequenceEqual(new[] { "Carril der. 1", "Carril izq. 1" }), "nombres de los vectores: " + string.Join(", ", AreasSegment.VectorNames(d.Section)));
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
            // interpolación del terreno entre transversales y límites
            var tra = new TraDocument();
            var p0 = new TraProfile { Pk = 0 }; p0.Points.Add(new TraPoint { Offset = -10, Elevation = 100 }); p0.Points.Add(new TraPoint { Offset = 10, Elevation = 100 });
            var p1 = new TraProfile { Pk = 100 }; p1.Points.Add(new TraPoint { Offset = -20, Elevation = 110 }); p1.Points.Add(new TraPoint { Offset = 20, Elevation = 110 });
            tra.Profiles.Add(p0); tra.Profiles.Add(p1);
            var warn = new List<string>();
            var mid = AreasSegment.TerrainAt(tra, 25, warn);
            Check(warn.Count == 1 && mid.All(p => Math.Abs(p.Elevation - 102.5) < 1e-9) && mid.First().Offset == -20 && mid.Last().Offset == 20, "terreno interpolado a la cuarta parte: 102,5 y los desplazamientos de los dos perfiles");
            Check(AreasSegment.TerrainAt(tra, 100, warn).Count == 2 && warn.Count == 1, "PK con transversal: sin interpolar ni avisar");
            Check(Throws(() => AreasSegment.TerrainAt(tra, 150, null)) && Throws(() => AreasSegment.TerrainAt(tra, -5, null)) && Throws(() => AreasSegment.TerrainAt(new TraDocument(), 5, null)), "PK fuera de las transversales o sin .TRA");
            // rendimiento: 10 000 PK de un segmento sintético (eje recto, rasante plana y terreno interpolado)
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 50000 }, new[] { 0.0, 0 }, null, 0, false);
            var g = new GradeLine { Name = "g" }; g.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 }); g.Vertices.Add(new GradeVertex { Pk = 50000, Elevation = 100 });
            var big = new TraDocument();
            foreach (double pk in new[] { 0.0, 50000 }) { var tp = new TraProfile { Pk = pk }; tp.Points.Add(new TraPoint { Offset = -40, Elevation = 101 + pk / 50000 }); tp.Points.Add(new TraPoint { Offset = 40, Elevation = 101 + pk / 50000 }); big.Profiles.Add(tp); }
            var data = new SegmentData { Axis = axis, Grade = g, Section = AreasBaseSection(), Tra = big };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            AreasProfiles inf;
            var table = AreasSegment.Transversals(data, new AreasSegmentOptions { Interval = 5, Singular = false }, AreaCalc.Plan, out inf);
            Check(table.Rows.Count == 10000 && sw.Elapsed.TotalSeconds < 5, "10 000 tramos en " + sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
        }

        /// <summary>T1.2 (RF-2): cuneta en el solver, solo en desmonte; sin cuneta el resultado no cambia.</summary>
        static void TestAreasSolverDitch()
        {
            var s = AreasBaseSection();
            foreach (var v in s.Left.Concat(s.Right)) { v.SlopePercent = 0; v.Superelevated = false; }
            // terreno plano a 102 (desmonte): pie de firme y talud calculados a mano (firme 0,4, talud de firme 1,5, subrasante 4 %, talud de desmonte 0,5 x/y)
            var plain = SectionSolver.Solve(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60), false);
            double t = (100 - (100 - 0.4 - 0.04 * 3.5)) / (1 - 0.04 * 1.5), up = 3.5 + 1.5 * t, zp = 100 - t;
            var pie = plain.Points.Last(p => p.Code == "80");
            Check(Math.Abs(pie.Offset - up) < 1e-6 && Math.Abs(pie.Elevation - zp) < 1e-6, "pie de firme sin cuneta");
            var end0 = plain.Points[plain.Points.Count - 1];
            Check(end0.Code == "139" && Math.Abs(end0.Offset - (up + (102 - zp) * 0.5)) < 1e-6, "talud de desmonte sin cuneta desde el pie");
            Check(plain.Points.All(p => p.Code != "150"), "sin cuneta no hay puntos 150");

            s.DitchRight.Add(new DitchPoint(0.8, -0.5)); s.DitchRight.Add(new DitchPoint(1.8, 0.1));
            var res = SectionSolver.Solve(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60), false);
            var d = res.Points.Where(p => p.Code == "150").ToList();
            Check(d.Count == 2 && Math.Abs(d[0].Offset - (up + 0.8)) < 1e-6 && Math.Abs(d[0].Elevation - (zp - 0.5)) < 1e-6 && Math.Abs(d[1].Offset - (up + 1.8)) < 1e-6 && Math.Abs(d[1].Elevation - (zp + 0.1)) < 1e-6, "dos vértices de cuneta a la derecha desde el pie");
            var end = res.Points[res.Points.Count - 1];
            double su = up + 1.8, sz = zp + 0.1;
            Check(end.Code == "139" && Math.Abs(end.Offset - (su + (102 - sz) * 0.5)) < 1e-6 && Math.Abs(end.Elevation - 102) < 1e-6, "el talud arranca del borde exterior de la cuneta");
            var left = res.Points.First();
            Check(left.Code == "139" && Math.Abs(left.Offset + (up + (102 - zp) * 0.5)) < 1e-6, "el lado izquierdo, sin cuneta, no cambia");
            // en terraplén la cuneta no se inserta
            var fill = SectionSolver.Solve(s, 0, 100, 0, 0, 0, 0, SecFlat(95, 60), false);
            Check(fill.Points.All(p => p.Code != "150") && fill.Points[fill.Points.Count - 1].Code == "119", "en terraplén no hay cuneta");
        }

        /// <summary>T1.1 (RF-2): cuneta, geología, tierra vegetal y muro en la sección tipo y en el .ITSEC.</summary>
        static void TestAreasSectionFile()
        {
            var s = AreasBaseSection();
            Check(s.DitchLeft.Count == 0 && s.DitchRight.Count == 0 && s.EarthThickness == 0 && s.TransitThickness == 0 && s.TopsoilThickness == 0 && s.WallLeft == 0 && s.WallRight == 0, "por defecto no hay cuneta, geología, tierra vegetal ni muro");
            string plain = SectionFile.ToText(s);
            Check(!plain.Contains("cuneta") && !plain.Contains("geologia") && !plain.Contains("tierra_vegetal") && !plain.Contains("muro"), "una sección sin esos datos se escribe igual que antes");
            Check(SectionFile.ToText(SectionFile.Parse(plain)) == plain, "un .ITSEC anterior sale idéntico");

            s.DitchLeft.Add(new DitchPoint(0.8135, -0.6325)); s.DitchLeft.Add(new DitchPoint(1.8079, 0.1807));
            s.EarthThickness = 0.5; s.TransitThickness = 1.25; s.TopsoilThickness = 0.3; s.WallRight = 2;
            string text = SectionFile.ToText(s);
            Check(text.Contains("cuneta_izquierda=0.8135:-0.6325;1.8079:0.1807") && !text.Contains("cuneta_derecha"), "la cuneta se escribe «dx:dz» separada por «;»");
            Check(text.Contains("geologia=tierra:0.5;transito:1.25") && text.Contains("tierra_vegetal=0.3") && text.Contains("muro_derecha=2") && !text.Contains("muro_izquierda"), "geología, tierra vegetal y muro");
            var back = SectionFile.Parse(text);
            Check(back.DitchLeft.Count == 2 && Math.Abs(back.DitchLeft[1].Dx - 1.8079) < 1e-9 && Math.Abs(back.DitchLeft[1].Dz - 0.1807) < 1e-9 && back.DitchRight.Count == 0, "la cuneta vuelve igual");
            Check(back.EarthThickness == 0.5 && back.TransitThickness == 1.25 && back.TopsoilThickness == 0.3 && back.WallLeft == 0 && back.WallRight == 2, "los demás datos vuelven iguales");
            Check(SectionFile.ToText(back) == text, "ida y vuelta idéntica");

            // errores de formato
            string baseText = plain;
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "cuneta_izquierda=1:2:3\r\n")), "cuneta con tres campos");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "cuneta_izquierda=1:-0.5;0.5:0\r\n")), "cuneta con dx que no crece");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "cuneta_derecha=0:-0.5\r\n")), "cuneta con dx no positivo");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "geologia=tierra:-1;transito:0\r\n")), "espesor de tierra negativo");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "geologia=roca:1\r\n")), "capa de geología desconocida");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "tierra_vegetal=-0.1\r\n")), "tierra vegetal negativa");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "muro_izquierda=-2\r\n")), "muro negativo");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "muro_izquierda=abc\r\n")), "muro no numérico");
            Check(ThrowsArg(() => { var t = AreasBaseSection(); t.TopsoilThickness = -1; t.Validate(); }), "Validate: tierra vegetal negativa");
            Check(ThrowsArg(() => { var t = AreasBaseSection(); t.DitchLeft.Add(new DitchPoint(1, 0)); t.DitchLeft.Add(new DitchPoint(0.5, 0)); t.Validate(); }), "Validate: cuneta con dx que no crece");
            // texto de la cuneta y datos extra del cuadro de la sección (RF-13)
            var dp = SectionText.ParseDitch("0.8:-0.5; 1.8:0.1");
            Check(dp.Count == 2 && dp[1].Dx == 1.8 && dp[1].Dz == 0.1 && SectionText.FormatDitch(dp) == "0.8:-0.5; 1.8:0.1" && SectionText.ParseDitch("  ").Count == 0, "texto de la cuneta ida y vuelta");
            var ex = SectionText.ApplyExtras(AreasBaseSection(), "0.8:-0.5", "", 0.5, 1, 0.3, 0, 2);
            Check(ex.DitchLeft.Count == 1 && ex.DitchRight.Count == 0 && ex.EarthThickness == 0.5 && ex.TransitThickness == 1 && ex.TopsoilThickness == 0.3 && ex.WallRight == 2, "datos extra aplicados a la sección");
            Check(ThrowsFormat(() => SectionText.ParseDitch("1;2")) && ThrowsFormat(() => SectionText.ParseDitch("a:b")), "cuneta mal escrita");
            Check(ThrowsArg(() => SectionText.ApplyExtras(AreasBaseSection(), "1:0; 0.5:0", "", 0, 0, 0, 0, 0)) && ThrowsArg(() => SectionText.ApplyExtras(AreasBaseSection(), "", "", 0, 0, -1, 0, 0)), "cuneta no creciente y tierra vegetal negativa");
        }
    }
}


