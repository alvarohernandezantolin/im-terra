using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Segmento de una línea de capa en la sección: desplazamiento al eje y cota de cada extremo.</summary>
    public sealed class LayerSegment
    {
        public double X0, Z0, X1, Z1;
        public LayerSegment(double x0, double z0, double x1, double z1) { X0 = x0; Z0 = z0; X1 = x1; Z1 = z1; }
    }

    /// <summary>Una capa de un vector en un P.K.: nombre, material, profundidades (m bajo la superficie del vector), polígono y área (m²).</summary>
    public sealed class LayerShape
    {
        public int Side;           // −1 izquierda, +1 derecha
        public int VectorIndex;    // posición del vector en su lado (0 = el más cercano al eje)
        public int LayerIndex;     // 0 = la superior
        public string Name = "", Material = "";
        public double Top, Bottom; // profundidad de la cara superior e inferior
        public readonly List<double[]> Polygon = new List<double[]>(); // (desplazamiento, cota)
        public double Area;
        /// <summary>Ancho horizontal de la cara superior e inferior de la capa (m), con la prolongación del talud en el borde exterior (spec 032c, RF-6).</summary>
        public double TopWidth, BottomWidth;
        /// <summary>Tipo del vector (carril, arcén o berma).</summary>
        public PlatformKind Kind;
    }

    /// <summary>Capas de firme de una sección de proyecto en un P.K.</summary>
    public sealed class PavementSection
    {
        public double Pk;
        public readonly List<LayerShape> Layers = new List<LayerShape>();
        /// <summary>Líneas de separación entre capas (las dos caras interiores de un firme de tres capas), con la prolongación del talud en los extremos.</summary>
        public readonly List<LayerSegment> Boundaries = new List<LayerSegment>();
    }

    /// <summary>
    /// Geometría de las capas de firme (spec 032b1, RF-4; observado en el programa de referencia, <c>Funciones_probadas.md</c> §49.2): cada capa de un vector es la región entre la superficie
    /// del vector bajada su profundidad acumulada y la bajada la profundidad acumulada más su espesor (paralela al vector, medida en vertical); en el extremo exterior del
    /// último vector del lado las líneas se prolongan en horizontal <c>talud × profundidad</c> (talud de firme x/y), de modo que la capa queda limitada por el talud del firme.
    /// </summary>
    public static class PavementGeometry
    {
        /// <summary>Capas de un P.K. a partir de la sección tipo, la cota de rasante, los peraltes y los sobreanchos (sin terreno).</summary>
        public static PavementSection Build(TypicalSection sec, double pk, double z0, double leftPercent, double rightPercent, double leftWidening, double rightWidening)
        {
            if (sec == null) throw new ArgumentException("falta la sección tipo");
            var res = new PavementSection { Pk = pk };
            AddSide(res, sec, -1, z0, leftPercent, leftWidening);
            AddSide(res, sec, +1, z0, rightPercent, rightWidening);
            return res;
        }

        static void AddSide(PavementSection res, TypicalSection sec, int s, double z0, double percent, double widening)
        {
            var vectors = s < 0 ? sec.Left : sec.Right;
            var pts = SectionSolver.Platform(sec, s, z0, percent, widening);
            double f = sec.FirmRatio;
            double xa = 0, za = z0;
            for (int i = 0; i < vectors.Count; i++)
            {
                double xb = pts[i].Offset, zb = pts[i].Elevation;
                bool outermost = i == vectors.Count - 1;
                double depth = 0;
                for (int k = 0; k < vectors[i].Layers.Count; k++)
                {
                    var l = vectors[i].Layers[k];
                    double t0 = depth, t1 = depth + l.Thickness;
                    var shape = new LayerShape { Side = s, VectorIndex = i, LayerIndex = k, Name = l.Name, Material = l.Material, Top = t0, Bottom = t1, Kind = vectors[i].Kind };
                    // contorno: cara superior de dentro hacia fuera y cara inferior de fuera hacia dentro
                    shape.Polygon.Add(new[] { xa, za - t0 });
                    shape.Polygon.Add(new[] { xb, zb - t0 });
                    if (outermost)
                    {
                        shape.Polygon.Add(new[] { xb + s * f * t0, zb - t0 });
                        shape.Polygon.Add(new[] { xb + s * f * t1, zb - t1 });
                    }
                    shape.Polygon.Add(new[] { xb, zb - t1 });
                    shape.Polygon.Add(new[] { xa, za - t1 });
                    shape.Area = PolygonArea(shape.Polygon);
                    shape.TopWidth = Math.Abs(xb - xa) + (outermost ? f * t0 : 0);
                    shape.BottomWidth = Math.Abs(xb - xa) + (outermost ? f * t1 : 0);
                    res.Layers.Add(shape);
                    // línea de separación con la capa siguiente
                    if (k + 1 < vectors[i].Layers.Count)
                    {
                        res.Boundaries.Add(new LayerSegment(xa, za - t1, xb, zb - t1));
                        if (outermost) res.Boundaries.Add(new LayerSegment(xb, zb - t1, xb + s * f * t1, zb - t1));
                    }
                    depth = t1;
                }
                xa = xb; za = zb;
            }
        }

        /// <summary>Área (m²) de un polígono por la fórmula del topógrafo, siempre positiva.</summary>
        public static double PolygonArea(IList<double[]> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[(i + 1) % p.Count];
                a += p[i][0] * q[1] - q[0] * p[i][1];
            }
            return Math.Abs(a) / 2;
        }
    }
}
