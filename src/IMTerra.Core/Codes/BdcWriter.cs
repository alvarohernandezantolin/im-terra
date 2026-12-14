using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Escritura de filas en una BDC con el formato de el programa de referencia (spec 055, RF-4 y D-4): se añaden al final sin reescribir las que hay,
    /// con la codificación (UTF-8 o ANSI) y el fin de línea del fichero. Nunca se escribe en la BDC de una instalación de el programa de referencia
    /// (<see cref="IsProtected"/>). Sin referencias de CAD.
    /// </summary>
    public static class BdcWriter
    {
        /// <summary>Fila nueva con los valores por defecto de la spec 055 (D-4): nivel 1, punto, capa = código, color 7, sin bloque.</summary>
        public static CodeEntry Defaults(string code)
        {
            string c = (code ?? "").Trim();
            return new CodeEntry
            {
                Code = c, Level = 1, Kind = CodeKind.Block, Layer = c, Color = 7, Element = "-", Thickness = -3,
                ElevationBlock = "-", Object3D = "-", Description = "", ScalePlan = 1, ScaleElevation = 1, Scale3D = 1,
            };
        }

        /// <summary>Una fila de 13 columnas separadas por tabuladores, como las de `REF.BDC`.</summary>
        public static string Row(CodeEntry e)
        {
            var ci = CultureInfo.InvariantCulture;
            string kind = e.Kind == CodeKind.Line ? "L" : e.Kind == CodeKind.Block2 ? "2" : e.Kind == CodeKind.Block3 ? "3" : "P";
            Func<string, string> col = s => string.IsNullOrEmpty(s) ? " " : s.Replace('\t', ' ');
            return string.Join("\t", new[]
            {
                col(e.Code), e.Level.ToString(ci).PadLeft(3), kind, col(e.Layer), e.Color.ToString(ci).PadLeft(3), col(e.Element),
                e.Thickness.ToString("0.000", ci), col(e.ElevationBlock), col(e.Object3D), col(e.Description),
                e.ScalePlan.ToString("0.000", ci), e.ScaleElevation.ToString("0.000", ci), e.Scale3D.ToString("0.000", ci),
            });
        }

        /// <summary>
        /// ¿Es la BDC de una instalación (carpeta de programas o de el editor del programa de referencia)? En esas no se escribe nunca (spec 055, RNF-2).
        /// </summary>
        public static bool IsProtected(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return true;
            string p;
            try { p = Path.GetFullPath(path); } catch (Exception) { return true; }
            if (p.IndexOf(@"\el editor del programa de referencia\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (var sf in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string root = Environment.GetFolderPath(sf);
                if (!string.IsNullOrEmpty(root) && p.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// Añade al final las filas cuyo código no está ya en la BDC (con comodines, como «Existe en BDC»); devuelve cuántas.
        /// Lanza <see cref="InvalidOperationException"/> si la BDC está protegida.
        /// </summary>
        public static int Append(string path, IEnumerable<CodeEntry> entries)
        {
            if (IsProtected(path)) throw new InvalidOperationException("No se escribe en la BDC de una instalación: " + path);
            byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
            var table = bytes.Length > 0 ? BdcFile.Read(path).Entries : new List<CodeEntry>();
            var add = new List<CodeEntry>();
            foreach (var e in entries ?? Enumerable.Empty<CodeEntry>())
            {
                if (e == null || string.IsNullOrWhiteSpace(e.Code)) continue;
                if (CodeMatcher.Find(table, e.Code.Trim()) != null) continue;
                table.Add(e); add.Add(e);
            }
            if (add.Count == 0) return 0;

            string asText = RoadText.Latin1.GetString(bytes);
            bool crlf = bytes.Length == 0 || asText.Contains("\r\n");
            string nl = crlf ? "\r\n" : "\n";
            bool utf8 = IsUtf8WithText(bytes);
            var sb = new StringBuilder();
            if (bytes.Length > 0 && bytes[bytes.Length - 1] != (byte)'\n') sb.Append(nl);
            foreach (var e in add) sb.Append(Row(e)).Append(nl);
            byte[] extra = utf8 ? new UTF8Encoding(false).GetBytes(sb.ToString()) : Ansi(sb.ToString());
            using (var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read)) fs.Write(extra, 0, extra.Length);
            return add.Count;
        }

        /// <summary>
        /// Crea <paramref name="dest"/> como copia de <paramref name="source"/> (la BDC en uso, también la de el programa de referencia, que solo se lee) más
        /// las filas nuevas (spec 055, P-2). No sobrescribe un fichero que ya exista. Devuelve las filas añadidas.
        /// </summary>
        public static int CopyWith(string source, string dest, IEnumerable<CodeEntry> entries)
        {
            if (File.Exists(dest)) throw new IOException("Ya existe " + dest);
            string dir = Path.GetDirectoryName(Path.GetFullPath(dest));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.Copy(source, dest, false);
            File.SetAttributes(dest, FileAttributes.Normal);
            return Append(dest, entries);
        }

        /// <summary>¿Tiene caracteres no ASCII y son UTF-8 válido? (si solo hay ASCII, se escribe en ANSI como las BDC de el programa de referencia).</summary>
        static bool IsUtf8WithText(byte[] bytes)
        {
            bool any = false;
            foreach (byte b in bytes) if (b >= 0x80) { any = true; break; }
            if (!any) return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            try { new UTF8Encoding(false, true).GetString(bytes); return true; }
            catch (DecoderFallbackException) { return false; }
        }

        /// <summary>ANSI (Windows-1252) sin depender de las páginas de códigos de .NET: Latin-1 y «?» para lo demás.</summary>
        static byte[] Ansi(string s)
        {
            var res = new byte[s.Length];
            for (int i = 0; i < s.Length; i++) res[i] = s[i] < 0x100 && (s[i] < 0x80 || s[i] > 0x9F) ? (byte)s[i] : (byte)'?';
            return res;
        }
    }
}
