using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// La sección tipo como texto editable (spec 007, RF-1 y RF-10): vectores «C 2 -2 P; A 0.5 -2 P; B 0.25 -4» (tipo C carril, A arcén, B berma;
    /// anchura; pendiente %; P si toma el peralte del .PER) y tablas de taludes «0:0.5; 3:1» (altura desde la que rige : talud x/y).
    /// </summary>
    public static class SectionText
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static double Num(string s, string what)
        {
            double v;
            if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v) || double.IsNaN(v) || double.IsInfinity(v))
                throw new FormatException("Valor no válido en " + what + ": «" + s + "».");
            return v;
        }

        static string F(double v) { return v.ToString("0.######", Inv); }

        public static List<PlatformVector> ParseVectors(string text)
        {
            var res = new List<PlatformVector>();
            if (string.IsNullOrWhiteSpace(text)) return res;
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = item.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length == 0) continue;
                if (t.Length < 3 || t.Length > 4) throw new FormatException("Vector no válido: «" + item.Trim() + "». Use «tipo anchura pendiente [P]», por ejemplo «C 2 -2 P».");
                var v = new PlatformVector();
                switch (t[0].ToUpperInvariant())
                {
                    case "C": v.Kind = PlatformKind.Lane; break;
                    case "A": v.Kind = PlatformKind.Shoulder; break;
                    case "B": v.Kind = PlatformKind.Verge; break;
                    default: throw new FormatException("Tipo de vector no válido: «" + t[0] + "» (C carril, A arcén, B berma).");
                }
                v.Dx = Num(t[1], "la anchura");
                v.SlopePercent = Num(t[2], "la pendiente");
                if (t.Length == 4)
                {
                    if (!t[3].Equals("P", StringComparison.OrdinalIgnoreCase)) throw new FormatException("Marca no válida: «" + t[3] + "» (solo P, peraltable).");
                    v.Superelevated = true;
                }
                res.Add(v);
            }
            return res;
        }

        public static string FormatVectors(IList<PlatformVector> vectors)
        {
            var sb = new StringBuilder();
            foreach (var v in vectors)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(v.Kind == PlatformKind.Lane ? "C" : v.Kind == PlatformKind.Shoulder ? "A" : "B").Append(' ').Append(F(v.Dx)).Append(' ').Append(F(v.SlopePercent));
                if (v.Superelevated) sb.Append(" P");
            }
            return sb.ToString();
        }

        public static List<SlopeRow> ParseSlopes(string text)
        {
            var res = new List<SlopeRow>();
            if (string.IsNullOrWhiteSpace(text)) return res;
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (item.Trim().Length == 0) continue;
                var t = item.Split(':');
                if (t.Length != 2) throw new FormatException("Fila de talud no válida: «" + item.Trim() + "». Use «altura:talud», por ejemplo «0:0.5».");
                res.Add(new SlopeRow(Num(t[0].Trim(), "la altura"), Num(t[1].Trim(), "el talud")));
            }
            return res;
        }

        public static string FormatSlopes(IList<SlopeRow> rows)
        {
            var sb = new StringBuilder();
            foreach (var r in rows)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(F(r.Height)).Append(':').Append(F(r.Ratio));
            }
            return sb.ToString();
        }

        /// <summary>Sección tipo a partir de los textos y valores de las opciones; valida el resultado.</summary>
        public static TypicalSection Build(string left, string right, double firmThickness, double subgradePercent, double firmRatio, string cut, string fill, double maxDistance)
        {
            var s = new TypicalSection { FirmThickness = firmThickness, SubgradePercent = subgradePercent, FirmRatio = firmRatio, MaxDistance = maxDistance };
            s.Left.AddRange(ParseVectors(left));
            s.Right.AddRange(ParseVectors(right));
            s.Cut.Clear(); s.Cut.AddRange(ParseSlopes(cut));
            s.Fill.Clear(); s.Fill.AddRange(ParseSlopes(fill));
            s.Validate();
            return s;
        }

        /// <summary>Cuneta como texto «dx:dz; dx:dz» (desplazamiento y desnivel respecto al pie de firme, hacia fuera) (spec 038, RF-13); vacío = sin cuneta.</summary>
        public static List<DitchPoint> ParseDitch(string text)
        {
            var res = new List<DitchPoint>();
            if (string.IsNullOrWhiteSpace(text)) return res;
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = item.Split(':');
                if (f.Length != 2) throw new FormatException("Vértice de cuneta no válido: «" + item.Trim() + "». Use «dx:dz», por ejemplo «0.8:-0.5; 1.8:0.1».");
                res.Add(new DitchPoint(Num(f[0], "la cuneta"), Num(f[1], "la cuneta")));
            }
            return res;
        }

        public static string FormatDitch(IList<DitchPoint> ditch) { return string.Join("; ", System.Linq.Enumerable.Select(ditch, p => F(p.Dx) + ":" + F(p.Dz))); }

        /// <summary>Añade a la sección la cuneta de cada lado, la geología, la tierra vegetal y los muros (spec 038, RF-13) y la valida.</summary>
        public static TypicalSection ApplyExtras(TypicalSection s, string ditchLeft, string ditchRight, double earth, double transit, double topsoil, double wallLeft, double wallRight)
        {
            s.DitchLeft.Clear(); s.DitchLeft.AddRange(ParseDitch(ditchLeft));
            s.DitchRight.Clear(); s.DitchRight.AddRange(ParseDitch(ditchRight));
            s.EarthThickness = earth; s.TransitThickness = transit; s.TopsoilThickness = topsoil; s.WallLeft = wallLeft; s.WallRight = wallRight;
            s.Validate();
            return s;
        }
    }
}
