using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static bool SurfMeshEquals(TriMesh a, TriMesh b)
        {
            if (a.VertexCount != b.VertexCount || a.TriangleCount != b.TriangleCount) return false;
            for (int i = 0; i < a.VertexCount; i++) if (a.X[i] != b.X[i] || a.Y[i] != b.Y[i] || a.Z[i] != b.Z[i]) return false;
            for (int i = 0; i < 3 * a.TriangleCount; i++) if (a.V[i] != b.V[i] || a.N[i] != b.N[i]) return false;
            var fa = a.FlaggedEdges(); var fb = b.FlaggedEdges();
            if (fa.Count != fb.Count) return false;
            for (int i = 0; i < fa.Count; i++) if (fa[i][0] != fb[i][0] || fa[i][1] != fb[i][1] || fa[i][2] != fb[i][2]) return false;
            if (a.Layers.Count != b.Layers.Count) return false;
            return a.LockedZ.SetEquals(b.LockedZ);
        }

        static bool SurfEditThrows(Action a, string contains)
        {
            try { a(); }
            catch (SurfaceException ex) { return contains == null || ex.Message.ToLowerInvariant().Contains(contains); }
            return false;
        }

        static void CheckMeshOk(TriMesh m, string what)
        {
            var e = m.Validate();
            Check(e.Count == 0, what + ": malla válida: " + string.Join(" | ", e));
            Check(SurfNonDelaunay(m) == 0, what + ": aristas libres Delaunay (" + SurfNonDelaunay(m) + " no lo cumplen)");
        }

        /// <summary>T6.1: invertir diagonal.</summary>
        static void TestSurfaceEditFlip()
        {
            var m = SurfGridMesh(4, 4);
            var ed = new MeshEditor(m);
            ed.FlipDiagonal(0, 5);
            int t, i;
            Check(ed.Mesh.FindEdge(1, 4, out t, out i) || ed.Mesh.FindEdge(4, 1, out t, out i), "ahora existe la diagonal 1–4");
            Check(ed.Mesh.Validate().Count == 0 && ed.UndoCount == 1, "malla válida y un paso para deshacer");

            Check(SurfEditThrows(() => ed.FlipDiagonal(1, 2), "borde"), "arista del borde: error");
            Check(SurfEditThrows(() => ed.FlipDiagonal(0, 10), "no forman una arista"), "vértices sin arista: error");
            Check(ed.UndoCount == 1, "los errores no añaden pasos de deshacer");
            ed.Mesh.AddEdgeFlags(1, 6, TriMesh.EdgeBreak);
            Check(SurfEditThrows(() => ed.FlipDiagonal(1, 6), "rotura"), "arista con indicador: error");

            // Cuadrilátero cóncavo
            var q3 = TriMesh.FromTriangles(new double[] { 0, 4, 6, 3 }, new double[] { 0, 0, 1, -1 }, new double[4], new[] { 0, 1, 2, 0, 3, 1 });
            var edq = new MeshEditor(q3);
            var before = q3.Clone();
            Check(SurfEditThrows(() => edq.FlipDiagonal(0, 1), "convexo"), "cuadrilátero cóncavo: error con el motivo");
            Check(SurfMeshEquals(edq.Mesh, before) && edq.UndoCount == 0, "tras el error la malla no cambia");

            Check(ed.Undo() && SurfMeshEquals(ed.Mesh.Clone(), ed.Mesh) && ed.Mesh.FindEdge(0, 5, out t, out i), "deshacer devuelve la diagonal original");
            Check(!ed.Undo(), "no hay más que deshacer");
        }

        /// <summary>T6.2: borrar triángulo y borrar líneas.</summary>
        static void TestSurfaceEditDelete()
        {
            // Triángulo del borde
            var ed = new MeshEditor(SurfGridMesh(5, 5));
            int n0 = ed.Mesh.TriangleCount;
            ed.DeleteTriangle(0);
            Check(ed.Mesh.TriangleCount == n0 - 1 && ed.Mesh.Validate().Count == 0, "borrar un triángulo del borde");

            // Triángulo interior: queda un hueco
            var ed2 = new MeshEditor(SurfGridMesh(5, 5));
            int interior = -1;
            for (int t = 0; t < ed2.Mesh.TriangleCount && interior < 0; t++)
                if (ed2.Mesh.N[3 * t] >= 0 && ed2.Mesh.N[3 * t + 1] >= 0 && ed2.Mesh.N[3 * t + 2] >= 0 &&
                    Enumerable.Range(0, 3).All(k => { int v = ed2.Mesh.V[3 * t + k]; double x = ed2.Mesh.X[v], y = ed2.Mesh.Y[v]; return x > 0 && x < 4 && y > 0 && y < 4; })) interior = t;
            Check(interior >= 0, "hay un triángulo con los tres vértices interiores");
            ed2.DeleteTriangle(interior);
            Check(ed2.Mesh.Validate().Count == 0 && ed2.Mesh.CountBoundaryLoops() == 2, "triángulo interior borrado: un hueco");

            // Borrar el triángulo central de un abanico deja dos zonas unidas por un vértice: se rechaza y no cambia nada
            var fan = TriMesh.FromTriangles(new double[] { 0, 1, 0, -1, 0 }, new double[] { 0, 0, 1, 0, -1 }, new double[5], new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4 });
            var edf = new MeshEditor(fan);
            var before = fan.Clone();
            Check(SurfEditThrows(() => edf.DeleteTriangle(1), "inconsistente"), "borrar el triángulo central de un abanico: se rechaza");
            Check(SurfMeshEquals(edf.Mesh, before), "tras rechazarlo la malla es la misma");
            Check(SurfEditThrows(() => edf.DeleteTriangle(99), "no existe"), "triángulo inexistente: error");

            // Borrar líneas: los triángulos de ambos lados de una arista interior
            var ed3 = new MeshEditor(SurfGridMesh(6, 6));
            int tc = ed3.Mesh.TriangleCount;
            ed3.DeleteLine(14, 21); // arista interior (2,2)-(3,3)
            Check(ed3.Mesh.TriangleCount == tc - 2 && ed3.Mesh.Validate().Count == 0, "borrar línea interior: se quitan los dos triángulos");
            var ed4 = new MeshEditor(SurfGridMesh(6, 6));
            ed4.DeleteLine(1, 2); // arista del borde: un triángulo
            Check(ed4.Mesh.TriangleCount == tc - 1 && ed4.Mesh.Validate().Count == 0, "borrar línea del borde: se quita su triángulo");
            Check(SurfEditThrows(() => ed4.DeleteLine(0, 20), "no forman una arista"), "borrar una línea inexistente: error");
        }

        /// <summary>T6.3: insertar línea.</summary>
        static void TestSurfaceEditInsertLine()
        {
            var ed = new MeshEditor(SurfGridMesh(6, 6));
            ed.InsertLine(0, 23);   // (0,0)-(5,3), oblicua
            int t, i;
            Check((ed.Mesh.FindEdge(0, 23, out t, out i) || ed.Mesh.FindEdge(23, 0, out t, out i)) && ed.Mesh.GetEdgeFlags(0, 23) == TriMesh.EdgeBreak, "la línea es arista de rotura");
            CheckMeshOk(ed.Mesh, "tras insertar la línea");
            Check(ed.Mesh.Layers.Count == 1 && ed.Mesh.Layers[0].Name == "ROT-LINEAS" && ed.Mesh.GetEdgeLayer(0, 23) == 0, "con la capa ROT-LINEAS");

            // Una línea que cruza otra rotura: error y sin cambios
            var before = ed.Mesh.Clone();
            int steps = ed.UndoCount;
            Check(SurfEditThrows(() => ed.InsertLine(30, 5), "cruzan"), "línea que cruza otra rotura: error");
            Check(SurfMeshEquals(ed.Mesh, before) && ed.UndoCount == steps, "sin cambios tras el error");
            Check(SurfEditThrows(() => ed.InsertLine(3, 3), "mismo vértice"), "los dos extremos iguales: error");

            // Por vértices intermedios
            var ed2 = new MeshEditor(SurfGridMesh(6, 6));
            ed2.InsertLine(5, 30);
            Check(ed2.Mesh.FlaggedEdgeCount == 5, "antidiagonal: cinco tramos");
            CheckMeshOk(ed2.Mesh, "antidiagonal");

            // Deshacer
            Check(ed2.Undo() && ed2.Mesh.FlaggedEdgeCount == 0, "deshacer quita la línea");
        }

        /// <summary>T6.4 y T6.5: editar y borrar vértices.</summary>
        static void TestSurfaceEditVertices()
        {
            var pts = SurfPlane(150, 61, 330000, 4080000);
            var m = SurfaceBuilder.Build(pts, null).Mesh;
            var ed = new MeshEditor(m);
            int nv = ed.Mesh.VertexCount, nt = ed.Mesh.TriangleCount;

            // Cota y bloqueo
            ed.SetVertexZ(7, 123.5, true);
            Check(ed.Mesh.Z[7] == 123.5 && ed.Mesh.LockedZ.Contains(7), "cota cambiada y bloqueada");
            double z8 = ed.Mesh.Z[8];
            int changed = ed.AddToZ(10, null);
            Check(changed == nv - 1 && ed.Mesh.Z[7] == 123.5 && ed.Mesh.Z[8] == z8 + 10, "cambiar cotas respeta el bloqueo (" + changed + " cambiadas)");
            ed.SetVertexZ(7, 100, false);
            Check(!ed.Mesh.LockedZ.Contains(7), "desbloquear");
            Check(SurfEditThrows(() => ed.SetVertexZ(9999, 1, false), "no existe"), "vértice inexistente: error");

            // Mover un vértice interior
            int mv = -1;
            for (int v = 0; v < ed.Mesh.VertexCount && mv < 0; v++)
                if (ed.Mesh.X[v] > 330030 && ed.Mesh.X[v] < 330070 && ed.Mesh.Y[v] > 4080030 && ed.Mesh.Y[v] < 4080070) mv = v;
            ed.MoveVertex(mv, ed.Mesh.X[mv] + 0.7, ed.Mesh.Y[mv] - 0.4, 55);
            Check(ed.Mesh.VertexCount == nv && ed.Mesh.TriangleCount == nt, "mover un vértice conserva el número de vértices y triángulos");
            CheckMeshOk(ed.Mesh, "tras mover un vértice");

            // Borrar un vértice interior: el entorno se retriangula
            int dv = -1;
            for (int v = 0; v < ed.Mesh.VertexCount && dv < 0; v++)
            {
                if (ed.Mesh.X[v] < 330040 || ed.Mesh.X[v] > 330060 || ed.Mesh.Y[v] < 4080040 || ed.Mesh.Y[v] > 4080060) continue;
                dv = v;
            }
            int deg = ed.Mesh.TrianglesAround(dv).Count;
            int tBefore = ed.Mesh.TriangleCount, vBefore = ed.Mesh.VertexCount;
            ed.DeleteVertex(dv);
            Check(ed.Mesh.VertexCount == vBefore - 1 && ed.Mesh.TriangleCount == tBefore - 2, "borrar un vértice interior: -1 vértice y -2 triángulos (grado " + deg + ")");
            CheckMeshOk(ed.Mesh, "tras borrar un vértice interior");

            // Un vértice del borde: se quitan sus triángulos y la malla sigue válida
            int bv = -1;
            for (int t = 0; t < ed.Mesh.TriangleCount && bv < 0; t++)
                for (int k = 0; k < 3; k++) if (ed.Mesh.N[3 * t + k] < 0) { bv = ed.Mesh.V[3 * t + k]; break; }
            int tcount = ed.Mesh.TriangleCount;
            bool done = true;
            try { ed.DeleteVertex(bv); } catch (SurfaceException) { done = false; }
            Check(!done || ed.Mesh.TriangleCount < tcount + 1, "borrar un vértice del borde: o se hace o se rechaza sin romper la malla");
            Check(ed.Mesh.Validate().Count == 0, "malla válida tras el vértice del borde");

            // Un vértice de una rotura no se mueve ni se borra
            var m2 = SurfGridMesh(6, 6);
            var ed2 = new MeshEditor(m2);
            ed2.InsertLine(0, 23);
            var before = ed2.Mesh.Clone();
            Check(SurfEditThrows(() => ed2.DeleteVertex(23), "rotura"), "borrar un extremo de rotura: error");
            Check(SurfEditThrows(() => ed2.MoveVertex(23, 5.2, 3.1, 1), "rotura"), "mover un extremo de rotura: error");
            Check(SurfMeshEquals(ed2.Mesh, before), "sin cambios tras los errores");
            Check(SurfEditThrows(() => ed2.MoveVertex(14, 3, 2, 0), "ya hay un vértice"), "mover a un vértice existente: error");
        }

        /// <summary>T6.6: incorporar puntos y roturas.</summary>
        static void TestSurfaceEditIncorporate()
        {
            double ox = 330000, oy = 4080000;
            var pts = SurfPlane(200, 71, ox, oy);
            var ed = new MeshEditor(SurfaceBuilder.Build(pts, null).Mesh);
            int nv = ed.Mesh.VertexCount;

            // Dentro, con la cota de la superficie (plano z = x + 2y)
            var inside = new List<XYZ> { new XYZ(ox + 33.3, oy + 44.4, 0), new XYZ(ox + 71.1, oy + 12.7, 0), new XYZ(ox + 50.0, oy + 50.0, 999) };
            int added = ed.IncorporatePoints(inside, true);
            Check(added == 3 && ed.Mesh.VertexCount == nv + 3, "tres puntos incorporados");
            int c0 = SurfVertexAt(ed.Mesh, ox + 33.3, oy + 44.4);
            Check(c0 >= 0 && Math.Abs(ed.Mesh.Z[c0] - (33.3 + 2 * 44.4)) < 1e-6, "con la cota de la superficie (z = x + 2y): " + (c0 >= 0 ? ed.Mesh.Z[c0].ToString() : ""));
            int c2 = SurfVertexAt(ed.Mesh, ox + 50, oy + 50);
            Check(Math.Abs(ed.Mesh.Z[c2] - 150) < 1e-6, "la cota de la superficie sustituye a la del punto (150)");
            CheckMeshOk(ed.Mesh, "tras incorporar puntos");

            // Con su propia cota
            ed.IncorporatePoints(new List<XYZ> { new XYZ(ox + 20.2, oy + 80.8, 777) }, false);
            int c3 = SurfVertexAt(ed.Mesh, ox + 20.2, oy + 80.8);
            Check(c3 >= 0 && ed.Mesh.Z[c3] == 777, "con su propia cota");

            // Sobre un vértice existente: no se duplica
            int existing = 5;
            int added2 = ed.IncorporatePoints(new List<XYZ> { new XYZ(ed.Mesh.X[existing], ed.Mesh.Y[existing], 1), new XYZ(ed.Mesh.X[existing] + 0.0004, ed.Mesh.Y[existing], 1) }, false);
            Check(added2 == 0, "puntos sobre un vértice (a ≤ 0,001) no se duplican");

            // Sobre una arista: se divide
            int t0 = 0, e0 = 0;
            for (int t = 0; t < ed.Mesh.TriangleCount; t++) if (ed.Mesh.N[3 * t] >= 0) { t0 = t; break; }
            int a = ed.Mesh.V[3 * t0], b = ed.Mesh.V[3 * t0 + 1];
            double mx = (ed.Mesh.X[a] + ed.Mesh.X[b]) / 2, my = (ed.Mesh.Y[a] + ed.Mesh.Y[b]) / 2;
            int tcount = ed.Mesh.TriangleCount;
            ed.IncorporatePoints(new List<XYZ> { new XYZ(mx, my, 5) }, false);
            Check(ed.Mesh.TriangleCount == tcount + 2 && ed.Mesh.Validate().Count == 0, "sobre una arista interior: +2 triángulos");

            // Fuera de la superficie: se une al borde
            double areaBefore = SurfArea(ed.Mesh);
            ed.IncorporatePoints(new List<XYZ> { new XYZ(ox + 120, oy + 50, 10) }, false);
            Check(SurfArea(ed.Mesh) > areaBefore + 100 && ed.Mesh.Validate().Count == 0, "punto exterior: la superficie crece (" + areaBefore.ToString("0") + " -> " + SurfArea(ed.Mesh).ToString("0") + ")");
            CheckMeshOk(ed.Mesh, "tras el punto exterior");

            // Roturas incorporadas
            var ed2 = new MeshEditor(SurfaceBuilder.Build(pts, null).Mesh);
            var line = new List<XYZ> { new XYZ(ox + 10.5, oy + 10.5, 1), new XYZ(ox + 60.5, oy + 30.5, 2), new XYZ(ox + 80.5, oy + 80.5, 3) };
            int addedPts = ed2.IncorporateBreakline(line, false, false, "ROT-NUEVA", 5);
            Check(addedPts == 3 && ed2.Mesh.FlaggedEdgeCount >= 2 && ed2.Mesh.Layers.Any(l => l.Name == "ROT-NUEVA" && l.Color == 5), "rotura incorporada con su capa");
            CheckMeshOk(ed2.Mesh, "tras incorporar la rotura");
            var before = ed2.Mesh.Clone();
            var cross = new List<XYZ> { new XYZ(ox + 10.5, oy + 60.5, 1), new XYZ(ox + 70.5, oy + 10.5, 1) };
            Check(SurfEditThrows(() => ed2.IncorporateBreakline(cross, false, false), "cruzan"), "una rotura que cruza otra: error");
            Check(SurfMeshEquals(ed2.Mesh, before), "sin cambios tras el error (los puntos tampoco quedan)");
            Check(SurfEditThrows(() => ed2.IncorporateBreakline(new List<XYZ> { new XYZ(1, 1, 1) }, false, false), "al menos dos"), "una rotura de un vértice: error");
        }

        /// <summary>T6.8: deshacer y propiedad aleatoria.</summary>
        static void TestSurfaceEditUndoRandom()
        {
            double ox = 330000, oy = 4080000;
            var pts = SurfPlane(120, 81, ox, oy);
            var ed = new MeshEditor(SurfaceBuilder.Build(pts, null).Mesh);

            // Deshacer: la malla vuelve a ser idéntica
            var snap0 = ed.Mesh.Clone();
            ed.IncorporatePoints(new List<XYZ> { new XYZ(ox + 40.1, oy + 40.2, 1) }, true);
            ed.FlipDiagonal(ed.Mesh.V[0], ed.Mesh.V[1] == ed.Mesh.V[0] ? ed.Mesh.V[2] : ed.Mesh.V[1]);
            Check(!SurfMeshEquals(ed.Mesh, snap0), "la edición cambia la malla");
            Check(ed.Undo() && ed.Undo() && SurfMeshEquals(ed.Mesh, snap0), "dos deshacer devuelven la malla original idéntica");

            // Límite de 10 pasos
            ed = new MeshEditor(SurfaceBuilder.Build(pts, null).Mesh);
            for (int k = 0; k < 15; k++) ed.AddToZ(1, null);
            Check(ed.UndoCount == 10, "como máximo 10 pasos para deshacer (" + ed.UndoCount + ")");
            for (int k = 0; k < 10; k++) ed.Undo();
            Check(!ed.Undo(), "después de 10 no hay más");

            // Miles de ediciones aleatorias: siempre malla válida, y las rechazadas no cambian nada
            var rnd = new Random(2024);
            ed = new MeshEditor(SurfaceBuilder.Build(pts, null).Mesh);
            int ok = 0, rejected = 0;
            for (int step = 0; step < 1500; step++)
            {
                var m = ed.Mesh;
                var before = m.Clone();
                int kind = rnd.Next(8);
                try
                {
                    switch (kind)
                    {
                        case 0: case 1:
                            ed.IncorporatePoints(new List<XYZ> { new XYZ(ox + rnd.NextDouble() * 100, oy + rnd.NextDouble() * 100, rnd.NextDouble()) }, true); break;
                        case 2:
                            ed.DeleteVertex(rnd.Next(m.VertexCount)); break;
                        case 3:
                        {
                            int t = rnd.Next(m.TriangleCount);
                            ed.FlipDiagonal(m.V[3 * t], m.V[3 * t + 1]); break;
                        }
                        case 4:
                            ed.InsertLine(rnd.Next(m.VertexCount), rnd.Next(m.VertexCount)); break;
                        case 5:
                            ed.DeleteTriangle(rnd.Next(m.TriangleCount)); break;
                        case 6:
                        {
                            int v = rnd.Next(m.VertexCount);
                            ed.MoveVertex(v, m.X[v] + (rnd.NextDouble() - 0.5), m.Y[v] + (rnd.NextDouble() - 0.5), m.Z[v]); break;
                        }
                        default:
                            ed.AddToZ(0.5, null); break;
                    }
                    ok++;
                }
                catch (SurfaceException)
                {
                    rejected++;
                    if (!SurfMeshEquals(ed.Mesh, before)) { Check(false, "paso " + step + ": una edición rechazada cambió la malla"); return; }
                }
                var errs = ed.Mesh.Validate();
                if (errs.Count > 0) { Check(false, "paso " + step + " (tipo " + kind + "): malla no válida: " + errs[0]); return; }
                if (ed.Mesh.TriangleCount < 20) { ed = new MeshEditor(SurfaceBuilder.Build(pts, null).Mesh); }
            }
            Check(ok > 500 && rejected > 50, "ediciones aplicadas " + ok + " y rechazadas " + rejected);
            Console.WriteLine("       edición aleatoria: " + ok + " ediciones aplicadas y " + rejected + " rechazadas, siempre malla válida");
        }
    }
}
