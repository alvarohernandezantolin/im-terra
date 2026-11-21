using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Arcos por tres puntos de las líneas dibujadas por códigos (spec 010, RF-10): los puntos con los sufijos de arco inicial, medio y
    /// final, consecutivos en la línea, se convierten en dos tramos de polilínea con su curvatura (<c>bulge</c>). Sin referencias de CAD.
    /// </summary>
    public static class ArcBuilder
    {
        /// <summary>
        /// Aplica los arcos de una línea: para cada terna consecutiva (inicial, medio, final) calcula la curvatura de los dos tramos y la guarda
        /// en el vértice donde empieza cada uno. Devuelve el número de arcos. <see cref="CodeLine.ArcSegments"/> cuenta los tramos con curvatura.
        /// Ternas incompletas o desordenadas, o con los tres puntos alineados o repetidos, quedan como tramos rectos.
        /// </summary>
        public static int Apply(CodeLine line)
        {
            if (line == null) return 0;
            int arcs = 0;
            var v = line.Vertices;
            for (int i = 0; i + 2 < v.Count; i++)
            {
                if (v[i].Mark != SuffixKind.ArcStart || v[i + 1].Mark != SuffixKind.ArcMid || v[i + 2].Mark != SuffixKind.ArcEnd) continue;
                if (TryBulges(v[i].X, v[i].Y, v[i + 1].X, v[i + 1].Y, v[i + 2].X, v[i + 2].Y, out double b1, out double b2))
                {
                    v[i].Bulge = b1; v[i + 1].Bulge = b2;
                    arcs++;
                }
                i += 2;
            }
            int segs = 0;
            foreach (var x in v) if (Math.Abs(x.Bulge) > 0) segs++;
            line.ArcSegments = segs;
            return arcs;
        }

        /// <summary>
        /// Curvatura de los tramos A→B y B→C del arco que pasa por A, B y C (en planta): <c>tan(θ/4)</c> con θ el ángulo central de cada tramo, positiva
        /// en sentido antihorario. Con B en el medio del arco da <c>tan(barrido/8)</c> en los dos. Falso (con 0) si los puntos están alineados o repetidos.
        /// </summary>
        public static bool TryBulges(double ax, double ay, double bx, double by, double cx, double cy, out double bulge1, out double bulge2)
        {
            bulge1 = bulge2 = 0;
            // Se traslada A al origen para no perder precisión con coordenadas grandes (UTM)
            double x1 = bx - ax, y1 = by - ay, x2 = cx - ax, y2 = cy - ay;
            double ab = Math.Sqrt(x1 * x1 + y1 * y1), bc = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (ab < 1e-12 || bc < 1e-12) return false;
            double cross = x1 * (y2 - y1) - y1 * (x2 - x1);
            if (Math.Abs(cross) <= 1e-9 * ab * bc) return false;
            double d = 2 * (x1 * y2 - y1 * x2);
            double s1 = x1 * x1 + y1 * y1, s2 = x2 * x2 + y2 * y2;
            double ux = (y2 * s1 - y1 * s2) / d, uy = (x1 * s2 - x2 * s1) / d;       // centro (con A en el origen)
            double aA = Math.Atan2(-uy, -ux), aB = Math.Atan2(y1 - uy, x1 - ux), aC = Math.Atan2(y2 - uy, x2 - ux);
            double sign = cross > 0 ? 1 : -1;
            double t1 = Norm(sign * (aB - aA)), t2 = Norm(sign * (aC - aB));
            bulge1 = sign * Math.Tan(t1 / 4);
            bulge2 = sign * Math.Tan(t2 / 4);
            return true;
        }

        static double Norm(double a)
        {
            double t = a % (2 * Math.PI);
            return t <= 0 ? t + 2 * Math.PI : t;
        }
    }
}
