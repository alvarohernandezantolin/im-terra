using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones del dibujo de la comparación de superficies (spec 042, RF-8).</summary>
    public sealed class CompareDrawOptions
    {
        /// <summary>Matriz, guitarra y capas de los transversales (las de <c>ITTRADIBUJAR</c>).</summary>
        public CrossDrawOptions Draw = new CrossDrawOptions();
        /// <summary>Índice de la superficie de referencia (la que da la guitarra y contra la que se rellena).</summary>
        public int Reference;
        /// <summary>Rellenar de desmonte y terraplén cada comparada frente a la referencia.</summary>
        public bool Fill = true;
        public bool Legend = true;
        /// <summary>Colores de los rellenos: los de la cubicación por perfiles (036): desmonte 1 (rojo) y terraplén 3 (verde).</summary>
        public int CutColor = 1, FillColor = 3;
        /// <summary>Dibuja el relleno solo de estas superficies comparadas (por índice); null = todas.</summary>
        public ISet<int> FillOnly;
        public string Title = "Comparación de superficies";
        /// <summary>Cada región de relleno de menos de esta superficie (m²) no se dibuja.</summary>
        public double MinRegionArea = 0.01;
    }

    /// <summary>Región entre dos perfiles: desmonte (la comparada por debajo de la referencia) o terraplén (por encima).</summary>
    public sealed class CompareRegion
    {
        public bool Fill;
        /// <summary>Contorno cerrado (distancia al eje, cota).</summary>
        public List<double[]> Polygon = new List<double[]>();
        public double Area;
    }

    /// <summary>
    /// Plan de dibujo de varias superficies superpuestas en cada transversal (spec 042, RF-8; observado en «Dibujar en Fases», <c>Funciones_probadas.md</c> §58):
    /// la matriz y la guitarra de la superficie de referencia, y por cada superficie una polilínea en la capa con su nombre y su color con su <c>Zt=</c>;
    /// además el relleno de desmonte y terraplén entre cada comparada y la referencia, y la leyenda.
    /// </summary>
    public static class CompareDraw
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Regiones de desmonte y terraplén entre la referencia <paramref name="a"/> y la comparada <paramref name="b"/> en su tramo común.</summary>
        public static List<CompareRegion> Regions(IList<TraPoint> a, IList<TraPoint> b, double minArea = 0)
        {
            var res = new List<CompareRegion>();
            var pa = a.OrderBy(t => t.Offset).ToList(); var pb = b.OrderBy(t => t.Offset).ToList();
            if (pa.Count < 2 || pb.Count < 2) return res;
            double lo = Math.Max(pa[0].Offset, pb[0].Offset), hi = Math.Min(pa[pa.Count - 1].Offset, pb[pb.Count - 1].Offset);
            if (!(hi - lo > 1e-9)) return res;
            var xs = new SortedSet<double> { lo, hi };
            foreach (var t in pa) if (t.Offset > lo && t.Offset < hi) xs.Add(Math.Round(t.Offset, 9));
            foreach (var t in pb) if (t.Offset > lo && t.Offset < hi) xs.Add(Math.Round(t.Offset, 9));
            var X = new List<double>(); var ZA = new List<double>(); var ZB = new List<double>();
            double px = 0, pda = 0, pdb = 0; bool first = true;
            foreach (double x in xs)
            {
                double za = Z(pa, x), zb = Z(pb, x);
                if (!first && ((pdb - pda) * (zb - za) < 0))
                {
                    // cruce: punto donde las dos cotas coinciden
                    double d0 = pdb - pda, d1 = zb - za, u = d0 / (d0 - d1);
                    double cx = px + u * (x - px), cz = pda + u * (za - pda);
                    X.Add(cx); ZA.Add(cz); ZB.Add(cz);
                }
                X.Add(x); ZA.Add(za); ZB.Add(zb);
                px = x; pda = za; pdb = zb; first = false;
            }
            const double Eps = 1e-9;
            int i = 0, n = X.Count;
            while (i < n - 1)
            {
                double d = (ZB[i] - ZA[i]) + (ZB[i + 1] - ZA[i + 1]);
                if (Math.Abs(d) < Eps) { i++; continue; }
                bool fill = d > 0;
                int j = i;
                while (j < n - 1 && Math.Abs((ZB[j] - ZA[j]) + (ZB[j + 1] - ZA[j + 1])) >= Eps && (((ZB[j] - ZA[j]) + (ZB[j + 1] - ZA[j + 1])) > 0) == fill) j++;
                var reg = new CompareRegion { Fill = fill };
                for (int k = i; k <= j; k++) reg.Polygon.Add(new[] { X[k], ZA[k] });
                for (int k = j; k >= i; k--) reg.Polygon.Add(new[] { X[k], ZB[k] });
                double area = 0;
                for (int k = i; k < j; k++) area += Math.Abs(((ZB[k] - ZA[k]) + (ZB[k + 1] - ZA[k + 1])) / 2 * (X[k + 1] - X[k]));
                reg.Area = area;
                if (area > minArea) res.Add(reg);
                i = j;
            }
            return res;
        }

        static double Z(List<TraPoint> p, double x)
        {
            if (x <= p[0].Offset) return p[0].Elevation;
            if (x >= p[p.Count - 1].Offset) return p[p.Count - 1].Elevation;
            int k = 0;
            while (k < p.Count - 2 && p[k + 1].Offset < x) k++;
            double u = p[k + 1].Offset - p[k].Offset;
            return u < 1e-12 ? p[k + 1].Elevation : p[k].Elevation + (p[k + 1].Elevation - p[k].Elevation) * (x - p[k].Offset) / u;
        }

        /// <summary>Plan de dibujo de todos los perfiles de <paramref name="s"/> (los de la referencia que tienen todas las superficies).</summary>
        public static DrawPlan Build(CompareSample s, IList<int> colors, CompareDrawOptions o, XYZ origin)
        {
            if (s == null || s.Surfaces.Count == 0) throw new ArgumentException("No hay superficies que dibujar.");
            if (colors == null || colors.Count != s.Surfaces.Count) throw new ArgumentException("Cada superficie necesita su color.");
            o = o ?? new CompareDrawOptions();
            if (o.Reference < 0 || o.Reference >= s.Surfaces.Count) throw new ArgumentException("La superficie de referencia no existe.");
            var re = s.Surfaces[o.Reference];
            var dop = CloneOptions(o.Draw);
            dop.ShowTerrainElevation = false;   // cada superficie lleva su propio «Zt=»
            var plan = CrossDrawer.Build(re.Doc, dop, origin, o.Title);
            var L = CrossLayout.Build(re.Doc, dop, origin);
            string lTer = CrossDrawer.Layer(dop, "TERRENO");
            // la polilínea del terreno de la referencia pasa a su capa y a su color
            foreach (var it in plan.Items)
                if (it.Kind == DrawKind.Polyline && it.Layer == lTer) { it.Layer = re.Name; it.Color = colors[o.Reference]; }
            double h = dop.TextHeight, k = dop.VScale > 0 ? dop.HScale / dop.VScale : 1;
            string style = string.IsNullOrWhiteSpace(dop.TextStyle) ? "Standard" : dop.TextStyle;
            foreach (var c in L.Cells)
            {
                var rp = c.Profile.Points.OrderBy(t => t.Offset).ToList();
                if (rp.Count == 0) continue;
                double zE = CrossDrawer.ElevationAt(rp, 0), yE = c.Top - CrossDrawer.AxisBelowTop;
                Func<double, double, XYZ> map = (x, z) => new XYZ(c.AxisX + x, yE + (z - zE) * k, 0);
                int start = plan.Items.Count;
                for (int i = 0; i < s.Surfaces.Count; i++)
                {
                    var prof = s.Surfaces[i].Doc.Profiles.FirstOrDefault(p => Math.Abs(p.Pk - c.Profile.Pk) <= 1e-3);
                    if (prof == null || prof.Points.Count == 0) continue;
                    var pts = prof.Points.OrderBy(t => t.Offset).ToList();
                    if (i != o.Reference) plan.Add(DrawPrim.Polyline(s.Surfaces[i].Name, pts.Select(t => map(t.Offset, t.Elevation)), false, colors[i]));
                    double zt = CrossDrawer.ElevationAt(pts, 0);
                    // «Zt=» de cada superficie en su color, apilados sobre la línea del eje
                    plan.Add(DrawPrim.TextAt(s.Surfaces[i].Name, dop.TerrainPrefix + CrossDrawer.F(zt, dop.TerrainDecimals >= 0 ? dop.TerrainDecimals : dop.TextDecimals),
                        new XYZ(c.AxisX - 7.9166, yE + 2.0 + i * 1.5 * h, 0), new XYZ(0, 0, 0), h, 0, 0, 0, style, colors[i]));
                    if (o.Fill && i != o.Reference && (o.FillOnly == null || o.FillOnly.Contains(i)))
                        foreach (var reg in Regions(rp, pts, o.MinRegionArea))
                            plan.Add(new DrawPrim { Kind = DrawKind.Hatch, Layer = FillLayer(dop, reg.Fill), Color = reg.Fill ? o.FillColor : o.CutColor, Closed = true, Points = reg.Polygon.Select(q => map(q[0], q[1])).ToList() });
                }
                for (int q = start; q < plan.Items.Count; q++) plan.Items[q].ProfileNumber = c.Number;
            }
            if (o.Legend) AddLegend(plan, s, colors, o, dop, origin, style, h);
            return plan;
        }

        /// <summary>Capas de los rellenos: <c>PERTRAN-DESMONTE</c> y <c>PERTRAN-TERRAPLEN</c> (con el prefijo de las opciones).</summary>
        public static string FillLayer(CrossDrawOptions o, bool fill) { return CrossDrawer.Layer(o, fill ? "TERRAPLEN" : "DESMONTE"); }

        static void AddLegend(DrawPlan plan, CompareSample s, IList<int> colors, CompareDrawOptions o, CrossDrawOptions dop, XYZ origin, string style, double h)
        {
            string lTxt = CrossDrawer.Layer(dop, "TEXTO");
            double y = origin.Y - 3 * h;
            for (int i = 0; i < s.Surfaces.Count; i++)
            {
                double yy = y - i * 2 * h;
                plan.Add(DrawPrim.Line(s.Surfaces[i].Name, new XYZ(origin.X, yy, 0), new XYZ(origin.X + 6 * h, yy, 0), colors[i]));
                plan.Add(DrawPrim.TextAt(lTxt, s.Surfaces[i].Name + (i == o.Reference ? " (referencia)" : ""), new XYZ(origin.X + 7 * h, yy, 0), new XYZ(origin.X + 7 * h, yy, 0), h, 0, 0, 2, style, 7));
            }
            if (o.Fill && s.Surfaces.Count > 1)
            {
                double yy = y - s.Surfaces.Count * 2 * h;
                plan.Add(new DrawPrim { Kind = DrawKind.Hatch, Layer = FillLayer(dop, false), Color = o.CutColor, Closed = true, Points = Box(origin.X, yy - h / 2, 6 * h, h) });
                plan.Add(DrawPrim.TextAt(lTxt, "Desmonte", new XYZ(origin.X + 7 * h, yy, 0), new XYZ(origin.X + 7 * h, yy, 0), h, 0, 0, 2, style, 7));
                yy -= 2 * h;
                plan.Add(new DrawPrim { Kind = DrawKind.Hatch, Layer = FillLayer(dop, true), Color = o.FillColor, Closed = true, Points = Box(origin.X, yy - h / 2, 6 * h, h) });
                plan.Add(DrawPrim.TextAt(lTxt, "Terraplén", new XYZ(origin.X + 7 * h, yy, 0), new XYZ(origin.X + 7 * h, yy, 0), h, 0, 0, 2, style, 7));
            }
        }

        static List<XYZ> Box(double x, double y, double w, double hh)
        {
            return new List<XYZ> { new XYZ(x, y, 0), new XYZ(x + w, y, 0), new XYZ(x + w, y + hh, 0), new XYZ(x, y + hh, 0) };
        }

        static CrossDrawOptions CloneOptions(CrossDrawOptions o)
        {
            return (CrossDrawOptions)typeof(CrossDrawOptions).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(o ?? new CrossDrawOptions(), null);
        }
    }
}
