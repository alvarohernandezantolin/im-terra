using System;
using System.Collections.Generic;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Segmento a partir de un eje y unos puntos (spec 032a, RF-8): cada vértice de la rasante es la proyección de un punto sobre el eje
    /// (PK = pie de la perpendicular, cota = cota del punto). Regla propia: el manual de el programa de referencia habla de franjas de regresión a cada lado
    /// sin decir el ajuste (§39), así que aquí se toman los puntos con |desplazamiento| ≤ la semianchura de la franja y los que caen a
    /// menos de <c>minSpacing</c> en PK se promedian en uno.
    /// </summary>
    public static class SegmentFromPoints
    {
        /// <summary>Rasante de los puntos (x, y, z) dentro de la franja. <paramref name="used"/> es el número de puntos aceptados.</summary>
        /// <exception cref="ArgumentException">Franja no positiva o menos de dos vértices resultantes.</exception>
        public static GradeLine Grade(PlanAxis axis, IList<double[]> points, double halfWidth, double minSpacing, out int used)
        {
            if (!(halfWidth > 0)) throw new ArgumentException("La semianchura de la franja debe ser positiva.");
            if (minSpacing < 0) throw new ArgumentException("La separación mínima no puede ser negativa.");
            var list = new List<double[]>(); // pk, z
            foreach (var p in points)
            {
                if (p == null || p.Length < 3 || double.IsNaN(p[0] + p[1] + p[2]) || double.IsInfinity(p[0] + p[1] + p[2])) continue;
                var pr = AxisQuery.Project(axis, p[0], p[1]);
                if (Math.Abs(pr.Excess) > 1e-6 || Math.Abs(pr.Offset) > halfWidth) continue; // fuera de la franja o más allá de los extremos del eje
                list.Add(new[] { pr.Pk, p[2] });
            }
            used = list.Count;
            list.Sort((a, b) => a[0].CompareTo(b[0]));
            var pks = new List<double>(); var zs = new List<double>();
            int i = 0;
            while (i < list.Count)
            {
                int j = i; double sp = list[i][0], sz = list[i][1]; int n = 1;
                while (j + 1 < list.Count && list[j + 1][0] - list[i][0] <= Math.Max(minSpacing, 1e-6)) { j++; sp += list[j][0]; sz += list[j][1]; n++; }
                pks.Add(sp / n); zs.Add(sz / n);
                i = j + 1;
            }
            if (pks.Count < 2) throw new ArgumentException("Hay menos de dos puntos dentro de la franja: no se puede definir la rasante.");
            return GradeBuild.FromVertices(pks, zs, 0, false, false);
        }

        /// <summary>
        /// Escribe <c>nombre.EJE</c>, <c>nombre.RAS</c> y <c>nombre.LON</c> (la rasante como longitudinal) en <paramref name="folder"/> y
        /// devuelve el segmento con los componentes que haya con ese nombre.
        /// </summary>
        public static RoadSegment Write(PlanAxis axis, GradeLine grade, string name, string folder)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("El nombre del segmento no es válido.");
            Directory.CreateDirectory(folder);
            AxisEje.Write(axis, Path.Combine(folder, name + ".EJE"), true);
            RasFile.Write(GradeRas.ToDocument(grade), Path.Combine(folder, name + ".RAS"), true);
            var lon = new LonDocument { FileName = name + ".LON" };
            lon.SetEjePath(name + ".EJE");
            foreach (var v in grade.Vertices) lon.Points.Add(new LonPoint { Pk = v.Pk, Elevation = v.Elevation, Comment = RefProgram.Code });
            LonFile.Write(lon, Path.Combine(folder, name + ".LON"), true);
            return SegmentAuto.Build(folder, name);
        }
    }
}
