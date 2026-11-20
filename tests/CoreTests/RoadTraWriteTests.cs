using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Escritura del formato .TRA (spec 020: RF-9, RF-10, RF-11, RF-14).</summary>
    static partial class Program
    {
        static void CheckTraRoundTrip(string path)
        {
            string original = RoadText.ReadAllText(path);
            string text = TraFile.ToText(TraFile.Read(path));
            if (text != original)
            {
                int i = 0;
                while (i < text.Length && i < original.Length && text[i] == original[i]) i++;
                throw new Exception("Comprobación fallida: la ida y vuelta de " + Path.GetFileName(path) + " difiere en el byte " + i
                    + ": esperado '" + (i < original.Length ? original.Substring(i, Math.Min(30, original.Length - i)) : "") + "' y salió '"
                    + (i < text.Length ? text.Substring(i, Math.Min(30, text.Length - i)) : "") + "'");
            }
        }

        static void AssertTraRejected(TraDocument doc, string contains)
        {
            try { TraFile.ToText(doc); }
            catch (ArgumentException e)
            {
                Check(e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0, "mensaje esperado con '" + contains + "': " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: debería rechazar el modelo (" + contains + ")");
        }

        /// <summary>Un .TRA con un perfil por PK y dos puntos cada uno (desplazamientos −1 y 1).</summary>
        static TraDocument TraDocOf(params double[] pks)
        {
            var d = new TraDocument();
            foreach (double pk in pks)
            {
                var p = new TraProfile { Pk = pk };
                p.Points.Add(new TraPoint { Offset = -1, Elevation = 10, Layer = "REF" });
                p.Points.Add(new TraPoint { Offset = 1, Elevation = 11, Layer = "REF" });
                d.Profiles.Add(p);
            }
            return d;
        }

        /// <summary>T4.4 (RF-9, RF-10, RF-11, RF-14): escritura canónica del .TRA e ida y vuelta.</summary>
        static void TestRoadTraWrite()
        {
            Check(TraFile.ToText(TraFile.Parse(TraText, "s.TRA")) == TraText, "ida y vuelta sintética (incluye -0.000)");
            string odd = "   0.000   -1.000   10.000 Capa uno\r\n   0.000    1.000   11.000\r\n*  5.000   -1.000   10.000 REF\r\n   5.000    1.000   11.000 REF\r\nsuelta\r\n";
            Check(TraFile.ToText(TraFile.Parse(odd, "o.TRA")) == odd, "capa con espacios, sin capa y líneas crudas");
            Check(TraFile.ToText(TraFile.Parse("   0.000   -1.000   10.000 REF\n   0.000    1.000   11.000 REF", "n.TRA")) == "   0.000   -1.000   10.000 REF\r\n   0.000    1.000   11.000 REF\r\n", "normalización");

            // Modelo construido a mano: eje con espacios y acentos (una sola línea de cabecera, como hizo el programa de referencia en la prueba)
            var d = TraDocOf(0, 5);
            d.SetEjePath("C:\\datos\\Eje \u00f1.EJE");
            Check(d.HeaderLines.Count == 1 && d.HeaderLines[0] == "*C:\\datos\\Eje|\u00f1.EJE", "cabecera nueva: " + string.Join(" // ", d.HeaderLines));
            Check(TraFile.ToText(d) == "*C:\\datos\\Eje|\u00f1.EJE\r\n   0.000   -1.000   10.000 REF\r\n   0.000    1.000   11.000 REF\r\n   5.000   -1.000   10.000 REF\r\n   5.000    1.000   11.000 REF\r\n", "texto de un modelo nuevo");

            // Modelos incoherentes (RF-14)
            AssertTraRejected(TraDocOf(5, 0), "PK");                                    // PK decrecientes entre perfiles
            var dec = TraDocOf(0); dec.Profiles[0].Points[1].Offset = -5; AssertTraRejected(dec, "decrece");   // desplazamientos que decrecen
            var eq = TraDocOf(0); eq.Profiles[0].Points[1].Offset = -1;
            Check(TraFile.ToText(eq).Split('\n').Length == 3, "desplazamientos iguales: válidos");
            AssertTraRejected(new TraDocument(), "perfiles");
            var empty = TraDocOf(0); empty.Profiles.Add(new TraProfile { Pk = 5 }); AssertTraRejected(empty, "sin puntos");
            foreach (double bad in new[] { double.NaN, double.PositiveInfinity })
            {
                var a = TraDocOf(0); a.Profiles[0].Pk = bad; AssertTraRejected(a, "finit");
                a = TraDocOf(0); a.Profiles[0].Points[0].Offset = bad; AssertTraRejected(a, "finit");
                a = TraDocOf(0); a.Profiles[0].Points[1].Elevation = bad; AssertTraRejected(a, "finit");
            }
            var lay = TraDocOf(0); lay.Profiles[0].Points[0].Layer = "a\nb"; AssertTraRejected(lay, "capa");
            var hd = TraDocOf(0); hd.HeaderLines.Add("sin asterisco"); AssertTraRejected(hd, "cabecera");

            string dir = Path.Combine(_out, "road_tra");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "nuevo \u00f1.TRA");
            if (File.Exists(f)) File.Delete(f);
            TraFile.Write(TraFile.Parse(TraText, "s.TRA"), f, false);
            Check(RoadText.ReadAllText(f) == TraText, "Write");
            try { TraFile.Write(d, f, false); Check(false, "no debe sobrescribir"); } catch (IOException) { }
            Check(RoadText.ReadAllText(f) == TraText, "destino intacto");

            RunRoadData(() => CheckTraRoundTrip(Ex25(@"Ejemplo08\Resultados\Solera.TRA")));
            RunRoadPruebas(() =>
            {
                CheckTraRoundTrip(Pruebas25("prueba_puntos.TRA"));
                string acc = Pruebas25("ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3\\Eje1.TRA");
                if (File.Exists(acc)) CheckTraRoundTrip(acc);
            });
        }
    }
}
