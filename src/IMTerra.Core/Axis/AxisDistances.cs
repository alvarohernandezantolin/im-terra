using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Distancia perpendicular al eje: la normal al principal (el punto del secundario sobre ella) o la perpendicular al secundario (su pie).</summary>
    public enum DistanceMode { Principal, Secondary }

    /// <summary>Datos del cuadro «Distancias entre Ejes» (spec 062, §78.1).</summary>
    public sealed class DistanceRequest
    {
        public double StartPk, EndPk, Interval;
        /// <summary>Desplazamientos de cada eje (positivo a la derecha del sentido del PK).</summary>
        public double MainOffset, SecondaryOffset;
        public DistanceMode Mode = DistanceMode.Principal;
    }

    /// <summary>Una fila del listado: la del eje principal (sin distancia) o la del secundario (con la distancia con signo).</summary>
    public sealed class DistanceRow
    {
        public bool IsMain;
        public double Pk, Offset;
        /// <summary>Distancia con signo (positiva a la derecha); NaN en las filas del eje principal.</summary>
        public double Distance = double.NaN;
        public double X, Y;
        /// <summary>Azimut en gon.</summary>
        public double Azimuth;
    }

    /// <summary>
    /// Distancias entre dos ejes (spec 062, RF-1; §78.1 de Funciones_probadas.md): por cada PK del principal (cada intervalo) con solución, el punto del
    /// principal y el del secundario con la distancia entre ambos. Las raíces se buscan por muestreo y bisección sobre los elementos del secundario.
    /// </summary>
    public static class AxisDistances
    {
        const double KinkTol = 1e-5;

        public static List<DistanceRow> Compute(PlanAxis main, PlanAxis secondary, DistanceRequest r)
        {
            if (main == null || main.Elements.Count == 0 || secondary == null || secondary.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (r == null) throw new ArgumentNullException("r");
            if (double.IsNaN(r.Interval) || r.Interval <= 0) throw new ArgumentException("intervalo no válido");
            if (r.StartPk > r.EndPk) throw new ArgumentException("el PK inicial es mayor que el final");
            var rows = new List<DistanceRow>();
            for (int k = 0; ; k++)
            {
                double pk = r.StartPk + k * r.Interval;
                if (pk > r.EndPk + 1e-9) break;
                if (pk < main.StartPk - 1e-9 || pk > main.EndPk + 1e-9) continue;
                AxisPoint mp = AxisQuery.PointAt(main, pk);
                double azM = AzimuthAt(main, pk);
                double am = AxisMath.GonToRad(azM);
                double nx = Math.Cos(am), ny = -Math.Sin(am), tx = Math.Sin(am), ty = Math.Cos(am);
                double px = mp.X + r.MainOffset * nx, py = mp.Y + r.MainOffset * ny;

                // raíz más próxima al punto del principal
                bool found = false; double bestD2 = double.MaxValue, qx = 0, qy = 0, qs = 0; int qi = -1;
                for (int i = 0; i < secondary.Elements.Count; i++)
                {
                    var e = secondary.Elements[i];
                    int n = Math.Max(2, (int)Math.Ceiling(e.Length / 1.0));
                    double prevS = 0, prevV = 0;
                    for (int j = 0; j <= n; j++)
                    {
                        double s = e.Length * j / n;
                        double v = Value(e, s, r.SecondaryOffset, px, py, r.Mode, tx, ty);
                        if (Math.Abs(v) < 1e-9) Consider(e, i, s, r.SecondaryOffset, px, py, ref found, ref bestD2, ref qx, ref qy, ref qs, ref qi);
                        else if (j > 0 && Math.Abs(prevV) >= 1e-9 && prevV * v < 0)
                        {
                            double lo = prevS, hi = s, vlo = prevV;
                            for (int it = 0; it < 80; it++)
                            {
                                double mid = (lo + hi) / 2;
                                double vm = Value(e, mid, r.SecondaryOffset, px, py, r.Mode, tx, ty);
                                if (vm * vlo <= 0) hi = mid; else { lo = mid; vlo = vm; }
                            }
                            Consider(e, i, (lo + hi) / 2, r.SecondaryOffset, px, py, ref found, ref bestD2, ref qx, ref qy, ref qs, ref qi);
                        }
                        prevS = s; prevV = v;
                    }
                }
                if (!found) continue;

                double azS = AzimuthAtElement(secondary, qi, qs);
                double asr = AxisMath.GonToRad(azS);
                double dist = r.Mode == DistanceMode.Principal
                    ? (qx - px) * nx + (qy - py) * ny
                    : (px - qx) * Math.Cos(asr) + (py - qy) * (-Math.Sin(asr));
                rows.Add(new DistanceRow { IsMain = true, Pk = pk, Offset = r.MainOffset, X = px, Y = py, Azimuth = r.Mode == DistanceMode.Principal ? AxisMath.NormGon(azM - 100) : azM });
                // con desplazamiento del secundario, el programa de referencia da el acimut de la dirección del punto desplazado al eje: +100 g con desplazamiento negativo (§78.1);
                // el caso positivo (−100 g) es una hipótesis por simetría
                double azRow = AxisMath.NormGon(azS - 100 * Math.Sign(r.SecondaryOffset));
                rows.Add(new DistanceRow { IsMain = false, Pk = secondary.Elements[qi].Pk + qs, Offset = r.SecondaryOffset, Distance = dist, X = qx, Y = qy, Azimuth = azRow });
            }
            return rows;
        }

        /// <summary>El listado de la ventana «Distancias entre Ejes»: PK, RET, Dist., Coord.X, Coord.Y y Azimut (g).</summary>
        public static ListingTable ToTable(IList<DistanceRow> rows)
        {
            var t = new ListingTable("Distancias entre Ejes");
            t.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("RET", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Dist.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Coord.X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Coord.Y", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Azimut (g)", ListingAlign.Right, 4));
            foreach (var r in rows) t.AddRow(r.Pk, r.Offset, r.IsMain ? (object)null : r.Distance, r.X, r.Y, r.Azimuth);
            return t;
        }

        /// <summary>Azimut del eje en el PK; en un quiebre (nodo con distinto acimut a un lado y otro) la media de los dos (§78.1).</summary>
        public static double AzimuthAt(PlanAxis axis, double pk)
        {
            var els = axis.Elements;
            for (int i = 1; i < els.Count; i++)
                if (Math.Abs(pk - els[i].Pk) < KinkTol) return Mean(els[i - 1].EndAzimuth, els[i].Azimuth);
            return AxisQuery.PointAt(axis, pk).Azimuth;
        }

        /// <summary>Azimut en el elemento <paramref name="i"/> a la distancia s del inicio, con la media en los quiebres de sus extremos.</summary>
        static double AzimuthAtElement(PlanAxis axis, int i, double s)
        {
            var els = axis.Elements; var e = els[i];
            if (s < KinkTol && i > 0) return Mean(els[i - 1].EndAzimuth, e.Azimuth);
            if (e.Length - s < KinkTol && i + 1 < els.Count) return Mean(e.EndAzimuth, els[i + 1].Azimuth);
            double x, y, az; e.PointAt(s, out x, out y, out az);
            return az;
        }

        static double Mean(double a, double b) { return AxisMath.NormGon(a + AxisMath.DiffGon(b, a) / 2); }

        /// <summary>Punto del elemento desplazado y su azimut.</summary>
        static void Offsetted(AxisElement e, double s, double offset, out double x, out double y, out double az)
        {
            e.PointAt(s, out x, out y, out az);
            double a = AxisMath.GonToRad(az);
            x += offset * Math.Cos(a); y += offset * (-Math.Sin(a));
        }

        /// <summary>Función cuya raíz es la solución: (Q − P)·T del principal (modo Principal) o (Q − P)·T del secundario (modo Secundario).</summary>
        static double Value(AxisElement e, double s, double offset, double px, double py, DistanceMode mode, double tx, double ty)
        {
            double x, y, az; Offsetted(e, s, offset, out x, out y, out az);
            if (mode == DistanceMode.Principal) return (x - px) * tx + (y - py) * ty;
            double a = AxisMath.GonToRad(az);
            return (x - px) * Math.Sin(a) + (y - py) * Math.Cos(a);
        }

        static void Consider(AxisElement e, int index, double s, double offset, double px, double py, ref bool found, ref double bestD2, ref double qx, ref double qy, ref double qs, ref int qi)
        {
            double x, y, az; Offsetted(e, s, offset, out x, out y, out az);
            double d2 = (x - px) * (x - px) + (y - py) * (y - py);
            if (!found || d2 < bestD2 - 1e-12) { found = true; bestD2 = d2; qx = x; qy = y; qs = s; qi = index; }
        }
    }
}
