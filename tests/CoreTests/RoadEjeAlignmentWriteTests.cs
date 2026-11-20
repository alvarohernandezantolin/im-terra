using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Escritura de las alineaciones del .EJE (spec 020: RF-2, RF-9, RF-10).</summary>
    static partial class Program
    {
        /// <summary>T5.4 (RF-2, RF-9, RF-10): las alineaciones tipadas se escriben desde sus campos; las demás, tal cual.</summary>
        static void TestRoadEjeAlignmentsWrite()
        {
            // Ida y vuelta sintética con los tres tipos
            string text = EjeWithAlignments(AlnFixed, AlnMovable, AlnRotating);
            Check(EjeFile.ToText(EjeFile.Parse(text, "a.EJE")) == text, "ida y vuelta con alineaciones tipadas");

            // Las alineaciones no reconocidas se escriben con su texto original (sin avisar de nuevo al reescribir)
            string withUnknown = EjeWithAlignments(AlnMovable, "40\t1.0\t2.0\t3.0", "x\t1.0");
            Check(EjeFile.ToText(EjeFile.Parse(withUnknown, "u.EJE")) == withUnknown, "alineaciones sin interpretar");

            // Se escribe desde los campos: al cambiar un valor cambia la línea (no se reutiliza el texto original)
            var d = EjeFile.Parse(text, "a.EJE");
            ((EjeMovableAlignment)d.Alignments[1]).Radius = 450.5;
            ((EjeRotatingAlignment)d.Alignments[2]).Distance = -0.0;
            string changed = EjeFile.ToText(d);
            Check(changed.Contains("20\t450.500000\t0.000000\t0.000000\r\n") && changed.EndsWith("48.319572\t-0.000000\r\n"), "campos modificados");

            // Alineaciones construidas a mano (sin texto original)
            var n = EjeDocOf(0, 10);
            n.Alignments.Add(new EjeFixedAlignment { X1 = 1, Y1 = 2, X2 = 3.5, Y2 = 4, Radius = -95, A1 = 0, A2 = 77.8923, Offset = 0 });
            n.Alignments.Add(new EjeMovableAlignment { Radius = 400 });
            n.Alignments.Add(new EjeRotatingAlignment { X = 5, Y = 6, Radius = 45, A2 = 48.319572 });
            string built = EjeFile.ToText(n);
            Check(built.EndsWith("\r\n\r\n10\t1.000000\t2.000000\t3.500000\t4.000000\t-95.000000\t0.000000\t77.892300\t0.000000\r\n" +
                                 "20\t400.000000\t0.000000\t0.000000\r\n" +
                                 "30\t5.000000\t6.000000\t45.000000\t0.000000\t48.319572\t0.000000\r\n"), "alineaciones nuevas: " + built.Substring(built.Length - 220));
            var back = EjeFile.Parse(built, "b.EJE");
            Check(back.Alignments.Count == 3 && back.Alignments[0] is EjeFixedAlignment && back.Alignments[1] is EjeMovableAlignment && back.Alignments[2] is EjeRotatingAlignment && back.Issues.Count == 0, "se releen tipadas");

            // Validación: valores no finitos y alineaciones sin interpretar sin texto
            var bad = EjeDocOf(0, 10); bad.Alignments.Add(new EjeMovableAlignment { Radius = double.NaN }); AssertEjeRejected(bad, "finit");
            var bad2 = EjeDocOf(0, 10); bad2.Alignments.Add(new EjeFixedAlignment { X2 = double.PositiveInfinity }); AssertEjeRejected(bad2, "finit");
            var bad3 = EjeDocOf(0, 10); bad3.Alignments.Add(new EjeAlignment { Code = 99 }); AssertEjeRejected(bad3, "alineación");

            RunRoadData(() => CheckEjeRoundTrip(Ex25(@"Ejemplo13\resultados\Eje1.EJE")));
            RunRoadPruebas(() => CheckEjeRoundTrip(Pruebas25("Eje1_recalculado.EJE")));
        }
    }
}
