using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Datos de una rasante (spec 006c) para las filas de la guitarra (spec 035, RF-8).</summary>
    public static class GuitarGrade
    {
        /// <summary>
        /// Datos para las filas que dependen de la rasante: marcas en los vértices y los puntos de tangencia de las curvas, cota de la rasante en ellas, terreno
        /// (<paramref name="ground"/> da la cota en un P.K.; NaN = sin dato; puede ser <c>null</c>) y pendientes de los tramos rectos entre vértices, como las rotula
        /// el programa de referencia (no las de la curva acordada) [APP §46]. Las distancias son relativas a <paramref name="pk0"/>.
        /// </summary>
        public static GuitarData FromGrade(GradeLine line, Func<double, double> ground, double pk0)
        {
            var rows = GradeReport.Rows(line, true, true, 0, ground);
            var d = new GuitarData { StartPk = pk0, Grade = new GuitarLine(), Terrain = new GuitarLine(), GradeSlopes = new List<GuitarSlopeSpan>() };
            foreach (var r in rows)
            {
                double m = r.Pk - pk0;
                if (d.Marks.Count == 0 || Math.Abs(m - d.Marks[d.Marks.Count - 1]) > 1e-9) d.Marks.Add(m);
                if (d.Grade.Count == 0 || Math.Abs(m - d.Grade.D[d.Grade.Count - 1]) > 1e-9) d.Grade.Add(m, r.Elevation);
                if (!double.IsNaN(r.Ground) && (d.Terrain.Count == 0 || Math.Abs(m - d.Terrain.D[d.Terrain.Count - 1]) > 1e-9)) d.Terrain.Add(m, r.Ground);
            }
            for (int i = 0; i + 1 < line.Vertices.Count; i++)
            {
                double a = line.Vertices[i].Pk - pk0, b = line.Vertices[i + 1].Pk - pk0;
                if (b - a < 1e-9) continue;
                d.GradeSlopes.Add(new GuitarSlopeSpan { D0 = a, D1 = b, SlopePercent = line.SegmentSlope(i) * 100 });
            }
            if (d.Terrain.Count == 0) d.Terrain = null;
            return d;
        }

        /// <summary>Elementos de la guitarra que se calculan con la rasante (los que añade la rasante, no el perfil).</summary>
        public static IEnumerable<GuitarElement> GradeElements(GuitarDefinition g)
        {
            return g.Active.Where(e => { var c = GuitarDefinition.Entry(e.Type); return c != null && c.NeedsGrade; });
        }

        /// <summary>Copia de la guitarra con solo los elementos que dibuja el perfil (terreno); los de rasante los añade el comando de la rasante y los de eje no se dibujan aún.</summary>
        public static GuitarDefinition ForProfile(GuitarDefinition g)
        {
            var c = g.Clone();
            var keep = new HashSet<GuitarElement>(TerrainElements(c));
            c.Elements = c.Elements.Where(e => keep.Contains(e) || !e.Enabled || e.Type == GuitarElementType.Unsupported).ToList();
            return c;
        }

        /// <summary>Elementos que se calculan solo con el terreno (los que dibuja <c>ITPERLON</c>).</summary>
        public static IEnumerable<GuitarElement> TerrainElements(GuitarDefinition g)
        {
            return g.Active.Where(e => { var c = GuitarDefinition.Entry(e.Type); return c != null && !c.NeedsGrade && !c.NeedsAxis; });
        }
    }
}
