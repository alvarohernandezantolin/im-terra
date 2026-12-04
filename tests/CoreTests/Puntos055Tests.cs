using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 055 (Puntos ▸ Códigos y resto) con los datos de el programa de referencia de _pruebas\puntos_055 (§71).

        static string T055(string file) { return Pruebas25(Path.Combine("puntos_055", file)); }

        static double D055(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Copia de la BDC en español de el programa de referencia (nunca la de la instalación).</summary>
        static List<CodeEntry> Bdc055() { return BdcFile.Read(T055("REF_es_copia.BDC")).Entries; }

        /// <summary>Volcado de <c>pdump.lsp</c> → puntos editables con nombre, coordenadas, código y nivel (grupo 280).</summary>
        static List<EditPoint> Dump055(string file)
        {
            var res = new List<EditPoint>();
            foreach (string l in File.ReadAllLines(T055(file), Encoding.UTF8))
            {
                var f = l.Split('|');
                if (f.Length < 5) continue;
                var c = f[2].Trim().Split(' ');
                var s = f[3].Split(';');
                var m = System.Text.RegularExpressions.Regex.Match(f[4], @"280=(\d+)");
                res.Add(new EditPoint
                {
                    Name = s[0], Code = s.Length > 1 ? s[1] : "", X = D055(c[0]), Y = D055(c[1]), Z = D055(c[2]),
                    Level = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0,
                });
            }
            return res;
        }

        static Dictionary<string, EditPoint> ByName055(IEnumerable<EditPoint> pts)
        {
            var d = new Dictionary<string, EditPoint>(StringComparer.Ordinal);
            foreach (var p in pts) d[p.Name] = p;
            return d;
        }

        /// <summary>Aplica un resultado sobre una copia de la lista (como hace el CAD).</summary>
        static List<EditPoint> Applied055(List<EditPoint> pts, EditResult r)
        {
            var mod = ByName055(r.Modified);
            return pts.Select(p => mod.TryGetValue(p.Name, out var q) ? q : p.Clone()).ToList();
        }

        // ------------------------------------------------------------- T1: clasificar

        static void TestClassify055()
        {
            var bdc = Bdc055();
            Check(bdc.Count == 19, "la BDC de el programa de referencia en español tiene 19 filas: " + bdc.Count);

            // Casos sueltos [APP §71]
            Check(CodeLevels.LevelFor("BT I", bdc) == 2 && CodeLevels.LevelFor("BT  I", bdc) == 2 && CodeLevels.LevelFor("BT F", bdc) == 2, "se corta en el primer espacio");
            Check(CodeLevels.LevelFor("bt", bdc) == 2, "sin distinguir mayúsculas");
            Check(CodeLevels.LevelFor("BR5", bdc) == 3 && CodeLevels.LevelFor("EJE1", bdc) == 3, "comodines BR* y EJE*");
            Check(CodeLevels.LevelFor("XX,BT", bdc) == 2 && CodeLevels.LevelFor("BT,XX", bdc) == 2, "compuestos: el que está en la BDC");
            Check(CodeLevels.LevelFor("BR5,BT", bdc) == 3 && CodeLevels.LevelFor("BT,BR5", bdc) == 2, "compuestos: el primero que está en la BDC");
            Check(CodeLevels.LevelFor("BTX", bdc) == null && CodeLevels.LevelFor("1BT", bdc) == null && CodeLevels.LevelFor("ZZZ", bdc) == null, "sin fila: null (sin quitar dígitos)");
            Check(CodeLevels.LevelFor("", bdc) == null && CodeLevels.LevelFor(null, bdc) == null, "vacío: null");
            Check(CodeLevels.LevelFor("GUARDARRAIL", bdc) == 0, "GUARDARRAIL tiene nivel 0");
            Check(CodeLevels.LevelFor(" BT", bdc) == 2, "un espacio delante se quita (el programa de referencia no lo reconoce: no se copia)");

            // Demo1 tal cual se importó (todos nivel 1) → los niveles de el programa de referencia, 64 cambiados
            var r0 = Dump055("r0_demo1.txt");
            Check(r0.Count == 101 && r0.All(p => p.Level == 1), "r0: 101 puntos en nivel 1");
            var res = CodeLevels.Classify(r0, bdc, 1);
            Check(res.Modified.Count == 64, "64 puntos clasificados como el programa de referencia: " + res.Modified.Count);
            Check(res.Info.Any(i => i.StartsWith("64 puntos clasificados", StringComparison.Ordinal)), "mensaje «64 puntos clasificados»: " + string.Join(" | ", res.Info));
            var r1 = ByName055(Dump055("r1_clasificar.txt"));
            foreach (var p in Applied055(r0, res))
                Check(p.Level == r1[p.Name].Level, "punto " + p.Name + " (" + p.Code + "): nivel " + p.Level + " y el programa de referencia " + r1[p.Name].Level);

            // Los códigos de prueba en nivel 4 (r2) → r3, 10 cambiados
            var r2 = Dump055("r2_codigos_prueba.txt");
            res = CodeLevels.Classify(r2, bdc, 1);
            Check(res.Modified.Count == 10, "10 puntos clasificados: " + res.Modified.Count);
            var r3 = ByName055(Dump055("r3_clasificar_prueba.txt"));
            foreach (var p in Applied055(r2, res))
                Check(p.Level == r3[p.Name].Level, "punto " + p.Name + " (" + p.Code + "): nivel " + p.Level + " y el programa de referencia " + r3[p.Name].Level);

            // Con «dejarlos como están» (D-1), BTX y 1BT siguen en 4
            res = CodeLevels.Classify(r2, bdc, null);
            Check(res.Modified.Count == 8, "sin tocar los que no tienen fila cambian 8: " + res.Modified.Count);
            var kept = ByName055(Applied055(r2, res));
            Check(kept["10"].Level == 4 && kept["11"].Level == 4, "BTX y 1BT siguen en el nivel 4");

            // Tercera tanda: r3 con los puntos 15-20 cambiados de código y en nivel 4 → r4, 6 cambiados
            var r4 = ByName055(Dump055("r4_clasificar_prueba2.txt"));
            var before4 = Dump055("r3_clasificar_prueba.txt").Select(p =>
            {
                var q = p.Clone();
                if (new[] { "15", "16", "17", "18", "19", "20" }.Contains(p.Name)) { q.Code = r4[p.Name].Code; q.Level = 4; }
                return q;
            }).ToList();
            res = CodeLevels.Classify(before4, bdc, 1);
            Check(res.Modified.Count == 6, "6 puntos clasificados: " + res.Modified.Count);
            foreach (var p in Applied055(before4, res))
            {
                if (p.Name == "20") { Check(p.Level == 2 && r4[p.Name].Level == 1, "« BT»: aquí 2 (se quita el espacio), el programa de referencia"); continue; }
                Check(p.Level == r4[p.Name].Level, "punto " + p.Name + " («" + p.Code + "»): nivel " + p.Level + " y el programa de referencia " + r4[p.Name].Level);
            }
        }

        // ------------------------------------------------------------- T1: códigos por polilíneas

        static CodePolyline Poly055(string layer, params double[] xy)
        {
            var p = new CodePolyline(layer);
            for (int i = 0; i + 1 < xy.Length; i += 2) p.AddVertex(xy[i], xy[i + 1]);
            return p;
        }

        static void TestCodePoly055()
        {
            var vert = Poly055("PR_VERTICES", 317.67, 222.54, 315.601, 237.945, 313.98, 251.949, 300.0, 260.0);
            var tramo = Poly055("PR_TRAMO", 246.992, 246.469, 266.992, 246.469);
            var polys = new List<CodePolyline> { vert, tramo };

            // Sustituir con 0,1: el 111 (vértice exacto) y el 110 (a 0,05); ni el 109 (0,30) ni el 112 (a mitad de tramo) [APP §71]
            var r4 = Dump055("r4_clasificar_prueba2.txt");
            var res = CodeFromPolylines.Assign(r4, polys, 0.1, false);
            var names = res.Modified.Select(p => p.Name).OrderBy(n => n).ToList();
            Check(string.Join(",", names) == "110,111", "sustituir 0,1: 110 y 111: " + string.Join(",", names));
            Check(res.Modified.All(p => p.Code == "PR_VERTICES"), "con el nombre de la capa");
            Check(res.Modified.All(p => p.Level == 2), "no toca el nivel");
            var r5 = ByName055(Dump055("r5_codpol_sustituir.txt"));
            foreach (var p in Applied055(r4, res)) Check(p.Code == r5[p.Name].Code, "punto " + p.Name + ": «" + p.Code + "» y el programa de referencia «" + r5[p.Name].Code + "»");
            Check(res.Info.Any(i => i.StartsWith("2 códigos asignados", StringComparison.Ordinal)), "mensaje «2 códigos asignados»");

            // Añadir con 0,5 sobre r5: el 109 pasa a «LBD, PR_VERTICES»; el 110 y el 111 ya lo tienen y no se repite (D-3; el programa de referencia sí)
            var r5l = Dump055("r5_codpol_sustituir.txt");
            res = CodeFromPolylines.Assign(r5l, polys, 0.5, true);
            names = res.Modified.Select(p => p.Name).ToList();
            Check(names.Count == 1 && names[0] == "109", "añadir 0,5: solo cambia el 109: " + string.Join(",", names));
            Check(res.Modified[0].Code == "LBD, PR_VERTICES", "con «, » como el programa de referencia: " + res.Modified[0].Code);
            var r6 = ByName055(Dump055("r6_codpol_anadir.txt"));
            Check(r6["109"].Code == "LBD, PR_VERTICES", "igual que el programa de referencia en el 109");
            Check(r6["110"].Code == "PR_VERTICES, PR_VERTICES", "el programa de referencia repite el código (defecto que no se copia)");

            // Casos
            Check(CodeFromPolylines.ValidateTolerance(0) == "La tolerancia debe ser distinta de 0", "tolerancia 0");
            Check(CodeFromPolylines.ValidateTolerance(-1) != null && CodeFromPolylines.ValidateTolerance(0.01) == null, "tolerancia negativa y válida");
            var p1 = new List<EditPoint> { new EditPoint { Name = "1", X = 0, Y = 0, Code = "" }, new EditPoint { Name = "2", X = 10, Y = 0, Code = "AB" } };
            var two = new List<CodePolyline> { Poly055("CAPA1", 0, 0, 10, 0), Poly055("CAPA2", 0, 0.005, 5, 5), Poly055("CAPA1", 0, 0, 1, 1) };
            res = CodeFromPolylines.Assign(p1, two, 0.01, false);
            var m = ByName055(res.Modified);
            Check(m["1"].Code == "CAPA1, CAPA2", "sustituir con dos capas: las dos, sin repetir: " + m["1"].Code);
            Check(m["2"].Code == "CAPA1", "el otro punto: " + m["2"].Code);
            res = CodeFromPolylines.Assign(p1, new List<CodePolyline> { Poly055("NUEVO", 0, 0, 10, 0) }, 0.01, true);
            m = ByName055(res.Modified);
            Check(m["1"].Code == "NUEVO" && m["2"].Code == "AB, NUEVO", "añadir a vacío y a un código: " + m["1"].Code + " | " + m["2"].Code);
            Check(CodeFromPolylines.Assign(p1, new List<CodePolyline> { Poly055("ZZ", 10, 0) }, 0.01, true).Modified.Count == 0, "una polilínea de un vértice se ignora");
            var ab = new List<EditPoint> { new EditPoint { Name = "3", X = 0, Y = 0, Code = "ab I" } };
            Check(CodeFromPolylines.Assign(ab, new List<CodePolyline> { Poly055("AB", 0, 0, 1, 0) }, 0.01, true).Modified.Count == 0, "ya lo tiene (con sufijo y en minúsculas): no se añade");
        }

        // ------------------------------------------------------------- T2: códigos diferentes y BDC

        static void TestDistinct055()
        {
            var bdc = Bdc055();
            var codes = Dump055("r6_codpol_anadir.txt").Select(p => p.Code).ToList();
            var list = DistinctCodes.Count(codes, bdc);
            // El listado de el programa de referencia (r7_coddif.txt): «N. Puntos  Código  BDC  Descripción»
            var expected = new List<string>();
            foreach (string l in File.ReadAllLines(T055("r7_coddif.txt"), Encoding.UTF8))
            {
                var f = l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                int n;
                if (f.Length >= 3 && int.TryParse(f[0], out n)) expected.Add(n + " " + f[1] + " " + (f[2] == "Sí" ? "S" : "N"));
            }
            Check(expected.Count == 19, "r7 tiene 19 códigos: " + expected.Count);
            var got = list.Select(c => c.Count + " " + c.Code + " " + (c.InBdc ? "S" : "N")).ToList();
            Check(string.Join(" | ", got) == string.Join(" | ", expected), "los 19 códigos como el programa de referencia:\n" + string.Join(" | ", got) + "\n" + string.Join(" | ", expected));
            Check(DistinctCodes.Normalize(" 1bt I") == "BT" && DistinctCodes.Normalize("12") == "12", "normalizar: dígitos iniciales fuera salvo si es todo número");
            var t = DistinctCodes.ToListing(list);
            Check(t.Columns.Count == 4 && t.Rows.Count == 19, "listado de 4 columnas y 19 filas");
        }

        static void TestBdcWriter055()
        {
            string src = T055("REF_es_copia.BDC");
            string dst = Path.Combine(_out, "bdc055_copia.BDC");
            File.Copy(src, dst, true);
            byte[] before = File.ReadAllBytes(dst);
            var add = new List<CodeEntry> { BdcWriter.Defaults("AES"), BdcWriter.Defaults("bt"), BdcWriter.Defaults("NUEVO") };
            int n = BdcWriter.Append(dst, add);
            Check(n == 2, "añade AES y NUEVO, no BT (ya está): " + n);
            byte[] after = File.ReadAllBytes(dst);
            Check(after.Length > before.Length && after.Take(before.Length).SequenceEqual(before), "las filas de antes quedan igual, byte a byte");
            var r = BdcFile.Read(dst);
            Check(r.Issues.Count == 0, "se vuelve a leer sin avisos: " + string.Join("; ", r.Issues));
            Check(r.Entries.Count == 21, "21 filas: " + r.Entries.Count);
            var aes = r.Entries.First(e => e.Code == "AES");
            Check(aes.Level == 1 && aes.Kind == CodeKind.Block && aes.Layer == "AES" && aes.Color == 7 && aes.Element == "-" && aes.ScalePlan == 1, "valores por defecto de D-4");
            Check(BdcWriter.Append(dst, add) == 0, "la segunda vez no añade nada");
            string text = File.ReadAllText(dst);
            Check(!text.Contains("\n\n"), "sin líneas en blanco intercaladas");
            Check(BdcWriter.Row(aes).Split('\t').Length == 13, "13 columnas como el programa de referencia");

            // Copia de la de el programa de referencia + filas nuevas (P-2)
            string own = Path.Combine(_out, "bdc055_propia.BDC");
            if (File.Exists(own)) File.Delete(own);
            int k = BdcWriter.CopyWith(src, own, new[] { BdcWriter.Defaults("ZZZ") });
            Check(k == 1 && BdcFile.Read(own).Entries.Count == 20, "copia propia con 20 filas");
            Check(BdcWriter.IsProtected(@"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\Puntos\REF.BDC"), "la de la instalación está protegida");
            Check(!BdcWriter.IsProtected(own), "la propia no");
        }

        // ------------------------------------------------------------- T3: comparación y reparto

        static void TestCompareFiles055()
        {
            var fmt = new PointFormat { Fields = PointFormat.ParseFields("NXYZ"), Separator = FieldSeparator.Espacios };
            var errors = new List<string>();
            var a = PointFile.Read(T055("Demo1.pun"), fmt, errors);
            var b = PointFile.Read(T055("Demo1_mod.pun"), fmt, errors);
            Check(errors.Count == 0 && a.Count == 101 && b.Count == 101, "ficheros leídos: " + a.Count + " y " + b.Count);
            var r = PointFileCompare.Compare(a, b);
            Check(r.Rows.Count == 102, "101 del primero + el 200: " + r.Rows.Count);
            Check(r.Matched == 100 && r.OnlyFirst == 1 && r.OnlySecond == 1, "100 emparejados, 1 solo en el primero, 1 solo en el segundo");
            var byName = r.Rows.Where(x => x.Name1 != null).ToDictionary(x => x.Name1);
            Check(Near054(byName["3"].DZ, 0.1, 1e-6) && Near054(byName["3"].D3, 0.1, 1e-6) && double.IsNaN(byName["3"].Azimuth), "3: dZ 0,100 y azimut vacío [r8]");
            Check(Near054(byName["5"].DX, 0.1, 1e-6) && Near054(byName["5"].Azimuth, 100, 1e-6), "5: dX 0,100 y azimut 100 [r8]");
            Check(Near054(byName["10"].DZ, -0.13, 1e-6), "10: dZ −0,130 [r8]");
            Check(byName["6"].D3 == 0 && byName["6"].Name2 == "6", "6 igual, con los dos nombres");
            Check(byName["8"].Status == PointCompareStatus.OnlyFirst && byName["8"].Name2 == null, "8 solo en el primero (el programa de referencia lo compara con el 2)");
            var last = r.Rows[r.Rows.Count - 1];
            Check(last.Status == PointCompareStatus.OnlySecond && last.Name2 == "200", "200 solo en el segundo, al final");
            Check(r.Rows.Take(3).Select(x => x.Name1).SequenceEqual(new[] { "2", "3", "5" }), "en el orden del primer fichero");
            // Cuadrantes del azimut (gon, 0 = +Y)
            Func<double, double, double> az = (dx, dy) => PointFileCompare.Azimuth(dx, dy);
            Check(Near054(az(0, 1), 0, 1e-9) && Near054(az(1, 0), 100, 1e-9) && Near054(az(0, -1), 200, 1e-9) && Near054(az(-1, 0), 300, 1e-9), "azimut en los cuatro ejes");
            Check(Near054(az(-7.981, -36.648), 213.650819, 1e-5), "el azimut que dio el programa de referencia al comparar el 8 con el 2");
            // Repetidos
            var rep = new List<PointRecord> { new PointRecord { Name = "1", X = 0, Y = 0, Z = 0 }, new PointRecord { Name = "1", X = 5, Y = 0, Z = 0 } };
            var rr = PointFileCompare.Compare(rep, new List<PointRecord> { new PointRecord { Name = "1", X = 1, Y = 0, Z = 0 } });
            Check(rr.Warnings.Count > 0 && Near054(rr.Rows[0].DX, 1, 1e-9), "repetidos avisados; se usa el primero");
            var t = PointFileCompare.ToListing(r, 3);
            Check(t.Columns.Count == 9 && t.Rows.Count == 102, "listado de 9 columnas");
        }

        static void TestSplit055()
        {
            Check(ListingSplit.LinesFor(101, 2) == 51 && ListingSplit.TablesFor(101, 51) == 2, "101 filas: 2 tablas de 51 [APP §71]");
            Check(ListingSplit.LinesFor(101, 1) == 101 && ListingSplit.TablesFor(101, 101) == 1, "una tabla");
            Check(ListingSplit.LinesFor(0, 3) == 0 && ListingSplit.TablesFor(0, 10) == 1, "sin filas");
            Check(ListingSplit.LinesFor(10, 0) == 10 && ListingSplit.TablesFor(10, 0) == 1, "valores no válidos: una tabla");
        }

        static void TestSpeed055()
        {
            var bdc = Bdc055();
            var rnd = new Random(55);
            string[] codes = { "BT", "BT I", "LBD", "XX,BT", "ZZZ", "BR5", "", "EXP F", "1BT", "ARBOL" };
            var pts = new List<EditPoint>();
            for (int i = 0; i < 10000; i++) pts.Add(new EditPoint { Name = (i + 1).ToString(CultureInfo.InvariantCulture), X = rnd.NextDouble() * 1000, Y = rnd.NextDouble() * 1000, Code = codes[i % codes.Length], Level = 1 });
            var polys = new List<CodePolyline>();
            for (int k = 0; k < 100; k++)
            {
                var p = new CodePolyline("C" + k);
                for (int v = 0; v < 100; v++) p.AddVertex(rnd.NextDouble() * 1000, rnd.NextDouble() * 1000);
                polys.Add(p);
            }
            var sw = Stopwatch.StartNew();
            CodeLevels.Classify(pts, bdc, 1);
            CodeFromPolylines.Assign(pts, polys, 0.5, true);
            DistinctCodes.Count(pts.Select(p => p.Code), bdc);
            Check(sw.Elapsed.TotalSeconds <= 2, "10 000 puntos en clasificar, asignar y listar ≤ 2 s: " + sw.Elapsed.TotalSeconds.ToString("0.00"));
            var a = new List<PointRecord>(); var b = new List<PointRecord>();
            for (int i = 0; i < 100000; i++) { a.Add(new PointRecord { Name = "P" + i, X = i, Y = i, Z = 0 }); b.Add(new PointRecord { Name = "P" + (100000 - i), X = i, Y = i + 0.01, Z = 0 }); }
            sw.Restart();
            var r = PointFileCompare.Compare(a, b);
            Check(sw.Elapsed.TotalSeconds <= 2 && r.Rows.Count > 0, "comparar 100 000 puntos ≤ 2 s: " + sw.Elapsed.TotalSeconds.ToString("0.00"));
        }
    }
}
