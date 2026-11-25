using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de crear transversales (spec 034c). Oráculos: salidas de el programa de referencia en <c>_pruebas\transversales_034c</c>.</summary>
    static partial class Program
    {
        static string T034c(string file) { return Pruebas25(Path.Combine("transversales_034c", file)); }

        static bool Has034c(string file) { return Pruebas25Dir != null && File.Exists(T034c(file)); }

        /// <summary>Compara dos .TRA: mismos PK (en orden), mismos vértices con tolerancias y mismo código. Devuelve las diferencias.</summary>
        static List<string> DiffTra034c(TraDocument got, TraDocument exp, double tolZ = 0.0015, double tolD = 0.0015, double tolPk = 0.0015)
        {
            var d = new List<string>();
            if (got.Profiles.Count != exp.Profiles.Count) d.Add("perfiles " + got.Profiles.Count + " ≠ " + exp.Profiles.Count);
            int n = Math.Min(got.Profiles.Count, exp.Profiles.Count);
            for (int i = 0; i < n && d.Count < 8; i++)
            {
                var g = got.Profiles[i]; var e = exp.Profiles[i];
                if (Math.Abs(g.Pk - e.Pk) > tolPk) { d.Add("PK[" + i + "] " + g.Pk + " ≠ " + e.Pk); continue; }
                if (g.Points.Count != e.Points.Count) { d.Add("PK " + e.Pk + ": vértices " + g.Points.Count + " ≠ " + e.Points.Count); continue; }
                for (int j = 0; j < g.Points.Count && d.Count < 8; j++)
                {
                    var a = g.Points[j]; var b = e.Points[j];
                    if (Math.Abs(a.Offset - b.Offset) > tolD || Math.Abs(a.Elevation - b.Elevation) > tolZ || (a.Layer ?? "") != (b.Layer ?? ""))
                        d.Add("PK " + e.Pk + " v" + j + ": (" + a.Offset + "; " + a.Elevation + "; " + a.Layer + ") ≠ (" + b.Offset + "; " + b.Elevation + "; " + b.Layer + ")");
                }
            }
            return d;
        }

        static void CheckTra(TraDocument got, string oracle, string what, double tolZ = 0.0015, double tolD = 0.0015)
        {
            var diff = DiffTra034c(got, TraFile.Read(T034c(oracle)), tolZ, tolD);
            Check(diff.Count == 0, what + ": " + string.Join(" | ", diff));
        }

        /// <summary>T1 (RF-1): Convertir Longitudinal frente a lon_a y lon_b.</summary>
        static void TestConvLon()
        {
            RunRoadData(() =>
            {
                if (!Has034c("lon_a.TRA")) return;
                var lon = LonFile.Read(T034c("Solera.LON"));
                CheckTra(CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 50, VertexInterval = 5, LeftWidth = 20, RightWidth = 15, LeftSlope = 10, RightSlope = -5, Singular = true }), "lon_a.TRA", "lon_a", 0.0015);
                CheckTra(CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 100, VertexInterval = 4, LeftWidth = 10, RightWidth = 7, Singular = false }), "lon_b.TRA", "lon_b");
            });
        }

        /// <summary>T2 (RF-4): Interpolar cortes frente a interp_a.</summary>
        static void TestConvInterpolate()
        {
            RunRoadData(() =>
            {
                if (!Has034c("interp_a.TRA")) return;
                var res = CrossInterpolate.Apply(TraFile.Read(T034c("interp_entrada.TRA")), new CutInterpolateOptions { PkStart = 0, PkEnd = 25, Interval = 2.5 });
                CheckTra(res, "interp_a.TRA", "interp_a");
            });
        }

        /// <summary>T3 (RF-3): Sección Sencilla frente a sec_a.</summary>
        static void TestConvSimpleSection()
        {
            RunRoadData(() =>
            {
                if (!Has034c("sec_a.TRA")) return;
                var res = CrossSimpleSection.Build(TraFile.Read(T034c("Solera8.TRA")), new SimpleSectionOptions { AxisElevation = 1233.8, LeftCant = 2, RightCant = -3, LeftPlatform = 5, RightPlatform = 4 });
                CheckTra(res, "sec_a.TRA", "sec_a");
            });
        }

        /// <summary>T4 (RF-2): Convertir Puntos frente a pun_a.</summary>
        static void TestConvPoints()
        {
            RunRoadData(() =>
            {
                if (!Has034c("pun_a.TRA")) return;
                var errs = new List<string>();
                var fmt = new PointFormat();
                var pts = PointFile.Read(T034c("Demo1.pun"), fmt, errs);
                var axis = AxisEje.Read(T034c("Eje1.EJE"));
                CheckTra(CrossFromPoints.Convert(axis, pts, new PointsConvOptions { PkStart = 0, Width = 40, Strip = 5, Interval = 20, Singular = true }), "pun_a.TRA", "pun_a");
            });
        }

        /// <summary>T5 (RF-5): Convertir Perfiles en Planta frente a planta_a.</summary>
        static void TestConvPlan()
        {
            RunRoadData(() =>
            {
                if (!Has034c("planta_a.TRA")) return;
                var axis = AxisEje.Read(T034c("Solera.EJE"));
                var sup = SupFile.Read(T034c("Solera.SUP"));
                var cuts = PlanCutsFromAxis(axis, new[] { 5.0, 10.0, 17.3, 30.0 });
                var got = CrossFromPlan.Convert(axis, sup, cuts, new PlanConvOptions { Skewed = true });
                var exp = TraFile.Read(T034c("planta_a.TRA"));
                var expN = new TraDocument(); expN.Profiles.AddRange(exp.Profiles.Where(p => Math.Abs(p.Pk - 11.5) > 1e-6)); // la esviada se comprueba por propiedades (coordenadas de la línea no conservadas)
                // el PK 30 se dibujó a mano (no exactamente normal): offsets a 10 cm y cotas a 5 cm; los demás, ±1,5 mm
                var strictG = new TraDocument(); strictG.Profiles.AddRange(got.Profiles.Where(p => p.Pk < 29));
                var strictE = new TraDocument(); strictE.Profiles.AddRange(expN.Profiles.Where(p => p.Pk < 29));
                var looseG = new TraDocument(); looseG.Profiles.AddRange(got.Profiles.Where(p => p.Pk > 29));
                var looseE = new TraDocument(); looseE.Profiles.AddRange(expN.Profiles.Where(p => p.Pk > 29));
                var diff = DiffTra034c(strictG, strictE);
                diff.AddRange(DiffTra034c(looseG, looseE, 0.05, 0.1));
                Check(diff.Count == 0, "planta_a (4 cortes normales; PK 17,3 → 17,5): " + string.Join(" | ", diff));
            });
        }

        /// <summary>Líneas normales al eje de 30 m a cada lado en los PK dados (como las dibujadas para planta_a).</summary>
        static List<PlanCut> PlanCutsFromAxis(PlanAxis axis, double[] pks, double half = 30)
        {
            var l = new List<PlanCut>();
            foreach (double pk in pks)
            {
                var ap = AxisQuery.PointAt(axis, pk);
                double az = AxisMath.GonToRad(ap.Azimuth);
                double nx = -Math.Cos(az), ny = Math.Sin(az); // izquierda
                l.Add(new PlanCut { X1 = ap.X + nx * half, Y1 = ap.Y + ny * half, X2 = ap.X - nx * half, Y2 = ap.Y - ny * half });
            }
            return l;
        }
    }
}
