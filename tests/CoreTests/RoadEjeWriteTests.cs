using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Escritura del formato .EJE (spec 020: RF-9, RF-10, RF-14).</summary>
    static partial class Program
    {
        static void CheckEjeRoundTrip(string path)
        {
            string original = RoadText.ReadAllText(path);
            string text = EjeFile.ToText(EjeFile.Read(path));
            if (text != original)
            {
                int i = 0;
                while (i < text.Length && i < original.Length && text[i] == original[i]) i++;
                throw new Exception("Comprobación fallida: la ida y vuelta de " + Path.GetFileName(path) + " difiere en el byte " + i
                    + ": esperado '" + (i < original.Length ? original.Substring(i, Math.Min(30, original.Length - i)) : "") + "' y salió '"
                    + (i < text.Length ? text.Substring(i, Math.Min(30, text.Length - i)) : "") + "'");
            }
        }

        static void AssertEjeRejected(EjeDocument doc, string contains)
        {
            try { EjeFile.ToText(doc); }
            catch (ArgumentException e)
            {
                Check(e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0, "mensaje esperado con '" + contains + "': " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: debería rechazar el modelo (" + contains + ")");
        }

        static EjeDocument EjeDocOf(params double[] pks)
        {
            var d = new EjeDocument();
            foreach (double pk in pks) d.Elements.Add(new EjeElement { Pk = pk, X = 100 + pk, Y = 200, Azimuth = 50 });
            return d;
        }

        /// <summary>T5.2 (RF-9, RF-10, RF-14): escritura canónica de la cabecera y los elementos.</summary>
        static void TestRoadEjeWrite()
        {
            Check(EjeFile.ToText(EjeFile.Parse(EjeWithHeader, "a.EJE")) == EjeWithHeader, "ida y vuelta con cabecera");
            Check(EjeFile.ToText(EjeFile.Parse(EjeNoHeader, "b.EJE")) == EjeNoHeader, "ida y vuelta sin cabecera");
            string rare = "* algo raro\r\n\r\n" + EjeRec1 + "\r\nsuelta\r\n" + EjeRec2 + "\r\n";
            Check(EjeFile.ToText(EjeFile.Parse(rare, "r.EJE")) == rare, "cabecera no reconocida y línea cruda");
            Check(EjeFile.ToText(EjeFile.Parse("* ES-31IC-1   60.000 0\n\n" + EjeRec1 + "\n" + EjeRec2, "n.EJE")) == "* ES-31IC-1   60.000 0\r\n\r\n" + EjeRec1 + "\r\n" + EjeRec2 + "\r\n", "normalización");

            // Modelo construido a mano
            var d = EjeDocOf(0, 10);
            d.HasHeader = true; d.Norm = "Generica"; d.Speed = 80;
            Check(EjeFile.ToText(d) == "* Generica   80.000 0\r\n\r\n" +
                "     0.00000000         100.00000000         200.00000000     50.00000000      0.00000000      0.00000000\r\n" +
                "    10.00000000         110.00000000         200.00000000     50.00000000      0.00000000      0.00000000\r\n", "modelo nuevo con cabecera");
            var neg = EjeDocOf(0); neg.Elements[0].Radius = -0.0; neg.Elements[0].Azimuth = -0.0;
            Check(EjeFile.ToText(neg).Contains("     -0.00000000      -0.00000000") || EjeFile.ToText(neg).Contains("-0.00000000"), "cero negativo");
            Check(EjeFile.ToText(neg).EndsWith("-0.00000000\r\n"), "cero negativo en el radio");

            // Modelos incoherentes (RF-14)
            AssertEjeRejected(EjeDocOf(0, 10, 5), "decrece");
            Check(EjeFile.ToText(EjeDocOf(0, 10, 10)).Split('\n').Length == 4, "PK repetido válido");
            AssertEjeRejected(new EjeDocument(), "elementos");
            foreach (double bad in new[] { double.NaN, double.PositiveInfinity })
            {
                var a = EjeDocOf(0, 10); a.Elements[1].X = bad; AssertEjeRejected(a, "finit");
                a = EjeDocOf(0, 10); a.Elements[1].Radius = bad; AssertEjeRejected(a, "finit");
                a = EjeDocOf(0, 10); a.HasHeader = true; a.Norm = "N"; a.Speed = bad; AssertEjeRejected(a, "finit");
            }
            var sp = EjeDocOf(0, 10); sp.HasHeader = true; sp.Norm = "dos palabras"; AssertEjeRejected(sp, "norma");
            var ex = EjeDocOf(0, 10); ex.HasHeader = true; ex.Norm = "N"; ex.Extra = "1 2"; AssertEjeRejected(ex, "entero");
            var nl = EjeDocOf(0, 10); nl.HasHeader = true; nl.HeaderRaw = "* a\nb"; AssertEjeRejected(nl, "cabecera");

            string dir = Path.Combine(_out, "road_eje");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "nuevo ñ.EJE");
            if (File.Exists(f)) File.Delete(f);
            EjeFile.Write(EjeFile.Parse(EjeWithHeader, "a.EJE"), f, false);
            Check(RoadText.ReadAllText(f) == EjeWithHeader, "Write");
            try { EjeFile.Write(d, f, false); Check(false, "no debe sobrescribir"); } catch (IOException) { }
            Check(RoadText.ReadAllText(f) == EjeWithHeader, "destino intacto");

            RunRoadData(() =>
            {
                CheckEjeRoundTrip(Ex25(@"Ejemplo03\Eje1.EJE"));
                CheckEjeRoundTrip(Ex25(@"Ejemplo11\Solera.EJE"));
                CheckEjeRoundTrip(Ex25(@"Ejemplo13\resultados\Eje1.EJE")); // con alineaciones: por ahora se escribe su texto original
            });
        }
    }
}
