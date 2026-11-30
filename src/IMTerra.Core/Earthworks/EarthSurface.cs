using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones de la superficie nueva de un movimiento de tierras.</summary>
    public sealed class EarthSurfaceOptions
    {
        /// <summary>Capas de rotura de las líneas dibujadas (nombres de el programa de referencia, §59).</summary>
        public string ExplanadaLayer = "SUP-EXPLANADA", ContactLayer = "SUP-CONTACTOS", InflexionLayer = "SUP-INFLEXION";
        public int ExplanadaColor = 1, ContactColor = 3, InflexionColor = 5;
    }

    /// <summary>Superficie nueva y datos del proceso.</summary>
    public sealed class EarthSurfaceResult
    {
        public TriMesh Mesh;
        /// <summary>Contacto que se ha usado (el anillo que rodea a la explanada) con la cota del terreno.</summary>
        public List<XYZ> Contact;
        /// <summary>Triángulos y vértices del terreno que se han quitado dentro del contacto.</summary>
        public int RemovedTriangles, RemovedVertices;
        /// <summary>Vértices y triángulos nuevos (explanada y taludes).</summary>
        public int NewVertices, NewTriangles;
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Superficie nueva de un movimiento de tierras (spec 043, RF-5): el terreno con el interior del contacto sustituido por la explanada
    /// (a su cota) y los taludes triangulados por facetas, y el exterior <b>sin cambios</b> (todos sus vértices, cotas y triángulos).
    /// El contacto se fuerza como arista en una copia del terreno, se quitan los triángulos y puntos de dentro y el hueco se rellena
    /// con una triangulación restringida (explanada, contacto y líneas de inglete como aristas, para que cada triángulo caiga en
    /// un solo plano del talud).
    /// </summary>
    public static class EarthSurface
    {
        static string Key(double x, double y) { return Math.Round(x * 1e6).ToString() + "," + Math.Round(y * 1e6).ToString(); }

        /// <summary>Verdadero si (x, y) cae dentro de la poligonal (regla par-impar).</summary>
        static bool Inside(IList<XYZ> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].Y > y) != (poly[j].Y > y) && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) inside = !inside;
            return inside;
        }

        /// <summary>Verdadero si (x, y) está a menos de 0,1 mm de algún lado de la poligonal cerrada (la explanada toca al contacto donde el terreno está a su cota).</summary>
        static bool NearRing(IList<XYZ> poly, double x, double y)
        {
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                double t = l2 > 0 ? Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / l2)) : 0;
                double qx = a.X + t * dx, qy = a.Y + t * dy;
                if ((x - qx) * (x - qx) + (y - qy) * (y - qy) < 1e-8) return true;
            }
            return false;
        }

        /// <summary>Una zona modificada: su contorno exterior y los huecos (islas) donde el terreno no cambia.</summary>
        internal sealed class Region
        {
            public List<XYZ> Outer;
            public List<List<XYZ>> Islands = new List<List<XYZ>>();
            public bool Contains(double x, double y)
            {
                if (!Inside(Outer, x, y)) return false;
                foreach (var h in Islands) if (Inside(h, x, y)) return false;
                return true;
            }
        }

        static double RingArea(IList<XYZ> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += p.X * q.Y - q.X * p.Y; }
            return Math.Abs(a) / 2;
        }

        /// <summary>Las zonas que se modifican: el anillo del contacto que rodea a la explanada o, en las variantes, los anillos de tramos de contacto y curva de nivel.</summary>
        static List<Region> FindRegions(TriMesh terrain, EarthContact contact, EarthSurfaceResult res, out bool clip)
        {
            var regions = new List<Region>();
            clip = false;
            bool variant = contact.Mode != EarthMode.Both && !contact.Poly.Inward;
            if (!variant)
            {
                List<XYZ> loop = null; double bestArea = 0;
                foreach (var r in contact.Rings)
                {
                    bool around = true;
                    foreach (var e in contact.Explanada) if (!Inside(r, e.X, e.Y) && !NearRing(r, e.X, e.Y)) { around = false; break; }
                    if (!around) continue;
                    double a = RingArea(r);
                    if (a > bestArea) { bestArea = a; loop = r; }
                }
                if (loop == null) throw new SurfaceException("El contacto no rodea a la explanada: no se puede cambiar la superficie.");
                if (contact.Rings.Count > 1) res.Warnings.Add("Se ignoran " + (contact.Rings.Count - 1) + " anillo(s) de contacto que no rodean a la explanada.");
                if (contact.OpenLines.Count > 0) res.Warnings.Add("El contacto sale de la superficie en " + contact.OpenLines.Count + " tramo(s): se ignoran.");
                regions.Add(new Region { Outer = loop });
                return regions;
            }
            // variantes: la zona modificada la limitan el contacto y la curva de nivel de la cota de la explanada dentro de ella
            clip = true;
            var rings = contact.VariantRings(terrain.ToTin());
            if (rings.Count == 0) throw new SurfaceException("La explanada debe intersectar con la cota: no hay zona que modificar con esta variante.");
            // profundidad de anidamiento: par = zona, impar = hueco de la zona que lo contiene
            var depth = new int[rings.Count];
            var parent = new int[rings.Count];
            for (int i = 0; i < rings.Count; i++)
            {
                parent[i] = -1; double pa = double.MaxValue;
                for (int j = 0; j < rings.Count; j++)
                {
                    if (i == j) continue;
                    var pt = rings[i][0];
                    if (Inside(rings[j], pt.X, pt.Y) && !NearRing(rings[j], pt.X, pt.Y))
                    {
                        depth[i]++;
                        double a = RingArea(rings[j]);
                        if (a < pa) { pa = a; parent[i] = j; }
                    }
                }
            }
            var byRing = new Dictionary<int, Region>();
            for (int i = 0; i < rings.Count; i++)
                if (depth[i] % 2 == 0) { var rg = new Region { Outer = rings[i] }; byRing[i] = rg; regions.Add(rg); }
            for (int i = 0; i < rings.Count; i++)
                if (depth[i] % 2 == 1 && parent[i] >= 0 && byRing.ContainsKey(parent[i])) byRing[parent[i]].Islands.Add(rings[i]);
            return regions;
        }

        internal sealed class Cons { public XYZ A, B; public string Layer; public int Color; }

        /// <summary>
        /// Triangula una zona con inserción incremental de puntos (predicados exactos de <see cref="TriMesh"/>, que aguantan los vértices alineados del
        /// contorno) y fuerza como aristas el contorno, las islas y las líneas de <paramref name="cons"/>; después quita lo que queda fuera de la zona.
        /// </summary>
        static TriMesh Fill(Region rg, List<XYZ> pts, List<Cons> cons, EarthSurfaceOptions opt)
        {
            var b = Bounds2.Of(pts);
            double size = Math.Max(Math.Max(b.Width, b.Height), 1);
            double cx = (b.MinX + b.MaxX) / 2, cy = (b.MinY + b.MaxY) / 2;
            var mesh = TriMesh.FromTriangles(new[] { cx - 20 * size, cx + 20 * size, cx }, new[] { cy - 10 * size, cy - 10 * size, cy + 20 * size }, new double[3], new[] { 0, 1, 2 });
            var id = new Dictionary<string, int>();
            Func<XYZ, int> vertex = p =>
            {
                int v;
                if (id.TryGetValue(Key(p.X, p.Y), out v)) return v;
                bool existing;
                v = mesh.InsertPoint(p.X, p.Y, p.Z, 1e-6, out existing);
                id[Key(p.X, p.Y)] = v;
                return v;
            };
            foreach (var p in pts) vertex(p);
            int layerContact = mesh.LayerIndex(opt.ContactLayer, opt.ContactColor);
            Action<List<XYZ>> ring = r =>
            {
                for (int k = 0; k < r.Count; k++)
                {
                    int u = vertex(r[k]), w = vertex(r[(k + 1) % r.Count]);
                    if (u != w) ConstrainedTriangulator.InsertSegment(mesh, u, w, TriMesh.EdgeBreak, layerContact);
                }
            };
            ring(rg.Outer);
            foreach (var h in rg.Islands) ring(h);
            foreach (var c in cons)
            {
                int u = vertex(c.A), w = vertex(c.B);
                try { if (u != w) ConstrainedTriangulator.InsertSegment(mesh, u, w, TriMesh.EdgeBreak, mesh.LayerIndex(c.Layer, c.Color)); }
                catch (SurfaceException ex) { throw new SurfaceException(ex.Message + " [" + c.Layer + " " + c.A + " -> " + c.B + "]"); }
            }
            var gone = new bool[mesh.TriangleCount];
            for (int t = 0; t < mesh.TriangleCount; t++)
            {
                int p = mesh.V[3 * t], q = mesh.V[3 * t + 1], r2 = mesh.V[3 * t + 2];
                gone[t] = p < 3 || q < 3 || r2 < 3 || !rg.Contains((mesh.X[p] + mesh.X[q] + mesh.X[r2]) / 3, (mesh.Y[p] + mesh.Y[q] + mesh.Y[r2]) / 3);
            }
            mesh.RemoveTriangles(t => gone[t]);
            mesh.RemoveUnusedVertices();
            mesh.PruneEdgeData();
            return mesh;
        }

        /// <summary>Calcula la superficie nueva a partir del terreno y del contacto de los taludes con él.</summary>
        public static EarthSurfaceResult Build(TriMesh terrain, EarthContact contact, EarthSurfaceOptions opt)
        {
            opt = opt ?? new EarthSurfaceOptions();
            if (terrain == null || terrain.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            if (contact == null) throw new SurfaceException("No hay contacto.");
            var res = new EarthSurfaceResult();

            // 1. las zonas que se modifican
            bool clip;
            var regions = FindRegions(terrain, contact, res, out clip);
            res.Contact = regions[0].Outer;

            // lados de la explanada (con los cruces con aristas del TIN) y líneas de inglete; en las variantes, solo lo que cae dentro de la zona
            Func<Region, List<Cons>> constraints = rg =>
            {
                var cons = new List<Cons>();
                var ex = contact.Explanada;
                for (int i = 0; i < ex.Count; i++)
                {
                    var a = ex[i]; var b = ex[(i + 1) % ex.Count];
                    if (clip && !rg.Contains((a.X + b.X) / 2, (a.Y + b.Y) / 2)) continue;
                    cons.Add(new Cons { A = a, B = b, Layer = opt.ExplanadaLayer, Color = opt.ExplanadaColor });
                }
                foreach (var h in contact.Hips)
                {
                    if (clip && !rg.Contains((h[0].X + h[1].X) / 2, (h[0].Y + h[1].Y) / 2)) continue;
                    cons.Add(new Cons { A = h[0], B = h[1], Layer = opt.InflexionLayer, Color = opt.InflexionColor });
                }
                return cons;
            };
            res.Mesh = Replace(terrain, regions, constraints, opt, res);
            res.Contact = regions[0].Outer;
            return res;
        }

        /// <summary>
        /// Sustituye en el terreno cada zona por una triangulación restringida de su contorno, sus islas y las líneas de
        /// <paramref name="constraints"/>; el exterior no cambia (spec 043; lo usa también el relleno a cota de la 047). Los contornos de las
        /// zonas quedan con los vértices que se han insertado de verdad.
        /// </summary>
        internal static TriMesh Replace(TriMesh terrain, List<Region> regions, Func<Region, List<Cons>> constraints, EarthSurfaceOptions opt, EarthSurfaceResult res)
        {
            // 2. los contornos como aristas de una copia del terreno (sin intercambiar diagonales: el exterior no cambia)
            var m = terrain.Clone();
            int layerContact = m.LayerIndex(opt.ContactLayer, opt.ContactColor);
            Func<List<XYZ>, List<XYZ>> force = ring =>
            {
                var ids = new List<int>();
                foreach (var p in ring)
                {
                    bool existing;
                    int v = m.InsertPoint(p.X, p.Y, p.Z, 1e-6, out existing, false);
                    if (ids.Count == 0 || ids[ids.Count - 1] != v) ids.Add(v);
                }
                if (ids.Count > 1 && ids[0] == ids[ids.Count - 1]) ids.RemoveAt(ids.Count - 1);
                for (int k = 0; k < ids.Count; k++)
                    ConstrainedTriangulator.InsertSegment(m, ids[k], ids[(k + 1) % ids.Count], TriMesh.EdgeBreak, layerContact);
                var pts = new List<XYZ>();
                foreach (int v in ids) pts.Add(new XYZ(m.X[v], m.Y[v], m.Z[v]));
                return pts;
            };
            foreach (var rg in regions)
            {
                rg.Outer = force(rg.Outer);
                for (int i = 0; i < rg.Islands.Count; i++) rg.Islands[i] = force(rg.Islands[i]);
            }

            // 3. se quitan los triángulos de dentro (y los puntos que se quedan sin ninguno)
            var inside = new bool[m.TriangleCount];
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                double cx = (m.X[a] + m.X[b] + m.X[c]) / 3, cy = (m.Y[a] + m.Y[b] + m.Y[c]) / 3;
                foreach (var rg in regions) if (rg.Contains(cx, cy)) { inside[t] = true; break; }
            }
            int vBefore = m.VertexCount;
            res.RemovedTriangles = m.RemoveTriangles(t => inside[t]);
            m.RemoveUnusedVertices();
            res.RemovedVertices = vBefore - m.VertexCount;
            var exterior = m;

            // 4. cada zona: triangulación restringida con la explanada, el contorno y los ingletes que caen dentro
            var index = new Dictionary<string, int>();
            var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
            for (int v = 0; v < exterior.VertexCount; v++) { index[Key(exterior.X[v], exterior.Y[v])] = v; xs.Add(exterior.X[v]); ys.Add(exterior.Y[v]); zs.Add(exterior.Z[v]); }
            var tris = new List<int>();
            for (int t = 0; t < exterior.TriangleCount; t++) { tris.Add(exterior.V[3 * t]); tris.Add(exterior.V[3 * t + 1]); tris.Add(exterior.V[3 * t + 2]); }
            var innerMeshes = new List<TriMesh>(); var innerMaps = new List<int[]>();
            foreach (var rg in regions)
            {
                var pts = new List<XYZ>(rg.Outer);
                foreach (var h in rg.Islands) pts.AddRange(h);
                var cons = constraints != null ? constraints(rg) : new List<Cons>();
                foreach (var c in cons) { pts.Add(c.A); pts.Add(c.B); }
                var inner = Fill(rg, pts, cons, opt);
                var map = new int[inner.VertexCount];
                for (int v = 0; v < inner.VertexCount; v++)
                {
                    int exv;
                    if (index.TryGetValue(Key(inner.X[v], inner.Y[v]), out exv)) map[v] = exv;
                    else { map[v] = xs.Count; index[Key(inner.X[v], inner.Y[v])] = xs.Count; xs.Add(inner.X[v]); ys.Add(inner.Y[v]); zs.Add(inner.Z[v]); res.NewVertices++; }
                }
                for (int t = 0; t < inner.TriangleCount; t++) { tris.Add(map[inner.V[3 * t]]); tris.Add(map[inner.V[3 * t + 1]]); tris.Add(map[inner.V[3 * t + 2]]); res.NewTriangles++; }
                innerMeshes.Add(inner); innerMaps.Add(map);
            }

            // 5. la superficie final con las roturas del terreno y las nuevas
            var final = TriMesh.FromTriangles(xs.ToArray(), ys.ToArray(), zs.ToArray(), tris.ToArray());
            foreach (var l in exterior.Layers) final.Layers.Add(new BreakLayer { Name = l.Name, Color = l.Color });
            foreach (var e in exterior.FlaggedEdges())
            {
                final.AddEdgeFlags(e[0], e[1], e[2]);
                int ly = exterior.GetEdgeLayer(e[0], e[1]);
                if (ly >= 0) final.SetEdgeLayer(e[0], e[1], ly);
            }
            for (int k = 0; k < innerMeshes.Count; k++)
            {
                var inner = innerMeshes[k]; var map = innerMaps[k];
                inner.ClearEdgeFlagBits(TriMesh.EdgeContour | TriMesh.EdgeIsland);
                foreach (var e in inner.FlaggedEdges())
                {
                    int a = map[e[0]], b = map[e[1]];
                    final.AddEdgeFlags(a, b, e[2]);
                    int ly = inner.GetEdgeLayer(e[0], e[1]);
                    if (ly >= 0) final.SetEdgeLayer(a, b, final.LayerIndex(inner.Layers[ly].Name, inner.Layers[ly].Color));
                }
            }
            var errs = final.Validate(false);
            if (errs.Count > 0) throw new SurfaceException("La superficie nueva no es consistente: " + errs[0]);
            return final;
        }
    }
}
