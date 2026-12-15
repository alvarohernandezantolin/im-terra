using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del formato .LON y de las rutas de cabecera (spec 020: RF-3, RF-11, RF-12, RF-13).</summary>
    static partial class Program
    {
        /// <summary>Rutas de cabecera: los espacios se guardan como «|» y la codificación puede ser ANSI o UTF-8 (observado en la referencia).</summary>
        static void TestRoadHeaderPaths()
        {
            // Los textos son Latin-1: cada carácter es un byte del fichero
            string ansi = "*C:\\datos\\ruta|\u00f1and\u00fa|\u00e1\u00e9\u00ed\u00f3\\Eje1.EJE";                       // ñ = 0xF1
            string utf8 = "*C:\\datos\\ruta|\u00c3\u00b1and\u00c3\u00ba|\u00c3\u00a1\u00c3\u00a9\u00c3\u00ad\u00c3\u00b3\\prueba.SUP"; // ñ = 0xC3 0xB1
            string expected = "ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3";
            Check(RoadText.DecodePath(ansi) == "C:\\datos\\" + expected + "\\Eje1.EJE", "ANSI: " + RoadText.DecodePath(ansi));
            Check(RoadText.DecodePath(utf8) == "C:\\datos\\" + expected + "\\prueba.SUP", "UTF-8: " + RoadText.DecodePath(utf8));
            Check(RoadText.DecodePath("C:\\a\\b.EJE") == "C:\\a\\b.EJE", "sin asterisco ni caracteres especiales");
            Check(RoadText.DecodePath("*\u0080 y \u0095") == "\u20AC y \u2022" || RoadText.DecodePath("*\u0080 y \u0095") == "\u20AC y \u2022", "Windows-1252 en 0x80-0x9F");
            Check(RoadText.DecodePath("*") == "" && RoadText.DecodePath("") == "", "ruta vacía");

            // Escritura de una ruta nueva: espacios como «|»; ANSI o UTF-8 según se pida (UTF-8 si ANSI no puede representarla)
            string real = "C:\\datos\\" + expected + "\\Eje1.EJE";
            Check(RoadText.EncodePath(real, false) == "C:\\datos\\ruta|\u00f1and\u00fa|\u00e1\u00e9\u00ed\u00f3\\Eje1.EJE", "codificar ANSI");
            Check(RoadText.EncodePath(real, true) == "C:\\datos\\ruta|\u00c3\u00b1and\u00c3\u00ba|\u00c3\u00a1\u00c3\u00a9\u00c3\u00ad\u00c3\u00b3\\Eje1.EJE", "codificar UTF-8");
            Check(RoadText.EncodePath("C:\\x\\\u0161.EJE", false) == "C:\\x\\\u009a.EJE", "\u0161 existe en Windows-1252 (0x9A)");
            Check(RoadText.EncodePath("C:\\x\\\u0159.EJE", false) == "C:\\x\\\u00c5\u0099.EJE", "\u0159 no existe en Windows-1252: cae a UTF-8");
            Check(RoadText.DecodePath(RoadText.EncodePath(real, false)) == real && RoadText.DecodePath(RoadText.EncodePath(real, true)) == real, "ida y vuelta");
            Check(RoadText.EncodePath("C:\\sin espacios\\a.SUP", true) == "C:\\sin|espacios\\a.SUP", "solo espacios");
        }

        const string LonText =
            ("*C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.EJE\r\n") +
            ("*C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.SUP\r\n") +
            ("   0.000 1234.047 Punto Singular," + RefProgram.Code + "\r\n") +
            ("   1.725 1234.061 " + RefProgram.Code + "\r\n") +
            ("  19.458 1234.199 Punto Singular," + RefProgram.Code + "\r\n");

        /// <summary>T4.1 (RF-3): lectura de .LON.</summary>
        static void TestRoadLonRead()
        {
            var d = RasLonCheckBasics();
            // Cabeceras con 0, 1 y 2 líneas; el eje y la superficie se distinguen por la extensión
            var none = LonFile.Parse(("   0.000   45.432 " + RefProgram.Code + "\r\n   2.052   45.487 " + RefProgram.Code + "\r\n"), "n.LON");
            Check(none.HeaderLines.Count == 0 && none.EjePath == null && none.SurfacePath == null && none.Points.Count == 2, "sin cabecera");
            var onlySup = LonFile.Parse(("*C:\\x\\s.SUP\r\n   0.000   45.432 " + RefProgram.Code + "\r\n"), "s.LON");
            Check(onlySup.EjePath == null && onlySup.SurfacePath == "C:\\x\\s.SUP", "solo superficie");
            var onlyEje = LonFile.Parse(("*C:\\x\\e.EJE\r\n   0.000   45.432 " + RefProgram.Code + "\r\n"), "e.LON");
            Check(onlyEje.EjePath == "C:\\x\\e.EJE" && onlyEje.SurfacePath == null, "solo eje");

            // Comentarios: ausente, vacío y con comas; PK repetidos; anchos de PK de 8, 9 y 10 caracteres
            var c = LonFile.Parse(
                "   0.000   45.432\r\n" +          // sin comentario
                "   1.000   45.500 \r\n" +         // comentario vacío (hay un espacio final)
                "    1.000   45.500 A,B\r\n" +     // PK repetido y ancho 9
                "     1.000   45.500 x\r\n", "c.LON");  // ancho 10
            Check(c.Points[0].Comment == null && c.Points[1].Comment == "" && c.Points[2].Comment == "A,B" && c.Points[3].Comment == "x", "comentarios");
            Check(c.Points.Count == 4 && c.Points.All(p => p.Pk == (p.Line == 1 ? 0 : 1)) && c.Issues.Count == 0, "PK repetidos y anchos");

            // Línea que no encaja: aviso, se conserva en su posición y se sigue leyendo; un «*» tras los datos también
            var u = LonFile.Parse(("   0.000   45.432 " + RefProgram.Code + "\r\nsuelta\r\n*otro comentario\r\n   1.000   45.500 " + RefProgram.Code + "\r\n"), "u.LON");
            Check(u.Points.Count == 2 && u.RawLines.Count == 2 && u.RawLines[0].Text == "suelta" && u.RawLines[0].Position == 1 && u.RawLines[1].Text == "*otro comentario"
                  && u.Issues.Count == 2 && u.Issues[0].Line == 2 && u.Issues[1].Line == 3, "líneas no reconocidas");

            // Errores de estructura
            AssertRoadError(() => LonFile.Parse(("abc 1.000 " + RefProgram.Code + "\r\n"), "e.LON"), 1, "PK");
            AssertRoadError(() => LonFile.Parse(("   0.000   NaN " + RefProgram.Code + "\r\n"), "e.LON"), 1, "cota");
            AssertRoadError(() => LonFile.Parse("", "v.LON"), 0, "vacío");
            AssertRoadError(() => LonFile.Parse("*C:\\x\\e.EJE\r\n*C:\\x\\s.SUP\r\n", "solo_cabecera.LON"), 0, "puntos");

            RunRoadData(() =>
            {
                var s = LonFile.Read(Ex25(@"Ejemplo08\Resultados\Solera.LON"));
                Check(s.HeaderLines.Count == 2 && s.EjePath.EndsWith(@"Ejemplo08\Solera.EJE", StringComparison.OrdinalIgnoreCase) && s.SurfacePath.EndsWith("Solera.SUP", StringComparison.OrdinalIgnoreCase), "cabecera de Solera.LON");
                Check(s.Points[0].Pk == 0 && s.Points[0].Elevation == 1234.047 && s.Points[0].Comment == ("Punto Singular," + RefProgram.Code) && s.Points[1].Comment == RefProgram.Code, "Solera.LON puntos");
            });
            RunRoadPruebas(() =>
            {
                var e = LonFile.Read(Pruebas25("Eje1.LON"));
                Check(e.Points.Count == 36 && e.HeaderLines.Count == 2 && e.EjePath.EndsWith("Eje1.EJE") && e.SurfacePath.EndsWith("prueba_puntos.SUP"), "Eje1.LON");
                Check(e.Points[0].Pk == 0 && e.Points[0].Elevation == 45.432 && e.Points[35].Pk == 121.272 && e.Points[35].Elevation == 51.541 && e.Issues.Count == 0, "Eje1.LON valores");
                // Rutas con espacios y acentos: «|» por espacio, eje en ANSI y superficie en UTF-8
                string acc = Pruebas25("ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3\\Eje1.LON");
                if (File.Exists(acc))
                {
                    var a = LonFile.Read(acc);
                    string folder = "ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3";
                    Check(a.HeaderLines[0].Contains("|") && a.EjePath.Contains(folder) && a.SurfacePath.Contains(folder), "rutas con acentos: " + a.EjePath + " | " + a.SurfacePath);
                    Check(a.HeaderLines[0].Contains("\u00f1") && a.HeaderLines[1].Contains("\u00c3\u00b1"), "bytes ANSI y UTF-8 conservados en el texto bruto");
                }
            });
        }

        static LonDocument RasLonCheckBasics()
        {
            var d = LonFile.Parse(LonText, "Solera.LON");
            Check(d.HeaderLines.Count == 2 && d.EjePath == ("C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.EJE") && d.SurfacePath == ("C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.SUP"), "rutas de cabecera");
            Check(d.Points.Count == 3 && d.Issues.Count == 0, "tres puntos");
            Check(d.Points[0].Pk == 0 && d.Points[0].Elevation == 1234.047 && d.Points[0].Comment == ("Punto Singular," + RefProgram.Code) && d.Points[0].Line == 3, "punto singular");
            Check(d.Points[1].Pk == 1.725 && d.Points[1].Comment == RefProgram.Code && d.Points[2].Pk == 19.458 && d.Points[2].Elevation == 1234.199, "puntos 2 y 3");
            return d;
        }
    }
}
