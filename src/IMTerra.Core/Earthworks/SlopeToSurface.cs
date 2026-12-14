using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones del talud entre superficies (spec 047, RF-1).</summary>
    public sealed class SlopeToSurfaceOptions
    {
        /// <summary>Taludes generales (horizontal/vertical): <c>Cut</c> = descendente, <c>Fill</c> = ascendente.</summary>
        public SlopePair General = SlopePair.Default;
        /// <summary>Taludes por lado del contorno dibujado (null en un lado = el general).</summary>
        public IList<SlopePair> PerSide;
        /// <summary>Hacia el exterior del contorno (el interior no cambia) en vez de hacia el interior.</summary>
        public bool Outward;
    }

    public sealed class SlopeToSurfaceResult
    {
        public TriMesh Mesh;
        /// <summary>El contorno con la cota del terreno, con un vértice en cada cruce con sus aristas.</summary>
        public List<XYZ> Contact;
        /// <summary>Líneas donde los taludes encuentran la superficie límite (cerradas o abiertas).</summary>
        public List<List<XYZ>> Meetings = new List<List<XYZ>>();
        public List<bool> MeetingClosed = new List<bool>();
        /// <summary>Solo las caras de los taludes, para su volumen; null si no hay.</summary>
        public Tin SlopePart;
        /// <summary>Toda la zona que cambia: taludes y límite.</summary>
        public Tin NewPart;
        /// <summary>Áreas en planta de las dos.</summary>
        public double SlopeArea, NewArea;
        /// <summary>Los techos descendente y ascendente con los que se ha calculado.</summary>
        public SlopeRoof Down, Up;
        /// <summary>El mayor escalón de los techos que se ha resuelto con una cara inclinada (m).</summary>
        public double Step;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Talud entre superficies (spec 047): desde un contorno en el terreno, taludes hasta otra superficie. La superficie nueva es la límite, sin
    /// bajar de lo que permite el talud descendente ni subir de lo que permite el ascendente; reproduce a el programa de referencia (§63). Hacia el interior no
    /// cambia nada fuera del contorno; hacia el exterior no cambia nada dentro y el resultado no se sale del terreno (decisión D-1).
    /// </summary>
    public static class SlopeToSurface
    {
        const double OnLine = 2e-5;

        public static SlopeToSurfaceResult Build(TriMesh terrain, TriMesh limit, IList<XYZ> polygon, SlopeToSurfaceOptions opt)
        {
            if (terrain == null || terrain.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            if (limit == null || limit.TriangleCount == 0) throw new SurfaceException("No hay superficie límite.");
            opt = opt ?? new SlopeToSurfaceOptions();
            EarthPolygon.Create(polygon, 0, opt.General, opt.PerSide);   // valida el contorno
            var tin = terrain.ToTin();
            var drawn = new List<XYZ>(polygon);
            if (drawn.Count > 1 && Math.Abs(drawn[0].X - drawn[drawn.Count - 1].X) < 1e-9 && Math.Abs(drawn[0].Y - drawn[drawn.Count - 1].Y) < 1e-9) drawn.RemoveAt(drawn.Count - 1);

            List<XYZ> dense, full; List<SlopePair> slopes;
            EarthContact.DenseContact(tin, drawn, opt.General, opt.PerSide, out dense, out slopes, out full);
            var poly = EarthPolygon.CreateWithZ(dense, opt.General, slopes, !opt.Outward);
            var box = tin.Bounds;
            var down = SlopeRoof.BuildWith(poly, false, poly.CutSlope, box);
            var up = SlopeRoof.BuildWith(poly, true, poly.FillSlope, box);

            var res = new SlopeToSurfaceResult { Contact = full, Down = down, Up = up };
            var cut = new SurfaceEditOptions { BoundaryAsBreakline = false };
            double contactArea = Math.Abs(RingArea(full));

            // la zona que cambia, sobre los triángulos de la límite
            TriMesh domain;
            List<List<XYZ>> outline = null;
            double wanted;
            try
            {
                if (!opt.Outward)
                {
                    domain = SurfaceClip.Clip(limit, full, false, cut).Mesh;
                    wanted = contactArea;
                }
                else
                {
                    var loops = ContourFinder.Find(terrain);
                    if (loops.Outer.Count != 1) throw new SurfaceException("El terreno tiene varias zonas separadas: no se puede calcular hacia el exterior.");
                    outline = new List<List<XYZ>> { loops.Outer[0] };
                    outline.AddRange(loops.Holes);
                    domain = SurfaceClip.Clip(limit, loops.Outer[0], false, cut).Mesh;
                    foreach (var hole in loops.Holes) domain = SurfaceClip.Clip(domain, hole, true, cut).Mesh;
                    domain = SurfaceClip.Clip(domain, full, true, cut).Mesh;
                    wanted = Math.Abs(RingArea(loops.Outer[0])) - loops.Holes.Sum(h => Math.Abs(RingArea(h))) - contactArea;
                }
            }
            catch (SurfaceException ex)
            {
                throw new SurfaceException("La superficie límite no cubre toda la zona que hay que calcular (" + ex.Message + ")");
            }
            double covered = PlanArea(domain);
            if (covered < wanted - Math.Max(0.01, 1e-6 * wanted))
                throw new SurfaceException("La superficie límite no cubre toda la zona que hay que calcular: faltan " + (wanted - covered).ToString("0.##", CultureInfo.InvariantCulture) + " m². No se crea una superficie incompleta.");

            // el terreno que no cambia, con los vértices del contorno
            TriMesh keep = null;
            try { keep = SurfaceClip.Clip(terrain, full, !opt.Outward, cut).Mesh; }
            catch (SurfaceException ex) { if (!ex.Message.StartsWith("No queda superficie", StringComparison.Ordinal)) throw; }

            var overlay = SurfaceOverlay.Build(domain, down, up);
            res.Warnings.AddRange(overlay.Warnings);
            res.Step = overlay.Step;
            var patch = overlay.Mesh;

            // en el contorno la superficie es el terreno
            for (int v = 0; v < patch.VertexCount; v++)
            {
                double z;
                if (OnRing(full, patch.X[v], patch.Y[v]) && tin.TryGetZ(patch.X[v], patch.Y[v], out z))
                {
                    if (Math.Abs(patch.Z[v] - z) > 0.01)
                        throw new SurfaceException("Los taludes no arrancan del terreno junto a (" + F(patch.X[v]) + "; " + F(patch.Y[v]) + "): simplifique el contorno.");
                    patch.Z[v] = z;
                }
            }

            if (opt.Outward) CheckReachesEdge(patch, overlay.Zones, outline);

            res.Mesh = Join(keep, patch, full);
            Parts(res, patch, overlay.Zones);
            Meetings(res, patch, overlay.Zones);
            return res;
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static double RingArea(IList<XYZ> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += (p.X - r[0].X) * (q.Y - r[0].Y) - (q.X - r[0].X) * (p.Y - r[0].Y); }
            return a / 2;
        }

        static double PlanArea(TriMesh m)
        {
            double a = 0;
            for (int t = 0; t < m.TriangleCount; t++) a += TriangleArea(m, t);
            return a;
        }

        static double TriangleArea(TriMesh m, int t)
        {
            int p = m.V[3 * t], q = m.V[3 * t + 1], r = m.V[3 * t + 2];
            return ((m.X[q] - m.X[p]) * (m.Y[r] - m.Y[p]) - (m.Y[q] - m.Y[p]) * (m.X[r] - m.X[p])) / 2;
        }

        static bool OnRing(IList<XYZ> ring, double x, double y)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % ring.Count];
                // la mayoría de los lados quedan lejos: se descartan por su caja
                if ((x < a.X - OnLine && x < b.X - OnLine) || (x > a.X + OnLine && x > b.X + OnLine) || (y < a.Y - OnLine && y < b.Y - OnLine) || (y > a.Y + OnLine && y > b.Y + OnLine)) continue;
                double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                double t = l2 > 0 ? Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / l2)) : 0;
                double qx = a.X + t * dx - x, qy = a.Y + t * dy - y;
                if (qx * qx + qy * qy <= OnLine * OnLine) return true;
            }
            return false;
        }

        /// <summary>RF-6: si en el borde del terreno la superficie sigue en talud, los taludes no han alcanzado la límite.</summary>
        static void CheckReachesEdge(TriMesh patch, List<SlopeZone> zones, List<List<XYZ>> outline)
        {
            for (int t = 0; t < patch.TriangleCount; t++)
            {
                if (zones[t] == SlopeZone.Limit) continue;
                for (int i = 0; i < 3; i++)
                {
                    if (patch.N[3 * t + i] >= 0) continue;
                    int a = patch.V[3 * t + i], b = patch.V[3 * t + (i + 1) % 3];
                    double mx = (patch.X[a] + patch.X[b]) / 2, my = (patch.Y[a] + patch.Y[b]) / 2;
                    if (Math.Abs(patch.X[a] - patch.X[b]) + Math.Abs(patch.Y[a] - patch.Y[b]) < 0.01) continue;
                    if (outline.Any(r => OnRing(r, mx, my) && OnRing(r, patch.X[a], patch.Y[a]) && OnRing(r, patch.X[b], patch.Y[b])))
                        throw new SurfaceException("El talud llega al borde del terreno sin alcanzar la superficie límite, junto a (" + F(mx) + "; " + F(my) + "). No se crea una superficie incompleta.");
                }
            }
        }

        /// <summary>
        /// Une el terreno que se conserva con la zona nueva: suelda los vértices, reparte a los dos lados del contorno los vértices de ambos y
        /// conserva las roturas del terreno; el contorno queda como rotura.
        /// </summary>
        static TriMesh Join(TriMesh keep, TriMesh patch, List<XYZ> contact)
        {
            var o = new EarthSurfaceOptions();
            double ox = contact[0].X, oy = contact[0].Y;
            var parts = keep != null ? new[] { keep, patch } : new[] { patch };
            double length = 0; int sides = 0;
            foreach (var m in parts)
                for (int t = 0; t < m.TriangleCount; t++)
                {
                    int a = m.V[3 * t], b = m.V[3 * t + 1];
                    length += Math.Abs(m.X[a] - m.X[b]) + Math.Abs(m.Y[a] - m.Y[b]); sides++;
                }
            var points = new SurfaceOverlay.Points(Math.Max(1, length / Math.Max(1, sides)));
            var rings = new List<List<int>>();
            double area = 0;
            foreach (var m in parts)
            {
                var id = new int[m.VertexCount];
                for (int v = 0; v < m.VertexCount; v++)
                {
                    double px = m.X[v] - ox, py = m.Y[v] - oy;
                    // en el contorno los dos lados pueden diferir en la precisión del recorte
                    int near = m == patch && OnRing(contact, m.X[v], m.Y[v]) ? points.Find(px, py, 2 * OnLine) : -1;
                    id[v] = near >= 0 ? near : points.Add(px, py, m.Z[v]);
                }
                for (int t = 0; t < m.TriangleCount; t++)
                {
                    var ring = new List<int>(3);
                    for (int i = 0; i < 3; i++) if (!ring.Contains(id[m.V[3 * t + i]])) ring.Add(id[m.V[3 * t + i]]);
                    if (ring.Count == 3) rings.Add(ring);
                    area += TriangleArea(m, t);
                }
            }
            var tris = new List<int>();
            double built = 0;
            foreach (var ring in rings)
                foreach (var t in SurfaceOverlay.Triangulate(points, SurfaceOverlay.Conform(points, ring)))
                {
                    tris.Add(t[0]); tris.Add(t[1]); tris.Add(t[2]);
                    built += ((points.X[t[1]] - points.X[t[0]]) * (points.Y[t[2]] - points.Y[t[0]]) - (points.Y[t[1]] - points.Y[t[0]]) * (points.X[t[2]] - points.X[t[0]])) / 2;
                }
            if (Math.Abs(built - area) > 1e-6 * area + 0.01)
                throw new SurfaceException("No se ha podido unir la zona nueva con el terreno: simplifique el contorno.");

            var map = new int[points.X.Count];
            for (int k = 0; k < map.Length; k++) map[k] = -1;
            var x = new List<double>(); var y = new List<double>(); var z = new List<double>();
            for (int k = 0; k < tris.Count; k++)
            {
                int v = tris[k];
                if (map[v] < 0) { map[v] = x.Count; x.Add(points.X[v] + ox); y.Add(points.Y[v] + oy); z.Add(points.Z[v]); }
                tris[k] = map[v];
            }
            var final = TriMesh.FromTriangles(x.ToArray(), y.ToArray(), z.ToArray(), tris.ToArray());
            var errs = final.Validate(false, true);
            if (errs.Count > 0) throw new SurfaceException("La superficie nueva no es consistente: " + errs[0]);

            if (keep != null)
            {
                foreach (var l in keep.Layers) final.Layers.Add(new BreakLayer { Name = l.Name, Color = l.Color });
                foreach (var e in keep.FlaggedEdges())
                {
                    int pa = points.Find(keep.X[e[0]] - ox, keep.Y[e[0]] - oy), pb = points.Find(keep.X[e[1]] - ox, keep.Y[e[1]] - oy);
                    if (pa < 0 || pb < 0) continue;
                    int ly = keep.GetEdgeLayer(e[0], e[1]);
                    // una rotura partida por un vértice del contorno sigue siéndolo en sus dos trozos
                    var chain = SurfaceOverlay.Conform(points, new List<int> { pa, pb }).Where(k => map[k] >= 0).ToList();
                    for (int s = 0; s + 1 < chain.Count; s++)
                    {
                        int a = map[chain[s]], b = map[chain[s + 1]], t, i;
                        if (!(final.FindEdge(a, b, out t, out i) || final.FindEdge(b, a, out t, out i))) continue;
                        final.AddEdgeFlags(a, b, e[2]);
                        if (ly >= 0) final.SetEdgeLayer(a, b, ly);
                    }
                }
            }
            int layer = final.LayerIndex(o.ContactLayer, o.ContactColor);
            var on = new bool[final.VertexCount];
            for (int v = 0; v < final.VertexCount; v++) on[v] = OnRing(contact, final.X[v], final.Y[v]);
            for (int t = 0; t < final.TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                {
                    int a = final.V[3 * t + i], b = final.V[3 * t + (i + 1) % 3];
                    if (!on[a] || !on[b] || !OnRing(contact, (final.X[a] + final.X[b]) / 2, (final.Y[a] + final.Y[b]) / 2)) continue;
                    final.AddEdgeFlags(a, b, TriMesh.EdgeBreak);
                    final.SetEdgeLayer(a, b, layer);
                }
            return final;
        }

        static void Parts(SlopeToSurfaceResult res, TriMesh patch, List<SlopeZone> zones)
        {
            res.NewPart = patch.ToTin();
            res.NewArea = PlanArea(patch);
            var slope = new List<int>();
            for (int t = 0; t < patch.TriangleCount; t++)
                if (zones[t] != SlopeZone.Limit) { slope.Add(patch.V[3 * t]); slope.Add(patch.V[3 * t + 1]); slope.Add(patch.V[3 * t + 2]); res.SlopeArea += TriangleArea(patch, t); }
            if (slope.Count > 0)
                res.SlopePart = new Tin((double[])res.NewPart.X.Clone(), (double[])res.NewPart.Y.Clone(), (double[])res.NewPart.Z.Clone(), slope.ToArray());
        }

        /// <summary>Las líneas de encuentro: las aristas entre un trozo de talud y uno de límite.</summary>
        static void Meetings(SlopeToSurfaceResult res, TriMesh patch, List<SlopeZone> zones)
        {
            var segs = new List<EarthContact.Seg>();
            for (int t = 0; t < patch.TriangleCount; t++)
            {
                if (zones[t] == SlopeZone.Limit) continue;
                for (int i = 0; i < 3; i++)
                {
                    int s = patch.N[3 * t + i];
                    if (s < 0 || zones[s] != SlopeZone.Limit) continue;
                    int a = patch.V[3 * t + i], b = patch.V[3 * t + (i + 1) % 3];
                    segs.Add(new EarthContact.Seg { X1 = patch.X[a], Y1 = patch.Y[a], Z1 = patch.Z[a], X2 = patch.X[b], Y2 = patch.Y[b], Z2 = patch.Z[b] });
                }
            }
            if (segs.Count == 0) return;
            List<List<XYZ>> rings, opens;
            EarthContact.ChainLines(segs, out rings, out opens);
            foreach (var r in rings) { res.Meetings.Add(r); res.MeetingClosed.Add(true); }
            foreach (var r in opens) { res.Meetings.Add(r); res.MeetingClosed.Add(false); }
        }
    }
}
