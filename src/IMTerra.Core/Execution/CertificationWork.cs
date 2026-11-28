using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de la certificación rápida (spec 041): factores y superficie mínima y capa de proyecto (rasante por defecto, o subrasante).</summary>
    public sealed class CertificationOptions
    {
        public AreaOptions Area = new AreaOptions();
        public bool Subgrade;
    }

    /// <summary>Un PK de la certificación: cota teórica (la de la capa en el eje), cota medida y las superficies total, ejecutada y por ejecutar.</summary>
    public sealed class CertificationRow
    {
        public double Pk, ZTheo, ZMeas;
        public ExecutedAreas Areas;
        public double Percent { get { return Areas.Percent; } }
    }

    /// <summary>Resultado de la certificación rápida de un segmento: filas por PK y totales (suma de las filas).</summary>
    public sealed class CertificationResult
    {
        public readonly List<CertificationRow> Rows = new List<CertificationRow>();
        public readonly List<string> Warnings = new List<string>();
        public double CutTotal, CutDone, FillTotal, FillDone;

        /// <summary>Las filas como resultado de obra ejecutada (040), para reutilizar sus tablas y listados.</summary>
        public ExecutedResult ToExecuted()
        {
            var r = new ExecutedResult();
            foreach (var row in Rows) r.Rows.Add(new ExecutedRow { Pk = row.Pk, Areas = row.Areas });
            r.CutTotal = CutTotal; r.CutDone = CutDone; r.FillTotal = FillTotal; r.FillDone = FillDone;
            return r;
        }
    }

    /// <summary>
    /// Estado actual estimado de un PK a partir de la cota medida de la plataforma (spec 041, RF-3 y RF-6): el perfil de proyecto de la capa elegida con la plataforma llevada de la cota teórica
    /// a la cota medida, sin tocar la cuneta ni los taludes [APP §56; D-3].
    /// </summary>
    public static class EstimatedState
    {
        /// <summary>Cota de la polilínea de proyecto en el eje (desplazamiento 0): la cota teórica.</summary>
        public static double TheoreticalZ(IList<double[]> poly)
        {
            if (poly == null || poly.Count == 0) throw new ArgumentException("Falta la polilínea de proyecto.");
            if (poly[0][0] >= 0) return poly[0][1];
            for (int i = 0; i + 1 < poly.Count; i++)
                if (poly[i][0] <= 0 && poly[i + 1][0] >= 0)
                {
                    double u = poly[i + 1][0] - poly[i][0];
                    return u < 1e-12 ? poly[i + 1][1] : poly[i][1] + (poly[i + 1][1] - poly[i][1]) * (0 - poly[i][0]) / u;
                }
            return poly[poly.Count - 1][1];
        }

        /// <summary>Polilínea (desplazamiento, cota) del estado estimado: los vértices de la plataforma suben o bajan lo que separa la cota medida de la teórica.</summary>
        public static List<double[]> Polyline(ProjectProfile p, bool top, double zTheo, double zMeas)
        {
            var poly = p.Polyline(top);
            double dz = zMeas - zTheo;
            bool kinds = p.Kinds.Count == p.Vertices.Count - 1;
            var res = new List<double[]>(poly.Count);
            for (int i = 0; i < poly.Count; i++)
            {
                bool platform;
                if (kinds)
                    platform = (i > 0 && IsPlatform(p.Kinds[i - 1])) || (i < p.Kinds.Count && IsPlatform(p.Kinds[i]));
                else platform = Math.Abs(poly[i][1] - zTheo) < 0.0015; // sin tramos conocidos: los vértices a la cota teórica
                res.Add(new[] { poly[i][0], platform ? poly[i][1] + dz : poly[i][1] });
            }
            return res;
        }

        static bool IsPlatform(StretchKind k) { return k == StretchKind.Lane || k == StretchKind.Shoulder || k == StretchKind.Verge; }
    }

    /// <summary>Certificación rápida de una lista de perfiles de proyecto con las cotas medidas por PK (spec 041, RF-3 y RF-4).</summary>
    public static class CertificationWork
    {
        /// <param name="pks">PK de los perfiles.</param>
        /// <param name="profiles">Perfil de proyecto de cada PK; su <see cref="ProjectProfile.Terrain"/> es el terreno original.</param>
        /// <param name="levels">Cotas medidas por PK; un PK sin cota se omite con aviso.</param>
        public static CertificationResult Build(IList<double> pks, IList<ProjectProfile> profiles, MeasuredLevels levels, CertificationOptions options)
        {
            if (pks == null || profiles == null || levels == null) throw new ArgumentNullException(pks == null ? "pks" : profiles == null ? "profiles" : "levels");
            if (pks.Count != profiles.Count) throw new ArgumentException("Debe haber un perfil por cada P.K.");
            options = options ?? new CertificationOptions();
            // la ejecutada de terraplén no lleva el factor de terraplén y el total sí [APP §56]
            var doneFactors = new AreaOptions(options.Area.Cut, 1) { MinArea = options.Area.MinArea };
            var res = new CertificationResult();
            int omitted = 0; double firstOmitted = double.NaN;
            for (int i = 0; i < pks.Count; i++)
            {
                double zm = levels.At(pks[i]);
                if (double.IsNaN(zm)) { if (omitted++ == 0) firstOmitted = pks[i]; continue; }
                var p = profiles[i];
                var poly = p.Polyline(!options.Subgrade);
                double zt = EstimatedState.TheoreticalZ(poly);
                var state = EstimatedState.Polyline(p, !options.Subgrade, zt, zm);
                var terrain = p.TerrainLine();
                var total = ExecutedMeasure.Measure(terrain, poly, state, options.Area);
                var done = ExecutedMeasure.Measure(terrain, poly, state, doneFactors);
                var a = new ExecutedAreas { CutTotal = total.CutTotal, FillTotal = total.FillTotal, CutDone = Math.Min(done.CutDone, total.CutTotal), FillDone = Math.Min(done.FillDone, total.FillTotal), Excess = total.Excess };
                res.Rows.Add(new CertificationRow { Pk = pks[i], ZTheo = zt, ZMeas = zm, Areas = a });
                res.CutTotal += a.CutTotal; res.CutDone += a.CutDone; res.FillTotal += a.FillTotal; res.FillDone += a.FillDone;
            }
            if (omitted > 0)
                res.Warnings.Add(omitted + " P.K. (desde el " + firstOmitted.ToString("0.###", CultureInfo.InvariantCulture) + ") quedan fuera de los puntos medidos y se omiten.");
            return res;
        }
    }
}
