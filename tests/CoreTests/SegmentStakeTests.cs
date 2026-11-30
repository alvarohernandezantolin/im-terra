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
        sealed class refRow
        {
            public double Pk, Off, X, Y, Z, C6, C7;
            public string Code = "", Line = "";
        }

        static List<refRow> refRows(string file)
        {
            var res = new List<refRow>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file))
            {
                var f = l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 8) continue;
                res.Add(new refRow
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
            var oracle = refRows(K027b("lineas_todo.txt")).Select(r => r.Pk).Distinct().ToList();
            var pks = SegmentStations.Build(axis, new SegmentStationOptions { Interval = 10, Singular = true });
            Check(oracle.Count == 65 && pks.Count == 65, "65 P.K. (" + pks.Count + ")");
            double worst = 0;
            for (int i = 0; i < Math.Min(pks.Count, oracle.Count); i++) worst = Math.Max(worst, Math.Abs(pks[i].Pk - oracle[i]));
            Check(worst <= 0.0005, "los P.K. de el programa de referencia a ≤ 0,0005 (" + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            var psing = refRows(K027b("capas_mezcla.txt")).Count(r => r.Code == "PSing");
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
            var lines = refRows(K027b("lineas_todo.txt"));
            var t = new StakeTable { Kind = StakeTableKind.SegmentLines };
            foreach (var r in lines.Take(8)) t.Rows.Add(new StakeRow { Pk = r.Pk, Offset = r.Off, X = r.X, Y = r.Y, Z = r.Z, Code = r.Code });
            var text = StakeListing.Text(t).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 8; i++) Check(text[i] == lines[i].Line.TrimEnd(), "línea " + (i + 1) + " igual a la de el programa de referencia: «" + text[i] + "» / «" + lines[i].Line + "»");
            var d = refRows(K027b("cunetas_ambos.txt"));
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
            var all = refRows(K027b("transversales_REF.txt"));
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
    }
}
