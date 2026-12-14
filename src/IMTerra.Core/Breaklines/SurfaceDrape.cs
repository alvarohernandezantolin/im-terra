using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public sealed class DrapeResult
    {
        public List<XYZ> Points = new List<XYZ>();
        /// <summary>Vértices originales dentro y fuera de la superficie.</summary>
        public int Inside, Outside;
        /// <summary>Vértices añadidos en los cruces.</summary>
        public int Added;
    }

    /// <summary>
    /// «Asignar cotas de superficie» (spec 050, RF-16): da cota a los vértices y añade uno en cada cruce con una arista de la superficie (o con un
    /// borde de celda en una malla). Lo que queda fuera conserva su cota. Da los vértices de el programa de referencia ([APP] §66).
    /// </summary>
    public static class SurfaceDrape
    {
        public static DrapeResult Drape(ISurface surface, IList<XYZ> vertices, bool closed, double merge = 0.001)
        {
            var res = new DrapeResult();
            int n = vertices.Count;
            if (n == 0) return res;
            var original = new List<bool>();
            var ts = new List<double>();

            Action<XYZ, bool> add = (p, isVertex) =>
            {
                int last = res.Points.Count - 1;
                if (last >= 0 && CurveGeom.Dist(res.Points[last], p) < merge)
                {
                    // entre un corte y un vértice pegados manda el vértice
                    if (!isVertex) return;
                    if (!original[last]) { res.Points[last] = p; original[last] = true; return; }
                }
                res.Points.Add(p);
                original.Add(isVertex);
            };

            add(Vertex(surface, vertices[0], res), true);
            int segments = closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                XYZ a = vertices[i], b = vertices[(i + 1) % n];
                ts.Clear();
                surface.AddBreaks(a.X, a.Y, b.X, b.Y, ts);
                ts.Sort();
                foreach (double t in ts)
                {
                    if (t <= 0 || t >= 1) continue;
                    var p = CurveGeom.Lerp(a, b, t);
                    double z;
                    if (surface.TryGetZ(p.X, p.Y, out z)) p.Z = z;
                    add(p, false);
                }
                if (closed && i == n - 1) break;
                add(Vertex(surface, b, res), true);
            }
            // en una cerrada, un corte pegado al primer vértice sobra
            if (closed && res.Points.Count > 1 && CurveGeom.Dist(res.Points[res.Points.Count - 1], res.Points[0]) < merge)
            {
                res.Points.RemoveAt(res.Points.Count - 1);
                original.RemoveAt(original.Count - 1);
            }
            foreach (bool o in original) if (!o) res.Added++;
            return res;
        }

        static XYZ Vertex(ISurface surface, XYZ p, DrapeResult res)
        {
            double z;
            if (surface.TryGetZ(p.X, p.Y, out z)) { res.Inside++; return new XYZ(p.X, p.Y, z); }
            res.Outside++;
            return p;
        }
    }
}
