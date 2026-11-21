using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de los mapas del terreno (spec 023): ayudantes de oráculos y paletas (RF-1, RF-2).</summary>
    static partial class Program
    {
        static string M023(string file) => Pruebas25(Path.Combine("mapas023", file));

        /// <summary>El color true color de DXF (código 420) es <c>R·65536 + G·256 + B</c>; el de las paletas, <c>R + 256·G + 65536·B</c>.</summary>
        static int DxfToColor(int c) => ((c >> 16) & 255) | (c & 0xFF00) | ((c & 255) << 16);

        /// <summary>Una entidad volcada de el programa de referencia: color (true color) y sus vértices.</summary>
        sealed class DumpFace { public int Color; public double[][] V; }

        /// <summary>Lee un volcado <c>color x,y,z x,y,z …</c> de <c>_pruebas\mapas023</c>.</summary>
        static List<DumpFace> ReadFaceDump(string path)
        {
            var l = new List<DumpFace>();
            foreach (string line in File.ReadAllLines(path))
            {
                var p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4) continue;
                var f = new DumpFace { Color = p[0].StartsWith("i") ? -1 : DxfToColor(int.Parse(p[0], CultureInfo.InvariantCulture)) };
                f.V = p.Skip(1).Select(q => q.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray()).ToArray();
                l.Add(f);
            }
            return l;
        }

        static void TestTerrainOraclesPresent()
        {
            var missing = new List<string>();
            foreach (string f in new[] { "pend_maxima_caras.txt", "pend_NS.txt", "dir_caras.txt", "alt_caras.txt", "flechas.txt" })
                if (!File.Exists(M023(f))) missing.Add(M023(f));
            foreach (string f in new[] { "1066_LID_X8.MDE", "alturas.plm", "pendientes.plm", @"Resultados\1066_LID_X8_roughness.tif", @"Resultados\Mapas_elevation.tif" })
                if (!File.Exists(Ex25(@"Ejemplo04\" + f))) missing.Add(Ex25(@"Ejemplo04\" + f));
            Check(missing.Count == 0, "faltan oráculos de la spec 023: " + string.Join("; ", missing));
            Check(ReadFaceDump(M023("alt_caras.txt")).Count == 192, "alt_caras.txt trae 192 caras (182 celdas y la leyenda)");
        }

        /// <summary>T1.1 (RF-1): clasificación con intervalos [mín, máx) y color R + 256·G + 65536·B.</summary>
        static void TestPaletteClassify()
        {
            var p = new Palette();
            p.Add(0, 2, Palette.Rgb(140, 102, 255), "< 2 %");
            p.Add(2, 5, Palette.Rgb(255, 236, 102), "2 - 5 %");
            Check(p.Classify(0) == 0 && p.Classify(1.999) == 0 && p.Classify(2) == 1 && p.Classify(4.999) == 1, "intervalos cerrados por abajo y abiertos por arriba");
            Check(p.Classify(5) == -1 && p.Classify(-0.1) == -1 && p.Classify(double.NaN) == -1, "fuera de la paleta, sin color");
            Check(Palette.Rgb(201, 119, 217) == 14251977, "14251977 es (201, 119, 217)");
            Palette.Split(14251977, out int r, out int g, out int b);
            Check(r == 201 && g == 119 && b == 217, "color descompuesto " + r + "," + g + "," + b);

            if (Skip25) return;
            string dir = Ex25("Ejemplo04");
            if (!Directory.Exists(dir)) return;
            var alt = PaletteIO.ReadPlm(Path.Combine(dir, "alturas.plm"));
            Check(alt.Count == 10 && alt.PlmHeader == 18, "alturas.plm: 10 filas y entero inicial 18");
            foreach (var i in alt.Intervals)
                Check(alt.Classify((i.Min + i.Max) / 2) == alt.Intervals.IndexOf(i), "el centro de cada intervalo cae en él");
            Check(alt.Classify(115) == 1 && alt.Classify(114.999) == 0, "el límite 115 pertenece al segundo intervalo");
            var pen = PaletteIO.ReadPlm(Path.Combine(dir, "pendientes.plm"));
            Check(pen.Count == 7 && pen.PlmHeader == 15 && pen.Classify(3) == 1 && pen.Classify(60) == 6, "pendientes.plm con líneas en blanco entre filas");
        }

        /// <summary>T1.2 (RF-1): ida y vuelta de .plm y lectura de colores*.dat y paletas.dat.</summary>
        static void TestPaletteIO()
        {
            string text = "18\r\n14251977,0.000,115.000,0 - 115\r\n15114890,115.000,229.000,115 - 229\r\n";
            var p = PaletteIO.ParsePlm(text);
            Check(p.Count == 2 && p.PlmHeader == 18 && p.Intervals[1].Label == "115 - 229", "lectura sintética");
            Check(PaletteIO.ToPlmText(p) == text, "ida y vuelta idéntica");
            var q = PaletteIO.ParsePlm("2\r\n\r\n1,0.000,1.000,a\r\n\r\n2,1.000,2.000,b\r\n");
            Check(q.Count == 2 && q.PlmHeader == 2, "líneas en blanco ignoradas");
            bool bad = false; try { PaletteIO.ParsePlm("1\r\nxx,1,2,a\r\n"); } catch (FormatException) { bad = true; }
            Check(bad, "fila no válida da FormatException");

            var d = PaletteIO.ParseColorsDat("0.000\t2.000\t171\t$ff668c\t< 2%     \r\n2.000\t5.000\t141\t$ffec66\t2 - 5%     \r\n");
            Check(d.Count == 2 && d.Intervals[0].Color == Palette.Rgb(0x8c, 0x66, 0xff) && d.Intervals[1].Label == "2 - 5%", "colores*.dat con $BBGGRR");
            var lib = PaletteIO.ParsePaletteLibrary("SPECTRE:\t152,000,198 / 105,000,217 / 033,000,214 / 000,024,212 \t\r\nGRAY:\t000,000,000 / 255,255,255\r\n");
            Check(lib.Count == 2 && lib["SPECTRE"].Count == 4 && lib["spectre"][0] == Palette.Rgb(152, 0, 198), "paletas.dat en orden R,G,B");

            RunRoadPruebas(() =>
            {
                string conf = Path.GetFullPath(Path.Combine(Pruebas25Dir, "..", "_fuentes_locales", "instalacion_es", "Config", "es", "mapas"));
                if (!Directory.Exists(conf)) return;
                foreach (string f in new[] { "coloresAlturas.dat", "coloresPendientes.dat", "coloresPendientes2.dat", "coloresDirPendientes.dat", "coloresRugosidad.dat", "coloresDesmonte.dat", "coloresTerraplen.dat" })
                    Check(PaletteIO.ReadColorsDat(Path.Combine(conf, f)).Count > 0, "lee " + f);
                var all = PaletteIO.ParsePaletteLibrary(File.ReadAllText(Path.Combine(conf, "paletas.dat")));
                Check(all.Count == 24 && all["SPECTRE"].Count == 20, "paletas.dat: 24 paletas, SPECTRE con 20 colores (" + all.Count + ")");
                var pen = PaletteIO.ReadColorsDat(Path.Combine(conf, "coloresPendientes.dat"));
                Check(pen.Count == 5 && pen.Classify(1.9) == 0 && pen.Classify(99) == 4 && pen.Classify(100) == -1, "coloresPendientes.dat: cinco intervalos y 100 queda fuera");
                var neg = PaletteIO.ReadColorsDat(Path.Combine(conf, "coloresPendientes2.dat"));
                Check(neg.Classify(-3) == 3 && neg.Classify(-20000) == -1 && neg.Classify(-9999) == 0, "coloresPendientes2.dat: negativas de −10000 a 0");
            });
        }

        /// <summary>T1.3 (RF-2): paleta automática de 10 intervalos entre mínimo y máximo (alturas observadas en el programa de referencia, §27).</summary>
        static void TestPaletteAuto()
        {
            var spectre = new[] { 152, 0, 198, 105, 0, 217, 33, 0, 214, 0, 24, 212, 0, 107, 230, 0, 181, 231, 0, 239, 222, 0, 247, 148, 0, 255, 66, 0, 255, 0, 76, 253, 1, 173, 255, 0, 255, 247, 0, 255, 214, 0, 255, 189, 8, 255, 156, 0, 247, 132, 0, 255, 82, 0, 255, 57, 0, 255, 0, 0 };
            var colors = new List<int>();
            for (int i = 0; i < spectre.Length; i += 3) colors.Add(Palette.Rgb(spectre[i], spectre[i + 1], spectre[i + 2])); // R,G,B
            Check(colors.Count == 20, "SPECTRE tiene 20 colores");
            var p = Palette.Auto(45.085, 52.663, 10, colors, false);
            Check(p.Count == 10 && Math.Abs(p.Intervals[1].Min - (45.085 + 0.7578)) < 1e-9 && p.Classify(52.663) == 9 && p.Classify(45.085) == 0, "10 intervalos iguales; el máximo cae en el último");
            // colores de las 10 clases dibujadas por el programa de referencia en prueba_puntos (alt_caras.txt, ordenadas por cota)
            int[] dxf = { 9961670, 2162902, 27622, 61406, 65346, 5045505, 16774912, 16760072, 16221184, 16711680 };
            int[] seen = dxf.Select(DxfToColor).ToArray();
            for (int k = 0; k < 10; k++) Check(p.Intervals[k].Color == seen[k], "color del intervalo " + k + ": " + p.Intervals[k].Color + " ≠ " + seen[k]);
            var inv = Palette.Auto(0, 10, 10, colors, true);
            Check(inv.Intervals[0].Color == colors[19] && inv.Intervals[9].Color == colors[0], "invertir colores");
            Check(Palette.Auto(5, 5, 3, colors, false).Count == 3, "rango nulo: se amplía");
            Check(Palette.Auto(0, 1, 1, colors, false).Classify(1.0) == 0, "un solo intervalo incluye el máximo");
        }
    }
}
