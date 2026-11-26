using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un elemento medido al que se aplican unidades de obra: una capa de firme de un vector o una entidad del dibujo (spec 032c, RF-5 y RF-6).</summary>
    public sealed class WorkUnitElement
    {
        /// <summary>«Capa» o «Entidad».</summary>
        public string Kind = "";
        /// <summary>Nombre de la capa (con el lado y el vector) o de la entidad.</summary>
        public string Name = "";
        public WorkUnitAssignment Assignment;
        /// <summary>Mediciones geométricas: volumen (m³), superficie superior e inferior (m²), longitud (m) y unidades.</summary>
        public double Volume, TopSurface, BottomSurface, Length, Units;

        public double Get(WorkUnitMeasure m)
        {
            switch (m)
            {
                case WorkUnitMeasure.Volume: return Volume;
                case WorkUnitMeasure.TopSurface: return TopSurface;
                case WorkUnitMeasure.BottomSurface: return BottomSurface;
                case WorkUnitMeasure.Length: return Length;
                default: return Units;
            }
        }
    }

    /// <summary>
    /// Mediciones geométricas para las unidades de obra (spec 032c, RF-5 y RF-6). Capas: por tramo entre P.K. (con los P.K. redondeados al milímetro, como
    /// <see cref="PavementMediciones"/>) volumen = superficie × distancia, superficie superior e inferior = ancho horizontal de la cara × distancia, longitud = distancia y
    /// una unidad por tramo. Entidades: longitud de la línea o polilínea (3D) y una unidad por bloque.
    /// </summary>
    public static class WorkUnitMeasures
    {
        /// <summary>
        /// Elementos de las capas con unidades de obra asignadas de una sección tipo (una por capa y vector), medidos en la lista de P.K.; el último P.K. no tiene tramo.
        /// <paramref name="sectionAt"/> da las capas de la sección en cada P.K. (<see cref="PavementGeometry.Build"/>).
        /// </summary>
        public static List<WorkUnitElement> Layers(TypicalSection sec, IList<double> pks, Func<double, PavementSection> sectionAt)
        {
            if (sec == null) throw new ArgumentException("falta la sección");
            if (pks == null || pks.Count < 2) throw new ArgumentException("hacen falta al menos dos P.K.");
            if (sectionAt == null) throw new ArgumentException("falta la sección");
            var res = new List<WorkUnitElement>();
            var byKey = new Dictionary<string, WorkUnitElement>();
            foreach (int s in new[] { -1, 1 })
            {
                var vectors = s < 0 ? sec.Left : sec.Right;
                for (int i = 0; i < vectors.Count; i++)
                    for (int k = 0; k < vectors[i].Layers.Count; k++)
                    {
                        var l = vectors[i].Layers[k];
                        if (l.Assignment == null || l.Assignment.IsEmpty) continue;
                        var e = new WorkUnitElement { Kind = "Capa", Name = l.Name + " (" + (s < 0 ? "izquierda" : "derecha") + " " + (i + 1) + ")", Assignment = l.Assignment };
                        res.Add(e);
                        byKey[s + ":" + i + ":" + k] = e;
                    }
            }
            if (res.Count == 0) return res;
            for (int t = 0; t + 1 < pks.Count; t++)
            {
                double d = Math.Round(pks[t + 1], 3) - Math.Round(pks[t], 3);
                var ps = sectionAt(pks[t]);
                foreach (var shape in ps.Layers)
                {
                    WorkUnitElement e;
                    if (!byKey.TryGetValue(shape.Side + ":" + shape.VectorIndex + ":" + shape.LayerIndex, out e)) continue;
                    e.Volume += shape.Area * d;
                    e.TopSurface += shape.TopWidth * d;
                    e.BottomSurface += shape.BottomWidth * d;
                    e.Length += d;
                    e.Units += 1;
                }
            }
            return res;
        }

        /// <summary>Elementos de las capas con unidades de obra de un segmento (eje, rasante y sección tipo con asignaciones), con los P.K., el peralte y el sobreancho del segmento.</summary>
        public static List<WorkUnitElement> ForSegment(SegmentData d, PavementSegmentOptions o, out List<double> pks)
        {
            o = o ?? new PavementSegmentOptions();
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (d.Grade == null) throw new InvalidOperationException("El segmento no tiene rasante.");
            if (d.Section == null) throw new InvalidOperationException("El segmento no tiene sección tipo (.ITSEC).");
            pks = PavementSegment.Pks(d, o);
            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            var grade = d.Grade;
            return Layers(d.Section, pks, pk =>
            {
                double z = GradeQuery.ElevationAt(grade, pk);
                if (double.IsNaN(z)) throw new InvalidOperationException("La rasante no cubre el P.K. " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ".");
                return PavementGeometry.Build(d.Section, pk, z, sp.LeftPercent(pk), sp.RightPercent(pk), sp.LeftWidening(pk), sp.RightWidening(pk));
            });
        }

        /// <summary>Elemento de una línea o polilínea: longitud (3D si hay cotas) de sus vértices.</summary>
        public static WorkUnitElement Polyline(string name, WorkUnitAssignment assignment, IList<double[]> vertices, bool closed)
        {
            if (vertices == null || vertices.Count < 2) throw new ArgumentException("una línea necesita al menos dos vértices");
            double len = 0;
            for (int i = 0; i + 1 < vertices.Count; i++) len += Dist(vertices[i], vertices[i + 1]);
            if (closed && vertices.Count > 2) len += Dist(vertices[vertices.Count - 1], vertices[0]);
            return new WorkUnitElement { Kind = "Entidad", Name = name, Assignment = assignment, Length = len, Units = 1 };
        }

        /// <summary>Elemento de un bloque puntual: una unidad.</summary>
        public static WorkUnitElement Block(string name, WorkUnitAssignment assignment)
        {
            return new WorkUnitElement { Kind = "Entidad", Name = name, Assignment = assignment, Units = 1 };
        }

        static double Dist(double[] a, double[] b)
        {
            double dx = b[0] - a[0], dy = b[1] - a[1], dz = a.Length > 2 && b.Length > 2 ? b[2] - a[2] : 0;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}
