using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Cuadro «Perfil por Regresion» (valores por defecto de el programa de referencia: franja 5, extremos y cota nula sí, código del punto).</summary>
    public sealed class LonRegressionOptions
    {
        /// <summary>PK inicial y final; NaN = el del eje.</summary>
        public double Start = double.NaN, End = double.NaN;
        /// <summary>Distancia máxima al eje, a cada lado (m).</summary>
        public double Band = 5;
        /// <summary>PK adicionales (<i>PK's Adicionales</i>).</summary>
        public List<double> Extra = new List<double>();
        public bool Extremes = true, InterpolateZero = true;
        /// <summary>Código del vértice: el número del punto en vez de su código.</summary>
        public bool UseNumber;
    }

    /// <summary>Recuento de <see cref="LonRegression.Build"/>.</summary>
    public sealed class LonRegressionReport
    {
        /// <summary>Puntos que quedan tras la franja, el intervalo de PK y los repetidos.</summary>
        public int Used;
        public int OutOfBand, OutOfRange, Repeated, NoElevation, ZeroInterpolated, ZeroRemoved, ExtraAdded;
        public readonly List<string> Warnings = new List<string>();

        public override string ToString()
        {
            var parts = new List<string> { Used + " puntos usados" };
            if (OutOfBand > 0) parts.Add(OutOfBand + " fuera de la franja");
            if (OutOfRange > 0) parts.Add(OutOfRange + " fuera del intervalo de PK o del eje");
            if (Repeated > 0) parts.Add(Repeated + " en un PK repetido");
            if (NoElevation > 0) parts.Add(NoElevation + " sin cota");
            if (ZeroInterpolated > 0) parts.Add(ZeroInterpolated + " de cota 0 interpolados");
            if (ZeroRemoved > 0) parts.Add(ZeroRemoved + " de cota 0 quitados");
            if (ExtraAdded > 0) parts.Add(ExtraAdded + " PK adicionales");
            return string.Join(", ", parts);
        }
    }

    /// <summary>
    /// Longitudinales ▸ <i>Obtener Perfil por Regresión</i> (spec 064a, RF-7; §84): perfil de los puntos próximos al eje, sin triangular. Cada punto a una distancia
    /// del eje no mayor que la franja se proyecta y conserva su cota. Los extremos, las cotas nulas y los PK adicionales siguen el manual, no los fallos de el programa de referencia (D-7).
    /// </summary>
    public static class LonRegression
    {
        public const string ExtraCode = "Distancia Especificada";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        sealed class Cand { public double Pk, Z; public string Code; public int Index; }

        public static List<LonPoint> Build(PlanAxis axis, IList<PointRecord> points, LonRegressionOptions o, LonRegressionReport report)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (!(o.Band > 0)) throw new ArgumentException("La franja de regresión no puede ser nula.");
            double start = double.IsNaN(o.Start) ? axis.StartPk : o.Start, end = double.IsNaN(o.End) ? axis.EndPk : o.End;
            if (end < start) throw new ArgumentException("El PK final es menor que el inicial.");
            report = report ?? new LonRegressionReport();

            // 1-3: proyectar, filtrar y quitar los repetidos (orden estable: en un PK repetido, el primer punto)
            var cands = new List<Cand>();
            foreach (var p in points ?? new List<PointRecord>())
            {
                if (!p.HasZ) { report.NoElevation++; continue; }
                var ap = AxisQuery.Project(axis, p.X, p.Y);
                if (Math.Abs(ap.Offset) > o.Band + 1e-9) { report.OutOfBand++; continue; }
                if (ap.Excess != 0 || ap.Pk < start - 1e-9 || ap.Pk > end + 1e-9) { report.OutOfRange++; continue; }
                string code = o.UseNumber ? p.Name : p.Code;
                cands.Add(new Cand { Pk = ap.Pk, Z = p.Z, Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim(), Index = cands.Count });
            }
            // Grupos de PK a menos de 1 mm del primero del grupo: se queda el punto que va antes en la entrada (en una curva el segundo puede proyectar un poco antes)
            var verts = new List<Cand>();
            var sorted = cands.OrderBy(c => c.Pk).ToList();
            for (int i = 0; i < sorted.Count;)
            {
                int j = i + 1;
                while (j < sorted.Count && sorted[j].Pk - sorted[i].Pk <= LonEdit.PkTolerance) j++;
                verts.Add(sorted.Skip(i).Take(j - i).OrderBy(c => c.Index).First());
                report.Repeated += j - i - 1;
                i = j;
            }
            report.Used = verts.Count;
            if (verts.Count == 0) throw new ArgumentException("No hay puntos dentro de la franja de regresión entre los PK " + start.ToString("0.000", Inv) + " y " + end.ToString("0.000", Inv) + ".");

            // 4: cotas nulas
            var withZ = verts.Where(v => !IsZero(v.Z)).ToList();
            if (withZ.Count == 0) throw new ArgumentException("Todos los puntos de la franja tienen cota 0.");
            var res = new List<Cand>();
            foreach (var v in verts)
            {
                if (!IsZero(v.Z)) { res.Add(v); continue; }
                if (!o.InterpolateZero) { report.ZeroRemoved++; continue; }
                var before = withZ.LastOrDefault(w => w.Pk < v.Pk);
                var after = withZ.FirstOrDefault(w => w.Pk > v.Pk);
                if (before == null || after == null)
                {
                    report.ZeroRemoved++;
                    report.Warnings.Add("El punto de cota 0 del PK " + v.Pk.ToString("0.000", Inv) + " no tiene vecinos con cota a los dos lados; se quita.");
                    continue;
                }
                res.Add(new Cand { Pk = v.Pk, Z = Lerp(before, after, v.Pk), Code = v.Code });
                report.ZeroInterpolated++;
            }
            if (res.Count < 2) throw new ArgumentException("Hacen falta al menos dos vértices con cota para el perfil.");

            // 5: PK adicionales, interpolados entre los vértices ya resueltos
            foreach (double pk in (o.Extra ?? new List<double>()).Distinct().OrderBy(x => x))
            {
                if (pk < start - 1e-9 || pk > end + 1e-9) { report.Warnings.Add("PK adicional " + pk.ToString("0.000", Inv) + " fuera del intervalo; se omite."); continue; }
                if (res.Any(v => Math.Abs(v.Pk - pk) <= LonEdit.PkTolerance)) continue;
                int k = res.FindIndex(v => v.Pk > pk);
                if (k <= 0) { report.Warnings.Add("PK adicional " + pk.ToString("0.000", Inv) + " fuera del tramo con puntos; se omite."); continue; }
                res.Insert(k, new Cand { Pk = pk, Z = Lerp(res[k - 1], res[k], pk), Code = ExtraCode });
                report.ExtraAdded++;
            }

            // 6: extremos, con los dos vértices vecinos
            if (o.Extremes)
            {
                if (res[0].Pk > start + 1e-6) res.Insert(0, new Cand { Pk = start, Z = Lerp(res[0], res[1], start) });
                int n = res.Count;
                if (res[n - 1].Pk < end - 1e-6) res.Add(new Cand { Pk = end, Z = Lerp(res[n - 2], res[n - 1], end) });
            }
            return res.Select(v => new LonPoint { Pk = v.Pk, Elevation = v.Z, Comment = v.Code }).ToList();
        }

        static bool IsZero(double z) { return Math.Abs(z) < 1e-9; }

        static double Lerp(Cand a, Cand b, double pk)
        {
            double dp = b.Pk - a.Pk;
            return Math.Abs(dp) < 1e-12 ? b.Z : a.Z + (b.Z - a.Z) * (pk - a.Pk) / dp;
        }
    }
}
