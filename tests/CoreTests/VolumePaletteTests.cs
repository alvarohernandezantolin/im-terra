using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: clases y colores del mapa (Funciones_probadas.md §19.8).</summary>
    static partial class Program
    {
        static void TestVolumePalette()
        {
            Check(VolumePalette.ClassOf(0, 3.58) == 0 && VolumePalette.ClassOf(0.7, 3.58) == 0 && VolumePalette.ClassOf(0.72, 3.58) == 1, "primeras clases");
            Check(VolumePalette.ClassOf(3.58, 3.58) == 4 && VolumePalette.ClassOf(3.5800001, 3.58) == 4, "la última clase incluye el máximo");
            Check(VolumePalette.ClassOf(1, 0) == 0, "máximo 0: clase 0");
            var r = VolumePalette.Ranges(3.5779);
            Check(r.Length == 5 && r[0] == "0.00 - 0.72" && r[1] == "0.72 - 1.43" && r[2] == "1.43 - 2.15" && r[3] == "2.15 - 2.86" && r[4] == "2.86 - 3.58", "rótulos del desmonte de el programa de referencia (máx 3.5779): " + string.Join(" | ", r));
            var f = VolumePalette.Ranges(7.2409);
            Check(f[0] == "0.00 - 1.45" && f[1] == "1.45 - 2.90" && f[2] == "2.90 - 4.35" && f[3] == "4.35 - 5.79" && f[4] == "5.79 - 7.24", "rótulos del terraplén de el programa de referencia (máx 7.2409): " + string.Join(" | ", f));
            Check(VolumePalette.DefaultCut.Length == 5 && VolumePalette.DefaultFill.Length == 5, "colores por defecto");
        }

        static void TestVolumePaletteExample()
        {
            // Ejemplo03 con el contorno de prueba: máximos 3.58 / 7.24 y recuentos por color de el programa de referencia (a ±3 celdas por los límites de clase)
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var o = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(335300.3, 4084600.4, 335400.3, 4084700.4) } };
            var cut = new int[5]; var fill = new int[5];
            var res = VolumeEngine.Compute(a, b, o, c =>
            {
                if (c.Class == VolumeClass.Cut) cut[VolumePalette.ClassOf(c.Delta, 3.5779)]++;
                else if (c.Class == VolumeClass.Fill) fill[VolumePalette.ClassOf(-c.Delta, 7.2409)]++;
            });
            VolNear(res.MaxCutDelta, 3.58, 0.005, "máximo del desmonte (el programa de referencia)"); VolNear(res.MaxFillDelta, 7.24, 0.005, "máximo del terraplén (el programa de referencia)");
            Check(Math.Abs((cut[0] + cut[1]) - 1098) <= 3 && Math.Abs(cut[2] - 349) <= 3 && Math.Abs(cut[3] - 193) <= 3 && Math.Abs(cut[4] - 83) <= 3, "desmonte por colores: " + string.Join(" ", cut));
            Check(Math.Abs(fill[0] - 3069) <= 3 && Math.Abs((fill[1] + fill[2]) - 5447) <= 3 && Math.Abs(fill[3] - 3053) <= 3 && Math.Abs(fill[4] - 2060) <= 3, "terraplén por colores: " + string.Join(" ", fill));
            // Con las máximas del resultado el reparto es el mismo
            var cut2 = new int[5];
            VolumeEngine.Compute(a, b, o, c => { if (c.Class == VolumeClass.Cut) cut2[VolumePalette.ClassOf(c.Delta, res.MaxCutDelta)]++; });
            Check(Math.Abs((cut2[0] + cut2[1]) - 1098) <= 3, "con el máximo calculado: " + string.Join(" ", cut2));
        }
    }
}
