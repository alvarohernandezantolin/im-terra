using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Eje y puntos → transversales (spec 034c, RF-2; Funciones_probadas §45.2). PK: los del intervalo desde el PK inicial, el final del eje y, con
    /// puntos singulares, el final de cada elemento del eje (en ese orden, sin ordenar ni quitar repetidos, como el programa de referencia), más los PK exactos.
    /// En cada PK, un vértice por cada punto con cota cuya distancia a la perpendicular del corte es como mucho la franja y cuya distancia al eje no supera la anchura (a cada lado);
    /// código <c>&lt;código&gt;,&lt;número&gt;</c> o solo el número; ordenado por distancia (negativa a la izquierda). No hay vértice de eje.
    /// </summary>
    public static class CrossFromPoints
    {
        const double Eps = 1e-9;
        /// <summary>Fracción de la franja de regresión a cada lado del PK (deducida de <c>pun_a</c>; ver REGISTRO).</summary>

        public static TraDocument Convert(PlanAxis axis, IList<PointRecord> points, PointsConvOptions o)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (points == null) throw new ArgumentException("Faltan los puntos.");
            double a = Math.Max(o.PkStart, axis.StartPk), b = double.IsNaN(o.PkEnd) ? axis.EndPk : Math.Min(o.PkEnd, axis.EndPk);
            if (!(b > a)) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            if (o.Interval < 0 || o.Strip < 0 || !(o.Width > 0)) throw new ArgumentException("La anchura debe ser positiva y los intervalos no pueden ser negativos.");
            var stations = Stations(axis, o, a, b);
            var pts = points.Where(p => p.HasZ && !double.IsNaN(p.X) && !double.IsNaN(p.Y)).ToList();
            var doc = new TraDocument();
            foreach (double pk in stations)
            {
                var c = AxisQuery.PointAt(axis, pk);
                double az = AxisMath.GonToRad(CutAzimuth(axis, pk, c.Azimuth)), sx = Math.Sin(az), sy = Math.Cos(az);
                var sel = new List<TraPoint>();
                foreach (var p in pts)
                {
                    // distancia a la perpendicular del corte (componente a lo largo de la tangente); deducido de pun_a (REGISTRO, T0.3)
                    double along = (p.X - c.X) * sx + (p.Y - c.Y) * sy;
                    if (Math.Abs(along) > o.Strip + Eps) continue;
                    // distancia sobre la perpendicular del corte, positiva a la derecha (no la del pie al eje; pun_a)
                    double off = (p.X - c.X) * Math.Cos(az) - (p.Y - c.Y) * Math.Sin(az);
                    if (Math.Abs(off) > o.Width + Eps) continue;
                    string name = p.Name ?? "";
                    sel.Add(new TraPoint { Offset = off, Elevation = p.Z, Layer = string.IsNullOrEmpty(p.Code) ? name : p.Code + "," + name });
                }
                if (sel.Count == 0) continue;
                var prof = new TraProfile { Pk = pk };
                prof.Points.AddRange(sel.Select((t, i) => new { t, i }).OrderBy(x => x.t.Offset).ThenBy(x => x.i).Select(x => x.t));
                doc.Profiles.Add(prof);
            }
            return doc;
        }

        /// <summary>Lista de PK en el orden de el programa de referencia (§45.2).</summary>
        public static List<double> Stations(PlanAxis axis, PointsConvOptions o, double a, double b)
        {
            var res = new List<double>();
            double last = double.NaN;
            if (o.Interval > 0)
                for (int n = 0; a + n * o.Interval <= b + Eps; n++) { last = a + n * o.Interval; res.Add(last); }
            if (double.IsNaN(last) || b - last > 1e-6) res.Add(b);
            if (o.Singular)
                foreach (var e in axis.Elements)
                    if (e.EndPk >= a - Eps && e.EndPk <= b + Eps) res.Add(e.EndPk);
            if (o.Distances != null)
                foreach (double d in o.Distances) if (d >= a - Eps && d <= b + Eps) res.Add(d);
            return res;
        }

        /// <summary>Acimut (gon) de la tangente del corte: en un vértice entre dos elementos, la bisectriz de los dos acimutes (deducido de pun_a, T0.3).</summary>
        public static double CutAzimuth(PlanAxis axis, double pk, double azimuth)
        {
            for (int i = 1; i < axis.Elements.Count; i++)
                if (Math.Abs(axis.Elements[i].Pk - pk) < 1e-6)
                {
                    double a1 = axis.Elements[i - 1].EndAzimuth, a2 = axis.Elements[i].Azimuth;
                    double d = ((a2 - a1) % 400 + 600) % 400 - 200;
                    return ((a1 + d / 2) % 400 + 400) % 400;
                }
            return azimuth;
        }
    }
}
