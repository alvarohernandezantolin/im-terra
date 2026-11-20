using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: contorno de cada zona (RF-14).</summary>
    static partial class Program
    {
        static double VolRingArea(List<XYZ> ring)
        {
            double s = 0;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++) s += ring[j].X * ring[i].Y - ring[i].X * ring[j].Y;
            return s / 2;
        }

        static void TestVolumeZoneOutline()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);

            // Un bloque de 3 x 3 celdas: un anillo de 4 vértices, antihorario, con el área de la zona y en su sitio
            var b = VolZoneB((x, y) => x <= 2.6 && y >= 8.4 ? 1 : (x >= 8.4 && y <= 2.6 ? -1 : 0));
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true });
            var z = r.Zones[0];
            Check(z.Outline.Count == 1 && z.Outline[0].Count == 4, "un anillo de 4 vértices: " + z.Outline.Count + " anillos, " + (z.Outline.Count > 0 ? z.Outline[0].Count : 0) + " vértices");
            VolNear(VolRingArea(z.Outline[0]), 9, 1e-9, "área con signo positivo (antihorario)");
            var xs = z.Outline[0].Select(p => p.X); var ys = z.Outline[0].Select(p => p.Y);
            VolNear(xs.Min(), 0.5, 1e-9, "X mínima"); VolNear(xs.Max(), 3.5, 1e-9, "X máxima"); VolNear(ys.Min(), 7.5, 1e-9, "Y mínima"); VolNear(ys.Max(), 10.5, 1e-9, "Y máxima");
            var z2 = r.Zones[1];
            VolNear(VolRingArea(z2.Outline[0]), 9, 1e-9, "la segunda zona también");
            VolNear(z2.Outline[0].Select(p => p.X).Min(), 7.5, 1e-9, "segunda zona: X mínima"); VolNear(z2.Outline[0].Select(p => p.Y).Max(), 3.5, 1e-9, "segunda zona: Y máxima");

            // Forma en L: 6 vértices y el área de la zona
            var bl = VolZoneB((x, y) => (Math.Abs(x - 0.5) < 0.1 && y >= 8.4) || (x <= 2.6 && Math.Abs(y - 8.5) < 0.1) ? 1 : 0);
            var rl = VolumeEngine.Compute(a, bl, new VolumeOptions { IdentifyZones = true });
            var zl = rl.Zones[0];
            VolNear(VolRingArea(zl.Outline[0]), zl.Area, 1e-9, "L: el anillo encierra el área de la zona");
            Check(zl.Outline.Count == 1, "L: un anillo " + zl.Outline.Count);

            // Zona con hueco: celdas excluidas por el filtro de cotas (un pico de la primera superficie en el centro)
            var spike = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => (Math.Abs(x - 5.5) < 0.1 && Math.Abs(y - 5.5) < 0.1) ? 100 : 10);
            var flat = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var rh = VolumeEngine.Compute(spike, flat, new VolumeOptions { IdentifyZones = true, UseZFilter = true, ZMin = 0, ZMax = 50 });
            var zh = rh.Zones[0];
            Check(zh.Cells == 96 && zh.Outline.Count == 2, "hueco de 2 x 2 celdas: " + zh.Cells + " celdas y " + zh.Outline.Count + " anillos");
            var areas = zh.Outline.Select(VolRingArea).OrderBy(v => v).ToArray();
            VolNear(areas[0], -4, 1e-9, "el hueco es un anillo horario de área −4"); VolNear(areas[1], 100, 1e-9, "el exterior es antihorario de área 100");
            VolNear(areas[0] + areas[1], zh.Area, 1e-9, "exterior + hueco = área de la zona");

            // Dos zonas: cada una con su contorno
            var o2 = new VolumeOptions { IdentifyZones = true, ZoneSeparate = true };
            var rs = VolumeEngine.Compute(a, VolZoneB((x, y) => x <= 4.6 && y >= 6.4 ? 1 : (x >= 6.4 && y >= 6.4 ? -1 : 0)), o2);
            foreach (var zz in rs.Zones) VolNear(zz.Outline.Sum(VolRingArea), zz.Area, 1e-9, "contorno de " + zz.Id + " = su área");

            // Sin zonas no hay contornos; las celdas con solo un vértice en común se separan en el mismo anillo sin cruzarse
            var rn = VolumeEngine.Compute(a, b, new VolumeOptions());
            Check(rn.Zones.Count == 0, "sin zonas");
        }

        static void TestVolumeZoneOutlineExample()
        {
            // Ejemplo03: el contorno de cada zona encierra su área exacta (el programa de referencia dibuja polilíneas de 510 y 390 vértices en sus zonas)
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true });
            foreach (var z in r.Zones)
            {
                Console.WriteLine("       {0}: {1} anillos, {2} vértices, área {3:F2}", z.Id, z.Outline.Count, z.Outline.Sum(x => x.Count), z.Area);
                VolNear(z.Outline.Sum(VolRingArea), z.Area, 1e-6, z.Id + ": área encerrada por el contorno");
                Check(z.Outline.Count >= 1 && z.Outline.All(x => x.Count >= 4), z.Id + ": anillos con al menos 4 vértices");
            }
            // El anillo exterior de cada zona tiene los mismos vértices que la polilínea que dibuja el programa de referencia (510 y 390); los huecos
            // (islas de celdas sin volumen de 0,25 a 0,5 m²) no los dibuja el programa de referencia
            int[] expected = { 510, 390 };
            for (int k = 0; k < 2; k++)
            {
                var outer = r.Zones[k].Outline.Where(x => VolRingArea(x) > 0).OrderByDescending(x => VolRingArea(x)).First();
                Check(outer.Count == expected[k], r.Zones[k].Id + ": el anillo exterior tiene " + outer.Count + " vértices y el programa de referencia dibuja " + expected[k]);
            }
            Check(r.Zones[1].Outline.Count == 1, "Vol2 no tiene huecos");
        }
    }
}
