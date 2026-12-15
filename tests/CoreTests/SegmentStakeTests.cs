using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 027b: listados de replanteo por segmento.
    static partial class Program
    {
        static string K027b(string file) { return Pruebas25(Path.Combine("replanteo_027b", file)); }

        static PlanAxis Axis027b() { return AxisEje.Read(K027b("firme.EJE")); }

        /// <summary>Fila de un listado exportado por el programa de referencia: PK, desplazamiento, X, Y, Z, dos columnas más y el código (puede llevar espacios).</summary>
        sealed class RefRow
        {
            public double Pk, Off, X, Y, Z, C6, C7;
            public string Code = "", Line = "";
        }

        static List<RefRow> RefRows(string file)
        {
            var res = new List<RefRow>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file))
            {
                var f = l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 8) continue;
                res.Add(new RefRow
                {
                    Pk = double.Parse(f[0], inv), Off = double.Parse(f[1], inv), X = double.Parse(f[2], inv), Y = double.Parse(f[3], inv), Z = double.Parse(f[4], inv),
                    C6 = double.Parse(f[5], inv), C7 = double.Parse(f[6], inv), Code = string.Join(" ", f.Skip(7)), Line = l
                });
            }
            return res;
        }

        static bool ThrowsArgument(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }

        /// <summary>T1.1 (RF-1): P.K. del listado.</summary>
        static void TestSegmentStations()
        {
            var axis = Axis027b();
            var oracle = RefRows(K027b("lineas_todo.txt")).Select(r => r.Pk).Distinct().ToList();
            var pks = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 10, Singular = true });
            Check(oracle.Count == 65 && pks.Count == 65, "65 P.K. (" + pks.Count + ")");
            double worst = 0;
            for (int i = 0; i < Math.Min(pks.Count, oracle.Count); i++) worst = Math.Max(worst, Math.Abs(pks[i].Pk - oracle[i]));
            Check(worst <= 0.0005, "los P.K. de el programa de referencia a ≤ 0,0005 (" + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            var psing = RefRows(K027b("capas_mezcla.txt")).Count(r => r.Code == "PSing");
            // capas: tres distancias por P.K. singular (el final va dos veces, pero solo una marcada)
            Check(psing == 3 * pks.Count(p => p.Singular), "los singulares son los de «PSing» de Capas: " + pks.Count(p => p.Singular));
            var noSing = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 100, Singular = false });
            Check(noSing.Select(p => Math.Round(p.Pk, 3)).SequenceEqual(new[] { 0.0, 100, 200, 300, 400, 500, 507.067 }), "sin singulares: " + string.Join(" ", noSing.Select(p => p.Pk.ToString("0.###", CultureInfo.InvariantCulture))));
            var part = SegmentStations.Build(axis, new SegmentStationOptions { PkStart = 105, PkEnd = 130, Interval = 10, Singular = true });
            Check(part.Select(p => Math.Round(p.Pk, 3)).SequenceEqual(new[] { 105.0, 114.722, 115, 125, 130 }) && !part.Last().Singular, "rango: la rejilla empieza en el P.K. inicial");
            var warn = new List<string>();
            var extra = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 0, Singular = false, Extra = new List<double> { 33.5, 10, 10.0002, 900 } }, warn);
            Check(extra.Count == 4 && warn.Count == 1, "P.K. adicionales sin repetidos y con aviso del que queda fuera (" + extra.Count + ")");
            // intervalo distinto en curva: en las curvas la rejilla parte del inicio del tramo curvo
            var mixed = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 20, CurveInterval = 5, Singular = false });
            Func<double, bool> has = v => mixed.Any(p => Math.Abs(p.Pk - v) < 1e-6);
            Check(has(15) && has(25) && has(35) && !has(5), "en la curva que empieza en el P.K. 10 sale cada 5 m y en la primera recta no hay puntos intermedios (" + mixed.Count + " P.K.)");
            Check(mixed.Zip(mixed.Skip(1), (a, b) => b.Pk - a.Pk).All(d => d > 0.0005 && d <= 20.0005), "ordenados, sin repetidos y a no más de 20 m");
            Check(ThrowsArgument(() => SegmentStations.Build(axis, new SegmentStationOptions { Interval = -1 })), "intervalo negativo");
            Check(ThrowsArgument(() => SegmentStations.Build(axis, new SegmentStationOptions { Interval = 0, Singular = false })), "sin intervalo, singulares ni adicionales");
            Check(ThrowsArgument(() => SegmentStations.Build(axis, new SegmentStationOptions { PkStart = 600 })), "P.K. inicial fuera del eje");
        }

        /// <summary>T1.2 (RF-9, RF-10): formatos de texto, tabla, CSV y .PUN de los tipos nuevos.</summary>
        static void TestSegmentStakeFormats()
        {
            var lines = RefRows(K027b("lineas_todo.txt"));
            var t = new StakeTable { Kind = StakeTableKind.SegmentLines };
            foreach (var r in lines.Take(8)) t.Rows.Add(new StakeRow { Pk = r.Pk, Offset = r.Off, X = r.X, Y = r.Y, Z = r.Z, Code = r.Code });
            var text = StakeListing.Text(t).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 8; i++) Check(text[i] == lines[i].Line.TrimEnd(), "línea " + (i + 1) + " igual a la de el programa de referencia: «" + text[i] + "» / «" + lines[i].Line + "»");
            var d = RefRows(K027b("cunetas_ambos.txt"));
            var p = new StakeTable { Kind = StakeTableKind.SegmentPlatform };
            p.Rows.Add(new StakeRow { Pk = d[0].Pk, Offset = d[0].Off, X = d[0].X, Y = d[0].Y, Z = d[0].Z, Slope = 0, GroundZ = d[0].C7, Code = d[0].Code });
            Check(StakeListing.Text(p).TrimEnd() == d[0].Line.TrimEnd(), "plataforma: «" + StakeListing.Text(p).TrimEnd() + "» / «" + d[0].Line + "»");
            var heads = StakeListing.Headers(p);
            Check(heads.SequenceEqual(new[] { "P.K.", "RET", "Coord. X", "Coord. Y", "Z.Rasante", "Z.Terreno", "Cota Roja", "Pendiente", "Código" }), "columnas de plataforma: " + string.Join("|", heads));
            Check(StakeListing.Csv(p).Split('\n')[1].Contains("367") && StakeListing.Table(p).Columns.Count == 9, "tabla y CSV de plataforma");
            Check(StakeListing.Headers(t).Count == 6, "líneas sin bases: sin columnas de azimut");
            var frame = StakeFrame.Create(new StakeBase { Name = "E1", X = 335000, Y = 4084500 }, null, StakeMethod.Polar);
            foreach (var row in t.Rows) row.Reading = frame.Read(row.X, row.Y);
            t.Frame = frame;
            Check(StakeListing.Headers(t).Count == 8 && StakeListing.Table(t).Columns.Count == 8, "con bases: azimut y distancia");
            Check(StakeListing.Pun(t).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries)[3].EndsWith("Carril 1"), ".PUN con el código de la línea");
        }

        /// <summary>T2.1 (RF-8): replanteo de transversales frente a el programa de referencia.</summary>
        static void TestTraStakeout()
        {
            var axis = Axis027b(); var tra = TraFile.Read(K027b("firme.TRA"));
            var all = RefRows(K027b("transversales_REF.txt"));
            // el programa de referencia repite los perfiles de los P.K. singulares que no caen en la rejilla del .TRA (D-4): se compara con las filas distintas, en orden
            var oracle = all.GroupBy(r => r.Line).Select(g => g.First()).ToList();
            var t = TraStakeout.Build(axis, tra, new TraStakeoutOptions { Codes = new List<string> { "REF" } });
            Check(all.Count == 1505 && oracle.Count == 1339 && t.Rows.Count == 1339, "1 339 filas distintas de las 1 505 de el programa de referencia (" + t.Rows.Count + ")");
            double wPos = 0, wOff = 0, wZ = 0;
            for (int i = 0; i < Math.Min(oracle.Count, t.Rows.Count); i++)
            {
                var a = oracle[i]; var b = t.Rows[i];
                wOff = Math.Max(wOff, Math.Max(Math.Abs(a.Pk - b.Pk), Math.Abs(a.Off - b.Offset)));
                wPos = Math.Max(wPos, Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)));
                wZ = Math.Max(wZ, Math.Abs(a.Z - b.Z));
            }
            Console.WriteLine("       transversales frente a el programa de referencia: PK y desp. {0:0.0000}, X e Y {1:0.0000}, Z {2:0.0000}", wOff, wPos, wZ);
            Check(wOff <= 0.001 && wPos <= 0.0011 && wZ <= 0.001, "coinciden con el programa de referencia a ≤ 0,001");
            Check(TraStakeout.Codes(tra).SequenceEqual(new[] { "REF" }), "códigos del fichero");
            var left = TraStakeout.Build(axis, tra, new TraStakeoutOptions { Side = StakeSide.Left, PkStart = 100, PkEnd = 110 });
            Check(left.Rows.Count > 0 && left.Rows.All(r => r.Offset <= 1e-9 && r.Pk >= 100 && r.Pk <= 110), "lado izquierdo y rango");
            var none = TraStakeout.Build(axis, tra, new TraStakeoutOptions { Codes = new List<string> { "NOEXISTE" } });
            Check(none.Rows.Count == 0 && none.Warnings.Count == 1, "sin el código pedido: aviso");
            Check(ThrowsArgument(() => TraStakeout.Build(axis, new TraDocument(), null)), "fichero sin perfiles");
        }

        /// <summary>Perfiles de el programa de referencia (volcado de la 038) con la cota real: el volcado está en coordenadas del dibujo y se ancla con la rasante de firme.RAS en el eje.</summary>
        static List<ProjectProfile> Profiles027b()
        {
            var grade = GradeRas.FromDocument(RasFile.Read(K027b("firme.RAS")));
            var res = new List<ProjectProfile>();
            foreach (var d in LoadAreasDump(A038("perfiles_dump.txt")))
            {
                var p = ProfileOf(d);
                double datum = GradeQuery.ElevationAt(grade, d.Pk) - p.Vertices.First(v => Math.Abs(v.X) < 1e-6).ZTop;
                foreach (var v in p.Vertices) { v.ZTop += datum; v.ZBottom += datum; }
                foreach (var t in p.Terrain) t.Elevation += datum;
                res.Add(p);
            }
            return res;
        }

        /// <summary>Compara un listado propio con uno de el programa de referencia en los P.K. que están en los dos: mismas filas, en orden, con desplazamiento, X, Y y Z a ≤ 0,003.</summary>
        static void CompareListing(StakeTable mine, string file, int expected, Func<StakeRow, RefRow, bool> sameLine, string what, bool ground)
        {
            var pks = new HashSet<double>(mine.Rows.Select(r => Math.Round(r.Pk, 3)));
            var oracle = RefRows(K027b(file)).GroupBy(r => r.Line).Select(g => g.First()).Where(r => pks.Contains(Math.Round(r.Pk, 3))).ToList();
            var all = new HashSet<double>(RefRows(K027b(file)).Select(r => Math.Round(r.Pk, 3)));
            var rows = mine.Rows.Where(r => all.Contains(Math.Round(r.Pk, 3))).ToList();
            double wOff = 0, wXy = 0, wZ = 0, wG = 0; int bad = 0; string first = "";
            var used = new bool[rows.Count];
            foreach (var o in oracle)
            {
                int best = -1;
                for (int i = 0; i < rows.Count && best < 0; i++)
                    if (!used[i] && Math.Abs(rows[i].Pk - o.Pk) <= 0.0006 && Math.Abs(rows[i].Offset - o.Off) <= 0.003 && sameLine(rows[i], o)) best = i;
                if (best < 0) { if (bad++ == 0) first = o.Line; continue; }
                used[best] = true;
                var m = rows[best];
                wOff = Math.Max(wOff, Math.Abs(m.Offset - o.Off));
                wXy = Math.Max(wXy, Math.Max(Math.Abs(m.X - o.X), Math.Abs(m.Y - o.Y)));
                wZ = Math.Max(wZ, Math.Abs(m.Z - o.Z));
                if (ground) wG = Math.Max(wG, Math.Abs(m.GroundZ - o.C7));
            }
            var left = rows.Where((r, i) => !used[i]).Take(4).Select(r => r.Pk.ToString("0.###", CultureInfo.InvariantCulture) + " " + r.Offset.ToString("0.###", CultureInfo.InvariantCulture) + " " + r.Code).ToList();
            int extra = used.Count(u => !u);
            Console.WriteLine("       {0}: {1} filas de el programa de referencia en P.K. comunes, {2} sin pareja, {3} de más; desp. {4:0.0000}, X e Y {5:0.0000}, Z {6:0.0000}{7}", what, oracle.Count, bad, extra, wOff, wXy, wZ,
                ground ? ", terreno " + wG.ToString("0.0000", CultureInfo.InvariantCulture) : "");
            Check(oracle.Count == expected, what + ": filas de el programa de referencia " + oracle.Count + " (esperadas " + expected + ")");
            Check(bad == 0 && extra == 0, what + ": mismas líneas (sin pareja " + bad + " «" + first + "»; de más " + extra + ": " + string.Join(" | ", left) + ")");
            Check(wXy <= 0.003 && wZ <= 0.003 && wG <= 0.005, what + ": X, Y y Z a ≤ 0,003 y terreno a ≤ 0,005");
        }

        /// <summary>T3.1 (RF-2, RF-6): nombres de las líneas.</summary>
        static void TestSectionLines()
        {
            var p0 = Profiles027b().First();
            var lines = SectionLines.Of(p0);
            Check(lines.Select(l => l.Code).SequenceEqual(new[] { "CPT", "Cun", "Cun fondo", "PF", "Carril 1", "Eje", "Carril 1", "PF", "CPT" }), "PK 0: " + string.Join(", ", lines.Select(l => l.Code)));
            Check(lines.Select(l => l.Side).SequenceEqual(new[] { -1, -1, -1, -1, -1, 0, 1, 1, 1 }) && lines[4].Name == "Carril 1.I" && lines[5].Name == "Eje", "lados y nombres");
            // sección sintética: dos carriles y arcén a un lado, berma y muro al otro, sin cuneta y con un talud en dos tramos (banqueta)
            Func<double, double, ProfileVertex> V = (x, z) => new ProfileVertex(x, z, z);
            var s = new ProjectProfile { Pk = 10 };
            foreach (var v in new[] { V(-20, 106), V(-16, 104), V(-12, 102), V(-8.5, 100), V(-7, 100), V(-3.5, 100), V(0, 100), V(3.5, 100), V(4.5, 99.9), V(4.5, 97), V(7, 96) }) s.Vertices.Add(v);
            s.Kinds.AddRange(new[] { StretchKind.CutSlope, StretchKind.CutSlope, StretchKind.CutSlope, StretchKind.Shoulder, StretchKind.Lane, StretchKind.Lane, StretchKind.Lane, StretchKind.Verge, StretchKind.Wall, StretchKind.FillSlope });
            foreach (var t in new[] { new[] { -25.0, 106 }, new[] { -20.0, 106 }, new[] { -19.0, 106 }, new[] { 6.0, 90 }, new[] { 25.0, 90 } }) s.Terrain.Add(new TraPoint { Offset = t[0], Elevation = t[1] });
            var warn = new List<string>();
            var got = SectionLines.Of(s, warn);
            Check(got.Select(l => l.Name).SequenceEqual(new[] { "CPT.I", "Arcén 1.I", "Carril 2.I", "Carril 1.I", "Eje", "Carril 1.D", "Berma 1.D" }), "banqueta, arcén, dos carriles, berma y muro: " + string.Join(", ", got.Select(l => l.Name)));
            Check(warn.Count == 1 && warn[0].Contains("derecho") && warn[0].Contains("no llega"), "el talud que no llega al terreno avisa");
            Check(Math.Abs(got[0].Slope - (-50)) < 1e-6, "pendiente del talud: sube hacia fuera = negativa (" + got[0].Slope + ")");
            s.Terrain.Clear();
            Check(SectionLines.Of(s).All(l => l.Kind != SectionLineKind.SlopeToe), "sin terreno no hay cabeza ni pie de talud");
            var noAxis = new ProjectProfile { Pk = 0 };
            noAxis.Vertices.Add(V(1, 0)); noAxis.Vertices.Add(V(2, 0)); noAxis.Kinds.Add(StretchKind.Lane);
            Check(ThrowsArgument(() => SectionLines.Of(noAxis)), "sin vértice en el eje");
        }

        /// <summary>T3.2 (RF-3, RF-5, RF-6): Líneas, Cunetas y Taludes frente a el programa de referencia.</summary>
        static void TestSegmentListings()
        {
            var axis = Axis027b(); var prof = Profiles027b();
            var lines = SegmentListing.Lines(axis, prof, new SegmentLineSelection());
            CompareListing(lines, "lineas_todo.txt", 474, (m, o) => m.Code == o.Code, "Líneas", false);
            CompareListing(SegmentListing.Ditches(axis, prof, StakeSide.Both), "cunetas_ambos.txt", 126, (m, o) => m.Code == o.Code, "Cunetas", true);
            CompareListing(SegmentListing.Slopes(axis, prof, StakeSide.Both), "taludes_ambos.txt", 91, (m, o) => m.Code == o.Code, "Taludes", true);
            var onlyPf = SegmentListing.Lines(axis, prof.Take(3).ToList(), new SegmentLineSelection { Axis = false, Lanes = false, Shoulders = false, Verges = false, Ditches = false, Slopes = false, Side = StakeSide.Right });
            Check(onlyPf.Rows.Count == 3 && onlyPf.Rows.All(r => r.Code == "PF" && r.Offset > 0), "solo el pie de firme de la derecha");
            var depth = SegmentListing.Lines(axis, prof.Take(1).ToList(), new SegmentLineSelection(), p => 0.25);
            var plain = SegmentListing.Lines(axis, prof.Take(1).ToList(), new SegmentLineSelection());
            Check(plain.Rows.Zip(depth.Rows, (a, b) => new { a, b }).All(x => Math.Abs((x.a.Z - x.b.Z) - (x.a.Code == "Eje" || x.a.Code == "Carril 1" ? 0.25 : 0)) < 1e-9), "el espesor baja solo la plataforma");
            Check(ThrowsArgument(() => SegmentListing.Lines(axis, new List<ProjectProfile>(), null)), "sin perfiles");
        }

        /// <summary>T3.3 (RF-4, RF-5): Plataformas y tabla de cotas.</summary>
        static void TestSegmentPlatformAndElevations()
        {
            var axis = Axis027b(); var prof = Profiles027b();
            var at = prof.Where(p => new[] { 100.0, 110, 120 }.Any(k => Math.Abs(p.Pk - k) < 1e-6)).ToList();
            var t = SegmentListing.Platform(axis, at, StakeSide.Both);
            var oracle = RefRows(Pruebas25(Path.Combine("replanteo_027", "platafor_list.txt")));
            Check(oracle.Count == 15 && t.Rows.Count == 15, "15 filas de plataforma (" + t.Rows.Count + ")");
            double wXy = 0, wZ = 0, wG = 0, wS = 0;
            for (int i = 0; i < 15 && i < t.Rows.Count; i++)
            {
                var o = oracle[i]; var m = t.Rows[i];
                Check(m.Code == o.Code && Math.Abs(m.Offset - o.Off) <= 0.001 && Math.Abs(m.Pk - o.Pk) < 1e-6, "fila " + i + ": " + m.Code + " " + m.Offset);
                wXy = Math.Max(wXy, Math.Max(Math.Abs(m.X - o.X), Math.Abs(m.Y - o.Y))); wZ = Math.Max(wZ, Math.Abs(m.Z - o.Z)); wG = Math.Max(wG, Math.Abs(m.GroundZ - o.C7));
                if (m.Code != "0") wS = Math.Max(wS, Math.Abs(m.Slope - o.C6));
                else Check(m.Slope == 0, "en el eje la pendiente es 0 (el programa de referencia escribe 100000000)");
            }
            Console.WriteLine("       Plataformas frente a el programa de referencia: X e Y {0:0.0000}, rasante {1:0.0000}, terreno {2:0.0000}, pendiente {3:0.0000} %", wXy, wZ, wG, wS);
            Check(wXy <= 0.003 && wZ <= 0.003 && wG <= 0.005 && wS <= 0.2, "plataforma como el programa de referencia");
            var cot = SegmentListing.Elevations(prof.Where(p => p.Pk >= 99.9 && p.Pk <= 120.1).ToList(), new SegmentLineSelection());
            var heads = cot.Columns.Select(c => c.Header).ToList();
            Check(heads.SequenceEqual(new[] { "P.K.", "CPT.I", "Cun.I", "Cun fondo.I", "PF.I", "Carril 1.I", "Eje", "Carril 1.D", "PF.D", "CPT.D" }), "columnas de cotas: " + string.Join(", ", heads));
            var text = cot.Format(false);
            var rows = text.ToList();
            Check(rows.Count == 6 && rows[0][heads.IndexOf("Eje")].Replace(',', '.') == "369.518", "6 P.K. y la cota 369,518 en el eje del PK 100 (" + rows.Count + ", " + rows[0][heads.IndexOf("Eje")] + ")");
            Check(rows[1][heads.IndexOf("CPT.I")] == "" && rows[0][heads.IndexOf("CPT.I")] != "", "el PK 105 no tiene talud izquierdo (como el programa de referencia) y el 100 sí");
        }

        /// <summary>T4.1 (RF-7): Capas frente a el programa de referencia y reglas propias de las capas inferiores.</summary>
        static void TestLayerListing()
        {
            var axis = Axis027b(); var prof = Profiles027b();
            var stations = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 10, Singular = true });
            var at = stations.Select(s => prof.FirstOrDefault(p => Math.Abs(p.Pk - s.Pk) <= 0.0006)).Where(p => p != null).ToList();
            var t = LayerListing.Build(axis, null, at, stations, new List<double> { 5, -5, 0 });
            var all = RefRows3(K027b("capas_mezcla.txt"));
            var common = new HashSet<double>(at.Select(p => Math.Round(p.Pk, 3)));
            var oracle = all.GroupBy(r => r.Pk.ToString("0.000", CultureInfo.InvariantCulture) + " " + r.Off).Select(g => g.First()).Where(r => common.Contains(Math.Round(r.Pk, 3))).ToList();
            Check(at.Count == 64 && oracle.Count == 192 && t.Rows.Count == 192, "64 P.K. y 192 filas (" + at.Count + ", " + oracle.Count + ", " + t.Rows.Count + ")");
            double wXy = 0, wZ = 0; int codes = 0;
            for (int i = 0; i < Math.Min(192, t.Rows.Count); i++)
            {
                var o = oracle[i]; var m = t.Rows[i];
                Check(Math.Abs(m.Pk - o.Pk) <= 0.0006 && Math.Abs(m.Offset - o.Off) < 1e-9, "fila " + i);
                wXy = Math.Max(wXy, Math.Max(Math.Abs(m.X - o.X), Math.Abs(m.Y - o.Y))); wZ = Math.Max(wZ, Math.Abs(m.Z - o.Z));
                if ((m.Code == "PSing") != (o.Code == "PSing")) codes++;
            }
            Console.WriteLine("       Capas frente a el programa de referencia: X e Y {0:0.0000}, Z {1:0.0000}, marcas PSing distintas {2}", wXy, wZ, codes);
            Check(wXy <= 0.003 && wZ <= 0.003 && codes == 0, "capas como el programa de referencia a ≤ 0,003 y los mismos «PSing»");
            // fuera de la plataforma y capas inferiores (regla propia)
            var s = LayeredSection();
            var pr = ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60));
            var one = new List<ProjectProfile> { pr };
            Check(LayerListing.Names(s).SequenceEqual(new[] { "Rasante", "Rodadura", "Base", "Subrasante" }), "capas de la sección: " + string.Join(", ", LayerListing.Names(s)));
            var straight = AxisBuilder.FromVertices(new[] { 0.0, 1000 }, new[] { 0.0, 0 }, null, 0, false);
            double top = LayerListing.Build(straight, s, one, null, new List<double> { 1.75 }, "Rodadura").Rows[0].Z;
            double basec = LayerListing.Build(straight, s, one, null, new List<double> { 1.75 }, "Base").Rows[0].Z;
            double sub = LayerListing.Build(straight, s, one, null, new List<double> { 1.75 }, "Subrasante").Rows[0].Z;
            double grade = LayerListing.Build(straight, s, one, null, new List<double> { 1.75 }).Rows[0].Z;
            Check(Math.Abs(top - grade) < 1e-9 && Math.Abs(grade - basec - 0.05) < 1e-9 && Math.Abs(grade - sub - (0.4 + 0.04 * 1.75)) < 1e-9, "cara superior: primera capa = rasante, la base 0,05 más abajo y la subrasante 0,47 (0,4 del firme más su pendiente del 4 %) (" + grade + " " + basec + " " + sub + ")");
            Check(Math.Abs(grade - LayerListing.Build(straight, s, one, null, new List<double> { 1.75 }, "Base", 0.1).Rows[0].Z - 0.15) < 1e-9, "el espesor se suma a la profundidad de la capa");
            var outside = LayerListing.Build(straight, s, one, null, new List<double> { -30, 0, 30 });
            Check(double.IsNaN(outside.Rows[0].Z) && !double.IsNaN(outside.Rows[1].Z) && double.IsNaN(outside.Rows[2].Z) && outside.Warnings.Any(w => w.Contains("fuera de la plataforma")), "fuera de la plataforma sin cota y con aviso");
            var missing = LayerListing.Build(straight, s, one, null, new List<double> { 1.75 }, "NoHay");
            Check(double.IsNaN(missing.Rows[0].Z) && missing.Warnings.Count == 1, "capa que no existe: aviso");
            Check(ThrowsArgument(() => LayerListing.Build(straight, s, one, null, new List<double>())), "sin distancias");
        }

        static TypicalSection LayeredSection()
        {
            var s = AreasBaseSection();
            foreach (var v in s.Left.Concat(s.Right)) { v.Layers.Add(new PavementLayer("Rodadura", "MB", 0.05)); v.Layers.Add(new PavementLayer("Base", "ZA", 0.25)); }
            s.DitchRight.Add(new DitchPoint(0.8, -0.5)); s.DitchRight.Add(new DitchPoint(1.8, 0.1));
            s.DitchLeft.Add(new DitchPoint(0.8, -0.5)); s.DitchLeft.Add(new DitchPoint(1.8, 0.1));
            return s;
        }

        /// <summary>Filas de un texto de Capas de el programa de referencia: sin código en los P.K. que no son singulares (las columnas 6 y 7 son el defecto del azimut al origen).</summary>
        static List<RefRow> RefRows3(string file)
        {
            var res = new List<RefRow>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file))
            {
                var f = l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 7) continue;
                res.Add(new RefRow { Pk = double.Parse(f[0], inv), Off = double.Parse(f[1], inv), X = double.Parse(f[2], inv), Y = double.Parse(f[3], inv), Z = double.Parse(f[4], inv), Code = string.Join(" ", f.Skip(7)), Line = l });
            }
            return res;
        }

        /// <summary>T4.2 (RF-9, RNF-2, RNF-3): desde un segmento propio las cotas son las del perfil de la 038; bases y rendimiento.</summary>
        static void TestSegmentStakeFromSegment()
        {
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 20000 }, new[] { 0.0, 0 }, null, 0, false);
            var g = new GradeLine { Name = "g" }; g.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 }); g.Vertices.Add(new GradeVertex { Pk = 20000, Elevation = 300 });
            var tra = new TraDocument();
            foreach (double pk in new[] { 0.0, 20000 }) { var tp = new TraProfile { Pk = pk }; tp.Points.Add(new TraPoint { Offset = -60, Elevation = 102 + pk / 100 }); tp.Points.Add(new TraPoint { Offset = 60, Elevation = 102 + pk / 100 }); tra.Profiles.Add(tp); }
            var data = new SegmentData { Axis = axis, Grade = g, Section = LayeredSection(), Tra = tra };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var stations = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 10, Singular = true });
            var info = AreasSegment.At(data, stations.Select(s => s.Pk).ToList(), true);
            var lines = SegmentListing.Lines(axis, info.Profiles, new SegmentLineSelection());
            var ditches = SegmentListing.Ditches(axis, info.Profiles, StakeSide.Both);
            var slopes = SegmentListing.Slopes(axis, info.Profiles, StakeSide.Both);
            var platform = SegmentListing.Platform(axis, info.Profiles, StakeSide.Both);
            var cot = SegmentListing.Elevations(info.Profiles, new SegmentLineSelection());
            var layers = LayerListing.Build(axis, data.Section, info.Profiles, stations, new List<double> { -3, 0, 3 }, "Base");
            StakeListing.Text(lines);
            sw.Stop();
            Console.WriteLine("       20 km cada 10 m: {0} P.K., {1} filas de líneas y {2} de capas en {3} ms", stations.Count, lines.Rows.Count, layers.Rows.Count, sw.ElapsedMilliseconds);
            Check(stations.Count == 2001 && sw.Elapsed.TotalSeconds <= 10, "RNF-2: ≤ 10 s");
            // en cada P.K. las cotas son las del perfil de las mediciones de la 038
            AreasProfiles same = AreasSegment.Build(data, new AreasSegmentOptions { Interval = 10, Singular = false, PkEnd = 200 }, true);
            double worst = 0; int n = 0;
            foreach (var p in same.Profiles)
                foreach (var row in lines.Rows.Where(r => Math.Abs(r.Pk - p.Pk) < 1e-6))
                {
                    var v = p.Vertices.First(x => Math.Abs(x.X - row.Offset) < 1e-9);
                    worst = Math.Max(worst, Math.Abs(v.ZTop - row.Z)); n++;
                }
            Check(n > 100 && worst < 1e-9, "RNF-3: mismas cotas que el perfil de la 038 (" + n + " puntos)");
            int per = lines.Rows.Count(r => r.Pk == 0);
            Check(per == 9 && ditches.Rows.Count(r => r.Pk == 0) == 4 && slopes.Rows.Count(r => r.Pk == 0) == 2 && platform.Rows.Count(r => r.Pk == 0) == 5, "en cada P.K.: 9 líneas (dos CPT, dos cunetas, dos PF, dos carriles y el eje), 4 de cuneta, 2 de talud y 5 de plataforma: " + per + ", " + ditches.Rows.Count(r => r.Pk == 0) + ", " + slopes.Rows.Count(r => r.Pk == 0) + ", " + platform.Rows.Count(r => r.Pk == 0));
            Check(slopes.Rows.All(r => Math.Abs(r.Z - r.GroundZ) <= 0.01), "los taludes llegan al terreno");
            Check(cot.Columns.Count > 8 && layers.Rows.Count == 3 * 2001, "tabla de cotas y capas");
            // con bases (polar y bisección)
            var e1 = new StakeBase { Name = "E1", X = -10, Y = 20 }; var e2 = new StakeBase { Name = "E2", X = 500, Y = -40 };
            var frame = StakeFrame.Create(e1, e2, StakeMethod.Bisection);
            var withBases = SegmentListing.Lines(axis, info.Profiles.Take(2).ToList(), new SegmentLineSelection(), null, frame);
            var rr = withBases.Rows[0];
            var expect = frame.Read(rr.X, rr.Y);
            Check(rr.Reading != null && Math.Abs(rr.Reading.Az1 - expect.Az1) < 1e-9 && Math.Abs(rr.Reading.Dist2 - expect.Dist2) < 1e-9, "azimut y distancia desde las dos bases");
            Check(StakeListing.Headers(withBases).Count == 10, "columnas con bisección");
        }
    }
}
