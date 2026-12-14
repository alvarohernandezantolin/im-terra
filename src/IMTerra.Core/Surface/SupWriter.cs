using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Opciones de la escritura de un .SUP.</summary>
    public class SupWriteOptions
    {
        /// <summary>Nombre de la superficie. Se guarda como «SUP-nombre» (hasta 43 caracteres), como hace el programa de referencia.</summary>
        public string Name = "SUPERFICIE";
        /// <summary>Nombre de la capa de contorno que lleva la cabecera.</summary>
        public string ContourLayerName = "ROT-CONTORNO";
        /// <summary>Nombre de la capa de islas que lleva la cabecera.</summary>
        public string IslandLayerName = "ROT-ISLAS";
        /// <summary>Longitud máxima de arista con la que se creó la superficie (el programa de referencia la guarda en la cabecera; 0 = sin límite).</summary>
        public double MaxEdgeLength = 0;
        /// <summary>Permitir sobrescribir un fichero existente.</summary>
        public bool Overwrite;
    }

    /// <summary>
    /// Escribe una <see cref="TriMesh"/> como superficie .SUP de el programa de referencia (spec 005, RF-11 a RF-13). El diseño está descrito en
    /// <c>docs/formato-sup.md</c> y verificado abriendo el resultado con el programa de referencia: cabecera de 208 bytes, tabla de capas de rotura,
    /// vértices, aristas de 46 bytes con los triángulos de cada lado y tabla final por vértice.
    /// </summary>
    public static class SupWriter
    {
        const int HeaderSize = 208;
        const int NameSlot = 44;
        const int MaxNameLength = NameSlot - 1;

        /// <summary>
        /// Comprueba la topología (RF-12) y devuelve el contenido del fichero. Lanza <see cref="SurfaceException"/> si la malla no es
        /// válida: nunca se genera un fichero inconsistente.
        /// </summary>
        public static byte[] ToBytes(TriMesh mesh, SupWriteOptions opt)
        {
            opt = opt ?? new SupWriteOptions();
            if (mesh == null || mesh.TriangleCount == 0) throw new SurfaceException("La superficie no tiene triángulos: no se escribe el .SUP.");
            var errs = mesh.Validate(false, true);
            if (errs.Count > 0) throw new SurfaceException("La superficie no es consistente y no se escribe el .SUP: " + errs[0]);
            int nv = mesh.VertexCount, nt = mesh.TriangleCount;

            // Aristas por orden de aparición (a < b) y triángulo opuesto de cada lado
            var edgeId = new Dictionary<long, int>(2 * nt, LongKeyComparer.Instance);
            var edges = new List<int[]>(2 * nt);
            var opposite = new Dictionary<long, int>(3 * nt, LongKeyComparer.Instance);   // arista dirigida u→v: vértice w del triángulo (u, v, w)
            for (int t = 0; t < nt; t++)
                for (int i = 0; i < 3; i++)
                {
                    int u = mesh.V[3 * t + i], v = mesh.V[3 * t + (i + 1) % 3], w = mesh.V[3 * t + (i + 2) % 3];
                    opposite[Dir(u, v)] = w;
                    long k = Key(u, v);
                    if (!edgeId.ContainsKey(k)) { edgeId[k] = edges.Count; edges.Add(new[] { Math.Min(u, v), Math.Max(u, v) }); }
                }
            int ne = edges.Count;
            // (la relación de Euler ya la ha comprobado Validate: aristas = vértices + triángulos - 1 con un solo contorno)

            // Cabecera
            var h = new byte[HeaderSize];
            PutInt(h, 0, HeaderSize);
            Encoding.ASCII.GetBytes("SUP").CopyTo(h, 4);
            PutName(h, 16, Prefixed(opt.Name));
            PutName(h, 60, opt.ContourLayerName);
            PutName(h, 104, opt.IslandLayerName);
            PutInt(h, 136, 141);
            PutInt(h, 140, 1);
            BitConverter.GetBytes(opt.MaxEdgeLength).CopyTo(h, 160);
            PutInt(h, 168, 4);
            PutInt(h, 0xAC, mesh.Layers.Count);
            PutInt(h, 184, nv);
            PutInt(h, 188, nt);
            BitConverter.GetBytes(1e-6).CopyTo(h, 192);
            BitConverter.GetBytes(1e-6).CopyTo(h, 200);

            using (var ms = new MemoryStream(HeaderSize + 24 * nv + 46 * ne + 12 * nv + 64))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(h);
                foreach (var l in mesh.Layers)
                {
                    string name = l.Name ?? "";
                    if (name.Length > 1024) throw new SurfaceException("El nombre de la capa de rotura «" + name.Substring(0, 20) + "…» es demasiado largo.");
                    var nb = Latin1(name);
                    w.Write(nb.Length); w.Write(nb); w.Write((byte)0); w.Write(l.Color);
                }
                w.Write(nv);
                for (int i = 0; i < nv; i++) { w.Write(mesh.X[i]); w.Write(mesh.Y[i]); w.Write(mesh.Z[i]); }
                w.Write(1); w.Write(ne);
                var degree = new int[nv];
                var firstEdge = new int[nv];
                for (int i = 0; i < nv; i++) firstEdge[i] = -1;
                for (int e = 0; e < ne; e++)
                {
                    int a = edges[e][0], b = edges[e][1];
                    int c, d, e1 = -1, e2 = -1, e3 = -1, e4 = -1;
                    if (opposite.TryGetValue(Dir(a, b), out c)) { e1 = edgeId[Key(b, c)]; e2 = edgeId[Key(c, a)]; }    // lado 1: triángulo (a, b, c)
                    if (opposite.TryGetValue(Dir(b, a), out d)) { e3 = edgeId[Key(a, d)]; e4 = edgeId[Key(d, b)]; }    // lado 2: triángulo (b, a, d)
                    w.Write(a); w.Write(b); w.Write(e1); w.Write(e2); w.Write(e3); w.Write(e4);
                    int flag = (mesh.GetEdgeFlags(a, b) & TriMesh.EdgeBreak) != 0 ? 4 : 0;
                    w.Write(flag);
                    w.Write(new byte[18]);
                    degree[a]++; degree[b]++;
                    if (firstEdge[a] < 0) firstEdge[a] = e;
                    if (firstEdge[b] < 0) firstEdge[b] = e;
                }
                w.Write(1); w.Write(nv);
                for (int v = 0; v < nv; v++) { w.Write(degree[v]); w.Write(firstEdge[v]); w.Write(-1); }
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Escribe el .SUP de forma atómica (fichero temporal y renombrado): si el destino existe y no se pidió sobrescribir, o si no se
        /// puede escribir, lanza <see cref="SurfaceException"/> y no deja ficheros a medias.
        /// </summary>
        public static void Write(string path, TriMesh mesh, SupWriteOptions opt)
        {
            opt = opt ?? new SupWriteOptions();
            byte[] bytes = ToBytes(mesh, opt);   // la validación va antes de tocar el disco
            try { RoadText.WriteNewBytes(path, bytes, opt.Overwrite); }
            catch (IOException ex) { throw new SurfaceException(ex.Message); }
            catch (UnauthorizedAccessException) { throw new SurfaceException("No se puede escribir en «" + path + "» (sin permisos)."); }
            catch (NotSupportedException) { throw new SurfaceException("Ruta no válida: " + path); }
        }

        static string Prefixed(string name)
        {
            name = string.IsNullOrEmpty(name) ? "SUPERFICIE" : name;
            return name.StartsWith("SUP-", StringComparison.OrdinalIgnoreCase) ? name : "SUP-" + name;
        }

        static void PutName(byte[] h, int off, string name)
        {
            var b = Latin1(name ?? "");
            int n = Math.Min(b.Length, MaxNameLength);
            Array.Copy(b, 0, h, off, n);
        }

        static byte[] Latin1(string s)
        {
            var b = new byte[s.Length];
            for (int i = 0; i < s.Length; i++) b[i] = s[i] < 256 ? (byte)s[i] : (byte)'_';
            return b;
        }

        static void PutInt(byte[] h, int off, int v) { BitConverter.GetBytes(v).CopyTo(h, off); }

        static long Key(int a, int b) { return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; }
        static long Dir(int a, int b) { return ((long)a << 32) | (uint)b; }
    }
}
