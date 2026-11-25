using System;
using System.Globalization;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Lector de la base de datos de códigos (BDC) de el programa de referencia (spec 010, RF-1): texto con tabuladores, una fila por código.
    /// Tolera las variantes de las seis BDC de la instalación (T0.4): UTF-8 o ANSI (Windows-1252) detectado por fichero, CRLF o LF,
    /// 13 columnas, 12 (sin descripción) y 10 (BDC antigua, sin escalas), números con espacios y coma o punto decimal. Solo lectura.
    /// </summary>
    public static class BdcFile
    {
        /// <summary>Lee una BDC. Un fichero que no existe lanza <see cref="IOException"/>.</summary>
        public static BdcResult Read(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            // Un carácter por byte y, después, UTF-8 si los bytes lo son y, si no, Windows-1252 (como las rutas de los .LON)
            string text = RoadText.DecodeText(RoadText.Latin1.GetString(bytes));
            return Parse(text);
        }

        /// <summary>Interpreta el texto de una BDC (ya decodificado). Las filas no válidas se omiten y se anotan en <see cref="BdcResult.Issues"/>.</summary>
        public static BdcResult Parse(string text)
        {
            var res = new BdcResult();
            if (string.IsNullOrEmpty(text)) return res;
            if (text[0] == '\uFEFF') text = text.Substring(1);
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                int no = i + 1;
                if (line.Trim().Length == 0 || line.TrimStart()[0] == '#') continue;
                ParseRow(line, no, res);
            }
            return res;
        }

        static void ParseRow(string line, int no, BdcResult res)
        {
            string[] f = line.Split('\t');
            int n = f.Length;
            if (n < 6) { Issue(res, no, "faltan columnas (" + n + " de al menos 6: código, nivel, tipo, capa, color y elemento)"); return; }
            string code = f[0].Trim();
            if (code.Length == 0) { Issue(res, no, "código vacío"); return; }
            if (!int.TryParse(f[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int color))
            { Issue(res, no, "color no numérico («" + f[4].Trim() + "») en el código " + code); return; }

            var e = new CodeEntry { Code = code, Color = color, Line = no, Layer = f[3].Trim(), Element = f[5].Trim() };

            string kind = f[2].Trim().ToUpperInvariant();
            switch (kind)
            {
                case "P": e.Kind = CodeKind.Block; break;
                case "L": e.Kind = CodeKind.Line; break;
                case "2": e.Kind = CodeKind.Block2; break;
                case "3": e.Kind = CodeKind.Block3; break;
                default: e.Kind = CodeKind.Unknown; Issue(res, no, "tipo desconocido («" + f[2].Trim() + "») en el código " + code); break;
            }
            if (!int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out e.Level))
            { e.Level = 0; Issue(res, no, "nivel no numérico («" + f[1].Trim() + "») en el código " + code); }

            if (n > 6 && TryNumber(f[6], out double th)) e.Thickness = th;
            if (n > 7) e.ElevationBlock = f[7].Trim();
            if (n > 8) e.Object3D = f[8].Trim();
            // 13 columnas: descripción en la 10 y escalas en 11-13; 12: sin descripción y escalas en 10-12; 10 u 11: descripción y sin escalas
            if (n >= 13) e.Description = f[9].Trim();
            else if (n >= 10 && n != 12) e.Description = f[9].Trim();
            int s = n >= 13 ? 10 : (n == 12 ? 9 : -1);
            if (s >= 0)
            {
                e.ScalePlan = Scale(f[s], res, no, code);
                e.ScaleElevation = Scale(f[s + 1], res, no, code);
                e.Scale3D = Scale(f[s + 2], res, no, code);
            }
            res.Entries.Add(e);
        }

        static double Scale(string s, BdcResult res, int no, string code)
        {
            if (TryNumber(s, out double v)) return v;
            Issue(res, no, "escala no numérica («" + s.Trim() + "») en el código " + code + ": se usa 1");
            return 1;
        }

        static bool TryNumber(string s, out double v)
            => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        static void Issue(BdcResult res, int no, string text) => res.Issues.Add(new BdcIssue { Line = no, Text = text });
    }
}
