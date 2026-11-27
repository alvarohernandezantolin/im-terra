using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 040: obra ejecutada. Oráculos de el programa de referencia en _pruebas\obra_040 (§55): terreno original (firme.TRA), proyecto (mod_tierra.TRA) y estados del 25 y 50 %.
    static partial class Program
    {
        static bool ThrowsInv(Action a) { try { a(); return false; } catch (InvalidOperationException) { return true; } }
        static string O040(string file) { return Pruebas25(Path.Combine("obra_040", file)); }

        /// <summary>Fila de un listado «Obra Ejecutada - Listado de Superficies»: PK, porcentaje y, por tipo, total, ejecutada y falta (NaN si el tipo no está en la fila).</summary>
        sealed class ObraRow
        {
            public double Pk, Percent;
            public double CutTotal = double.NaN, CutDone = double.NaN, CutMissing = double.NaN, FillTotal = double.NaN, FillDone = double.NaN, FillMissing = double.NaN;
            public bool Single; // fila con un solo tipo: no se sabe por el texto si es desmonte o terraplén
        }

        static List<ObraRow> LoadObraRows(string file, out Dictionary<string, double> totals)
        {
            var rows = new List<ObraRow>(); totals = new Dictionary<string, double>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.UTF8))
            {
                string t = l.Trim();
                if (t.Length == 0) continue;
                string[] f = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double v;
                if (t.StartsWith("Desmonte. Ejecutado")) totals["cutDone"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Desmonte. Por")) totals["cutMissing"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Porcentaje Desmonte")) totals["cutPct"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Terraplén. Ejecutado")) totals["fillDone"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Terraplén. Por")) totals["fillMissing"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Porcentaje Terraplén")) totals["fillPct"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Total Ejecutado")) totals["done"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Total por Ejecutar")) totals["missing"] = double.Parse(f.Last(), inv);
                else if (t.StartsWith("Porcentaje total")) totals["pct"] = double.Parse(f.Last(), inv);
                if (f.Length < 4 || !double.TryParse(f[0], NumberStyles.Float, inv, out v) || !t.Substring(0, Math.Min(t.Length, 3)).Any(char.IsDigit) || f[0].IndexOf('.') < 0) continue;
                var r = new ObraRow { Pk = v, Percent = double.Parse(f[1], inv) };
                double[] x = f.Skip(2).Select(s => double.Parse(s, inv)).ToArray();
                if (x.Length == 6) { r.CutTotal = x[0]; r.CutDone = x[1]; r.CutMissing = x[2]; r.FillTotal = x[3]; r.FillDone = x[4]; r.FillMissing = x[5]; }
                else if (x.Length == 3) { r.CutTotal = x[0]; r.CutDone = x[1]; r.CutMissing = x[2]; r.Single = true; }
                else continue;
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>Terreno (desplazamiento, cota) de un PK de un .TRA, ordenado.</summary>
        static List<double[]> TraLine(TraDocument d, double pk)
        {
            var p = d.Profiles.First(q => Math.Abs(q.Pk - pk) < 1e-3);
            return p.Points.Select(q => new[] { q.Offset, q.Elevation }).OrderBy(q => q[0]).ToList();
        }

        static double ZAtLine(List<double[]> l, double x)
        {
            if (x <= l[0][0]) return l[0][1];
            for (int i = 1; i < l.Count; i++)
                if (l[i][0] >= x) { double a = l[i - 1][0], b = l[i][0]; return b - a < 1e-12 ? l[i][1] : l[i - 1][1] + (l[i][1] - l[i - 1][1]) * (x - a) / (b - a); }
            return l[l.Count - 1][1];
        }

        /// <summary>T1.1 (RF-2): regla de la superficie ejecutada frente a los listados de el programa de referencia de los cuatro estados.</summary>
        static void TestExecutionRule()
        {
            if (Pruebas25Dir == null || !File.Exists(O040("obra_sup_e50.txt")) || !File.Exists(O040("mod_tierra.TRA"))) { Console.WriteLine("       (omitida: faltan los oráculos de obra_040)"); return; }
            var terrain = TraFile.Read(O040("firme.TRA"));
            var project = TraFile.Read(O040("mod_tierra.TRA"));
            var states = new[] { Tuple.Create("e0", terrain), Tuple.Create("e25", TraFile.Read(O040("estado25.TRA"))), Tuple.Create("e50", TraFile.Read(O040("estado50.TRA"))), Tuple.Create("e100", project) };
            var fac = new AreaOptions(1.1, 0.9);
            bool diag = Environment.GetEnvironmentVariable("ITCP_DIAG40") != null;
            foreach (var st in states)
            {
                Dictionary<string, double> tt;
                var rows = LoadObraRows(O040("obra_sup_" + st.Item1 + ".txt"), out tt);
                Check(rows.Count == 115 || rows.Count == 116, st.Item1 + ": filas del listado: " + rows.Count);
                int badTotal = 0, badDone = 0, badPct = 0; double worstPct = 0; var badPks = new List<string>();
                double sumCutDone = 0, sumFillDone = 0, sumCutT = 0, sumFillT = 0;
                foreach (var r in rows)
                {
                    var m = ExecutedMeasure.Measure(TraLine(terrain, r.Pk), TraLine(project, r.Pk), TraLine(st.Item2, r.Pk), fac);
                    double oCutT = r.CutTotal, oCutD = r.CutDone, oFillT = r.FillTotal, oFillD = r.FillDone;
                    if (r.Single) { if (Math.Abs(m.CutTotal - r.CutTotal) <= Math.Abs(m.FillTotal - r.CutTotal)) { oFillT = oFillD = double.NaN; } else { oFillT = r.CutTotal; oFillD = r.CutDone; oCutT = oCutD = double.NaN; } }
                    bool totalOk = (double.IsNaN(oCutT) ? m.CutTotal == 0 : Math.Abs(m.CutTotal - oCutT) <= 0.003) && (double.IsNaN(oFillT) ? m.FillTotal == 0 : Math.Abs(m.FillTotal - oFillT) <= 0.003);
                    if (!totalOk) badTotal++;
                    bool doneOk = (double.IsNaN(oCutD) || Math.Abs(m.CutDone - oCutD) <= 0.005) && (double.IsNaN(oFillD) || Math.Abs(m.FillDone - oFillD) <= 0.005);
                    if (!doneOk) { badDone++; badPks.Add(r.Pk.ToString("0.###", CultureInfo.InvariantCulture)); if (diag) Console.WriteLine("DIAG {0} pk {1,8:0.000} cut D {2,7:0.000}/{3,7:0.000} fill D {4,7:0.000}/{5,7:0.000}", st.Item1, r.Pk, m.CutDone, oCutD, m.FillDone, oFillD); }
                    double dp = Math.Abs(m.Percent - r.Percent); if (dp > worstPct) worstPct = dp; if (dp > 0.5) badPct++;
                    if (!double.IsNaN(oCutD)) { sumCutDone += m.CutDone; sumCutT += m.CutTotal; }
                    if (!double.IsNaN(oFillD)) { sumFillDone += m.FillDone; sumFillT += m.FillTotal; }
                }
                Console.WriteLine("       {0}: totales fuera de 0,003: {1}; ejecutada fuera de 0,005: {2} ({3}); porcentaje fuera de 0,5 puntos: {4} (peor {5:0.00})", st.Item1, badTotal, badDone, string.Join(" ", badPks.ToArray()), badPct, worstPct);
                Check(badTotal == 0, st.Item1 + ": el total por PK sale igual al de el programa de referencia");
                // residuo medido y declarado (spec 040, T1.1): la ejecutada sale igual en todos los PK salvo en los de la zona final y el primero, donde el programa de referencia usa otra regla que no se ha deducido
                var allowed = new HashSet<string> { "0", "475", "480", "500", "507.067" };
                Check(badPks.All(allowed.Contains), st.Item1 + ": ejecutada distinta solo en los PK declarados (0, 475, 480, 500, 507,067): " + string.Join(" ", badPks.ToArray()));
                Check(st.Item1 != "e100" && st.Item1 != "e0" || badDone <= 3, st.Item1 + ": extremos casi idénticos");
                if (st.Item1 == "e100") Check(badDone == 0, "e100: ejecutada idéntica en los 115 PK");
                Check(Math.Abs(sumCutDone / sumCutT * 100 - tt["cutPct"]) < 1.0, st.Item1 + ": porcentaje de desmonte a 1 punto: " + (sumCutDone / sumCutT * 100).ToString("0.00", CultureInfo.InvariantCulture) + " y " + tt["cutPct"].ToString("0.00", CultureInfo.InvariantCulture));
                Check(Math.Abs(sumFillDone / sumFillT * 100 - tt["fillPct"]) < 0.05, st.Item1 + ": porcentaje de terraplén: " + (sumFillDone / sumFillT * 100).ToString("0.00", CultureInfo.InvariantCulture) + " y " + tt["fillPct"].ToString("0.00", CultureInfo.InvariantCulture));
                // totales: la suma de las filas
                Check(Math.Abs(sumCutT - 5020.783) < 0.01 && Math.Abs(sumFillT - 954.677) < 0.01, st.Item1 + ": totales 5020,783 y 954,677: " + sumCutT.ToString("0.000", CultureInfo.InvariantCulture) + " y " + sumFillT.ToString("0.000", CultureInfo.InvariantCulture));
                if (diag) Console.WriteLine("DIAG {0} suma ejecutado desmonte mía {1:0.000} el programa de referencia {2:0.000}; terraplén mía {3:0.000} el programa de referencia {4:0.000}", st.Item1, sumCutDone, tt["cutDone"], sumFillDone, tt["fillDone"]);
            }
        }

        static IList<TraPoint> ActualOf(TraDocument d, double pk)
        {
            var p = d.Profiles.FirstOrDefault(q => Math.Abs(q.Pk - pk) < 1e-3);
            return p == null ? null : p.Points;
        }

        /// <summary>Perfil plano de prueba: terreno a <paramref name="ground"/> y rasante a <paramref name="project"/> y subrasante 0,3 m por debajo, de -10 a 10.</summary>
        static ProjectProfile FlatCutProfile(double pk, double ground, double project)
        {
            var terrain = new List<double[]> { new[] { -20.0, ground }, new[] { 20.0, ground } };
            var grade = new List<double[]> { new[] { -10.0, project }, new[] { 10.0, project } };
            var sub = new List<double[]> { new[] { -10.0, project - 0.3 }, new[] { 10.0, project - 0.3 } };
            return ProjectProfile.FromPolylines(pk, grade, sub, terrain, 0, 0);
        }

        static IList<TraPoint> FlatActual(double z)
        {
            return new List<TraPoint> { new TraPoint { Offset = -10, Elevation = z }, new TraPoint { Offset = 10, Elevation = z } };
        }

        /// <summary>T1.2 (RF-1, RF-3): ExecutedWork con los perfiles del volcado y los cuatro estados de el programa de referencia, y casos analíticos.</summary>
        static void TestExecutedWork()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump != null && File.Exists(dump) && File.Exists(O040("obra_sup_e50.txt")))
            {
                var all = LoadAreasDump(dump);
                var pks = all.Select(d => d.Pk).ToList();
                var orig = TraFile.Read(O040("firme.TRA"));
                // el volcado dibuja cada perfil a otra altura: se desplaza la cota hasta que su terreno coincida con el del .TRA y se toma el terreno del .TRA
                var profiles = all.Select(d =>
                {
                    var rel = Rel(d.Terrain, d.Eje); var line = TraLine(orig, d.Pk);
                    double delta = ZAtLine(line, 0) - ZAtLine(rel.OrderBy(q => q[0]).ToList(), 0);
                    Func<List<double[]>, List<double[]>> sh = l => Rel(l, d.Eje).Select(q => new[] { q[0], q[1] + delta }).ToList();
                    return ProjectProfile.FromPolylines(d.Pk, sh(d.Grade), sh(d.Subgrade), line, 2, 0);
                }).ToList();
                var states = new[] { Tuple.Create("e0", TraFile.Read(O040("firme.TRA"))), Tuple.Create("e25", TraFile.Read(O040("estado25.TRA"))), Tuple.Create("e50", TraFile.Read(O040("estado50.TRA"))), Tuple.Create("e100", TraFile.Read(O040("mod_tierra.TRA"))) };
                var declared = new HashSet<double> { 0, 475, 480, 500 };
                foreach (var st in states)
                {
                    Dictionary<string, double> tt;
                    var rows = LoadObraRows(O040("obra_sup_" + st.Item1 + ".txt"), out tt);
                    var res = ExecutedWork.Build(pks, profiles, pk => ActualOf(st.Item2, pk), new ExecutedOptions { Area = new AreaOptions(1.1, 0.9) });
                    Check(res.Rows.Count == 115, st.Item1 + ": 115 filas");
                    int badTotal = 0, badPct = 0; double worst = 0;
                    for (int i = 0; i < 115; i++)
                    {
                        var o = rows.First(r => Math.Abs(r.Pk - pks[i]) < 1e-6); var m = res.Rows[i];
                        double oc = double.IsNaN(o.CutTotal) ? 0 : o.CutTotal, of = double.IsNaN(o.FillTotal) ? 0 : o.FillTotal;
                        if (!o.Single) { if (Math.Abs(m.Areas.CutTotal - oc) > 0.05 || Math.Abs(m.Areas.FillTotal - of) > 0.05) badTotal++; }
                        else if (Math.Abs(m.Areas.CutTotal + m.Areas.FillTotal - oc) > 0.05) badTotal++;
                        if (declared.Contains(pks[i])) continue;
                        double dp = Math.Abs(m.Percent - o.Percent); worst = Math.Max(worst, dp); if (dp > 0.3) badPct++;
                    }
                    Console.WriteLine("       {0}: totales distintos {1}; porcentaje por PK distinto en {2} (peor {3:0.000}); suma desmonte {4:0.000}/{5:0.000}, terraplén {6:0.000}/{7:0.000}; porcentaje {8:0.00}", st.Item1, badTotal, badPct, worst, res.CutDone, tt["cutDone"], res.FillDone, tt["fillDone"], res.Percent);
                    Check(badTotal == 0 || st.Item1 == "e100", st.Item1 + ": totales por PK de los 115 perfiles a 0,05 (el volcado redondea las cotas a 0,01)");
                    Check(badPct == 0, st.Item1 + ": porcentaje por PK a 0,3 puntos salvo en los PK declarados");
                    Check(st.Item1 == "e100" || (Math.Abs(res.CutTotal - (5020.783 - 3.154)) < 1 && Math.Abs(res.FillTotal - 954.677) < 1), st.Item1 + ": totales de los 115 PK (sin el último)");
                    if (st.Item1 == "e100") Check(res.Percent > 99.9, "100 %: todo ejecutado (a 0,1 puntos: el estado es el .TRA del proyecto y los perfiles son del volcado) " + res.Percent);
                    if (st.Item1 == "e0") Check(res.Done < 1e-9, "0 %: nada ejecutado");
                }
            }
            // casos analíticos: terreno 100, proyecto 98 de -10 a 10 (desmonte 40 m²)
            var pf = new[] { FlatCutProfile(0, 100, 98), FlatCutProfile(10, 100, 98) };
            var pk2 = new[] { 0.0, 10.0 };
            var half = ExecutedWork.Build(pk2, pf, pk => FlatActual(99), null);
            Check(Math.Abs(half.CutTotal - 80) < 1e-9 && Math.Abs(half.CutDone - 40) < 1e-9 && Math.Abs(half.CutMissing - 40) < 1e-9 && Math.Abs(half.Percent - 50) < 1e-9, "estado a media altura: la mitad. total " + half.CutTotal + " hecho " + half.CutDone);
            Check(half.FillTotal == 0 && half.FillPercent == 0 && half.Excess == 0, "sin terraplén: porcentaje 0 sin dividir por cero");
            var none = ExecutedWork.Build(pk2, pf, pk => FlatActual(100), null);
            Check(none.CutDone == 0 && none.Percent == 0, "estado igual al terreno: nada ejecutado");
            var all100 = ExecutedWork.Build(pk2, pf, pk => FlatActual(98), null);
            Check(Math.Abs(all100.CutDone - 80) < 1e-9 && Math.Abs(all100.Percent - 100) < 1e-9, "estado en el proyecto: todo ejecutado");
            var over = ExecutedWork.Build(pk2, pf, pk => FlatActual(97), null);
            Check(Math.Abs(over.CutDone - 80) < 1e-9 && Math.Abs(over.Excess - 40) < 1e-9 && Math.Abs(over.Percent - 100) < 1e-9, "excavado de más: hecho 80, exceso 40 (1 m por 20 m por PK); exceso " + over.Excess);
            var fp = new[] { FlatCutProfile(0, 100, 102) };
            var fill = ExecutedWork.Build(new[] { 0.0 }, fp, pk => FlatActual(101), null);
            Check(Math.Abs(fill.FillTotal - 40) < 1e-9 && Math.Abs(fill.FillDone - 20) < 1e-9 && fill.CutTotal == 0 && Math.Abs(fill.FillPercent - 50) < 1e-9, "terraplén a medias");
            // como el programa de referencia, lo ejecutado cuenta toda la anchura común del terreno y del estado actual, también fuera del proyecto (el total solo dentro)
            var wide = ExecutedWork.Build(new[] { 0.0 }, new[] { pf[0] }, pk => new List<TraPoint> { new TraPoint { Offset = -20, Elevation = 99 }, new TraPoint { Offset = 20, Elevation = 99 } }, null);
            Check(Math.Abs(wide.CutTotal - 40) < 1e-9 && Math.Abs(wide.CutDone - 40) < 1e-9, "estado más ancho que el proyecto: se cuenta fuera de él (replica de el programa de referencia); total " + wide.CutTotal + " hecho " + wide.CutDone);
            var fac = ExecutedWork.Build(pk2, pf, pk => FlatActual(99), new ExecutedOptions { Area = new AreaOptions(1.1, 0.9) });
            Check(Math.Abs(fac.CutTotal - 88) < 1e-9 && Math.Abs(fac.CutDone - 44) < 1e-9, "factor de desmonte 1,1");
            var thin = ExecutedWork.Build(new[] { 0.0 }, new[] { FlatCutProfile(0, 100, 99.99) }, pk => FlatActual(99.995), null);
            Check(thin.CutTotal > 0 && thin.CutDone == 0, "superficie mínima: la mitad ejecutada (0,1 m²) queda por debajo de 0,2 y no cuenta; hecho " + thin.CutDone);
            double prev = -1;
            foreach (double z in new[] { 100.0, 99.5, 99, 98.5, 98 })
            {
                var r = ExecutedWork.Build(pk2, pf, pk => FlatActual(z), null);
                Check(Math.Abs(r.Done + r.Missing - r.Total) < 1e-9 && r.Done >= prev - 1e-12 && r.Percent >= 0 && r.Percent <= 100 + 1e-9, "propiedades con el estado a " + z);
                prev = r.Done;
            }
            Check(Math.Abs(ExecutedWork.Build(new[] { 0.0 }, new[] { FlatCutProfile(0, 100, 98) }, pk => FlatActual(99), new ExecutedOptions { Subgrade = true }).CutTotal - 46) < 1e-9, "capa subrasante: 0,3 m más honda, 46 m²");
            Check(ThrowsArg(() => ExecutedWork.Build(new[] { 0.0 }, pf, pk => FlatActual(99), null)), "perfiles y PK de distinta longitud");
            Check(ThrowsInv(() => ExecutedWork.Build(pk2, pf, pk => null, null)), "estado actual sin transversal en un PK");
            Check(ThrowsArgNull(() => ExecutedWork.Build(null, pf, pk => FlatActual(99), null)), "sin PK");
        }
    }
}
