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
        // Pruebas de la spec 064a (Longitudinales ▸ ficheros .LON) con los oráculos de el programa de referencia de ITCP_PRUEBAS25\longitudinales_064a\ (§84):
        // e01-e03 Editar, m01 Mezclar, x01 Mezclar con Transversales, c01 Comparación, t01-t02 y p01 desde el .TRA, r02-r04 Regresión,
        // d01-d02 Convertir Perfil de Dibujo (vértices del DXF paso0_064a.dxf) y n01 Entrada de Perfil.

        static readonly CultureInfo Inv064a = CultureInfo.InvariantCulture;
        static string Pr064a(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "longitudinales_064a", name); }
        static bool Have064a(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr064a(n))); }
        static void Skip064a() { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\longitudinales_064a)"); }

        /// <summary>Compara PK y cota (0,001) y, si se pide, el código, vértice a vértice.</summary>
        static void SameLon064a(IList<LonPoint> got, IList<LonPoint> want, bool codes, string what)
        {
            bool ok = got.Count == want.Count;
            int bad = -1;
            for (int i = 0; ok && i < got.Count; i++)
            {
                bool same = Math.Abs(got[i].Pk - want[i].Pk) <= 0.0011 && Math.Abs(got[i].Elevation - want[i].Elevation) <= 0.0011
                    && (!codes || (got[i].Comment ?? "") == (want[i].Comment ?? "").TrimEnd());
                if (!same) { ok = false; bad = i; }
            }
            string detail = bad < 0 ? got.Count + " vértices en lugar de " + want.Count
                : "vértice " + bad + ": " + Fmt064a(got[bad]) + " en lugar de " + Fmt064a(want[bad]);
            Check(ok, what + ": " + (ok ? "igual" : detail));
        }

        static string Fmt064a(LonPoint p) { return p.Pk.ToString("0.000", Inv064a) + " " + p.Elevation.ToString("0.000", Inv064a) + " «" + p.Comment + "»"; }

        static LonPoint P064a(double pk, double z, string code = null) { return new LonPoint { Pk = pk, Elevation = z, Comment = code }; }

        static void TestLonEdit064a()
        {
            if (!Have064a("Solera.LON", "e01_despk.LON", "e02_descota.LON", "e03_invertir.LON")) { Skip064a(); return; }
            var lon = LonFile.Read(Pr064a("Solera.LON"));
            var e01 = LonEdit.ShiftPk(lon, 1000);
            SameLon064a(e01.Points, LonFile.Read(Pr064a("e01_despk.LON")).Points, true, "Desplazar P.K. 1000 (e01)");
            Check(e01.HeaderLines.Count == 2 && lon.Points[0].Pk == 0, "conserva la cabecera (D-5) y no toca el original");
            SameLon064a(LonEdit.ShiftElevation(lon, 50).Points, LonFile.Read(Pr064a("e02_descota.LON")).Points, true, "Desplazar Cotas +50 (e02)");
            // el programa de referencia corta el código en el primer espacio y añade dos vértices (358,332; 0) de la cabecera: aquí no (D-6)
            var inv = LonEdit.Invert(lon);
            var want = LonFile.Read(Pr064a("e03_invertir.LON")).Points.Take(lon.Points.Count).ToList();
            SameLon064a(inv.Points, want, false, "Invertir (e03 sin sus dos líneas finales)");
            Check(inv.Points[0].Comment == "Punto Singular,REF" && inv.Points[inv.Points.Count - 1].Comment == "Punto Singular,REF" && inv.HeaderLines.Count == 2,
                "Invertir conserva los códigos enteros y la cabecera: «" + inv.Points[0].Comment + "»");
            var twice = LonEdit.Invert(inv);
            SameLon064a(twice.Points, lon.Points, true, "invertir dos veces devuelve el original");
            var one = new LonDocument(); one.Points.Add(P064a(5, 100, "A"));
            Check(LonEdit.Invert(one).Points[0].Pk == 5, "un solo vértice queda igual");
        }

        static void TestLonMerge064a()
        {
            if (!Have064a("Solera.LON", "SoleraB.LON", "m01_mezclar.LON")) { Skip064a(); return; }
            var m = LonEdit.Merge(LonFile.Read(Pr064a("Solera.LON")), LonFile.Read(Pr064a("SoleraB.LON")));
            var want = LonFile.Read(Pr064a("m01_mezclar.LON"));
            SameLon064a(m.Points, want.Points, true, "Mezclar Longitudinales (m01)");
            Check(m.HeaderLines.SequenceEqual(want.HeaderLines), "cabecera del primero");
        }

        static void TestLonMergeTra064a()
        {
            if (!Have064a("SoleraB.LON", "Solera8.TRA", "x01_mezclatra.LON")) { Skip064a(); return; }
            int replaced, added; var warn = new List<string>();
            var m = LonEdit.MergeTra(LonFile.Read(Pr064a("SoleraB.LON")), TraFile.Read(Pr064a("Solera8.TRA")), warn, out replaced, out added);
            SameLon064a(m.Points, LonFile.Read(Pr064a("x01_mezclatra.LON")).Points, true, "Mezclar con Transversales (x01)");
            Check(replaced == 3 && added == 4 && warn.Count == 0, "3 sustituidos y 4 añadidos: " + replaced + " " + added + " " + string.Join("; ", warn));
            // P-1: un PK del .TRA fuera del .LON se añade igual
            var lon = new LonDocument(); lon.Points.Add(P064a(10, 1)); lon.Points.Add(P064a(20, 2));
            m = LonEdit.MergeTra(lon, TraFile.Read(Pr064a("Solera8.TRA")), warn, out replaced, out added);
            Check(m.Points[0].Pk == 0 && m.Points[m.Points.Count - 1].Pk == 25 && replaced == 2 && added == 5, "PK fuera del .LON añadidos (P-1)");
        }

        static void TestLonCompare064a()
        {
            if (!Have064a("Solera.LON", "SoleraB.LON", "c01_comparar.txt")) { Skip064a(); return; }
            var a = LonFile.Read(Pr064a("Solera.LON"));
            var b = LonFile.Read(Pr064a("SoleraB.LON"));
            var o = new GradeCompareOptions { Start = 0, End = a.Points[a.Points.Count - 1].Pk };
            var rows = LonCompare.Rows(a, b, o);
            var want = File.ReadAllLines(Pr064a("c01_comparar.txt"))
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                .Where(t => t.Length == 4 && t.All(s => double.TryParse(s, NumberStyles.Float, Inv064a, out double _)))
                .Select(t => t.Select(s => double.Parse(s, Inv064a)).ToArray()).ToList();
            Check(rows.Count == want.Count, rows.Count + " filas en lugar de " + want.Count);
            int bad = -1;
            for (int i = 0; i < Math.Min(rows.Count, want.Count) && bad < 0; i++)
            {
                var r = rows[i]; var w = want[i];
                if (Math.Abs(r.Pk - w[0]) > 0.0011 || Math.Abs(r.Z1 - w[1]) > 0.0011 || Math.Abs(r.Z2 - w[2]) > 0.0011 || Math.Abs(r.Diff - w[3]) > 0.0011) bad = i;
            }
            Check(bad < 0, "fila " + bad + " distinta");
            var t = LonCompare.ToTable(rows, "Solera", "SoleraB");
            Check(t.Title.Contains("Comparación de Longitudinales") && t.Title.Contains("Solera") && t.Columns.Count == 4, "listado: " + t.Title);
            // P-5: fuera de un perfil la cota queda en blanco
            var shortB = new LonDocument(); shortB.Points.Add(P064a(0, 1)); shortB.Points.Add(P064a(10, 2));
            var r2 = LonCompare.Rows(a, shortB, new GradeCompareOptions { Start = 0, End = 20, Interval = 10, Vertices = false });
            Check(r2.Count == 3 && Math.Abs(r2[1].Z2 - 2) < 1e-9 && double.IsNaN(r2[2].Z2) && double.IsNaN(r2[2].Diff), "fuera del perfil 2: en blanco");
        }

        static void TestLonFromTra064a()
        {
            if (!Have064a("Solera8.TRA", "t01_tra_d0.LON", "t02_tra_d2_5.LON", "p01_pk5.LON")) { Skip064a(); return; }
            var tra = TraFile.Read(Pr064a("Solera8.TRA"));
            var warn = new List<string>();
            var t0 = LonFromTra.AtOffset(tra, 0, warn);
            SameLon064a(t0.Points, LonFile.Read(Pr064a("t01_tra_d0.LON")).Points, false, "Convertir de Transversales, distancia 0 (t01)");
            Check(t0.Points.All(p => p.Comment == null) && t0.HeaderLines.SequenceEqual(tra.HeaderLines), "sin código y con la cabecera del .TRA");
            SameLon064a(LonFromTra.AtOffset(tra, 2.5, warn).Points, LonFile.Read(Pr064a("t02_tra_d2_5.LON")).Points, false, "distancia 2,5 (t02)");
            Check(warn.Count == 0, "sin avisos: " + string.Join("; ", warn));
            // P-2: una distancia fuera de todos los cortes omite cada PK con aviso
            var far = LonFromTra.AtOffset(tra, 50, warn);
            Check(far.Points.Count == 0 && warn.Count == 7, "distancia 50: " + far.Points.Count + " vértices y " + warn.Count + " avisos");
            SameLon064a(LonFromTra.FromSection(tra, 5).Points, LonFile.Read(Pr064a("p01_pk5.LON")).Points, true, "Convertir un PK de Transversales, PK 5 (p01)");
            bool threw = false;
            try { LonFromTra.FromSection(tra, 7); } catch (ArgumentException ex) { threw = ex.Message.Contains("19.458") || ex.Message.Contains("19,458"); }
            Check(threw, "PK que no existe: error con los PK disponibles");
        }

        /// <summary>Los puntos de puntos_regresion2.txt (NCXYZ).</summary>
        static List<PointRecord> Points064a()
        {
            return File.ReadAllLines(Pr064a("puntos_regresion2.txt")).Where(l => l.Trim().Length > 0)
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                .Select(t => new PointRecord { Name = t[0], Code = t[1], X = double.Parse(t[2], Inv064a), Y = double.Parse(t[3], Inv064a), Z = double.Parse(t[4], Inv064a) })
                .ToList();
        }

        static void TestLonRegression064a()
        {
            if (!Have064a("Solera.EJE", "puntos_regresion2.txt", "r03_regresion.LON", "r04_regresion.LON")) { Skip064a(); return; }
            var axis = AxisEje.Read(Pr064a("Solera.EJE"));
            var pts = Points064a();
            // r03: PK 5-150, franja 2,5, sin extremos ni cota nula, número del punto
            var rep = new LonRegressionReport();
            var r03 = LonRegression.Build(axis, pts, new LonRegressionOptions { Start = 5, End = 150, Band = 2.5, Extremes = false, InterpolateZero = false, UseNumber = true }, rep);
            var w03 = LonFile.Read(Pr064a("r03_regresion.LON")).Points.Where(p => Math.Abs(p.Elevation) > 1e-9).ToList();
            SameLon064a(r03, w03, true, "r03 sin el vértice de cota 0 (D-7: con la opción desactivada se quita)");
            Check(rep.Used == 11 && rep.OutOfBand == 2 && rep.Repeated == 1 && rep.ZeroRemoved == 1, "informe: " + rep.Used + " usados, " + rep.OutOfBand + " fuera de franja, " + rep.Repeated + " repetidos, " + rep.ZeroRemoved + " cota 0 quitados");
            // r04: PK 20-85, extremos y cota nula, código del punto; el extremo final llega al PK 85 con los dos últimos vértices (D-7)
            var r04 = LonRegression.Build(axis, pts, new LonRegressionOptions { Start = 20, End = 85, Band = 2.5 }, new LonRegressionReport());
            var w04 = LonFile.Read(Pr064a("r04_regresion.LON")).Points.Take(8).ToList();
            w04.Add(P064a(85, 1231.40 + (1231.40 - 1231.61) / 8 * 5));
            SameLon064a(r04, w04, true, "r04 hasta el PK 80 y el extremo del PK 85 (D-7)");
            // PK adicionales 50 y 100 con cota nula: se interpolan después de resolverla (D-7; el programa de referencia da 691,03 y 547,18 en r02)
            var r02 = LonRegression.Build(axis, pts, new LonRegressionOptions { Start = 0, End = 150, Band = 2.5, Extra = new List<double> { 50, 100 } }, new LonRegressionReport());
            var p46 = r02.FirstOrDefault(p => Math.Abs(p.Pk - 46) < 0.001);
            var p50 = r02.FirstOrDefault(p => Math.Abs(p.Pk - 50) < 0.001);
            var p100 = r02.FirstOrDefault(p => Math.Abs(p.Pk - 100) < 0.001);
            Check(p46 != null && Math.Abs(p46.Elevation - 1230.805) < 0.0006 && p46.Comment == "CERO", "PK 46 interpolado: " + (p46 == null ? "falta" : Fmt064a(p46)));
            Check(p50 != null && Math.Abs(p50.Elevation - (1230.38 + 0.68 * 19 / 24)) < 0.0006 && p50.Comment == "Distancia Especificada", "PK 50: " + (p50 == null ? "falta" : Fmt064a(p50)));
            Check(p100 != null && Math.Abs(p100.Elevation - 1231.961) < 0.0006, "PK 100 como el programa de referencia (1231,961): " + (p100 == null ? "falta" : Fmt064a(p100)));
            Check(Math.Abs(r02[0].Pk) < 1e-9 && Math.Abs(r02[0].Elevation - 1229.400) < 0.0006 && r02[0].Comment == null, "extremo inicial como el programa de referencia (0; 1229,400)");
            var last = r02[r02.Count - 1];
            Check(Math.Abs(last.Pk - 150) < 1e-9 && Math.Abs(last.Elevation - (1232.01 + 46 * 0.16 / 13)) < 0.002, "extremo final en el PK 150 con los dos últimos vértices: " + Fmt064a(last));
            // Errores
            bool e1 = false, e2 = false, e3 = false;
            try { LonRegression.Build(axis, pts, new LonRegressionOptions { Band = 0 }, new LonRegressionReport()); } catch (ArgumentException ex) { e1 = ex.Message.Contains("franja"); }
            try { LonRegression.Build(axis, pts, new LonRegressionOptions { Start = 300, End = 350, Band = 2.5 }, new LonRegressionReport()); } catch (ArgumentException) { e2 = true; }
            try { LonRegression.Build(axis, pts, new LonRegressionOptions { Start = 50, End = 10 }, new LonRegressionReport()); } catch (ArgumentException) { e3 = true; }
            Check(e1 && e2 && e3, "franja nula, sin puntos y PK al revés: error");
        }

        static void TestLonFromDrawing064a()
        {
            // Terreno de n01 dibujado por el programa de referencia (paso0_064a.dxf, capa PERLONG-TERRENO): PK 0 en X 468387,3396, cota 100 en Y 4169300,4799, 10 de Y por metro
            var terrain = new List<XYZ> { new XYZ(468387.3395727274, 4169300.479914546, 0), new XYZ(468407.3395727274, 4169317.479914546, 0), new XYZ(468437.3395727274, 4169320.479914546, 0) };
            var f = new ProfileFrame { OriginX = 468387.3395727274, OriginY = 4169300.479914546, Datum = 100, Pk0 = 0, Exaggeration = 10 };
            SameLon064a(LonFromDrawing.FromFrame(terrain, f, 10, 40), new List<LonPoint> { P064a(20, 101.7) }, false, "perfil de REF, intervalo 10-40 (d01)");
            SameLon064a(LonFromDrawing.FromFrame(terrain, f, double.NaN, double.NaN), new List<LonPoint> { P064a(0, 100), P064a(20, 101.7), P064a(50, 102) }, false, "perfil de REF entero");
            // La polilínea suelta de paso0_064a.dxf con PK 100, cota 500, H 1000 y V 100 (d02)
            var poly = new List<XYZ> { new XYZ(468362.7800127275, 4169332.394209091, 0), new XYZ(468373.024107273, 4169338.041594546, 0), new XYZ(468383.0055327275, 4169333.707554546, 0) };
            var d02 = new List<LonPoint> { P064a(100, 500), P064a(110.244, 500.565), P064a(120.226, 500.131) };
            if (Have064a("d02_polilinea.LON")) d02 = LonFile.Read(Pr064a("d02_polilinea.LON")).Points;
            SameLon064a(LonFromDrawing.FromPolyline(poly, 100, 500, 1000, 100, 100, 120.226), d02, false, "polilínea suelta (d02)");
            var rev = poly.AsEnumerable().Reverse().ToList();
            var r = LonFromDrawing.FromPolyline(rev, 100, 500, 1000, 100, double.NaN, double.NaN);
            Check(r.Count == 3 && r[0].Pk <= r[1].Pk && r[1].Pk <= r[2].Pk, "ordenado por PK aunque la polilínea vaya al revés");
        }

        static void TestLonManual064a()
        {
            // Los pasos de n01_entrada.LON: 0, 50 y 20 en orden; el 20 repetido se rechaza; el 20 pasa a 101,7 D; se inserta el 80 y se borra
            var pts = new List<LonPoint>();
            LonManual.Insert(pts, 0, 100, "A");
            LonManual.Insert(pts, 50, 102, "B");
            int i20 = LonManual.Insert(pts, 20, 101.5, "C");
            Check(i20 == 1 && pts.Select(p => p.Pk).SequenceEqual(new double[] { 0, 20, 50 }), "insertado en su sitio");
            bool rep = false;
            try { LonManual.Insert(pts, 20, 101.7, "D"); } catch (ArgumentException ex) { rep = ex.Message.Contains("Vértice repetido"); }
            Check(rep && pts.Count == 3, "«Vértice repetido»");
            LonManual.Replace(pts, 1, 20, 101.7, "D");
            int i80 = LonManual.Insert(pts, 80, 103, "E");
            LonManual.Remove(pts, i80);
            var want = Have064a("n01_entrada.LON") ? LonFile.Read(Pr064a("n01_entrada.LON")).Points
                : new List<LonPoint> { P064a(0, 100, "A"), P064a(20, 101.7, "D"), P064a(50, 102, "B") };
            SameLon064a(pts, want, true, "n01");
            // Modificar cambiando la distancia reordena; a una distancia ocupada, error
            int k = LonManual.Replace(pts, 0, 60, 99, "Z");
            Check(k == 2 && pts[2].Pk == 60, "modificar reordena");
            rep = false;
            try { LonManual.Replace(pts, 0, 50, 1, null); } catch (ArgumentException) { rep = true; }
            Check(rep, "modificar a una distancia ocupada: error");
        }
    }
}
