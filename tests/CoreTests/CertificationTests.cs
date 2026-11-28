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

        /// <summary>Perfil de proyecto de un PK con el terreno de firme.TRA y el proyecto de mod_tierra.TRA (sin tramos: la plataforma se reconoce por su cota).</summary>
        static ProjectProfile ProfileFromTra(TraDocument terrain, TraDocument project, double pk)
        {
            var p = new ProjectProfile { Pk = pk };
            foreach (var q in TraLine(project, pk)) p.Vertices.Add(new ProfileVertex(q[0], q[1], q[1]));
            foreach (var q in TraLine(terrain, pk)) p.Terrain.Add(new TraPoint { Offset = q[0], Elevation = q[1] });
            return p;
        }

        /// <summary>T1.2 (RF-3, RF-4): certificación rápida frente al listado de el programa de referencia (oráculo C) y casos analíticos.</summary>
        static void TestCertificationWork()
        {
            if (Pruebas25Dir != null && File.Exists(K041("cert_sup_C.txt")) && File.Exists(K041("ptsC_eje_e50.PUN")) && File.Exists(O040("mod_tierra.TRA")))
            {
                var terrain = TraFile.Read(O040("firme.TRA"));
                var project = TraFile.Read(O040("mod_tierra.TRA"));
                var axis = AxisEje.Read(K041("firme.EJE"));
                var levels = MeasuredLevels.FromPoints(axis, PointFile.Read(K041("ptsC_eje_e50.PUN"), new PointFormat(), new List<string>()), 5);
                var rows = LoadCertRows(K041("cert_sup_C.txt"));
                var pks = rows.Select(r => r.Pk).ToList();
                var profiles = pks.Select(pk => ProfileFromTra(terrain, project, pk)).ToList();
                var res = CertificationWork.Build(pks, profiles, levels, new CertificationOptions { Area = new AreaOptions(1.1, 0.9) });
                Check(res.Rows.Count == 24 && res.Warnings.Count == 0, "24 filas sin avisos: " + res.Rows.Count);
                double maxZ = 0, maxTot = 0, maxCut = 0, maxPct = 0, maxFill = 0, sumO = 0, sumM = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    var o = rows[i]; var m = res.Rows[i];
                    maxZ = Math.Max(maxZ, Math.Abs(m.ZTheo - o.ZTheo));
                    maxPct = Math.Max(maxPct, Math.Abs(m.Percent - o.Percent));
                    if (i == 0) continue; // el primer PK del intervalo difiere en el programa de referencia (reserva)
                    double oc = (double.IsNaN(o.CutDone) ? 0 : o.CutDone + o.CutMissing), of = (double.IsNaN(o.FillDone) ? 0 : o.FillDone + o.FillMissing);
                    maxTot = Math.Max(maxTot, Math.Max(Math.Abs(m.Areas.CutTotal - oc), Math.Abs(m.Areas.FillTotal - of)));
                    if (!double.IsNaN(o.CutDone)) maxCut = Math.Max(maxCut, Math.Abs(m.Areas.CutDone - o.CutDone));
                    if (!double.IsNaN(o.FillDone)) { maxFill = Math.Max(maxFill, Math.Abs(m.Areas.FillDone / o.FillDone - 1)); sumO += o.FillDone; sumM += m.Areas.FillDone; }
                }
                Console.WriteLine("       certificación: cota teórica {0:0.0000}; total {1:0.000}; desmonte ejecutado {2:0.000}; terraplén ejecutado {3:0.0} % por PK y {4:0.00} % en la suma; porcentaje {5:0.00} puntos", maxZ, maxTot, maxCut, maxFill * 100, (sumM / sumO - 1) * 100, maxPct);
                Check(maxZ < 0.002, "cota teórica a 0,002: " + maxZ.ToString("0.0000", CultureInfo.InvariantCulture));
                Check(maxTot < 0.25, "ejecutada + falta igual al total de la 040 a 0,25 (en los PK 155-180 y 195-200 el programa de referencia descarta alguna pieza más; salvo el primer PK): " + maxTot.ToString("0.0000", CultureInfo.InvariantCulture));
                Check(maxCut < 0.25, "desmonte ejecutado a 0,25 (misma causa que el total): " + maxCut.ToString("0.000", CultureInfo.InvariantCulture));
                Check(maxFill < 0.03 && Math.Abs(sumM / sumO - 1) < 0.01, "terraplén ejecutado a ±3 % por PK y ±1 % en la suma: " + (maxFill * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %");
                Check(maxPct < 2, "porcentaje por PK a 2 puntos: " + maxPct.ToString("0.00", CultureInfo.InvariantCulture));
                Check(res.ToExecuted().Rows.Count == 24 && Math.Abs(res.FillDone - res.Rows.Sum(r => r.Areas.FillDone)) < 1e-9, "totales como suma de las filas");
            }
            // casos analíticos: terreno 100, proyecto 98 (desmonte de 20 m de ancho); los puntos dan la cota medida
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, 0, false);
            Func<double, MeasuredLevels> at = z => MeasuredLevels.FromPoints(ax, new[] { Pt(0, 0, z), Pt(100, 0, z) }, 5);
            var pk2 = new[] { 10.0, 20.0 };
            var cutP = new[] { FlatCutProfile(10, 100, 98), FlatCutProfile(20, 100, 98) };
            var half = CertificationWork.Build(pk2, cutP, at(99), null);
            Check(Math.Abs(half.CutTotal - 80) < 1e-9 && Math.Abs(half.CutDone - 40) < 1e-9 && half.FillTotal == 0 && Math.Abs(half.Rows[0].Percent - 50) < 1e-9 && half.Rows[0].ZTheo == 98 && half.Rows[0].ZMeas == 99, "cota medida a medio camino: la mitad. hecho " + half.CutDone);
            var full = CertificationWork.Build(pk2, cutP, at(98), null);
            Check(Math.Abs(full.Rows[1].Percent - 100) < 1e-9, "cota medida igual a la teórica: todo ejecutado");
            var below = CertificationWork.Build(pk2, cutP, at(96), null);
            Check(Math.Abs(below.Rows[0].Percent - 100) < 1e-9 && Math.Abs(below.CutDone - below.CutTotal) < 1e-9, "cota medida por debajo del proyecto: no pasa del total");
            var none = CertificationWork.Build(pk2, cutP, at(100), null);
            Check(none.CutDone == 0 && none.Rows[0].Percent == 0, "cota medida igual al terreno: nada ejecutado");
            // terraplén: proyecto 102 sobre el terreno a 100, cota medida 101: la ejecutada no lleva el factor de terraplén
            var fillP = new[] { FlatCutProfile(10, 100, 102) };
            var fp = CertificationWork.Build(new[] { 10.0 }, fillP, at(101), new CertificationOptions { Area = new AreaOptions(1, 0.9) });
            Check(Math.Abs(fp.FillTotal - 36) < 1e-9 && Math.Abs(fp.FillDone - 20) < 1e-9 && Math.Abs(fp.Rows[0].Percent - 20 / 36.0 * 100) < 1e-9 && Math.Abs(fp.Rows[0].Areas.FillMissing - 16) < 1e-9, "terraplén: total con factor 0,9 (36), ejecutada sin factor (20), falta 16");
            var fp1 = CertificationWork.Build(new[] { 10.0 }, fillP, at(101), null);
            Check(Math.Abs(fp1.FillTotal - 40) < 1e-9 && Math.Abs(fp1.Rows[0].Percent - 50) < 1e-9, "sin factores: 20 de 40");
            var capped = CertificationWork.Build(new[] { 10.0 }, fillP, at(102), new CertificationOptions { Area = new AreaOptions(1, 0.9) });
            Check(Math.Abs(capped.FillDone - capped.FillTotal) < 1e-9 && Math.Abs(capped.Rows[0].Percent - 100) < 1e-9, "terraplén completo: la ejecutada no pasa del total con factor");
            // subrasante y propiedades
            Check(Math.Abs(CertificationWork.Build(new[] { 10.0 }, new[] { cutP[0] }, at(98), new CertificationOptions { Subgrade = true }).CutTotal - 46) < 1e-9, "capa subrasante: total 46");
            double prev = -1;
            foreach (double z in new[] { 100.0, 99.5, 99, 98.5, 98 })
            {
                var r = CertificationWork.Build(pk2, cutP, at(z), null);
                Check(r.CutDone >= prev - 1e-12 && r.CutDone <= r.CutTotal + 1e-9 && r.Rows[0].Percent >= 0 && r.Rows[0].Percent <= 100 + 1e-9, "propiedades con la cota medida a " + z);
                prev = r.CutDone;
            }
            // PK fuera de los puntos: se omiten con aviso
            var pts2 = MeasuredLevels.FromPoints(ax, new[] { Pt(0, 0, 99), Pt(60, 0, 99) }, 5);
            var partial2 = CertificationWork.Build(new[] { 10.0, 80.0 }, new[] { cutP[0], FlatCutProfile(80, 100, 98) }, pts2, null);
            Check(partial2.Rows.Count == 1 && partial2.Warnings.Count == 1 && partial2.Warnings[0].Contains("80"), "un PK fuera de los puntos se omite con aviso");
            // estado estimado: cota teórica y plataforma
            Check(Math.Abs(EstimatedState.TheoreticalZ(new List<double[]> { new[] { -10.0, 5 }, new[] { 10.0, 7 } }) - 6) < 1e-9 && EstimatedState.TheoreticalZ(new List<double[]> { new[] { 2.0, 9 }, new[] { 10.0, 7 } }) == 9, "cota teórica en el eje, interpolada o la del primer vértice");
            var est = EstimatedState.Polyline(cutP[0], true, 98, 99.5);
            Check(est.Count == 2 && Math.Abs(est[0][1] - 99.5) < 1e-9 && Math.Abs(est[1][1] - 99.5) < 1e-9, "estado estimado: plataforma a la cota medida");
            // errores
            Check(ThrowsArg(() => CertificationWork.Build(new[] { 10.0 }, cutP, at(99), null)), "perfiles y PK de distinta longitud");
            Check(ThrowsArgNull(() => CertificationWork.Build(null, cutP, at(99), null)) && ThrowsArgNull(() => CertificationWork.Build(pk2, cutP, null, null)), "entradas nulas");
        }

        /// <summary>Totales del pie de un listado de la certificación (mismas líneas que en Obra Ejecutada).</summary>
        static Dictionary<string, double> CertTotals(string file)
        {
            var d = new Dictionary<string, double>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.UTF8))
            {
                string t = l.Trim();
                if (t.Length == 0) continue;
                double v;
                if (!double.TryParse(t.Split(' ').Last(), NumberStyles.Float, inv, out v)) continue;
                if (t.StartsWith("Desmonte. Ejecutado")) d["cutDone"] = v;
                else if (t.StartsWith("Desmonte. Por")) d["cutMissing"] = v;
                else if (t.StartsWith("Porcentaje Desmonte")) d["cutPct"] = v;
                else if (t.StartsWith("Terraplén. Ejecutado")) d["fillDone"] = v;
                else if (t.StartsWith("Terraplén. Por")) d["fillMissing"] = v;
                else if (t.StartsWith("Porcentaje Terraplén")) d["fillPct"] = v;
                else if (t.StartsWith("Total Ejecutado")) d["done"] = v;
                else if (t.StartsWith("Total por Ejecutar")) d["missing"] = v;
                else if (t.StartsWith("Porcentaje total")) d["pct"] = v;
            }
            return d;
        }

        /// <summary>Resultado de la certificación reconstruido con las filas de un listado de el programa de referencia (para probar tablas y textos con independencia del modelo).</summary>
        static CertificationResult CertResultFromRows(List<CertRow> rows)
        {
            var res = new CertificationResult();
            foreach (var r in rows)
            {
                var a = new ExecutedAreas();
                if (!double.IsNaN(r.CutDone)) { a.CutDone = r.CutDone; a.CutTotal = r.CutDone + r.CutMissing; }
                if (!double.IsNaN(r.FillDone)) { a.FillDone = r.FillDone; a.FillTotal = r.FillDone + r.FillMissing; }
                res.Rows.Add(new CertificationRow { Pk = r.Pk, ZTheo = r.ZTheo, ZMeas = r.ZMeas, Areas = a });
                res.CutTotal += a.CutTotal; res.CutDone += a.CutDone; res.FillTotal += a.FillTotal; res.FillDone += a.FillDone;
            }
            return res;
        }

        /// <summary>T1.3 (RF-5): tablas de la certificación (superficies y volúmenes por áreas medias) con las filas de el programa de referencia como entrada.</summary>
        static void TestCertificationTables()
        {
            if (Pruebas25Dir != null && File.Exists(K041("cert_sup_C.txt")) && File.Exists(K041("cert_sup_A.txt")))
            {
                foreach (string f in new[] { "cert_sup_C.txt", "cert_sup_A.txt" })
                {
                    var rows = LoadCertRows(K041(f));
                    var tt = CertTotals(K041(f));
                    var t = CertificationTables.Surfaces(CertResultFromRows(rows));
                    Check(t.Levels && !t.Volumes && t.Rows.Count == rows.Count, f + ": " + t.Rows.Count + " filas con cotas");
                    bool flags = true, levels = true; double pct = 0;
                    for (int i = 0; i < rows.Count; i++)
                    {
                        if (t.Rows[i].HasCut != !double.IsNaN(rows[i].CutDone) || t.Rows[i].HasFill != !double.IsNaN(rows[i].FillDone)) flags = false;
                        if (Math.Abs(t.Rows[i].ZTheo - rows[i].ZTheo) > 1e-9 || Math.Abs(t.Rows[i].ZMeas - rows[i].ZMeas) > 1e-9) levels = false;
                        pct = Math.Max(pct, Math.Abs(t.Rows[i].Percent - rows[i].Percent));
                    }
                    Check(flags && levels, f + ": tipos ausentes y cotas de cada fila");
                    Check(pct < 0.05, f + ": porcentaje por fila a 0,05: " + pct.ToString("0.000", CultureInfo.InvariantCulture));
                    Check(Math.Abs(t.CutDone - tt["cutDone"]) < 0.05 && Math.Abs(t.CutMissing - tt["cutMissing"]) < 0.05 && Math.Abs(t.FillDone - tt["fillDone"]) < 0.05 && Math.Abs(t.FillMissing - tt["fillMissing"]) < 0.05, f + ": totales del pie de desmonte y terraplén");
                    Check(Math.Abs(t.CutPercent - tt["cutPct"]) < 0.005 && Math.Abs(t.FillPercent - tt["fillPct"]) < 0.005 && Math.Abs(t.Percent - tt["pct"]) < 0.005, f + ": porcentajes del pie");
                }
            }
            // casos analíticos: dos PK a 10 m con 10 y 20 m² de desmonte (6 y 8 hechos) y cotas
            var res = new CertificationResult();
            res.Rows.Add(new CertificationRow { Pk = 0, ZTheo = 100, ZMeas = 101, Areas = new ExecutedAreas { CutTotal = 10, CutDone = 6 } });
            res.Rows.Add(new CertificationRow { Pk = 10, ZTheo = 99, ZMeas = 99.5, Areas = new ExecutedAreas { CutTotal = 20, CutDone = 8 } });
            res.CutTotal = 30; res.CutDone = 14;
            var s2 = CertificationTables.Surfaces(res);
            Check(s2.Rows.Count == 2 && s2.Rows[1].ZMeas == 99.5 && s2.Rows[0].ZTheo == 100 && Math.Abs(s2.CutPercent - 14 / 30.0 * 100) < 1e-9 && !s2.Rows[0].HasFill, "superficies con cotas");
            var v2 = CertificationTables.Volumes(res);
            Check(v2.Levels && v2.Volumes && v2.Rows.Count == 1 && v2.Rows[0].ZMeas == 101 && Math.Abs(v2.Rows[0].CutDone - 70) < 1e-9 && Math.Abs(v2.Rows[0].CutMissing - 80) < 1e-9, "volumen por áreas medias: (6+8)/2·10 = 70 hecho y 80 falta");
            Check(CertificationTables.Surfaces(new CertificationResult()).Rows.Count == 0 && CertificationTables.Volumes(new CertificationResult()).Rows.Count == 0, "resultado vacío");
            Check(ThrowsArgNull(() => CertificationTables.Surfaces(null)) && ThrowsArgNull(() => CertificationTables.Volumes(null)), "entrada nula");
        }

        /// <summary>T1.4 (RF-5, RF-7): texto, CSV y tabla del listado de la certificación; el texto coincide línea a línea con el exportado por el programa de referencia.</summary>
        static void TestCertificationListing()
        {
            if (Pruebas25Dir != null && File.Exists(K041("cert_sup_C.txt")) && File.Exists(K041("cert_sup_A.txt")))
            {
                foreach (string f in new[] { "cert_sup_C.txt", "cert_sup_A.txt" })
                {
                    var rows = LoadCertRows(K041(f));
                    var t = CertificationTables.Surfaces(CertResultFromRows(rows));
                    for (int i = 0; i < rows.Count; i++) t.Rows[i].Percent = rows[i].Percent; // el porcentaje del listado, tal cual
                    string[] a = ExecutedListing.Text(t, 3).Split(new[] { "\r\n" }, StringSplitOptions.None), b = File.ReadAllText(K041(f), System.Text.Encoding.UTF8).Split(new[] { "\r\n" }, StringSplitOptions.None);
                    int diff = 0; string first = null;
                    for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
                        if (i >= a.Length || i >= b.Length || (a[i] != b[i] && !SameFooter(a[i], b[i], 0.01))) { diff++; if (first == null) first = "línea " + (i + 1) + ": «" + (i < a.Length ? a[i] : "(falta)") + "» frente a «" + (i < b.Length ? b[i] : "(falta)") + "»"; }
                    Check(diff == 0, f + ": el texto coincide línea a línea; " + diff + " distintas, " + first);
                    string[] csv = ExecutedListing.Csv(t, 3).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                    Check(csv.Length == 1 + rows.Count + 9 && csv[0] == "P.K.;Z.Teorica;Z.Medida;Porcent (%);Ejecutada;Falta Ej.;Ejecutada;Falta Ej." && csv[1].Split(';').Length == 8, f + ": CSV " + csv.Length + " líneas: " + csv[0]);
                    var lt = ExecutedListing.Table(t, 3);
                    Check(lt.Columns.Count == 8 && lt.Rows.Count == rows.Count && lt.Title == "Cubicación Rápida - Listado de Superficies", f + ": tabla con " + lt.Columns.Count + " columnas");
                    var cells = lt.Format(false);
                    Check(cells[0][1] == rows[0].ZTheo.ToString("0.000", CultureInfo.InvariantCulture) && cells[0][2] == rows[0].ZMeas.ToString("0.000", CultureInfo.InvariantCulture), f + ": celdas de las cotas");
                }
            }
            // volúmenes: título propio y columnas de cotas; sin terraplén no se listan sus columnas
            var res = new CertificationResult();
            res.Rows.Add(new CertificationRow { Pk = 0, ZTheo = 100, ZMeas = 101, Areas = new ExecutedAreas { CutTotal = 10, CutDone = 6 } });
            res.Rows.Add(new CertificationRow { Pk = 10, ZTheo = 99, ZMeas = 99.5, Areas = new ExecutedAreas { CutTotal = 20, CutDone = 8 } });
            res.CutTotal = 30; res.CutDone = 14;
            string vol = ExecutedListing.Text(CertificationTables.Volumes(res), 2);
            Check(vol.Contains("Cubicación Rápida - Listado de Volúmenes") && vol.Contains("Z.Teorica Z.Medida Porcent (%) Ejecutada Falta Ej. \r\n") && !vol.Contains("Total Ejecutada"), "listado de volúmenes de la certificación: título y columnas");
            Check(ExecutedListing.Text(CertificationTables.Surfaces(res), 2).Contains("Cubicación Rápida - Listado de Superficies"), "título de superficies");
            Check(ExecutedListing.Table(CertificationTables.Surfaces(res), 2).Columns.Count == 6 && ExecutedListing.Csv(CertificationTables.Surfaces(res), 2).StartsWith("P.K.;Z.Teorica;Z.Medida;Porcent (%);Ejecutada;Falta Ej.\r\n"), "tabla y CSV sin terraplén");
            Check(ExecutedListing.Text(CertificationTables.Surfaces(new CertificationResult()), 3).Contains("TOTALES"), "tabla vacía");
        }

        /// <summary>T1.5 (RF-1, RF-2, RF-6): certificación de un segmento con el eje y la rasante de Ejemplo10, puntos construidos, avisos, errores, `.TRA` estimado y rendimiento.</summary>
        static void TestCertificationSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(Path.Combine(ej, "firme.TRA"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "itcert_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), FirmeSection());
                    var seg = SegmentFiles.FromFiles("firme", dir, new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") },
                        { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }, { SegmentComponentKind.Transversales, Path.Combine(dir, "firme.TRA") }
                    });
                    var d = SegmentFiles.Load(seg, dir);
                    // puntos sobre el eje cada 5 m de 0 a 505, a 1 m por debajo de la rasante
                    Func<double, double, List<PointRecord>> onAxis = (drop, offset) =>
                    {
                        var l = new List<PointRecord>();
                        for (double pk = 0; pk <= 505; pk += 5)
                        {
                            var q = AxisQuery.PointAt(d.Axis, pk);
                            double a = q.Azimuth * Math.PI / 200;
                            l.Add(Pt(q.X + offset * Math.Cos(a), q.Y - offset * Math.Sin(a), GradeQuery.ElevationAt(d.Grade, pk) - drop));
                        }
                        return l;
                    };
                    var opt = new CertificationSegmentOptions { Certification = new CertificationOptions { Area = new AreaOptions(1.1, 0.9) } };
                    AreasProfiles info; MeasuredLevels lv;
                    var res = CertificationSegment.Certify(d, onAxis(1, 0), opt, out info, out lv);
                    Check(info.Pks.Count == 116 && res.Rows.Count == 115 && info.Warnings.Any(w => w.Contains("507")), "115 de 116 PK (el último queda fuera de los puntos) con aviso: " + res.Rows.Count);
                    Check(res.Rows.All(r => Math.Abs(r.ZTheo - r.ZMeas - 1) < 0.02 && r.Percent >= 0 && r.Percent <= 100.0001), "la cota medida está 1 m por debajo de la teórica (a 2 cm: entre puntos la rasante es una curva y la medida una cuerda) y los porcentajes entre 0 y 100");
                    var same = CertificationSegment.Certify(d, onAxis(0, 0), opt, out info, out lv);
                    Check(same.Rows.All(r => r.Areas.CutTotal + r.Areas.FillTotal < 1e-9 || r.Percent > 90), "cota medida igual a la teórica: casi todo ejecutado (mínimo " + same.Rows.Where(r => r.Areas.CutTotal + r.Areas.FillTotal > 1e-9).Min(r => r.Percent).ToString("0.00", CultureInfo.InvariantCulture) + " %)");
                    var low = CertificationSegment.Certify(d, onAxis(1, 3), opt, out info, out lv);
                    Check(low.Rows.Count == 115, "puntos a 3 m del eje dentro de la banda de 5 m");
                    // tablas y estado estimado
                    CertificationResult cr;
                    var st = CertificationSegment.Surfaces(d, onAxis(1, 0), opt, out info, out cr);
                    var vt = CertificationSegment.Volumes(d, onAxis(1, 0), opt, out info, out cr);
                    Check(st.Levels && st.Rows.Count == 115 && vt.Volumes && vt.Rows.Count == 114 && Math.Abs(st.CutDone - res.CutDone) < 1e-9, "listados de superficies (115 filas) y de volúmenes (114)");
                    var tra = CertificationSegment.EstimatedTra(info, cr, false);
                    var p0 = tra.Profiles[10];
                    var center = p0.Points.OrderBy(q => Math.Abs(q.Offset)).First();
                    Check(tra.Profiles.Count == 115 && Math.Abs(p0.Pk - cr.Rows[10].Pk) < 1e-9 && Math.Abs(center.Offset) < 0.01 && Math.Abs(center.Elevation - cr.Rows[10].ZMeas) < 1e-6 && p0.Points.Count >= 5, "estado estimado: 115 perfiles con la plataforma a la cota medida");
                    string traFile = Path.Combine(dir, "estimado.TRA");
                    TraFile.Write(tra, traFile, true);
                    Check(TraFile.Read(traFile).Profiles.Count == 115, "el estado estimado se escribe y se lee como .TRA");
                    // intervalo de PK
                    var part = CertificationSegment.Certify(d, onAxis(1, 0), new CertificationSegmentOptions { PkStart = 100, PkEnd = 200, Interval = 10, Singular = false }, out info, out lv);
                    Check(part.Rows.Count == 11 && Math.Abs(part.Rows[0].Pk - 100) < 1e-9, "PK de 100 a 200 cada 10: " + part.Rows.Count);
                    // puntos que solo cubren parte
                    var firstHalf = onAxis(1, 0).Where(p => AxisQuery.Project(d.Axis, p.X, p.Y).Pk <= 100).ToList();
                    var halfRes = CertificationSegment.Certify(d, firstHalf, opt, out info, out lv);
                    Check(halfRes.Rows.Count >= 21 && halfRes.Rows.All(r => r.Pk <= 100.01) && info.Warnings.Any(w => w.Contains("quedan fuera de los puntos")), "puntos de 0 a 100: " + halfRes.Rows.Count + " PK (con los singulares) y aviso");
                    // errores
                    Check(ThrowsInv(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(d, onAxis(1, 20), opt, out x, out y); }), "puntos a 20 m del eje: ninguno sirve");
                    Check(ThrowsInv(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(d, new List<PointRecord>(), opt, out x, out y); }), "sin puntos");
                    Check(ThrowsInv(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(d, firstHalf, new CertificationSegmentOptions { PkStart = 300, PkEnd = 400 }, out x, out y); }), "los puntos no cubren el intervalo");
                    Check(ThrowsArgNull(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(d, null, opt, out x, out y); }), "sin lista de puntos");
                    var noTra = SegmentFiles.Load(seg, dir); noTra.Tra = null;
                    Check(Throws(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(noTra, onAxis(1, 0), null, out x, out y); }), "sin .TRA del terreno");
                    var noGrade = SegmentFiles.Load(seg, dir); noGrade.Grade = null;
                    Check(Throws(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(noGrade, onAxis(1, 0), null, out x, out y); }), "sin rasante");
                    var noSec = SegmentFiles.Load(seg, dir); noSec.Section = null;
                    Check(Throws(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(noSec, onAxis(1, 0), null, out x, out y); }), "sin sección");
                    Check(ThrowsArg(() => { AreasProfiles x; MeasuredLevels y; CertificationSegment.Certify(d, onAxis(1, 0), new CertificationSegmentOptions { PkStart = 400, PkEnd = 300 }, out x, out y); }), "rango no válido");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
            // rendimiento: 10 000 PK y 10 000 puntos de un segmento sintético
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 50000 }, new[] { 0.0, 0 }, null, 0, false);
            var g = new GradeLine { Name = "g" }; g.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 }); g.Vertices.Add(new GradeVertex { Pk = 50000, Elevation = 100 });
            var big = new TraDocument();
            foreach (double pk in new[] { 0.0, 50000 }) { var tp = new TraProfile { Pk = pk }; tp.Points.Add(new TraPoint { Offset = -40, Elevation = 101 + pk / 50000 }); tp.Points.Add(new TraPoint { Offset = 40, Elevation = 101 + pk / 50000 }); big.Profiles.Add(tp); }
            var data = new SegmentData { Axis = axis, Grade = g, Section = AreasBaseSection(), Tra = big };
            var pts = new List<PointRecord>();
            for (double x = 0; x <= 50000; x += 5) pts.Add(Pt(x, 0.5, 99.5));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            AreasProfiles inf; MeasuredLevels lvl;
            var cres = CertificationSegment.Certify(data, pts, new CertificationSegmentOptions { Interval = 5, Singular = false }, out inf, out lvl);
            Check(cres.Rows.Count == 10001 && lvl.Samples.Count == 10001 && cres.CutDone > 0 && sw.Elapsed.TotalSeconds < 5, "10 000 tramos y 10 001 puntos en " + sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
        }
    }
}
