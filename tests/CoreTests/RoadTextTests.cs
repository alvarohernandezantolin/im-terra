using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de <c>RoadText</c> (spec 020): lectura de líneas, tokens, números y texto Latin-1.</summary>
    static partial class Program
    {
        /// <summary>T2.2 (spec 020, RF-13; D-3, D-4): lectura de líneas, tokens y números, y texto Latin-1 que conserva los bytes.</summary>
        static void TestRoadReadLines()
        {
            // Fines de línea: CRLF, LF, mezcla, sin salto final y con línea final en blanco
            CheckLines("a\r\nb\r\nc\r\n", "a|b|c");
            CheckLines("a\nb\nc\n", "a|b|c");
            CheckLines("a\r\nb\nc", "a|b|c");
            CheckLines("a\r\n\r\n", "a|");            // una línea en blanco final se conserva; el salto final no
            CheckLines("\r\n", "");
            CheckLines("", null);                      // texto vacío: ninguna línea
            CheckLines("solo", "solo");
            CheckLines("x\r\n\r\n\r\ny", "x|||y");

            // Latin-1: los 256 valores de byte sobreviven a leer y escribir (ANSI y UTF-8 mezclados en una cabecera)
            var all = new byte[256];
            for (int i = 0; i < 256; i++) all[i] = (byte)i;
            Check(RoadText.Latin1.GetBytes(RoadText.Latin1.GetString(all)).SequenceEqual(all), "Latin-1 no conserva todos los bytes");
            string dir = Path.Combine(_out, "road_t22");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "ruta \u00f1.txt");
            byte[] mixed = { 0x2A, 0x43, 0x3A, 0x5C, 0x72, 0xF1, 0x61, 0x0D, 0x0A, 0x2A, 0xC3, 0xB1, 0xC3, 0xA1, 0x0D, 0x0A };
            File.WriteAllBytes(f, mixed);
            string text = RoadText.ReadAllText(f);
            Check(text.Length == mixed.Length, "un byte debe ser un carácter: " + text.Length);
            RoadText.WriteAllText(f, text);
            Check(File.ReadAllBytes(f).SequenceEqual(mixed), "ida y vuelta de texto con ANSI y UTF-8 mezclados");

            // Tokens
            Check(string.Join("|", RoadText.Tokenize("  1.5 \t -2   x ")) == "1.5|-2|x", "tokens");
            Check(RoadText.Tokenize("   ").Length == 0 && RoadText.Tokenize("").Length == 0, "tokens de línea vacía");

            // Números: punto decimal siempre (aunque la cultura use coma), sin NaN ni infinitos
            var old = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("es-ES");
                double v;
                Check(RoadText.TryParseNumber("1234.047", out v) && v == 1234.047, "1234.047");
                Check(RoadText.TryParseNumber("-0.000", out v) && v == 0 && BitConverter.DoubleToInt64Bits(v) < 0, "el cero negativo conserva el signo");
                Check(RoadText.TryParseNumber("+7", out v) && v == 7, "+7");
                Check(RoadText.TryParseNumber("1e3", out v) && v == 1000, "1e3");
                Check(RoadText.TryParseNumber("-9876543210.12346", out v) && v == -9876543210.12346, "valor centinela de el programa de referencia");
                foreach (string bad in new[] { "", " ", "1,5", "1.5.2", "abc", "NaN", "Infinity", "-Infinity", "1.5x", "--1", "0x10", "1 000" })
                    Check(!RoadText.TryParseNumber(bad, out v), "no debería aceptar '" + bad + "'");
            }
            finally { Thread.CurrentThread.CurrentCulture = old; }
        }

        static void CheckLines(string text, string expectedJoinedWithBar)
        {
            var lines = RoadText.SplitLines(text);
            string got = lines.Count == 0 ? null : string.Join("|", lines);
            Check(got == expectedJoinedWithBar, string.Format("SplitLines('{0}'): esperado '{1}' y salió '{2}'",
                text.Replace("\r", "\\r").Replace("\n", "\\n"), expectedJoinedWithBar, got));
        }

        /// <summary>T2.3 (spec 020, RF-12, RF-13; D-10): avisos y errores con nombre de fichero y número de línea.</summary>
        static void TestRoadIssues()
        {
            // Aviso: fichero y línea en el texto, y también como datos
            var w = new RoadIssue(@"C:\datos\Eje1.EJE", 17, "línea no reconocida");
            Check(w.File == @"C:\datos\Eje1.EJE" && w.Line == 17 && w.Message == "línea no reconocida", "campos del aviso");
            Check(w.ToString() == "Eje1.EJE, línea 17: línea no reconocida", "texto del aviso: " + w);
            Check(new RoadIssue("Eje1.EJE", 0, "fichero sin cabecera").ToString() == "Eje1.EJE: fichero sin cabecera", "aviso sin línea");
            Check(new RoadIssue(null, 3, "x").ToString() == "(texto), línea 3: x", "aviso de un texto sin fichero");

            // Error: excepción derivada de InvalidDataException con fichero y línea
            var ex = new RoadFormatException(@"C:\datos\Solera.RAS", 4, "valor no numérico: 'abc'");
            Check(ex is FormatException, "RoadFormatException debe derivar de FormatException");
            Check(ex.FileName == @"C:\datos\Solera.RAS" && ex.Line == 4, "campos del error");
            Check(ex.Message == "Solera.RAS, línea 4: valor no numérico: 'abc'", "texto del error: " + ex.Message);
            Check(new RoadFormatException("a.LON", 0, "fichero vacío").Message == "a.LON: fichero vacío", "error sin línea");

            // Ayudantes: número obligatorio con error de estructura
            Check(RoadText.ParseNumber("12.5", "a.LON", 2, "PK") == 12.5, "ParseNumber válido");
            try { RoadText.ParseNumber("abc", "a.LON", 2, "PK"); Check(false, "debería lanzar"); }
            catch (RoadFormatException e) { Check(e.Line == 2 && e.Message.Contains("PK") && e.Message.Contains("abc") && e.Message.StartsWith("a.LON, línea 2"), e.Message); }
            try { RoadText.ParseNumber("NaN", "a.LON", 5, "cota"); Check(false, "NaN no es válido"); }
            catch (RoadFormatException e) { Check(e.Line == 5, e.Message); }

            // Fichero vacío y truncado
            var empty = new System.Collections.Generic.List<string>();
            try { RoadText.RequireLines(empty, "vacio.EJE"); Check(false, "debería lanzar"); }
            catch (RoadFormatException e) { Check(e.Message == "vacio.EJE: el fichero está vacío", e.Message); }
        }

        /// <summary>T2.4 (spec 020, RF-15; D-9): escritura atómica y política de sobrescritura.</summary>
        static void TestRoadAtomicWrite()
        {
            string dir = Path.Combine(_out, "road_t24 ruta ñ");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "datos á.RAS");

            // Fichero nuevo: se crea con los bytes exactos y sin dejar temporales
            RoadText.WriteNew(f, "uno\r\ndos\r\n", false);
            Check(File.ReadAllBytes(f).SequenceEqual(new byte[] { 0x75, 0x6E, 0x6F, 13, 10, 0x64, 0x6F, 0x73, 13, 10 }), "contenido del fichero nuevo");
            CheckNoTemp(dir, 1);

            // Existe y no se pidió sobrescribir: no se toca ni el contenido ni la fecha
            var t0 = File.GetLastWriteTimeUtc(f);
            System.Threading.Thread.Sleep(30);
            try { RoadText.WriteNew(f, "otro", false); Check(false, "debería negarse a sobrescribir"); }
            catch (IOException e) { Check(e.Message.Contains("ya existe"), e.Message); }
            Check(File.ReadAllText(f) == "uno\r\ndos\r\n" && File.GetLastWriteTimeUtc(f) == t0, "el fichero existente no debe cambiar");
            CheckNoTemp(dir, 1);

            // Existe y se pide sobrescribir: se reemplaza
            RoadText.WriteNew(f, "tres\r\n", true);
            Check(File.ReadAllText(f) == "tres\r\n", "sobrescritura");
            CheckNoTemp(dir, 1);

            // Fallo a mitad (destino bloqueado): el original queda intacto y no queda temporal
            using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                try { RoadText.WriteNew(f, "cuatro", true); Check(false, "debería fallar con el destino bloqueado"); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            Check(File.ReadAllText(f) == "tres\r\n", "el original debe seguir intacto tras un fallo");
            CheckNoTemp(dir, 1);

            // Destino que es una carpeta: error y sin temporales
            string asDir = Path.Combine(dir, "carpeta.RAS");
            Directory.CreateDirectory(asDir);
            try { RoadText.WriteNew(asDir, "x", true); Check(false, "debería fallar si el destino es una carpeta"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            CheckNoTemp(dir, 1);

            // Carpeta inexistente
            try { RoadText.WriteNew(Path.Combine(dir, "no_existe", "a.RAS"), "x", false); Check(false, "debería fallar"); }
            catch (DirectoryNotFoundException) { }

            // Caracteres fuera de Latin-1: error en lugar de escribir '?' en silencio
            try { RoadText.WriteNew(Path.Combine(dir, "b.RAS"), "raš", false); Check(false, "debería rechazar el carácter"); }
            catch (ArgumentException) { }
            Check(!File.Exists(Path.Combine(dir, "b.RAS")), "no debe quedar fichero a medias");
            CheckNoTemp(dir, 1);
        }

        /// <summary>No quedan ficheros temporales: en la carpeta solo hay <paramref name="expectedFiles"/> fichero(s) (más subcarpetas).</summary>
        static void CheckNoTemp(string dir, int expectedFiles)
        {
            var files = Directory.GetFiles(dir);
            Check(files.Length == expectedFiles, "ficheros en " + dir + ": " + string.Join(", ", files.Select(Path.GetFileName)));
        }
    }
}
