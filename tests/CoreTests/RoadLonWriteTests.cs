using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Escritura del formato .LON (spec 020: RF-9, RF-10, RF-11, RF-14).</summary>
    static partial class Program
    {
        static void CheckLonRoundTrip(string path)
        {
            string original = RoadText.ReadAllText(path);
            string text = LonFile.ToText(LonFile.Read(path));
            if (text != original)
            {
                int i = 0;
                while (i < text.Length && i < original.Length && text[i] == original[i]) i++;
                throw new Exception("Comprobación fallida: la ida y vuelta de " + Path.GetFileName(path) + " difiere en el byte " + i
                    + ": esperado '" + (i < original.Length ? original.Substring(i, Math.Min(30, original.Length - i)) : "") + "' y salió '"
                    + (i < text.Length ? text.Substring(i, Math.Min(30, text.Length - i)) : "") + "'");
            }
        }

        static void AssertLonRejected(LonDocument doc, string contains)
        {
            try { LonFile.ToText(doc); }
            catch (ArgumentException e)
            {
                Check(e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0, "mensaje esperado con '" + contains + "': " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: debería rechazar el modelo (" + contains + ")");
        }

        static LonDocument LonDocOf(params double[] pkAndZ)
        {
            var d = new LonDocument();
            for (int i = 0; i < pkAndZ.Length; i += 2) d.Points.Add(new LonPoint { Pk = pkAndZ[i], Elevation = pkAndZ[i + 1], Comment = "REF" });
            return d;
        }

        /// <summary>T4.2 (RF-9, RF-10, RF-11, RF-14): escritura canónica del .LON, rutas nuevas y modelos incoherentes.</summary>
        static void TestRoadLonWrite()
        {
            // Texto en formato REF 25: se reproduce exactamente
            Check(LonFile.ToText(LonFile.Parse(LonText, "s.LON")) == LonText, "ida y vuelta sintética");
            // Sin comentario, con comentario vacío, con línea cruda y con PK repetidos
            string odd = "   0.000   45.432\r\n   1.000   45.500 \r\n   1.000   45.600 A,B\r\nsuelta\r\n   2.000   45.700 REF\r\n";
            Check(LonFile.ToText(LonFile.Parse(odd, "o.LON")) == odd, "sin comentario, comentario vacío, línea cruda y PK repetidos");
            // Cero negativo
            var neg = LonDocOf(0, -0.0);
            Check(LonFile.ToText(neg) == "   0.000   -0.000 REF\r\n", "cero negativo");
            // LF y falta de salto final se normalizan
            Check(LonFile.ToText(LonFile.Parse("   0.000   45.432 REF\n   1.000   45.500 REF", "n.LON")) == "   0.000   45.432 REF\r\n   1.000   45.500 REF\r\n", "normalización");

            // Modelo construido a mano con rutas nuevas (RF-11): el eje primero, espacios como «|», eje en ANSI y superficie en UTF-8
            var d = LonDocOf(0, 45.432, 2.052, 45.487);
            d.SetSurfacePath("C:\\datos\\sup \u00f1.SUP");
            d.SetEjePath("C:\\datos\\Eje 1.EJE");
            Check(d.HeaderLines.Count == 2 && d.HeaderLines[0] == "*C:\\datos\\Eje|1.EJE" && d.HeaderLines[1] == "*C:\\datos\\sup|\u00c3\u00b1.SUP", "cabeceras nuevas: " + string.Join(" // ", d.HeaderLines));
            Check(d.EjePath == "C:\\datos\\Eje 1.EJE" && d.SurfacePath == "C:\\datos\\sup \u00f1.SUP", "las rutas se recuperan decodificadas");
            Check(LonFile.ToText(d) == "*C:\\datos\\Eje|1.EJE\r\n*C:\\datos\\sup|\u00c3\u00b1.SUP\r\n   0.000   45.432 REF\r\n   2.052   45.487 REF\r\n", "texto con rutas nuevas");
            d.SetEjePath("C:\\otra\\E.EJE");   // reemplaza, no duplica
            Check(d.HeaderLines.Count == 2 && d.EjePath == "C:\\otra\\E.EJE", "reemplazar la ruta del eje");

            // Texto bruto de cabecera intacto (RF-11) aunque no se toque
            string raw = "*C:\\x\\ruta|\u00f1.EJE\r\n*C:\\x\\ruta|\u00c3\u00b1.SUP\r\n   0.000   45.432 REF\r\n";
            Check(LonFile.ToText(LonFile.Parse(raw, "r.LON")) == raw, "cabecera con ANSI y UTF-8 reescrita sin cambios");

            // Modelos incoherentes (RF-14)
            AssertLonRejected(LonDocOf(0, 1, 5, 2, 4, 3), "decrece");
            Check(LonFile.ToText(LonDocOf(0, 1, 5, 2, 5, 3)).Split('\n').Length == 4, "PK repetidos válidos");
            AssertLonRejected(new LonDocument(), "puntos");
            foreach (double bad in new[] { double.NaN, double.PositiveInfinity })
            {
                var a = LonDocOf(0, 1, 5, 2); a.Points[1].Elevation = bad; AssertLonRejected(a, "finit");
                a = LonDocOf(0, 1, 5, 2); a.Points[0].Pk = bad; AssertLonRejected(a, "finit");
            }
            var c = LonDocOf(0, 1, 5, 2); c.Points[1].Comment = "dos\r\nlíneas"; AssertLonRejected(c, "comentario");
            var h = LonDocOf(0, 1, 5, 2); h.HeaderLines.Add("sin asterisco"); AssertLonRejected(h, "cabecera");
            var h2 = LonDocOf(0, 1, 5, 2); h2.HeaderLines.Add("*dos\nlíneas"); AssertLonRejected(h2, "cabecera");

            // Fichero: contenido exacto y política de sobrescritura
            string dir = Path.Combine(_out, "road_lon");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "nuevo \u00f1.LON");
            if (File.Exists(f)) File.Delete(f);
            LonFile.Write(LonFile.Parse(LonText, "s.LON"), f, false);
            Check(RoadText.ReadAllText(f) == LonText, "Write");
            try { LonFile.Write(d, f, false); Check(false, "no debe sobrescribir"); } catch (IOException) { }
            Check(RoadText.ReadAllText(f) == LonText, "destino intacto");

            // Ficheros reales
            RunRoadData(() =>
            {
                CheckLonRoundTrip(Ex25(@"Ejemplo08\Resultados\Solera.LON"));
                // Ejemplos de otras versiones (PK de 9 o 10 caracteres): mismos valores, columnas de REF 25
                string old = Ex25(@"Ejemplo10\Resultados\firme.LON");
                var a = LonFile.Read(old);
                var b = LonFile.Parse(LonFile.ToText(a), "firme.LON");
                Check(b.Points.Count == a.Points.Count && b.HeaderLines.SequenceEqual(a.HeaderLines)
                      && Enumerable.Range(0, a.Points.Count).All(i => a.Points[i].Pk == b.Points[i].Pk && a.Points[i].Elevation == b.Points[i].Elevation && a.Points[i].Comment == b.Points[i].Comment),
                    "firme.LON: mismos valores tras reescribir");
                Check(LonFile.ToText(a) != RoadText.ReadAllText(old), "firme.LON usa otro ancho de columna: no puede salir idéntico");
            });
            RunRoadPruebas(() =>
            {
                CheckLonRoundTrip(Pruebas25("Eje1.LON"));
                string acc = Pruebas25("ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3\\Eje1.LON");
                if (File.Exists(acc)) CheckLonRoundTrip(acc);   // «|», ANSI y UTF-8 mezclados: bytes intactos
            });
        }
    }
}
