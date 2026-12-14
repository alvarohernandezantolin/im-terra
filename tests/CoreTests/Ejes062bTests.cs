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
        // Pruebas de la spec 062b (Ejes ▸ Comprobar Normativa en planta, norma 3.1-IC) con los listados de el programa de referencia (§78.4 y §79 de
        // Funciones_probadas.md): ITCP_PRUEBAS25\ejes_062\normativa_eje1_planta.txt y ITCP_PRUEBAS25\normativa_062b\ (ejes N1…N9 y pasadas r01…r16).

        static string Pr062b(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "normativa_062b", name); }
        static bool Have062b(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr062b(n))); }
        static readonly CultureInfo Inv062b = CultureInfo.InvariantCulture;

        /// <summary>Filas de un listado del visor de el programa de referencia: «== título», «# cabeceras», filas «a ; b ; …» y «(n filas)».</summary>
        static List<string[]> ReadNormListing062b(string path, int fields)
        {
            var res = new List<string[]>();
            foreach (var l in File.ReadAllLines(path))
            {
                if (l.StartsWith("==") || l.StartsWith("#") || l.StartsWith("(")) continue;
                var p = l.Split(new[] { " ; " }, StringSplitOptions.None);
                if (p.Length < fields) continue;
                res.Add(p.Take(fields).Select(s => s.Trim()).ToArray());
            }
            return res;
        }

        /// <summary>Las correcciones D-2 / P-2 aplicadas al texto de una fila de el programa de referencia.</summary>
        static string Correctref062b(string msg)
        {
            msg = msg.Replace("siguente", "siguiente").Replace("(ooordinacion doble sentido)", "(coordinación doble sentido)")
                     .Replace("(coordinacion doble sentido)", "(coordinación doble sentido)").Replace("(coordinacion sentido unico)", "(coordinación sentido único)")
                     .Replace("mímima", "mínima").Replace("deberian", "deberían");
            if (msg == "No se deberían usar clotoides de vértice. Es necesaria una justificación") msg += ".";
            return msg;
        }

        // ------------------------------------------------------------------ T1: alineaciones (RF-1)

        static void TestAlignments062b()
        {
            if (!Have062("Eje1.EJE")) { Console.WriteLine("    (sin Eje1.EJE: se omite)"); return; }
            var al = NormAlignments.Split(Eje062("Eje1.EJE"));
            Check(al.Count == 9, "Eje1: 9 alineaciones, no " + al.Count);
            if (al.Count != 9) return;
            string kinds = string.Join("", al.Select(a => a.IsCurve ? "C" : "R"));
            Check(kinds == "CRCRCCCCR", "Eje1: tipos " + kinds);
            Check(al.Select((a, i) => a.Index == i + 1).All(b => b), "numeradas desde 1");
            // curva 1: arco R −95 desde PK 0 y clotoide de salida A 77,892
            var c1 = al[0];
            Check(Math.Abs(c1.Radius + 95) < 1e-6 && Math.Abs(c1.ArcPk) < 1e-6 && c1.Ae == 0 && Math.Abs(c1.As - 77.8923) < 1e-3 && Math.Abs(c1.ExitPk - 34.790) < 1e-3, "curva 1: R, arco y clotoide de salida");
            // recta 2 de 150,982 m entre las curvas 1 y 3
            Check(Math.Abs(al[1].StartPk - 98.655) < 1e-3 && Math.Abs(al[1].Length - 150.982) < 1e-3, "recta 2: PK y longitud " + al[1].Length.ToString("0.000", Inv062b));
            // curva 5: clotoide de entrada A 47,190 (PK 408,804) y arco R −97,727 desde 431,591
            var c5 = al[4];
            Check(Math.Abs(c5.Ae - 47.1898) < 1e-3 && Math.Abs(c5.EntryPk - 408.804) < 1e-3 && Math.Abs(c5.ArcPk - 431.591) < 1e-3 && c5.As == 0, "curva 5: clotoide de entrada y arco");
            // curva 6: R 400 sin clotoides, Ω = 18,9 gon (< 20)
            Check(Math.Abs(al[5].Radius - 400) < 1e-6 && al[5].OmegaGon > 18.5 && al[5].OmegaGon < 19.5, "curva 6: Ω " + al[5].OmegaGon.ToString("0.000", Inv062b));
            // Ω con las clotoides: 30 gon de arco + 2·L/(2R) de dos clotoides de L = 7,35 y R = 60 → 37,80 (§79.2)
            var t = new AxisEntryTable(); t.SetStart(0, 0, 100, 0);
            t.SetData(0, 0, 0, 100); t.SetData(1, 60, 21, 0); t.SetData(2, 60, 0, 60 * 30 * Math.PI / 200); t.SetData(3, 0, 21, 0); t.SetData(4, 0, 0, 100);
            var a2 = NormAlignments.Split(t.ToAxis("o"));
            Check(a2.Count == 3 && Math.Abs(a2[1].OmegaGon - 37.7986) < 1e-3, "Ω con clotoides: " + (a2.Count == 3 ? a2[1].OmegaGon.ToString("0.0000", Inv062b) : "?"));
            // clotoide-clotoide sin arco: una curva sin arco
            var v = new AxisEntryTable(); v.SetStart(0, 0, 100, 0);
            v.SetData(0, 0, 0, 100); v.SetData(1, 200, 150, 0); v.SetData(2, 0, 150, 0); v.SetData(3, 0, 0, 100);
            var a3 = NormAlignments.Split(v.ToAxis("v"));
            Check(a3.Count == 3 && a3[1].IsCurve && !a3[1].HasArc && a3[1].Ae == 150 && a3[1].As == 150, "clotoide-clotoide: una curva sin arco");
            // eje de una recta y dos rectas seguidas (quiebro): una sola alineación (P-6)
            var r = new AxisEntryTable(); r.SetStart(0, 0, 100, 0); r.SetData(0, 0, 0, 50); r.SetAzimuth(1, 120); r.SetData(1, 0, 0, 70);
            var a4 = NormAlignments.Split(r.ToAxis("r"));
            Check(a4.Count == 1 && !a4[0].IsCurve && Math.Abs(a4[0].Length - 120) < 1e-9, "dos rectas seguidas: una alineación de 120 m");
        }

        // ------------------------------------------------------------------ T2: la norma (RF-2)

        static void TestNorm31IC062b()
        {
            // radio mínimo: mayor Vp de la tabla ≤ Vp; por debajo, el primero salvo el grupo 1 (0); por encima, el último (§79.1)
            Check(Norm31IC.MinRadius(2, 80) == 250 && Norm31IC.MinRadius(2, 100) == 450 && Norm31IC.MinRadius(2, 60) == 250, "Rmin grupo 2");
            Check(Norm31IC.MinRadius(3, 80) == 265 && Norm31IC.MinRadius(3, 100) == 350 && Norm31IC.MinRadius(3, 60) == 130, "Rmin grupo 3");
            Check(Norm31IC.MinRadius(1, 80) == 0 && Norm31IC.MinRadius(1, 110) == 0 && Norm31IC.MinRadius(1, 130) == 850 && Norm31IC.MinRadius(1, 150) == 1050, "Rmin grupo 1");
            Check(Norm31IC.DependentStraight(80) == 230 && Norm31IC.DependentStraight(100) == 400 && Norm31IC.DependentStraight(60) == 175 && Norm31IC.DependentStraight(110) == 400, "recta dependiente");
            Check(Math.Abs(Norm31IC.MaxStraight(80) - 1336) < 1e-9 && Math.Abs(Norm31IC.MinStraightS(80) - 111.2) < 1e-9 && Math.Abs(Norm31IC.MinStraightS(60) - 83.4) < 1e-9, "rectas máxima y en S");
            // coordinación (§79.3)
            var fPts = new[] { 70, 53.255, 80, 59.748, 95, 69.488, 100, 72.735, 120, 85.722, 150, 105.203, 200, 137.670, 300, 202.605, 400, 267.540, 420, 280.527, 450, 300.033, 480, 308.922, 500, 314.848, 800, 403.737, 1200, 522.256, 1700, 670.404, 1800, 700, 2500, 700, 5000, 700 };
            for (int i = 0; i < fPts.Length; i += 2) Check(Math.Abs(Norm31IC.CoordMin(fPts[i]) - fPts[i + 1]) < 0.0015, "f(" + fPts[i] + ") = " + Norm31IC.CoordMin(fPts[i]).ToString("0.000", Inv062b) + ", no " + fPts[i + 1]);
            var gPts = new[] { 50, 64.975, 60, 80.850, 70, 96.725, 80, 112.6, 100, 144.35, 150, 223.725, 200, 303.1, 300, 461.85, 400, 620.6, 420, 652.35, 450, 700, 500, 920, 550, 1140, 600, 1360, 650, 1580, 690, 1756 };
            for (int i = 0; i < gPts.Length; i += 2) Check(Math.Abs(Norm31IC.CoordMax(gPts[i]) - gPts[i + 1]) < 0.0015, "g(" + gPts[i] + ") = " + Norm31IC.CoordMax(gPts[i]).ToString("0.000", Inv062b) + ", no " + gPts[i + 1]);
            Check(double.IsPositiveInfinity(Norm31IC.CoordMax(700)) && double.IsPositiveInfinity(Norm31IC.CoordMax(2500)), "g sin límite desde 700");
            Check(Norm31IC.IndependentRadius(1, 80) == 0 && Norm31IC.IndependentRadius(2, 60) == 700 && Norm31IC.IndependentRadius(2, 100) == 700, "Rind grupos 1 y 2");
            Check(Norm31IC.IndependentRadius(3, 60) == 260 && Norm31IC.IndependentRadius(3, 80) == 530 && Norm31IC.IndependentRadius(3, 100) == 700, "Rind grupo 3");
            // clotoides (§79.2, §79.3)
            var aPts = new[] { 40, 36.257, 45, 39.605, 60, 49.142, 95, 69.364, 100, 72.084, 150, 97.703, 200, 121.231, 250, 143.316, 260, 147.595, 400, 203.885, 700, 310.216, 1000, 408.248 };
            for (int i = 0; i < aPts.Length; i += 2) Check(Math.Abs(Norm31IC.MaxClothoidA(aPts[i]) - aPts[i + 1]) < 0.0015, "Amax(" + aPts[i] + ") = " + Norm31IC.MaxClothoidA(aPts[i]).ToString("0.000", Inv062b));
            Check(Math.Abs(Norm31IC.MinAIII1(250) - 83.333) < 0.001 && Math.Abs(Norm31IC.MinAIII2(60) - 40.124) < 0.001 && Math.Abs(Norm31IC.MinAIII3(60, 37.7997) - 29.240) < 0.001, "criterios III.1-III.3");
        }

        // ------------------------------------------------------------------ T3: comprobaciones frente a el programa de referencia (RF-3, RF-4)

        /// <summary>Compara nuestras filas con las de un listado de el programa de referencia corregido (D-2); en grupos 1-2 quita antes las nuestras de 4.4.1.</summary>
        static void CompareNorm062b(string what, PlanAxis axis, NormRequest req, string oracleFile)
        {
            var rep = NormCheck31IC.Check(axis, req);
            var al = NormAlignments.Split(axis);
            var mine = rep.Rows.Where(r => req.Group == 3 || r.Section != "4.4.1").ToList();
            var oracle = ReadNormListing062b(oracleFile, 8);
            // Ω justo de 20 gon: el programa de referencia avisa o no según el redondeo de su cálculo (r10, curvas de R 2500 con arcos de 20 gon); caso indeterminado
            var edge = new HashSet<int>(al.Where(a => a.IsCurve && Math.Abs(a.OmegaGon - 20) < 1e-6).Select(a => a.Index));
            Func<int, string, bool> indet = (alin, sec) => sec == "4.4.5 y 4.4.8" && edge.Contains(alin);
            mine = mine.Where(r => !indet(r.Alignment, r.Section)).ToList();
            oracle = oracle.Where(o => !indet(int.Parse(o[0], Inv062b), o[5])).ToList();
            string dump = Environment.GetEnvironmentVariable("ITCP_DUMP062B");
            if (!string.IsNullOrEmpty(dump)) File.WriteAllLines(Path.Combine(dump, Path.GetFileNameWithoutExtension(oracleFile) + "_imterra.txt"), mine.Select(r => r.ToString()));
            Check(mine.Count == oracle.Count, what + ": " + mine.Count + " filas frente a " + oracle.Count + " de el programa de referencia");
            int bad = 0; string first = null;
            for (int i = 0; i < Math.Min(mine.Count, oracle.Count); i++)
            {
                var m = mine[i]; var o = oracle[i];
                string msg = Correctref062b(o[4]);
                double opk = double.Parse(o[1], Inv062b);
                int alin = int.Parse(o[0], Inv062b);
                // D-2: el P.K. de «El radio anterior a la recta … es excesivo» es el de la recta, no su longitud
                if (msg.StartsWith("El radio anterior a la recta") && msg.Contains("excesivo") && alin >= 1 && alin <= al.Count) opk = al[alin - 1].StartPk;
                bool ok = m.Alignment == alin && Math.Abs(m.Pk - opk) < 0.0015 && m.Type == o[2] && m.LevelName == o[3] && m.Message == msg && m.Section == o[5]
                    && SameValue062b(m.Value, o[6]) && SameValue062b(m.Reference, o[7]);
                if (!ok) { bad++; if (first == null) first = "fila " + i + ": [" + m.Alignment + " ; " + m.Pk.ToString("0.000", Inv062b) + " ; " + m.Type + " ; " + m.LevelName + " ; " + m.Message + " ; " + m.Section + " ; " + m.Value + " ; " + m.Reference + "] frente a [" + string.Join(" ; ", o) + "]"; }
            }
            Check(bad == 0, what + ": " + bad + " filas distintas; la primera: " + first);
        }

        /// <summary>«100.000 m» frente a «100.000 m» a 1 mm (las celdas sin número, iguales).</summary>
        static bool SameValue062b(string a, string b)
        {
            if (a == b) return true;
            string na = a.Replace(" m", ""), nb = b.Replace(" m", "");
            double x, y;
            return a.EndsWith(" m") == b.EndsWith(" m") && double.TryParse(na, NumberStyles.Float, Inv062b, out x) && double.TryParse(nb, NumberStyles.Float, Inv062b, out y) && Math.Abs(x - y) < 0.0015;
        }

        static void TestNormEje1062b()
        {
            if (!Have062("Eje1.EJE", "normativa_eje1_planta.txt")) { Console.WriteLine("    (sin los ficheros de ejes_062: se omite)"); return; }
            var axis = Eje062("Eje1.EJE");
            var req = new NormRequest { StartPk = 0, EndPk = axis.EndPk, Speed = 80, Group = 1 };
            CompareNorm062b("Eje1 (80, grupo 1)", axis, req, Pr062("normativa_eje1_planta.txt"));
            // las filas de 4.4.1 que el programa de referencia omite en el grupo 1 (paréntesis de más de su XML) y que IM-Terra sí da (D-2)
            var e = NormCheck31IC.Check(axis, req).Rows.Where(r => r.Section == "4.4.1").Select(r => r.Alignment + (r.Message.Contains("entrada") ? "E" : "S")).ToList();
            Check(string.Join(",", e) == "1E,3E,5S,6E,6S,7E,7S,8E", "4.4.1 en el grupo 1: " + string.Join(",", e));
        }

        static readonly string[][] Runs062b =
        {
            new[] { "r01_N1_v80_g1_ds.txt", "N1_coord", "80", "1", "0" }, new[] { "r02_N1_v80_g1_su.txt", "N1_coord", "80", "1", "1" },
            new[] { "r03_N2_v80_g1_ds.txt", "N2_coord", "80", "1", "0" }, new[] { "r04_N3_v80_g1_ds.txt", "N3_clotmax", "80", "1", "0" },
            new[] { "r05_N4_v80_g1_ds.txt", "N4_clotmin", "80", "1", "0" }, new[] { "r06_N5_v80_g1_ds.txt", "N5_vertice", "80", "1", "0" },
            new[] { "r07_N6_v80_g2_ds.txt", "N6_rmin", "80", "2", "0" }, new[] { "r08_N6_v80_g3_ds.txt", "N6_rmin", "80", "3", "0" },
            new[] { "r09_N2_v80_g3_ds.txt", "N2_coord", "80", "3", "0" }, new[] { "r10_N7_v80_g1_ds.txt", "N7_coordsup", "80", "1", "0" },
            new[] { "r11_N8_v80_g1_ds.txt", "N8_codos", "80", "1", "0" }, new[] { "r12_N9_v100_g2_ds.txt", "N9_rectalarga", "100", "2", "0" },
            new[] { "r13_N9_v100_g3_ds.txt", "N9_rectalarga", "100", "3", "0" }, new[] { "r14_N9_v60_g3_ds.txt", "N9_rectalarga", "60", "3", "0" },
            new[] { "r15_N9_v60_g2_ds.txt", "N9_rectalarga", "60", "2", "0" }, new[] { "r16_N9_v110_g1_ds.txt", "N9_rectalarga", "110", "1", "0" },
        };

        static void TestNormRuns062b()
        {
            if (!Have062b(Runs062b.Select(r => r[0]).Concat(Runs062b.Select(r => r[1] + ".EJE")).Distinct().ToArray())) { Console.WriteLine("    (sin los ficheros de normativa_062b: se omite)"); return; }
            foreach (var r in Runs062b)
            {
                var axis = AxisEje.Read(Pr062b(r[1] + ".EJE"));
                var req = new NormRequest { StartPk = 0, EndPk = axis.EndPk, Speed = double.Parse(r[2], Inv062b), Group = int.Parse(r[3]), OneWay = r[4] == "1" };
                CompareNorm062b(r[0], axis, req, Pr062b(r[0]));
            }
        }

        static void TestNormPassed062b()
        {
            string[][] cases = { new[] { "r01_N1_cump.txt", "N1_coord", "80", "1" }, new[] { "r15_N9_v60_g2_cump.txt", "N9_rectalarga", "60", "2" } };
            if (!Have062b("r01_N1_cump.txt", "r15_N9_v60_g2_cump.txt", "N1_coord.EJE", "N9_rectalarga.EJE")) { Console.WriteLine("    (sin los ficheros de normativa_062b: se omite)"); return; }
            foreach (var c in cases)
            {
                var axis = AxisEje.Read(Pr062b(c[1] + ".EJE"));
                var rep = NormCheck31IC.Check(axis, new NormRequest { StartPk = 0, EndPk = axis.EndPk, Speed = double.Parse(c[2], Inv062b), Group = int.Parse(c[3]) });
                var oracle = ReadNormListing062b(Pr062b(c[0]), 6);
                var mine = rep.Passed;
                Check(mine.Count == oracle.Count, c[0] + ": " + mine.Count + " cumplimientos frente a " + oracle.Count);
                int bad = 0; string first = null;
                for (int i = 0; i < Math.Min(mine.Count, oracle.Count); i++)
                {
                    var m = mine[i]; var o = oracle[i];
                    bool ok = m.Alignment == int.Parse(o[0], Inv062b) && Math.Abs(m.Pk - double.Parse(o[1], Inv062b)) < 0.0015 && m.Message == o[2] && m.Section == o[3] && SameValue062b(m.Value, o[4]) && SameValue062b(m.Reference, o[5]);
                    if (!ok) { bad++; if (first == null) first = "fila " + i + ": [" + m.Alignment + " ; " + m.Pk.ToString("0.000", Inv062b) + " ; " + m.Message + " ; " + m.Section + " ; " + m.Value + " ; " + m.Reference + "] frente a [" + string.Join(" ; ", o) + "]"; }
                }
                Check(bad == 0, c[0] + ": " + bad + " cumplimientos distintos; el primero: " + first);
            }
        }

        static void TestNormEdge062b()
        {
            // una recta sola: solo las dos advertencias de recta máxima (primera y última alineación)
            var t = new AxisEntryTable(); t.SetStart(0, 0, 100, 0); t.SetData(0, 0, 0, 500);
            var rep = NormCheck31IC.Check(t.ToAxis("r"), new NormRequest { StartPk = 0, EndPk = 500, Speed = 80, Group = 1 });
            Check(rep.Rows.Count == 2 && rep.Rows.All(r => r.Type == "Advertencia" && r.Section == "4.2.1"), "recta sola: dos advertencias, no " + rep.Rows.Count);
            // recta más larga que la máxima: error
            var t2 = new AxisEntryTable(); t2.SetStart(0, 0, 100, 0); t2.SetData(0, 0, 0, 1500);
            Check(NormCheck31IC.Check(t2.ToAxis("r"), new NormRequest { StartPk = 0, EndPk = 1500, Speed = 80, Group = 1 }).Rows.Any(r => r.Message == "Longitud de recta superior a la máxima."), "recta de 1500 m a 80: superior a la máxima");
            // radio < 50 entre dos curvas: «demasiado pequeño» con la anterior y con la siguiente
            var c = new AxisEntryTable(); c.SetStart(0, 0, 100, 0);
            c.SetData(0, 0, 0, 100); c.SetData(1, 200, 0, 100); c.SetData(2, 0, 0, 60); c.SetData(3, -45, 0, 40); c.SetData(4, 0, 0, 60); c.SetData(5, 200, 0, 100); c.SetData(6, 0, 0, 100);
            var small = NormCheck31IC.Check(c.ToAxis("c"), new NormRequest { StartPk = 0, EndPk = 1000, Speed = 80, Group = 1 }).Rows.Where(r => r.Message.StartsWith("El radio de la curva es demasiado pequeño")).ToList();
            Check(small.Count == 2 && small.All(r => r.Alignment == 4 && r.Reference == "50.000 m"), "R 45: dos filas de radio demasiado pequeño, no " + small.Count);
            // PK inicial ≥ final, grupo fuera de 1-3
            bool threw = false;
            try { NormCheck31IC.Check(t.ToAxis("r"), new NormRequest { StartPk = 300, EndPk = 100, Speed = 80, Group = 1 }); } catch (ArgumentException) { threw = true; }
            Check(threw, "PK inicial ≥ final: ArgumentException");
            threw = false;
            try { NormCheck31IC.Check(t.ToAxis("r"), new NormRequest { StartPk = 0, EndPk = 100, Speed = 80, Group = 4 }); } catch (ArgumentException) { threw = true; }
            Check(threw, "grupo 4: ArgumentException");
            // la tabla del listado
            var tab = NormCheck31IC.ToTable(rep.Rows, false);
            Check(string.Join("|", tab.Columns.Select(x => x.Header)) == "Alin.|P.K|Tipo Aviso|Nivel|Mensaje|Apartado|Valor|ValorRef", "cabeceras del listado");
            Check(string.Join("|", NormCheck31IC.ToTable(rep.Passed, true).Columns.Select(x => x.Header)) == "Alin.|P.K|Mensaje|Apartado|Valor|ValorRef", "cabeceras de los cumplimientos");
        }
    }
}
