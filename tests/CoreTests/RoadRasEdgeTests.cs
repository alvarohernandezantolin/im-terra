using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Casos límite de escritura del .RAS (spec 020: RF-14, RF-15, RF-16).</summary>
    static partial class Program
    {
        /// <summary>Exige que escribir el modelo lance ArgumentException con un texto que contenga <paramref name="contains"/>.</summary>
        static void AssertRasRejected(RasDocument doc, string contains)
        {
            try { RasFile.ToText(doc); }
            catch (ArgumentException e)
            {
                Check(e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0, "mensaje esperado con '" + contains + "': " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: debería rechazar el modelo (" + contains + ")");
        }

        static RasDocument RasDocOf(params double[] pkAndZ)
        {
            var d = new RasDocument();
            for (int i = 0; i < pkAndZ.Length; i += 2) d.Vertices.Add(new RasVertex { Pk = pkAndZ[i], Elevation = pkAndZ[i + 1], Kind = "P" });
            return d;
        }

        /// <summary>T3.3 (RF-14, RF-15, RF-16): modelos incoherentes no se escriben; la geometría no se valida.</summary>
        static void TestRoadRasEdge()
        {
            // PK decreciente: no se escribe y se indica el vértice
            AssertRasRejected(RasDocOf(0, 10, 50, 11, 40, 12), "decrece");
            // PK repetido: válido (el programa de referencia lo admite en otros ficheros y no es decreciente)
            Check(RasFile.ToText(RasDocOf(0, 10, 50, 11, 50, 12)).Split('\n').Length == 4, "PK repetido");

            // Valores no finitos en cualquier campo
            foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                var d = RasDocOf(0, 10, 50, 11);
                d.Vertices[1].Elevation = bad; AssertRasRejected(d, "finit");
                d = RasDocOf(0, 10, 50, 11); d.Vertices[0].Pk = bad; AssertRasRejected(d, "finit");
                d = RasDocOf(0, 10, 50, 11); d.Vertices[1].Parameter = bad; AssertRasRejected(d, "finit");
                d = RasDocOf(0, 10, 50, 11); d.Vertices[1].Tangent = bad; AssertRasRejected(d, "finit");
                d = RasDocOf(0, 10, 50, 11); d.Vertices[1].Sag = bad; AssertRasRejected(d, "finit");
                d = RasDocOf(0, 10, 50, 11); d.Vertices[1].HasExit = true; d.Vertices[1].ExitTangent = bad; AssertRasRejected(d, "finit");
            }

            // Sin vértices
            AssertRasRejected(new RasDocument(), "vértices");

            // La letra de tipo no puede contener espacios ni ser vacía en una rama asimétrica (no se podría releer)
            var k = RasDocOf(0, 10, 50, 11); k.Vertices[1].Kind = "P X"; AssertRasRejected(k, "letra");

            // La variante de dos columnas no puede guardar un acuerdo
            var two = RasDocOf(0, 10, 50, 11); two.Layout = RasLayout.TwoColumns; two.Vertices[1].Parameter = 500;
            AssertRasRejected(two, "dos columnas");
            var two2 = RasDocOf(0, 10, 50, 11); two2.Layout = RasLayout.TwoColumns; two2.Vertices[1].HasExit = true;
            AssertRasRejected(two2, "dos columnas");

            // RF-16: la geometría no se valida. Acuerdos que se solapan y flecha que no cuadra con Kv y tangente se escriben tal cual
            string overlap =
                "     0.000000  100.000000     0.000    0.000    0.000 P\r\n" +
                "    10.000000  101.000000   650.000   30.000    9.999 P\r\n" +
                "    20.000000  100.000000   650.000   30.000    9.999 P\r\n" +
                "    30.000000  100.500000     0.000    0.000    0.000 P\r\n";
            var od = RasFile.Parse(overlap, "overlap.RAS");
            Check(od.Issues.Count == 0 && RasFile.ToText(od) == overlap, "no se valida la geometría (solape y flecha incoherentes)");
            // Un PK que decrece al LEER no es un error (la lectura no valida geometría ni orden); sí se rechaza al escribir
            var back = RasFile.Parse("    10.000000  101.000000     0.000    0.000    0.000 P\r\n     5.000000  100.000000     0.000    0.000    0.000 P\r\n", "back.RAS");
            Check(back.Vertices.Count == 2 && back.Issues.Count == 0, "lectura de PK decreciente");
            AssertRasRejected(back, "decrece");

            // Destino existente (RF-15) con el modelo válido: no se toca
            string dir = Path.Combine(_out, "road_ras_edge");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "x.RAS");
            if (File.Exists(f)) File.Delete(f);
            File.WriteAllText(f, "original");
            try { RasFile.Write(RasDocOf(0, 10, 50, 11), f, false); Check(false, "no debe sobrescribir"); } catch (IOException) { }
            Check(File.ReadAllText(f) == "original", "el destino existente no cambia");
            // Un modelo incoherente tampoco crea ni toca ficheros
            string g = Path.Combine(dir, "nuevo.RAS");
            if (File.Exists(g)) File.Delete(g);
            try { RasFile.Write(RasDocOf(0, 10, 50, 11, 40, 12), g, true); Check(false, "modelo incoherente"); } catch (ArgumentException) { }
            Check(!File.Exists(g), "no debe crearse el fichero");
        }
    }
}
