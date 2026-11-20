using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del formato .RAS (spec 020: RF-5, RF-9, RF-10, RF-12 a RF-14, RF-16).</summary>
    static partial class Program
    {
        const string RasSix =
            "     0.000000 1234.047000     0.000    0.000    0.000 P\r\n" +
            "    21.027291 1234.220228   650.000    7.288    0.041 P\r\n" +
            "   358.333000 1234.650544     0.000    0.000    0.000 P\r\n";

        /// <summary>T3.1 (RF-5): lectura de las variantes de 2, 6 y 8 campos y de los casos no reconocidos.</summary>
        static void TestRoadRasRead()
        {
            // Variante de seis columnas
            var d = RasFile.Parse(RasSix, "Solera.RAS");
            Check(d.Layout == RasLayout.SixColumns && d.Vertices.Count == 3 && d.Issues.Count == 0, "seis columnas: " + d.Vertices.Count);
            var v = d.Vertices[1];
            Check(v.Pk == 21.027291 && v.Elevation == 1234.220228 && v.Parameter == 650 && v.Tangent == 7.288 && v.Sag == 0.041 && v.Kind == "P" && !v.HasExit && v.Line == 2,
                "vértice 2 de seis columnas");
            Check(d.Vertices[0].Parameter == 0 && d.Vertices[2].Pk == 358.333, "extremos sin acuerdo");

            // Variante corta de dos columnas (con espacio final)
            var d2 = RasFile.Parse("     0.000   61.448 \r\n    22.430   69.206 \r\n", "Eje2.ras");
            Check(d2.Layout == RasLayout.TwoColumns && d2.Vertices.Count == 2 && d2.Vertices[1].Pk == 22.43 && d2.Vertices[1].Elevation == 69.206 && d2.Vertices[1].Kind == "", "dos columnas");

            // Ocho campos: acuerdo asimétrico (la rama de salida sigue a la letra) y letra circular
            var d3 = RasFile.Parse(
                "     0.000000  100.000000     0.000    0.000    0.000 P\r\n" +
                "   100.000000  102.000000  1000.000   24.999    0.312 C\r\n" +
                "   200.000000   99.000000  1500.000   37.500    0.469 P  800.000   20.000\r\n", "a.RAS");
            Check(d3.Vertices[1].Kind == "C" && d3.Vertices[1].Parameter == 1000 && !d3.Vertices[1].HasExit, "circular");
            var a = d3.Vertices[2];
            Check(a.Kind == "P" && a.Parameter == 1500 && a.HasExit && a.ExitParameter == 800 && a.ExitTangent == 20 && d3.Issues.Count == 0, "asimétrico");

            // Letra desconocida: aviso, y se conserva
            var d4 = RasFile.Parse("     0.000000  100.000000     0.000    0.000    0.000 X\r\n", "b.RAS");
            Check(d4.Vertices[0].Kind == "X" && d4.Issues.Count == 1 && d4.Issues[0].Line == 1 && d4.Issues[0].File == "b.RAS", "letra desconocida");

            // Línea que no encaja (7 campos): aviso, se conserva en su posición y se sigue leyendo
            var d5 = RasFile.Parse(
                "     0.000000  100.000000     0.000    0.000    0.000 P\r\n" +
                "1 2 3 4 5 6 7\r\n" +
                "   100.000000  102.000000     0.000    0.000    0.000 P\r\n", "c.RAS");
            Check(d5.Vertices.Count == 2 && d5.RawLines.Count == 1 && d5.RawLines[0].Text == "1 2 3 4 5 6 7" && d5.RawLines[0].Position == 1
                  && d5.Issues.Count == 1 && d5.Issues[0].Line == 2, "línea no reconocida");

            // Líneas en blanco: se ignoran sin aviso
            Check(RasFile.Parse(RasSix + "\r\n\r\n", "d.RAS").Vertices.Count == 3, "líneas en blanco");

            // Errores de estructura: valor no numérico en una línea reconocible
            AssertRoadError(() => RasFile.Parse("     0.000000  abc     0.000    0.000    0.000 P\r\n", "e.RAS"), 1, "cota");
            AssertRoadError(() => RasFile.Parse(RasSix + "NaN 1\r\n", "e.RAS"), 4, "PK");
            AssertRoadError(() => RasFile.Parse("", "vacio.RAS"), 0, "vacío");
            AssertRoadError(() => RasFile.Parse("\r\n  \r\n", "blancos.RAS"), 0, "vértices");

            // Ficheros reales de el editor del programa de referencia y de el programa de referencia
            RunRoadData(() =>
            {
                var s = RasFile.Read(Ex25(@"Ejemplo11\Solera.RAS"));
                Check(s.Vertices.Count == 7 && s.Issues.Count == 0 && s.Layout == RasLayout.SixColumns, "Solera.RAS: " + s.Vertices.Count);
                Check(s.Vertices[1].Parameter == 650 && s.Vertices[1].Tangent == 7.288 && s.Vertices[1].Sag == 0.041 && s.Vertices[6].Pk == 358.333, "Solera.RAS valores");
            });
        }

        /// <summary>Ejecuta el cuerpo solo si hay datos de ejemplo; si faltan, lo da por omitido (la prueba de presencia ya avisa).</summary>
        static void RunRoadData(Action body)
        {
            if (Skip25 || !Directory.Exists(Examples25Dir)) return;
            body();
        }

        /// <summary>Exige un RoadFormatException con la línea indicada y un texto que contenga <paramref name="contains"/>.</summary>
        static void AssertRoadError(Action a, int line, string contains)
        {
            try { a(); }
            catch (RoadFormatException e)
            {
                Check(e.Line == line && e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0,
                    "error esperado en línea " + line + " con '" + contains + "': " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: debería lanzar RoadFormatException (" + contains + ")");
        }
    }
}
