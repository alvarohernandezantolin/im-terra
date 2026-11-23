using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>T1.1 / T6.1 (RF-1, RF-10): la sección tipo como texto, su validación y la tabla de taludes por altura.</summary>
        static void TestSectionText()
        {
            var sol = TypicalSection.Solera();
            string l = SectionText.FormatVectors(sol.Left);
            Check(l == "C 2 -2 P; A 0.5 -2 P; B 0.25 -4", "formato de los vectores de Solera: " + l);
            var back = SectionText.ParseVectors(l);
            Check(back.Count == 3 && back[1].Kind == PlatformKind.Shoulder && back[1].Superelevated && !back[2].Superelevated && Near(back[2].SlopePercent, -4, 1e-12), "ida y vuelta de los vectores");
            Check(SectionText.ParseVectors("c 2,5 -2 p")[0].Dx == 2.5, "coma decimal y minúsculas");
            Check(SectionText.FormatSlopes(SectionText.ParseSlopes("0:0.5; 3:1")) == "0:0.5; 3:1", "ida y vuelta de la tabla de taludes");
            foreach (string bad in new[] { "X 2 -2", "C 2", "C dos -2", "C 2 -2 Q" })
            {
                bool threw = false;
                try { SectionText.ParseVectors(bad); } catch (FormatException) { threw = true; }
                Check(threw, "vector no válido «" + bad + "» rechazado");
            }
            var s = SectionText.Build("C 2 -2 P; B 0.25 -4", "C 2 -2 P; B 0.25 -4", 0.4, 4, 1.5, "0:0.5; 3:1", "0:0.6667", 60);
            Check(s.Left.Count == 2 && s.Cut.Count == 2, "sección construida desde texto");
            foreach (string cut in new[] { "0:0.5; 0:1", "1:0.5", "0:-1" })
            {
                bool threw = false;
                try { SectionText.Build("C 2 -2 P", "C 2 -2 P", 0.4, 4, 1.5, cut, "0:0.6667", 60); } catch (ArgumentException) { threw = true; }
                Check(threw, "tabla de taludes no válida «" + cut + "» rechazada");
            }
            bool noVec = false;
            try { SectionText.Build("", "", 0.4, 4, 1.5, "0:0.5", "0:0.5", 60); } catch (ArgumentException) { noVec = true; }
            Check(noVec, "sección sin vectores rechazada");
            // la tabla por altura elige el talud según la altura del desmonte
            var tall = SectionText.Build("C 2 -2 P", "C 2 -2 P", 0.4, 4, 1.5, "0:0.5; 3:1", "0:0.6667", 60);
            var low = SectionSolver.Solve(tall, 0, 100, -2, -2, 0, 0, SecFlat(101, 60), false);
            var high = SectionSolver.Solve(tall, 0, 100, -2, -2, 0, 0, SecFlat(110, 60), false);
            Func<ProjectSection, double> ratio = p =>
            {
                var foot = p.Points.Last(q => q.Code == "80"); var end = p.Points.Last();
                return (end.Offset - foot.Offset) / (end.Elevation - foot.Elevation);
            };
            Check(Near(ratio(low), 0.5, 1e-6), "desmonte bajo: talud 0,5");
            Check(Near(ratio(high), 1.0, 1e-6), "desmonte alto: talud 1");
        }
    }
}
