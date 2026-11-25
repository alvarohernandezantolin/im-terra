using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Superficie leída de un .SUP con su topología: la malla (con capas e indicadores de arista de rotura) y los datos de la cabecera.</summary>
    public class SupMesh
    {
        public TriMesh Mesh;
        /// <summary>Nombre de la superficie guardado en la cabecera (por ejemplo «SUP-PRUEBA_PUNTOS»).</summary>
        public string Name;
        /// <summary>Nombre de la capa de contorno de la cabecera (puede estar vacío).</summary>
        public string ContourLayerName;
        /// <summary>Nombre de la capa de islas de la cabecera (puede estar vacío).</summary>
        public string IslandLayerName;
        /// <summary>Verdadero si el fichero sigue la variante de el programa de referencia (nº de triángulos coherente con las aristas): sus indicadores de arista son fiables.</summary>
        public bool Is25Variant;
    }

    /// <summary>
    /// Lector de superficies binarias de el programa de referencia (.SUP). Descripción del formato: <c>docs/formato-sup.md</c>.
    ///
    ///   - Cabecera de longitud variable (entero en offset 0, normalmente 208) con firma "SUP".
    ///     En 0xAC: número de capas de líneas de rotura asociadas.
    ///   - Tabla de capas: [int len][char[len]][byte 0][int color]
    ///   - int nVértices + nVértices * (double X, Y, Z)
    ///   - int (1) + int nAristas + nAristas * 46 bytes (estructura "winged-edge"):
    ///       int vA, vB, e1, e2 (aristas del triángulo a un lado), e3, e4 (al otro lado), 22 bytes (indicador, capa, handle)
    ///   - Tabla final por vértice (grado, una arista incidente, −1).
    /// Los triángulos se reconstruyen a partir de la topología de aristas.
    /// </summary>
    public static class SupFile
    {
        const int EdgeRecordSize = 46;

        /// <summary>Contenido del fichero ya descodificado (sin interpretar triángulos).</summary>
        sealed class Raw
        {
            public double[] X, Y, Z;
            public int[] Ev;          // 6 enteros por arista
            public int[] Mark;        // primer entero de la marca de cada arista
            public int NV, NE;
            public int HeaderNT;      // entero 188 de la cabecera
            public string Name, ContourLayer, IslandLayer;
            public List<BreakLayer> Layers = new List<BreakLayer>();
        }

        public static Tin Read(string path)
        {
            var raw = Parse(path);
            var tris = Triangles(raw);
            return new Tin(raw.X, raw.Y, raw.Z, tris.ToArray())
            {
                Name = Path.GetFileNameWithoutExtension(path),
                SourcePath = path
            };
        }

        /// <summary>
        /// Lee la superficie conservando su topología como <see cref="TriMesh"/>: capas de rotura y, en los ficheros de el programa de referencia, las
        /// aristas de rotura marcadas. Lanza <see cref="SurfaceException"/> con el motivo si el fichero no es un .SUP válido, está
        /// truncado, es de una variante no soportada o tiene triángulos solapados o invertidos (no se puede cargar como malla plana).
        /// </summary>
        public static SupMesh ReadMesh(string path)
        {
            Raw raw;
            try { raw = Parse(path); }
            catch (InvalidDataException ex) { throw new SurfaceException(ex.Message); }
            catch (IndexOutOfRangeException) { throw new SurfaceException("El fichero está truncado o dañado."); }
            catch (ArgumentException) { throw new SurfaceException("El fichero está truncado o dañado."); }

            var tris = Triangles(raw);
            if (tris.Count == 0) throw new SurfaceException("El fichero no contiene triángulos.");
            const string notPlanar = "La superficie no es una malla plana válida (triángulos solapados o invertidos entre vértices casi coincidentes, o zonas unidas por un solo vértice): no se puede cargar como superficie editable.";
            TriMesh mesh;
            try { mesh = TriMesh.FromTriangles(raw.X, raw.Y, raw.Z, tris.ToArray()); }
            catch (SurfaceException) { throw new SurfaceException(notPlanar); }
            if (mesh.Validate(true).Count > 0) throw new SurfaceException(notPlanar);
            bool v25 = raw.HeaderNT == mesh.TriangleCount;   // en los de el programa de referencia el nº de triángulos de la cabecera es el real (también con islas)
            foreach (var l in raw.Layers) mesh.Layers.Add(l);
            if (v25)
            {
                for (int i = 0; i < raw.NE; i++)
                {
                    int a = raw.Ev[6 * i], b = raw.Ev[6 * i + 1];
                    if (raw.Mark[i] == 4 && a >= 0 && b >= 0 && a < raw.NV && b < raw.NV && EdgeInMesh(mesh, a, b))
                    {
                        // La marca de la arista no guarda a qué capa de la tabla pertenece (T0.5): solo si es de rotura.
                        mesh.AddEdgeFlags(a, b, TriMesh.EdgeBreak);
                    }
                }
            }
            return new SupMesh { Mesh = mesh, Name = raw.Name, ContourLayerName = raw.ContourLayer, IslandLayerName = raw.IslandLayer, Is25Variant = v25 };
        }

        static bool EdgeInMesh(TriMesh m, int a, int b)
        {
            int t, i;
            return m.FindEdge(a, b, out t, out i) || m.FindEdge(b, a, out t, out i);
        }

        static Raw Parse(string path)
        {
            var d = File.ReadAllBytes(path);
            if (d.Length < 0xD0 || Encoding.ASCII.GetString(d, 4, 3) != "SUP")
                throw new InvalidDataException("No es un fichero de superficie de REF (.SUP).");

            var raw = new Raw();
            int hl = BitConverter.ToInt32(d, 0);
            if (hl < 0xD0 || hl > d.Length) throw new InvalidDataException("Cabecera del .SUP no válida.");
            // La tabla de capas tiene las capas de rotura (entero en 0xAC) seguidas de las de curvas de nivel (entero en 0xB0, p. ej. CV-M y
            // CV-N en MollinaEje2.SUP): los dos grupos se guardan uno tras otro.
            int nLayers = BitConverter.ToInt32(d, 0xAC) + BitConverter.ToInt32(d, 0xB0);
            if (nLayers < 0 || nLayers > 4096) throw new InvalidDataException("Tabla de capas de la superficie no válida.");
            raw.HeaderNT = BitConverter.ToInt32(d, 188);
            raw.Name = CString(d, 16, 44);
            raw.ContourLayer = CString(d, 60, 44);
            raw.IslandLayer = CString(d, 104, 44);

            int o = hl;
            for (int i = 0; i < nLayers; i++)
            {
                if (o + 4 > d.Length) throw new InvalidDataException("El fichero está truncado (tabla de capas).");
                int len = BitConverter.ToInt32(d, o);
                if (len < 0 || len > 1024 || o + 4 + len + 1 + 4 > d.Length) throw new InvalidDataException("Tabla de capas de la superficie no válida.");
                raw.Layers.Add(new BreakLayer { Name = Encoding.ASCII.GetString(d, o + 4, len), Color = BitConverter.ToInt32(d, o + 4 + len + 1) });
                o += 4 + len + 1 + 4;
            }

            if (o + 4 > d.Length) throw new InvalidDataException("El fichero está truncado (vértices).");
            int nv = BitConverter.ToInt32(d, o); o += 4;
            if (nv < 3 || o + (long)nv * 24 > d.Length) throw new InvalidDataException("Número de vértices no válido o fichero truncado.");
            raw.NV = nv;
            raw.X = new double[nv]; raw.Y = new double[nv]; raw.Z = new double[nv];
            for (int i = 0; i < nv; i++)
            {
                raw.X[i] = BitConverter.ToDouble(d, o);
                raw.Y[i] = BitConverter.ToDouble(d, o + 8);
                raw.Z[i] = BitConverter.ToDouble(d, o + 16);
                o += 24;
            }

            if (o + 8 > d.Length) throw new InvalidDataException("El fichero está truncado (aristas).");
            o += 4; // valor 1
            int ne = BitConverter.ToInt32(d, o); o += 4;
            if (ne < 0 || o + (long)ne * EdgeRecordSize > d.Length) throw new InvalidDataException("Número de aristas no válido o fichero truncado.");
            raw.NE = ne;
            raw.Ev = new int[ne * 6];
            raw.Mark = new int[ne];
            for (int i = 0; i < ne; i++)
            {
                int p = o + i * EdgeRecordSize;
                for (int k = 0; k < 6; k++) raw.Ev[i * 6 + k] = BitConverter.ToInt32(d, p + 4 * k);
                raw.Mark[i] = BitConverter.ToInt32(d, p + 24);
            }
            o += ne * EdgeRecordSize;
            if ((long)o + 8 + 12L * nv > d.Length) throw new InvalidDataException("El fichero está truncado (tabla final de vértices).");
            return raw;
        }

        /// <summary>Reconstruye los triángulos: arista (a,b) + vértice opuesto tomado de la arista vecina (sin orientar).</summary>
        static List<int> Triangles(Raw raw)
        {
            int nv = raw.NV, ne = raw.NE;
            var ev = raw.Ev;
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
            return tris;
        }

        static string CString(byte[] d, int off, int len)
        {
            int n = 0;
            while (n < len && d[off + n] != 0) n++;
            // los nombres son ASCII; lo que hay tras el primer cero es basura de memoria
            var sb = new StringBuilder(n);
            for (int i = 0; i < n; i++) sb.Append(d[off + i] >= 32 && d[off + i] < 127 ? (char)d[off + i] : '?');
            return sb.ToString();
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
