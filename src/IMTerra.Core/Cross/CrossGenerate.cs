using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Qué hacer donde el corte llega al borde de la superficie sin alcanzar la longitud pedida (spec 034a, RF-1; §43).</summary>
    public enum CrossEnds { Cut, Repeat, Interpolate }

    /// <summary>Opciones de la generación de transversales (spec 034a, RF-1).</summary>
    public sealed class CrossGenOptions
    {
        public CrossSamplerOptions Sampling = new CrossSamplerOptions();
        public double Left = 30, Right = 30;
        public CrossEnds Ends = CrossEnds.Cut;
        /// <summary>Código de los vértices de la superficie (el programa de referencia escribe «REF»).</summary>
        public string Code = RefProgram.Code;
        /// <summary>Código de los vértices que añaden Repetir e Interpolar (el programa de referencia escribe «Interpolado», §43).</summary>
        public string ExtendCode = "Interpolado";
        public double? MinElevation, MaxElevation;
        /// <summary>Garantiza un vértice en el eje de cada corte (opción «Interpolar Cota de Eje», activa en el programa de referencia).</summary>
        public bool AxisVertex = true;
    }

    /// <summary>
    /// Eje + superficie → <see cref="TraDocument"/> (spec 034a, RF-1). Cada corte es la perpendicular al eje en cada PK de
    /// <see cref="CrossSampler"/>, de <c>Left</c> m a la izquierda a <c>Right</c> m a la derecha, muestreada sobre la superficie en
    /// todos los cruces con las aristas del TIN (los vértices de el programa de referencia, §7 y §43). Fuera de la superficie no hay vértices (Cortar);
    /// Repetir e Interpolar añaden un vértice a la distancia pedida con la cota del último vértice o extrapolada con la pendiente de los dos últimos.
    /// </summary>
    public static class CrossGenerate
    {
        const double Eps = 1e-6;
        /// <summary>Distancia mínima entre vértices consecutivos de un corte (m): el programa de referencia funde los que distan menos de 1 mm y se queda con el primero (§43.2; 0,82 mm fundidos en el corte esviado 100 de §48.1).</summary>
        public const double MergeTolerance = 0.001;
        /// <summary>Un vértice a menos de 1 mm del eje cuenta como vértice del eje (§43.2).</summary>
        public const double AxisTolerance = 0.001;

        public static TraDocument Generate(PlanAxis axis, ISurface surface, CrossGenOptions o)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (surface == null) throw new ArgumentException("Falta la superficie.");
            if (!(o.Left >= 0) || !(o.Right >= 0) || o.Left + o.Right <= 0) throw new ArgumentException("La longitud del perfil debe ser positiva.");
            var doc = new TraDocument();
            foreach (double pk in CrossSampler.Stations(axis, o.Sampling))
            {
                var prof = Profile(axis, surface, pk, o);
                if (prof.Points.Count > 0) doc.Profiles.Add(prof);
            }
            return doc;
        }

        /// <summary>
        /// Cortes esviados de una lista de grupos (spec 037a, RF-3 y RF-5): los de <see cref="SkewGroups.Expand"/>, en su orden, cada uno con su
        /// esviaje; un corte que la superficie no cubre (sin vértices) no se escribe. Los PK no tienen que crecer ni ser distintos.
        /// </summary>
        /// <exception cref="ArgumentException">Eje o superficie ausentes, longitud no positiva o grupos no válidos (con el mensaje de el programa de referencia).</exception>
        public static TraDocument GenerateSkewed(PlanAxis axis, ISurface surface, IList<SkewGroup> groups, CrossGenOptions o)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (surface == null) throw new ArgumentException("Falta la superficie.");
            if (!(o.Left >= 0) || !(o.Right >= 0) || o.Left + o.Right <= 0) throw new ArgumentException("La longitud del perfil debe ser positiva.");
            var doc = new TraDocument();
            foreach (var cut in SkewGroups.Expand(groups))
            {
                var prof = ProfileSkewed(axis, surface, cut.Pk, cut.Skew, o);
                if (prof.Points.Count > 0) doc.Profiles.Add(prof);
            }
            return doc;
        }

        /// <summary>El corte de un PK (sin vértices si la superficie no lo cubre).</summary>
        public static TraProfile Profile(PlanAxis axis, ISurface surface, double pk, CrossGenOptions o)
        {
            return ProfileSkewed(axis, surface, pk, 0, o);
        }

        /// <summary>
        /// El corte esviado de un PK (spec 037a, RF-3 y RF-4): la recta es la normal izquierda del eje girada en sentido horario el esviaje
        /// (grados centesimales; con esviaje positivo el extremo izquierdo se adelanta hacia el PK creciente, T0.2), con las distancias medidas sobre
        /// ella (la izquierda negativa) y la longitud izquierda y derecha también sobre ella [APP §48.1]. Con esviaje 0 es el corte normal.
        /// </summary>
        public static TraProfile ProfileSkewed(PlanAxis axis, ISurface surface, double pk, double skewGon, CrossGenOptions o)
        {
            AxisPoint ap = AxisQuery.PointAt(axis, pk);
            double az = AxisMath.GonToRad(ap.Azimuth);
            double dx = Math.Sin(az), dy = Math.Cos(az);
            double nx = -dy, ny = dx; // normal a la izquierda del sentido de avance
            if (skewGon != 0)
            {
                double th = -AxisMath.GonToRad(skewGon); // sentido horario
                double c = Math.Cos(th), s = Math.Sin(th);
                double rx = nx * c - ny * s, ry = nx * s + ny * c;
                nx = rx; ny = ry;
            }
            var line = new Alignment(new[]
            {
                new XYZ(ap.X + nx * o.Left, ap.Y + ny * o.Left, 0),
                new XYZ(ap.X - nx * o.Right, ap.Y - ny * o.Right, 0)
            });
            var pts = line.Sample(surface, 0, true);
            var list = new List<TraPoint>();
            foreach (var p in pts)
            {
                if (double.IsNaN(p.Z) || double.IsInfinity(p.Z)) continue;
                if (o.MinElevation.HasValue && p.Z < o.MinElevation.Value) continue;
                if (o.MaxElevation.HasValue && p.Z > o.MaxElevation.Value) continue;
                list.Add(new TraPoint { Offset = p.Dist - o.Left, Elevation = p.Z, Layer = o.Code });
            }
            // el programa de referencia funde los vértices a menos de ~0,6 mm del anterior y se queda con el primero (§43.2)
            for (int i = 1; i < list.Count; ) { if (list[i].Offset - list[i - 1].Offset < MergeTolerance) list.RemoveAt(i); else i++; }
            if (o.AxisVertex && list.Count > 0 && !list.Any(t => Math.Abs(t.Offset) < AxisTolerance))
            {
                double z;
                if (surface.TryGetZ(ap.X, ap.Y, out z) && !double.IsNaN(z))
                {
                    list.Add(new TraPoint { Offset = 0, Elevation = z, Layer = o.Code });
                    list.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                }
            }
            if (o.Ends != CrossEnds.Cut && list.Count >= 2) Extend(list, o);
            var prof = new TraProfile { Pk = pk, Skew = skewGon };
            prof.Points.AddRange(list);
            return prof;
        }

        static void Extend(List<TraPoint> list, CrossGenOptions o)
        {
            var first = list[0]; var second = list[1];
            var last = list[list.Count - 1]; var prev = list[list.Count - 2];
            if (first.Offset > -o.Left + Eps && o.Left > 0)
                list.Insert(0, new TraPoint { Offset = -o.Left, Elevation = Value(first, second, -o.Left, o.Ends), Layer = o.ExtendCode });
            if (last.Offset < o.Right - Eps && o.Right > 0)
                list.Add(new TraPoint { Offset = o.Right, Elevation = Value(prev, last, o.Right, o.Ends), Layer = o.ExtendCode });
        }

        /// <summary>Cota del vértice añadido: la del extremo (Repetir) o extrapolada con la pendiente de los dos vértices del extremo (Interpolar).</summary>
        static double Value(TraPoint inner, TraPoint edge, double at, CrossEnds mode)
        {
            // «inner» es el vértice más cercano al extremo cuando se extiende a la izquierda y «edge» el más lejano; se resuelve por distancia
            TraPoint a = Math.Abs(inner.Offset - at) < Math.Abs(edge.Offset - at) ? inner : edge; // el más cercano al extremo
            TraPoint b = ReferenceEquals(a, inner) ? edge : inner;
            if (mode == CrossEnds.Repeat) return a.Elevation;
            double dx = a.Offset - b.Offset;
            if (Math.Abs(dx) < 1e-12) return a.Elevation;
            return a.Elevation + (a.Elevation - b.Elevation) / dx * (at - a.Offset);
        }
    }
}
