using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Un intento de la búsqueda del volumen objetivo: cota, volúmenes y diferencia.</summary>
    public sealed class TargetVolumeStep
    {
        public double Cota, Cut, Fill;
        public double Difference { get { return Cut - Fill; } }
    }

    /// <summary>Parámetros de la búsqueda del volumen objetivo.</summary>
    public sealed class TargetVolumeOptions
    {
        /// <summary>Cota inicial (la que se pide en el cuadro) y la segunda cota de la interpolación (NaN = automática).</summary>
        public double Cota0 = double.NaN, Cota1 = double.NaN;
        /// <summary>Diferencia deseada entre desmonte y terraplén (0 = «igualar desmonte con terraplén»).</summary>
        public double Target = 0.0;
        /// <summary>Tolerancia (% del mayor de los dos volúmenes); 10 % por defecto, como el programa de referencia.</summary>
        public double TolerancePercent = 10.0;
        public int MaxIterations = 20;
        public EarthVolumeOptions Volume = new EarthVolumeOptions();
    }

    /// <summary>Resultado de la búsqueda: la cota hallada, la tabla de intentos y la superficie de esa cota.</summary>
    public sealed class TargetVolumeResult
    {
        public double Cota;
        public bool Converged;
        public readonly List<TargetVolumeStep> Steps = new List<TargetVolumeStep>();
        public EarthContact Contact;
        public EarthSurfaceResult Surface;
        public EarthVolumeSummary Volume;

        /// <summary>Tabla «cota · desmonte · terraplén · diferencia».</summary>
        public string ToText()
        {
            var ci = System.Globalization.CultureInfo.CurrentCulture;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Cota\tDesmonte\tTerraplén\tDiferencia");
            foreach (var s in Steps)
                sb.AppendLine(string.Format(ci, "{0:0.000}\t{1:N1}\t{2:N1}\t{3:N1}", s.Cota, s.Cut, s.Fill, s.Difference));
            return sb.ToString();
        }
    }

    /// <summary>
    /// Volumen objetivo (spec 043, RF-6): busca la cota de la explanada que iguala el desmonte con el terraplén (o deja una diferencia dada)
    /// por <b>interpolación lineal</b> de la diferencia de volúmenes entre dos cotas, como la búsqueda rápida de el programa de referencia [APP §59:
    /// 580 → 575 → 579,428 con tolerancia del 10 %], repetida (secante) hasta que la diferencia cae dentro de la tolerancia.
    /// </summary>
    public static class TargetVolume
    {
        /// <summary>
        /// Busca la cota. <paramref name="contactFor"/> da el contacto de una cota (por cota de explanada o de terreno); la superficie y los
        /// volúmenes se calculan con <see cref="EarthSurface"/> y <see cref="EarthVolume"/>.
        /// </summary>
        public static TargetVolumeResult Find(TriMesh terrain, Func<double, EarthContact> contactFor, TargetVolumeOptions opt)
        {
            if (terrain == null) throw new SurfaceException("No hay superficie.");
            if (contactFor == null) throw new ArgumentNullException("contactFor");
            opt = opt ?? new TargetVolumeOptions();
            if (double.IsNaN(opt.Cota0)) throw new SurfaceException("Falta la cota inicial.");
            var tin = terrain.ToTin();
            var res = new TargetVolumeResult();

            Func<double, TargetVolumeStep> eval = c =>
            {
                var ct = contactFor(c);
                var sf = EarthSurface.Build(terrain, ct, null);
                var vol = EarthVolume.Summary(tin, sf.Mesh.ToTin(), sf.Contact, opt.Volume);
                res.Contact = ct; res.Surface = sf; res.Volume = vol;
                var st = new TargetVolumeStep { Cota = c, Cut = vol.Cut, Fill = vol.Fill };
                res.Steps.Add(st);
                return st;
            };
            Func<TargetVolumeStep, double> miss = s => s.Difference - opt.Target;
            Func<TargetVolumeStep, bool> ok = s =>
            {
                double big = Math.Max(Math.Max(s.Cut, s.Fill), 1e-9);
                return Math.Abs(miss(s)) / big * 100 <= opt.TolerancePercent;
            };

            var a = eval(opt.Cota0);
            if (ok(a)) { res.Cota = a.Cota; res.Converged = true; return res; }
            double c1 = double.IsNaN(opt.Cota1) ? AutomaticSecond(tin, terrain, opt.Cota0, res.Contact) : opt.Cota1;
            var b = eval(c1);
            for (int it = 0; it < opt.MaxIterations; it++)
            {
                if (ok(b)) { res.Cota = b.Cota; res.Converged = true; return res; }
                double den = miss(b) - miss(a);
                if (Math.Abs(den) < 1e-12) break;
                double c2 = a.Cota - miss(a) * (b.Cota - a.Cota) / den;       // interpolación lineal de la diferencia
                a = b;
                b = eval(c2);
            }
            res.Cota = b.Cota;
            res.Converged = ok(b);
            return res;
        }

        /// <summary>Segunda cota por defecto: 5 m hacia la media del terreno bajo la explanada (o la media si está más cerca).</summary>
        static double AutomaticSecond(Tin tin, TriMesh terrain, double c0, EarthContact ct)
        {
            double sum = 0; int n = 0;
            var poly = ct != null ? ct.Poly : null;
            if (poly != null)
            {
                var b = poly.Bounds;
                for (int i = 0; i < 40; i++)
                    for (int j = 0; j < 40; j++)
                    {
                        double x = b.MinX + (i + 0.5) / 40 * b.Width, y = b.MinY + (j + 0.5) / 40 * b.Height, z;
                        if (poly.Contains(x, y) && tin.TryGetZ(x, y, out z)) { sum += z; n++; }
                    }
            }
            double mean = n > 0 ? sum / n : c0 - 5;
            double d = mean - c0;
            if (Math.Abs(d) < 1e-6) return c0 - 5;
            return c0 + Math.Sign(d) * Math.Min(5, Math.Abs(d));
        }
    }
}
