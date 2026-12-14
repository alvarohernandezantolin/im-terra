using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Los puntos de una serie por intervalo, o por qué no hay línea.</summary>
    public sealed class SequenceResult
    {
        public List<PointRecord> Points = new List<PointRecord>();
        /// <summary>Mensaje para el usuario, o null.</summary>
        public string Error;
    }

    /// <summary>Líneas de rotura a partir de puntos: el más cercano, por nombres y por intervalo (spec 050, RF-1, RF-3, RF-4 y RF-11).</summary>
    public static class PointSequence
    {
        /// <summary>Tope de nombres que recorre un intervalo.</summary>
        const long MaxSteps = 1000000;

        /// <summary>El punto más cercano en planta, a cualquier distancia (como el programa de referencia, [APP] §66); null si no hay puntos.</summary>
        public static PointRecord Nearest(IEnumerable<PointRecord> points, double x, double y)
        {
            PointRecord best = null;
            double bd = double.MaxValue;
            foreach (var p in points)
            {
                double dx = p.X - x, dy = p.Y - y, d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>El primer punto con ese nombre (sin distinguir mayúsculas); <paramref name="repeated"/> dice cuántos más se llaman igual.</summary>
        public static PointRecord ByName(IEnumerable<PointRecord> points, string name, out int repeated)
        {
            repeated = 0;
            string wanted = (name ?? "").Trim();
            if (wanted.Length == 0) return null;
            PointRecord first = null;
            foreach (var p in points)
            {
                if (!string.Equals((p.Name ?? "").Trim(), wanted, StringComparison.OrdinalIgnoreCase)) continue;
                if (first == null) first = p; else repeated++;
            }
            return first;
        }

        /// <summary>Añade el punto a la línea salvo que sea el mismo que el último.</summary>
        public static bool Append(IList<PointRecord> line, PointRecord point)
        {
            if (line.Count > 0 && ReferenceEquals(line[line.Count - 1], point)) return false;
            line.Add(point);
            return true;
        }

        /// <summary>El vértice de un punto; sin cota vale 0.</summary>
        public static XYZ Vertex(PointRecord p) { return new XYZ(p.X, p.Y, p.HasZ ? p.Z : 0); }

        /// <summary>El intervalo que se propone: −1 si el final es menor que el inicial.</summary>
        public static int DefaultStep(string start, string end)
        {
            string prefix, digits;
            long a, b;
            if (!Split(start, out prefix, out digits) || !long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out a)) return 1;
            if (!EndNumber(end, prefix, out b)) return 1;
            return b < a ? -1 : 1;
        }

        /// <summary>
        /// Los puntos que existen entre dos números, aunque falten los extremos. Si el inicial lleva un texto delante (<c>TPS1</c>), toda la serie usa ese
        /// texto y el final puede darse con él o sin él.
        /// </summary>
        public static SequenceResult Interval(IEnumerable<PointRecord> points, string start, string end, int step)
        {
            var res = new SequenceResult();
            string prefix, digits;
            long first, last;
            if (!Split(start, out prefix, out digits) || !long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out first))
            { res.Error = "El punto inicial tiene que acabar en un número."; return res; }
            if (!EndNumber(end, prefix, out last)) { res.Error = "El punto final tiene que ser un número."; return res; }
            if (step == 0) { res.Error = "El intervalo no puede ser cero."; return res; }
            if (first != last && Math.Sign(last - first) != Math.Sign(step))
            { res.Error = "El intervalo tiene el signo al revés: del " + first + " no se llega al " + last + " de " + step + " en " + step + "."; return res; }
            if ((last - first) / step > MaxSteps) { res.Error = "El intervalo tiene demasiados números."; return res; }

            var byName = new Dictionary<string, PointRecord>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in points)
            {
                string name = (p.Name ?? "").Trim();
                if (name.Length > 0 && !byName.ContainsKey(name)) byName[name] = p;
            }
            // con ceros a la izquierda (007) los nombres conservan el ancho
            int width = digits.Length > 1 && digits[0] == '0' ? digits.Length : 0;
            for (long n = first; step > 0 ? n <= last : n >= last; n += step)
            {
                PointRecord p;
                if (byName.TryGetValue(prefix + n.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0'), out p)) res.Points.Add(p);
            }
            if (res.Points.Count < 2)
            {
                res.Error = res.Points.Count == 0 ? "No hay ningún punto en ese intervalo." : "En ese intervalo solo hay un punto: no hay línea que dibujar.";
                res.Points.Clear();
            }
            return res;
        }

        /// <summary>Parte un nombre en el texto de delante y las cifras del final.</summary>
        internal static bool Split(string name, out string prefix, out string digits)
        {
            string s = (name ?? "").Trim();
            int i = s.Length;
            while (i > 0 && s[i - 1] >= '0' && s[i - 1] <= '9') i--;
            prefix = s.Substring(0, i);
            digits = s.Substring(i);
            return digits.Length > 0;
        }

        static bool EndNumber(string end, string prefix, out long number)
        {
            string s = (end ?? "").Trim();
            if (prefix.Length > 0 && s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) s = s.Substring(prefix.Length);
            return long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }
    }
}
