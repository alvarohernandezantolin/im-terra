using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Carpeta del repositorio (la que contiene deploy\PackageContents.xml), subiendo desde la del ejecutable; null si no está.</summary>
        static string RepoRoot()
        {
            for (var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "deploy", "PackageContents.xml"))) return d.FullName;
            return null;
        }

        static int[] Series(string r)
        {
            var p = (r ?? "").TrimStart('R').Split('.');
            return new[] { int.Parse(p[0]), int.Parse(p[1]) };
        }

        /// <summary>
        /// deploy\PackageContents.xml: AutoCAD 2018-2024 carga Contents\IMTerra.dll, 2025-2026 Contents\2025 y 2027 Contents\2027,
        /// sin huecos ni solapes entre R22.0 y R26.0 (spec 013, RF-5).
        /// </summary>
        static void TestPackageContents()
        {
            string root = RepoRoot();
            Check(root != null, "deploy\\PackageContents.xml encontrado subiendo desde el ejecutable");
            var doc = XDocument.Load(Path.Combine(root, "deploy", "PackageContents.xml"));
            var app = doc.Root;
            var general = app.Element("RuntimeRequirements");
            Check(general != null && (string)general.Attribute("SeriesMin") == "R22.0" && (string)general.Attribute("SeriesMax") == "R26.0",
                "requisito general R22.0-R26.0 (es " + (string)general?.Attribute("SeriesMin") + "-" + (string)general?.Attribute("SeriesMax") + ")");

            var comps = app.Elements("Components").Select(c => new
            {
                Min = (string)c.Element("RuntimeRequirements")?.Attribute("SeriesMin"),
                Max = (string)c.Element("RuntimeRequirements")?.Attribute("SeriesMax"),
                Module = (string)c.Element("ComponentEntry")?.Attribute("ModuleName"),
                Os = (string)c.Element("RuntimeRequirements")?.Attribute("OS"),
            }).ToList();
            Check(comps.Count == 3, "tres componentes (hay " + comps.Count + ")");
            var expected = new[]
            {
                Tuple.Create("R22.0", "R24.3", "./Contents/IMTerra.dll"),
                Tuple.Create("R25.0", "R25.1", "./Contents/2025/IMTerra.dll"),
                Tuple.Create("R26.0", "R26.0", "./Contents/2027/IMTerra.dll"),
            };
            foreach (var e in expected)
                Check(comps.Any(c => c.Min == e.Item1 && c.Max == e.Item2 && c.Module == e.Item3 && c.Os == "Win64"),
                    e.Item1 + "-" + e.Item2 + " carga " + e.Item3);

            // Sin huecos ni solapes: cada componente empieza en la serie siguiente a la última del anterior
            var sorted = comps.Where(c => c.Min != null && c.Max != null).OrderBy(c => Series(c.Min)[0] * 100 + Series(c.Min)[1]).ToList();
            var gaps = new List<string>();
            for (int i = 1; i < sorted.Count; i++)
            {
                int[] a = Series(sorted[i - 1].Max), b = Series(sorted[i].Min);
                bool next = (b[0] == a[0] && b[1] == a[1] + 1) || (b[0] == a[0] + 1 && b[1] == 0);
                if (!next) gaps.Add(sorted[i - 1].Max + " → " + sorted[i].Min);
            }
            Check(gaps.Count == 0, "rangos seguidos, sin huecos ni solapes" + (gaps.Count > 0 ? " (" + string.Join(", ", gaps) + ")" : ""));
            Check(sorted.Count > 0 && sorted.First().Min == "R22.0" && sorted.Last().Max == "R26.0", "los componentes cubren de R22.0 a R26.0");
        }
    }
}
