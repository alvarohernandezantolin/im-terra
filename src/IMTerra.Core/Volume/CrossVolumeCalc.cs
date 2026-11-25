using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Fila del listado de cubicación por perfiles: superficies del P.K. y volúmenes acumulados [APP §47].</summary>
    public sealed class CrossVolumeRow
    {
        public double Pk, SupCut, SupFill, SupVeg, VolCut, VolFill, VolVeg;
        /// <summary>Superficies corregidas por curvatura (solo con corrección; si no, iguales a las del listado).</summary>
        public double CorrCut, CorrFill;
        public double CutCentroid, FillCentroid, Radius;
    }

    /// <summary>Resultado de la cubicación por perfiles.</summary>
    public sealed class CrossVolumeResult
    {
        public List<CrossVolumeRow> Rows = new List<CrossVolumeRow>();
        public double TotalCut, TotalFill, TotalVeg, ClearedArea;
        /// <summary>Volumen neto: desmonte − terraplén.</summary>
        public double Net { get { return TotalCut - TotalFill; } }
        public List<string> Warnings = new List<string>();
    }

    /// <summary>Cubicación por perfiles: diferencia de dos <c>.TRA</c> (spec 036, RF-2, RF-4, RF-6, RF-7).</summary>
    public static class CrossVolumeCalc
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>P.K. comunes de los dos documentos (tolerancia 1 mm), con sus perfiles.</summary>
        static List<Tuple<double, TraProfile, TraProfile>> Common(TraDocument a, TraDocument b, List<string> warnings)
        {
            var res = new List<Tuple<double, TraProfile, TraProfile>>();
            var bs = b.Profiles.OrderBy(p => p.Pk).ToList();
            int j = 0, missA = 0;
            foreach (var pa in a.Profiles.OrderBy(p => p.Pk))
            {
                while (j < bs.Count && bs[j].Pk < pa.Pk - 1e-3) j++;
                if (j < bs.Count && Math.Abs(bs[j].Pk - pa.Pk) <= 1e-3) res.Add(Tuple.Create(pa.Pk, pa, bs[j]));
                else missA++;
            }
            int missB = b.Profiles.Count - res.Count;
            if (missA > 0 || missB > 0)
                warnings.Add("Existen zonas posiblemente no cubicables: " + missA + " P.K. del primer fichero y " + missB + " del segundo no tienen pareja en el otro.");
            return res;
        }

        public static CrossVolumeResult Run(TraDocument initial, TraDocument final, CrossVolumeOptions o)
        {
            if (initial == null || final == null) throw new ArgumentException("Indique los dos ficheros de perfiles.");
            if (o.MinArea < 0 || o.VegThickness < 0 || o.CutFactor < 0 || o.FillFactor < 0) throw new ArgumentException("La superficie mínima, el espesor y los factores no pueden ser negativos.");
            if (!o.VerticalSlopes && (o.CutSlope <= 0 || o.FillSlope <= 0)) throw new ArgumentException("Los taludes deben ser mayores que 0.");
            if (!double.IsNaN(o.PkStart) && !double.IsNaN(o.PkEnd) && o.PkEnd < o.PkStart) throw new ArgumentException("El P.K. final es menor que el inicial.");
            if (o.Curvature && (o.Axis == null || o.Axis.Elements.Count == 0)) throw new ArgumentException("La corrección por curvatura necesita un eje.");

            var res = new CrossVolumeResult();
            var common = Common(initial, final, res.Warnings);
            foreach (var c in common)
            {
                if (!double.IsNaN(o.PkStart) && c.Item1 < o.PkStart - 1e-9) continue;
                if (!double.IsNaN(o.PkEnd) && c.Item1 > o.PkEnd + 1e-9) continue;
                if (o.ExcludedPks.Any(x => Math.Abs(x - c.Item1) < 1e-3)) continue;
                var lim = o.Limits != null ? o.Limits(c.Item1) : null;
                var ar = CrossVolumeSection.Compute(c.Item2.Points, c.Item3.Points, o, lim);
                var row = new CrossVolumeRow
                {
                    Pk = c.Item1, SupCut = ar.Cut * o.CutFactor, SupFill = ar.Fill * o.FillFactor, SupVeg = ar.Width * o.VegThickness,
                    CutCentroid = ar.CutCentroid, FillCentroid = ar.FillCentroid
                };
                row.CorrCut = row.SupCut; row.CorrFill = row.SupFill;
                if (o.Curvature) CrossVolumeCurvature.Apply(o.Axis, row);
                res.Rows.Add(row);
            }
            if (res.Rows.Count == 0) { res.Warnings.Add("No hay P.K. comunes en el intervalo: no se cubica nada."); return res; }

            // Volúmenes acumulados
            double vc = o.CutStart, vf = o.FillStart, vv = o.VegStart;
            for (int i = 0; i < res.Rows.Count; i++)
            {
                var r = res.Rows[i];
                if (i > 0)
                {
                    var p = res.Rows[i - 1];
                    double L = r.Pk - p.Pk;
                    // un intervalo se cubica solo si sus dos P.K. están incluidos (los excluidos ya no están en la lista; el intervalo que los salta no se cubica)
                    bool skipped = o.ExcludedPks.Any(x => x > p.Pk + 1e-3 && x < r.Pk - 1e-3);
                    if (!skipped)
                    {
                        vc += Integrate(p.CorrCut, r.CorrCut, L, o.Method);
                        vf += Integrate(p.CorrFill, r.CorrFill, L, o.Method);
                        vv += L * (p.SupVeg + r.SupVeg) / 2;
                        res.ClearedArea += L * (p.SupVeg + r.SupVeg) / 2;
                    }
                }
                r.VolCut = vc; r.VolFill = vf; r.VolVeg = vv;
            }
            var last = res.Rows[res.Rows.Count - 1];
            res.TotalCut = last.VolCut; res.TotalFill = last.VolFill; res.TotalVeg = last.VolVeg;
            if (o.VegThickness > 0) res.ClearedArea = (res.TotalVeg - o.VegStart) / o.VegThickness;
            else res.ClearedArea = 0;
            return res;
        }

        static double Integrate(double s1, double s2, double len, CrossVolumeMethod m)
        {
            if (m == CrossVolumeMethod.Prismatoid) return len / 3 * (s1 + s2 + Math.Sqrt(Math.Max(s1 * s2, 0)));
            return len * (s1 + s2) / 2;
        }
    }
}
