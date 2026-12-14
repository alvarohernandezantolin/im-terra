using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 063b (Transversales ▸ lo que falta del menú) con los oráculos de el programa de referencia de ITCP_PRUEBAS25\transversales_063b\ (§83):
        // t03 Convertir Cortes (vértices de los cortes tomados del DXF t03_cortes.dxf), t02 Proyectar Puntos en Planta, t01 Añadir Perfiles y Solera8.TRA.

        static string Pr063b(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "transversales_063b", name); }
        static bool Have063b(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr063b(n))); }

        /// <summary>Los cortes que dibujó el programa de referencia (DXF t03_cortes.dxf): PK, índice del eje y vértices; los números de punto son los de puntos_cortes.txt.</summary>
        static List<CrossCut> Cuts063b()
        {
            return new List<CrossCut>
            {
                new CrossCut { Pk = 60, AxisIndex = 2, Names = new List<string> { "6", "7", "8", "9", "10" }, Vertices = new List<XYZ> {
                    new XYZ(468420.274, 4169298.598, 1229.8), new XYZ(468424.103, 4169297.438, 1230.2), new XYZ(468427.931, 4169296.279, 1230.9),
                    new XYZ(468431.759, 4169295.12, 1231.0), new XYZ(468435.588, 4169293.961, 1231.4) } },
                new CrossCut { Pk = 80, AxisIndex = 2, Names = new List<string> { "11", "12", "13", "14", "15" }, Vertices = new List<XYZ> {
                    new XYZ(468429.009, 4169318.606, 1230.0), new XYZ(468432.462, 4169316.586, 1230.4), new XYZ(468435.915, 4169314.566, 1231.1),
                    new XYZ(468439.367, 4169312.547, 1231.2), new XYZ(468442.82, 4169310.527, 1231.6) } }
            };
        }

        static void TestCutsToTra063b()
        {
            if (!Have063b("t03_convertir_cortes.TRA")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\transversales_063b)"); return; }
            var warn = new List<string>();
            var sections = CrossCuts.ToSections(Cuts063b(), null, warn);
            string text = CrossCuts.ToTraText(sections);
            byte[] want = File.ReadAllBytes(Pr063b("t03_convertir_cortes.TRA")), got = Encoding.ASCII.GetBytes(text);
            int diff = 0; while (diff < Math.Min(want.Length, got.Length) && want[diff] == got[diff]) diff++;
            Check(want.SequenceEqual(got), "distinto en el byte " + diff + ":\n" + text);
            Check(warn.Count == 0, "sin avisos: " + string.Join("; ", warn));
            var back = TraFile.Parse(text, "x.TRA");
            Check(back.Profiles.Count == 2 && back.Profiles[0].Points.Count == 5 && back.Issues.Count == 0, "TraFile lo lee: " + back.Profiles.Count + " perfiles, " + back.Issues.Count + " avisos");
            // Orden por PK aunque los cortes vengan al revés
            var rev = CrossCuts.ToSections(Cuts063b().AsEnumerable().Reverse().ToList(), null, new List<string>());
            Check(rev[0].Pk == 60 && rev[1].Pk == 80, "ordenado por PK");
        }

        static void TestCutsReject063b()
        {
            // El corte del PK 40 de t03: empieza en el punto del eje (3), va al 2, vuelve al 3 y sigue al 4 y al 5 (el programa de referencia no lo convirtió)
            var bad = new CrossCut { Pk = 40, AxisIndex = 0, Vertices = new List<XYZ> {
                new XYZ(468423.681, 4169276.746, 1230.7), new XYZ(468419.755, 4169277.511, 1230.0), new XYZ(468423.681, 4169276.746, 1230.7),
                new XYZ(468427.608, 4169275.982, 1230.8), new XYZ(468431.534, 4169275.218, 1231.2) } };
            var warn = new List<string>();
            var s = CrossCuts.ToSections(new List<CrossCut> { bad }, null, warn);
            Check(s.Count == 0 && warn.Count == 1 && warn[0].Contains("40"), "corte que vuelve atrás: rechazado con aviso: " + string.Join("; ", warn));
            var one = new CrossCut { Pk = 50, AxisIndex = 0, Vertices = new List<XYZ> { new XYZ(0, 0, 1) } };
            var noAxis = new CrossCut { Pk = 55, AxisIndex = 7, Vertices = new List<XYZ> { new XYZ(0, 0, 1), new XYZ(1, 0, 1) } };
            warn.Clear();
            Check(CrossCuts.ToSections(new List<CrossCut> { one, noAxis }, null, warn).Count == 0 && warn.Count == 2, "un punto o sin eje: rechazados");
            // Sentido: con el eje hacia el norte (0 gon), el corte debe ir de oeste a este; dibujado al revés se invierte y se avisa (P-1)
            var westEast = new CrossCut { Pk = 10, AxisIndex = 1, Names = new List<string> { "1", "2", "3" }, Vertices = new List<XYZ> { new XYZ(-5, 0, 1), new XYZ(0, 0, 2), new XYZ(5, 0, 3) } };
            var eastWest = new CrossCut { Pk = 10, AxisIndex = 1, Names = new List<string> { "3", "2", "1" }, Vertices = new List<XYZ> { new XYZ(5, 0, 3), new XYZ(0, 0, 2), new XYZ(-5, 0, 1) } };
            warn.Clear();
            var a = CrossCuts.ToSections(new List<CrossCut> { westEast }, (pk) => 0.0, warn);
            var b = CrossCuts.ToSections(new List<CrossCut> { eastWest }, (pk) => 0.0, warn);
            Check(CrossCuts.ToTraText(a) == CrossCuts.ToTraText(b) && warn.Count == 1 && a[0].Points[0].Offset == -5, "de derecha a izquierda: invertido con aviso: " + CrossCuts.ToTraText(b));
        }

        static void TestCrossProperties063b()
        {
            if (!Have063b("Solera8.TRA")) { Console.WriteLine("       (omitida: falta Solera8.TRA)"); return; }
            var p = CrossProperties.Of(TraFile.Read(Pr063b("Solera8.TRA")));
            Check(p.PkStart == 0 && p.PkEnd == 25 && p.Count == 7, "PK y cortes: " + p.PkStart + " " + p.PkEnd + " " + p.Count);
            // el programa de referencia da 1233,023 / 1234,342 / 1233,682: la media es (mín + máx)/2, pero deja fuera el último perfil (PK 25, máxima 1234,372); aquí se usan todos
            Check(Near(p.ZMin, 1233.023, 1e-9) && Near(p.ZMax, 1234.372, 1e-9) && Near(p.ZMean, (1233.023 + 1234.372) / 2, 1e-9), "cotas " + p.ZMin + " " + p.ZMax + " " + p.ZMean);
            var doc = TraFile.Read(Pr063b("Solera8.TRA")); doc.Profiles.RemoveAt(doc.Profiles.Count - 1);
            var q = CrossProperties.Of(doc);
            Check(q.ZMin.ToString("0.000", Inv063) == "1233.023" && q.ZMax.ToString("0.000", Inv063) == "1234.342" && Near(q.ZMean, 1233.6825, 1e-9), "sin el último perfil, los valores de el programa de referencia (su 1233,682 es 1233,6825 redondeado a la baja): " + q.ZMax + " " + q.ZMean);
            Check(p.EjePath.EndsWith("Solera.EJE") && p.SurfacePath.EndsWith("Solera.SUP"), "cabecera: " + p.EjePath + " · " + p.SurfacePath);
            Check(p.Rows().Count >= 8, "filas del cuadro");
        }

        /// <summary>El perfil del PK 5 de la matriz que dibujó el programa de referencia (t01/t02): eje en X 468318,0356, Y 4169596,5552, cota 1234,088, escala 1.</summary>
        static DrawnProfile Pk5063b() { return new DrawnProfile { Number = 2, Pk = 5, AxisX = 468318.0356024159, AxisY = 4169596.555190038, AxisZ = 1234.088, Scale = 1 }; }

        static void TestCrossAdd063b()
        {
            if (!Have063b("Solera8b.TRA")) { Console.WriteLine("       (omitida: falta Solera8b.TRA)"); return; }
            var p5 = Pk5063b();
            var warn = new List<string>();
            var lines = CrossAddPlan.Build(new List<DrawnProfile> { p5 }, TraFile.Read(Pr063b("Solera8b.TRA")), 0.001, warn);
            Check(lines.Count == 1 && lines[0].Points.Count == 16, "una polilínea de 16 vértices: " + lines.Count + " " + (lines.Count > 0 ? lines[0].Points.Count : 0));
            if (lines.Count == 1)
            {
                // Tres vértices de la polilínea que dibujó el programa de referencia en ese perfil (t01_anadir.dxf, capa PERTRAN-TRANS)
                var want = new[] { new XYZ(468314.6906, 4169595.9522, 0), new XYZ(468318.0356, 4169596.0552, 0), new XYZ(468323.6836, 4169595.4812, 0) };
                var got = new[] { lines[0].Points[0], lines[0].Points[8], lines[0].Points[15] };
                Check(want.Zip(got, (w, g) => Math.Abs(w.X - g.X) < 2e-4 && Math.Abs(w.Y - g.Y) < 2e-4).All(b => b), "vértices como el programa de referencia: " + string.Join(" ", got.Select(g => g.ToString())));
            }
            Check(warn.Count == 1 && warn[0].Contains("6"), "los 6 PK que no están en la matriz, avisados: " + string.Join("; ", warn));
        }

        static void TestCrossPlanPoints063b()
        {
            if (!Have063b("Solera.EJE", "t02_proyectar_planta.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\transversales_063b)"); return; }
            var axis = AxisEje.Read(Pr063b("Solera.EJE"));
            var p5 = Pk5063b();
            var picks = new[] { new XYZ(468315.4186024159, 4169596.451190038, 0), new XYZ(468322.3001024159, 4169596.198190037, 0) };
            var rows = picks.Select(q => CrossProjectPlan.Point(axis, p5, q.X, q.Y)).ToList();
            var cells = CrossProjectPlan.ToTable(rows).Format(false);
            var want = File.ReadAllLines(Pr063b("t02_proyectar_planta.txt")).Select(l => l.Trim()).Where(l => l.Length > 0 && char.IsDigit(l[0]))
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ToList();
            Check(want.Count == 2, "dos filas en el oráculo");
            for (int i = 0; i < Math.Min(2, want.Count); i++)
                Check(cells[i].SequenceEqual(want[i]), "fila " + i + ": " + string.Join(" ", cells[i]) + " en lugar de " + string.Join(" ", want[i]));
        }
    }
}
