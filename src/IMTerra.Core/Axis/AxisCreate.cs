using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Ejes que se crean por construcción (spec 060): el eje circular de <i>Ejes ▸ Crear eje ▸ Eje Circular</i>.</summary>
    public static class AxisCreate
    {
        /// <summary>
        /// Eje circular de el programa de referencia (§76.4): cuatro arcos de cuarto de vuelta de radio |<paramref name="radius"/>| desde el origen, que se proyecta
        /// sobre la circunferencia; se recorre a derechas (radio positivo) o a izquierdas. El PK inicial es <paramref name="startPk"/>.
        /// </summary>
        /// <exception cref="ArgumentException">Radio no positivo o origen igual al centro.</exception>
        public static PlanAxis Circular(double cx, double cy, double radius, double ox, double oy, double startPk, bool right)
        {
            if (!(radius > 0) || double.IsInfinity(radius)) throw new ArgumentException("el radio debe ser un número positivo");
            double dx = ox - cx, dy = oy - cy, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 1e-9) throw new ArgumentException("el origen coincide con el centro");
            double radial = AxisMath.AzimuthGon(dx, dy);
            double x = cx + radius * dx / d, y = cy + radius * dy / d;
            double az = AxisMath.NormGon(radial + (right ? 100 : -100));
            double signed = right ? radius : -radius, quarter = Math.PI * radius / 2, pk = startPk;
            var axis = new PlanAxis();
            for (int k = 0; k < 4; k++)
            {
                var arc = AxisElement.NewArc(pk, x, y, az, quarter, signed);
                axis.Elements.Add(arc);
                arc.EndPoint(out x, out y); az = arc.EndAzimuth; pk += quarter;
            }
            return axis;
        }
    }

    /// <summary>
    /// Vértices de la polilínea de un eje (un vértice por recta o curva, con el arco como bulge, y la clotoide discretizada) y su paralela
    /// (spec 060, RF-1 y RF-9): como el programa de referencia (§76.5), la paralela tiene los mismos vértices y bulges, cada vértice desplazado por la normal de su
    /// rumbo (+ a la derecha).
    /// </summary>
    public sealed class AxisPolyline
    {
        public readonly List<double> X = new List<double>(), Y = new List<double>(), Bulge = new List<double>();
        /// <summary>PK y rumbo (gon) de cada vértice.</summary>
        public readonly List<double> Pk = new List<double>(), Azimuth = new List<double>();

        /// <summary>Los vértices del eje, con la clotoide discretizada cada <paramref name="clothoidInterval"/> (al menos en dos tramos).</summary>
        public static AxisPolyline Of(PlanAxis axis, double clothoidInterval)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (!(clothoidInterval > 0)) clothoidInterval = 1.0;
            var v = new AxisPolyline();
            foreach (var e in axis.Elements)
            {
                if (e.Kind == AxisKind.Clothoid)
                {
                    // un vértice cada intervalo exacto desde el inicio (el programa de referencia, §76.5); el último tramo es más corto
                    int n = (int)Math.Max(2, Math.Ceiling(e.Length / clothoidInterval - 1e-9));
                    for (int k = 0; k < n; k++)
                    {
                        double s = Math.Min(e.Length, k * clothoidInterval);
                        double px, py, pa; e.PointAt(s, out px, out py, out pa);
                        v.X.Add(px); v.Y.Add(py); v.Bulge.Add(0); v.Pk.Add(e.Pk + s); v.Azimuth.Add(pa);
                    }
                    continue;
                }
                v.X.Add(e.X); v.Y.Add(e.Y); v.Pk.Add(e.Pk); v.Azimuth.Add(e.Azimuth);
                v.Bulge.Add(e.Kind == AxisKind.Line ? 0 : (e.Radius < 0 ? 1 : -1) * Math.Tan(e.Length / Math.Abs(e.Radius) / 4));
            }
            var last = axis.Elements[axis.Elements.Count - 1];
            double x, y; last.EndPoint(out x, out y);
            v.X.Add(x); v.Y.Add(y); v.Bulge.Add(0); v.Pk.Add(last.EndPk); v.Azimuth.Add(last.EndAzimuth);
            return v;
        }

        /// <summary>La paralela a <paramref name="distance"/> m del eje (negativa a la izquierda).</summary>
        /// <exception cref="ArgumentException">Desplazamiento nulo o no finito.</exception>
        public static AxisPolyline Offset(PlanAxis axis, double clothoidInterval, double distance)
        {
            if (double.IsNaN(distance) || double.IsInfinity(distance) || Math.Abs(distance) < 1e-12) throw new ArgumentException("el desplazamiento no puede ser 0");
            var v = Of(axis, clothoidInterval);
            for (int i = 0; i < v.X.Count; i++)
            {
                double az = AxisMath.GonToRad(v.Azimuth[i]);
                v.X[i] += distance * Math.Cos(az);
                v.Y[i] -= distance * Math.Sin(az);
            }
            return v;
        }
    }
}
