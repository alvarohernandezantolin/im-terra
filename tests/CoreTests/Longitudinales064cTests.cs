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
        // Pruebas de la spec 064c (Longitudinales ▸ Líneas Eléctricas) con los oráculos de el programa de referencia de ITCP_PRUEBAS25\longitudinales_064c\ (§86):
        // Solera.CTN con 3 apoyos (PK 0, 20 m, amarre; PK 150, 18 m, suspensión; PK 300, 22 m, amarre) y K 2000, dibujado en paso0_064c.dxf
        // sobre el perfil simple de Solera.LON (x = 468962,697 + PK; y = 4169442,89 + (cota − 1232,50)·10).

        static readonly CultureInfo Inv064c = CultureInfo.InvariantCulture;
        static string Pr064c(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "longitudinales_064c", name); }
        static bool Have064c(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr064c(n))); }
        static void Skip064c() { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\longitudinales_064c)"); }

        // Origen x exacto del marco de el programa de referencia (el LINE del apoyo del PK 0 de paso0_064c.dxf)
        const double X0064c = 468962.6971566784, Y0064c = 4169442.89, Datum064c = 1232.5, Ex064c = 10;

        /// <summary>Entidades de un DXF ASCII: tipo, capa y los pares (código, valor) en orden.</summary>
        static List<Tuple<string, string, List<KeyValuePair<int, string>>>> DxfEntities064c(string path)
        {
            var lines = File.ReadAllLines(path);
            var res = new List<Tuple<string, string, List<KeyValuePair<int, string>>>>();
            bool inEnt = false; string type = null; var pairs = new List<KeyValuePair<int, string>>();
            Action flush = () => { if (type != null) res.Add(Tuple.Create(type, pairs.Where(p => p.Key == 8).Select(p => p.Value).FirstOrDefault() ?? "", pairs)); };
            for (int i = 0; i + 1 < lines.Length; i += 2)
            {
                int code = int.Parse(lines[i].Trim(), Inv064c); string v = lines[i + 1].Trim();
                if (code == 2 && v == "ENTITIES" && !inEnt) { inEnt = true; continue; }
                if (!inEnt) continue;
                if (code == 0)
                {
                    flush(); pairs = new List<KeyValuePair<int, string>>(); type = v;
                    if (v == "ENDSEC") { type = null; break; }
                    continue;
                }
                pairs.Add(new KeyValuePair<int, string>(code, v));
            }
            return res;
        }

        static double D064c(string s) { return double.Parse(s, Inv064c); }
        static double Pk064c(double x) { return x - X0064c; }
        static double Z064c(double y) { return Datum064c + (y - Y0064c) / Ex064c; }

        static void TestCtnFile064c()
        {
            if (!Have064c("Solera.CTN")) { Skip064c(); return; }
            var raw = File.ReadAllBytes(Pr064c("Solera.CTN"));
            var d = CatenaryFile.Read(raw);
            Check(d.Header == 1 && d.K == 2000 && d.MinClearance == 5 && d.Insulator == 0.5, "cabecera: " + d.Header + " " + d.K + " " + d.MinClearance + " " + d.Insulator);
            Check(d.Supports.Count == 3, d.Supports.Count + " apoyos");
            if (d.Supports.Count == 3)
            {
                var s = d.Supports;
                Check(s[0].Name == "1" && s[0].Pk == 0 && s[0].Height == 20 && s[0].Angle == 0 && !s[0].Suspension, "apoyo 1");
                Check(s[1].Name == "2" && s[1].Pk == 150 && s[1].Height == 18 && s[1].Suspension, "apoyo 2 (suspensión)");
                Check(s[2].Name == "3" && s[2].Pk == 300 && s[2].Height == 22 && !s[2].Suspension, "apoyo 3");
            }
            var back = d.ToBytes();
            Check(back.Length == raw.Length, "tamaño al escribir: " + back.Length);
            // Igual byte a byte salvo la basura que el programa de referencia deja detrás del 0 del nombre
            int diff = 0;
            for (int i = 0; i < Math.Min(back.Length, raw.Length); i++)
            {
                bool nameTail = i >= 32 && (i - 32) % 48 < 20 && Array.IndexOf(raw, (byte)0, 32 + (i - 32) / 48 * 48) < i;
                if (back[i] != raw[i] && !nameTail) diff++;
            }
            Check(diff == 0, diff + " bytes distintos fuera de los nombres");
            var again = CatenaryFile.Read(back);
            Check(again.Supports.Select(x => x.Name + "|" + x.Pk + "|" + x.Height + "|" + x.Suspension).SequenceEqual(d.Supports.Select(x => x.Name + "|" + x.Pk + "|" + x.Height + "|" + x.Suspension)), "ida y vuelta");
            bool threw = false;
            try { CatenaryFile.Read(raw.Take(100).ToArray()); } catch (InvalidDataException) { threw = true; }
            Check(threw, "un fichero truncado da error");
            threw = false;
            try { new CatenaryDoc { Supports = { new CatenarySupport { Name = new string('x', 20) } } }.ToBytes(); } catch (ArgumentException) { threw = true; }
            Check(threw, "un nombre de 20 caracteres da error");
        }

        static void TestCatenaryCurve064c()
        {
            if (!Have064c("Solera.CTN", "Solera.LON", "paso0_064c.dxf")) { Skip064c(); return; }
            var doc = CatenaryFile.Read(File.ReadAllBytes(Pr064c("Solera.CTN")));
            var terrain = LonFile.Read(Pr064c("Solera.LON")).Points;
            var line = Catenary.Build(doc, terrain, 0.5);
            Check(line.Warnings.Count == 0, "sin avisos: " + string.Join("; ", line.Warnings));
            var ents = DxfEntities064c(Pr064c("paso0_064c.dxf"));
            var posts = ents.Where(e => e.Item1 == "LINE" && e.Item2 == "CATENARIA_APOYO").ToList();
            Check(posts.Count == 3 && line.Supports.Count == 3, "3 apoyos: " + posts.Count + " " + line.Supports.Count);
            for (int i = 0; i < Math.Min(3, Math.Min(posts.Count, line.Supports.Count)); i++)
            {
                var p = posts[i].Item3; Func<int, double> G = c => D064c(p.First(q => q.Key == c).Value);
                var s = line.Supports[i];
                bool ok = Math.Abs(Pk064c(G(10)) - s.Pk) < 1e-3 && Math.Abs(Z064c(G(20)) - s.Ground) < 1e-4 && Math.Abs(Z064c(G(21)) - s.Head) < 1e-4;
                Check(ok, "apoyo " + s.Name + ": PK " + s.Pk + ", terreno " + s.Ground.ToString("0.0000", Inv064c) + " (" + Z064c(G(20)).ToString("0.0000", Inv064c) + "), cabeza " + s.Head.ToString("0.0000", Inv064c));
            }
            var pl = ents.First(e => e.Item1 == "LWPOLYLINE" && e.Item2 == "CATENARIA").Item3;
            var xs = pl.Where(q => q.Key == 10).Select(q => Pk064c(D064c(q.Value))).ToList();
            var ys = pl.Where(q => q.Key == 20).Select(q => Z064c(D064c(q.Value))).ToList();
            var want = new List<double[]>();
            for (int i = 0; i < xs.Count; i++)
                if (want.Count == 0 || Math.Abs(want[want.Count - 1][0] - xs[i]) > 1e-6) want.Add(new[] { xs[i], ys[i] });
            Check(want.Count == 601 && line.Points.Count == 601, "601 puntos distintos: el programa de referencia " + want.Count + ", IM-Terra " + line.Points.Count);
            double worst = 0;
            for (int i = 0; i < Math.Min(want.Count, line.Points.Count); i++)
                worst = Math.Max(worst, Math.Max(Math.Abs(want[i][0] - line.Points[i].Pk), Math.Abs(want[i][1] - line.Points[i].Z)));
            Check(worst < 1e-4, "la curva coincide con la de el programa de referencia (peor diferencia " + worst.ToString("0.000000", Inv064c) + ")");
        }

        static void TestCatenaryVerify064c()
        {
            if (!Have064c("Solera.CTN", "Solera.LON")) { Skip064c(); return; }
            var doc = CatenaryFile.Read(File.ReadAllBytes(Pr064c("Solera.CTN")));
            var terrain = LonFile.Read(Pr064c("Solera.LON")).Points;
            foreach (double k in new[] { 2000.0, 200.0 })
            {
                doc.K = k;
                Check(Catenary.Verify(Catenary.Build(doc, terrain, 0.5), terrain, doc.MinClearance).Count == 0, "K " + k + ": se cumple la distancia mínima");
            }
            doc.K = 50;
            var err = Catenary.Verify(Catenary.Build(doc, terrain, 0.5), terrain, doc.MinClearance);
            // La ventana «Catenaria. Errores de distancia» de el programa de referencia con K 50: Pk, Z Catenaria, Z Terreno, Diferencia
            double[][] want =
            {
                new[] { 8.000, 1238.276, 1234.113, -0.837 }, new[] { 8.500, 1237.382, 1234.117, -1.735 }, new[] { 9.000, 1236.498, 1234.121, -2.623 },
                new[] { 9.500, 1235.624, 1234.125, -3.502 }, new[] { 10.000, 1234.760, 1234.130, -4.370 }, new[] { 10.500, 1233.906, 1234.134, -5.228 },
                new[] { 11.000, 1233.062, 1234.138, -6.076 }, new[] { 11.500, 1232.227, 1234.142, -6.915 }
            };
            Check(err.Count > 8 && Math.Abs(err[0].Pk - 8) < 1e-9, "K 50: " + err.Count + " errores, el primero en el PK " + (err.Count > 0 ? err[0].Pk.ToString(Inv064c) : "—"));
            int bad = 0;
            foreach (var w in want)
            {
                var r = err.FirstOrDefault(e => Math.Abs(e.Pk - w[0]) < 1e-9);
                if (r == null || Math.Abs(r.ZCatenary - w[1]) > 1.5e-3 || Math.Abs(r.ZGround - w[2]) > 1.5e-3 || Math.Abs(r.Difference - w[3]) > 1.5e-3) bad++;
            }
            Check(bad == 0, "las 8 filas observadas en el programa de referencia (" + bad + " distintas)");
            var t = Catenary.ErrorTable(err);
            Check(t.Title == "Catenaria. Errores de distancia" && t.Columns.Select(c => c.Header).SequenceEqual(new[] { "Pk", "Z Catenaria", "Z Terreno", "Diferencia" }), "tabla de errores");
        }

        static void TestCatenaryListing064c()
        {
            if (!Have064c("Solera.CTN")) { Skip064c(); return; }
            var t = Catenary.ListingTables(CatenaryFile.Read(File.ReadAllBytes(Pr064c("Solera.CTN"))));
            Check(t.Count == 2, t.Count + " tablas");
            if (t.Count != 2) return;
            var par = t[0].Format(false); var sup = t[1].Format(false);
            Check(t[0].Title == "Catenaria. Listados de Vanos", "título: " + t[0].Title);
            Check(par.Length == 3 && par[0][0] == "K" && par[0][1] == "2000.000" && par[1][0] == "Distancia mínima al Terreno" && par[1][1] == "5.000"
                && par[2][0] == "Longitud Cadena Aisladores" && par[2][1] == "0.500", "parámetros: " + string.Join(" | ", par.Select(r => string.Join(" ", r))));
            Check(t[1].Columns.Select(c => c.Header).SequenceEqual(new[] { "Nombre", "P.K.", "Altura", "Ángulo (g)", "Tipo" }), "columnas de apoyos");
            Check(sup.Length == 3 && string.Join(" ", sup[1]) == "2 150.000 18.000 0.000 Suspensión" && string.Join(" ", sup[2]) == "3 300.000 22.000 0.000 Amarre",
                "apoyos: " + string.Join(" | ", sup.Select(r => string.Join(" ", r))));
        }

        static void TestCatenaryEdge064c()
        {
            var terrain = new List<LonPoint> { new LonPoint { Pk = 0, Elevation = 100 }, new LonPoint { Pk = 100, Elevation = 100 } };
            var d = new CatenaryDoc();
            d.Supports.Add(new CatenarySupport { Name = "1", Pk = 10, Height = 20 });
            var l = Catenary.Build(d, terrain, 0.5);
            Check(l.Points.Count == 0 && l.Warnings.Any(w => w.Contains("al menos dos apoyos")), "un apoyo: " + string.Join("; ", l.Warnings));
            d.Supports.Add(new CatenarySupport { Name = "2", Pk = 150, Height = 20 });
            l = Catenary.Build(d, terrain, 0.5);
            Check(l.Warnings.Any(w => w.Contains("«2»") && w.Contains("fuera")), "apoyo fuera del terreno: " + string.Join("; ", l.Warnings));
            d.Supports[1].Pk = 10;
            l = Catenary.Build(d, terrain, 0.5);
            Check(l.Warnings.Any(w => w.Contains("mismo PK")), "dos apoyos en el mismo PK: " + string.Join("; ", l.Warnings));
            // Terreno llano y apoyos iguales: la catenaria es simétrica y su punto más bajo está en el centro, con flecha K(cosh(L/2K) − 1)
            d.Supports[0].Pk = 0; d.Supports[1].Pk = 100; d.K = 500;
            l = Catenary.Build(d, terrain, 0.5);
            var low = l.Points.OrderBy(p => p.Z).First();
            Check(Math.Abs(low.Pk - 50) < 1e-9 && Math.Abs(120 - low.Z - 500 * (Math.Cosh(0.1) - 1)) < 1e-9, "flecha de un vano simétrico: " + low.Pk + " " + low.Z);
            // Apoyos desordenados: se ordenan por PK
            d.Supports.Reverse();
            l = Catenary.Build(d, terrain, 0.5);
            Check(l.Supports[0].Pk == 0 && l.Points[0].Pk == 0 && l.Points[l.Points.Count - 1].Pk == 100, "apoyos ordenados por PK");
        }
    }
}
