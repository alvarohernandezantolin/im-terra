using System;
using System.Collections.Generic;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Conversión segmento ↔ polilínea 3D (spec 032a, RF-7). La regla de los vértices es propia: el programa de referencia dibuja 533 vértices en Solera
    /// con una regla que no se pudo deducir (§40); aquí se dibujan los extremos, los límites de cada elemento del eje y los vértices y
    /// tangencias de la rasante, más un vértice cada <c>interval</c> metros (en PK múltiplo del intervalo) dentro de las curvas en planta
    /// y de los acuerdos verticales.
    /// </summary>
    public static class SegmentPolyline
    {
        const double Tol = 1e-6;

        /// <summary>Vértices (x, y, z de rasante) del eje del segmento, de su inicio a su fin.</summary>
        /// <exception cref="InvalidOperationException">Falta el eje o la rasante (o, sin rasante, la longitudinal).</exception>
        public static List<double[]> ToVertices(RoadSegment seg, string folder, double interval)
        {
            if (!(interval > 0)) throw new ArgumentException("El intervalo debe ser positivo.");
            var d = SegmentFiles.Load(seg, folder);
            if (d.Axis == null) throw new InvalidOperationException("Falta el fichero del eje del segmento.");
            if (d.Grade == null && d.Lon == null) throw new InvalidOperationException("El segmento no tiene rasante ni longitudinal.");

            double a0 = d.Axis.StartPk, a1 = d.Axis.EndPk;
            if (d.Grade != null) { a0 = Math.Max(a0, d.Grade.StartPk); a1 = Math.Min(a1, d.Grade.EndPk); }
            if (!(a1 > a0)) throw new InvalidOperationException("El eje y la rasante no se solapan.");

            var pks = new List<double> { a0, a1 };
            var zones = new List<double[]>();
            foreach (var e in d.Axis.Elements)
            {
                pks.Add(e.Pk); pks.Add(e.EndPk);
                if (e.Kind != AxisKind.Line) zones.Add(new[] { e.Pk, e.EndPk });
            }
            if (d.Grade != null)
            {
                var vs = d.Grade.Vertices;
                for (int i = 0; i < vs.Count; i++)
                {
                    var v = vs[i];
                    bool curve = i > 0 && i < vs.Count - 1 && v.Curve != GradeCurve.None && v.Parameter != 0 && v.Tangent > 0;
                    if (curve) { pks.Add(v.Pk - v.Tangent); pks.Add(v.Pk + v.Tangent); zones.Add(new[] { v.Pk - v.Tangent, v.Pk + v.Tangent }); }
                    else pks.Add(v.Pk);
                }
            }
            foreach (var z in zones)
                for (double p = Math.Ceiling(z[0] / interval) * interval; p < z[1]; p += interval) pks.Add(p);

            pks.Sort();
            var res = new List<double[]>();
            double last = double.NaN;
            foreach (double pk in pks)
            {
                if (pk < a0 - Tol || pk > a1 + Tol) continue;
                double p = Math.Min(Math.Max(pk, a0), a1);
                if (!double.IsNaN(last) && p - last < Tol) continue;
                last = p;
                var pt = AxisQuery.PointAt(d.Axis, p);
                double z = d.Grade != null ? GradeQuery.ElevationAt(d.Grade, p) : LonElevation(d.Lon, p);
                res.Add(new[] { pt.X, pt.Y, z });
            }
            return res;
        }

        static double LonElevation(LonDocument lon, double pk)
        {
            var pts = lon.Points;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pk >= pts[i].Pk - Tol && pk <= pts[i + 1].Pk + Tol)
                {
                    double dx = pts[i + 1].Pk - pts[i].Pk;
                    return dx <= 0 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (pk - pts[i].Pk) / dx;
                }
            return double.NaN;
        }

        /// <summary>Pendientes (%) de los tramos entre vértices consecutivos de la rasante, como las que rotula el programa de referencia en planta.</summary>
        public static List<double> Slopes(GradeLine grade)
        {
            var res = new List<double>();
            for (int i = 0; i + 1 < grade.Vertices.Count; i++) res.Add(grade.SegmentSlope(i) * 100);
            return res;
        }

        /// <summary>
        /// Crea un segmento desde una polilínea 3D: el eje (tramos rectos) y la longitudinal con la cota Z de cada vértice, escritos como
        /// <c>nombre.EJE</c> y <c>nombre.LON</c> en <paramref name="folder"/>, y devuelve el segmento (los componentes que haya con ese nombre).
        /// Los vértices consecutivos coincidentes en planta se unen en uno solo (se queda el primero).
        /// </summary>
        /// <exception cref="ArgumentException">Menos de dos vértices distintos, valores no finitos o nombre no válido.</exception>
        public static RoadSegment FromVertices(IList<double[]> vertices, string name, string folder, double startPk)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("El nombre del segmento no es válido.");
            if (vertices == null || vertices.Count < 2) throw new ArgumentException("La polilínea necesita al menos dos vértices.");
            var x = new List<double>(); var y = new List<double>(); var z = new List<double>();
            foreach (var v in vertices)
            {
                if (v == null || v.Length < 3 || double.IsNaN(v[0] + v[1] + v[2]) || double.IsInfinity(v[0] + v[1] + v[2])) throw new ArgumentException("Vértice no válido (se necesitan X, Y y Z finitos).");
                if (x.Count > 0 && Math.Abs(v[0] - x[x.Count - 1]) < 1e-9 && Math.Abs(v[1] - y[y.Count - 1]) < 1e-9) continue;
                x.Add(v[0]); y.Add(v[1]); z.Add(v[2]);
            }
            if (x.Count < 2) throw new ArgumentException("Todos los vértices de la polilínea coinciden en planta.");
            var axis = AxisBuilder.FromVertices(x, y, null, startPk, false);
            Directory.CreateDirectory(folder);
            AxisEje.Write(axis, Path.Combine(folder, name + ".EJE"), true);
            var lon = new LonDocument { FileName = name + ".LON" };
            lon.SetEjePath(name + ".EJE");
            double pk = startPk;
            for (int i = 0; i < x.Count; i++)
            {
                if (i > 0) pk += Math.Sqrt((x[i] - x[i - 1]) * (x[i] - x[i - 1]) + (y[i] - y[i - 1]) * (y[i] - y[i - 1]));
                lon.Points.Add(new LonPoint { Pk = pk, Elevation = z[i], Comment = RefProgram.Code });
            }
            LonFile.Write(lon, Path.Combine(folder, name + ".LON"), true);
            return SegmentAuto.Build(folder, name);
        }
    }
}
