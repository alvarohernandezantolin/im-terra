using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Cómo se miden las superficies de Transversales y Taludes: en planta, desarrolladas o como longitudes (spec 038, RF-10).</summary>
    public enum AreaCalc { Plan, Developed, Length }

    /// <summary>Fila de un listado de dos filas por PK: valor del tramo hasta el PK siguiente y acumulado.</summary>
    public sealed class TramoRow
    {
        public double Pk, Distance;
        public double[] Tramo, Acc;
    }

    /// <summary>Tabla de tramos (Plataforma, Transversales, Taludes): una fila por PK salvo el último, columnas, totales y totales extra.</summary>
    public sealed class TramoTable
    {
        public string Title = "";
        public string[] Columns = new string[0];
        public readonly List<TramoRow> Rows = new List<TramoRow>();
        /// <summary>Total de cada columna (el acumulado del último tramo).</summary>
        public double[] Totals = new double[0];
        /// <summary>Nombre de cada total del pie, uno por columna salvo que se indique otra cosa, y los totales extra (longitud de cuneta y de muro).</summary>
        public string[] TotalNames = new string[0];
        public readonly List<KeyValuePair<string, double>> Extras = new List<KeyValuePair<string, double>>();
        public string TotalsHeader = "TOTALES", ValueHeader = "Valor";
    }

    /// <summary>Fila del Listado de Áreas: valores del PK (T.Vegetal, Terraplén, Des.Tierra, Des.Tránsito, Des.Roca) y de ocupación y asiento del tramo anterior.</summary>
    public sealed class AreasRow
    {
        public double Pk;
        public double TopSoil, Fill, Earth, Transit, Rock, Occupation, Settlement;
    }

    public sealed class AreasResult
    {
        public readonly List<AreasRow> Rows = new List<AreasRow>();
        public double OccupationTotal, SettlementTotal;
    }

    /// <summary>Las cuatro tablas de «Mediciones ▸ Áreas» (spec 038, RF-3, RF-4, RF-7 a RF-10) a partir de un perfil de proyecto por PK.</summary>
    public static class AreasTables
    {
        public static readonly string[] AreasColumns = { "T.Vegetal", "Terraplén", "Des. Tierra", "Des. Tránsito", "Des. Roca", "Sup. Ocupación", "As. Terraplén" };
        public static readonly string[] TransversalColumns = { "C.Terraplén", "C.Desmonte", "Terraplén", "Desmonte", "Muro Izq", "Muro Der", "Cuneta Izq", "Cuneta Der" };
        public static readonly string[] SlopeColumns = { "Terraplén Izq.", "Terraplén Der.", "Desmonte Izq.", "Desmonte Der.", "Des. Tierra", "Des. Tránsito", "Des. Roca" };

        /// <summary>Distancia entre dos PK con los PK redondeados al milímetro, como el programa de referencia (§50).</summary>
        static double Dist(double a, double b) { return Math.Round(b, 3) - Math.Round(a, 3); }

        static void CheckInput(IList<double> pks, IList<ProjectProfile> profiles)
        {
            if (pks == null || pks.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K.");
            if (profiles == null || profiles.Count != pks.Count) throw new ArgumentException("Debe haber un perfil de proyecto por P.K.");
        }

        /// <summary>Listado de Áreas: una fila por PK; ocupación y asiento son del tramo desde el PK anterior (el primero vale 0) [APP §53].</summary>
        public static AreasResult Areas(IList<double> pks, IList<ProjectProfile> profiles, AreaOptions options, double earth, double transit, double topsoil)
        {
            CheckInput(pks, profiles);
            var res = new AreasResult();
            ProfileAreas prev = null;
            for (int i = 0; i < pks.Count; i++)
            {
                var a = AreaMeasure.Measure(profiles[i], options, earth, transit, topsoil);
                var row = new AreasRow { Pk = pks[i], TopSoil = a.Topsoil, Fill = a.Fill, Earth = a.Earth, Transit = a.Transit, Rock = a.Rock };
                if (prev != null)
                {
                    double d = Dist(pks[i - 1], pks[i]);
                    row.Occupation = (prev.PlanWidth + a.PlanWidth) / 2 * d;
                    row.Settlement = (prev.FillBaseWidth + a.FillBaseWidth) / 2 * d;
                }
                res.OccupationTotal += row.Occupation; res.SettlementTotal += row.Settlement;
                res.Rows.Add(row);
                prev = a;
            }
            return res;
        }

        /// <summary>Tabla de tramos genérica: el valor del PK × la distancia al siguiente (o el valor tal cual con <paramref name="perDistance"/> falso).</summary>
        static TramoTable Build(IList<double> pks, Func<int, double[]> valuesAt, string[] columns, bool perDistance)
        {
            var t = new TramoTable { Columns = columns };
            var acc = new double[columns.Length];
            for (int i = 0; i + 1 < pks.Count; i++)
            {
                double d = Dist(pks[i], pks[i + 1]);
                var v = valuesAt(i);
                var row = new TramoRow { Pk = pks[i], Distance = d, Tramo = new double[columns.Length], Acc = new double[columns.Length] };
                for (int c = 0; c < columns.Length; c++) { row.Tramo[c] = v[c] * (perDistance ? d : 1); acc[c] += row.Tramo[c]; row.Acc[c] = acc[c]; }
                t.Rows.Add(row);
            }
            t.Totals = (double[])acc.Clone();
            return t;
        }

        /// <summary>Mediciones de Plataforma: una columna por vector (<paramref name="include"/> elige cuáles; null = todos) [APP §53, RF-7].</summary>
        public static TramoTable Platform(IList<double> pks, IList<ProjectProfile> profiles, bool developed, Func<string, bool> include)
        {
            CheckInput(pks, profiles);
            var names = new List<string>();
            var per = new List<Dictionary<string, double>>();
            foreach (var p in profiles)
            {
                var d = new Dictionary<string, double>();
                foreach (var w in PlatformMeasure.Widths(p))
                {
                    if (include != null && !include(w.Name)) continue;
                    d[w.Name] = developed ? w.Developed : w.Plan;
                    if (!names.Contains(w.Name)) names.Add(w.Name);
                }
                per.Add(d);
            }
            names.Sort(StringComparer.Ordinal);
            var t = Build(pks, i => names.Select(n => per[i].ContainsKey(n) ? per[i][n] : 0).ToArray(), names.ToArray(), true);
            t.Title = developed ? "Superficie Desarrollada" : "Plataforma: Superficie en planta";
            t.TotalsHeader = "Vectores de Plataforma"; t.ValueHeader = "TOTALES";
            t.TotalNames = names.ToArray();
            return t;
        }

        /// <summary>Mediciones de Transversales (superficies en planta o desarrolladas, o longitudes) con la polilínea de la capa elegida (<paramref name="top"/> = rasante) [APP §53, RF-8].</summary>
        public static TramoTable Transversals(IList<double> pks, IList<ProjectProfile> profiles, AreaCalc calc, bool top)
        {
            CheckInput(pks, profiles);
            var vals = profiles.Select(p => CoronationMeasure.Transversals(p, top, calc == AreaCalc.Developed)).ToList();
            var t = Build(pks, i => new[] { vals[i].CoronationFill, vals[i].CoronationCut, vals[i].SlopeFill, vals[i].SlopeCut, vals[i].WallLeft, vals[i].WallRight, vals[i].DitchLeft, vals[i].DitchRight }, TransversalColumns, calc != AreaCalc.Length);
            string unit = calc == AreaCalc.Length ? " (m)" : " (m2)";
            t.Title = "Listado de Mediciones de Transversales" + (calc == AreaCalc.Developed ? " - Superficie" : calc == AreaCalc.Plan ? " en Planta - Superficie" : " en Planta - Longitud");
            t.TotalNames = new[] { "Coronación de Terraplén", "Coronación de Desmonte", "Taludes de Terraplén", "Taludes de Desmonte", "Muro Izq.", "Muro Der.", "Cuneta Izq.", "Cuneta Der." }.Select(n => n + unit).ToArray();
            // longitud a lo largo del eje de cuneta y de muro de cada lado
            double dl = 0, dr = 0, wl = 0, wr = 0;
            for (int i = 0; i + 1 < pks.Count; i++)
            {
                double d = Dist(pks[i], pks[i + 1]);
                if (vals[i].HasDitchLeft && vals[i + 1].HasDitchLeft) dl += d; if (vals[i].HasDitchRight && vals[i + 1].HasDitchRight) dr += d; // solo cuenta el tramo con cuneta en sus dos PK (§53)
                if (vals[i].HasWallLeft && vals[i + 1].HasWallLeft) wl += d; if (vals[i].HasWallRight && vals[i + 1].HasWallRight) wr += d;
            }
            t.Extras.Add(new KeyValuePair<string, double>("Longitud de cuneta izquierda en planta (m)", dl));
            t.Extras.Add(new KeyValuePair<string, double>("Longitud de cuneta derecha en planta (m)", dr));
            t.Extras.Add(new KeyValuePair<string, double>("Longitud de muro a izquierda (m)", wl));
            t.Extras.Add(new KeyValuePair<string, double>("Longitud de muro a derecha (m)", wr));
            return t;
        }

        /// <summary>Mediciones de Taludes (solo taludes reales; el desmonte desglosado por tipo de terreno) [APP §53, RF-9].</summary>
        public static TramoTable Slopes(IList<double> pks, IList<ProjectProfile> profiles, AreaCalc calc, double earth, double transit)
        {
            CheckInput(pks, profiles);
            var vals = profiles.Select(p => CoronationMeasure.Slopes(p, calc == AreaCalc.Developed, earth, transit)).ToList();
            var t = Build(pks, i => new[] { vals[i].FillLeft, vals[i].FillRight, vals[i].CutLeft, vals[i].CutRight, vals[i].Earth, vals[i].Transit, vals[i].Rock }, SlopeColumns, calc != AreaCalc.Length);
            t.Title = "Listado de Mediciones de Taludes - " + (calc == AreaCalc.Length ? "Longitudes" : "Áreas");
            t.TotalsHeader = "Taludes"; t.ValueHeader = calc == AreaCalc.Length ? "Longitud" : "Superficie";
            t.TotalNames = new[] { "Terraplén Izquierdo", "Terraplén Derecho", "Desmonte Izquierdo", "Desmonte Derecho", "Tierras", "Tránsito", "Roca" };
            return t;
        }
    }
}
