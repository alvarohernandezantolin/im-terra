using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una sección del modelo de visibilidad: el terreno del .TRA y la plataforma de la sección tipo en ese PK.</summary>
    public sealed class VisibilitySection
    {
        public double Pk;
        /// <summary>Punto del eje y vectores unitarios tangente (sentido del PK) y a la derecha.</summary>
        public double X, Y, Tx, Ty, Rx, Ry;
        /// <summary>Terreno (desplazamiento creciente, cota).</summary>
        public double[] TerrainOffset, TerrainZ;
        /// <summary>Plataforma de izquierda a derecha, con el eje (desplazamiento creciente, cota = la de la rasante en todo el ancho).</summary>
        public double[] PlatformOffset, PlatformZ;

        /// <summary>Cota de una polilínea en el desplazamiento; NaN fuera de ella.</summary>
        internal static double At(double[] o, double[] z, double off)
        {
            if (o.Length == 0 || off < o[0] - 1e-9 || off > o[o.Length - 1] + 1e-9) return double.NaN;
            for (int k = 0; k + 1 < o.Length; k++)
                if (off <= o[k + 1] + 1e-9)
                {
                    double d = o[k + 1] - o[k];
                    return d <= 1e-12 ? Math.Max(z[k], z[k + 1]) : z[k] + (z[k + 1] - z[k]) * (off - o[k]) / d;
                }
            return z[z.Length - 1];
        }

        /// <summary>Cota del perfil que tapa la visual: el máximo del terreno y la plataforma (D-4: el desmonte no cuenta); NaN fuera de los dos.</summary>
        public double ObstructionAt(double off)
        {
            double t = At(TerrainOffset, TerrainZ, off), p = At(PlatformOffset, PlatformZ, off);
            if (double.IsNaN(t)) return p;
            if (double.IsNaN(p)) return t;
            return Math.Max(t, p);
        }

        /// <summary>
        /// El vértice que tapa (P-3): de los vértices del perfil por encima de la cota <paramref name="z"/> (los del terreno o la plataforma que no quedan
        /// por debajo del otro), el más cercano al desplazamiento <paramref name="off"/>. Devuelve su desplazamiento y si es del terreno.
        /// </summary>
        internal void Blocker(double off, double z, out double offset, out bool terrain)
        {
            offset = off; terrain = true;
            double best = double.MaxValue;
            for (int pass = 0; pass < 2; pass++)
            {
                var o = pass == 0 ? TerrainOffset : PlatformOffset; var zz = pass == 0 ? TerrainZ : PlatformZ;
                var other = pass == 0 ? PlatformOffset : TerrainOffset; var otherZ = pass == 0 ? PlatformZ : TerrainZ;
                for (int k = 0; k < o.Length; k++)
                {
                    if (!(zz[k] > z)) continue;
                    double oz = At(other, otherZ, o[k]);
                    if (!double.IsNaN(oz) && oz > zz[k] + 1e-9) continue; // oculto bajo el otro perfil
                    double d = Math.Abs(o[k] - off);
                    if (d < best - 1e-9) { best = d; offset = o[k]; terrain = pass == 0; }
                }
            }
        }
    }

    /// <summary>
    /// Modelo de visibilidad de un segmento (spec 062d, RF-3): una sección por cada perfil de las transversales del terreno, con el terreno y la plataforma
    /// de la sección tipo. La plataforma tiene el ancho de <see cref="SectionSolver.Platform"/> (con el sobreancho) y la cota de la rasante en todo él: como
    /// el programa de referencia, no se tiene en cuenta el bombeo ni el peralte (con el bombeo del 2 %, V1 da 18 filas distintas de el programa de referencia; §81). La rasante da también las
    /// alturas de ojo y objetivo.
    /// </summary>
    public sealed class VisibilityModel
    {
        public PlanAxis Axis;
        public GradeLine Grade;
        public readonly List<VisibilitySection> Sections = new List<VisibilitySection>();

        public const string NoGrade = "El segmento no tiene rasante.";
        public const string NoTerrain = "El segmento no tiene transversales del terreno (.TRA); genérelas antes con ITTRAGENERAR.";
        public const string NoSection = "El segmento no tiene sección tipo (.ITSEC); sin ella no hay calzada que compruebe la visual (el programa de referencia: «No se encuentran asignaciones»).";

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        /// <summary>El modelo del segmento.</summary>
        /// <exception cref="InvalidOperationException">Falta el eje, la rasante, las transversales o la sección tipo.</exception>
        public static VisibilityModel FromSegment(SegmentData d)
        {
            if (d == null || d.Axis == null || d.Axis.Elements.Count == 0) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (d.Grade == null || d.Grade.Vertices.Count < 2) throw new InvalidOperationException(NoGrade);
            if (d.Tra == null || d.Tra.Profiles.Count == 0) throw new InvalidOperationException(NoTerrain);
            if (d.Section == null) throw new InvalidOperationException(NoSection);
            var m = new VisibilityModel { Axis = d.Axis, Grade = d.Grade };
            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            foreach (var p in d.Tra.Profiles.OrderBy(x => x.Pk))
            {
                if (p.Pk < d.Axis.StartPk - 1e-6 || p.Pk > d.Axis.EndPk + 1e-6) continue;
                double z0 = GradeQuery.ElevationAt(d.Grade, p.Pk);
                if (double.IsNaN(z0)) continue; // la rasante no cubre esta sección
                var a = AxisQuery.PointAt(d.Axis, p.Pk);
                double az = AxisMath.GonToRad(a.Azimuth);
                var s = new VisibilitySection { Pk = p.Pk, X = a.X, Y = a.Y, Tx = Math.Sin(az), Ty = Math.Cos(az), Rx = Math.Cos(az), Ry = -Math.Sin(az) };
                var ter = p.Points.OrderBy(t => t.Offset).ToList();
                s.TerrainOffset = ter.Select(t => t.Offset).ToArray(); s.TerrainZ = ter.Select(t => t.Elevation).ToArray();
                var left = SectionSolver.Platform(d.Section, -1, z0, sp.LeftPercent(p.Pk), sp.LeftWidening(p.Pk));
                var right = SectionSolver.Platform(d.Section, +1, z0, sp.RightPercent(p.Pk), sp.RightWidening(p.Pk));
                var po = new List<double>(); var pz = new List<double>();
                for (int k = left.Count - 1; k >= 0; k--) { po.Add(left[k].Offset); pz.Add(left[k].Elevation); }
                po.Add(0); pz.Add(z0);
                foreach (var q in right) { po.Add(q.Offset); pz.Add(q.Elevation); }
                // la plataforma tapa a la cota de la rasante en todo su ancho: el programa de referencia no tiene en cuenta el bombeo (V1-V3, §81; plan 062d, P-2 corregido)
                s.PlatformOffset = po.ToArray(); s.PlatformZ = pz.Select(z => z0).ToArray();
                m.Sections.Add(s);
            }
            if (m.Sections.Count == 0) throw new InvalidOperationException("Las transversales del terreno no caen dentro del eje y de la rasante.");
            return m;
        }

        /// <summary>Punto a <paramref name="offset"/> m a la derecha del eje en el PK, y cota de la rasante.</summary>
        public void Point(double pk, double offset, out double x, out double y, out double z)
        {
            var a = AxisQuery.PointAt(Axis, pk);
            double az = AxisMath.GonToRad(a.Azimuth);
            x = a.X + offset * Math.Cos(az); y = a.Y - offset * Math.Sin(az);
            z = GradeQuery.ElevationAt(Grade, pk);
        }
    }
}
