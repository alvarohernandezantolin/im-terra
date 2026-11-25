using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Alineaciones del .EJE (spec 020: RF-2). Los tipos 10, 20 y 30 están observados en el programa de referencia (Funciones_probadas §15).</summary>
    static partial class Program
    {
        const string AlnFixed = "10\t418405.354112\t4167131.367038\t418433.664524\t4167135.243751\t-95.000000\t0.000000\t77.892300\t0.000000";
        const string AlnMovable = "20\t400.000000\t0.000000\t0.000000";
        const string AlnRotating = "30\t418631.651750\t4167277.326340\t45.000000\t0.000000\t48.319572\t0.000000";

        static string EjeWithAlignments(params string[] alignments)
        {
            return EjeNoHeader + "\r\n\r\n" + string.Join("\r\n", alignments) + "\r\n";
        }

        /// <summary>T5.3 (RF-2): alineaciones tipadas (Fija 2P1R, Móvil, Giratoria) con su texto original; otros códigos sin interpretar.</summary>
        static void TestRoadEjeAlignmentsRead()
        {
            var d = EjeFile.Parse(EjeWithAlignments(AlnFixed, AlnMovable, AlnRotating), "a.EJE");
            Check(d.Elements.Count == 3 && d.Alignments.Count == 3 && d.Issues.Count == 0 && d.RawLines.Count == 0, "tres alineaciones sin avisos");
            var f = d.Alignments[0] as EjeFixedAlignment;
            Check(f != null && f.Code == 10 && f.X1 == 418405.354112 && f.Y1 == 4167131.367038 && f.X2 == 418433.664524 && f.Y2 == 4167135.243751
                  && f.Radius == -95 && f.A1 == 0 && f.A2 == 77.8923 && f.Offset == 0 && f.RawLine == AlnFixed && f.Line == 6, "Fija 2P1R");
            var m = d.Alignments[1] as EjeMovableAlignment;
            Check(m != null && m.Code == 20 && m.Radius == 400 && m.A1 == 0 && m.A2 == 0 && m.RawLine == AlnMovable, "Móvil");
            var g = d.Alignments[2] as EjeRotatingAlignment;
            Check(g != null && g.Code == 30 && g.X == 418631.65175 && g.Y == 4167277.32634 && g.Radius == 45 && g.A1 == 0 && g.A2 == 48.319572 && g.Distance == 0 && g.RawLine == AlnRotating, "Giratoria");

            // Código no reconocido (otro tipo de alineación), código conocido con otro número de campos y código no numérico: se conservan y se avisa
            var u = EjeFile.Parse(EjeWithAlignments("40\t1.0\t2.0\t3.0", "10\t1.0\t2.0\t3.0\t4.0", "x\t1.0"), "u.EJE");
            Check(u.Alignments.Count == 3 && u.Alignments.All(a => a.GetType() == typeof(EjeAlignment)) && u.Issues.Count == 3, "no reconocidas: " + u.Issues.Count);
            Check(u.Alignments[0].Code == 40 && u.Alignments[0].RawLine == "40\t1.0\t2.0\t3.0" && u.Alignments[1].Code == 10 && u.Alignments[2].Code == -1, "códigos de las no reconocidas");
            Check(u.Issues[0].Line == 6 && u.Issues[2].Line == 8, "líneas de los avisos");

            // Un valor no numérico en una línea de tipo conocido es un error de estructura
            AssertRoadError(() => EjeFile.Parse(EjeWithAlignments(AlnMovable.Replace("400.000000", "abc")), "e.EJE"), 6, "radio");
            AssertRoadError(() => EjeFile.Parse(EjeWithAlignments(AlnRotating.Replace("418631.651750", "NaN")), "e.EJE"), 6, "X");

            RunRoadData(() =>
            {
                var r = EjeFile.Read(Ex25(@"Ejemplo13\resultados\Eje1.EJE"));
                Check(r.Elements.Count == 14 && r.Alignments.Count == 9 && r.Issues.Count == 0 && r.RawLines.Count == 0, "Eje1.EJE de Ejemplo13");
                Check(string.Join(",", r.Alignments.Select(a => a.Code)) == "10,10,30,10,10,20,10,30,10", "tipos: " + string.Join(",", r.Alignments.Select(a => a.Code)));
                var f0 = (EjeFixedAlignment)r.Alignments[0];
                Check(f0.Radius == -95 && f0.A2 == 77.8923 && f0.A1 == 0, "primera alineación fija");
                var f4 = (EjeFixedAlignment)r.Alignments[4];
                Check(f4.Radius == -97.727388 && f4.A1 == 47.18979 && f4.A2 == 0, "quinta alineación fija (clotoide de entrada)");
                var rot = (EjeRotatingAlignment)r.Alignments[7];
                Check(rot.Radius == -40 && rot.A2 == 42.574073 && rot.X == 419019.347106, "segunda giratoria");
                Check(((EjeMovableAlignment)r.Alignments[5]).Radius == 400, "móvil de radio 400");
                // Las filas rectas tienen radio 0 y A1 = A2 = 0
                Check(((EjeFixedAlignment)r.Alignments[1]).Radius == 0 && ((EjeFixedAlignment)r.Alignments[8]).A2 == 0, "rectas fijas");
            });
        }
    }
}
