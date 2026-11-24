using System;
using System.Collections.Generic;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>Componentes de un segmento ya leídos (spec 032a): lo que usan el informe, la verificación y las conversiones.</summary>
    public sealed class SegmentData
    {
        public PlanAxis Axis;
        public GradeLine Grade;
        public LonDocument Lon;
        public TraDocument Tra;
        public PerDocument Per;
        public SobDocument Sob;
        public TypicalSection Section;
    }

    /// <summary>Rutas, rangos de PK y carga de los componentes de un segmento (spec 032a, RF-1 a RF-4).</summary>
    public static class SegmentFiles
    {
        /// <summary>Extensión de fichero de cada componente (null: no hay fichero de ese tipo).</summary>
        public static string Extension(SegmentComponentKind kind)
        {
            switch (kind)
            {
                case SegmentComponentKind.Eje: return ".EJE";
                case SegmentComponentKind.Longitudinal: return ".LON";
                case SegmentComponentKind.Transversales: return ".TRA";
                case SegmentComponentKind.Rasante: return ".RAS";
                case SegmentComponentKind.Peraltes: return ".PER";
                case SegmentComponentKind.Sobreanchos: return ".SOB";
                case SegmentComponentKind.Seccion: return ".ITSEC";
                default: return null;
            }
        }

        /// <summary>Ruta completa de un componente (relativa a la carpeta del segmento).</summary>
        public static string FullPath(string folder, SegmentComponent c)
        {
            return Path.GetFullPath(Path.Combine(folder, (c.RelativePath ?? "").Replace('/', Path.DirectorySeparatorChar)));
        }

        /// <summary>Rango de PK que cubre un fichero componente; false si no tiene (sección) o está vacío.</summary>
        public static bool PkRange(SegmentComponentKind kind, string path, out double pk0, out double pk1)
        {
            pk0 = pk1 = 0;
            switch (kind)
            {
                case SegmentComponentKind.Eje: { var a = AxisEje.Read(path); if (a.Elements.Count == 0) return false; pk0 = a.StartPk; pk1 = a.EndPk; return true; }
                case SegmentComponentKind.Longitudinal: { var d = LonFile.Read(path); if (d.Points.Count == 0) return false; pk0 = d.Points[0].Pk; pk1 = d.Points[d.Points.Count - 1].Pk; return true; }
                case SegmentComponentKind.Transversales: { var d = TraFile.Read(path); if (d.Profiles.Count == 0) return false; pk0 = d.Profiles[0].Pk; pk1 = d.Profiles[d.Profiles.Count - 1].Pk; return true; }
                case SegmentComponentKind.Rasante: { var g = GradeRas.FromDocument(RasFile.Read(path)); if (g.Vertices.Count == 0) return false; pk0 = g.StartPk; pk1 = g.EndPk; return true; }
                case SegmentComponentKind.Peraltes: { var d = PerFile.Read(path); if (d.Rows.Count == 0) return false; pk0 = d.Rows[0].Pk; pk1 = d.Rows[d.Rows.Count - 1].Pk; return true; }
                case SegmentComponentKind.Sobreanchos: { var d = SobFile.Read(path); if (d.Rows.Count == 0) return false; pk0 = d.Rows[0].Pk; pk1 = d.Rows[d.Rows.Count - 1].Pk; return true; }
                default: return false;
            }
        }

        /// <summary>Lee los componentes presentes del segmento. Un componente cuyo fichero falta se deja en null.</summary>
        public static SegmentData Load(RoadSegment seg, string folder)
        {
            var d = new SegmentData();
            foreach (var c in seg.Components)
            {
                string p = FullPath(folder, c);
                if (!File.Exists(p)) continue;
                switch (c.Kind)
                {
                    case SegmentComponentKind.Eje: d.Axis = AxisEje.Read(p); break;
                    case SegmentComponentKind.Longitudinal: d.Lon = LonFile.Read(p); break;
                    case SegmentComponentKind.Transversales: d.Tra = TraFile.Read(p); break;
                    case SegmentComponentKind.Rasante: d.Grade = GradeRas.FromDocument(RasFile.Read(p)); break;
                    case SegmentComponentKind.Peraltes: d.Per = PerFile.Read(p); break;
                    case SegmentComponentKind.Sobreanchos: d.Sob = SobFile.Read(p); break;
                    case SegmentComponentKind.Seccion: d.Section = SectionFile.Read(p); break;
                }
            }
            return d;
        }
    }
}
