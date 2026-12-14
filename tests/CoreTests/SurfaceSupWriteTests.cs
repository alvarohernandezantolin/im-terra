using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static int GetI(byte[] d, int o) { return BitConverter.ToInt32(d, o); }

        /// <summary>Comprueba byte a byte que <paramref name="d"/> sigue el diseño verificado de el programa de referencia para esta malla.</summary>
        static void CheckSupBytes(byte[] d, TriMesh m, string name)
        {
            int nv = m.VertexCount, nt = m.TriangleCount, nl = m.Layers.Count;
            Check(GetI(d, 0) == 208 && Encoding.ASCII.GetString(d, 4, 3) == "SUP" && d[7] == 0, "cabecera: longitud 208 y firma SUP");
            Check(GetI(d, 0xAC) == nl && GetI(d, 184) == nv && GetI(d, 188) == nt, "cabecera: capas, vértices y triángulos");
            Check(BitConverter.ToDouble(d, 192) == 1e-6 && BitConverter.ToDouble(d, 200) == 1e-6, "cabecera: tolerancias 1e-6");
            int zeroEnd = Array.IndexOf(d, (byte)0, 16);
            Check(Encoding.ASCII.GetString(d, 16, zeroEnd - 16) == name, "cabecera: nombre escrito [" + Encoding.ASCII.GetString(d, 16, Math.Max(0, zeroEnd - 16)) + "] y esperado [" + name + "]");

            int o = 208;
            for (int i = 0; i < nl; i++)
            {
                int len = GetI(d, o);
                Check(Encoding.ASCII.GetString(d, o + 4, len) == m.Layers[i].Name && d[o + 4 + len] == 0 && GetI(d, o + 5 + len) == m.Layers[i].Color, "capa " + i + " de la tabla");
                o += 4 + len + 1 + 4;
            }
            Check(GetI(d, o) == nv, "nV"); o += 4;
            for (int i = 0; i < nv; i++)
            {
                Check(BitConverter.ToDouble(d, o) == m.X[i] && BitConverter.ToDouble(d, o + 8) == m.Y[i] && BitConverter.ToDouble(d, o + 16) == m.Z[i], "vértice " + i + " exacto");
                o += 24;
            }
            Check(GetI(d, o) == 1, "constante 1 antes de las aristas");
            int ne = GetI(d, o + 4); o += 8;
            // cada vértice que une dos zonas cuenta una vez por abanico (spec 046)
            var starts = new Dictionary<int, int>();
            for (int h = 0; h < 3 * nt; h++) if (m.N[h] < 0) { int c; starts.TryGetValue(m.V[h], out c); starts[m.V[h]] = c + 1; }
            int extraFans = starts.Values.Sum(c => c - 1);
            Check(ne == nv + extraFans + nt - 1 + (m.CountBoundaryLoops() - 1), "aristas = vértices + triángulos - 1 (+ huecos): " + ne);
            Check(d.Length == o + 46 * ne + 8 + 12 * nv, "tamaño del fichero: " + d.Length + " (esperado " + (o + 46 * ne + 8 + 12 * nv) + ")");

            var ev = new int[ne][];
            for (int e = 0; e < ne; e++) { ev[e] = new int[6]; for (int k = 0; k < 6; k++) ev[e][k] = GetI(d, o + 46 * e + 4 * k); }
            var degree = new int[nv]; var first = new int[nv];
            for (int i = 0; i < nv; i++) first[i] = -1;
            int sides = 0, wrong = 0;
            for (int e = 0; e < ne; e++)
            {
                int A = ev[e][0], B = ev[e][1];
                for (int s = 0; s < 2; s++)
                {
                    int ea = ev[e][2 + 2 * s], eb = ev[e][3 + 2 * s];
                    if (ea < 0 || eb < 0) { if (ea != eb) wrong++; continue; }
                    int p = s == 0 ? A : B, q = s == 0 ? B : A;     // triángulo (p, q, c): ea = q–c, eb = c–p
                    var sa = new HashSet<int>(ev[ea].Take(2)); var sb = new HashSet<int>(ev[eb].Take(2));
                    int c = sa.First(v => v != q);
                    if (!sa.Contains(q) || !sb.Contains(p) || !sb.Contains(c)) { wrong++; continue; }
                    if (GeomPredicates.Orient2D(m.X[p], m.Y[p], m.X[q], m.Y[q], m.X[c], m.Y[c]) <= 0) wrong++;
                    sides++;
                }
                degree[A]++; degree[B]++;
                if (first[A] < 0) first[A] = e;
                if (first[B] < 0) first[B] = e;
                int flag = GetI(d, o + 46 * e + 24);
                Check(flag == ((m.GetEdgeFlags(A, B) & TriMesh.EdgeBreak) != 0 ? 4 : 0), "indicador de la arista " + e);
                Check(d.Skip(o + 46 * e + 28).Take(18).All(b => b == 0), "marca de la arista " + e + " a cero");
            }
            Check(wrong == 0 && sides == 3 * nt, "lados de arista coherentes con los triángulos antihorarios: " + sides + " lados (esperados " + 3 * nt + "), " + wrong + " errores");
            int t0 = o + 46 * ne;
            Check(GetI(d, t0) == 1 && GetI(d, t0 + 4) == nv, "cola: constante 1 y nV");
            for (int v = 0; v < nv; v++)
                Check(GetI(d, t0 + 8 + 12 * v) == degree[v] && GetI(d, t0 + 12 + 12 * v) == first[v] && GetI(d, t0 + 16 + 12 * v) == -1, "cola del vértice " + v);
        }

        static void TestSurfaceWriteBytes()
        {
            // Superficie pequeña con una rotura y dos capas
            var pts = SurfPlane(40, 5, 330000, 4080000);
            var l1 = SurfLine(false, 330010.5, 4080020.5, 1, 330040.5, 4080020.5, 1); l1.Layer = "ROT-A"; l1.Color = 3;
            var l2 = SurfLine(false, 330010.5, 4080060.5, 1, 330040.5, 4080060.5, 1); l2.Layer = "ROT-B"; l2.Color = 5;
            var r = SurfaceBuilder.Build(pts, SurfBreaks(l1, l2));
            var bytes = SupWriter.ToBytes(r.Mesh, new SupWriteOptions { Name = "PRUEBA" });
            CheckSupBytes(bytes, r.Mesh, "SUP-PRUEBA");
            Check(r.Mesh.FlaggedEdgeCount > 0, "hay aristas de rotura");

            // Sin roturas ni capas
            var plain = SurfaceBuilder.Build(pts, null);
            CheckSupBytes(SupWriter.ToBytes(plain.Mesh, new SupWriteOptions { Name = "SUP-YA_LLEVA_PREFIJO" }), plain.Mesh, "SUP-YA_LLEVA_PREFIJO");

            // Nombre largo: se recorta a 43 caracteres; nombre vacío: SUP-SUPERFICIE
            var longName = SupWriter.ToBytes(plain.Mesh, new SupWriteOptions { Name = new string('N', 80) });
            Check(Array.IndexOf(longName, (byte)0, 16) - 16 == 43, "nombre largo recortado a 43 caracteres");
            var noName = SupWriter.ToBytes(plain.Mesh, new SupWriteOptions { Name = "" });
            Check(Encoding.ASCII.GetString(noName, 16, 14) == "SUP-SUPERFICIE", "nombre vacío: SUP-SUPERFICIE");

            // Con un hueco (isla): la malla es válida y el recuento de aristas incluye el hueco
            var hole = SurfGridMesh(5, 5, (i, j) => i == 1 && j == 1);
            CheckSupBytes(SupWriter.ToBytes(hole, null), hole, "SUP-SUPERFICIE");

            // Mallas no válidas: error y ningún fichero
            var bad = SurfGridMesh(4, 4);
            int tmp = bad.V[1]; bad.V[1] = bad.V[2]; bad.V[2] = tmp;
            Check(SurfThrows(() => SupWriter.ToBytes(bad, null)), "un triángulo invertido: no se escribe");
            Check(SurfThrows(() => SupWriter.ToBytes(null, null)), "sin malla: error");
            string noFile = SurfTemp(".SUP");
            Check(SurfThrows(() => SupWriter.Write(noFile, bad, null)) && !File.Exists(noFile), "una malla no válida no crea ningún fichero");
            // Vértice sin usar
            var unused = SurfGridMesh(3, 3);
            Array.Resize(ref unused.X, unused.VertexCount + 1); Array.Resize(ref unused.Y, unused.VertexCount + 1); Array.Resize(ref unused.Z, unused.VertexCount + 1);
            unused.VertexCount++;
            Check(SurfThrows(() => SupWriter.ToBytes(unused, null)), "un vértice sin triángulo: no se escribe");
        }

        static void TestSurfaceWriteFiles()
        {
            var pts = SurfPlane(60, 8, 330000, 4080000);
            var m = SurfaceBuilder.Build(pts, SurfBreaks(SurfLine(false, 330010.5, 4080020.5, 1, 330040.5, 4080020.5, 1))).Mesh;
            string dir = Path.Combine(Path.GetTempPath(), "imterra_supw_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "salida.SUP");
                SupWriter.Write(f, m, new SupWriteOptions { Name = "SALIDA" });
                Check(File.Exists(f) && Directory.GetFiles(dir, "*.tmp").Length == 0, "fichero creado y sin temporales");
                byte[] first = File.ReadAllBytes(f);

                // No se sobrescribe sin pedirlo
                bool threw = false;
                try { SupWriter.Write(f, m, new SupWriteOptions { Name = "OTRO" }); } catch (SurfaceException) { threw = true; }
                Check(threw && File.ReadAllBytes(f).SequenceEqual(first) && Directory.GetFiles(dir, "*.tmp").Length == 0, "destino existente: error, sin cambios ni temporales");
                SupWriter.Write(f, m, new SupWriteOptions { Name = "OTRO", Overwrite = true });
                Check(Encoding.ASCII.GetString(File.ReadAllBytes(f), 16, 8) == "SUP-OTRO", "con Overwrite se sustituye");

                // Carpeta inexistente
                Check(SurfThrows(() => SupWriter.Write(Path.Combine(dir, "no_existe", "x.SUP"), m, null)), "carpeta inexistente: error claro");

                // Ida y vuelta: leer lo escrito da la misma malla
                var back = SupFile.ReadMesh(f);
                Check(SurfSameTriangles(back.Mesh.ToTin(), m.ToTin()), "la lectura del fichero escrito da los mismos triángulos");
                Check(back.Mesh.VertexCount == m.VertexCount && back.Name == "SUP-OTRO" && back.Is25Variant, "mismos vértices, nombre y variante 25");
                bool sameZ = true;
                for (int i = 0; i < m.VertexCount; i++) if (back.Mesh.X[i] != m.X[i] || back.Mesh.Y[i] != m.Y[i] || back.Mesh.Z[i] != m.Z[i]) sameZ = false;
                Check(sameZ, "vértices y cotas idénticos al bit");
                Check(back.Mesh.FlaggedEdgeCount == m.FlaggedEdgeCount && back.Mesh.Layers.Count == m.Layers.Count, "aristas de rotura y capas conservadas");
                Check(back.Mesh.Validate().Count == 0, "la malla leída es válida");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>
        /// T3.3 (RF-14, criterio 3): cada .SUP de ejemplo que forma una malla plana se lee, se escribe y se vuelve a leer con los mismos
        /// vértices, cotas, triángulos, aristas de rotura y capas; las escrituras pequeñas se comprueban además byte a byte.
        /// </summary>
        static void TestSurfaceWriteRoundTripExamples()
        {
            string dir = Path.Combine(Path.GetTempPath(), "imterra_supr_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            int done = 0, detailed = 0;
            var problems = new List<string>();
            try
            {
                var files = FilesWithExt(Examples25Dir, ".SUP", true).ToList();
                files.Add(Pruebas25("prueba_puntos.SUP"));
                files.Add(Pruebas25("prueba_rotura.SUP"));
                foreach (string f in files)
                {
                    SupMesh a;
                    try { a = SupFile.ReadMesh(f); } catch (SurfaceException) { continue; }
                    string tmp = Path.Combine(dir, "r" + done + ".SUP");
                    string nm = a.Name ?? "X";
                    byte[] bytes = SupWriter.ToBytes(a.Mesh, new SupWriteOptions { Name = nm });
                    File.WriteAllBytes(tmp, bytes);
                    var b = SupFile.ReadMesh(tmp);
                    string label = Path.GetFileName(f);
                    bool sameCoords = a.Mesh.VertexCount == b.Mesh.VertexCount;
                    if (sameCoords) for (int i = 0; i < a.Mesh.VertexCount; i++) if (a.Mesh.X[i] != b.Mesh.X[i] || a.Mesh.Y[i] != b.Mesh.Y[i] || a.Mesh.Z[i] != b.Mesh.Z[i]) { sameCoords = false; break; }
                    if (!sameCoords) problems.Add(label + ": vértices distintos");
                    else if (!SurfSameTriangles(a.Mesh.ToTin(), b.Mesh.ToTin())) problems.Add(label + ": triángulos distintos");
                    else if (b.Mesh.Validate(false, true).Count > 0 || b.Mesh.PinchCount != a.Mesh.PinchCount) problems.Add(label + ": malla leída no válida");
                    else if (a.Is25Variant && b.Is25Variant && a.Mesh.FlaggedEdgeCount != b.Mesh.FlaggedEdgeCount) problems.Add(label + ": aristas de rotura " + a.Mesh.FlaggedEdgeCount + " frente a " + b.Mesh.FlaggedEdgeCount);
                    else if (a.Mesh.Layers.Count != b.Mesh.Layers.Count) problems.Add(label + ": capas distintas");
                    if (a.Mesh.PinchCount > 0) Console.WriteLine("       " + label + ": " + a.Mesh.PinchCount + " vértice(s) que unen dos zonas; " + a.Mesh.VertexCount + " vértices y " + a.Mesh.TriangleCount + " triángulos");
                    if (a.Mesh.VertexCount <= 1500) { CheckSupBytes(bytes, a.Mesh, nm.StartsWith("SUP-", StringComparison.OrdinalIgnoreCase) ? nm : "SUP-" + nm); detailed++; }
                    done++;
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            Check(problems.Count == 0, "ida y vuelta con problemas: " + string.Join(" | ", problems));
            Check(done >= 16 && detailed >= 10, "ficheros recorridos: " + done + " (" + detailed + " comprobados byte a byte)");
            Console.WriteLine("       ida y vuelta: " + done + " .SUP leídos, escritos y releídos sin pérdida (" + detailed + " comprobados byte a byte)");
        }

        /// <summary>T3.4 (RF-11, RF-14): una superficie construida con roturas (con cruce) se escribe y se lee con las mismas aristas de rotura.</summary>
        static void TestSurfaceWriteBreaklines()
        {
            var pts = SurfRandom(300, 17, 100, 1000, 2000);
            var l1 = SurfLine(false, 1010, 2010, 10, 1090, 2090, 20); l1.Layer = "ROT-UNO"; l1.Color = 3;
            var l2 = SurfLine(false, 1010, 2090, 30, 1090, 2010, 40); l2.Layer = "ROT-DOS"; l2.Color = 5;
            var r = SurfaceBuilder.Build(pts, SurfBreaks(l1, l2));
            Check(r.Crossings.Count == 1, "hay un cruce");
            string dir = Path.Combine(Path.GetTempPath(), "imterra_supb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "roturas.SUP");
                SupWriter.Write(f, r.Mesh, new SupWriteOptions { Name = "ROTURAS" });
                var back = SupFile.ReadMesh(f);
                Func<TriMesh, HashSet<string>> breaks = m => new HashSet<string>(m.FlaggedEdges().Where(e => (e[2] & TriMesh.EdgeBreak) != 0)
                    .Select(e => m.X[e[0]].ToString("R") + "," + m.Y[e[0]].ToString("R") + "-" + m.X[e[1]].ToString("R") + "," + m.Y[e[1]].ToString("R")));
                Check(r.Mesh.FlaggedEdgeCount == 4, "cuatro aristas de rotura tras dividir el cruce");
                Check(breaks(r.Mesh).SetEquals(breaks(back.Mesh)), "las mismas aristas de rotura tras escribir y leer");
                Check(back.Mesh.Layers.Count == 2 && back.Mesh.Layers[0].Name == "ROT-UNO" && back.Mesh.Layers[1].Color == 5, "las dos capas de rotura");
                Check(SurfSameTriangles(back.Mesh.ToTin(), r.Mesh.ToTin()) && back.Mesh.Validate().Count == 0, "mismos triángulos y malla válida");
                int c = SurfVertexAt(back.Mesh, 1050, 2050);
                Check(c >= 0 && Math.Abs(back.Mesh.Z[c] - 25) < 1e-9, "el vértice del cruce conserva su cota 25");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
