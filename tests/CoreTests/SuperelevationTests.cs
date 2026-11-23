using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Peraltes y sobreanchos (spec 028): ficheros, tablas y generación frente a los oráculos de el programa de referencia (Funciones_probadas §35).</summary>
    static partial class Program
    {
        static string Per028(string rel) { return Pruebas25(@"per028\" + rel); }
        static string GenericaDat() { return Path.Combine(Path.GetDirectoryName(Pruebas25Dir), @"_fuentes_locales\instalacion_es\Config\es\peraltes\Generica.dat"); }
        static bool Per028Available() { return !Skip25 && Pruebas25Dir != null && File.Exists(Per028("Estres1.PER")) && File.Exists(GenericaDat()) && File.Exists(Ex25(@"Ejemplo11\Solera.EJE")); }

        /// <summary>RF-1: leer y reescribir los .PER y .SOB de los ejemplos y de los oráculos da el mismo fichero byte a byte.</summary>
        static void TestPerSobRoundTrip()
        {
            if (Skip25 || !Directory.Exists(Examples25Dir)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var files = new List<string>();
            foreach (string f in Directory.GetFiles(Examples25Dir, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToUpperInvariant();
                if (ext == ".PER" || ext == ".SOB") files.Add(f);
            }
            if (Pruebas25Dir != null && Directory.Exists(Per028("")))
                foreach (string f in Directory.GetFiles(Per028(""), "*.PER")) files.Add(f);
            Check(files.Count >= 8, "ficheros .PER y .SOB encontrados: " + files.Count);
            foreach (string f in files)
            {
                string text = RoadText.ReadAllText(f);
                string back = Path.GetExtension(f).ToUpperInvariant() == ".PER" ? PerFile.ToText(PerFile.Parse(text, f)) : SobFile.ToText(SobFile.Parse(text, f));
                Check(back == text, Path.GetFileName(f) + ": lectura y escritura idénticas");
            }
        }

        static void CheckGeneratedPer(string ejeFile, string perFile, string name)
        {
            var axis = AxisEje.Read(ejeFile);
            var warns = new List<string>();
            var doc = PeralGenerator.Generate(axis, PeralTable.Read(GenericaDat()), 80, null, warns);
            string mine = PerFile.ToText(doc), expected = RoadText.ReadAllText(perFile);
            if (mine != expected)
            {
                var a = mine.Split('\n'); var b = expected.Split('\n');
                int k = 0; while (k < a.Length && k < b.Length && a[k] == b[k]) k++;
                Check(false, name + ": distinto desde la fila " + (k + 1) + " (propia «" + (k < a.Length ? a[k].TrimEnd('\r') : "—") + "», el programa de referencia «" + (k < b.Length ? b[k].TrimEnd('\r') : "—") + "»)");
            }
            else Check(true, name + ": " + doc.Rows.Count + " filas idénticas");
        }

        /// <summary>RF-5: el peralte generado es idéntico al de el programa de referencia en Solera y en los seis ejes sintéticos (798 filas).</summary>
        static void TestPeralGenerateOracles()
        {
            if (!Per028Available()) { Console.WriteLine("       (omitida: faltan los ejemplos o los oráculos de la 028)"); return; }
            CheckGeneratedPer(Ex25(@"Ejemplo11\Solera.EJE"), Ex25(@"Ejemplo11\solera.PER"), "Solera");
            for (int i = 1; i <= 6; i++)
                if (File.Exists(Per028("Estres" + i + ".PER"))) CheckGeneratedPer(Per028("Estres" + i + ".EJE"), Per028("Estres" + i + ".PER"), "Estres" + i);
        }

        /// <summary>RF-7 y RF-8: el sobreancho generado es idéntico a Solera.SOB (Turismo) y al de Camión articulado.</summary>
        static void TestSobGenerateOracles()
        {
            if (!Per028Available() || !File.Exists(Per028("ES-Turismo.tsb"))) { Console.WriteLine("       (omitida: faltan los ejemplos o los oráculos de la 028)"); return; }
            var axis = AxisEje.Read(Ex25(@"Ejemplo11\Solera.EJE"));
            var tur = SobGenerator.Generate(axis, SobTable.Read(Per028("ES-Turismo.tsb")), 80, null);
            Check(SobFile.ToText(tur) == RoadText.ReadAllText(Ex25(@"Ejemplo11\Solera.SOB")), "Solera.SOB (Turismo, 80 km/h): " + tur.Rows.Count + " filas idénticas");
            string cam = Pruebas25(@"Solera_gen_camion_articulado.SOB");
            if (File.Exists(cam))
            {
                var d = SobGenerator.Generate(axis, SobTable.Read(Per028("ES-Camión articulado.tsb")), 80, null);
                Check(SobFile.ToText(d) == RoadText.ReadAllText(cam), "Camión articulado (80 km/h): " + d.Rows.Count + " filas idénticas");
            }
        }
    }
}
