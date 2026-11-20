using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de escritura del formato .RAS (spec 020: RF-9, RF-10, RF-11).</summary>
    static partial class Program
    {
        /// <summary>Ejecuta el cuerpo solo si hay carpeta de ficheros generados con el programa de referencia (ITCP_PRUEBAS25); si no, no hace nada.</summary>
        static void RunRoadPruebas(Action body)
        {
            if (Skip25 || Pruebas25Dir == null || !Directory.Exists(Pruebas25Dir)) return;
            body();
        }

        /// <summary>Lee el fichero, lo vuelve a escribir y exige los mismos bytes.</summary>
        static void CheckRasRoundTrip(string path)
        {
            string original = RoadText.ReadAllText(path);
            var doc = RasFile.Read(path);
            string text = RasFile.ToText(doc);
            if (text != original)
            {
                int i = 0;
                while (i < text.Length && i < original.Length && text[i] == original[i]) i++;
                throw new Exception("Comprobación fallida: la ida y vuelta de " + Path.GetFileName(path) + " difiere en el byte " + i
                    + ": esperado '" + (i < original.Length ? original.Substring(i, Math.Min(30, original.Length - i)) : "") + "' y salió '"
                    + (i < text.Length ? text.Substring(i, Math.Min(30, text.Length - i)) : "") + "'");
            }
        }

        /// <summary>T3.2 (RF-9, RF-10): escritura canónica del .RAS e ida y vuelta byte a byte.</summary>
        static void TestRoadRasWrite()
        {
            // Textos sintéticos en formato REF 25: lectura y escritura reproducen exactamente los bytes
            foreach (string text in new[]
            {
                RasSix,
                "     0.000   61.448 \r\n    22.430   69.206 \r\n",
                "     0.000000  100.000000     0.000    0.000    0.000 P\r\n" +
                "   100.000000  102.000000  1000.000   24.999    0.312 C\r\n" +
                "   200.000000   99.000000  1500.000   37.500    0.469 P  800.000   20.000\r\n" +
                "   300.000000  101.000000     0.000    0.000    0.000 P\r\n",
            })
                Check(RasFile.ToText(RasFile.Parse(text, "s.RAS")) == text, "ida y vuelta sintética: " + text.Substring(0, 40));

            // Letra desconocida y línea no reconocida se conservan en su posición
            string rare = "     0.000000  100.000000     0.000    0.000    0.000 X\r\n" +
                          "1 2 3 4 5 6 7\r\n" +
                          "   100.000000  102.000000     0.000    0.000    0.000 P\r\n";
            Check(RasFile.ToText(RasFile.Parse(rare, "r.RAS")) == rare, "letra desconocida y línea cruda");

            // Una LF y la falta de salto final se normalizan a CRLF con salto final (los 74 ficheros de ejemplo terminan así)
            Check(RasFile.ToText(RasFile.Parse("     0.000   61.448 \n    22.430   69.206 ", "n.RAS")) == "     0.000   61.448 \r\n    22.430   69.206 \r\n", "normalización de fin de línea");

            // Construir un modelo desde cero (H3): sin letra en la variante de seis columnas se escribe «P»
            var doc = new RasDocument();
            doc.Vertices.Add(new RasVertex { Pk = 0, Elevation = 1234.047 });
            doc.Vertices.Add(new RasVertex { Pk = 21.027291, Elevation = 1234.220228, Parameter = 650, Tangent = 7.288, Sag = 0.041, Kind = "P" });
            doc.Vertices.Add(new RasVertex { Pk = 358.333, Elevation = 1234.650544, Kind = "P" });
            Check(RasFile.ToText(doc) == RasSix, "modelo construido a mano");
            Check(doc.Vertices[0].Kind == "", "ToText no modifica el modelo");

            // Cero negativo en el PK o la cota se conserva
            var neg = new RasDocument();
            neg.Vertices.Add(new RasVertex { Pk = 0, Elevation = -0.0, Kind = "P" });
            Check(RasFile.ToText(neg) == "     0.000000   -0.000000     0.000    0.000    0.000 P\r\n", "cero negativo");

            // Escritura a fichero (RF-15 ya probada en T2.4): contenido exacto y política de sobrescritura
            string dir = Path.Combine(_out, "road_ras");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "nueva ñ.RAS");
            if (File.Exists(f)) File.Delete(f);
            RasFile.Write(RasFile.Parse(RasSix, "s.RAS"), f, false);
            Check(RoadText.ReadAllText(f) == RasSix, "Write");
            try { RasFile.Write(doc, f, false); Check(false, "no debe sobrescribir"); } catch (IOException) { }

            // Ficheros reales
            RunRoadData(() =>
            {
                foreach (string rel in new[] { @"Ejemplo11\Solera.RAS" })
                    CheckRasRoundTrip(Ex25(rel));
            });
            RunRoadPruebas(() =>
            {
                CheckRasRoundTrip(Pruebas25("Rasante_entrada.RAS"));
                CheckRasRoundTrip(Pruebas25("Rasante_circular_asimetrica.RAS"));
                // Rasante_entrada.RAS generado con el programa de referencia es idéntico a Solera.RAS de el editor del programa de referencia
                RunRoadData(() => Check(File.ReadAllBytes(Pruebas25("Rasante_entrada.RAS")).SequenceEqual(File.ReadAllBytes(Ex25(@"Ejemplo11\Solera.RAS"))),
                    "Rasante_entrada.RAS debe ser idéntico a Solera.RAS"));
                var c = RasFile.Read(Pruebas25("Rasante_circular_asimetrica.RAS"));
                Check(c.Vertices.Count == 4 && c.Vertices[1].Kind == "C" && c.Vertices[1].Parameter == 1000 && c.Vertices[1].Tangent == 24.999 && c.Vertices[1].Sag == 0.312, "circular generado con el programa de referencia");
                Check(c.Vertices[2].HasExit && c.Vertices[2].ExitParameter == 800 && c.Vertices[2].ExitTangent == 20, "asimétrico generado con el programa de referencia");
            });
        }
    }
}
