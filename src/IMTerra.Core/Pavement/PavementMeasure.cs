using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Regla para pasar de las superficies de dos P.K. consecutivos al volumen del tramo.</summary>
    public enum VolumeRule
    {
        /// <summary>Superficie del P.K. × distancia al siguiente (lo que hace el programa de referencia por defecto; el último P.K. vale 0).</summary>
        NextDistance,
        /// <summary>Media de las superficies de los dos P.K. × distancia.</summary>
        MeanAreas,
        /// <summary>Fórmula del prismatoide con la sección del punto medio (d/6 · (A0 + 4·Am + A1)).</summary>
        Prismatoid
    }

    /// <summary>Opciones de la medición de capas (spec 032b1, RF-6).</summary>
    public sealed class PavementMeasureOptions
    {
        public VolumeRule Rule = VolumeRule.NextDistance;
        /// <summary>Incluir las bermas (los carriles y arcenes siempre se incluyen).</summary>
        public bool IncludeVerges = true;
        /// <summary>Librería de materiales para el factor de esponjamiento (null: factor 1).</summary>
        public MaterialLibrary Library;
        /// <summary>Factor por abreviatura del material; si se da, manda sobre <see cref="Library"/> (oráculos).</summary>
        public Func<string, double> FactorOverride;
    }

    /// <summary>Medición de una capa en un P.K. (suma de los vectores de ambos lados con el mismo nombre de capa).</summary>
    public sealed class PavementRow
    {
        public double Pk;
        public string Layer = "", Material = "";
        public double Area, Volume, FactorVolume;
    }

    /// <summary>Resultado de la medición de capas.</summary>
    public sealed class PavementMeasurement
    {
        public readonly List<PavementRow> Rows = new List<PavementRow>();
        public double TotalVolume { get { return Rows.Sum(r => r.Volume); } }
        public double TotalFactorVolume { get { return Rows.Sum(r => r.FactorVolume); } }
        /// <summary>Volumen por capa (nombre), en orden de aparición.</summary>
        public List<KeyValuePair<string, double>> VolumeByLayer()
        {
            return Rows.GroupBy(r => r.Layer).Select(g => new KeyValuePair<string, double>(g.Key, g.Sum(r => r.Volume))).ToList();
        }
        /// <summary>Volumen con factor por material (abreviatura), en orden de aparición.</summary>
        public List<KeyValuePair<string, double>> FactorVolumeByMaterial()
        {
            return Rows.GroupBy(r => r.Material).Select(g => new KeyValuePair<string, double>(g.Key, g.Sum(r => r.FactorVolume))).ToList();
        }
    }

    /// <summary>
    /// Superficies y volúmenes de las capas de firme por P.K. (spec 032b1, RF-5 y RF-6; <c>Funciones_probadas.md</c> §49): superficie de cada capa en el P.K. y volumen =
    /// superficie × distancia al P.K. siguiente (el último vale 0). el programa de referencia da la mitad en «Mezcla B.»; ese caso se documenta como reserva y no se reproduce.
    /// </summary>
    public static class PavementMeasure
    {
        /// <summary>Lista de P.K. a medir: inicio, fin, múltiplos del intervalo y puntos singulares dentro del rango, ordenados y sin repetir (1 mm).</summary>
        public static List<double> PkList(double from, double to, double interval, IEnumerable<double> singulars)
        {
            if (double.IsNaN(from) || double.IsNaN(to) || to < from) throw new ArgumentException("rango de P.K. no válido");
            if (!(interval > 0)) throw new ArgumentException("el intervalo debe ser positivo");
            if ((to - from) / interval > 1e6) throw new ArgumentException("demasiados P.K. (intervalo demasiado pequeño)");
            var all = new List<double> { from, to };
            for (double p = Math.Ceiling(from / interval - 1e-9) * interval; p <= to + 1e-9; p += interval) all.Add(p);
            if (singulars != null) all.AddRange(singulars.Where(s => s >= from && s <= to));
            all.Sort();
            var res = new List<double>();
            foreach (double p in all)
                if (res.Count == 0 || p - res[res.Count - 1] > 0.0005) res.Add(Math.Min(Math.Max(p, from), to));
            return res;
        }

        /// <summary>Superficie por capa de un P.K. (suma de los vectores con el mismo nombre de capa y material), en orden de aparición.</summary>
        public static List<PavementRow> Areas(PavementSection ps, PavementMeasureOptions opt)
        {
            var rows = new List<PavementRow>();
            foreach (var l in ps.Layers)
            {
                if (opt != null && !opt.IncludeVerges && l.Kind == PlatformKind.Verge) continue;
                var r = rows.FirstOrDefault(q => q.Layer == l.Name && q.Material == l.Material);
                if (r == null) { r = new PavementRow { Pk = ps.Pk, Layer = l.Name, Material = l.Material }; rows.Add(r); }
                r.Area += l.Area;
            }
            return rows;
        }

        static double Factor(PavementMeasureOptions o, string material)
        {
            if (o.FactorOverride != null) return o.FactorOverride(material);
            var m = o.Library == null ? null : o.Library.FindByCode(material);
            return m == null ? 1 : m.Swelling;
        }

        /// <summary>Mide las capas en los P.K. dados (ordenados, ≥ 1); <paramref name="sectionAt"/> da la sección de capas de cada P.K.</summary>
        public static PavementMeasurement Measure(IList<double> pks, Func<double, PavementSection> sectionAt, PavementMeasureOptions opt)
        {
            if (pks == null || pks.Count == 0) throw new ArgumentException("no hay P.K. que medir");
            if (sectionAt == null) throw new ArgumentException("falta la sección");
            opt = opt ?? new PavementMeasureOptions();
            var res = new PavementMeasurement();
            var areas = pks.Select(p => Areas(sectionAt(p), opt)).ToList();
            for (int i = 0; i < pks.Count; i++)
            {
                double d = i + 1 < pks.Count ? pks[i + 1] - pks[i] : 0;
                foreach (var a in areas[i])
                {
                    double vol = 0;
                    if (d > 0)
                    {
                        var next = areas[i + 1].FirstOrDefault(q => q.Layer == a.Layer && q.Material == a.Material);
                        double a1 = next == null ? 0 : next.Area;
                        if (opt.Rule == VolumeRule.NextDistance) vol = a.Area * d;
                        else if (opt.Rule == VolumeRule.MeanAreas) vol = (a.Area + a1) / 2 * d;
                        else
                        {
                            var mid = Areas(sectionAt((pks[i] + pks[i + 1]) / 2), opt).FirstOrDefault(q => q.Layer == a.Layer && q.Material == a.Material);
                            vol = d / 6 * (a.Area + 4 * (mid == null ? 0 : mid.Area) + a1);
                        }
                    }
                    res.Rows.Add(new PavementRow { Pk = pks[i], Layer = a.Layer, Material = a.Material, Area = a.Area, Volume = vol, FactorVolume = vol * Factor(opt, a.Material) });
                }
            }
            return res;
        }
    }

    /// <summary>Listados de la medición de capas (spec 032b1, RF-7), con el formato de «Medición de Capas de Firme» de el programa de referencia.</summary>
    public static class PavementListing
    {
        static string N(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        /// <summary>Texto por P.K.: una línea por P.K. y capa (P.K., capa, superficie, volumen, volumen con factor) y «Volumen Total».</summary>
        public static string ByPk(PavementMeasurement m)
        {
            var sb = new StringBuilder();
            foreach (var r in m.Rows)
                sb.Append(N(r.Pk).PadLeft(9)).Append('\t').Append(r.Layer.PadRight(20)).Append('\t').Append(N(r.Area).PadLeft(10)).Append('\t').Append(N(r.Volume).PadLeft(10)).Append('\t').Append(N(r.FactorVolume).PadLeft(10)).Append("\r\n");
            sb.Append("Volumen Total: ").Append(N(m.TotalVolume)).Append(" m3\r\n");
            return sb.ToString();
        }

        /// <summary>Texto por material: una línea por capa con su volumen y volumen con factor, y «Volumen Total».</summary>
        public static string ByMaterial(PavementMeasurement m)
        {
            var sb = new StringBuilder();
            foreach (var g in m.Rows.GroupBy(r => r.Layer))
                sb.Append(g.Key.PadRight(20)).Append('\t').Append(N(g.Sum(r => r.Volume)).PadLeft(12)).Append('\t').Append(N(g.Sum(r => r.FactorVolume)).PadLeft(12)).Append("\r\n");
            sb.Append("Volumen Total: ").Append(N(m.TotalVolume)).Append(" m3\r\n");
            return sb.ToString();
        }

        /// <summary>CSV (punto y coma, UTF-8): cabecera y una fila por P.K. y capa, o por capa si <paramref name="byMaterial"/>.</summary>
        public static string Csv(PavementMeasurement m, bool byMaterial)
        {
            var sb = new StringBuilder();
            if (byMaterial)
            {
                sb.Append("Capa;Material;Volumen;Volumen con factor\r\n");
                foreach (var g in m.Rows.GroupBy(r => r.Layer + "\u0001" + r.Material))
                {
                    var f = g.First();
                    sb.Append(f.Layer).Append(';').Append(f.Material).Append(';').Append(N(g.Sum(r => r.Volume))).Append(';').Append(N(g.Sum(r => r.FactorVolume))).Append("\r\n");
                }
            }
            else
            {
                sb.Append("PK;Capa;Material;Superficie;Volumen;Volumen con factor\r\n");
                foreach (var r in m.Rows)
                    sb.Append(N(r.Pk)).Append(';').Append(r.Layer).Append(';').Append(r.Material).Append(';').Append(N(r.Area)).Append(';').Append(N(r.Volume)).Append(';').Append(N(r.FactorVolume)).Append("\r\n");
            }
            return sb.ToString();
        }
    }
}
