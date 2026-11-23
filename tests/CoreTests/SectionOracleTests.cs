using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Sección tipo, taludes y terreno modificado (spec 007): oráculo de el programa de referencia (Solera, Funciones_probadas §34).</summary>
    static partial class Program
    {
        static bool SectionOracleAvailable()
        {
            return !Skip25 && Pruebas25Dir != null && File.Exists(Ex25(@"Ejemplo11\Solera.EJE")) && File.Exists(Pruebas25(@"sec007\modif_firme_rasante.TRA"));
        }

        /// <summary>T0 (RF-7): lectura del oráculo (92 PK, 1 011 puntos, códigos de el programa de referencia).</summary>
        static void TestSectionOracleRead()
        {
            if (!SectionOracleAvailable()) { Console.WriteLine("       (omitida: faltan los ejemplos o los .TRA de el programa de referencia)"); return; }
            foreach (string f in new[] { "modif_firme_rasante.TRA", "modif_tierra_rasante.TRA" })
            {
                var doc = TraFile.Read(Pruebas25(@"sec007\" + f));
                int pts = doc.Profiles.Sum(p => p.Points.Count);
                var codes = new HashSet<string>(doc.Profiles.SelectMany(p => p.Points).Select(q => q.Layer));
                Check(doc.Profiles.Count == 92 && pts == 1011, f + ": " + doc.Profiles.Count + " PK y " + pts + " puntos");
                Check(new[] { "0", "30", "45", "48", "80", "139", "119" }.All(codes.Contains), f + ": códigos de la plataforma, el pie de firme y los taludes (" + string.Join(" ", codes.OrderBy(c => c)) + ")");
            }
        }

        /// <summary>T0.3 (RF-7): la lista de PK del oráculo = múltiplos de 5 m + inicios de elemento del eje + final (los duplicados a 1-2 mm de el programa de referencia se funden).</summary>
        static void TestSectionPks()
        {
            if (!SectionOracleAvailable()) { Console.WriteLine("       (omitida: faltan los ejemplos o los .TRA de el programa de referencia)"); return; }
            var axis = AxisEje.Read(Ex25(@"Ejemplo11\Solera.EJE"));
            var ours = SectionPks.Build(axis, 5);
            var oracle = TraFile.Read(Pruebas25(@"sec007\modif_firme_rasante.TRA")).Profiles.Select(p => p.Pk).ToList();
            var missing = oracle.Where(pk => !ours.Any(o => Math.Abs(o - pk) <= 3e-3)).ToList();
            var extra = ours.Where(o => !oracle.Any(pk => Math.Abs(o - pk) <= 3e-3)).ToList();
            Check(missing.Count == 0, "PK del oráculo que no salen: " + string.Join(" ", missing));
            Check(extra.Count == 0, "PK propios que no están en el oráculo: " + string.Join(" ", extra));
            Check(ours.Count == 86 && Near(ours[0], axis.StartPk, 1e-9) && Near(ours[ours.Count - 1], axis.EndPk, 1e-9), "86 PK sin repetidos de " + ours[0] + " a " + ours[ours.Count - 1] + " (" + ours.Count + ")");
        }

        static GradeLine SectionOracleGrade() { return GradeRas.FromDocument(RasFile.Read(Ex25(@"Ejemplo11\Solera.RAS"))); }

        /// <summary>T0/T4 (RF-7): el cálculo completo reproduce modif_firme_rasante.TRA (92 PK, 1 011 puntos) y modif_tierra_rasante.TRA a 5 mm.</summary>
        static void TestSectionOracleSolve()
        {
            if (!SectionOracleAvailable()) { Console.WriteLine("       (omitida: faltan los ejemplos o los .TRA de el programa de referencia)"); return; }
            var axis = AxisEje.Read(Ex25(@"Ejemplo11\Solera.EJE"));
            var grade = SectionOracleGrade();
            var tin = SupFile.Read(Ex25(@"Ejemplo11\Solera.SUP"));
            var par = new SectionParameters { Per = PerFile.Read(Ex25(@"Ejemplo11\solera.PER")), Sob = SobFile.Read(Ex25(@"Ejemplo11\Solera.SOB")) };
            var section = TypicalSection.Solera();
            foreach (bool sub in new[] { false, true })
            {
                var oracle = TraFile.Read(Pruebas25(sub ? @"sec007\modif_tierra_rasante.TRA" : @"sec007\modif_firme_rasante.TRA"));
                int bad = 0, total = 0; double worst = 0; string first = "";
                foreach (var o in oracle.Profiles)
                {
                    var p = AxisQuery.PointAt(axis, o.Pk);
                    var terr = SectionTerrain.Transversal(tin, p.X, p.Y, p.Azimuth, 60);
                    var s = SectionSolver.Solve(section, o.Pk, GradeQuery.ElevationAt(grade, Math.Min(o.Pk, grade.EndPk)), par.LeftPercent(o.Pk), par.RightPercent(o.Pk), par.LeftWidening(o.Pk), par.RightWidening(o.Pk), terr, sub);
                    bool ok = s.Points.Count == o.Points.Count;
                    for (int i = 0; ok && i < o.Points.Count; i++)
                    {
                        double d = Math.Max(Math.Abs(s.Points[i].Offset - o.Points[i].Offset), Math.Abs(s.Points[i].Elevation - o.Points[i].Elevation));
                        worst = Math.Max(worst, d);
                        ok = d <= 5e-3 && s.Points[i].Code == o.Points[i].Layer;
                    }
                    total++; if (!ok) { bad++; if (first.Length == 0) first = "PK " + o.Pk; }
                }
                Console.WriteLine("       " + (sub ? "Tierra (subrasante)" : "Firme (rasante)") + ": " + (total - bad) + " de " + total + " PK correctos, desviación máxima " + (worst * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm");
                Check(bad == 0, (sub ? "subrasante" : "rasante") + ": " + bad + " PK distintos del oráculo (el primero: " + first + ")");
            }
        }
    }
}
