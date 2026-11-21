using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Un punto de observación del mapa de visibilidad.</summary>
    public sealed class ViewshedObserver
    {
        public double X, Y;
        /// <summary>Altura del ojo sobre el terreno del píxel del observador (m).</summary>
        public double Height = 2;
        public ViewshedObserver() { }
        public ViewshedObserver(double x, double y, double height) { X = x; Y = y; Height = height; }
    }

    /// <summary>Opciones del mapa de visibilidad (spec 023, RF-8).</summary>
    public sealed class ViewshedOptions
    {
        public readonly List<ViewshedObserver> Observers = new List<ViewshedObserver>();
        /// <summary>Distancia máxima de observación (m) entre centros de píxel; 0 o menos = sin límite.</summary>
        public double MaxDistance = 0;
        /// <summary>Altura de los objetos que se miran sobre el terreno (m); 0 como en el programa de referencia.</summary>
        public double TargetHeight = 0;
    }

    /// <summary>Resultado del mapa de visibilidad.</summary>
    public sealed class ViewshedResult
    {
        public int Cols, Rows;
        /// <summary>Visible desde al menos un observador (en el mismo orden que <see cref="GridDem.Data"/>); el sin dato es oculto.</summary>
        public bool[] Visible;
        public int VisibleCount, HiddenCount, NoDataCount;
        /// <summary>Superficie visible y oculta (m²) de los píxeles con dato.</summary>
        public double VisibleArea, HiddenArea;
        public double VisiblePercent => VisibleCount + HiddenCount == 0 ? 0 : 100.0 * VisibleCount / (VisibleCount + HiddenCount);
    }

    /// <summary>
    /// Mapa de visibilidad (spec 023, RF-8) sobre un ráster de cotas. Reproduce el algoritmo del <c>gdal_viewshed</c> de GDAL que usa el programa de referencia
    /// ([APP] §27): los píxeles se recorren en anillos (distancia de Chebyshev) alrededor del observador y la pendiente del horizonte
    /// de cada píxel se interpola entre los dos píxeles del anillo interior que atraviesa la visual (Wang, Robinson y White, 2000; «XDraw»).
    /// Un píxel es visible si la pendiente hacia su cota (distancia <b>de Chebyshev</b> en m; con la euclídea quedan tres píxeles distintos de
    /// el programa de referencia en la prueba) es mayor o igual que la del horizonte. El ojo está a <c>Height</c> sobre el terreno del píxel que contiene al
    /// observador; no se aplica curvatura terrestre ni refracción. Con varios observadores el resultado es la unión.
    /// Coincide al 100 % con <c>gdal_viewshed</c> (GDAL 3.10) y con los 5 650 píxeles válidos de la prueba de el programa de referencia.
    /// </summary>
    public static class Viewshed
    {
        public static ViewshedResult Compute(GridDem g, ViewshedOptions o)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            if (o == null) throw new ArgumentNullException(nameof(o));
            if (o.Observers.Count == 0) throw new ArgumentException("Falta al menos un punto de observación.");
            int nc = g.Cols, nr = g.Rows;
            var res = new ViewshedResult { Cols = nc, Rows = nr, Visible = new bool[nc * nr] };
            var hor = new double[nc * nr];
            var one = new bool[nc * nr];
            foreach (var ob in o.Observers)
            {
                Array.Clear(one, 0, one.Length);
                Single(g, ob, o, hor, one);
                for (int i = 0; i < one.Length; i++) if (one[i]) res.Visible[i] = true;
            }
            double cell = Math.Abs(g.Dx * g.Dy);
            for (int i = 0; i < res.Visible.Length; i++)
            {
                if (float.IsNaN(g.Data[i])) { res.NoDataCount++; continue; }
                if (res.Visible[i]) res.VisibleCount++; else res.HiddenCount++;
            }
            res.VisibleArea = res.VisibleCount * cell; res.HiddenArea = res.HiddenCount * cell;
            return res;
        }

        /// <summary>
        /// Visibilidad sobre cualquier superficie: una malla se usa tal cual; un TIN se rasteriza antes con píxeles de <paramref name="pixel"/> m
        /// (como hace el programa de referencia, D-A y D-I) y el ráster resultante se devuelve en <paramref name="raster"/>.
        /// </summary>
        public static ViewshedResult Compute(ISurface s, ViewshedOptions o, double pixel, out GridDem raster)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (s is GridDem g) { raster = g; return Compute(g, o); }
            if (s is Tin t) { raster = TinRaster.Build(t, pixel, TinRaster.DefaultMaxPixels, out _); return Compute(raster, o); }
            throw new NotSupportedException("Superficie no admitida para la visibilidad.");
        }

        static void Single(GridDem g, ViewshedObserver ob, ViewshedOptions o, double[] hor, bool[] vis)
        {
            int nc = g.Cols, nr = g.Rows;
            int oc = (int)Math.Floor((ob.X - g.X0) / g.Dx), orow = (int)Math.Floor((g.Y0 - ob.Y) / g.Dy);
            if (oc < 0 || orow < 0 || oc >= nc || orow >= nr) throw new ArgumentException("El punto de observación (" + ob.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ", " + ob.Y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ") queda fuera de la superficie.");
            float ground = g.Data[orow * nc + oc];
            if (float.IsNaN(ground)) throw new ArgumentException("El punto de observación queda sobre un hueco de la superficie (sin cota).");
            double z0 = ground + ob.Height;
            double dx = Math.Abs(g.Dx), dy = Math.Abs(g.Dy);
            double md = o.MaxDistance;
            int maxRing = Math.Max(nc, nr);
            if (md > 0) maxRing = Math.Min(maxRing, (int)Math.Ceiling(md / Math.Min(dx, dy)) + 1);
            vis[orow * nc + oc] = true;
            hor[orow * nc + oc] = double.NegativeInfinity;
            for (int ring = 1; ring <= maxRing; ring++)
            {
                int ya = orow - ring, yb = orow + ring, xa = oc - ring, xb = oc + ring;
                if (ya < 0 && yb >= nr && xa < 0 && xb >= nc) break;
                // filas superior e inferior completas, columnas laterales sin las esquinas
                for (int sidePass = 0; sidePass < 4; sidePass++)
                {
                    int r0, r1, c0, c1;
                    if (sidePass == 0) { r0 = r1 = ya; c0 = xa; c1 = xb; }
                    else if (sidePass == 1) { r0 = r1 = yb; c0 = xa; c1 = xb; }
                    else if (sidePass == 2) { r0 = ya + 1; r1 = yb - 1; c0 = c1 = xa; }
                    else { r0 = ya + 1; r1 = yb - 1; c0 = c1 = xb; }
                    for (int r = Math.Max(r0, 0); r <= Math.Min(r1, nr - 1); r++)
                        for (int c = Math.Max(c0, 0); c <= Math.Min(c1, nc - 1); c++)
                            Cell(g, o, hor, vis, orow, oc, r, c, z0, dx, dy, md);
                }
            }
        }

        static void Cell(GridDem g, ViewshedOptions o, double[] hor, bool[] vis, int orow, int oc, int r, int c, double z0, double dxm, double dym, double md)
        {
            int nc = g.Cols, nr = g.Rows;
            int ix = c - oc, iy = r - orow;
            double hi;
            if (Math.Abs(iy) >= Math.Abs(ix))
            {
                int ry = iy - Math.Sign(iy);
                double xf = ix * (double)(Math.Abs(iy) - 1) / Math.Abs(iy);
                hi = Interp(hor, nc, nr, orow, oc, ry, xf, true);
            }
            else
            {
                int cx = ix - Math.Sign(ix);
                double yf = iy * (double)(Math.Abs(ix) - 1) / Math.Abs(ix);
                hi = Interp(hor, nc, nr, orow, oc, cx, yf, false);
            }
            float z = g.Data[r * nc + c];
            int k = r * nc + c;
            if (float.IsNaN(z)) { hor[k] = hi; return; }
            double dist = Math.Max(Math.Abs(ix) * dxm, Math.Abs(iy) * dym);
            double s = (z + o.TargetHeight - z0) / dist;
            if (md > 0)
            {
                double eu = Math.Sqrt((ix * dxm) * (ix * dxm) + (iy * dym) * (iy * dym));
                vis[k] = s >= hi && eu <= md;
            }
            else vis[k] = s >= hi;
            hor[k] = s > hi ? s : hi;
        }

        /// <summary>
        /// Horizonte interpolado en el anillo interior: <paramref name="fixedIdx"/> es la fila (o la columna) fija y
        /// <paramref name="along"/> la posición fraccionaria (relativa al observador) en el otro eje.
        /// </summary>
        static double Interp(double[] hor, int nc, int nr, int orow, int oc, int fixedIdx, double along, bool rowFixed)
        {
            int a0 = (int)Math.Floor(along);
            double t = along - a0;
            double sum = 0, ws = 0;
            for (int j = 0; j < 2; j++)
            {
                int a = a0 + j;
                double w = j == 0 ? 1 - t : t;
                if (j == 1 && t <= 1e-12) break;
                int rr, cc;
                if (rowFixed) { rr = orow + fixedIdx; cc = oc + a; } else { rr = orow + a; cc = oc + fixedIdx; }
                if (t <= 1e-12) { w = 1; a = (int)Math.Round(along); if (rowFixed) cc = oc + a; else rr = orow + a; }
                if (rr < 0 || cc < 0 || rr >= nr || cc >= nc) continue;
                double hv = hor[rr * nc + cc];
                sum += w * hv; ws += w;
            }
            return ws > 0 ? sum / ws : double.NegativeInfinity;
        }
    }
}
