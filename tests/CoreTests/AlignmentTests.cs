using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Alineaciones tipadas del eje (spec 006d): análisis del oráculo de el programa de referencia (Ejemplo13\resultados\Eje1.EJE) y su recálculo.</summary>
    static partial class Program
    {
        static string AlignOraclePath { get { return Ex25(@"Ejemplo13\resultados\Eje1.EJE"); } }

        static double[] AlignFields(EjeAlignment a)
        {
            return a.RawLine.Split('\t').Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        }

        static double Dist2(double x1, double y1, double x2, double y2) { return Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2)); }

        /// <summary>Distancia de un punto a la recta que contiene al elemento recta (azimut en gon).</summary>
        static double DistToLine(AxisElement line, double x, double y)
        {
            double a = AxisMath.GonToRad(line.Azimuth);
            return Math.Abs((x - line.X) * Math.Cos(a) - (y - line.Y) * Math.Sin(a));
        }

        /// <summary>T0 (análisis del oráculo): los 9 registros del bloque de Ejemplo13\resultados\Eje1.EJE se corresponden con los 13 elementos del eje según el modelo del plan.</summary>
        static void TestAlignmentOracleModel()
        {
            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(AlignOraclePath);
            var ax = AxisEje.Read(AlignOraclePath);
            var al = doc.Alignments.Where(a => a.Code > 0).Select(AlignFields).ToList();
            Check(al.Count == 9 && ax.Elements.Count == 13, "9 alineaciones y 13 elementos: " + al.Count + "/" + ax.Elements.Count);
            var E = ax.Elements;
            double cx, cy;

            // fijas con arco: la circunferencia por P1 y P2 con el radio del registro es la del arco del eje (alineaciones 1, 5 y 7)
            foreach (var t in new[] { new[] { 0, 0 }, new[] { 4, 7 }, new[] { 6, 9 } })
            {
                var f = al[t[0]]; var arc = E[t[1]];
                arc.Center(out cx, out cy);
                Check(Near(Dist2(f[1], f[2], cx, cy), Math.Abs(f[5]), 2e-3) && Near(Dist2(f[3], f[4], cx, cy), Math.Abs(f[5]), 2e-3) && Near(Math.Abs(arc.Radius), Math.Abs(f[5]), 1e-6) && Math.Sign(arc.Radius) == Math.Sign(f[5]),
                    "fija " + (t[0] + 1) + ": P1 y P2 sobre la circunferencia del arco (R " + f[5] + ")");
            }
            // fijas rectas: P1 y P2 sobre la recta del eje y con su azimut (alineaciones 2, 4 y 9)
            foreach (var t in new[] { new[] { 1, 2 }, new[] { 3, 5 }, new[] { 8, 12 } })
            {
                var f = al[t[0]]; var ln = E[t[1]];
                Check(DistToLine(ln, f[1], f[2]) < 5e-3 && DistToLine(ln, f[3], f[4]) < 5e-3 && Near(AxisMath.DiffGon(AxisMath.AzimuthGon(f[3] - f[1], f[4] - f[2]), ln.Azimuth), 0, 2e-3),
                    "fija " + (t[0] + 1) + ": recta por P1 y P2 (azimut " + ln.Azimuth.ToString("0.0000", CultureInfo.InvariantCulture) + ")");
            }
            // giratorias: el arco pasa por el punto de paso, es tangente a la anterior y su clotoide de salida tiene el A2 del registro
            var g1 = al[2]; var a3 = E[3];
            a3.Center(out cx, out cy);
            Check(Near(Dist2(g1[1], g1[2], cx, cy), 45, 2e-3), "giratoria 3: pasa por el punto de paso (R 45)");
            Check(DistToLine(E[2], a3.X, a3.Y) < 1e-6 && Near(AxisMath.DiffGon(E[2].Azimuth, a3.Azimuth), 0, 1e-6), "giratoria 3: arranca tangente a la recta anterior");
            Check(Near(E[4].ClothoidA, g1[5], 1e-3) && Near(E[4].ClothoidA, 48.31957241, 1e-6), "giratoria 3: A2 del eje = " + E[4].ClothoidA);
            var g2 = al[7]; var a10 = E[10];
            a10.Center(out cx, out cy);
            double c9x, c9y; E[9].Center(out c9x, out c9y);
            Check(Near(Dist2(g2[1], g2[2], cx, cy), 40, 2e-3), "giratoria 8: pasa por el punto de paso (R −40)");
            Check(Near(Dist2(cx, cy, c9x, c9y), 139.85340703 + 40, 2e-3), "giratoria 8: tangente exterior a la circunferencia anterior (radios de signo contrario)");
            Check(Near(E[11].ClothoidA, g2[5], 1e-3), "giratoria 8: A2 del eje = " + E[11].ClothoidA);
            // móvil: circunferencia de radio 400 tangente a las circunferencias de la fija anterior (exterior) y de la siguiente (interior)
            double c7x, c7y, c8x, c8y; E[7].Center(out c7x, out c7y); E[8].Center(out c8x, out c8y);
            Check(Near(Dist2(c8x, c8y, c7x, c7y), 400 + 97.72738811, 2e-3), "móvil: tangente exterior a la circunferencia de la fija 5");
            Check(Near(Dist2(c8x, c8y, c9x, c9y), 400 - 139.85340703, 2e-3), "móvil: tangente interior a la circunferencia de la fija 7");
            // longitudes de las clotoides: L = A²/R
            foreach (int k in new[] { 1, 4, 6, 11 })
                Check(Near(E[k].Length, E[k].ClothoidA * E[k].ClothoidA / Math.Abs(E[k].Radius), 2e-3), "clotoide " + k + ": L = A²/R");
        }

        /// <summary>T0/T4 (RF-5): recalcular las 9 alineaciones reproduce los 14 nodos del original y del recálculo de el programa de referencia a 5 mm y 1e-4 gon.</summary>
        static void TestAlignmentRecalc()
        {
            if (Skip25 || !File.Exists(AlignOraclePath)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(AlignOraclePath);
            var al = AlignmentLines.Parse(doc.Alignments);
            var res = AlignmentSolver.Solve(al, 0);
            ClotNodesMatch(res.ToNodes(), doc, "recálculo frente a Ejemplo13/Eje1.EJE", 5e-3, 1e-4);
            if (Pruebas25Dir != null)
                ClotNodesMatch(res.ToNodes(), EjeFile.Read(Pruebas25("Eje1_recalculado.EJE")), "recálculo frente a Eje1_recalculado.EJE de el programa de referencia", 5e-3, 1e-4);
        }
    }
}
