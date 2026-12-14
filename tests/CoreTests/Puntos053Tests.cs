using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 053 (Puntos ▸ Crear Puntos) con los volcados de el programa de referencia de _pruebas\puntos_053 (§69, Ejemplo09).

        static string T053(string file) { return Pruebas25(Path.Combine("puntos_053", file)); }

        static double D053(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Un punto del volcado de el programa de referencia (`volcar.lsp`): nombre, código, nivel y coordenadas.</summary>
        sealed class Dump053Point { public string Name = "", Code = ""; public int Level; public double X, Y, Z; }

        static Dictionary<string, Dump053Point> ReadPoints053(string file)
        {
            var res = new Dictionary<string, Dump053Point>(StringComparer.Ordinal);
            Dump053Point cur = null; int n300 = 0;
            foreach (string l in File.ReadAllLines(T053(file)))
            {
                if (l == "--") { if (cur != null) res[cur.Name] = cur; cur = null; n300 = 0; continue; }
                if (l.StartsWith("0=", StringComparison.Ordinal)) { cur = new Dump053Point(); continue; }
                if (cur == null) continue;
                if (l.StartsWith("10=", StringComparison.Ordinal))
                {
                    var f = l.Substring(3).Trim().Split(' ');
                    cur.X = D053(f[0]); cur.Y = D053(f[1]); cur.Z = D053(f[2]);
                }
                else if (l.StartsWith("300=", StringComparison.Ordinal))
                {
                    n300++;
                    if (n300 == 1) cur.Name = l.Substring(4); else if (n300 == 2) cur.Code = l.Substring(4);
                }
                else if (l.StartsWith("280=", StringComparison.Ordinal)) cur.Level = int.Parse(l.Substring(4), CultureInfo.InvariantCulture);
            }
            return res;
        }

        /// <summary>Polilíneas del volcado (`pr053-dumppoly`): capa y vértices.</summary>
        static List<KeyValuePair<string, List<XYZ>>> ReadPolys053(string file)
        {
            var res = new List<KeyValuePair<string, List<XYZ>>>();
            string layer = null; List<XYZ> cur = null;
            foreach (string l in File.ReadAllLines(T053(file)))
            {
                if (l.StartsWith("POLY capa=", StringComparison.Ordinal)) { layer = l.Substring(10).Split(' ')[0]; cur = new List<XYZ>(); continue; }
                if (l == "--") { if (cur != null) res.Add(new KeyValuePair<string, List<XYZ>>(layer, cur)); cur = null; continue; }
                if (cur == null) continue;
                var f = l.Trim().Split(' ');
                cur.Add(new XYZ(D053(f[0]), D053(f[1]), D053(f[2])));
            }
            return res;
        }

        static double Dist2D053(double x1, double y1, double x2, double y2) { return Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2)); }

        static PlanAxis Axis053() { return AxisEje.Read(T053("Solera.EJE")); }

        static Dictionary<string, EditPoint> ByName053(IEnumerable<EditPoint> pts)
        {
            var d = new Dictionary<string, EditPoint>(StringComparer.Ordinal);
            foreach (var p in pts) { Check(!d.ContainsKey(p.Name), "nombre repetido en el resultado: " + p.Name); d[p.Name] = p; }
            return d;
        }

        // ------------------------------------------------------------- T1

        static void TestNearIndex053()
        {
            var idx = new NearPointIndex(0.001);
            Check(idx.TryAdd(100, 200), "el primer punto entra");
            Check(!idx.TryAdd(100.0007, 200), "a 0,7 mm es el mismo punto");
            Check(!idx.TryAdd(100.0005, 200.0005), "a 0,71 mm en diagonal es el mismo punto");
            Check(idx.TryAdd(100.0013, 200), "a 1,3 mm son dos puntos");
            Check(idx.TryAdd(-100, -200), "coordenadas negativas");
            Check(idx.Contains(-100.0009, -200) && !idx.Contains(-100.0011, -200), "contains con negativas");
            Check(idx.Contains(100.0019, 200), "a 0,6 mm del segundo");

            var pts = new List<EditPoint> { new EditPoint { Name = "7" }, new EditPoint { Name = "A12" }, new EditPoint { Name = "003" } };
            Check(PointConvert.FirstNumber(pts) == 8, "primer número tras 7 y 003: " + PointConvert.FirstNumber(pts));
            Check(PointConvert.FirstNumber(new EditPoint[0]) == 1, "con el dibujo vacío, 1");
        }

        // ------------------------------------------------------------- T2

        static void TestVerSup053()
        {
            var tin = SupFile.Read(T053("Solera.SUP"));
            var oracle = ReadPoints053("v1_versup.txt");
            var r = PointConvert.FromSurface(tin, "Solera", new EditPoint[0], new PointConvertOptions());
            Check(r.Points.Added.Count == 1321 && oracle.Count == 1321, "1321 puntos: " + r.Points.Added.Count);
            var got = ByName053(r.Points.Added);
            double max = 0;
            foreach (var o in oracle.Values)
            {
                EditPoint p;
                Check(got.TryGetValue(o.Name, out p), "falta el punto " + o.Name);
                max = Math.Max(max, Math.Max(Dist2D053(p.X, p.Y, o.X, o.Y), Math.Abs(p.Z - o.Z)));
                Check(p.Code == o.Code && o.Code == "SUP-SOLERA", "código del " + o.Name + ": " + p.Code);
                Check(p.Level == 0 && p.Layer == "PUNTOS", "nivel y capa del " + o.Name);
            }
            Check(max <= 1e-6, "vértice i → punto i: " + max);
            var again = PointConvert.FromSurface(tin, "Solera", r.Points.Added, new PointConvertOptions());
            Check(again.Points.Added.Count == 0 && again.Duplicates == 1321, "segunda pasada: 0 creados (" + again.Points.Added.Count + ", " + again.Duplicates + " repetidos)");
            Check(PointConvert.SurfaceCode("mi sup") == "SUP-MI SUP" && PointConvert.SurfaceCode("") == "SUP-", "código de superficie");
        }

        // ------------------------------------------------------------- T3

        static void TestEjeTra053()
        {
            var axis = Axis053();
            var tra = TraFile.Read(T053("Solera.TRA"));
            var oracle = ReadPoints053("v2_ejetra_pts.txt");
            var r = PointConvert.FromCross(axis, tra, new EditPoint[0], new CrossPointOptions { AssignCodes = true, DrawProfiles = true, DrawContour = true });
            Check(oracle.Count == 1764, "volcado de 1764 puntos");
            // Diferencia declarada: el programa de referencia no crea el 83 (fila de distancia 0,000 tras la de −0,001, en el PK 19,458) pero sí el 5 a 1,000 mm del 4;
            // con nuestro eje el 83 queda a 1,02 mm del 82 y, con la tolerancia de 1 mm (D-2), se crea: 1765 puntos, uno más.
            Check(r.Points.Added.Count == 1765 && r.Duplicates == 3, "1765 puntos: " + r.Points.Added.Count + " (" + r.Duplicates + " repetidos)");
            var got = ByName053(r.Points.Added);
            Check(got.ContainsKey("83") && Dist2D053(got["83"].X, got["83"].Y, got["82"].X, got["82"].Y) > 0.001, "el 83 a más de 1 mm del 82");
            // D-2: se conserva el primero. el programa de referencia dejó el 1748 (PK 357,655) y quitó el 1674, el 1695 y el 1726, que caen en el mismo sitio;
            // nosotros dejamos el 1674 y quitamos los otros tres.
            foreach (string n in new[] { "1695", "1726", "1748" }) Check(!got.ContainsKey(n), "el " + n + " no debe crearse (D-2)");
            Check(got.ContainsKey("1674"), "el 1674 se conserva (D-2)");
            double max = 0, maxZ = 0;
            foreach (var o in oracle.Values)
            {
                string name = o.Name == "1748" ? "1674" : o.Name;
                EditPoint p;
                Check(got.TryGetValue(name, out p), "falta el punto " + name);
                max = Math.Max(max, Dist2D053(p.X, p.Y, o.X, o.Y));
                maxZ = Math.Max(maxZ, Math.Abs(p.Z - o.Z));
                Check(p.Code == "REF" && o.Code == "REF", "código del " + name + ": " + p.Code);
                Check(p.Level == 0, "nivel del " + name);
            }
            Check(max <= 0.01, "posición frente a el programa de referencia ≤ 0,01 m: " + max);
            Check(maxZ <= 1e-6, "cota del perfil: " + maxZ);

            // Perfiles en planta y contorno (v2_ejetra_polys.txt)
            var polys = ReadPolys053("v2_ejetra_polys.txt");
            var profs = polys.Where(k => k.Key == "PERTRAN-TRANS").Select(k => k.Value).ToList();
            var cont = polys.Where(k => k.Key == "ROT-CONTORNO").Select(k => k.Value).ToList();
            Check(profs.Count == 86 && cont.Count == 1 && cont[0].Count == 206, "volcado: 86 perfiles y contorno de 206");
            Check(r.Profiles.Count == 86, "86 perfiles en planta: " + r.Profiles.Count);
            double maxP = 0;
            foreach (var o in profs)
            {
                var mine = r.Profiles.OrderBy(m => Dist2D053(m[0].X, m[0].Y, o[0].X, o[0].Y)).First();
                Check(mine.Count == o.Count, "vértices del perfil que empieza en " + o[0] + ": " + mine.Count + " / " + o.Count);
                for (int i = 0; i < o.Count; i++) { maxP = Math.Max(maxP, Dist2D053(mine[i].X, mine[i].Y, o[i].X, o[i].Y)); Check(Math.Abs(mine[i].Z - o[i].Z) < 1e-6, "cota del perfil"); }
            }
            Check(maxP <= 0.01, "perfiles en planta ≤ 0,01 m: " + maxP);
            // el programa de referencia repite el primer vértice al final de la polilínea cerrada (206 = 205 + 1): nosotros no lo repetimos.
            var oc = cont[0];
            Check(Dist2D053(oc[0].X, oc[0].Y, oc[205].X, oc[205].Y) < 1e-9, "el programa de referencia repite el primer vértice al final");
            oc = oc.Take(205).ToList();
            Check(r.Contour != null && r.Contour.Count == 205, "contorno de 205 vértices: " + (r.Contour == null ? 0 : r.Contour.Count));
            int start = Enumerable.Range(0, r.Contour.Count).OrderBy(i => Dist2D053(r.Contour[i].X, r.Contour[i].Y, oc[0].X, oc[0].Y)).First();
            double bestFwd = 0, bestBack = 0;
            for (int i = 0; i < oc.Count; i++)
            {
                var a = r.Contour[(start + i) % oc.Count];
                var b = r.Contour[((start - i) % oc.Count + oc.Count) % oc.Count];
                bestFwd = Math.Max(bestFwd, Dist2D053(a.X, a.Y, oc[i].X, oc[i].Y));
                bestBack = Math.Max(bestBack, Dist2D053(b.X, b.Y, oc[i].X, oc[i].Y));
            }
            Check(Math.Min(bestFwd, bestBack) <= 0.01, "contorno vértice a vértice ≤ 0,01 m: " + Math.Min(bestFwd, bestBack));

            // Rango de PK 100-200, nivel 2, sin códigos del perfil (v3)
            var o3 = ReadPoints053("v3_ejetra_100_200.txt");
            var r3 = PointConvert.FromCross(axis, tra, new EditPoint[0], new CrossPointOptions { PkStart = 100, PkEnd = 200, Level = 2 });
            Check(r3.Points.Added.Count == 487 && o3.Count == 487, "487 puntos en 100-200: " + r3.Points.Added.Count);
            Check(r3.Profiles.Count == 0 && r3.Contour == null, "sin perfiles ni contorno si no se piden");
            var g3 = ByName053(r3.Points.Added);
            double max3 = 0;
            foreach (var o in o3.Values)
            {
                EditPoint p;
                Check(g3.TryGetValue(o.Name, out p), "falta el " + o.Name + " (100-200)");
                max3 = Math.Max(max3, Dist2D053(p.X, p.Y, o.X, o.Y));
                Check(p.Code == o.Code && o.Code.StartsWith("P.K.:", StringComparison.Ordinal), "código P.K. del " + o.Name + ": " + p.Code + " / " + o.Code);
                Check(p.Level == 2 && o.Level == 2, "nivel 2");
            }
            Check(max3 <= 0.01, "100-200 ≤ 0,01 m: " + max3);
            Check(PointConvert.PkCode(100) == "P.K.:100.000" && PointConvert.PkCode(19.4581) == "P.K.:19.458", "formato del código P.K.");

            // PK inicial mayor que el final: se intercambian
            var r4 = PointConvert.FromCross(axis, tra, new EditPoint[0], new CrossPointOptions { PkStart = 200, PkEnd = 100, Level = 2 });
            Check(r4.Points.Added.Count == 487, "PK al revés: 487");
        }

        // ------------------------------------------------------------- T4

        static void TestEjeLon053()
        {
            var axis = Axis053();
            var lon = LonFile.Read(T053("Solera.LON"));
            var oracle = ReadPoints053("v4_ejelon.txt");
            var r = PointConvert.FromProfile(axis, lon, new EditPoint[0], new ProfilePointOptions());
            Check(oracle.Count == 91, "volcado de 91");
            // D-3: el vértice de PK 358,332 (0,4 mm tras el fin del eje) entra con la tolerancia de 1 mm: 92, uno más que el programa de referencia.
            Check(r.Points.Added.Count == 92, "92 puntos: " + r.Points.Added.Count);
            var got = ByName053(r.Points.Added);
            double max = 0;
            foreach (var o in oracle.Values)
            {
                EditPoint p;
                Check(got.TryGetValue(o.Name, out p), "falta el " + o.Name);
                max = Math.Max(max, Dist2D053(p.X, p.Y, o.X, o.Y));
                Check(Math.Abs(p.Z - o.Z) < 1e-6, "cota del " + o.Name);
                Check(p.Code == o.Code, "código del " + o.Name + ": " + p.Code + " / " + o.Code);
            }
            Check(max <= 0.01, "longitudinal ≤ 0,01 m: " + max);
            Check(got.ContainsKey("92") && got["92"].Code == "Punto Singular,REF", "el 92.º (PK 358,332)");

            // Un PK más de 1 mm fuera del eje no da punto
            var lon2 = LonFile.Parse("*x\r\n*y\r\n   10.000 100.000 A\r\n  358.340 100.000 B\r\n  -0.010 100.000 C\r\n", "x.LON");
            var r2 = PointConvert.FromProfile(axis, lon2, new EditPoint[0], new ProfilePointOptions());
            Check(r2.Points.Added.Count == 1 && r2.OutOfAxis == 2 && r2.Points.Added[0].Name == "1", "PK fuera del eje: " + r2.Points.Added.Count + " / " + r2.OutOfAxis);
            Check(r2.Points.Warnings.Any(w => w.Contains("fuera del eje")), "se avisa de los PK fuera del eje");

            // Rango
            var r3 = PointConvert.FromProfile(axis, lon, new EditPoint[0], new ProfilePointOptions { PkStart = 100, PkEnd = 200, Level = 3 });
            Check(r3.Points.Added.Count == lon.Points.Count(p => p.Pk >= 100 && p.Pk <= 200), "rango del longitudinal");
            Check(r3.Points.Added.All(p => p.Level == 3), "nivel 3");
        }

        // ------------------------------------------------------------- T5

        static void TestAttributeText053()
        {
            var o = new AttributeTextOptions();
            Check(o.PointLayer == "PUNTOS_1" && o.NameLayer == "PUNTOS-N_1" && o.ZLayer == "PUNTOS-Z_1" && o.CodeLayer == "PUNTOS-CODIGOS_1", "capas por defecto");
            Check(AttributeText.LayerColor(o, o.PointLayer) == 2 && AttributeText.LayerColor(o, o.NameLayer) == 7 && AttributeText.LayerColor(o, o.ZLayer) == 1 && AttributeText.LayerColor(o, o.CodeLayer) == 3, "colores de el programa de referencia");
            Check(AttributeText.LayerFor(o, "NUMERO") == "PUNTOS-N_1" && AttributeText.LayerFor(o, "cota") == "PUNTOS-Z_1" && AttributeText.LayerFor(o, "CODIGO") == "PUNTOS-CODIGOS_1", "capa por etiqueta");
            Check(AttributeText.LayerFor(o, "OTRO") == "PUNTOS-N_1", "otras etiquetas en la del nombre");
            Check(AttributeText.MakesText("12", false) && !AttributeText.MakesText("12", true) && !AttributeText.MakesText("  ", false), "solo los visibles con texto");
        }

        static void TestPointEntry053()
        {
            var t = new PointEntryTable(new[] { "7", "A3" });
            Check(t.NextName() == "8", "siguiente tras 7: " + t.NextName());
            string err;
            // Las filas de v6_intro.txt, tecleadas como en el programa de referencia
            Check(t.Add("1", "0", "468500", "4169400", "1235", "Insertado", out err), "fila 1: " + err);
            Check(t.Add("1", "0", "468510", "4169410", "1236", "Insertado", out err), "fila 1 repetida: " + err);
            Check(t.Add("2", "0", "468500", "4169400", "1240", "Insertado", out err), "fila 2: " + err);
            Check(t.Add("3", "3", "468520", "4169420", "1237", "ARBOL", out err), "fila 3: " + err);
            Check(t.NextName() == "8", "el siguiente sigue siendo 8 (el mayor del dibujo y la tabla + 1)");
            Check(t.Rows[0].RepeatedName && t.Rows[1].RepeatedName && !t.Rows[2].RepeatedName, "nombre repetido marcado");
            Check(t.Rows[0].RepeatedXY && t.Rows[2].RepeatedXY && !t.Rows[1].RepeatedXY, "coordenadas repetidas marcadas");
            Check(t.Warnings().Count == 2, "dos avisos al aceptar: " + string.Join(" | ", t.Warnings()));

            var oracle = ReadPoints053("v6_intro.txt");
            var pts = t.ToPoints("PUNTOS");
            Check(pts.Count == 4, "cuatro puntos");
            foreach (var o in oracle.Values)
                Check(pts.Any(p => p.Name == o.Name && Math.Abs(p.X - o.X) < 1e-9 && Math.Abs(p.Y - o.Y) < 1e-9 && Math.Abs(p.Z - o.Z) < 1e-9 && p.Code == o.Code && p.Level == o.Level), "punto " + o.Name + " " + o.X);

            Check(!t.Add("", "0", "1", "2", "", "", out err) && err.Contains("nombre"), "nombre vacío: " + err);
            Check(!t.Add("9", "0", "x", "2", "", "", out err) && err.Contains("X"), "X no numérica: " + err);
            Check(!t.Add("9", "7", "1", "2", "", "", out err) && err.Contains("nivel"), "nivel fuera de 0-4: " + err);
            Check(t.Add("9", "", "1,5", "2.25", "", "", out err) && double.IsNaN(t.Rows.Last().Z) && Math.Abs(t.Rows.Last().X - 1.5) < 1e-12, "Z opcional y coma decimal: " + err);
            Check(t.NextName() == "10", "tras el 9: " + t.NextName());
            t.RemoveAt(t.Rows.Count - 1);
            Check(t.Rows.Count == 4 && t.NextName() == "8", "borrar fila");
            Check(t.Replace(3, "3", "3", "468520", "4169420", "1238", "ARBOL", out err) && Math.Abs(t.Rows[3].Z - 1238) < 1e-12, "editar fila");
        }

        static void TestLimits053()
        {
            var axis = Axis053();
            var tra = TraFile.Read(T053("Solera.TRA"));
            var r = PointConvert.FromCross(axis, tra, new EditPoint[0], new CrossPointOptions { PkStart = 1000, PkEnd = 2000 });
            Check(r.Points.Added.Count == 0 && r.Points.Warnings.Any(w => w.Contains("ningún perfil")), "rango sin perfiles: " + string.Join(" | ", r.Points.Warnings));
            // Un solo perfil con un vértice: un punto; el contorno necesita dos perfiles
            var one = TraFile.Parse("*a\r\n*b\r\n   50.000    2.000 1000.000 REF\r\n", "u.TRA");
            var r1 = PointConvert.FromCross(axis, one, new EditPoint[0], new CrossPointOptions { DrawProfiles = true, DrawContour = true });
            Check(r1.Points.Added.Count == 1 && r1.Contour == null && r1.Profiles.Count == 0, "un perfil de un vértice: un punto, sin polilíneas");
            // Nombres no numéricos en el dibujo: se ignoran para numerar
            var ex = new List<EditPoint> { new EditPoint { Name = "B7", X = 0, Y = 0 }, new EditPoint { Name = "12", X = 1, Y = 1 } };
            var r2 = PointConvert.FromCross(axis, one, ex, new CrossPointOptions());
            Check(r2.Points.Added[0].Name == "13", "numera tras el 12: " + r2.Points.Added[0].Name);
            Check(r2.Points.Added[0].Code == "P.K.:50.000", "código P.K. sin casilla");
            // Malla (P-1): un punto por nodo con cota
            var grid = new GridDem(3, 2, 1000, 2000, 5, 5, new float[] { 1, 2, float.NaN, 4, 5, 6 });
            var rg = PointConvert.FromGrid(grid, "malla", new EditPoint[0], new PointConvertOptions());
            Check(rg.Points.Added.Count == 5 && rg.Points.Added[0].Code == "SUP-MALLA" && Math.Abs(rg.Points.Added[0].X - 1002.5) < 1e-9 && Math.Abs(rg.Points.Added[0].Y - 1997.5) < 1e-9, "malla: 5 nodos con cota");
        }

        static void TestSpeed053()
        {
            int n = 316;
            var xs = new double[n * n]; var ys = new double[n * n]; var zs = new double[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int k = j * n + i; xs[k] = i * 2.0; ys[k] = j * 2.0; zs[k] = 100 + Math.Sin(i * 0.1); }
            var tris = new List<int>();
            for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int a = j * n + i; tris.Add(a); tris.Add(a + 1); tris.Add(a + n); tris.Add(a + 1); tris.Add(a + n + 1); tris.Add(a + n); }
            var tin = new Tin(xs, ys, zs, tris.ToArray());
            var sw = Stopwatch.StartNew();
            var r = PointConvert.FromSurface(tin, "Rapida", new EditPoint[0], new PointConvertOptions());
            sw.Stop();
            Check(r.Points.Added.Count == n * n, "todos los vértices: " + r.Points.Added.Count);
            Check(sw.Elapsed.TotalSeconds < 10, "100 000 vértices en < 10 s: " + sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture));
        }
    }
}
