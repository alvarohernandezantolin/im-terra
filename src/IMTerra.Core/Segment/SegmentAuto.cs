using System;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>«Automático»: toma de una carpeta los ficheros con el nombre del segmento (spec 032a, RF-3).</summary>
    public static class SegmentAuto
    {
        static readonly SegmentComponentKind[] Order =
        {
            SegmentComponentKind.Eje, SegmentComponentKind.Longitudinal, SegmentComponentKind.Transversales, SegmentComponentKind.Rasante,
            SegmentComponentKind.Peraltes, SegmentComponentKind.Sobreanchos, SegmentComponentKind.Seccion
        };

        /// <summary>
        /// Crea un segmento con los ficheros <c>nombre.EJE .LON .TRA .RAS .PER .SOB .ITSEC</c> que haya en la carpeta (sin distinguir
        /// mayúsculas). Los que no existen se omiten; <see cref="RoadSegment.IsValid"/> dice si faltan los obligatorios.
        /// </summary>
        public static RoadSegment Build(string folder, string name)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("No existe la carpeta del segmento: " + folder);
            var seg = new RoadSegment { Name = name };
            foreach (var kind in Order)
            {
                string file = Find(folder, name + SegmentFiles.Extension(kind));
                if (file == null) continue;
                var c = new SegmentComponent { Kind = kind, RelativePath = Path.GetFileName(file), SavedUtc = File.GetLastWriteTimeUtc(file) };
                double p0, p1;
                if (SegmentFiles.PkRange(kind, file, out p0, out p1)) { c.PkStart = p0; c.PkEnd = p1; }
                seg.Components.Add(c);
            }
            return seg;
        }

        static string Find(string folder, string fileName)
        {
            foreach (string f in Directory.GetFiles(folder))
                if (string.Equals(Path.GetFileName(f), fileName, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }
    }
}
