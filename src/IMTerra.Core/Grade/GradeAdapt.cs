using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Rasantes ▸ Modificar ▸ <i>Adaptar a Longitudinal</i> (spec 063, RF-4; §82): entre PK1 y PK2 la rasante pasa a ser el terreno (sus puntos, más los
    /// dos extremos con la cota del terreno, sin acuerdos); fuera se conservan los vértices y sus acuerdos, con la tangente recalculada.
    /// A diferencia de el programa de referencia, no deja vértices repetidos (D-6).
    /// </summary>
    public static class GradeAdapt
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static GradeLine Adapt(GradeLine line, IList<double> terrainPk, IList<double> terrainZ, double pk1, double pk2, List<string> warnings)
        {
            if (!(pk2 > pk1)) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            if (pk1 < line.StartPk - 1e-9 || pk2 > line.EndPk + 1e-9)
                throw new ArgumentException("El tramo " + pk1.ToString("0.000", Inv) + " a " + pk2.ToString("0.000", Inv) + " se sale de la rasante (" + line.StartPk.ToString("0.000", Inv) + " a " + line.EndPk.ToString("0.000", Inv) + ").");
            var ground = GradeAnalysis.Ground(terrainPk, terrainZ);
            double z1 = ground(pk1), z2 = ground(pk2);
            if (double.IsNaN(z1) || double.IsNaN(z2)) throw new ArgumentException("El tramo se sale del perfil del terreno.");

            var res = new GradeLine { Name = line.Name };
            foreach (var v in line.Vertices) if (v.Pk < pk1 - 1e-6) res.Vertices.Add(v.Clone());
            res.Vertices.Add(new GradeVertex(pk1, z1));
            for (int i = 0; i < terrainPk.Count; i++)
            {
                double p = terrainPk[i];
                if (p <= pk1 + 1e-6 || p >= pk2 - 1e-6) continue;
                if (p - res.Vertices[res.Vertices.Count - 1].Pk < 1e-6) continue;   // PK repetido en el terreno
                res.Vertices.Add(new GradeVertex(p, terrainZ[i]));
            }
            res.Vertices.Add(new GradeVertex(pk2, z2));
            foreach (var v in line.Vertices) if (v.Pk > pk2 + 1e-6) res.Vertices.Add(v.Clone());
            for (int i = 0; i < res.Vertices.Count; i++) GradeCurves.Refresh(res, i);
            if (warnings != null) warnings.AddRange(GradeCheck.Check(res, 0).Select(x => x.Message));
            return res;
        }
    }
}
