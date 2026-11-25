using System;
using System.Collections.Generic;
using System.Globalization;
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
        /// <summary>Contorno: anillos exteriores (antihorarios) y huecos (horarios), en coordenadas del dibujo.</summary>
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
        // Clave de un punto de la retícula (celdas o vértices): 26 bits por coordenada con desplazamiento
        const long Off = 1L << 25, Mask = (1L << 26) - 1;
        static long Key(long i, long j) => ((i + Off) << 26) | (j + Off);
        static long Vi(long k) => (k >> 26) - Off;
        static long Vj(long k) => (k & Mask) - Off;

        static readonly int[] Dx = { 1, 0, -1, 0 }, Dy = { 0, 1, 0, -1 };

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
                        int q;
                        if (!index.TryGetValue(Key(c.I + Dx[d], c.J + Dy[d]), out q) || comp[q] != 0) continue;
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
                z.Kind = o.ZoneSeparate ? cells[mem[0]].Cls
                    : (z.Cut > 0 && z.Fill == 0 ? VolumeClass.Cut : z.Fill > 0 && z.Cut == 0 ? VolumeClass.Fill : VolumeClass.None);
                zones.Add(z); members.Add(mem);
            }
            double refX = n > 0 ? cells[0].X : 0, refY = n > 0 ? cells[0].Y : 0;
            // Por área decreciente (estable: a igualdad, el orden de aparición), con el umbral de zonas pequeñas
            var order = Enumerable.Range(0, zones.Count).OrderByDescending(k => zones[k].Area).ToList();
            int number = 0;
            foreach (int k in order)
            {
                if (o.UseZoneMinArea && zones[k].Area < o.ZoneMinArea) { res.ZonesIgnored++; continue; }
                var z = zones[k];
                z.Number = ++number; z.Id = o.ZonePrefix + number.ToString(CultureInfo.InvariantCulture);
                z.Outline = Trace(members[k], cells, refX, refY, dx, dy);
                res.Zones.Add(z);
            }
        }

        /// <summary>
        /// Contorno de un conjunto de celdas: las aristas de cada celda en sentido antihorario; las compartidas se anulan
        /// y las que quedan se encadenan en anillos (exteriores antihorarios, huecos horarios) sin vértices colineales.
        /// Un vértice por el que pasan dos anillos se resuelve girando a la derecha, de modo que cada anillo sea simple.
        /// </summary>
        static List<List<XYZ>> Trace(List<int> members, List<ZoneCell> cells, double refX, double refY, double dx, double dy)
        {
            // Arista dirigida = (vértice de origen, dirección 0..3: +x, +y, -x, -y)
            var edges = new HashSet<long>();
            foreach (int m in members)
            {
                long ci = cells[m].I, cj = cells[m].J;
                edges.Add(Key(ci, cj) * 4 + 0);          // (I, J) -> (I+1, J)
                edges.Add(Key(ci + 1, cj) * 4 + 1);      // (I+1, J) -> (I+1, J+1)
                edges.Add(Key(ci + 1, cj + 1) * 4 + 2);  // (I+1, J+1) -> (I, J+1)
                edges.Add(Key(ci, cj + 1) * 4 + 3);      // (I, J+1) -> (I, J)
            }
            var remaining = new HashSet<long>();
            foreach (long e in edges)
            {
                long v = e >> 2; int d = (int)(e & 3);
                long w = Key(Vi(v) + Dx[d], Vj(v) + Dy[d]);
                if (edges.Contains(w * 4 + ((d + 2) & 3))) continue; // arista compartida con la celda vecina
                remaining.Add(e);
            }
            var rings = new List<List<XYZ>>();
            var used = new HashSet<long>();
            foreach (long first in remaining.OrderBy(e => e))
            {
                if (used.Contains(first)) continue;
                var verts = new List<long>(); var dirs = new List<int>();
                long e = first;
                int guard = remaining.Count + 2;
                while (guard-- > 0)
                {
                    long v = e >> 2; int d = (int)(e & 3);
                    used.Add(e); verts.Add(v); dirs.Add(d);
                    long w = Key(Vi(v) + Dx[d], Vj(v) + Dy[d]);
                    long next = -1;
                    foreach (int turn in new[] { 3, 0, 1 }) // derecha, recto, izquierda
                    {
                        long cand = w * 4 + ((d + turn) & 3);
                        if (remaining.Contains(cand) && (!used.Contains(cand) || cand == first)) { next = cand; break; }
                    }
                    if (next < 0 || next == first) break;
                    e = next;
                }
                // Solo los vértices donde cambia la dirección
                var ring = new List<XYZ>();
                for (int k = 0; k < verts.Count; k++)
                {
                    int prev = dirs[(k + verts.Count - 1) % verts.Count];
                    if (dirs[k] == prev) continue;
                    ring.Add(new XYZ(refX + (Vi(verts[k]) - 0.5) * dx, refY + (Vj(verts[k]) - 0.5) * dy, 0));
                }
                if (ring.Count >= 3) rings.Add(ring);
            }
            return rings;
        }
    }
}
