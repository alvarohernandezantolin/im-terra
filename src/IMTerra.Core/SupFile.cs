using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Lector de superficies binarias de el programa de referencia (.SUP).
    ///
    /// Estructura deducida de los ficheros de ejemplo de REF 7.5:
    ///   - Cabecera de longitud variable (entero en offset 0, normalmente 208) con firma "SUP".
    ///     En 0xAC: número de capas de líneas de rotura asociadas.
    ///   - Tabla de capas: [int len][char[len]][byte 0][int color]
    ///   - int nVértices + nVértices * (double X, Y, Z)
    ///   - int (1) + int nAristas + nAristas * 46 bytes (estructura "winged-edge"):
    ///       int vA, vB, e1, e2 (aristas del triángulo a un lado), e3, e4 (al otro lado), 22 bytes (flags, capa, handle)
    ///   - Tabla final por vértice (no necesaria).
    /// Los triángulos se reconstruyen a partir de la topología de aristas.
    /// </summary>
    public static class SupFile
    {
        const int EdgeRecordSize = 46;

        public static Tin Read(string path)
        {
            var d = File.ReadAllBytes(path);
            if (d.Length < 0xD0 || Encoding.ASCII.GetString(d, 4, 3) != "SUP")
                throw new InvalidDataException("No es un fichero de superficie de REF (.SUP).");

            int hl = BitConverter.ToInt32(d, 0);
            int nLayers = BitConverter.ToInt32(d, 0xAC);
            int o = hl;
            for (int i = 0; i < nLayers; i++)
            {
                int len = BitConverter.ToInt32(d, o);
                if (len < 0 || len > 1024) throw new InvalidDataException("Tabla de capas de la superficie no válida.");
                o += 4 + len + 1 + 4;
            }

            int nv = BitConverter.ToInt32(d, o); o += 4;
            if (nv < 3 || o + (long)nv * 24 > d.Length) throw new InvalidDataException("Número de vértices no válido.");
            var x = new double[nv];
            var y = new double[nv];
            var z = new double[nv];
            for (int i = 0; i < nv; i++)
            {
                x[i] = BitConverter.ToDouble(d, o);
                y[i] = BitConverter.ToDouble(d, o + 8);
                z[i] = BitConverter.ToDouble(d, o + 16);
                o += 24;
            }

            o += 4; // valor 1
            int ne = BitConverter.ToInt32(d, o); o += 4;
            if (ne < 0 || o + (long)ne * EdgeRecordSize > d.Length) throw new InvalidDataException("Número de aristas no válido.");
            var ev = new int[ne * 6];
            for (int i = 0; i < ne; i++)
            {
                int p = o + i * EdgeRecordSize;
                for (int k = 0; k < 6; k++) ev[i * 6 + k] = BitConverter.ToInt32(d, p + 4 * k);
            }

            // Reconstrucción de triángulos: arista (a,b) + vértice opuesto tomado de la arista vecina
            var seen = new HashSet<TriKey>();
            var tris = new List<int>(ne * 2);
            for (int i = 0; i < ne; i++)
            {
                int va = ev[i * 6], vb = ev[i * 6 + 1];
                if (va < 0 || vb < 0 || va >= nv || vb >= nv) continue;
                for (int side = 0; side < 2; side++)
                {
                    int e1 = ev[i * 6 + 2 + side * 2];
                    if (e1 < 0 || e1 >= ne) continue;
                    int c1 = ev[e1 * 6], c2 = ev[e1 * 6 + 1];
                    int vc = (c1 != va && c1 != vb) ? c1 : ((c2 != va && c2 != vb) ? c2 : -1);
                    if (vc < 0 || vc >= nv) continue;
                    if (seen.Add(new TriKey(va, vb, vc))) { tris.Add(va); tris.Add(vb); tris.Add(vc); }
                }
            }
            return new Tin(x, y, z, tris.ToArray())
            {
                Name = Path.GetFileNameWithoutExtension(path),
                SourcePath = path
            };
        }

        struct TriKey : IEquatable<TriKey>
        {
            readonly int _a, _b, _c;
            public TriKey(int a, int b, int c)
            {
                // ordenar
                if (a > b) { int t = a; a = b; b = t; }
                if (b > c) { int t = b; b = c; c = t; }
                if (a > b) { int t = a; a = b; b = t; }
                _a = a; _b = b; _c = c;
            }
            public bool Equals(TriKey o) => _a == o._a && _b == o._b && _c == o._c;
            public override bool Equals(object o) => o is TriKey k && Equals(k);
            public override int GetHashCode() => unchecked(_a * 73856093 ^ _b * 19349663 ^ _c * 83492791);
        }
    }
}
