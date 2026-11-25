using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>.EJE de los ejemplos de el editor del programa de referencia y de los generados con el programa de referencia (spec 020: RF-1, RF-10, RF-16).</summary>
    static partial class Program
    {
        /// <summary>Arcos (A = 0, R ≠ 0) cuya longitud no cuadra con L = |R|·Δazimut (tolerancia 2 mm), contando el último elemento como final.</summary>
        static int CountInconsistentArcs(EjeDocument d, out int arcs)
        {
            arcs = 0; int bad = 0;
            for (int i = 0; i + 1 < d.Elements.Count; i++)
            {
                var a = d.Elements[i]; var b = d.Elements[i + 1];
                if (a.ClothoidParameter != 0 || a.Radius == 0) continue;
                arcs++;
                double dz = Math.Abs(b.Azimuth - a.Azimuth); if (dz > 200) dz = 400 - dz;
                if (Math.Abs((b.Pk - a.Pk) - Math.Abs(a.Radius) * dz * Math.PI / 200.0) > 0.002) bad++;
            }
            return bad;
        }

        /// <summary>T5.5 (RF-1, RF-10, RF-16): los 16 .EJE de los ejemplos y los 2 generados; la geometría no se valida.</summary>
        static void TestRoadEjeExamples()
        {
            RunRoadData(() =>
            {
                string[] files = FilesWithExt(Examples25Dir, ".EJE", true);
                Check(files.Length == 16, "se esperaban 16 .EJE y hay " + files.Length);
                int withHeader = 0, withAlignments = 0, arcs = 0, inconsistent = 0;
                foreach (string f in files)
                {
                    var d = EjeFile.Read(f);
                    string rel = f.Substring(Examples25Dir.Length).TrimStart('\\');
                    Check(d.Issues.Count == 0 && d.RawLines.Count == 0 && d.Elements.Count >= 2, "avisos o datos inesperados en " + rel + ": " + string.Join("; ", d.Issues));
                    if (d.HasHeader) { withHeader++; Check(d.Norm != null && d.Speed > 0, "cabecera sin interpretar en " + rel); }
                    if (d.Alignments.Count > 0) withAlignments++;
                    int a; inconsistent += CountInconsistentArcs(d, out a); arcs += a;
                    CheckEjeRoundTrip(f);   // los 16 están en formato REF 25 (encuesta T1.3)
                }
                Check(withHeader == 13 && withAlignments == 1, ".EJE: " + withHeader + " con cabecera y " + withAlignments + " con alineaciones (se esperaban 13 y 1)");
                // RF-16: hay arcos que no cumplen la relación entre longitud, radio y azimut y se leen y se reescriben sin aviso ni cambio
                Check(arcs > 0 && inconsistent > 0, "los ejemplos deben incluir arcos incoherentes para esta prueba (arcos " + arcs + ", incoherentes " + inconsistent + ")");
            });
            RunRoadPruebas(() =>
            {
                foreach (string f in FilesWithExt(Pruebas25Dir, ".EJE", false))
                {
                    Check(EjeFile.Read(f).Issues.Count == 0, "avisos en " + f);
                    CheckEjeRoundTrip(f);
                }
            });
        }
    }
}
