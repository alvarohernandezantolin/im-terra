using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una fila de la tabla «Diferencia de Cotas» de el programa de referencia (§25.12).</summary>
    public class CompareRow
    {
        public string Name;
        public double X, Y, Z;
        /// <summary>Cota de la superficie; <c>null</c> si el punto cae fuera de ella (o no tiene cota).</summary>
        public double? SurfaceZ;
        /// <summary>Cota del punto menos cota de la superficie (positivo = el punto está por encima); <c>null</c> si no hay.</summary>
        public double? Diff;
    }

    public class CompareResult
    {
        public List<CompareRow> Rows = new List<CompareRow>();
        /// <summary>Puntos fuera de la superficie (o sin cota): se listan con «--».</summary>
        public int Outside;
        public int Compared;
        public double Max, Min, Mean;
        public List<string> Warnings = new List<string>();

        public static readonly string[] Header = { "Núm.", "Coord. X", "Coord. Y", "Coord. Z", "Cota Sup.", "Z - CS" };

        static string F3(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        /// <summary>La tabla como textos (3 decimales; «--» fuera de la superficie), como se ve en el programa de referencia.</summary>
        public List<string[]> ToTable()
        {
            return Rows.Select(r => new[] { r.Name, F3(r.X), F3(r.Y), double.IsNaN(r.Z) ? "--" : F3(r.Z), r.SurfaceZ.HasValue ? F3(r.SurfaceZ.Value) : "--", r.Diff.HasValue ? F3(r.Diff.Value) : "--" }).ToList();
        }

        /// <summary>Resumen propio (el programa de referencia no lo da): máximo, mínimo, media y puntos fuera.</summary>
        public string Summary
        {
            get
            {
                if (Compared == 0) return Rows.Count + " puntos, ninguno dentro de la superficie.";
                return Rows.Count + " puntos: " + Compared + " comparados, " + Outside + " fuera de la superficie; diferencia máxima " + F3(Max) + ", mínima " + F3(Min) + ", media " + F3(Mean) + ".";
            }
        }
    }

    /// <summary>Comparar los puntos con una superficie (spec 021, RF-15, Funciones_probadas §25.12).</summary>
    public static class SurfaceCompare
    {
        public static CompareResult Compare(IEnumerable<EditPoint> points, SurfaceZ surface)
        {
            var res = new CompareResult();
            if (surface == null) { res.Warnings.Add("No hay superficie."); return res; }
            double sum = 0;
            foreach (var p in PointNames.Sort(points))
            {
                var row = new CompareRow { Name = p.Name, X = p.X, Y = p.Y, Z = p.Z };
                double zs;
                if (surface(p.X, p.Y, out zs) && !double.IsNaN(zs))
                {
                    row.SurfaceZ = zs;
                    if (p.HasZ) row.Diff = p.Z - zs;
                }
                if (row.Diff.HasValue)
                {
                    double d = row.Diff.Value;
                    if (res.Compared == 0) { res.Max = res.Min = d; }
                    else { if (d > res.Max) res.Max = d; if (d < res.Min) res.Min = d; }
                    sum += d;
                    res.Compared++;
                }
                else res.Outside++;
                res.Rows.Add(row);
            }
            if (res.Compared > 0) res.Mean = sum / res.Compared;
            return res;
        }
    }
}
