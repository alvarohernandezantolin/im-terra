using System;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Escritura de .PER (spec 028, RF-1): <c>%8.3f %6.3f %6.3f</c> y ` B` opcional; CRLF, sin cabecera.</summary>
    public static partial class PerFile
    {
        public static string ToText(PerDocument doc)
        {
            if (doc == null || doc.Rows.Count == 0) throw new ArgumentException("el modelo no tiene filas");
            var sb = new StringBuilder();
            RoadText.AppendRecords(sb, doc.Rows.Count, doc.RawLines, i =>
            {
                var r = doc.Rows[i];
                string line = RoadText.FormatFixed(r.Pk, 8, 3) + " " + RoadText.FormatFixed(r.Left, 6, 3) + " " + RoadText.FormatFixed(r.Right, 6, 3);
                return string.IsNullOrEmpty(r.Mark) ? line : line + " " + r.Mark;
            });
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe uno existente salvo que se pida).</summary>
        public static void Write(PerDocument doc, string path, bool overwrite) { RoadText.WriteNew(path, ToText(doc), overwrite); }
    }

    /// <summary>Escritura de .SOB (spec 028, RF-1): <c>%9.3f %6.3f %6.3f</c>; CRLF, sin cabecera.</summary>
    public static partial class SobFile
    {
        public static string ToText(SobDocument doc)
        {
            if (doc == null || doc.Rows.Count == 0) throw new ArgumentException("el modelo no tiene filas");
            var sb = new StringBuilder();
            RoadText.AppendRecords(sb, doc.Rows.Count, doc.RawLines, i =>
            {
                var r = doc.Rows[i];
                return RoadText.FormatFixed(r.Pk, 9, 3) + " " + RoadText.FormatFixed(r.Left, 6, 3) + " " + RoadText.FormatFixed(r.Right, 6, 3);
            });
            return sb.ToString();
        }

        public static void Write(SobDocument doc, string path, bool overwrite) { RoadText.WriteNew(path, ToText(doc), overwrite); }
    }
}
