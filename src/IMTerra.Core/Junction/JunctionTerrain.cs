using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Resultado del terreno modificado de una bocina: secciones de proyecto, su <c>.TRA</c>, la superficie de proyecto y los avisos.</summary>
    public sealed class JunctionTerrainResult
    {
        public readonly List<ProjectSection> Sections = new List<ProjectSection>();
        public TraDocument Modified;
        public Tin ProjectSurface;
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Terreno modificado de la bocina (spec 032d, RF-8; [REF cap.13 p.10]): con el eje, la rasante, el peralte y la sección del segmento de la bocina calcula en cada P.K. la sección de
    /// proyecto (plataforma y taludes de desmonte y terraplén —solo en el lado exterior— hasta el terreno) con las rutinas de la 007 y la superficie de proyecto entre secciones
    /// consecutivas. La fusión de las dos bocinas es la unión de sus superficies de proyecto (sin retriangular el terreno).
    /// </summary>
    public static class JunctionTerrain
    {
        public const string NotSame = "Los enlaces seleccionados no pertenecen a la misma intersección";

        /// <summary>Calcula el terreno modificado de una bocina sobre una superficie, con una sección cada <paramref name="interval"/> m (más los extremos y los límites de elemento).</summary>
        /// <exception cref="ArgumentException">Falta el eje, la rasante o la sección del segmento, o la superficie.</exception>
        public static JunctionTerrainResult Modify(SegmentData d, ISurface surface, double interval = 1)
        {
            if (d == null || d.Axis == null) throw new ArgumentException("El segmento de la bocina no tiene eje (créelo con ITENLACECREAR).");
            if (d.Grade == null) throw new ArgumentException(JunctionSection.NoGrade + ".");
            if (d.Section == null) throw new ArgumentException("El segmento de la bocina no tiene sección (defínala con ITENLACESECCION).");
            if (surface == null) throw new ArgumentException("Falta la superficie.");
            if (!(interval > 0)) throw new ArgumentException("El intervalo debe ser positivo.");
            var res = new JunctionTerrainResult();
            var pks = CrossSampler.Stations(d.Axis, new CrossSamplerOptions { PkStart = d.Axis.StartPk, PkEnd = d.Axis.EndPk, Interval = interval, CurveInterval = interval, Singular = true });
            var par = new SectionParameters { Per = d.Per, Sob = d.Sob };
            res.Sections.AddRange(SectionProject.SolveAll(d.Axis, d.Grade, surface, par, d.Section, pks, false, res.Warnings));
            if (res.Sections.Count < 2) throw new ArgumentException("No se han podido calcular dos secciones de la bocina.");
            res.Modified = SectionTra.ToDocument(res.Sections, null, null);
            res.ProjectSurface = SectionSurface.Build(d.Axis, res.Sections);
            return res;
        }

        /// <summary>Escribe el terreno modificado de la bocina en <c>&lt;segmento&gt;_modificado.TRA</c> junto al segmento y devuelve su ruta.</summary>
        public static string SaveModified(JunctionTerrainResult r, string segmentPath, string axisPath, string surfacePath)
        {
            string full = Path.GetFullPath(segmentPath);
            string path = Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + "_modificado.TRA");
            var doc = SectionTra.ToDocument(r.Sections, axisPath, surfacePath);
            TraFile.Write(doc, path, true);
            return path;
        }

        /// <summary>¿Son dos bocinas de la misma intersección? Mismo vial principal y secundario (rutas relativas a su carpeta resueltas) y lados distintos.</summary>
        public static bool SameIntersection(string segmentA, JunctionFile a, string segmentB, JunctionFile b)
        {
            Func<string, string, string> resolve = (seg, rel) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(seg)), rel.Replace('/', Path.DirectorySeparatorChar)));
            return string.Equals(resolve(segmentA, a.MainSegment), resolve(segmentB, b.MainSegment), StringComparison.OrdinalIgnoreCase)
                && string.Equals(resolve(segmentA, a.SecondarySegment), resolve(segmentB, b.SecondarySegment), StringComparison.OrdinalIgnoreCase)
                && a.LeftSide != b.LeftSide;
        }

        /// <summary>Unión de las superficies de proyecto de las bocinas en una sola (vértices y triángulos concatenados).</summary>
        public static Tin Merge(IEnumerable<Tin> surfaces)
        {
            var list = (surfaces ?? new Tin[0]).Where(t => t != null).ToList();
            if (list.Count == 0) throw new ArgumentException("No hay superficies que unir.");
            var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>(); var tris = new List<int>();
            foreach (var t in list)
            {
                int off = xs.Count;
                xs.AddRange(t.X); ys.AddRange(t.Y); zs.AddRange(t.Z);
                tris.AddRange(t.T.Select(i => i + off));
            }
            return new Tin(xs.ToArray(), ys.ToArray(), zs.ToArray(), tris.ToArray());
        }
    }
}
