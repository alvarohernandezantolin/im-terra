using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 041: Certificación Rápida. Oráculos de el programa de referencia en _pruebas\cert_041 (§56).
    static partial class Program
    {
        static string K041(string file) { return Pruebas25(Path.Combine("cert_041", file)); }

        /// <summary>Fila de «Cubicación Rápida - Listado de Superficies»: PK, cotas teórica y medida, porcentaje y ejecutada y falta de desmonte y de terraplén (NaN si no está).</summary>
        sealed class CertRow
        {
            public double Pk, ZTheo, ZMeas, Percent;
            public double CutDone = double.NaN, CutMissing = double.NaN, FillDone = double.NaN, FillMissing = double.NaN;
        }

        static List<CertRow> LoadCertRows(string file)
        {
            var rows = new List<CertRow>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.UTF8))
            {
                var m = System.Text.RegularExpressions.Regex.Matches(l, @"\S+");
                double pk;
                if (m.Count < 6 || !double.TryParse(m[0].Value, NumberStyles.Float, inv, out pk) || m[0].Value.IndexOf('.') < 0 || l.Length < 60) continue;
                var r = new CertRow { Pk = pk, ZTheo = double.Parse(m[1].Value, inv), ZMeas = double.Parse(m[2].Value, inv), Percent = double.Parse(m[3].Value, inv) };
                var x = m.Cast<System.Text.RegularExpressions.Match>().Skip(4).Select(q => double.Parse(q.Value, inv)).ToArray();
                if (x.Length == 4) { r.CutDone = x[0]; r.CutMissing = x[1]; r.FillDone = x[2]; r.FillMissing = x[3]; }
                else if (x.Length == 2) { bool fill = m[4].Index >= 60; if (fill) { r.FillDone = x[0]; r.FillMissing = x[1]; } else { r.CutDone = x[0]; r.CutMissing = x[1]; } }
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>Exploración (spec 041): el listado de la certificación frente a la obra ejecutada con el .TRA del estado estimado que guarda el programa de referencia.</summary>
        static void TestCertificationExploration()
        {
            if (Pruebas25Dir == null || !File.Exists(K041("cert_sup_C.txt")) || !File.Exists(K041("estadoC.TRA"))) { Console.WriteLine("       (omitida: faltan los oráculos de cert_041)"); return; }
            var terrain = TraFile.Read(O040("firme.TRA"));
            var project = TraFile.Read(O040("mod_tierra.TRA"));
            var state = TraFile.Read(K041("estadoC.TRA"));
            var rows = LoadCertRows(K041("cert_sup_C.txt"));
            Console.WriteLine("       filas de cert_sup_C: " + rows.Count);
            var fac = new AreaOptions(1.1, 0.9);
            double sumFill = 0, sumFillMine = 0, maxPct = 0, sumPct = 0; int n = 0;
            foreach (var r in rows)
            {
                if (!project.Profiles.Any(p => Math.Abs(p.Pk - r.Pk) < 1e-3) || !state.Profiles.Any(p => Math.Abs(p.Pk - r.Pk) < 1e-3)) { Console.WriteLine("CERT pk {0,8:0.000} sin perfil en el proyecto o el estado", r.Pk); continue; }
                var shifted = TraLine(project, r.Pk).Select(q => new[] { q[0], Math.Abs(q[1] - r.ZTheo) < 0.0015 ? r.ZMeas : q[1] }).ToList();
                var m = ExecutedMeasure.Measure(TraLine(terrain, r.Pk), TraLine(project, r.Pk), shifted, new AreaOptions(1.1, 1.0));
                var mt = ExecutedMeasure.Measure(TraLine(terrain, r.Pk), TraLine(project, r.Pk), shifted, fac);
                double cutDone = Math.Min(m.CutDone, mt.CutTotal), fillDone = Math.Min(m.FillDone, mt.FillTotal);
                double pctMine = mt.CutTotal + mt.FillTotal <= 0 ? 0 : (cutDone + fillDone) / (mt.CutTotal + mt.FillTotal) * 100;
                if (!double.IsNaN(r.FillDone) && r.Pk > 100) { sumFill += r.FillDone; sumFillMine += m.FillDone; maxPct = Math.Max(maxPct, Math.Abs(r.Percent - pctMine)); sumPct += Math.Abs(r.Percent - pctMine); n++; }
                Console.WriteLine("CERT pk {0,8:0.000} cut {1,7:0.000}+{2,7:0.000} (mío {3,7:0.000}+{4,7:0.000}) fill {5,7:0.000}+{6,7:0.000} (mío {7,7:0.000}+{8,7:0.000}) pct {9,6:0.00} ({10,6:0.00})",
                    r.Pk, r.CutDone, r.CutMissing, m.CutDone, m.CutMissing, r.FillDone, r.FillMissing, m.FillDone, m.FillMissing, r.Percent, pctMine);
            }
            Console.WriteLine("CERTSUM terraplén ejecutado el programa de referencia {0:0.0} mío {1:0.0} ({2:0.0} %); porcentaje: error medio {3:0.00} máx {4:0.00} puntos en {5} PK", sumFill, sumFillMine, (sumFillMine / sumFill - 1) * 100, sumPct / Math.Max(1, n), maxPct, n);
        }

        static PointRecord Pt(double x, double y, double z) { return new PointRecord { X = x, Y = y, Z = z }; }

        /// <summary>T1.1 (RF-1, RF-2): cotas medidas por PK desde puntos sobre el eje (oráculo C de el programa de referencia y casos construidos).</summary>
        static void TestMeasuredLevels()
        {
            if (Pruebas25Dir != null && File.Exists(K041("cert_sup_C.txt")) && File.Exists(K041("ptsC_eje_e50.PUN")))
            {
                var axis = AxisEje.Read(K041("firme.EJE"));
                var errors = new List<string>();
                var pts = PointFile.Read(K041("ptsC_eje_e50.PUN"), new PointFormat(), errors);
                Check(pts.Count == 42 && errors.Count == 0, "42 puntos del fichero C: " + pts.Count + ", errores " + errors.Count);
                var lv = MeasuredLevels.FromPoints(axis, pts, MeasuredLevels.DefaultMaxDistance);
                Check(lv.Used == 42 && lv.Samples.Count == 42 && lv.Warnings.Count == 0 && Math.Abs(lv.FirstPk - 98) < 0.01 && Math.Abs(lv.LastPk - 200.5) < 0.01, "42 muestras entre " + lv.FirstPk.ToString("0.000", CultureInfo.InvariantCulture) + " y " + lv.LastPk.ToString("0.000", CultureInfo.InvariantCulture));
                var rows = LoadCertRows(K041("cert_sup_C.txt"));
                double max = 0, maxEnd = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    double d = Math.Abs(lv.At(rows[i].Pk) - rows[i].ZMeas);
                    if (i == 0 || i == rows.Count - 1) maxEnd = Math.Max(maxEnd, d); else max = Math.Max(max, d);
                }
                Check(rows.Count == 24 && max < 0.002, "cota medida de las 22 filas intermedias del listado de el programa de referencia a 0,002: " + max.ToString("0.0000", CultureInfo.InvariantCulture));
                // reserva: el programa de referencia da en el primer y el último PK del intervalo una cota unos 5 mm distinta (como si los extremos estuvieran unos 6 cm más afuera)
                Check(maxEnd < 0.007, "cota medida de los dos PK extremos a 0,007: " + maxEnd.ToString("0.0000", CultureInfo.InvariantCulture));
            }
            // casos construidos: eje recto de 0 a 100 m
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, 0, false);
            var lin = MeasuredLevels.FromPoints(ax, new[] { Pt(0, 0, 10), Pt(50, 2, 20), Pt(100, -1, 30) }, 5);
            Check(lin.Samples.Count == 3 && Math.Abs(lin.At(25) - 15) < 1e-9 && Math.Abs(lin.At(75) - 25) < 1e-9 && Math.Abs(lin.At(50) - 20) < 1e-9 && Math.Abs(lin.At(0) - 10) < 1e-9 && Math.Abs(lin.At(100) - 30) < 1e-9, "interpolación lineal entre puntos con desplazamiento");
            Check(double.IsNaN(lin.At(-1)) && double.IsNaN(lin.At(100.5)), "fuera de los puntos no se extrapola");
            var avg = MeasuredLevels.FromPoints(ax, new[] { Pt(50, 0, 10), Pt(50.004, 1, 12), Pt(0, 0, 0), Pt(100, 0, 0) }, 5);
            Check(avg.Samples.Count == 3 && Math.Abs(avg.Samples[1][1] - 11) < 1e-9, "dos puntos al mismo PK se promedian");
            var mix = MeasuredLevels.FromPoints(ax, new[] { Pt(10, 0, 1), Pt(50, 9, 5), Pt(150, 0, 7), new PointRecord { X = 20, Y = 0 }, Pt(60, -4.9, 3) }, 5);
            Check(mix.Samples.Count == 2 && mix.TooFar == 1 && mix.OutsideAxis == 1 && mix.NoZ == 1 && mix.Warnings.Count == 3, "descartados: lejos " + mix.TooFar + ", fuera del tramo " + mix.OutsideAxis + ", sin cota " + mix.NoZ);
            Check(Math.Abs(MeasuredLevels.FromPoints(ax, new[] { Pt(10, 8, 1) }, 10).At(10) - 1) < 1e-9, "distancia máxima configurable");
            var one = MeasuredLevels.FromPoints(ax, new[] { Pt(30, 0, 4) }, 5);
            Check(Math.Abs(one.At(30) - 4) < 1e-9 && double.IsNaN(one.At(31)), "un solo punto solo vale en su PK");
            var none = MeasuredLevels.FromPoints(ax, new PointRecord[0], 5);
            Check(none.Samples.Count == 0 && double.IsNaN(none.At(5)) && double.IsNaN(none.FirstPk), "sin puntos no hay cotas");
            var unsorted = MeasuredLevels.FromPoints(ax, new[] { Pt(80, 0, 8), Pt(20, 0, 2), Pt(50, 0, 5) }, 5);
            Check(unsorted.Samples.Count == 3 && Math.Abs(unsorted.At(65) - 6.5) < 1e-9, "puntos desordenados");
            Check(ThrowsArgNull(() => MeasuredLevels.FromPoints(null, new PointRecord[0], 5)) && ThrowsArgNull(() => MeasuredLevels.FromPoints(ax, null, 5)) && ThrowsArg(() => MeasuredLevels.FromPoints(ax, new PointRecord[0], -1)), "errores de entrada");
        }
    }
}
