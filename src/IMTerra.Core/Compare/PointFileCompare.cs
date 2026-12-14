using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    public enum PointCompareStatus { Matched, OnlyFirst, OnlySecond }

    /// <summary>Una fila de la comparación: los nombres en cada fichero y las diferencias del segundo menos el primero.</summary>
    public sealed class PointCompareRow
    {
        public string Name1, Name2;
        public double DX = double.NaN, DY = double.NaN, DZ = double.NaN, D2 = double.NaN, D3 = double.NaN;
        /// <summary>Azimut de P1 a P2 en gon (0 = +Y, 100 = +X); NaN si la distancia en planta es 0.</summary>
        public double Azimuth = double.NaN;
        public PointCompareStatus Status;

        public string StatusText
        {
            get { return Status == PointCompareStatus.Matched ? "" : Status == PointCompareStatus.OnlyFirst ? "Solo en el primero" : "Solo en el segundo"; }
        }
    }

    public sealed class PointCompareResult
    {
        public readonly List<PointCompareRow> Rows = new List<PointCompareRow>();
        public readonly List<string> Warnings = new List<string>();
        public int Matched, OnlyFirst, OnlySecond;
        /// <summary>Mayor distancia 3D (o 2D si falta la cota) entre emparejados, y su nombre.</summary>
        public double MaxDistance;
        public string MaxName;

        public string Summary
        {
            get
            {
                var ci = CultureInfo.InvariantCulture;
                string s = Matched + " emparejados por nombre; " + OnlyFirst + " solo en el primero; " + OnlySecond + " solo en el segundo.";
                if (MaxName != null) s += " Mayor distancia: " + MaxDistance.ToString("0.000", ci) + " (punto " + MaxName + ").";
                return s;
            }
        }
    }

    /// <summary>
    /// *Comparación de puntos* de el programa de referencia (spec 055, RF-5; Funciones_probadas §71): dos ficheros de puntos emparejados por nombre (sin
    /// espacios alrededor ni mayúsculas), una fila por punto del primero en su orden y, al final, los que solo están en el segundo
    /// (el programa de referencia no los saca y compara los sin pareja con el primer punto del otro fichero: no se copia, D-6). Sin referencias de CAD.
    /// </summary>
    public static class PointFileCompare
    {
        /// <summary>Azimut en gon de un vector (0 = +Y, sentido horario).</summary>
        public static double Azimuth(double dx, double dy)
        {
            if (dx == 0 && dy == 0) return double.NaN;
            double a = Math.Atan2(dx, dy) * 200.0 / Math.PI;
            if (a < 0) a += 400.0;
            return a >= 400.0 ? a - 400.0 : a;
        }

        static string Key(string name) { return (name ?? "").Trim().ToUpperInvariant(); }

        public static PointCompareResult Compare(IList<PointRecord> first, IList<PointRecord> second)
        {
            var r = new PointCompareResult();
            var b = new Dictionary<string, PointRecord>(StringComparer.Ordinal);
            var bOrder = new List<string>();
            int repB = 0;
            foreach (var p in second ?? new List<PointRecord>())
            {
                string k = Key(p.Name);
                if (b.ContainsKey(k)) { repB++; continue; }
                b[k] = p; bOrder.Add(k);
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var used = new HashSet<string>(StringComparer.Ordinal);
            int repA = 0;
            double best = -1;
            foreach (var p in first ?? new List<PointRecord>())
            {
                string k = Key(p.Name);
                if (!seen.Add(k)) { repA++; continue; }
                var row = new PointCompareRow { Name1 = p.Name };
                PointRecord q;
                if (b.TryGetValue(k, out q))
                {
                    used.Add(k);
                    row.Name2 = q.Name; row.Status = PointCompareStatus.Matched;
                    row.DX = q.X - p.X; row.DY = q.Y - p.Y;
                    row.D2 = Math.Sqrt(row.DX * row.DX + row.DY * row.DY);
                    if (p.HasZ && q.HasZ) { row.DZ = q.Z - p.Z; row.D3 = Math.Sqrt(row.D2 * row.D2 + row.DZ * row.DZ); }
                    row.Azimuth = row.D2 > 1e-12 ? Azimuth(row.DX, row.DY) : double.NaN;
                    r.Matched++;
                    double d = double.IsNaN(row.D3) ? row.D2 : row.D3;
                    if (d > best) { best = d; r.MaxDistance = d; r.MaxName = p.Name; }
                }
                else { row.Status = PointCompareStatus.OnlyFirst; r.OnlyFirst++; }
                r.Rows.Add(row);
            }
            foreach (string k in bOrder)
            {
                if (used.Contains(k) || seen.Contains(k)) continue;
                r.Rows.Add(new PointCompareRow { Name2 = b[k].Name, Status = PointCompareStatus.OnlySecond });
                r.OnlySecond++;
            }
            if (repA > 0) r.Warnings.Add(repA + " nombres repetidos en el primer fichero: se usa el primero.");
            if (repB > 0) r.Warnings.Add(repB + " nombres repetidos en el segundo fichero: se usa el primero.");
            return r;
        }

        /// <summary>El resultado para la ventana y para guardarlo en CSV o texto.</summary>
        public static ListingTable ToListing(PointCompareResult r, int decimals = 3)
        {
            var t = new ListingTable("Comparación de puntos");
            t.Columns.Add(new ListingColumn("Número P1"));
            t.Columns.Add(new ListingColumn("Número P2"));
            t.Columns.Add(new ListingColumn("Diferencia X", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Diferencia Y", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Diferencia Z", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Distancia 2D", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Distancia 3D", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Azimut (g)", ListingAlign.Right, 4));
            t.Columns.Add(new ListingColumn("Observación"));
            foreach (var x in r.Rows) t.AddRow(x.Name1 ?? "", x.Name2 ?? "", x.DX, x.DY, x.DZ, x.D2, x.D3, x.Azimuth, x.StatusText);
            return t;
        }
    }
}
