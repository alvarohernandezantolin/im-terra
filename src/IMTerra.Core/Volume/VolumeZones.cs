using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Zona de la cubicación: región conexa (por lados) de celdas con volumen. Con la opción de separar, del mismo tipo.
    /// Los volúmenes llevan los factores, como los totales.
    /// </summary>
    public sealed class VolumeZone
    {
        /// <summary>Identificador: prefijo y número (Vol1, Vol2...), por área decreciente.</summary>
        public string Id;
        public int Number;
        /// <summary>Cut o Fill si la zona es de un solo tipo; None si es mixta.</summary>
        public VolumeClass Kind;
        public long Cells;
        public double Area;
        public double Cut, Fill;
        public double Net => Cut - Fill;
        /// <summary>Contorno: anillo exterior y huecos (anillos), en coordenadas del dibujo.</summary>
        public List<List<XYZ>> Outline = new List<List<XYZ>>();
    }

    /// <summary>Celda con volumen recogida para las zonas (interno).</summary>
    internal struct ZoneCell
    {
        public long I, J;
        public double X, Y, Volume, Area;
        public VolumeClass Cls;
    }

    internal static class ZoneBuilder
    {
        static long Key(long i, long j) => (i + 0x40000000L) * 0x100000000L + (j + 0x40000000L);

        /// <summary>Construye las zonas a partir de las celdas con volumen y las deja en <paramref name="res"/>.</summary>
        public static void Build(List<ZoneCell> cells, double dx, double dy, VolumeOptions o, VolumeResult res)
        {
            int n = cells.Count;
            var index = new Dictionary<long, int>(n);
            for (int k = 0; k < n; k++) index[Key(cells[k].I, cells[k].J)] = k;
            var comp = new int[n];
            var zones = new List<VolumeZone>();
            var members = new List<List<int>>();
            var stack = new Stack<int>();
            for (int s = 0; s < n; s++)
            {
                if (comp[s] != 0) continue;
                int id = zones.Count + 1; comp[s] = id;
                var z = new VolumeZone(); var mem = new List<int>();
                stack.Push(s);
                while (stack.Count > 0)
                {
                    int p = stack.Pop(); mem.Add(p);
                    var c = cells[p];
                    for (int d = 0; d < 4; d++)
                    {
                        long ni = c.I + (d == 0 ? 1 : d == 1 ? -1 : 0), nj = c.J + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        int q;
                        if (!index.TryGetValue(Key(ni, nj), out q) || comp[q] != 0) continue;
                        if (o.ZoneSeparate && cells[q].Cls != c.Cls) continue;
                        comp[q] = id; stack.Push(q);
                    }
                }
                foreach (int p in mem)
                {
                    var c = cells[p];
                    z.Cells++; z.Area += c.Area;
                    if (c.Cls == VolumeClass.Cut) z.Cut += c.Volume; else z.Fill += c.Volume;
                }
                z.Cut *= o.CutFactor; z.Fill *= o.FillFactor;
                z.Kind = z.Cut > 0 && z.Fill == 0 ? VolumeClass.Cut : z.Fill > 0 && z.Cut == 0 ? VolumeClass.Fill : VolumeClass.None;
                if (o.ZoneSeparate) z.Kind = cells[mem[0]].Cls;
                zones.Add(z); members.Add(mem);
            }
            // Por área decreciente (estable: a igualdad, el orden de aparición), con el umbral de zonas pequeñas
            var order = Enumerable.Range(0, zones.Count).OrderByDescending(k => zones[k].Area).ToList();
            int number = 0;
            foreach (int k in order)
            {
                if (o.UseZoneMinArea && zones[k].Area < o.ZoneMinArea) { res.ZonesIgnored++; continue; }
                var z = zones[k];
                z.Number = ++number; z.Id = o.ZonePrefix + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                res.Zones.Add(z);
            }
        }
    }
}
