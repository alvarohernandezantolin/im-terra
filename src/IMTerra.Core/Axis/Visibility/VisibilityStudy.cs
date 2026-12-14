using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Datos del «Estudio de Visibilidad» (spec 062d, RF-6; cuadro <c>oplisvisV8</c> de el programa de referencia).</summary>
    public sealed class VisibilityRequest
    {
        /// <summary>PK inicial y final; NaN = el del eje. El tramo se recorta al eje.</summary>
        public double PkStart = double.NaN, PkEnd = double.NaN;
        /// <summary>Intervalo entre filas (m).</summary>
        public double Interval = 5;
        /// <summary>Sentido inverso: hacia los PK menores; la inclinación cambia de signo.</summary>
        public bool Reverse;
        /// <summary>Velocidad de proyecto (km/h).</summary>
        public double Speed = 80;
        /// <summary>Distancia de parada con la velocidad de operación (D-7: mientras el segmento no tenga velocidades de operación, da lo mismo).</summary>
        public bool OperatingSpeed;
        /// <summary>Altura de vista del conductor y del obstáculo sobre la rasante (m).</summary>
        public double EyeHeight = 1.1, TargetHeight = 0.5;
        /// <summary>Desplazamiento del conductor a la derecha del eje (m); se usa como mínimo 0,5 (D-5).</summary>
        public double Offset = 1.5;
    }

    /// <summary>Una fila de la pestaña <i>D.Parada</i>.</summary>
    public sealed class StopRow
    {
        public double Pk;
        /// <summary>Radio en planta con signo (0 en recta).</summary>
        public double Radius;
        /// <summary>Inclinación de la rasante (%) en el sentido de marcha.</summary>
        public double SlopePercent;
        /// <summary>Kv del acuerdo vertical que contiene el PK (0 si no hay).</summary>
        public double Kv;
        public double Fl;
        /// <summary>Velocidad (km/h) y distancia de parada (m; NaN si fl + i ≤ 0).</summary>
        public double Speed, Distance;
    }

    /// <summary>Una fila de la pestaña <i>Visibilidad</i>.</summary>
    public sealed class VisibilityRow
    {
        public double Pk;
        /// <summary>Distancia disponible (m); NaN si se ve hasta el final del eje (la fila sale vacía).</summary>
        public double Available = double.NaN;
        /// <summary>Distancia necesaria (la de parada).</summary>
        public double Required;
        /// <summary>Qué tapa la visual («Terreno» o «Calzada», D-6); null si la distancia disponible alcanza.</summary>
        public string Obstacle;
        /// <summary>Desplazamiento del vértice que tapa (m, + a la derecha del eje); NaN si no hay obstáculo.</summary>
        public double Clearance = double.NaN;
        /// <summary>La de proyecto, o la equivalente a la distancia disponible si no alcanza.</summary>
        public double Speed;
    }

    /// <summary>Resultado del estudio de visibilidad.</summary>
    public sealed class VisibilityReport
    {
        public string AxisName;
        public VisibilityRequest Request;
        public double PkStart, PkEnd;
        public readonly List<StopRow> Stop = new List<StopRow>();
        public readonly List<VisibilityRow> Visibility = new List<VisibilityRow>();
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// <i>Listado de Visibilidad</i> de el programa de referencia (spec 062d): distancia de parada por PK (RF-2) y distancia disponible (RF-4, regla de §81), con las tres
    /// tablas del visor de el programa de referencia (RF-5).
    /// </summary>
    public static partial class VisibilityStudy
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }

        /// <summary>PK de las filas: desde el inicial, de intervalo en intervalo, sin pasar del final (recortados al eje).</summary>
        public static List<double> RowPks(PlanAxis axis, VisibilityRequest r, out double start, out double end)
        {
            if (axis == null || axis.Elements.Count == 0) throw new InvalidOperationException("El segmento no tiene eje.");
            if (r == null) r = new VisibilityRequest();
            if (!(r.Interval > 0)) throw new ArgumentException("El intervalo debe ser positivo.");
            start = double.IsNaN(r.PkStart) ? axis.StartPk : r.PkStart;
            end = double.IsNaN(r.PkEnd) ? axis.EndPk : r.PkEnd;
            if (start > end) throw new ArgumentException("El P.K. inicial (" + F(start) + ") es mayor que el final (" + F(end) + ").");
            start = Math.Max(start, axis.StartPk); end = Math.Min(end, axis.EndPk);
            if (start > end) throw new ArgumentException("El tramo pedido está fuera del eje (" + F(axis.StartPk) + " a " + F(axis.EndPk) + ").");
            var res = new List<double>();
            for (int k = 0; ; k++)
            {
                double pk = start + k * r.Interval;
                if (pk > end + 1e-6) break;
                res.Add(pk);
            }
            return res;
        }

        /// <summary>Kv del acuerdo vertical que contiene el PK (0 si no hay).</summary>
        static double KvAt(GradeLine grade, double pk)
        {
            var vs = grade.Vertices;
            for (int k = 1; k + 1 < vs.Count; k++)
            {
                var v = vs[k];
                if (v.Parameter != 0 && v.Tangent > 0 && Math.Abs(pk - v.Pk) <= v.Tangent + 1e-9) return Math.Abs(v.Parameter);
            }
            return 0;
        }

        /// <summary>Tabla de parada (pestaña <i>D.Parada</i>, RF-2).</summary>
        public static List<StopRow> StopRows(PlanAxis axis, GradeLine grade, VisibilityRequest r)
        {
            if (grade == null || grade.Vertices.Count < 2) throw new InvalidOperationException("El segmento no tiene rasante.");
            r = r ?? new VisibilityRequest();
            double start, end;
            var pks = RowPks(axis, r, out start, out end);
            double fl = StoppingDistance.Fl(r.Speed);
            var res = new List<StopRow>();
            foreach (double pk in pks)
            {
                double z, slope;
                if (!GradeQuery.Eval(grade, pk, out z, out slope)) throw new InvalidOperationException("La rasante no cubre el P.K. " + F(pk) + ".");
                double i = r.Reverse ? -slope : slope;
                res.Add(new StopRow
                {
                    Pk = pk, Radius = AxisQuery.PointAt(axis, pk).Radius, SlopePercent = i * 100, Kv = KvAt(grade, pk), Fl = fl, Speed = r.Speed,
                    Distance = StoppingDistance.Distance(r.Speed, fl, i)
                });
            }
            return res;
        }
    }
}
