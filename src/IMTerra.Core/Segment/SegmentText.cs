using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Lectura y escritura del <c>.ITSEG</c> (texto propio con referencias a los componentes; spec 032a, RF-2, D-2 y D-4).
    /// Una línea <c>segmento=Nombre</c> y una por componente: <c>tipo=ruta relativa;PK inicial;PK final;fecha UTC (ticks)</c>.
    /// Las rutas son relativas a la carpeta del segmento y se escriben con «/».
    /// </summary>
    public static class SegmentText
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] Keys = { "eje", "longitudinal", "transversales", "rasante", "peraltes", "sobreanchos", "seccion", "bloques" };

        public static string ToText(RoadSegment seg)
        {
            var sb = new StringBuilder();
            sb.Append("# Segmento de vial de IM-Terra\r\n");
            sb.Append("segmento=").Append(seg.Name).Append("\r\n");
            foreach (var c in seg.Components)
                sb.Append(Keys[(int)c.Kind]).Append('=').Append((c.RelativePath ?? "").Replace((char)92, '/')).Append(';')
                  .Append(c.PkStart.ToString("0.###", Inv)).Append(';').Append(c.PkEnd.ToString("0.###", Inv)).Append(';')
                  .Append(c.SavedUtc.Ticks.ToString(Inv)).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Interpreta el texto de un .ITSEG. Errores: <see cref="FormatException"/> con el número de línea.</summary>
        public static RoadSegment Parse(string text, string fileName)
        {
            var seg = new RoadSegment();
            int ln = 0;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                ln++;
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) throw new FormatException(fileName + ", línea " + ln + ": no es «clave=valor».");
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                if (key == "segmento") { seg.Name = val; continue; }
                int k = Array.IndexOf(Keys, key);
                if (k < 0) throw new FormatException(fileName + ", línea " + ln + ": componente desconocido «" + key + "».");
                var t = val.Split(';');
                double p0, p1; long ticks;
                if (t.Length != 4 || t[0].Length == 0
                    || !double.TryParse(t[1], NumberStyles.Float, Inv, out p0) || !double.TryParse(t[2], NumberStyles.Float, Inv, out p1)
                    || !long.TryParse(t[3], NumberStyles.Integer, Inv, out ticks) || ticks < 0 || ticks > DateTime.MaxValue.Ticks)
                    throw new FormatException(fileName + ", línea " + ln + ": use «ruta;PK inicial;PK final;fecha».");
                seg.Components.Add(new SegmentComponent { Kind = (SegmentComponentKind)k, RelativePath = t[0], PkStart = p0, PkEnd = p1, SavedUtc = new DateTime(ticks, DateTimeKind.Utc) });
            }
            return seg;
        }

        public static RoadSegment Read(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8), path); }
        public static void Write(string path, RoadSegment seg) { File.WriteAllText(path, ToText(seg), new UTF8Encoding(false)); }
    }
}
