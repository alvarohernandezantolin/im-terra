using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Numeración de puntos nuevos: el siguiente número libre a partir de uno dado (por defecto, el mayor nombre numérico + 1).</summary>
    public class NameAllocator
    {
        readonly HashSet<string> _used;
        long _next;

        public NameAllocator(IEnumerable<EditPoint> existing, long? start = null)
        {
            _used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long max = 0;
            foreach (var p in existing)
            {
                if (string.IsNullOrEmpty(p.Name)) continue;
                _used.Add(p.Name);
                long v;
                if (PointNames.IsNumeric(p.Name) && p.Name.Length <= 18 && long.TryParse(p.Name, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v > max) max = v;
            }
            _next = start ?? (max + 1);
        }

        /// <summary>Siguiente nombre libre (no repetido con los existentes ni con los ya dados).</summary>
        public string Next()
        {
            string n;
            do { n = (_next++).ToString(CultureInfo.InvariantCulture); } while (_used.Contains(n));
            _used.Add(n);
            return n;
        }
    }

    public enum InterpMethod { Count, Distance, DistanceStep, Elevation, ElevationStep, Coordinates }

    public class InterpolateOptions
    {
        public InterpMethod Method = InterpMethod.Count;
        /// <summary>Número de puntos, distancia, incremento de distancia, cota o incremento de cota (según el método).</summary>
        public double Value;
        /// <summary>Coordenadas (X, Y) señaladas, para el método <see cref="InterpMethod.Coordinates"/>.</summary>
        public List<double[]> Coordinates = new List<double[]>();
        public string Code = "Interpolado";
        public int Level;
        public string Layer = "PUNTOS";
        /// <summary>Primer nombre; vacío = el siguiente al mayor nombre numérico.</summary>
        public string FirstName = "";
    }

    public enum GridKind { Rectangular, Triangular }

    public class PointGridOptions
    {
        public GridKind Kind = GridKind.Rectangular;
        /// <summary>Esquinas de la rejilla (en cualquier orden): la rejilla va de la esquina mínima a la máxima y <b>el borde lejano no entra</b>.</summary>
        public double X1, Y1, X2, Y2;
        public double StepX = 10, StepY = 10;
        /// <summary>Numerar en zigzag (las filas pares al revés).</summary>
        public bool Zigzag;
        public string FirstName = "";
        public string Code = "";
        public int Level;
        public string Layer = "PUNTOS";
        public double ConstantZ;
        /// <summary>Si no es <c>null</c> la cota sale de la superficie (los puntos fuera de ella no se crean).</summary>
        public SurfaceZ Surface;
    }

    public class SlopeOptions
    {
        public string Code = "Insertado";
        public int Level;
        public string Layer = "PUNTOS";
    }

    /// <summary>Crear puntos (spec 021, RF-12 a RF-14): interpolados, en rejilla y en pendiente. Operaciones puras: devuelven los puntos en <see cref="EditResult.Added"/>.</summary>
    public static class Generate
    {
        public const int MaxPoints = 1000000;
        /// <summary>Dos puntos con X e Y más cerca que esto tienen «la misma coordenada» (como al mezclar).</summary>
        public const double SameTolerance = MergeOps.DefaultTolerance;

        static string Fmt(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static EditPoint New(string name, double x, double y, double z, string code, int level, string layer)
        {
            return new EditPoint { Name = name, X = x, Y = y, Z = z, Code = code ?? "", Level = Levels.Normalize(level), Layer = layer ?? "" };
        }

        static NameAllocator Names(IEnumerable<EditPoint> existing, string first, EditResult r)
        {
            long v;
            if (!string.IsNullOrWhiteSpace(first))
            {
                if (PointNames.IsNumeric(first.Trim()) && first.Trim().Length <= 18 && long.TryParse(first.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out v)) return new NameAllocator(existing, v);
                r.Warnings.Add("El nombre inicial debe ser un número: se usa el siguiente libre.");
            }
            return new NameAllocator(existing);
        }

        // ------------------------------------------------------------- Interpolar

        /// <summary>
        /// Puntos entre <paramref name="a"/> y <paramref name="b"/> con la cota interpolada linealmente (§25.9). <b>Número</b>: n puntos
        /// estrictamente entre los extremos, a 1/(n+1), 2/(n+1)…; <b>Distancia</b>: un punto a esa distancia (en planta) de A;
        /// <b>Incremento de distancia</b>: uno cada d desde A; <b>Cota</b>: el punto donde la línea alcanza esa cota;
        /// <b>Incremento de cota</b>: uno cada Δz desde la cota de A; <b>Coordenadas</b>: en las X, Y señaladas (proyectadas sobre la línea).
        /// Solo el método <b>Número</b> se observó en el programa de referencia; los demás son de diseño propio.
        /// </summary>
        public static EditResult Interpolate(IEnumerable<EditPoint> existing, EditPoint a, EditPoint b, InterpolateOptions o)
        {
            var r = new EditResult();
            var all = existing.ToList();
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            bool hasZ = a.HasZ && b.HasZ;
            r.Info.Add("Distancia: " + Fmt(len) + "; cotas: " + (a.HasZ ? Fmt(a.Z) : "-") + " y " + (b.HasZ ? Fmt(b.Z) : "-") + ".");
            if (len <= 0) { r.Warnings.Add("Los dos puntos tienen las mismas coordenadas."); return r; }
            var ts = new List<double>();
            var xy = new List<double[]>();
            switch (o.Method)
            {
                case InterpMethod.Count:
                    {
                        int n = (int)Math.Floor(o.Value + 1e-9);
                        if (n < 1) { r.Warnings.Add("El número de puntos debe ser al menos 1."); return r; }
                        if (n > MaxPoints) { r.Warnings.Add("Demasiados puntos."); return r; }
                        for (int k = 1; k <= n; k++) ts.Add((double)k / (n + 1));
                        break;
                    }
                case InterpMethod.Distance:
                    if (!(o.Value > 0) || o.Value >= len) { r.Warnings.Add("La distancia debe ser mayor que 0 y menor que " + Fmt(len) + "."); return r; }
                    ts.Add(o.Value / len);
                    break;
                case InterpMethod.DistanceStep:
                    {
                        if (!(o.Value > 0)) { r.Warnings.Add("El incremento de distancia debe ser mayor que 0."); return r; }
                        if (len / o.Value > MaxPoints) { r.Warnings.Add("Demasiados puntos."); return r; }
                        for (int k = 1; k * o.Value < len - 1e-9; k++) ts.Add(k * o.Value / len);
                        break;
                    }
                case InterpMethod.Elevation:
                    {
                        if (!hasZ) { r.Warnings.Add("Los dos puntos necesitan cota."); return r; }
                        double dz = b.Z - a.Z;
                        double t = dz == 0 ? double.NaN : (o.Value - a.Z) / dz;
                        if (double.IsNaN(t) || t <= 1e-12 || t >= 1 - 1e-12) { r.Warnings.Add("La cota " + Fmt(o.Value) + " no está entre las cotas de los dos puntos."); return r; }
                        ts.Add(t);
                        break;
                    }
                case InterpMethod.ElevationStep:
                    {
                        if (!hasZ) { r.Warnings.Add("Los dos puntos necesitan cota."); return r; }
                        double dz = b.Z - a.Z, step = Math.Abs(o.Value);
                        if (!(step > 0)) { r.Warnings.Add("El incremento de cota debe ser distinto de 0."); return r; }
                        if (dz == 0) { r.Warnings.Add("Los dos puntos tienen la misma cota."); return r; }
                        if (Math.Abs(dz) / step > MaxPoints) { r.Warnings.Add("Demasiados puntos."); return r; }
                        for (int k = 1; k * step < Math.Abs(dz) - 1e-9; k++) ts.Add(k * step / Math.Abs(dz));
                        break;
                    }
                case InterpMethod.Coordinates:
                    foreach (var c in o.Coordinates ?? new List<double[]>())
                    {
                        double t = ((c[0] - a.X) * dx + (c[1] - a.Y) * dy) / (len * len);
                        if (t < -1e-12 || t > 1 + 1e-12) { r.Warnings.Add("La coordenada (" + Fmt(c[0]) + ", " + Fmt(c[1]) + ") cae fuera del tramo entre los dos puntos."); continue; }
                        ts.Add(t);
                        xy.Add(new[] { c[0], c[1] });
                    }
                    break;
            }
            var names = Names(all, o.FirstName, r);
            var taken = new List<EditPoint>(all);
            for (int i = 0; i < ts.Count; i++)
            {
                double t = ts[i];
                double x = o.Method == InterpMethod.Coordinates ? xy[i][0] : a.X + t * dx, y = o.Method == InterpMethod.Coordinates ? xy[i][1] : a.Y + t * dy;
                if (Taken(taken, x, y)) { r.Warnings.Add("Ya existe un punto en (" + Fmt(x) + ", " + Fmt(y) + "): coordenadas repetidas."); continue; }
                double z = hasZ ? a.Z + t * (b.Z - a.Z) : double.NaN;
                var p = New(names.Next(), x, y, z, o.Code, o.Level, o.Layer);
                r.Added.Add(p);
                taken.Add(p);
            }
            r.Selected = 2;
            r.Info.Add(r.Added.Count + " puntos interpolados.");
            return r;
        }

        static bool Taken(List<EditPoint> pts, double x, double y)
        {
            for (int i = 0; i < pts.Count; i++)
                if (Math.Abs(pts[i].X - x) <= SameTolerance && Math.Abs(pts[i].Y - y) <= SameTolerance) return true;
            return false;
        }

        // ------------------------------------------------------------- Rejilla

        /// <summary>
        /// Puntos en rejilla (§25.9). Rectangular: filas de Y creciente y, dentro de cada fila, X creciente (en zigzag, las filas
        /// impares al revés); <b>el borde lejano no entra</b> ((0,0)-(30,20) a 10 × 10 da x ∈ {0, 10, 20} e y ∈ {0, 10}). Triangular
        /// (diseño propio): las filas impares se desplazan medio intervalo en X.
        /// </summary>
        public static EditResult Grid(IEnumerable<EditPoint> existing, PointGridOptions o)
        {
            var r = new EditResult();
            if (!(o.StepX > 0) || !(o.StepY > 0) || double.IsInfinity(o.StepX) || double.IsInfinity(o.StepY)) { r.Warnings.Add("Los intervalos de la rejilla deben ser mayores que 0."); return r; }
            double x0 = Math.Min(o.X1, o.X2), x1 = Math.Max(o.X1, o.X2), y0 = Math.Min(o.Y1, o.Y2), y1 = Math.Max(o.Y1, o.Y2);
            if (x1 - x0 <= 0 || y1 - y0 <= 0) { r.Warnings.Add("Las dos esquinas de la rejilla no forman un rectángulo."); return r; }
            double est = ((x1 - x0) / o.StepX + 1) * ((y1 - y0) / o.StepY + 1);
            if (est > MaxPoints) { r.Warnings.Add("La rejilla tendría más de " + MaxPoints + " puntos."); return r; }
            var all = existing.ToList();
            var names = Names(all, o.FirstName, r);
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in all) taken.Add(Cell(p.X, p.Y));
            int row = 0, outside = 0, repeated = 0;
            for (int j = 0; y0 + j * o.StepY < y1 - 1e-9; j++, row++)
            {
                double y = y0 + j * o.StepY;
                double start = x0 + (o.Kind == GridKind.Triangular && j % 2 == 1 ? o.StepX / 2 : 0);
                var xs = new List<double>();
                for (int i = 0; start + i * o.StepX < x1 - 1e-9; i++) xs.Add(start + i * o.StepX);
                if (o.Zigzag && j % 2 == 1) xs.Reverse();
                foreach (double x in xs)
                {
                    double z = o.ConstantZ;
                    if (o.Surface != null)
                    {
                        if (!o.Surface(x, y, out z) || double.IsNaN(z)) { outside++; continue; }
                    }
                    if (!taken.Add(Cell(x, y))) { repeated++; continue; }
                    r.Added.Add(New(names.Next(), x, y, z, o.Code, o.Level, o.Layer));
                }
            }
            if (outside > 0) r.Warnings.Add(outside + " puntos de la rejilla caen fuera de la superficie y no se han creado.");
            if (repeated > 0) r.Warnings.Add(repeated + " puntos de la rejilla coinciden con puntos que ya existen y no se han creado.");
            r.Info.Add(r.Added.Count + " puntos creados en la rejilla.");
            return r;
        }

        static string Cell(double x, double y)
        {
            return Math.Round(x / SameTolerance).ToString(CultureInfo.InvariantCulture) + "|" + Math.Round(y / SameTolerance).ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------- En pendiente

        /// <summary>
        /// Puntos «en pendiente» (§25.11): a partir del punto <paramref name="origin"/> y una pendiente en % <b>con signo</b>. La
        /// <b>primera coordenada válida</b> define la dirección <c>u</c>; cada punto toma <c>Z = Z₀ + pendiente·((P − P₀)·u)</c> (un plano
        /// inclinado que pasa por el punto de partida; no usa la superficie). Una coordenada que ya existe se rechaza.
        /// </summary>
        public static EditResult Slope(IEnumerable<EditPoint> existing, EditPoint origin, double slopePercent, IEnumerable<double[]> coordinates, SlopeOptions o = null)
        {
            o = o ?? new SlopeOptions();
            var r = new EditResult();
            if (!origin.HasZ) { r.Warnings.Add("El punto de partida no tiene cota."); return r; }
            if (double.IsNaN(slopePercent) || double.IsInfinity(slopePercent)) { r.Warnings.Add("La pendiente debe ser un número."); return r; }
            var all = existing.ToList();
            var names = new NameAllocator(all);
            double ux = 0, uy = 0;
            bool haveDir = false;
            double slope = slopePercent / 100.0;
            foreach (var c in coordinates)
            {
                double x = c[0], y = c[1];
                if (Taken(all, x, y)) { r.Warnings.Add("Coordenadas repetidas: ya existe un punto en (" + Fmt(x) + ", " + Fmt(y) + ")."); continue; }
                if (!haveDir)
                {
                    double dx = x - origin.X, dy = y - origin.Y, len = Math.Sqrt(dx * dx + dy * dy);
                    if (len <= 0) { r.Warnings.Add("La primera coordenada no puede ser la del punto de partida."); continue; }
                    ux = dx / len; uy = dy / len; haveDir = true;
                }
                double z = origin.Z + slope * ((x - origin.X) * ux + (y - origin.Y) * uy);
                var p = New(names.Next(), x, y, z, o.Code, o.Level, o.Layer);
                r.Added.Add(p);
                all.Add(p);
            }
            r.Selected = 1;
            r.Info.Add(r.Added.Count + " puntos creados en pendiente.");
            return r;
        }
    }
}
