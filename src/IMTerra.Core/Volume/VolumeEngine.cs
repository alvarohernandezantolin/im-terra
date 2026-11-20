using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>Cubicación entre dos superficies: por mallas (como el programa de referencia) o por triangulación exacta.</summary>
    public static class VolumeEngine
    {
        static bool Near(double u, double v, double scale) => Math.Abs(u - v) <= 1e-9 * Math.Max(1.0, scale);

        /// <summary>
        /// Dos mallas con la misma celda cuyos nodos coinciden (el origen de una cae sobre un nodo de la otra): la columna
        /// <c>c</c> de <paramref name="a"/> es la <c>c - dc</c> de <paramref name="b"/>, y la fila <c>r</c>, la <c>r - dr</c>.
        /// Con la misma cuadrícula, <c>dc = dr = 0</c>.
        /// </summary>
        public static bool TryAlign(GridDem a, GridDem b, out int dc, out int dr)
        {
            dc = dr = 0;
            if (a == null || b == null) return false;
            if (!Near(a.Dx, b.Dx, a.Dx) || !Near(a.Dy, b.Dy, a.Dy)) return false;
            double fc = (b.X0 - a.X0) / a.Dx, fr = (a.Y0 - b.Y0) / a.Dy;
            double rc = Math.Round(fc), rr = Math.Round(fr);
            if (Math.Abs(fc - rc) > 1e-6 || Math.Abs(fr - rr) > 1e-6) return false;
            if (Math.Abs(rc) > int.MaxValue / 2 || Math.Abs(rr) > int.MaxValue / 2) return false;
            dc = (int)rc; dr = (int)rr;
            return true;
        }

        /// <summary>Rango [c0, c1) de columnas y [r0, r1) de filas de <paramref name="a"/> que también existen en <paramref name="b"/>.</summary>
        static void OverlapRange(GridDem a, GridDem b, int dc, int dr, out int c0, out int c1, out int r0, out int r1)
        {
            c0 = Math.Max(0, dc); c1 = Math.Min(a.Cols, b.Cols + dc);
            r0 = Math.Max(0, dr); r1 = Math.Min(a.Rows, b.Rows + dr);
        }

        /// <summary>
        /// Extensión útil de una superficie para cubicar: la de sus nodos. En una malla, desde el primer hasta el último
        /// centro de celda (media celda por dentro de su borde); en una triangulación, su envolvente.
        /// </summary>
        public static Bounds2 NodeBounds(ISurface s)
        {
            var g = s as GridDem;
            if (g == null) return s.Bounds;
            return new Bounds2 { MinX = g.CellX(0), MaxX = g.CellX(g.Cols - 1), MinY = g.CellY(g.Rows - 1), MaxY = g.CellY(0) };
        }

        static Bounds2 CommonZone(ISurface a, ISurface b)
        {
            var p = NodeBounds(a); var q = NodeBounds(b);
            var z = new Bounds2
            {
                MinX = Math.Max(p.MinX, q.MinX), MaxX = Math.Min(p.MaxX, q.MaxX),
                MinY = Math.Max(p.MinY, q.MinY), MaxY = Math.Min(p.MaxY, q.MaxY)
            };
            if (!(z.MaxX > z.MinX) || !(z.MaxY > z.MinY))
                throw new VolumeException("Las superficies no tienen zona común: sus extensiones no se solapan.");
            return z;
        }

        static void CheckSurfaces(ISurface a, ISurface b)
        {
            if (a == null || b == null) throw new VolumeException("Faltan superficies: hay que indicar las dos.");
            if (ReferenceEquals(a, b) || SameFile(a, b))
                throw new VolumeException("Se ha elegido la misma superficie dos veces: hay que elegir dos superficies distintas.");
        }

        static bool SameFile(ISurface a, ISurface b)
        {
            if (string.IsNullOrEmpty(a.SourcePath) || string.IsNullOrEmpty(b.SourcePath)) return false;
            try { return string.Equals(Path.GetFullPath(a.SourcePath), Path.GetFullPath(b.SourcePath), StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        /// <summary>
        /// Valida las entradas y devuelve el número de celdas del cálculo (en el muestreo, una cota superior: las celdas
        /// cuya esquina cae en la zona común). Lanza <see cref="VolumeException"/> si no se puede calcular.
        /// </summary>
        public static long CountCells(ISurface a, ISurface b, VolumeOptions options)
        {
            if (options == null) options = new VolumeOptions();
            options.Validate();
            CheckSurfaces(a, b);
            if (options.Method == VolumeMethod.ExactTin)
            {
                var ta = a as Tin; var tb = b as Tin;
                if (ta == null || tb == null)
                    throw new VolumeException("La triangulación exacta solo vale para dos triangulaciones (TIN). Con mallas u otras superficies use el método de mallas.");
                if ((options.Contour != null && options.Contour.Count > 0) || options.UseZFilter
                    || (options.CutLayers != null && options.CutLayers.Count > 0) || (options.FillLayers != null && options.FillLayers.Count > 0) || options.IdentifyZones)
                    throw new VolumeException("La triangulación exacta no admite contorno, filtro de cotas, capas de volúmenes ni zonas: use el método de mallas.");
                CommonZone(a, b);
                return ta.TriangleCount;
            }
            var ga = a as GridDem; var gb = b as GridDem;
            int dc, dr;
            if (ga != null && gb != null && TryAlign(ga, gb, out dc, out dr))
            {
                int c0, c1, r0, r1;
                OverlapRange(ga, gb, dc, dr, out c0, out c1, out r0, out r1);
                if (c1 - c0 < 2 || r1 - r0 < 2)
                    throw new VolumeException("Las superficies no tienen zona común: sus extensiones no se solapan.");
                return (long)(c1 - c0 - 1) * (r1 - r0 - 1);
            }
            var z = CommonZone(a, b);
            if (double.IsNaN(options.CellSize))
                throw new VolumeException("Hay que indicar la dimensión de celda: las superficies no son mallas con los mismos nodos.");
            double cells = CellEstimate(z, options.CellSize);
            if (cells > VolumeOptions.MaxCells)
                throw new VolumeException(string.Format(CultureInfo.InvariantCulture,
                    "La dimensión de celda es demasiado pequeña: saldrían unas {0:F0} celdas (máximo {1}). La celda mínima admisible es {2:F3} m.",
                    cells, VolumeOptions.MaxCells, MinimumCell(a, b)));
            return (long)cells;
        }

        static double CellEstimate(Bounds2 z, double cell)
            => (Math.Ceiling(z.Width / cell) + 1) * (Math.Ceiling(z.Height / cell) + 1);

        /// <summary>Dimensión de celda más pequeña (m, redondeada al milímetro por arriba) con la que no se pasa del máximo de celdas.</summary>
        public static double MinimumCell(ISurface a, ISurface b)
        {
            CheckSurfaces(a, b);
            var z = CommonZone(a, b);
            double c = Math.Ceiling(Math.Sqrt(z.Width * z.Height / VolumeOptions.MaxCells) * 1000.0) / 1000.0;
            while (CellEstimate(z, c) > VolumeOptions.MaxCells) c += 0.001;
            return c;
        }

        /// <summary>
        /// Calcula la cubicación entre la primera y la segunda superficie (desmonte donde la primera queda por encima).
        /// Orden de aplicación de las opciones, celda a celda: las cuatro cotas de nodo válidas en las dos superficies;
        /// filtro de cotas (nodos de la primera); contorno (los cuatro nodos dentro); diferencia con el espesor de tierra
        /// vegetal y diferencia mínima; y, sobre los totales, factor y volumen inicial.
        /// </summary>
        public static VolumeResult Compute(ISurface a, ISurface b, VolumeOptions options)
            => Compute(a, b, options, null);

        /// <summary>
        /// Como <see cref="Compute(ISurface, ISurface, VolumeOptions)"/>, pasando cada celda evaluada a
        /// <paramref name="visitor"/> (detalle celda a celda y mapa) sin guardarlas en memoria. El método exacto
        /// (<see cref="VolumeMethod.ExactTin"/>) no trabaja con celdas: no llama al visitante.
        /// </summary>
        public static VolumeResult Compute(ISurface a, ISurface b, VolumeOptions options, Action<VolumeCell> visitor)
            => Compute(a, b, options, visitor, null);

        /// <summary>
        /// Como la anterior, informando del progreso (0 a 1, una vez por fila de celdas y al final con 1).
        /// <paramref name="progress"/> devuelve falso para cancelar: se lanza <see cref="VolumeException"/> con
        /// <see cref="VolumeException.Cancelled"/> y no se devuelve ningún resultado parcial.
        /// </summary>
        public static VolumeResult Compute(ISurface a, ISurface b, VolumeOptions options, Action<VolumeCell> visitor, Func<double, bool> progress)
        {
            if (options == null) options = new VolumeOptions();
            CountCells(a, b, options); // valida
            var ga = a as GridDem; var gb = b as GridDem;
            int dc, dr;
            if (options.Method == VolumeMethod.ExactTin)
            {
                var exact = TinVolume.Compute((Tin)a, (Tin)b, options, progress);
                if (exact.CellsEvaluated == 0)
                    throw new VolumeException("La zona común queda vacía: los triángulos de las dos superficies no se solapan.");
                return Finish(exact, options);
            }
            var contour = VolumeContour.Create(options.Contour);
            double topsoil = contour != null ? options.TopsoilThickness : 0.0;
            var cutAcc = VolumeLayerAcc.Create(options.CutLayers); var fillAcc = VolumeLayerAcc.Create(options.FillLayers);
            // Un envoltorio del visitante: máximos de diferencia (colores del mapa), celdas para las zonas y el visitante del usuario
            List<ZoneCell> zoneCells = options.IdentifyZones ? new List<ZoneCell>() : null;
            bool aligned = ga != null && gb != null && TryAlign(ga, gb, out dc, out dr);
            double zdx = aligned ? ga.Dx : options.CellSize, zdy = aligned ? ga.Dy : options.CellSize;
            double maxCut = 0, maxFill = 0, rx = double.NaN, ry = double.NaN;
            var user = visitor;
            visitor = c =>
            {
                if (user != null) user(c);
                if (c.Class == VolumeClass.None) return;
                if (c.Class == VolumeClass.Cut) { if (c.Delta > maxCut) maxCut = c.Delta; } else if (-c.Delta > maxFill) maxFill = -c.Delta;
                if (zoneCells == null) return;
                if (double.IsNaN(rx)) { rx = c.X; ry = c.Y; }
                zoneCells.Add(new ZoneCell { I = (long)Math.Round((c.X - rx) / zdx), J = (long)Math.Round((c.Y - ry) / zdy), X = c.X, Y = c.Y, Volume = c.Volume, Area = c.Area, Cls = c.Class });
            };
            VolumeResult res = ga != null && gb != null && TryAlign(ga, gb, out dc, out dr)
                ? ComputeDirect(ga, gb, dc, dr, options, contour, topsoil, cutAcc, fillAcc, visitor, progress)
                : ComputeSampled(a, b, options, contour, topsoil, cutAcc, fillAcc, visitor, progress);
            if (res.CellsEvaluated == 0)
                throw new VolumeException("La zona común queda vacía: no hay ninguna celda que evaluar con el contorno, el filtro de cotas y los datos de las superficies.");
            res.TopsoilVolume = topsoil * (res.CutArea + res.FillArea + res.NoVolumeArea); // espesor x área evaluada
            res.MaxCutDelta = maxCut; res.MaxFillDelta = maxFill;
            if (zoneCells != null) ZoneBuilder.Build(zoneCells, zdx, zdy, options, res);
            return Finish(res, options);
        }

        /// <summary>Aplica los factores y los volúmenes iniciales: final = calculado × factor + inicial (las áreas no cambian).</summary>
        static VolumeResult Finish(VolumeResult res, VolumeOptions o)
        {
            res.CutRaw = res.Cut; res.FillRaw = res.Fill;
            res.Cut = res.CutRaw * o.CutFactor + o.InitialCut;
            res.Fill = res.FillRaw * o.FillFactor + o.InitialFill;
            foreach (var l in res.CutLayers) l.Volume *= o.CutFactor;
            foreach (var l in res.FillLayers) l.Volume *= o.FillFactor;
            res.CutRest *= o.CutFactor; res.FillRest *= o.FillFactor;
            return res;
        }

        /// <summary>Dos mallas con los nodos coincidentes (misma cuadrícula o desfasada un número entero de celdas): se usan sus nodos tal cual.</summary>
        static VolumeResult ComputeDirect(GridDem a, GridDem b, int dc, int dr, VolumeOptions o, VolumeContour contour, double topsoil, VolumeLayerAcc cutAcc, VolumeLayerAcc fillAcc, Action<VolumeCell> visitor, Func<double, bool> progress)
        {
            var res = new VolumeResult { Method = VolumeMethod.Grid, CellSize = a.Dx, CellHeight = a.Dy };
            double cellArea = a.Dx * a.Dy, min = o.MinDifference;
            bool zf = o.UseZFilter; double zmin = o.ZMin, zmax = o.ZMax;
            float[] da = a.Data, db = b.Data;
            int c0, c1, r0, r1;
            OverlapRange(a, b, dc, dr, out c0, out c1, out r0, out r1);
            double cut = 0, fill = 0, cutArea = 0, fillArea = 0, noneArea = 0;
            long n = 0;
            int rows = Math.Max(1, r1 - 1 - r0);
            // Contorno: una celda cuenta solo si sus cuatro nodos están dentro; se resuelve cada fila de nodos una vez
            double[] nodeX = null; bool[] inUp = null, inDown = null;
            if (contour != null)
            {
                nodeX = new double[a.Cols];
                for (int c = 0; c < a.Cols; c++) nodeX[c] = a.CellX(c);
                inUp = new bool[a.Cols]; inDown = new bool[a.Cols];
                contour.ResolveRow(a.CellY(r0), nodeX, inDown);
            }
            for (int r = r0; r < r1 - 1; r++)
            {
                Report(progress, (double)(r - r0) / rows);
                double yc = (a.CellY(r) + a.CellY(r + 1)) / 2;
                if (contour != null)
                {
                    var tmp = inUp; inUp = inDown; inDown = tmp;        // la fila inferior de la anterior es la superior de esta
                    contour.ResolveRow(a.CellY(r + 1), nodeX, inDown);
                }
                double rowCut = 0, rowFill = 0;
                int ia = r * a.Cols, ia1 = ia + a.Cols, ib = (r - dr) * b.Cols - dc, ib1 = ib + b.Cols;
                for (int c = c0; c < c1 - 1; c++)
                {
                    double xc = (a.CellX(c) + a.CellX(c + 1)) / 2;
                    if (contour != null && !(inUp[c] && inUp[c + 1] && inDown[c] && inDown[c + 1])) continue;
                    float a00 = da[ia + c], a10 = da[ia + c + 1], a01 = da[ia1 + c], a11 = da[ia1 + c + 1];
                    float b00 = db[ib + c], b10 = db[ib + c + 1], b01 = db[ib1 + c], b11 = db[ib1 + c + 1];
                    if (float.IsNaN(a00) || float.IsNaN(a10) || float.IsNaN(a01) || float.IsNaN(a11)
                        || float.IsNaN(b00) || float.IsNaN(b10) || float.IsNaN(b01) || float.IsNaN(b11)) continue;
                    if (zf && !(InRange(a00, zmin, zmax) && InRange(a10, zmin, zmax) && InRange(a01, zmin, zmax) && InRange(a11, zmin, zmax))) continue;
                    n++;
                    double z1 = ((double)a00 + a10 + a01 + a11) / 4.0, z2 = ((double)b00 + b10 + b01 + b11) / 4.0;
                    Cell(z1 - topsoil - z2, min, cellArea, ref rowCut, ref rowFill, ref cutArea, ref fillArea, ref noneArea,
                        visitor, xc, yc, z1, z2, cutAcc, fillAcc);
                }
                cut += rowCut; fill += rowFill;
            }
            Report(progress, 1.0);
            res.Cut = cut; res.Fill = fill; res.CutArea = cutArea; res.FillArea = fillArea; res.NoVolumeArea = noneArea;
            res.CellsEvaluated = n;
            if (cutAcc != null) { double rest; cutAcc.Fill(res.CutLayers, out rest); res.CutRest = rest; }
            if (fillAcc != null) { double rest; fillAcc.Fill(res.FillLayers, out rest); res.FillRest = rest; }
            return res;
        }

        static bool InRange(double v, double min, double max) => v >= min && v <= max;

        static void Report(Func<double, bool> progress, double p)
        {
            if (progress != null && !progress(p < 0 ? 0 : p > 1 ? 1 : p))
                throw new VolumeException("Cálculo cancelado.", true);
        }

        /// <summary>Clasifica una celda y acumula sus volúmenes y áreas.</summary>
        static void Cell(double dz, double min, double cellArea, ref double rowCut, ref double rowFill,
            ref double cutArea, ref double fillArea, ref double noneArea, Action<VolumeCell> visitor, double x, double y, double z1, double z2,
            VolumeLayerAcc cutAcc, VolumeLayerAcc fillAcc)
        {
            VolumeClass cls; double vol;
            if (dz == 0 || Math.Abs(dz) < min) { cls = VolumeClass.None; vol = 0; noneArea += cellArea; }
            else if (dz > 0) { cls = VolumeClass.Cut; vol = dz * cellArea; rowCut += vol; cutArea += cellArea; if (cutAcc != null) cutAcc.Add(dz, cellArea); }
            else { cls = VolumeClass.Fill; vol = -dz * cellArea; rowFill += vol; fillArea += cellArea; if (fillAcc != null) fillAcc.Add(-dz, cellArea); }
            if (visitor != null)
                visitor(new VolumeCell { X = x, Y = y, Z1 = z1, Z2 = z2, Delta = dz, Class = cls, Volume = vol, Area = cellArea });
        }

        /// <summary>
        /// Cota de un nodo del muestreo. Una malla solo vale dentro de su rejilla de nodos (no en el medio paso de borde
        /// que <see cref="ISurface.TryGetZ"/> acepta por extrapolación).
        /// </summary>
        static bool NodeZ(ISurface s, Bounds2 nodes, double x, double y, out double z)
        {
            z = double.NaN;
            if (s is GridDem)
            {
                const double e = 1e-9;
                if (x < nodes.MinX - e || x > nodes.MaxX + e || y < nodes.MinY - e || y > nodes.MaxY + e) return false;
            }
            return s.TryGetZ(x, y, out z);
        }

        /// <summary>
        /// Superficies que no son mallas con los nodos coincidentes: se obtiene una malla de nodos cada <c>CellSize</c> m,
        /// anclada a múltiplos de la celda (origen = <c>floor(mín / celda) · celda</c> de la zona común) y se aplica
        /// el mismo método de mallas, recorriendo dos filas de nodos cada vez.
        /// </summary>
        static VolumeResult ComputeSampled(ISurface a, ISurface b, VolumeOptions o, VolumeContour contour, double topsoil, VolumeLayerAcc cutAcc, VolumeLayerAcc fillAcc, Action<VolumeCell> visitor, Func<double, bool> progress)
        {
            // Celdas parciales del borde: solo entre dos TIN y sin contorno ni filtro de cotas
            TinRegion region = o.UsePartialBorderCells && a is Tin && b is Tin && contour == null && !o.UseZFilter ? new TinRegion((Tin)a, (Tin)b) : null;
            double s = o.CellSize, min = o.MinDifference, cellArea = s * s;
            bool zf = o.UseZFilter; double zmin = o.ZMin, zmax = o.ZMax;
            var z = CommonZone(a, b);
            Bounds2 na = NodeBounds(a), nb = NodeBounds(b);
            double ox = Math.Floor(z.MinX / s) * s, oy = Math.Floor(z.MinY / s) * s;
            int extra = region != null ? 1 : 0; // con celdas parciales, una fila y una columna más para las del borde máximo
            int nx = (int)Math.Floor((z.MaxX - ox) / s + 1e-9) + 1 + extra, ny = (int)Math.Floor((z.MaxY - oy) / s + 1e-9) + 1 + extra;
            var res = new VolumeResult { Method = VolumeMethod.Grid, CellSize = s, CellHeight = s };
            var za0 = new double[nx]; var zb0 = new double[nx]; var za1 = new double[nx]; var zb1 = new double[nx];
            double cut = 0, fill = 0, cutArea = 0, fillArea = 0, noneArea = 0;
            long n = 0;
            double[] nodeX = null; bool[] inS = null, inN = null; // nodos dentro del contorno en la fila j (sur) y j + 1 (norte)
            if (contour != null)
            {
                nodeX = new double[nx];
                for (int i = 0; i < nx; i++) nodeX[i] = ox + i * s;
                inS = new bool[nx]; inN = new bool[nx];
                contour.ResolveRow(oy, nodeX, inS);
            }
            FillRow(a, b, na, nb, ox, oy, s, nx, za0, zb0);
            for (int j = 0; j < ny - 1; j++)
            {
                Report(progress, (double)j / Math.Max(1, ny - 1));
                FillRow(a, b, na, nb, ox, oy + (j + 1) * s, s, nx, za1, zb1);
                double rowCut = 0, rowFill = 0, yc = oy + (j + 0.5) * s;
                if (contour != null) contour.ResolveRow(oy + (j + 1) * s, nodeX, inN);
                for (int i = 0; i < nx - 1; i++)
                {
                    if (contour != null && !(inS[i] && inS[i + 1] && inN[i] && inN[i + 1])) continue;
                    double a00 = za0[i], a10 = za0[i + 1], a01 = za1[i], a11 = za1[i + 1];
                    double b00 = zb0[i], b10 = zb0[i + 1], b01 = zb1[i], b11 = zb1[i + 1];
                    if (double.IsNaN(a00) || double.IsNaN(a10) || double.IsNaN(a01) || double.IsNaN(a11)
                        || double.IsNaN(b00) || double.IsNaN(b10) || double.IsNaN(b01) || double.IsNaN(b11))
                    {
                        if (region == null) continue;
                        // Celda parcial: nodos válidos (en las dos superficies a la vez), área recortada a la zona común
                        int nv = 0; double s1 = 0, s2 = 0;
                        if (!double.IsNaN(a00) && !double.IsNaN(b00)) { nv++; s1 += a00; s2 += b00; }
                        if (!double.IsNaN(a10) && !double.IsNaN(b10)) { nv++; s1 += a10; s2 += b10; }
                        if (!double.IsNaN(a01) && !double.IsNaN(b01)) { nv++; s1 += a01; s2 += b01; }
                        if (!double.IsNaN(a11) && !double.IsNaN(b11)) { nv++; s1 += a11; s2 += b11; }
                        if (nv == 0) continue;
                        double cx = ox + i * s, cy = oy + j * s;
                        double pa = region.Area(cx, cy, cx + s, cy + s);
                        if (!(pa > 1e-12)) continue;
                        n++;
                        Cell(s1 / nv - s2 / nv - topsoil, min, pa, ref rowCut, ref rowFill, ref cutArea, ref fillArea, ref noneArea,
                            visitor, cx + 0.5 * s, yc, s1 / nv, s2 / nv, cutAcc, fillAcc);
                        continue;
                    }
                    if (zf && !(InRange(a00, zmin, zmax) && InRange(a10, zmin, zmax) && InRange(a01, zmin, zmax) && InRange(a11, zmin, zmax))) continue;
                    n++;
                    double z1 = (a00 + a10 + a01 + a11) / 4.0, z2 = (b00 + b10 + b01 + b11) / 4.0;
                    Cell(z1 - topsoil - z2, min, cellArea, ref rowCut, ref rowFill, ref cutArea, ref fillArea, ref noneArea,
                        visitor, ox + (i + 0.5) * s, yc, z1, z2, cutAcc, fillAcc);
                }
                cut += rowCut; fill += rowFill;
                var ta = za0; za0 = za1; za1 = ta; var tb = zb0; zb0 = zb1; zb1 = tb;
                if (contour != null) { var ti = inS; inS = inN; inN = ti; }
            }
            Report(progress, 1.0);
            res.Cut = cut; res.Fill = fill; res.CutArea = cutArea; res.FillArea = fillArea; res.NoVolumeArea = noneArea;
            res.CellsEvaluated = n;
            if (cutAcc != null) { double rest; cutAcc.Fill(res.CutLayers, out rest); res.CutRest = rest; }
            if (fillAcc != null) { double rest; fillAcc.Fill(res.FillLayers, out rest); res.FillRest = rest; }
            return res;
        }

        /// <summary>Cotas de los nodos de una fila (y fija) en las dos superficies; NaN donde alguna no tiene dato.</summary>
        static void FillRow(ISurface a, ISurface b, Bounds2 na, Bounds2 nb, double ox, double y, double s, int nx, double[] za, double[] zb)
        {
            for (int i = 0; i < nx; i++)
            {
                double x = ox + i * s, u, v;
                if (NodeZ(a, na, x, y, out u) && NodeZ(b, nb, x, y, out v)) { za[i] = u; zb[i] = v; }
                else { za[i] = double.NaN; zb[i] = double.NaN; }
            }
        }
    }
}
