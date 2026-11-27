using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones del cálculo de la obra ejecutada (spec 040, RF-1): factores y superficie mínima, y la capa de proyecto (rasante por defecto, o subrasante).</summary>
    public sealed class ExecutedOptions
    {
        public AreaOptions Area = new AreaOptions();
        /// <summary>Compara con la subrasante en vez de con la rasante (el pie del firme).</summary>
        public bool Subgrade;
    }

    /// <summary>Superficies de un PK frente al estado actual.</summary>
    public sealed class ExecutedRow
    {
        public double Pk;
        public ExecutedAreas Areas;
        public double Percent { get { return Areas.Percent; } }
    }

    /// <summary>Resultado de la obra ejecutada de un segmento: una fila por PK y los totales (suma de las filas, spec 040 T-4).</summary>
    public sealed class ExecutedResult
    {
        public readonly List<ExecutedRow> Rows = new List<ExecutedRow>();
        public double CutTotal, CutDone, FillTotal, FillDone, Excess;
        public double CutMissing { get { return CutTotal - CutDone; } }
        public double FillMissing { get { return FillTotal - FillDone; } }
        public double Total { get { return CutTotal + FillTotal; } }
        public double Done { get { return CutDone + FillDone; } }
        public double Missing { get { return Total - Done; } }
        public double CutPercent { get { return CutTotal <= 0 ? 0 : CutDone / CutTotal * 100; } }
        public double FillPercent { get { return FillTotal <= 0 ? 0 : FillDone / FillTotal * 100; } }
        public double Percent { get { return Total <= 0 ? 0 : Done / Total * 100; } }
    }

    /// <summary>Obra ejecutada de una lista de perfiles de proyecto frente al estado actual del terreno (spec 040, RF-1 a RF-3).</summary>
    public static class ExecutedWork
    {
        /// <param name="pks">PK de los perfiles.</param>
        /// <param name="profiles">Perfil de proyecto de cada PK; su <see cref="ProjectProfile.Terrain"/> es el terreno original.</param>
        /// <param name="actualAt">Terreno del estado actual en un PK (desplazamiento, cota).</param>
        public static ExecutedResult Build(IList<double> pks, IList<ProjectProfile> profiles, Func<double, IList<TraPoint>> actualAt, ExecutedOptions options)
        {
            if (pks == null || profiles == null || actualAt == null) throw new ArgumentNullException(pks == null ? "pks" : profiles == null ? "profiles" : "actualAt");
            if (pks.Count != profiles.Count) throw new ArgumentException("Debe haber un perfil por cada P.K.");
            options = options ?? new ExecutedOptions();
            var res = new ExecutedResult();
            for (int i = 0; i < pks.Count; i++)
            {
                var p = profiles[i];
                var act = actualAt(pks[i]);
                if (act == null) throw new InvalidOperationException("Falta el terreno actual del P.K. " + pks[i].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ".");
                var actual = act.Select(q => new[] { q.Offset, q.Elevation }).OrderBy(q => q[0]).ToList();
                var m = ExecutedMeasure.Measure(p.TerrainLine(), p.Polyline(!options.Subgrade), actual, options.Area);
                res.Rows.Add(new ExecutedRow { Pk = pks[i], Areas = m });
                res.CutTotal += m.CutTotal; res.CutDone += m.CutDone; res.FillTotal += m.FillTotal; res.FillDone += m.FillDone; res.Excess += m.Excess;
            }
            return res;
        }
    }
}
