using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Segmento de la bocina de una intersección (spec 032d, RF-3): una subcarpeta con el nombre del segmento, <c>&lt;principal&gt;-&lt;secundario&gt;-Final-&lt;lado&gt;</c>, con el eje (<c>.EJE</c>)
    /// y el <c>.ITSEG</c>; cada paso posterior (rasante, transversales, sección…) añade su componente al mismo segmento.
    /// </summary>
    public static class JunctionSegment
    {
        public const string Left = "Izquierda", Right = "Derecha";

        /// <summary>Nombre por defecto del segmento: principal, secundario y lado de actuación.</summary>
        public static string SegmentName(string main, string secondary, bool leftSide)
        {
            string a = Clean(main), b = Clean(secondary);
            if (a.Length == 0 || b.Length == 0) throw new ArgumentException("Faltan los nombres de los viales principal y secundario.");
            return a + "-" + b + "-Final-" + (leftSide ? Left : Right);
        }

        static string Clean(string s)
        {
            return (s ?? "").Trim();
        }

        /// <summary>Comprueba que el nombre vale como nombre de fichero y carpeta.</summary>
        public static void ValidateName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("El segmento no tiene nombre.");
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Trim() != name || name.EndsWith(".")) throw new ArgumentException("El nombre del segmento «" + name + "» no es válido como nombre de carpeta y de fichero.");
        }

        /// <summary>Ruta del <c>.ITSEG</c> de un segmento de bocina creado en <paramref name="baseFolder"/>.</summary>
        public static string SegmentPath(string baseFolder, string name) { return Path.Combine(baseFolder, name, name + ".ITSEG"); }

        /// <summary>
        /// Crea la subcarpeta y escribe el eje y el segmento (solo con el eje por ahora). Devuelve la ruta del <c>.ITSEG</c>.
        /// </summary>
        /// <exception cref="IOException">El segmento ya existe y no se ha pedido sobrescribirlo.</exception>
        public static string Create(string baseFolder, string name, PlanAxis axis, bool overwrite)
        {
            ValidateName(name);
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje de la bocina no tiene elementos.");
            if (string.IsNullOrWhiteSpace(baseFolder)) throw new ArgumentException("Indique la carpeta del segmento.");
            string folder = Path.Combine(Path.GetFullPath(baseFolder), name);
            string seg = SegmentPath(baseFolder, name);
            if (File.Exists(seg) && !overwrite) throw new IOException("El segmento de la bocina ya existe y no se ha pedido sobrescribirlo: " + seg);
            Directory.CreateDirectory(folder);
            axis.Name = name;
            string eje = Path.Combine(folder, name + ".EJE");
            AxisEje.Write(axis, eje, true);
            var files = new Dictionary<SegmentComponentKind, string> { { SegmentComponentKind.Eje, eje } };
            SegmentText.Write(seg, SegmentFiles.FromFiles(name, folder, files));
            return Path.GetFullPath(seg);
        }

        /// <summary>
        /// Añade (o sustituye) un componente de un segmento ya escrito con un fichero existente y reescribe el <c>.ITSEG</c>; devuelve el segmento actualizado.
        /// </summary>
        public static RoadSegment SetComponent(string segmentPath, SegmentComponentKind kind, string file)
        {
            string full = Path.GetFullPath(segmentPath);
            if (!File.Exists(full)) throw new FileNotFoundException("No existe el segmento de la bocina: " + full, full);
            string folder = Path.GetDirectoryName(full);
            var seg = SegmentText.Read(full);
            var files = new Dictionary<SegmentComponentKind, string>();
            foreach (var c in seg.Components) files[c.Kind] = SegmentFiles.FullPath(folder, c);
            files[kind] = file;
            var updated = SegmentFiles.FromFiles(seg.Name, folder, files);
            SegmentText.Write(full, updated);
            return updated;
        }
    }
}
