using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string SurfTemp(string ext)
        {
            string p = Path.Combine(Path.GetTempPath(), "imterra_sup_" + Guid.NewGuid().ToString("N") + ext);
            return p;
        }

        static bool SurfReadThrows(string path, out string message)
        {
            message = null;
            try { SupFile.ReadMesh(path); }
            catch (SurfaceException ex) { message = ex.Message; return true; }
            return false;
        }

        /// <summary>T3.1: lectura con topología de los .SUP de el programa de referencia.</summary>
        static void TestSurfaceReadMesh()
        {
            // prueba_puntos: 101 vértices, 178 triángulos, sin roturas
            var pp = SupFile.ReadMesh(Pruebas25("prueba_puntos.SUP"));
            Check(pp.Mesh.VertexCount == 101 && pp.Mesh.TriangleCount == 178, "prueba_puntos: 101 vértices y 178 triángulos");
            Check(pp.Mesh.Validate().Count == 0 && pp.Is25Variant, "malla válida y variante de el programa de referencia");
            Check(pp.Mesh.FlaggedEdgeCount == 0 && pp.Mesh.Layers.Count == 0, "sin roturas ni capas");
            Check(pp.Name == "SUP-PRUEBA_PUNTOS", "nombre de la cabecera: " + pp.Name);
            Check(pp.Mesh.EdgeCount() == 278, "278 aristas = 101 + 178 - 1");

            // prueba_rotura: 4 aristas de rotura y la capa ROT-LINEAS
            var pr = SupFile.ReadMesh(Pruebas25("prueba_rotura.SUP"));
            Check(pr.Mesh.VertexCount == 103 && pr.Mesh.TriangleCount == 185, "prueba_rotura: 103 vértices y 185 triángulos");
            Check(pr.Mesh.FlaggedEdgeCount == 4 && pr.Mesh.FlaggedEdges().All(e => e[2] == TriMesh.EdgeBreak), "4 aristas de rotura marcadas (indicador 4 del fichero): " + pr.Mesh.FlaggedEdgeCount);
            Check(pr.Mesh.Layers.Count >= 1 && pr.Mesh.Layers[0].Name.StartsWith("ROT-"), "tabla de capas de rotura");
            Check(pr.Mesh.Validate().Count == 0, "prueba_rotura es una malla válida");

            // El resto de ficheros: mismos triángulos que la lectura simple, o error claro si no se pueden cargar como malla plana
            int ok = 0, overlapped = 0, other = 0;
            var problems = new List<string>();
            foreach (string f in FilesWithExt(Examples25Dir, ".SUP", true))
            {
                Tin tin;
                try { tin = SupFile.Read(f); } catch (Exception) { continue; }
                string msg;
                if (SurfReadThrows(f, out msg))
                {
                    if (msg.Contains("no se puede cargar")) overlapped++; else { other++; problems.Add(Path.GetFileName(f) + ": " + msg); }
                    continue;
                }
                var sm = SupFile.ReadMesh(f);
                bool same = SurfSameTriangles(sm.Mesh.ToTin(), tin);
                if (same && sm.Mesh.Validate(true, true).Count == 0) ok++; else problems.Add(Path.GetFileName(f) + ": triángulos distintos o malla no válida");
            }
            Check(problems.Count == 0, "ficheros con problemas: " + string.Join(" | ", problems));
            Check(ok >= 15 && overlapped == 5, "mallas válidas " + ok + " y con triángulos solapados " + overlapped + " (se esperaban >= 15 y 5: topograficoFinal.SUP se carga desde la 046, tiene zonas unidas por un vértice)");

            // MollinaEje2.SUP (V-01): la tabla de capas lleva dos grupos, uno en 0xAC (roturas, aquí 0) y otro en 0xB0 (curvas de nivel CV-M y CV-N)
            string mol = Ex25(Path.Combine("Ejemplo14", "MollinaEje2.SUP"));
            if (File.Exists(mol))
            {
                var mm = SupFile.ReadMesh(mol);
                Check(mm.Mesh.VertexCount == 10010 && mm.Mesh.Layers.Count == 2 && mm.Mesh.Layers[0].Name == "CV-M" && mm.Mesh.Layers[1].Name == "CV-N", "MollinaEje2.SUP: 10 010 vértices y las capas CV-M y CV-N");
                Check(mm.Mesh.Validate(true).Count == 0 && mm.Mesh.TriangleCount > 19000, "MollinaEje2.SUP forma una malla válida (" + mm.Mesh.TriangleCount + " triángulos)");
            }

            // Los de 7.5 no tienen indicadores fiables: no se marca ninguna arista
            string old = Ex25(Path.Combine("Ejemplo12", "Terreno.SUP"));
            if (File.Exists(old))
            {
                var t = SupFile.ReadMesh(old);
                Check(!t.Is25Variant && t.Mesh.FlaggedEdgeCount == 0, "Terreno.SUP (variante anterior): sin indicadores de arista");
            }
        }

        /// <summary>RF-15: ficheros que no son .SUP, truncados o de una variante no soportada dan un error claro y ningún resultado parcial.</summary>
        static void TestSurfaceReadErrors()
        {
            string good = Pruebas25("prueba_puntos.SUP");
            byte[] data = File.ReadAllBytes(good);
            string msg;

            string empty = SurfTemp(".SUP");
            File.WriteAllBytes(empty, new byte[0]);
            Check(SurfReadThrows(empty, out msg) && msg.ToLowerInvariant().Contains("no es un fichero"), "fichero vacío: " + msg);

            string text = SurfTemp(".SUP");
            File.WriteAllText(text, new string('x', 500));
            Check(SurfReadThrows(text, out msg) && msg.ToLowerInvariant().Contains("no es un fichero"), "texto: " + msg);

            // Truncado en cada zona: cabecera, vértices, aristas, cola
            foreach (int cut in new[] { 100, 215, 600, 3000, 9000, data.Length - 100, data.Length - 1 })
            {
                string tr = SurfTemp(".SUP");
                File.WriteAllBytes(tr, data.Take(cut).ToArray());
                bool thrown = SurfReadThrows(tr, out msg);
                Check(thrown, "truncado a " + cut + " bytes: error");
                Check(!thrown || msg.Length > 10, "truncado a " + cut + " bytes: mensaje (" + msg + ")");
                File.Delete(tr);
            }

            // Número de aristas corrupto
            var bad = (byte[])data.Clone();
            int nvOff = 208 + 4 + 24 * 101 + 4; // tras la tabla de capas (0 capas), nV y vértices, el entero 1
            BitConverter.GetBytes(0x7FFFFFF0).CopyTo(bad, nvOff);
            string corrupt = SurfTemp(".SUP");
            File.WriteAllBytes(corrupt, bad);
            Check(SurfReadThrows(corrupt, out msg), "número de aristas corrupto: error (" + msg + ")");

            // La lectura simple también rechaza el truncado
            string tr2 = SurfTemp(".SUP");
            File.WriteAllBytes(tr2, data.Take(data.Length - 100).ToArray());
            bool simpleThrows = false;
            try { SupFile.Read(tr2); } catch (InvalidDataException) { simpleThrows = true; }
            Check(simpleThrows, "SupFile.Read también rechaza un fichero truncado");

            foreach (string f in new[] { empty, text, corrupt, tr2 }) try { File.Delete(f); } catch (IOException) { }
        }
    }
}
