using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Envolvente de una superficie: polilíneas 3D cerradas del contorno exterior y de los huecos (islas).</summary>
    public class SurfaceOutline
    {
        /// <summary>Contornos exteriores (sentido antihorario). Normalmente uno; varios si la superficie tiene zonas separadas.</summary>
        public List<List<XYZ>> Outer = new List<List<XYZ>>();
        /// <summary>Huecos interiores (sentido horario).</summary>
        public List<List<XYZ>> Holes = new List<List<XYZ>>();
    }

    /// <summary>Halla el contorno de una superficie triangulada (spec 005, RF-10).</summary>
    public static class ContourFinder
    {
        /// <summary>
        /// Devuelve el contorno exterior y los huecos de la malla como polilíneas 3D cerradas (sin repetir el primer vértice), con la cota
        /// de cada vértice de la superficie. Lanza <see cref="SurfaceException"/> si la malla no tiene triángulos.
        /// </summary>
        public static SurfaceOutline Find(TriMesh m)
        {
            if (m == null || m.TriangleCount == 0) throw new SurfaceException("La superficie no tiene triángulos: no hay contorno.");
            var res = new SurfaceOutline();
            foreach (int[] loop in m.SimpleBoundaryLoops())
            {
                var poly = new List<XYZ>(loop.Length);
                double area2 = 0, x0 = m.X[loop[0]], y0 = m.Y[loop[0]];
                for (int i = 0; i < loop.Length; i++)
                {
                    int a = loop[i], b = loop[(i + 1) % loop.Length];
                    poly.Add(new XYZ(m.X[a], m.Y[a], m.Z[a]));
                    area2 += (m.X[a] - x0) * (m.Y[b] - y0) - (m.X[b] - x0) * (m.Y[a] - y0);
                }
                if (area2 >= 0) res.Outer.Add(poly); else res.Holes.Add(poly);
            }
            return res;
        }
    }
}
