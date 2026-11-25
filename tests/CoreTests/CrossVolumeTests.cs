using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación por perfiles (spec 036). Oráculos: listados de «Diferencia de Perfiles» de el programa de referencia (<c>_pruebas\cubicacion_036</c>, 25/11/2026).</summary>
    static partial class Program
    {
        static string V036(string f) { return Pruebas25(Path.Combine("cubicacion_036", f)); }

        static bool HasV036()
        {
            return Pruebas25Dir != null && File.Exists(V036("A_areas_sin_curv.txt")) && File.Exists(Pruebas25(Path.Combine("ejemplos_copia", "Ejemplo03", "Resultados", "topograficoInicial.TRA")));
        }

        static TraDocument Vol03(string name) { return TraFile.Read(Pruebas25(Path.Combine("ejemplos_copia", "Ejemplo03", "Resultados", name + ".TRA"))); }

        /// <summary>Filas del listado copiado de el programa de referencia: P.K., Sup.Des., Sup.Ter., Sup.Veg., Vol.Des., Vol.Ter., Vol.Veg.</summary>
        static List<double[]> VolList(string file)
        {
            var res = new List<double[]>();
            foreach (string l in File.ReadAllLines(V036(file)))
            {
                var q = l.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (q.Length == 7) res.Add(q.Select(x => double.Parse(x.Trim('﻿'), CultureInfo.InvariantCulture)).ToArray());
            }
            return res;
        }

        static string CmpVol(CrossVolumeResult r, List<double[]> o, double tolSup, double tolVol, bool veg)
        {
            if (r.Rows.Count != o.Count) return "filas " + r.Rows.Count + " ≠ " + o.Count;
            int bad = 0; string first = "";
            for (int i = 0; i < o.Count; i++)
            {
                var a = r.Rows[i]; var t = o[i];
                bool ok = Math.Abs(a.Pk - t[0]) < 0.0015 && Math.Abs(a.SupCut - t[1]) <= tolSup && Math.Abs(a.SupFill - t[2]) <= tolSup && Math.Abs(a.VolCut - t[4]) <= tolVol && Math.Abs(a.VolFill - t[5]) <= tolVol;
                if (veg) ok = ok && Math.Abs(a.SupVeg - t[3]) <= tolSup && Math.Abs(a.VolVeg - t[6]) <= tolVol;
                if (!ok) { bad++; if (first.Length == 0) first = "PK " + t[0] + ": " + a.SupCut + "/" + a.SupFill + "/" + a.VolCut + "/" + a.VolFill + " ≠ " + t[1] + "/" + t[2] + "/" + t[4] + "/" + t[5]; }
            }
            return bad == 0 ? "" : bad + " filas distintas; primera " + first;
        }

        /// <summary>T1.1/T2.1 (RF-1 a RF-4): listados A, B y D de el programa de referencia.</summary>
        static void TestCrossVolumeOracles()
        {
            if (!HasV036()) { Console.WriteLine("  (sin los listados de cubicación por perfiles: se omite)"); return; }
            var ini = Vol03("topograficoInicial"); var fin = Vol03("topograficoFinal");
            var a = CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions());
            string d = CmpVol(a, VolList("A_areas_sin_curv.txt"), 0.003, 0.002, false);
            Check(d == "", "áreas medias (A): superficies y volúmenes de los 98 P.K. " + d);
            Check(Math.Abs(a.TotalCut - 1133.335) < 0.002 && Math.Abs(a.TotalFill - 18514.840) < 0.002 && Math.Abs(a.Net + 17381.505) < 0.004, "totales de A: " + a.TotalCut + " / " + a.TotalFill + " / neto " + a.Net);
            var b = CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions { Method = CrossVolumeMethod.Prismatoid });
            d = CmpVol(b, VolList("B_prisma_sin_curv.txt"), 0.003, 0.002, false);
            Check(d == "", "prismatoide (B): " + d);
            Check(Math.Abs(b.TotalCut - 1104.156) < 0.002 && Math.Abs(b.TotalFill - 18380.852) < 0.002, "totales de B: " + b.TotalCut + " / " + b.TotalFill);
            var dd = CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions { VegThickness = 0.3, CutFactor = 1.1, FillFactor = 0.9 });
            d = CmpVol(dd, VolList("D_areas_tv03_fac.txt"), 0.003, 0.03, true);
            Check(d == "", "tierra vegetal 0,3 y factores 1,1 y 0,9 (D): " + d);
            Check(Math.Abs(dd.TotalVeg - 12053.858) < 0.02 && Math.Abs(dd.ClearedArea - 40179.528) < 0.07 && Math.Abs(dd.TotalFill - 27179.617) < 0.01, "totales de D: veg " + dd.TotalVeg + ", desbroce " + dd.ClearedArea + ", terraplén " + dd.TotalFill);
            // La superficie mínima por tramo elemental es la que da los listados (con otra tolerancia no coinciden)
            var m0 = CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions { MinArea = 0 });
            Check(Math.Abs(m0.TotalFill - 18514.840) > 1, "con superficie mínima 0 el terraplén difiere (" + m0.TotalFill + ")");
        }

        /// <summary>T2.2 (RF-7): corrección por curvatura de Pappus (aproximada).</summary>
        static void TestCrossVolumeCurvature()
        {
            Check(CrossVolumeCurvature.Factor(10, 0) == 1 && Math.Abs(CrossVolumeCurvature.Factor(10, 100) - 0.9) < 1e-12 && Math.Abs(CrossVolumeCurvature.Factor(-10, 100) - 1.1) < 1e-12 && CrossVolumeCurvature.Factor(500, 100) == 0, "factor de Pappus: recta, interior, exterior y límite");
            if (!HasV036() || !File.Exists(Pruebas25(Path.Combine("ejemplos_copia", "Ejemplo03", "Eje1.EJE")))) { Console.WriteLine("  (sin el eje de Ejemplo03: se omite la parte con eje)"); return; }
            var ini = Vol03("topograficoInicial"); var fin = Vol03("topograficoFinal");
            var axis = AxisEje.Read(Pruebas25(Path.Combine("ejemplos_copia", "Ejemplo03", "Eje1.EJE")));
            var o = new CrossVolumeOptions { Method = CrossVolumeMethod.Prismatoid, Axis = axis, Curvature = true };
            var c = CrossVolumeCalc.Run(ini, fin, o);
            var b = CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions { Method = CrossVolumeMethod.Prismatoid });
            // En recta (PK 123,042 a 151,989) la corrección no cambia nada: volumen del tramo igual con y sin
            var cr = c.Rows.Where(r => r.Pk >= 123.04 && r.Pk <= 151.99).ToList(); var br = b.Rows.Where(r => r.Pk >= 123.04 && r.Pk <= 151.99).ToList();
            Check(cr.Count > 5 && cr.Zip(br, (x, y) => Math.Abs((x.VolFill - cr[0].VolFill) - (y.VolFill - br[0].VolFill)) < 1e-6).All(t => t), "en recta, con y sin curvatura dan el mismo volumen");
            Check(Math.Abs(c.TotalFill - b.TotalFill) > 1, "en curva cambia el volumen (" + b.TotalFill + " → " + c.TotalFill + ")");
            // Diferencia con el programa de referencia (C): se informa, no se exige igualdad (la fórmula de el programa de referencia no se dedujo)
            Console.WriteLine("    curvatura: Pappus " + c.TotalCut.ToString("0.0", CultureInfo.InvariantCulture) + " / " + c.TotalFill.ToString("0.0", CultureInfo.InvariantCulture) + "  frente a el programa de referencia / 17318,589");
            Check(Throws(() => CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions { Curvature = true })), "curvatura sin eje: error");
        }
    }
}
