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

        /// <summary>Calcula la superficie nueva a partir del terreno y del contacto de los taludes con él.</summary>
        public static EarthSurfaceResult Build(TriMesh terrain, EarthContact contact, EarthSurfaceOptions opt)
        {
            opt = opt ?? new EarthSurfaceOptions();
            if (terrain == null || terrain.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            if (contact == null) throw new SurfaceException("No hay contacto.");
            var res = new EarthSurfaceResult();

            // 1. el anillo del contacto que rodea a la explanada
            List<XYZ> loop = null; double bestArea = 0;
            foreach (var r in contact.Rings)
            {
                bool around = true;
                foreach (var e in contact.Explanada) if (!Inside(r, e.X, e.Y) && !NearRing(r, e.X, e.Y)) { around = false; break; }
                if (!around) continue;
                double a = 0;
                for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += p.X * q.Y - q.X * p.Y; }
                a = Math.Abs(a) / 2;
                if (a > bestArea) { bestArea = a; loop = r; }
            }
            if (loop == null)
            {
                if (contact.OpenLines.Count > 0 && contact.Rings.Count == 0)
                    throw new SurfaceException("Esta variante (solo desmonte o solo terraplén) con una explanada que corta el terreno en parte en desmonte y en parte en terraplén todavía no se puede calcular: use el modo con desmonte y terraplén.");
                throw new SurfaceException("El contacto no rodea a la explanada: no se puede cambiar la superficie.");
            }
            if (contact.Rings.Count > 1) res.Warnings.Add("Se ignoran " + (contact.Rings.Count - 1) + " anillo(s) de contacto que no rodean a la explanada.");
            if (contact.OpenLines.Count > 0) res.Warnings.Add("El contacto sale de la superficie en " + contact.OpenLines.Count + " tramo(s): se ignoran.");
            res.Contact = loop;

            // 2. el contacto como aristas de una copia del terreno
            var m = terrain.Clone();
            int layerContact = m.LayerIndex(opt.ContactLayer, opt.ContactColor);
            var ids = new List<int>();
            foreach (var p in loop)
            {
                bool existing;
                int v = m.InsertPoint(p.X, p.Y, p.Z, 1e-6, out existing, false);   // sin intercambiar diagonales: el exterior no cambia
                if (ids.Count == 0 || ids[ids.Count - 1] != v) ids.Add(v);
            }
            if (ids.Count > 1 && ids[0] == ids[ids.Count - 1]) ids.RemoveAt(ids.Count - 1);
            for (int k = 0; k < ids.Count; k++)
                ConstrainedTriangulator.InsertSegment(m, ids[k], ids[(k + 1) % ids.Count], TriMesh.EdgeBreak, layerContact);
            var loopPts = new List<XYZ>();
            foreach (int v in ids) loopPts.Add(new XYZ(m.X[v], m.Y[v], m.Z[v]));

            // 3. se quitan los triángulos de dentro (y los puntos que se quedan sin ninguno)
            var inside = new bool[m.TriangleCount];
            int nin = 0;
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                inside[t] = Inside(loopPts, (m.X[a] + m.X[b] + m.X[c]) / 3, (m.Y[a] + m.Y[b] + m.Y[c]) / 3);
                if (inside[t]) nin++;
            }
            int vBefore = m.VertexCount;
            res.RemovedTriangles = m.RemoveTriangles(t => inside[t]);
            m.RemoveUnusedVertices();
            res.RemovedVertices = vBefore - m.VertexCount;
            var exterior = m;

            // 4. el interior: triangulación restringida con la explanada, el contacto y los ingletes
            var pts = new List<XYZ>(loopPts);
            foreach (var e in contact.Explanada) pts.Add(e);
            var bl = new List<SurfaceBreakline>();
            var exp = new SurfaceBreakline { Closed = true, Layer = opt.ExplanadaLayer, Color = opt.ExplanadaColor };
            exp.Points.AddRange(contact.Explanada);
            bl.Add(exp);
            foreach (var h in contact.Hips)
            {
                var hl = new SurfaceBreakline { Layer = opt.InflexionLayer, Color = opt.InflexionColor };
                hl.Points.Add(h[0]); hl.Points.Add(h[1]);
                bl.Add(hl);
            }
            var cl = new SurfaceBreakline { Closed = true, Layer = opt.ContactLayer, Color = opt.ContactColor };
            cl.Points.AddRange(loopPts);
            var bo = new SurfaceBuildOptions { Breaklines = bl, Contours = new List<SurfaceBreakline> { cl }, DuplicateTolerance = 1e-6, SnapDistance = 1e-6 };
            var built = SurfaceBuilder.Build(pts, bo);
            var inner = built.Mesh;

            // 5. unión: vértices del terreno exterior + los nuevos del interior (los del contacto ya existen)
            var index = new Dictionary<string, int>();
            var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
            for (int v = 0; v < exterior.VertexCount; v++) { index[Key(exterior.X[v], exterior.Y[v])] = v; xs.Add(exterior.X[v]); ys.Add(exterior.Y[v]); zs.Add(exterior.Z[v]); }
            var map = new int[inner.VertexCount];
            for (int v = 0; v < inner.VertexCount; v++)
            {
                int ex;
                if (index.TryGetValue(Key(inner.X[v], inner.Y[v]), out ex)) map[v] = ex;
                else { map[v] = xs.Count; index[Key(inner.X[v], inner.Y[v])] = xs.Count; xs.Add(inner.X[v]); ys.Add(inner.Y[v]); zs.Add(inner.Z[v]); res.NewVertices++; }
            }
            var tris = new List<int>();
            for (int t = 0; t < exterior.TriangleCount; t++) { tris.Add(exterior.V[3 * t]); tris.Add(exterior.V[3 * t + 1]); tris.Add(exterior.V[3 * t + 2]); }
            for (int t = 0; t < inner.TriangleCount; t++) { tris.Add(map[inner.V[3 * t]]); tris.Add(map[inner.V[3 * t + 1]]); tris.Add(map[inner.V[3 * t + 2]]); res.NewTriangles++; }
            var final = TriMesh.FromTriangles(xs.ToArray(), ys.ToArray(), zs.ToArray(), tris.ToArray());
            foreach (var l in exterior.Layers) final.Layers.Add(new BreakLayer { Name = l.Name, Color = l.Color });
            foreach (var e in exterior.FlaggedEdges())
            {
                final.AddEdgeFlags(e[0], e[1], e[2]);
                int ly = exterior.GetEdgeLayer(e[0], e[1]);
                if (ly >= 0) final.SetEdgeLayer(e[0], e[1], ly);
            }
            inner.ClearEdgeFlagBits(TriMesh.EdgeContour | TriMesh.EdgeIsland);
            foreach (var e in inner.FlaggedEdges())
            {
                int a = map[e[0]], b = map[e[1]];
                final.AddEdgeFlags(a, b, e[2]);
                int ly = inner.GetEdgeLayer(e[0], e[1]);
                if (ly >= 0) final.SetEdgeLayer(a, b, final.LayerIndex(inner.Layers[ly].Name, inner.Layers[ly].Color));
            }
            var errs = final.Validate(false);
            if (errs.Count > 0) throw new SurfaceException("La superficie nueva no es consistente: " + errs[0]);
            res.Mesh = final;
            return res;
        }
    }
}
