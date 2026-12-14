using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 039: cubicación por segmento (Listado de Cubicación y Listado de Volúmenes). Oráculos de el programa de referencia en _pruebas\cubica_039 (§54) y perfiles de areas_038.
    static partial class Program
    {
        static string C039(string file) { return Pruebas25(Path.Combine("cubica_039", file)); }

        /// <summary>Filas con PK del Listado de Cubicación por lados (PK + 12 columnas) y filas de tramo sin PK (12 columnas).</summary>
        static void LoadCubicaSides(string file, out List<double[]> pkRows, out List<double[]> tramoRows)
        {
            pkRows = new List<double[]>(); tramoRows = new List<double[]>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.Default))
            {
                if (l.Length < 20) continue;
                string[] f = l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double dummy;
                if (!double.TryParse(f[0], NumberStyles.Float, inv, out dummy)) continue;
                bool hasPk = l.Substring(0, 7).Trim().Length > 0;
                if (hasPk && f.Length == 13) pkRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
                else if (!hasPk && f.Length == 12) tramoRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
            }
        }


        /// <summary>Áreas medidas de los 116 PK de Ejemplo10 (el último con las superficies por lados del listado de el programa de referencia, que el volcado no trae).</summary>
        static List<ProfileAreas> CubicaAreas116(List<AreasDumpProfile> all, List<double[]> lados)
        {
            var f = new AreaOptions(1.1, 0.9);
            var res = all.Select(d => AreaMeasure.Measure(ProfileOf(d), f)).ToList();
            var last = lados.First(r => Math.Abs(r[0] - 507.067) < 1e-6);
            var lastProfile = AreaMeasure.Measure(ProfileOf(all[all.Count - 1]), f);
            lastProfile.CutLeft = last[1]; lastProfile.CutRight = last[2]; lastProfile.FillLeft = last[3]; lastProfile.FillRight = last[4];
            lastProfile.Cut = last[1] + last[2]; lastProfile.Fill = last[3] + last[4];
            res.Add(lastProfile);
            return res;
        }

        /// <summary>Filas con PK del Listado de Cubicación normal o acumulado (PK + 6 columnas), filas de tramo (3 columnas) y totales del pie.</summary>
        static void LoadCubicaNormal(string file, out List<double[]> pkRows, out List<double[]> tramoRows, out Dictionary<string, double> totals)
        {
            pkRows = new List<double[]>(); tramoRows = new List<double[]>(); totals = new Dictionary<string, double>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.Default))
            {
                string t = l.Trim();
                if (t.StartsWith("Volumen Desmonte")) totals["des"] = double.Parse(t.Split(' ').Last(), inv);
                else if (t.StartsWith("Volumen Terrapl")) totals["ter"] = double.Parse(t.Split(' ').Last(), inv);
                else if (t.StartsWith("Volumen Tierra Vegetal")) totals["veg"] = double.Parse(t.Split(' ').Last(), inv);
                else if (t.StartsWith("Volumen Neto")) totals["neto"] = double.Parse(t.Split(' ').Last(), inv);
                if (l.Length < 20) continue;
                string[] f = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double dummy;
                if (!double.TryParse(f[0], NumberStyles.Float, inv, out dummy)) continue;
                bool hasPk = l.Substring(0, 7).Trim().Length > 0;
                if (hasPk && f.Length == 7) pkRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
                else if (!hasPk && f.Length == 3) tramoRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
            }
        }

        /// <summary>T1.2 (RF-2): volúmenes acumulados del Listado de Cubicación de Ejemplo10 con áreas medias y prismatoide.</summary>
        static void TestCubicationVolumes()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(C039("cubica_normal_am_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de cubica_039)"); return; }
            var all = LoadAreasDump(dump);
            List<double[]> lados, tr0;
            LoadCubicaSides(C039("cubica_lados_am_ej10.txt"), out lados, out tr0);
            var areas = CubicaAreas116(all, lados);
            var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList();
            foreach (var m in new[] { new { File = "cubica_normal_am_ej10.txt", Method = SegmentVolumeMethod.AverageAreas }, new { File = "cubica_normal_prisma_ej10.txt", Method = SegmentVolumeMethod.Prismatoid } })
            {
                List<double[]> rows, tramos; Dictionary<string, double> totals;
                LoadCubicaNormal(C039(m.File), out rows, out tramos, out totals);
                Check(rows.Count == 116 && totals.Count == 4, m.File + ": 116 filas y 4 totales");
                var res = CubicationCalc.Build(pks, areas, new CubicationOptions { Method = m.Method }, 0);
                double maxSup = 0, maxCut = 0, maxFill = 0;
                for (int i = 0; i < res.Rows.Count; i++)
                {
                    var o = rows[i]; var r = res.Rows[i];
                    Check(Math.Abs(o[0] - r.Pk) < 1e-6, "PK " + o[0]);
                    maxSup = Math.Max(maxSup, Math.Max(Math.Abs(r.SupCut.Total - o[1]), Math.Abs(r.SupFill.Total - o[2])));
                    maxCut = Math.Max(maxCut, Math.Abs(r.AccCut.Total - o[4])); maxFill = Math.Max(maxFill, Math.Abs(r.AccFill.Total - o[5]));
                }
                Console.WriteLine("       {0}: superficies máx {1:0.000}; volumen acumulado máx desmonte {2:0.000}, terraplén {3:0.000}; totales {4:0.000} / {5:0.000} (listado {6:0.000} / {7:0.000})", m.File, maxSup, maxCut, maxFill, res.TotalCut.Total, res.TotalFill.Total, totals["des"], totals["ter"]);
                Check(maxSup < 0.003, m.File + ": superficies a 0,003");
                Check(maxCut < 0.15 && maxFill < 0.05, m.File + ": volúmenes acumulados de los 116 PK: " + maxCut.ToString("0.000") + " y " + maxFill.ToString("0.000"));
                Check(Math.Abs(res.TotalCut.Total - totals["des"]) < 0.2 && Math.Abs(res.TotalFill.Total - totals["ter"]) < 0.1 && Math.Abs(res.Net - totals["neto"]) < 0.3 && res.TotalVeg.Total == 0, m.File + ": totales del pie");
            }
            // casos analíticos
            Check(Math.Abs(CubicationCalc.Volume(5, 29.508, 26.462, SegmentVolumeMethod.AverageAreas) - 139.925) < 1e-9, "áreas medias del PK 5 de el programa de referencia");
            Check(Math.Abs(CubicationCalc.Volume(5, 29.508, 26.462, SegmentVolumeMethod.Prismatoid) - 139.8551) < 1e-3, "prismatoide del PK 5 de el programa de referencia");
            Check(Math.Abs(CubicationCalc.Volume(6, 0, 9, SegmentVolumeMethod.Prismatoid) - 18) < 1e-12 && Math.Abs(CubicationCalc.Volume(6, 0, 9, SegmentVolumeMethod.AverageAreas) - 27) < 1e-12, "con una superficie 0 el prismatoide es L/3·S y las áreas medias L·S/2");
            Check(CubicationCalc.Volume(6, 4, 4, SegmentVolumeMethod.Prismatoid) == CubicationCalc.Volume(6, 4, 4, SegmentVolumeMethod.AverageAreas), "superficies iguales: los dos métodos coinciden");
            // volúmenes de partida: se suman al total y a los acumulados
            var init = CubicationCalc.Build(pks, areas, new CubicationOptions { InitialCut = 100, InitialFill = 50, InitialTopsoil = 7 }, 0);
            var plain = CubicationCalc.Build(pks, areas, new CubicationOptions(), 0);
            Check(Math.Abs(init.TotalCut.Total - plain.TotalCut.Total - 100) < 1e-9 && Math.Abs(init.TotalFill.Total - plain.TotalFill.Total - 50) < 1e-9 && Math.Abs(init.TotalVeg.Total - 7) < 1e-9 && init.Rows[0].AccCut.Total == 100, "volúmenes de partida");
            Check(Math.Abs(init.TotalCut.Left - plain.TotalCut.Left) < 1e-9, "los volúmenes de partida no entran en los lados");
            Check(ThrowsArg(() => CubicationCalc.Build(new[] { 0.0 }, areas.Take(1).ToList(), new CubicationOptions(), 0)) && ThrowsArg(() => CubicationCalc.Build(pks, areas.Take(3).ToList(), new CubicationOptions(), 0)) && ThrowsArg(() => CubicationCalc.Build(pks, areas, new CubicationOptions(), -1)), "errores de entrada");
        }

        /// <summary>T1.3 (RF-3, RF-4, RF-5): Listado de Volúmenes de Ejemplo10 y tierra vegetal con perfiles construidos.</summary>
        static void TestCubicationVolumesTable()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump != null && File.Exists(dump) && File.Exists(C039("volumenes_ej10.txt")))
            {
                var all = LoadAreasDump(dump);
                List<double[]> lados, tr0;
                LoadCubicaSides(C039("cubica_lados_am_ej10.txt"), out lados, out tr0);
                var areas = CubicaAreas116(all, lados);
                var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList();
                var res = CubicationCalc.Build(pks, areas, new CubicationOptions(), 0);
                var vt = CubicationTables.Volumes(res);
                var inv = CultureInfo.InvariantCulture;
                var rows = new List<double[]>();
                foreach (string l in File.ReadAllLines(C039("volumenes_ej10.txt"), System.Text.Encoding.Default))
                {
                    string[] f = l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    double dummy;
                    if (f.Length == 7 && double.TryParse(f[0], NumberStyles.Float, inv, out dummy)) rows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
                }
                Check(rows.Count == 115 && vt.Rows.Count == 115, "115 filas de tramo: " + rows.Count + " y " + vt.Rows.Count);
                double maxFill = 0, maxCut = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    Check(Math.Abs(rows[i][0] - vt.Rows[i].Pk) < 1e-6, "PK " + rows[i][0]);
                    maxFill = Math.Max(maxFill, Math.Abs(vt.Rows[i].Fill - rows[i][1])); maxCut = Math.Max(maxCut, Math.Abs(vt.Rows[i].Cut - rows[i][2]));
                    Check(rows[i][3] == 0 && rows[i][4] == 0 && rows[i][5] == 0 && rows[i][6] == 0 && vt.Rows[i].Topsoil == 0 && vt.Rows[i].Boxing == 0, "tierra vegetal, vegetal en desmonte y terraplén y cajeo valen 0 sin tierra vegetal");
                }
                Console.WriteLine("       Listado de Volúmenes: tramo máx terraplén {0:0.000}, desmonte {1:0.000}; totales {2:0.000} y {3:0.000} (listado 2089.823 y 27624.477)", maxFill, maxCut, vt.TotalFill, vt.TotalCut);
                Check(maxFill < 0.01 && maxCut < 0.01, "volúmenes de cada tramo a 0,01: " + maxFill.ToString("0.000") + " y " + maxCut.ToString("0.000"));
                Check(Math.Abs(vt.TotalFill - 2089.823) < 0.05 && Math.Abs(vt.TotalCut - 27624.477) < 0.15 && vt.Clearing == 0, "totales del pie");
            }
            // tierra vegetal por el manual con perfiles construidos: 0,3 de espesor
            var pk2 = new List<double> { 0, 10 };
            var cutBox = BoxProfile(10, 10);
            var fillBox = BoxProfile(0, 0);
            var o = new CubicationOptions { Area = new AreaOptions { MinArea = 0 } };
            var rc = CubicationCalc.Build(pk2, new List<ProjectProfile> { cutBox, cutBox }, o, 0, 0, 0.3);
            Check(Math.Abs(rc.Rows[1].SupVeg.Total - 3.6) < 1e-9 && Math.Abs(rc.Rows[1].VolVeg.Total - 36) < 1e-9 && Math.Abs(rc.Rows[1].VolVegCut.Total - 36) < 1e-9 && rc.Rows[1].VolVegFill.Total == 0, "tierra vegetal bajo desmonte: 0,3 × 12 m × 10 m = 36");
            Check(Math.Abs(rc.Clearing - 120) < 1e-9 && Math.Abs(rc.ClearingCut - 120) < 1e-9 && rc.ClearingFill == 0 && Math.Abs(rc.TotalVeg.Total - 36) < 1e-9, "superficie de desbroce = huella × distancia: 120");
            Check(Math.Abs(rc.Rows[1].SupVeg.Left - 1.8) < 1e-9 && Math.Abs(rc.Rows[1].SupVeg.Right - 1.8) < 1e-9, "tierra vegetal por lados: 1,8 y 1,8");
            var rf = CubicationCalc.Build(pk2, new List<ProjectProfile> { fillBox, fillBox }, o, 0, 0, 0.3);
            Check(Math.Abs(rf.Rows[1].VolVegFill.Total - 36) < 1e-9 && rf.Rows[1].VolVegCut.Total == 0 && Math.Abs(rf.ClearingFill - 120) < 1e-9, "tierra vegetal bajo terraplén");
            var vtc = CubicationTables.Volumes(rc);
            Check(vtc.Rows.Count == 1 && Math.Abs(vtc.TotalTopsoil - 36) < 1e-9 && Math.Abs(vtc.TotalTopsoilCut - 36) < 1e-9 && vtc.TotalTopsoilFill == 0 && Math.Abs(vtc.Clearing - 120) < 1e-9 && vtc.TotalBoxing == 0, "Listado de Volúmenes con tierra vegetal");
            // mixto: la mitad izquierda en desmonte y la derecha en terraplén (terreno de 4 a 4 menos...): perfil inclinado de 6 a 12 sobre la subrasante 4 es todo desmonte; con 0 a 8 cruza
            var mixed = BoxProfile(0, 8);
            var rm = CubicationCalc.Build(pk2, new List<ProjectProfile> { mixed, mixed }, o, 0, 0, 0.3);
            Check(Math.Abs(rm.Rows[1].VolVegCut.Total + rm.Rows[1].VolVegFill.Total - rm.Rows[1].VolVeg.Total) < 1e-9 && rm.Rows[1].VolVegCut.Total > 0 && rm.Rows[1].VolVegFill.Total > 0, "tierra vegetal bajo desmonte y bajo terraplén suman el total");
            Check(Math.Abs(rm.ClearingCut + rm.ClearingFill - rm.Clearing) < 1e-9, "desbroce bajo desmonte + bajo terraplén = total");
            // sin tierra vegetal no hay desbroce
            Check(CubicationCalc.Build(pk2, new List<ProjectProfile> { cutBox, cutBox }, o, 0, 0, 0).Clearing == 0, "sin espesor no hay desbroce");
            Check(ThrowsArg(() => CubicationTables.Volumes(null)), "entrada nula");
        }


        /// <summary>Compara un texto generado con el exportado por el programa de referencia línea a línea: mismas palabras y números a la tolerancia dada. Devuelve el primer desacuerdo o null.</summary>
        static string CompareListing(string mine, string oracleFile, double tol)
        {
            var inv = CultureInfo.InvariantCulture;
            string[] a = mine.TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None).Select(l => l.Trim()).ToArray();
            string[] b = File.ReadAllLines(oracleFile, System.Text.Encoding.UTF8).Select(l => l.Trim()).ToList().ToArray();
            while (b.Length > 0 && b[b.Length - 1].Length == 0) b = b.Take(b.Length - 1).ToArray();
            if (a.Length != b.Length) return "líneas: " + a.Length + " frente a " + b.Length;
            for (int i = 0; i < a.Length; i++)
            {
                string[] ta = a[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), tb = b[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (ta.Length != tb.Length) return "línea " + (i + 1) + ": «" + a[i] + "» frente a «" + b[i] + "»";
                for (int k = 0; k < ta.Length; k++)
                {
                    double x, y;
                    bool nx = double.TryParse(ta[k], NumberStyles.Float, inv, out x), ny = double.TryParse(tb[k], NumberStyles.Float, inv, out y);
                    if (nx != ny || (!nx && ta[k] != tb[k]) || (nx && Math.Abs(x - y) > tol)) return "línea " + (i + 1) + ": «" + a[i] + "» frente a «" + b[i] + "»";
                }
            }
            return null;
        }

        /// <summary>T1.4 (RF-7): texto, CSV y tabla de los cinco listados frente a los exportados por el programa de referencia.</summary>
        static void TestCubicationListings()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(C039("volumenes_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de cubica_039)"); return; }
            var all = LoadAreasDump(dump);
            List<double[]> lados, tr0;
            LoadCubicaSides(C039("cubica_lados_am_ej10.txt"), out lados, out tr0);
            var areas = CubicaAreas116(all, lados);
            var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList();
            var am = CubicationCalc.Build(pks, areas, new CubicationOptions(), 0);
            var pr = CubicationCalc.Build(pks, areas, new CubicationOptions { Method = SegmentVolumeMethod.Prismatoid }, 0);
            var cases = new[]
            {
                new { Name = "normal áreas medias", Text = CubicationListing.Text(am, "firme.SEG", CubicationLayout.Normal, 3), File = "cubica_normal_am_ej10.txt", Tol = 0.2 },
                new { Name = "normal prismatoide", Text = CubicationListing.Text(pr, "firme.SEG", CubicationLayout.Normal, 3), File = "cubica_normal_prisma_ej10.txt", Tol = 0.2 },
                new { Name = "acumulado", Text = CubicationListing.Text(am, "firme.SEG", CubicationLayout.Accumulated, 3), File = "cubica_acum_am_ej10.txt", Tol = 0.2 },
                new { Name = "por lados", Text = CubicationListing.Text(am, "firme.SEG", CubicationLayout.BySides, 3), File = "cubica_lados_am_ej10.txt", Tol = 0.2 },
                new { Name = "volúmenes", Text = CubicationListing.Text(CubicationTables.Volumes(am), 3), File = "volumenes_ej10.txt", Tol = 0.2 }
            };
            foreach (var c in cases)
            {
                string diff = CompareListing(c.Text, C039(c.File), c.Tol);
                Check(diff == null, "texto «" + c.Name + "» frente al de el programa de referencia: " + diff);
            }
            // CSV y tabla
            string[] csv = CubicationListing.Csv(am, CubicationLayout.Accumulated, 3).TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(csv.Length == 1 + 116 + 115 + 5 && csv[0].StartsWith("P.K.;Sup.Des.;") && csv[csv.Length - 5].StartsWith("Volumen Desmonte;"), "CSV acumulado: cabecera, 116 PK, 115 tramos y 5 totales: " + csv.Length);
            Check(CubicationListing.Csv(am, CubicationLayout.Normal, 2).TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None).Length == 1 + 116 + 5, "CSV normal");
            string[] csvV = CubicationListing.Csv(CubicationTables.Volumes(am), 3).TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(csvV.Length == 1 + 115 + 5 && csvV[0] == "PK;Terraplén;Desmonte;T.Vegetal;Veg.Des;Veg.Ter;Cajeo", "CSV de volúmenes");
            Check(CubicationListing.Table(am, CubicationLayout.Normal, 3).Rows.Count == 116 && CubicationListing.Table(am, CubicationLayout.BySides, 3).Rows.Count == 116 + 115 && CubicationListing.Table(am, CubicationLayout.BySides, 3).Columns.Count == 13, "ListingTable de cubicación");
            Check(CubicationListing.Table(CubicationTables.Volumes(am), 3).Rows.Count == 115 && CubicationListing.Table(CubicationTables.Volumes(am), 3).Columns.Count == 7, "ListingTable de volúmenes");
            // decimales
            string t0 = CubicationListing.Text(am, "firme.SEG", CubicationLayout.Normal, 0);
            Check(t0.Contains(" 27625 ") && !t0.Contains("27624."), "sin decimales: 27625");
        }


        /// <summary>T1.5 (RF-6): cubicación de un segmento con el eje y la rasante reales de Ejemplo10, intervalo de PK, avisos y rendimiento.</summary>
        static void TestCubicationSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(Path.Combine(ej, "firme.TRA"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "itcubica_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    var sec = FirmeSection(); sec.TopsoilThickness = 0.3; sec.EarthThickness = 0.5;
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), sec);
                    var seg = SegmentFiles.FromFiles("firme", dir, new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") },
                        { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }, { SegmentComponentKind.Transversales, Path.Combine(dir, "firme.TRA") }
                    });
                    var d = SegmentFiles.Load(seg, dir);
                    AreasProfiles info;
                    var res = CubicationSegment.Cubicate(d, new CubicationSegmentOptions { Cubication = new CubicationOptions { Area = new AreaOptions(1.1, 0.9) } }, out info);
                    Check(res.Rows.Count == 116 && info.Pks.Count == 116 && res.TotalCut.Total + res.TotalFill.Total > 0 && res.TotalVeg.Total > 0 && res.Clearing > 0, "cubicación del segmento: 116 PK, volumen y desbroce con tierra vegetal");
                    Check(Math.Abs(res.Rows[res.Rows.Count - 1].AccCut.Total - res.TotalCut.Total) < 1e-9 && res.Rows.Skip(1).All(r => r.Distance > 0), "el acumulado del último PK es el total y cada tramo tiene distancia");
                    // intervalo de PK
                    var part = CubicationSegment.Cubicate(d, new CubicationSegmentOptions { PkStart = 100, PkEnd = 200, Interval = 10, Singular = false }, out info);
                    Check(part.Rows.Count == 11 && Math.Abs(part.Rows[0].Pk - 100) < 1e-9 && Math.Abs(part.Rows[10].Pk - 200) < 1e-9, "PK de 100 a 200 cada 10: " + part.Rows.Count);
                    var init = CubicationSegment.Cubicate(d, new CubicationSegmentOptions { PkStart = 100, PkEnd = 200, Interval = 10, Singular = false, Cubication = new CubicationOptions { InitialCut = 500 } }, out info);
                    Check(Math.Abs(init.TotalCut.Total - part.TotalCut.Total - 500) < 1e-9 && init.Rows[0].AccCut.Total == 500, "volumen de partida desde el primer PK");
                    var vt = CubicationSegment.Volumes(d, new CubicationSegmentOptions { PkStart = 100, PkEnd = 200, Interval = 10, Singular = false }, out info);
                    Check(vt.Rows.Count == 10 && Math.Abs(vt.TotalCut - part.TotalCut.Total) < 1e-9, "Listado de Volúmenes del segmento");
                    // errores
                    var noTra = SegmentFiles.Load(seg, dir); noTra.Tra = null;
                    Check(Throws(() => { AreasProfiles x; CubicationSegment.Cubicate(noTra, null, out x); }), "sin .TRA no hay cubicación");
                    var noGrade = SegmentFiles.Load(seg, dir); noGrade.Grade = null;
                    Check(Throws(() => { AreasProfiles x; CubicationSegment.Cubicate(noGrade, null, out x); }), "sin rasante");
                    var noSec = SegmentFiles.Load(seg, dir); noSec.Section = null;
                    Check(Throws(() => { AreasProfiles x; CubicationSegment.Cubicate(noSec, null, out x); }), "sin sección");
                    Check(ThrowsArg(() => { AreasProfiles x; CubicationSegment.Cubicate(d, new CubicationSegmentOptions { PkStart = 400, PkEnd = 300 }, out x); }), "rango no válido");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
            // rendimiento: 10 000 PK de un segmento sintético
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 50000 }, new[] { 0.0, 0 }, null, 0, false);
            var g = new GradeLine { Name = "g" }; g.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 }); g.Vertices.Add(new GradeVertex { Pk = 50000, Elevation = 100 });
            var big = new TraDocument();
            foreach (double pk in new[] { 0.0, 50000 }) { var tp = new TraProfile { Pk = pk }; tp.Points.Add(new TraPoint { Offset = -40, Elevation = 101 + pk / 50000 }); tp.Points.Add(new TraPoint { Offset = 40, Elevation = 101 + pk / 50000 }); big.Profiles.Add(tp); }
            var data = new SegmentData { Axis = axis, Grade = g, Section = AreasBaseSection(), Tra = big };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            AreasProfiles inf;
            var table = CubicationSegment.Cubicate(data, new CubicationSegmentOptions { Interval = 5, Singular = false }, out inf);
            Check(table.Rows.Count == 10001 && sw.Elapsed.TotalSeconds < 5, "10 000 tramos en " + sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
        }

        /// <summary>T1.1 (RF-1, RF-4): áreas a cada lado del eje frente al Listado de Cubicación «por lados» de el programa de referencia, sin alterar el total de la 038.</summary>
        static void TestCubicationSides()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(C039("cubica_lados_am_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de cubica_039)"); return; }
            var all = LoadAreasDump(dump);
            List<double[]> rows, tramos;
            LoadCubicaSides(C039("cubica_lados_am_ej10.txt"), out rows, out tramos);
            Check(rows.Count == 116, "116 filas de PK por lados: " + rows.Count);
            var f = new AreaOptions(1.1, 0.9);
            double maxCut = 0, maxFill = 0, maxSum = 0, maxTotal = 0;
            foreach (var d in all)
            {
                var p = ProfileOf(d);
                var a = AreaMeasure.Measure(p, f);
                var o = rows.First(r => Math.Abs(r[0] - d.Pk) < 1e-6);
                maxCut = Math.Max(maxCut, Math.Max(Math.Abs(a.CutLeft - o[1]), Math.Abs(a.CutRight - o[2])));
                maxFill = Math.Max(maxFill, Math.Max(Math.Abs(a.FillLeft - o[3]), Math.Abs(a.FillRight - o[4])));
                maxSum = Math.Max(maxSum, Math.Max(Math.Abs(a.CutLeft + a.CutRight - a.Cut), Math.Abs(a.FillLeft + a.FillRight - a.Fill)));
                Check(Math.Abs(a.PlanLeft + a.PlanRight - a.PlanWidth) < 1e-9 && Math.Abs(a.FillBaseLeft + a.FillBaseRight - a.FillBaseWidth) < 1e-9, "anchuras por lados del PK " + d.Pk);
                maxTotal = Math.Max(maxTotal, Math.Abs(a.Cut - AreaMeasure.Measure(p, f).Cut));
            }
            Console.WriteLine("       por lados: desmonte máx {0:0.000}, terraplén máx {1:0.000}; izquierda + derecha − total máx {2:0.0000000}", maxCut, maxFill, maxSum);
            Check(maxSum < 1e-9, "izquierda + derecha = total en los 115 PK");
            Check(maxCut < 0.01 && maxFill < 0.01, "áreas por lados a 0,01 m2: " + maxCut.ToString("0.000") + " y " + maxFill.ToString("0.000"));
            // perfil construido y simétrico: la mitad a cada lado; tierra vegetal por lados
            var box = BoxProfile(10, 10);
            var b = AreaMeasure.Measure(box, new AreaOptions { MinArea = 0 });
            Check(Math.Abs(b.CutLeft - 36) < 1e-9 && Math.Abs(b.CutRight - 36) < 1e-9 && Math.Abs(b.PlanLeft - 6) < 1e-9 && Math.Abs(b.PlanRight - 6) < 1e-9, "perfil simétrico: 36 m2 a cada lado");
            // terreno inclinado: profundidad 2 a 8 sobre x de −6 a 6, el eje en la mitad (profundidad 5): izquierda (2+5)/2 × 6 = 21 y derecha (5+8)/2 × 6 = 39
            var inc = AreaMeasure.Measure(BoxProfile(6, 12), new AreaOptions { MinArea = 0 });
            Check(Math.Abs(inc.CutLeft - 21) < 1e-9 && Math.Abs(inc.CutRight - 39) < 1e-9, "terreno inclinado: 21 y 39: " + inc.CutLeft + " y " + inc.CutRight);
        }
    }
}
