using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Sección de proyecto de todos los PK de un eje (spec 007, RF-7).</summary>
    public static class SectionProject
    {
        /// <summary>
        /// Calcula la sección de cada PK: punto del eje, cota de rasante, terreno exacto de la superficie y talud.
        /// Los PK fuera de la rasante se omiten con un aviso en <paramref name="warnings"/>.
        /// </summary>
        public static List<ProjectSection> SolveAll(PlanAxis axis, GradeLine grade, ISurface surface, SectionParameters par, TypicalSection section,
            IList<double> pks, bool subgradeLevel, List<string> warnings)
        {
            if (axis == null) throw new ArgumentException("falta el eje");
            if (grade == null) throw new ArgumentException("falta la rasante");
            if (surface == null) throw new ArgumentException("falta el terreno");
            if (par == null) par = new SectionParameters();
            var res = new List<ProjectSection>();
            foreach (double pk in pks)
            {
                double z0 = GradeQuery.ElevationAt(grade, Math.Min(Math.Max(pk, grade.StartPk), grade.EndPk));
                if (pk < grade.StartPk - 1e-6 || pk > grade.EndPk + 1e-6)
                {
                    if (warnings != null) warnings.Add("PK " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ": fuera de la rasante; se omite");
                    continue;
                }
                var p = AxisQuery.PointAt(axis, pk);
                var terr = SectionTerrain.Transversal(surface, p.X, p.Y, p.Azimuth, section.MaxDistance);
                var s = SectionSolver.Solve(section, pk, z0, par.LeftPercent(pk), par.RightPercent(pk), par.LeftWidening(pk), par.RightWidening(pk), terr, subgradeLevel);
                if (warnings != null) warnings.AddRange(s.Warnings);
                res.Add(s);
            }
            return res;
        }
    }
}
