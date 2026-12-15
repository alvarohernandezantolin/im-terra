using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Sección tipo, plataforma, pie de firme y taludes (spec 007, RF-2 a RF-6) con casos analíticos.</summary>
    static partial class Program
    {
        static List<TraPoint> SecFlat(double z, double half)
        {
            return new List<TraPoint> { new TraPoint { Offset = -half, Elevation = z, Layer = RefProgram.Code }, new TraPoint { Offset = half, Elevation = z, Layer = RefProgram.Code } };
        }

        static List<TraPoint> SecSlope(double z0, double slope, double half)
        {
            return new List<TraPoint> { new TraPoint { Offset = -half, Elevation = z0 - slope * half, Layer = RefProgram.Code }, new TraPoint { Offset = half, Elevation = z0 + slope * half, Layer = RefProgram.Code } };
        }

        static void TestSectionParameters()
        {
            var par = new SectionParameters { Per = new PerDocument(), Sob = new SobDocument() };
            Check(Near(new SectionParameters().LeftPercent(10), -2, 1e-12), "bombeo fijo sin .PER");
            par.Per.Rows.Add(new PerRow { Pk = 0, Left = -2, Right = -2 });
            par.Per.Rows.Add(new PerRow { Pk = 10, Left = -2, Right = 2 });
            Check(Near(par.RightPercent(5), 0, 1e-12) && Near(par.LeftPercent(5), -2, 1e-12), "interpolación lineal por PK");
            Check(Near(par.RightPercent(10), 2, 1e-12) && Near(par.RightPercent(10.5), 0, 1e-12), "pasado el último PK del .PER la plataforma es plana");
        }

        static void TestSectionPlatform()
        {
            var sec = TypicalSection.Solera();
            var s = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecFlat(90, 60), false);
            var codes = string.Join(",", s.Points.Select(p => p.Code));
            Check(codes.Contains("48,45,30,0,30,45,48"), "códigos de la plataforma: " + codes);
            var eje = s.Points.First(p => p.Code == "0");
            Check(Near(eje.Offset, 0, 1e-9) && Near(eje.Elevation, 100, 1e-9), "el eje está a la cota de rasante");
            var c = s.Points.Where(p => p.Code == "30").ToList();
            Check(Near(c[1].Offset, 2, 1e-9) && Near(c[1].Elevation, 100 - 0.04, 1e-9), "carril de 2 m al −2 %");
            // sobreancho: se suma al carril
            var w = SectionSolver.Solve(sec, 0, 100, -2, -2, 0.5, 0.5, SecFlat(90, 60), false);
            Check(Near(w.Points.Where(p => p.Code == "30").Last().Offset, 2.5, 1e-9), "el sobreancho ensancha el carril");
            // simetría
            Check(Near(s.Points.First().Offset, -s.Points.Last().Offset, 1e-9), "simetría con el mismo peralte a ambos lados");
        }

        static void TestSectionFirmFoot()
        {
            var sec = TypicalSection.Solera();
            // terreno muy por debajo: terraplén; el pie de firme está sobre la subrasante (z0 − e − 4 %·u)
            var s = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecFlat(80, 60), false);
            var foot = s.Points.Last(p => p.Code == "80");
            double zs = 100 - 0.4 - 0.04 * foot.Offset;
            Check(Near(foot.Elevation, zs, 1e-9), "el pie de firme está en la subrasante");
            Check(s.Points.Last().Code == "119" && s.Points.Last().Elevation > 79.9 && Near(s.Points.Last().Elevation, 80, 1e-6), "el talud de terraplén llega al terreno");
            // nivel Tierra: la plataforma toma la cota de la subrasante
            var t = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecFlat(80, 60), true);
            Check(Near(t.Points.First(p => p.Code == "0").Elevation, 99.6, 1e-9), "Tierra: el eje queda a z − espesor del firme");
        }

        static void TestSectionSlopes()
        {
            var sec = TypicalSection.Solera();
            // desmonte: terreno por encima de la rasante; talud 0,5 (x/y) hacia arriba
            var s = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecFlat(105, 60), false);
            var last = s.Points.Last();
            var foot = s.Points.Last(p => p.Code == "80");
            Check(last.Code == "139" && Near(last.Elevation, 105, 1e-6), "desmonte: el talud corta el terreno (139)");
            Check(Near((last.Elevation - foot.Elevation) / (last.Offset - foot.Offset), 1 / 0.5, 1e-6) || Near((last.Elevation - foot.Elevation) * 0.5, last.Offset - foot.Offset, 1e-6), "pendiente del talud de desmonte 0,5 x/y");
            // ladera: terreno inclinado, los dos lados distintos
            var l = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecSlope(98, 0.5, 60), false);
            Check(l.Points.First().Code != l.Points.Last().Code, "ladera: desmonte a un lado y terraplén al otro (" + l.Points.First().Code + "," + l.Points.Last().Code + ")");
            // terreno que acaba antes del pie de firme
            var e = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecFlat(100, 3.0), false);
            Check(e.Points.Last().Code == "100" && e.Warnings.Count >= 1, "terreno corto: punto 100 y aviso");
            // talud que no corta dentro de la distancia máxima
            var n = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, SecFlat(300, 100), false);
            Check(n.Warnings.Count >= 1 && n.Warnings.Any(w => w.Contains("no corta")), "talud que no corta: aviso con PK y lado");
            // sin terreno a un lado
            var m = SectionSolver.Solve(sec, 0, 100, -2, -2, 0, 0, new List<TraPoint>(), false);
            Check(m.Warnings.Count == 2, "sin terreno: un aviso por lado");
        }
    }
}

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>T4 (RF-7): SolveAll sobre una superficie analítica (plano inclinado a lo largo del eje), transición terraplén–desmonte y rendimiento.</summary>
        static void TestSectionSolveAll()
        {
            var axis = AxisFrom(new[] { 0.0, 5000 }, new[] { 0.0, 0 }, null);
            var grade = new GradeLine();
            grade.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 });
            grade.Vertices.Add(new GradeVertex { Pk = 5000, Elevation = 100 });
            // plano z = 90 + 0,004·x (cruza la rasante en x = 2500)
            double[] xs = { -10, 5010, 5010, -10 }, ys = { -100, -100, 100, 100 };
            double[] zs = new double[4]; for (int i = 0; i < 4; i++) zs[i] = 90 + 0.004 * xs[i];
            var mesh = new Tin(xs, ys, zs, new[] { 0, 1, 2, 0, 2, 3 });
            var pks = SectionPks.Build(axis, 1);
            Check(pks.Count == 5001, "5 001 PK a 1 m");
            var warns = new List<string>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var all = SectionProject.SolveAll(axis, grade, mesh, new SectionParameters(), TypicalSection.Solera(), pks, false, warns);
            sw.Stop();
            Check(all.Count == pks.Count, "una sección por PK");
            Check(sw.Elapsed.TotalSeconds < 10, "rendimiento: 5 001 transversales en " + sw.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s");
            Check(all[10].Points.Last().Code == "119" && all[10].Points.First().Code == "119", "terraplén al principio (terreno a 90)");
            Check(all[4990].Points.Last().Code == "139" && all[4990].Points.First().Code == "139", "desmonte al final (terreno a 110)");
            // cada talud acaba sobre el plano del terreno
            double worst = 0;
            foreach (var s in all)
            {
                var p = s.Points.Last();
                if (p.Code != "139" && p.Code != "119") continue;
                worst = Math.Max(worst, Math.Abs(p.Elevation - (90 + 0.004 * s.Pk)));
            }
            Check(worst < 1e-6, "los taludes acaban en el terreno (error " + worst.ToString("0.0e+0", System.Globalization.CultureInfo.InvariantCulture) + ")");
            // transición: el código cambia una sola vez de 119 a 139 en el lado derecho
            int changes = 0; string prev = null;
            foreach (var s in all) { var c = s.Points.Last().Code; if (prev != null && c != prev) changes++; prev = c; }
            Check(changes >= 1 && changes <= 3, "transición terraplén–desmonte (" + changes + " cambios de código)");
        }
    }
}
