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
            public bool Single; // fila con un solo tipo
            public bool SingleFill; // el tipo de una fila con un solo tipo, por su posición en el texto: terraplén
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
                else if (x.Length == 3) { r.CutTotal = x[0]; r.CutDone = x[1]; r.CutMissing = x[2]; r.Single = true; r.SingleFill = System.Text.RegularExpressions.Regex.Matches(l, @"\S+")[2].Index >= 40; }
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
                    Check(badTotal == 0, st.Item1 + ": totales por PK de los 115 perfiles a 0,05 (el volcado redondea las cotas a 0,01)");
                    Check(badPct == 0 || st.Item1 == "e100", st.Item1 + ": porcentaje por PK a 0,3 puntos salvo en los PK declarados (el 100 % se comprueba exacto en la regla: aquí el estado es el .TRA del proyecto y los perfiles son del volcado, redondeados)");
                    Check(Math.Abs(res.CutTotal - (5020.783 - 3.154)) < 1 && Math.Abs(res.FillTotal - 954.677) < 1, st.Item1 + ": totales de los 115 PK (sin el último)");
                    if (st.Item1 == "e100") Check(res.Percent > 99.5, "100 %: casi todo ejecutado (a 0,5 puntos: el estado es el .TRA del proyecto y los perfiles son del volcado) " + res.Percent);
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

        /// <summary>Resultado de obra ejecutada reconstruido con las filas de un listado de el programa de referencia (para probar las tablas con independencia de la regla de la superficie).</summary>
        static ExecutedResult ResultFromRows(List<ObraRow> rows)
        {
            var res = new ExecutedResult();
            foreach (var r in rows)
            {
                var a = new ExecutedAreas();
                if (!r.Single || !r.SingleFill) { a.CutTotal = r.CutTotal; a.CutDone = r.CutDone; }
                if (!r.Single) { a.FillTotal = r.FillTotal; a.FillDone = r.FillDone; }
                else if (r.SingleFill) { a.FillTotal = r.CutTotal; a.FillDone = r.CutDone; }
                res.Rows.Add(new ExecutedRow { Pk = r.Pk, Areas = a });
                res.CutTotal += a.CutTotal; res.CutDone += a.CutDone; res.FillTotal += a.FillTotal; res.FillDone += a.FillDone;
            }
            return res;
        }

        /// <summary>T1.3 (RF-3, RF-4): totales del pie y Listado de Volúmenes por áreas medias, con las filas de los listados de el programa de referencia como entrada.</summary>
        static void TestExecutedTables()
        {
            if (Pruebas25Dir == null || !File.Exists(O040("obra_sup_e50.txt")) || !File.Exists(O040("obra_vol_e50.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de obra_040)"); return; }
            foreach (string e in new[] { "e0", "e25", "e50", "e100" })
            {
                Dictionary<string, double> tt;
                var rows = LoadObraRows(O040("obra_sup_" + e + ".txt"), out tt);
                var table = ExecutedTables.Surfaces(ResultFromRows(rows));
                Check(table.Rows.Count == 116 && !table.Volumes, e + ": 116 filas de superficies");
                bool flags = true; double pctMax = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    bool hasCut = !rows[i].Single || !rows[i].SingleFill, hasFill = !rows[i].Single || rows[i].SingleFill;
                    if (table.Rows[i].HasCut != hasCut || table.Rows[i].HasFill != hasFill) flags = false;
                    pctMax = Math.Max(pctMax, Math.Abs(table.Rows[i].Percent - rows[i].Percent));
                }
                Check(flags, e + ": los tipos ausentes de cada fila coinciden con el listado");
                Check(pctMax < 0.05, e + ": porcentaje por fila a 0,05 (entradas redondeadas a 0,001): " + pctMax.ToString("0.0000", CultureInfo.InvariantCulture));
                Check(Math.Abs(table.CutDone - tt["cutDone"]) < 0.05 && Math.Abs(table.CutMissing - tt["cutMissing"]) < 0.05 && Math.Abs(table.FillDone - tt["fillDone"]) < 0.05 && Math.Abs(table.FillMissing - tt["fillMissing"]) < 0.05, e + ": totales de desmonte y terraplén del pie");
                Check(Math.Abs(table.CutPercent - tt["cutPct"]) < 0.002 && Math.Abs(table.FillPercent - tt["fillPct"]) < 0.002 && Math.Abs(table.Percent - tt["pct"]) < 0.002 && Math.Abs(table.Done - tt["done"]) < 0.05 && Math.Abs(table.Missing - tt["missing"]) < 0.05, e + ": porcentajes y totales del pie");
            }
            // listado de volúmenes del 50 %
            Dictionary<string, double> ts, tv;
            var sup = LoadObraRows(O040("obra_sup_e50.txt"), out ts);
            var vol = LoadObraRows(O040("obra_vol_e50.txt"), out tv);
            var vt = ExecutedTables.Volumes(ResultFromRows(sup));
            Check(vt.Volumes && vt.Rows.Count == 115 && vol.Count == 115, "volúmenes: 115 filas (el último PK no tiene): " + vt.Rows.Count);
            double dCut = 0, dFill = 0, dPct = 0; bool vflags = true;
            for (int i = 0; i < 115; i++)
            {
                var o = vol[i]; var m = vt.Rows[i];
                Check(Math.Abs(o.Pk - m.Pk) < 1e-6, "PK de la fila " + i);
                bool hasCut = !o.Single || !o.SingleFill, hasFill = !o.Single || o.SingleFill;
                if (m.HasCut != hasCut || m.HasFill != hasFill) { vflags = false; Console.WriteLine("       tipos de la fila {0}: mío {1}/{2}, el programa de referencia {3}/{4}", o.Pk, m.HasCut, m.HasFill, hasCut, hasFill); }
                if (hasCut) { dCut = Math.Max(dCut, Math.Max(Math.Abs(m.CutDone - o.CutDone), Math.Abs(m.CutMissing - o.CutMissing))); }
                if (hasFill)
                {
                    double fd = o.Single ? o.CutDone : o.FillDone, fm = o.Single ? o.CutMissing : o.FillMissing;
                    dFill = Math.Max(dFill, Math.Max(Math.Abs(m.FillDone - fd), Math.Abs(m.FillMissing - fm)));
                }
                dPct = Math.Max(dPct, Math.Abs(m.Percent - o.Percent));
                Check(m.CutTotal == 0 && m.FillTotal == 0, "la columna Total de los volúmenes sale a 0 (el programa de referencia)");
            }
            Console.WriteLine("       volúmenes del 50 %: diferencia máxima desmonte {0:0.0000}, terraplén {1:0.0000}, porcentaje {2:0.0000}; totales {3:0.000}/{4:0.000} (el programa de referencia {5:0.000}/{6:0.000})", dCut, dFill, dPct, vt.CutDone, vt.FillDone, tv["cutDone"], tv["fillDone"]);
            Check(vflags, "volúmenes: tipos ausentes de cada fila como en el listado");
            Check(dCut < 0.01 && dFill < 0.01 && dPct < 0.05, "volúmenes por fila a 0,01 y porcentaje a 0,05 (entradas redondeadas a 0,001)");
            Check(Math.Abs(vt.Rows[0].CutDone - 62.939) < 0.003 && Math.Abs(vt.Rows[0].CutMissing - 19.634) < 0.003, "PK 0: 62,939 y 19,634 de desmonte: " + vt.Rows[0].CutDone.ToString("0.000", CultureInfo.InvariantCulture) + " y " + vt.Rows[0].CutMissing.ToString("0.000", CultureInfo.InvariantCulture));
            Check(Math.Abs(vt.CutDone - tv["cutDone"]) < 0.5 && Math.Abs(vt.CutMissing - tv["cutMissing"]) < 0.5 && Math.Abs(vt.FillDone - tv["fillDone"]) < 0.5 && Math.Abs(vt.FillMissing - tv["fillMissing"]) < 0.5, "totales del pie del listado de volúmenes");
            Check(Math.Abs(vt.CutPercent - tv["cutPct"]) < 0.01 && Math.Abs(vt.FillPercent - tv["fillPct"]) < 0.01 && Math.Abs(vt.Percent - tv["pct"]) < 0.01, "porcentajes del pie del listado de volúmenes");
            // casos analíticos: dos PK a 10 m con 10 y 20 m² de desmonte (6 y 8 hechos)
            var res = new ExecutedResult();
            res.Rows.Add(new ExecutedRow { Pk = 0, Areas = new ExecutedAreas { CutTotal = 10, CutDone = 6 } });
            res.Rows.Add(new ExecutedRow { Pk = 10, Areas = new ExecutedAreas { CutTotal = 20, CutDone = 8 } });
            var v2 = ExecutedTables.Volumes(res);
            Check(v2.Rows.Count == 1 && Math.Abs(v2.Rows[0].CutDone - 70) < 1e-9 && Math.Abs(v2.Rows[0].CutMissing - 80) < 1e-9 && !v2.Rows[0].HasFill && Math.Abs(v2.Percent - 70 / 150.0 * 100) < 1e-9, "volumen por áreas medias: (6+8)/2·10 = 70 hecho y (4+12)/2·10 = 80 falta");
            res.CutTotal = 30; res.CutDone = 14;
            var s2 = ExecutedTables.Surfaces(res);
            Check(s2.Rows.Count == 2 && Math.Abs(s2.CutDone - 14) < 1e-9 && Math.Abs(s2.CutMissing - 16) < 1e-9 && Math.Abs(s2.CutPercent - 14 / 30.0 * 100) < 1e-9 && s2.FillPercent == 0, "superficies: totales como suma de filas");
            Check(ExecutedTables.Volumes(new ExecutedResult()).Rows.Count == 0 && ExecutedTables.Surfaces(new ExecutedResult()).Percent == 0, "resultado vacío: sin filas ni división por cero");
            Check(ThrowsArgNull(() => ExecutedTables.Surfaces(null)) && ThrowsArgNull(() => ExecutedTables.Volumes(null)), "entrada nula");
        }

        /// <summary>Tabla de obra ejecutada con los valores de las filas y del pie de un listado de el programa de referencia, tal cual (para comparar el texto).</summary>
        static ExecutedTable TableFromOracle(List<ObraRow> rows, Dictionary<string, double> tt, bool volumes)
        {
            var t = new ExecutedTable { Volumes = volumes };
            foreach (var r in rows)
            {
                var x = new ExecutedTableRow { Pk = r.Pk, Percent = r.Percent, HasCut = !r.Single || !r.SingleFill, HasFill = !r.Single || r.SingleFill };
                if (x.HasCut) { x.CutTotal = r.CutTotal; x.CutDone = r.CutDone; x.CutMissing = r.CutMissing; }
                if (x.HasFill)
                {
                    x.FillTotal = r.Single ? r.CutTotal : r.FillTotal; x.FillDone = r.Single ? r.CutDone : r.FillDone; x.FillMissing = r.Single ? r.CutMissing : r.FillMissing;
                }
                t.Rows.Add(x);
            }
            t.CutDone = tt["cutDone"]; t.CutMissing = tt["cutMissing"]; t.FillDone = tt["fillDone"]; t.FillMissing = tt["fillMissing"];
            return t;
        }

        /// <summary>Líneas del pie que solo difieren en la última cifra del valor (el programa de referencia suma sin redondear; aquí se parte de los valores redondeados a 0,001).</summary>
        static bool SameFooter(string x, string y, double tol = 0.0015)
        {
            if (!x.StartsWith("            ") || !y.StartsWith("            ")) return false;
            string[] fx = x.Trim().Split(' '), fy = y.Trim().Split(' ');
            double vx, vy;
            if (!double.TryParse(fx[fx.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out vx) || !double.TryParse(fy[fy.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out vy)) return false;
            return Math.Abs(vx - vy) <= tol && x.Substring(0, x.Length - 12).Trim().Length > 0 && x.Length == y.Length;
        }

        /// <summary>T1.4 (RF-6): texto, CSV y tabla de los listados de superficies y de volúmenes; el texto coincide línea a línea con el exportado por el programa de referencia.</summary>
        static void TestExecutedListing()
        {
            if (Pruebas25Dir == null || !File.Exists(O040("obra_sup_e50.txt")) || !File.Exists(O040("obra_vol_e50.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de obra_040)"); return; }
            var files = new[] { Tuple.Create("obra_sup_e0.txt", false), Tuple.Create("obra_sup_e25.txt", false), Tuple.Create("obra_sup_e50.txt", false), Tuple.Create("obra_sup_e100.txt", false), Tuple.Create("obra_vol_e50.txt", true) };
            foreach (var f in files)
            {
                Dictionary<string, double> tt;
                var rows = LoadObraRows(O040(f.Item1), out tt);
                var table = TableFromOracle(rows, tt, f.Item2);
                string mine = ExecutedListing.Text(table, 3);
                string[] a = mine.Split(new[] { "\r\n" }, StringSplitOptions.None), b = File.ReadAllText(O040(f.Item1), System.Text.Encoding.UTF8).Split(new[] { "\r\n" }, StringSplitOptions.None);
                int diff = 0; string first = null;
                for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
                    if (i >= a.Length || i >= b.Length || (a[i] != b[i] && !SameFooter(a[i], b[i]))) { diff++; if (first == null) first = "línea " + (i + 1) + ": «" + (i < a.Length ? a[i] : "(falta)") + "» frente a «" + (i < b.Length ? b[i] : "(falta)") + "»"; }
                Check(diff == 0, f.Item1 + ": el texto coincide línea a línea; " + diff + " distintas, " + first);
                // CSV: cabecera, una fila por PK y nueve totales
                string[] csv = ExecutedListing.Csv(table, 3).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                Check(csv.Length == 1 + rows.Count + 9 && csv[0] == "P.K.;Porcent (%);Total;Ejecutada;Falta Ej.;Total;Ejecutada;Falta Ej." && csv[1].Split(';').Length == 8, f.Item1 + ": CSV " + csv.Length + " líneas");
                var lt = ExecutedListing.Table(table, 3);
                Check(lt.Columns.Count == 8 && lt.Rows.Count == rows.Count && lt.Title == (f.Item2 ? "Obra Ejecutada - Listado de Volúmenes" : "Obra Ejecutada - Listado de Superficies"), f.Item1 + ": tabla");
            }
            // tipos ausentes: solo desmonte
            var cutOnly = new ExecutedTable();
            cutOnly.Rows.Add(new ExecutedTableRow { Pk = 0, Percent = 50, HasCut = true, CutTotal = 10, CutDone = 5, CutMissing = 5 });
            cutOnly.Rows.Add(new ExecutedTableRow { Pk = 5, Percent = 100, HasCut = true, CutTotal = 8, CutDone = 8, CutMissing = 0 });
            cutOnly.CutDone = 13; cutOnly.CutMissing = 5;
            string txt = ExecutedListing.Text(cutOnly, 2);
            Check(txt.Contains("   P.K. Porcent (%) Total Ejecutada Falta Ej. ") && !txt.Contains("  Total Ejecutada Falta Ej.  Total"), "sin terraplén no se listan sus columnas");
            Check(ExecutedListing.Table(cutOnly, 2).Columns.Count == 5 && ExecutedListing.Csv(cutOnly, 2).StartsWith("P.K.;Porcent (%);Total;Ejecutada;Falta Ej.\r\n"), "tabla y CSV sin terraplén");
            var mixed = new ExecutedTable();
            mixed.Rows.Add(new ExecutedTableRow { Pk = 0, Percent = 50, HasCut = true, CutTotal = 10, CutDone = 5, CutMissing = 5 });
            mixed.Rows.Add(new ExecutedTableRow { Pk = 5, Percent = 20, HasFill = true, FillTotal = 8, FillDone = 2, FillMissing = 6 });
            var cells = ExecutedListing.Table(mixed, 3).Format(false);
            Check(cells[0][5] == "" && cells[1][2] == "" && cells[1][5] == "8.000", "celdas del tipo ausente vacías en la tabla");
            Check(ExecutedListing.Text(new ExecutedTable(), 3).Contains("TOTALES") && ExecutedListing.Text(cutOnly, 0).Contains("Desmonte. Ejecutado"), "tabla vacía y sin decimales");
            Check(ThrowsArgNull(() => ExecutedListing.Text(null, 3)) && ThrowsArgNull(() => ExecutedListing.Csv(null, 3)) && ThrowsArgNull(() => ExecutedListing.Table(null, 3)), "entrada nula");
        }

        /// <summary>T1.5 (RF-1, RF-2, RF-7): obra ejecutada de un segmento con el eje y la rasante de Ejemplo10, avisos, errores y rendimiento.</summary>
        static void TestExecutedSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(Path.Combine(ej, "firme.TRA")) || !File.Exists(O040("estado50.TRA"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "itobra_" + Guid.NewGuid().ToString("N"));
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
                    var opt = new ExecutedSegmentOptions { Executed = new ExecutedOptions { Area = new AreaOptions(1.1, 0.9) } };
                    AreasProfiles info;
                    // el estado actual es el terreno original: nada ejecutado
                    var none = ExecutedSegment.Execute(d, d.Tra, opt, out info);
                    Check(none.Rows.Count == 116 && info.Pks.Count == 116 && none.Total > 0 && none.Done == 0 && none.Percent == 0 && none.Excess < 1e-9, "estado igual al terreno original: 116 PK, total " + none.Total.ToString("0.0", CultureInfo.InvariantCulture) + " y nada ejecutado");
                    // el estado del 50 %
                    var half = TraFile.Read(O040("estado50.TRA"));
                    var r50 = ExecutedSegment.Execute(d, half, opt, out info);
                    Check(r50.Percent > 20 && r50.Percent < 80 && Math.Abs(r50.Total - none.Total) < 1e-6 && r50.Rows.All(r => r.Percent >= 0 && r.Percent <= 100.0001), "estado del 50 %: porcentaje intermedio " + r50.Percent.ToString("0.00", CultureInfo.InvariantCulture));
                    Check(Math.Abs(r50.Done + r50.Missing - r50.Total) < 1e-6, "ejecutada + falta = total");
                    var st = ExecutedSegment.Surfaces(d, half, opt, out info);
                    var vt = ExecutedSegment.Volumes(d, half, opt, out info);
                    Check(st.Rows.Count == 116 && vt.Rows.Count == 115 && vt.Volumes && Math.Abs(st.CutDone - r50.CutDone) < 1e-9, "listados de superficies (116 filas) y de volúmenes (115)");
                    // intervalo de PK
                    var part = ExecutedSegment.Execute(d, half, new ExecutedSegmentOptions { PkStart = 100, PkEnd = 200, Interval = 10, Singular = false }, out info);
                    Check(part.Rows.Count == 11 && Math.Abs(part.Rows[0].Pk - 100) < 1e-9 && Math.Abs(part.Rows[10].Pk - 200) < 1e-9, "PK de 100 a 200 cada 10: " + part.Rows.Count);
                    // el estado actual con menos PK que el segmento: se interpola y se avisa
                    var sparse = new TraDocument();
                    for (int i = 0; i < half.Profiles.Count; i++)
                        if (i % 4 == 0 || i == half.Profiles.Count - 1) sparse.Profiles.Add(half.Profiles[i]);
                    var rs = ExecutedSegment.Execute(d, sparse, opt, out info);
                    Check(info.Warnings.Any(w => w.Contains("se interpola")) && Math.Abs(rs.Percent - r50.Percent) < 10, "estado con la cuarta parte de los PK: interpola con aviso, porcentaje " + rs.Percent.ToString("0.00", CultureInfo.InvariantCulture));
                    // obra ejecutada de más
                    var deep = new TraDocument();
                    foreach (var p in d.Tra.Profiles) { var q = new TraProfile { Pk = p.Pk }; foreach (var pt in p.Points) q.Points.Add(new TraPoint { Offset = pt.Offset, Elevation = pt.Elevation - 8 }); deep.Profiles.Add(q); }
                    var over = ExecutedSegment.Execute(d, deep, opt, out info);
                    Check(over.Excess > 0 && info.Warnings.Any(w => w.Contains("de más")), "excavado 8 m de más: exceso " + over.Excess.ToString("0.0", CultureInfo.InvariantCulture) + " y aviso");
                    // errores
                    var short0 = new TraDocument(); foreach (var p in half.Profiles.Where(p => p.Pk <= 100)) short0.Profiles.Add(p);
                    Check(ThrowsInv(() => { AreasProfiles x; ExecutedSegment.Execute(d, short0, null, out x); }), "el estado actual no cubre todos los PK");
                    Check(ThrowsInv(() => { AreasProfiles x; ExecutedSegment.Execute(d, null, null, out x); }) && ThrowsInv(() => { AreasProfiles x; ExecutedSegment.Execute(d, new TraDocument(), null, out x); }), "sin estado actual");
                    var noTra = SegmentFiles.Load(seg, dir); noTra.Tra = null;
                    Check(Throws(() => { AreasProfiles x; ExecutedSegment.Execute(noTra, half, null, out x); }), "sin .TRA del original");
                    var noGrade = SegmentFiles.Load(seg, dir); noGrade.Grade = null;
                    Check(Throws(() => { AreasProfiles x; ExecutedSegment.Execute(noGrade, half, null, out x); }), "sin rasante");
                    var noSec = SegmentFiles.Load(seg, dir); noSec.Section = null;
                    Check(Throws(() => { AreasProfiles x; ExecutedSegment.Execute(noSec, half, null, out x); }), "sin sección");
                    Check(ThrowsArg(() => { AreasProfiles x; ExecutedSegment.Execute(d, half, new ExecutedSegmentOptions { PkStart = 400, PkEnd = 300 }, out x); }), "rango no válido");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
            // rendimiento: 10 000 PK de un segmento sintético
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 50000 }, new[] { 0.0, 0 }, null, 0, false);
            var g = new GradeLine { Name = "g" }; g.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 }); g.Vertices.Add(new GradeVertex { Pk = 50000, Elevation = 100 });
            Func<double, TraDocument> terr = z =>
            {
                var doc = new TraDocument();
                foreach (double pk in new[] { 0.0, 50000 }) { var tp = new TraProfile { Pk = pk }; tp.Points.Add(new TraPoint { Offset = -40, Elevation = z + pk / 50000 }); tp.Points.Add(new TraPoint { Offset = 40, Elevation = z + pk / 50000 }); doc.Profiles.Add(tp); }
                return doc;
            };
            var data = new SegmentData { Axis = axis, Grade = g, Section = AreasBaseSection(), Tra = terr(101) };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            AreasProfiles inf;
            var big = ExecutedSegment.Execute(data, terr(100.5), new ExecutedSegmentOptions { Interval = 5, Singular = false }, out inf);
            Check(big.Rows.Count == 10001 && big.Total > 0 && big.Done > 0 && sw.Elapsed.TotalSeconds < 5, "10 000 tramos en " + sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
        }
    }
}
