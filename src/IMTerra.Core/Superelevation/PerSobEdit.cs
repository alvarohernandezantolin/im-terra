using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Edición de un .PER (spec 028, RF-3): insertar, borrar, modificar, desplazar el PK inicial e invertir. PK crecientes y sin repetidos.</summary>
    public static class PerEdit
    {
        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static int IndexOf(PerDocument d, double pk)
        {
            for (int i = 0; i < d.Rows.Count; i++) if (Math.Abs(d.Rows[i].Pk - pk) < 5e-4) return i;
            return -1;
        }

        /// <summary>Comprueba que los PK crecen y que no hay dos filas en el mismo PK.</summary>
        public static void Validate(PerDocument d)
        {
            for (int i = 1; i < d.Rows.Count; i++)
                if (d.Rows[i].Pk <= d.Rows[i - 1].Pk + 5e-4) throw new ArgumentException("El PK " + F(d.Rows[i].Pk) + " está repetido o no es creciente: no puede haber dos vértices en un mismo PK.");
        }

        public static void Insert(PerDocument d, double pk, double left, double right, bool bombeo)
        {
            if (IndexOf(d, pk) >= 0) throw new ArgumentException("Ya hay un vértice en el PK " + F(pk) + ".");
            int at = 0; while (at < d.Rows.Count && d.Rows[at].Pk < pk) at++;
            d.Rows.Insert(at, new PerRow { Pk = pk, Left = left, Right = right, Mark = bombeo ? "B" : null });
        }

        public static void Remove(PerDocument d, double pk)
        {
            int i = IndexOf(d, pk);
            if (i < 0) throw new ArgumentException("No hay ningún vértice en el PK " + F(pk) + ".");
            if (d.Rows.Count == 1) throw new ArgumentException("El fichero no puede quedarse sin vértices.");
            d.Rows.RemoveAt(i);
        }

        public static void Modify(PerDocument d, double pk, double left, double right, bool bombeo)
        {
            int i = IndexOf(d, pk);
            if (i < 0) throw new ArgumentException("No hay ningún vértice en el PK " + F(pk) + ".");
            d.Rows[i].Left = left; d.Rows[i].Right = right; d.Rows[i].Mark = bombeo ? "B" : null;
        }

        /// <summary>Cambia el PK inicial (desplaza todos los vértices).</summary>
        public static void ShiftStart(PerDocument d, double newStart)
        {
            double delta = newStart - d.Rows[0].Pk;
            foreach (var r in d.Rows) r.Pk += delta;
        }

        /// <summary>Intercambia izquierda y derecha manteniendo el bombeo (las filas −B/−B no cambian).</summary>
        public static void Invert(PerDocument d)
        {
            foreach (var r in d.Rows)
            {
                double l = r.Left;
                r.Left = r.Right + 0.0;
                r.Right = l + 0.0;
            }
        }
    }

    /// <summary>Edición de un .SOB (spec 028, RF-3).</summary>
    public static class SobEdit
    {
        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static int IndexOf(SobDocument d, double pk)
        {
            for (int i = 0; i < d.Rows.Count; i++) if (Math.Abs(d.Rows[i].Pk - pk) < 5e-4) return i;
            return -1;
        }

        public static void Validate(SobDocument d)
        {
            for (int i = 1; i < d.Rows.Count; i++)
                if (d.Rows[i].Pk <= d.Rows[i - 1].Pk + 5e-4) throw new ArgumentException("El PK " + F(d.Rows[i].Pk) + " está repetido o no es creciente.");
        }

        public static void Insert(SobDocument d, double pk, double left, double right)
        {
            if (left < 0 || right < 0) throw new ArgumentException("El sobreancho no puede ser negativo.");
            if (IndexOf(d, pk) >= 0) throw new ArgumentException("Ya hay un vértice en el PK " + F(pk) + ".");
            int at = 0; while (at < d.Rows.Count && d.Rows[at].Pk < pk) at++;
            d.Rows.Insert(at, new SobRow { Pk = pk, Left = left, Right = right });
        }

        public static void Remove(SobDocument d, double pk)
        {
            int i = IndexOf(d, pk);
            if (i < 0) throw new ArgumentException("No hay ningún vértice en el PK " + F(pk) + ".");
            if (d.Rows.Count == 1) throw new ArgumentException("El fichero no puede quedarse sin vértices.");
            d.Rows.RemoveAt(i);
        }

        public static void Modify(SobDocument d, double pk, double left, double right)
        {
            if (left < 0 || right < 0) throw new ArgumentException("El sobreancho no puede ser negativo.");
            int i = IndexOf(d, pk);
            if (i < 0) throw new ArgumentException("No hay ningún vértice en el PK " + F(pk) + ".");
            d.Rows[i].Left = left; d.Rows[i].Right = right;
        }

        public static void ShiftStart(SobDocument d, double newStart)
        {
            double delta = newStart - d.Rows[0].Pk;
            foreach (var r in d.Rows) r.Pk += delta;
        }
    }

    /// <summary>Listado de un .PER o .SOB por intervalo, PK sueltos o todos los vértices, con interpolación lineal (spec 028, RF-2).</summary>
    public static class PerSobListing
    {
        public sealed class Row
        {
            public double Pk, Left, Right;
            public bool IsVertex;
        }

        static double Lerp(IList<double[]> rows, double pk, int col)
        {
            int lo = 0, hi = rows.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (rows[mid][0] <= pk) lo = mid; else hi = mid; }
            double p0 = rows[lo][0], p1 = rows[hi][0];
            return p1 - p0 < 1e-12 ? rows[hi][col] : rows[lo][col] + (rows[hi][col] - rows[lo][col]) * (pk - p0) / (p1 - p0);
        }

        static List<double[]> Raw(PerDocument d) { var l = new List<double[]>(); foreach (var r in d.Rows) l.Add(new[] { r.Pk, r.Left, r.Right }); return l; }
        static List<double[]> Raw(SobDocument d) { var l = new List<double[]>(); foreach (var r in d.Rows) l.Add(new[] { r.Pk, r.Left, r.Right }); return l; }

        static List<Row> Build(List<double[]> rows, IEnumerable<double> pks)
        {
            var res = new List<Row>();
            double a = rows[0][0], b = rows[rows.Count - 1][0];
            foreach (double pk in pks)
            {
                if (pk < a - 1e-9 || pk > b + 1e-9) throw new ArgumentException("El PK " + pk.ToString("0.###", CultureInfo.InvariantCulture) + " queda fuera del fichero (" + a.ToString("0.###", CultureInfo.InvariantCulture) + " a " + b.ToString("0.###", CultureInfo.InvariantCulture) + ").");
                bool vertex = false;
                foreach (var r in rows) if (Math.Abs(r[0] - pk) < 5e-4) vertex = true;
                double q = Math.Min(Math.Max(pk, a), b);
                res.Add(new Row { Pk = pk, Left = Lerp(rows, q, 1), Right = Lerp(rows, q, 2), IsVertex = vertex });
            }
            return res;
        }

        static List<double> Interval(List<double[]> rows, double interval)
        {
            if (!(interval > 0)) throw new ArgumentException("El intervalo debe ser positivo.");
            double a = rows[0][0], b = rows[rows.Count - 1][0];
            if ((b - a) / interval > 200000) throw new ArgumentException("Demasiadas filas: aumente el intervalo.");
            var l = new List<double> { a };
            for (double pk = Math.Ceiling(a / interval + 1e-9) * interval; pk < b - 1e-9; pk += interval) if (pk > a + 1e-9) l.Add(pk);
            l.Add(b);
            return l;
        }

        static List<double> Pks(List<double[]> r) { var l = new List<double>(); foreach (var x in r) l.Add(x[0]); return l; }

        public static List<Row> AtVertices(PerDocument d) { var r = Raw(d); return Build(r, Pks(r)); }
        public static List<Row> AtVertices(SobDocument d) { var r = Raw(d); return Build(r, Pks(r)); }
        public static List<Row> AtInterval(PerDocument d, double interval) { var r = Raw(d); return Build(r, Interval(r, interval)); }
        public static List<Row> AtInterval(SobDocument d, double interval) { var r = Raw(d); return Build(r, Interval(r, interval)); }
        public static List<Row> AtPks(PerDocument d, IEnumerable<double> pks) { return Build(Raw(d), pks); }
        public static List<Row> AtPks(SobDocument d, IEnumerable<double> pks) { return Build(Raw(d), pks); }
    }
}
