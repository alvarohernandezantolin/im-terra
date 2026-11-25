using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación por perfiles: taludes, límites, intervalos y casos límite con casos construidos (spec 036, RF-5, RF-6; sin oráculo de el programa de referencia).</summary>
    static partial class Program
    {
        static List<TraPoint> VP(params object[] v)
        {
            var l = new List<TraPoint>();
            for (int i = 0; i < v.Length; i += 2)
            {
                string code = "";
                if (i + 2 < v.Length && v[i + 2] is string) { code = (string)v[i + 2]; }
                l.Add(new TraPoint { Offset = Convert.ToDouble(v[i]), Elevation = Convert.ToDouble(v[i + 1]), Layer = code });
                if (code.Length > 0) i++;
            }
            return l;
        }

        static double VF(List<TraPoint> a, List<TraPoint> b, CrossVolumeOptions o, double[] lim = null) { return CrossVolumeSection.Compute(a, b, o, lim).Fill; }
        static double VC(List<TraPoint> a, List<TraPoint> b, CrossVolumeOptions o) { return CrossVolumeSection.Compute(a, b, o).Cut; }

        /// <summary>T1.2 (RF-5): taludes verticales, de desmonte y terraplén, prolongar extremos y código de corte.</summary>
        static void TestCrossVolumeSlopes()
        {
            var ini = VP(-10, 100, 10, 100);
            var up = VP(-5, 102, 5, 102);        // final más estrecho y por encima: terraplén
            var down = VP(-5, 98, 5, 98);        // final más estrecho y por debajo: desmonte
            var v = new CrossVolumeOptions();
            Check(Math.Abs(VF(ini, up, v) - 20) < 1e-9 && VC(ini, down, v) > 19.99 && VC(ini, down, v) < 20.01, "taludes verticales: solo la zona común");
            var s = new CrossVolumeOptions { VerticalSlopes = false };
            Check(Math.Abs(VF(ini, up, s) - 26) < 1e-6, "talud de terraplén 1,5: dos triángulos de 3 a los lados: " + VF(ini, up, s));
            Check(Math.Abs(VC(ini, down, s) - (20 + 2 * 0.5 * (2 * 0.667) * 2)) < 1e-6, "talud de desmonte 0,667: " + VC(ini, down, s));
            // el rayo no corta al perfil largo: se cierra en vertical en su extremo
            var narrow = VP(-6, 100, 6, 100);
            Check(Math.Abs(VF(narrow, up, s) - (20 + 2 * (2 + 2 - 1 / 1.5) / 2)) < 1e-6, "sin cruce: vertical en el extremo del largo: " + VF(narrow, up, s));
            // prolongar extremos: el perfil largo sigue con su último tramo
            var e = new CrossVolumeOptions { VerticalSlopes = false, ExtendEnds = true };
            Check(Math.Abs(VF(narrow, up, e) - 26) < 1e-6, "prolongar extremos: corta fuera del perfil largo (" + VF(narrow, up, e) + ")");
            // código de corte: se completa hasta el vértice con ese código
            var ini2 = VP(-5, 100, 5, 100, 8, 99, "TALUD", 10, 98);
            var fin2 = VP(-5, 102, 5, 102);
            var c = new CrossVolumeOptions { VerticalSlopes = false, CutCode = "TALUD" };
            Check(Math.Abs(VF(ini2, fin2, c) - 23) < 1e-6, "código de corte: triángulo hasta el vértice TALUD (" + VF(ini2, fin2, c) + ")");
            c.CutCode = "NO";
            Check(VF(ini2, fin2, c) > 20, "código inexistente: se usa el talud");
            // perfiles iguales de ancho: los taludes no cambian nada
            Check(Math.Abs(VF(VP(-5, 100, 5, 100), up, s) - 20) < 1e-9, "mismo ancho: sin taludes");
            // simetría: perfil corto a un solo lado
            var one = VP(-5, 102, 8, 102);
            Check(VF(VP(-5, 100, 8, 100), one, s) == 26 && VF(ini, VP(-10, 102, 5, 102), s) > 26, "un solo lado");
            // límites de las fronteras
            Check(Math.Abs(VF(ini, up, v, new[] { -2.0, 3.0 }) - 10) < 1e-9, "fronteras: solo entre −2 y 3");
            Check(VF(ini, up, v, new[] { 6.0, 9.0 }) == 0, "fronteras fuera de la zona común: nada");
            // superficie mínima por tramo, tierra vegetal y degenerados
            Check(VF(ini, VP(-5, 100.01, 5, 100.01), v) == 0 && VF(ini, VP(-5, 100.01, 5, 100.01), new CrossVolumeOptions { MinArea = 0 }) > 0.09, "superficie mínima: 10 × 0,01 = 0,1 < 0,2 se descarta; con 0 no");
            Check(Math.Abs(VF(ini, VP(-5, 100.2, 5, 100.2), new CrossVolumeOptions { VegThickness = 0.1 }) - 10 * 0.3) < 1e-9, "tierra vegetal 0,1 rebaja el inicial");
            Check(CrossVolumeSection.Compute(VP(0, 100), up, v).Fill == 0 && CrossVolumeSection.Compute(VP(20, 100, 30, 100), up, v).Fill == 0, "un vértice o sin zona común: sin área");
            var cr = VP(-5, 98, 5, 102);         // cruza el inicial en el centro
            var x = CrossVolumeSection.Compute(ini, cr, v);
            Check(Math.Abs(x.Cut - 5) < 1e-9 && Math.Abs(x.Fill - 5) < 1e-9, "cruce: dos triángulos de 5");
            Check(Math.Abs(x.FillCentroid - 10.0 / 3) < 1e-9 && Math.Abs(x.CutCentroid + 10.0 / 3) < 1e-9, "centroides de los triángulos: " + x.FillCentroid + " / " + x.CutCentroid);
        }

        static TraDocument RectDoc(double z, params double[] pks)
        {
            var d = new TraDocument();
            foreach (double pk in pks) { var p = new TraProfile { Pk = pk }; p.Points.Add(new TraPoint { Offset = -5, Elevation = z }); p.Points.Add(new TraPoint { Offset = 5, Elevation = z }); d.Profiles.Add(p); }
            return d;
        }

        /// <summary>T2.1 (RF-2, RF-4, RF-6): intervalos, exclusiones, partida, avisos y errores.</summary>
        static void TestCrossVolumeCalcLimits()
        {
            var a = RectDoc(100, 0, 10, 20, 30); var b = RectDoc(102, 0, 10, 20, 30);
            var r = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions());
            Check(r.Rows.Count == 4 && Math.Abs(r.TotalFill - 600) < 1e-9 && r.TotalCut == 0 && Math.Abs(r.Net + 600) < 1e-9 && r.Warnings.Count == 0, "rectángulos: 20 m² × 30 m = 600");
            Check(Math.Abs(CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { Method = CrossVolumeMethod.Prismatoid }).TotalFill - 600) < 1e-9, "prismatoide con áreas iguales = áreas medias");
            var p = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { PkStart = 10, PkEnd = 20 });
            Check(p.Rows.Count == 2 && Math.Abs(p.TotalFill - 200) < 1e-9, "intervalo de P.K. 10 a 20");
            var ex = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { ExcludedPks = new HashSet<double> { 20 } });
            Check(ex.Rows.Count == 3 && Math.Abs(ex.TotalFill - 200) < 1e-9, "P.K. 20 excluido: no se cubica el intervalo 10 a 30: " + ex.TotalFill);
            var st = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { FillStart = 1000, CutStart = 5, VegStart = 7, CutFactor = 2, FillFactor = 0.5 });
            Check(Math.Abs(st.TotalFill - 1300) < 1e-9 && st.TotalCut == 5 && st.TotalVeg == 7, "volúmenes de partida y factor de terraplén 0,5: " + st.TotalFill);
            var vg = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { VegThickness = 0.5 });
            Check(Math.Abs(vg.TotalVeg - 10 * 0.5 * 30) < 1e-9 && Math.Abs(vg.ClearedArea - 300) < 1e-9, "tierra vegetal: anchura 10 × 0,5 × 30 m");
            var lim = CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { Limits = pk => pk < 15 ? new[] { -1.0, 1.0 } : null });
            Check(Math.Abs(lim.Rows[0].SupFill - 4) < 1e-9 && Math.Abs(lim.Rows[3].SupFill - 20) < 1e-9, "las fronteras dependen del P.K.");
            // P.K. no comunes: aviso
            var c = RectDoc(102, 0, 10, 25, 30);
            var w = CrossVolumeCalc.Run(a, c, new CrossVolumeOptions());
            Check(w.Rows.Count == 3 && w.Warnings.Any(t => t.Contains("no cubicables")), "P.K. sin pareja: aviso de zonas no cubicables");
            Check(CrossVolumeCalc.Run(a, RectDoc(102, 100), new CrossVolumeOptions()).Rows.Count == 0, "sin P.K. comunes: sin filas y con aviso");
            Check(CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { PkStart = 500 }).Warnings.Count == 1, "intervalo vacío: aviso");
            Check(Throws(() => CrossVolumeCalc.Run(null, b, new CrossVolumeOptions())) && Throws(() => CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { PkStart = 20, PkEnd = 10 })) && Throws(() => CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { MinArea = -1 }))
                && Throws(() => CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { VerticalSlopes = false, CutSlope = 0 })), "errores de las opciones");
            Check(Math.Abs(CrossVolumeCalc.Run(a, b, new CrossVolumeOptions { FillFactor = 0 }).TotalFill) < 1e-12, "factor 0");
            // un solo P.K.
            var one = CrossVolumeCalc.Run(RectDoc(100, 5), RectDoc(102, 5), new CrossVolumeOptions());
            Check(one.Rows.Count == 1 && one.TotalFill == 0 && Math.Abs(one.Rows[0].SupFill - 20) < 1e-9, "un solo P.K.: superficie y volumen 0");
            // rendimiento: 200 P.K. de 50 vértices
            var big1 = new TraDocument(); var big2 = new TraDocument();
            for (int i = 0; i < 200; i++)
            {
                var p1 = new TraProfile { Pk = i * 5 }; var p2 = new TraProfile { Pk = i * 5 };
                for (int k = 0; k < 50; k++) { double x = -50 + k * 100.0 / 49; p1.Points.Add(new TraPoint { Offset = x, Elevation = 100 + Math.Sin(x / 7 + i) }); p2.Points.Add(new TraPoint { Offset = x + 0.01, Elevation = 100 + Math.Cos(x / 5) }); }
                big1.Profiles.Add(p1); big2.Profiles.Add(p2);
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = CrossVolumeCalc.Run(big1, big2, new CrossVolumeOptions());
            Check(big.Rows.Count == 200 && sw.ElapsedMilliseconds < 500, "200 P.K. de 50 vértices en " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
