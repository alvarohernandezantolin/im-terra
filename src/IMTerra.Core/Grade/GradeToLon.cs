using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Punto del perfil que escribe <i>Copiar Rasante a Terreno</i>: código «V.», «T.E.», «T.S.» o vacío.</summary>
    public sealed class GradeLonPoint
    {
        public double Pk, Elevation;
        public string Code = "";
    }

    /// <summary>
    /// Rasantes ▸ Utilidades ▸ <i>Copiar Rasante a Terreno</i> (spec 063, RF-3; §82): la rasante como perfil longitudinal <c>.LON</c>, con un punto cada
    /// <i>intervalo</i> desde el PK inicial en todo el tramo, más los vértices («V.», con la cota sobre la curva) y las tangencias («T.E.», «T.S.»).
    /// El texto es el de el programa de referencia (<c>%.3f %.3f %-4s</c>, CRLF, sin cabecera), distinto del de ancho fijo de <see cref="LonFile"/> (plan P-4).
    /// </summary>
    public static class GradeToLon
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<GradeLonPoint> Points(GradeLine line, double start, double end, double interval)
        {
            if (!(interval > 0)) throw new ArgumentException("El intervalo debe ser positivo.");
            if (line.Vertices.Count < 2) throw new ArgumentException("La rasante necesita al menos dos vértices.");
            start = Math.Max(start, line.StartPk); end = Math.Min(end, line.EndPk);
            if (end < start) throw new ArgumentException("El tramo está fuera de la rasante o el PK final es menor que el inicial.");
            var pts = new List<GradeLonPoint>();
            Func<double, bool> inside = p => p >= start - 1e-9 && p <= end + 1e-9;
            for (int k = 0; start + k * interval <= end + 1e-9; k++) pts.Add(new GradeLonPoint { Pk = start + k * interval });
            pts.Add(new GradeLonPoint { Pk = end });
            var vs = line.Vertices;
            for (int i = 0; i < vs.Count; i++)
            {
                var v = vs[i];
                if (inside(v.Pk)) pts.Add(new GradeLonPoint { Pk = v.Pk, Code = "V." });
                if (i == 0 || i == vs.Count - 1 || v.Curve == GradeCurve.None || v.Parameter == 0 || v.Tangent <= 0) continue;
                if (inside(v.Pk - v.Tangent)) pts.Add(new GradeLonPoint { Pk = v.Pk - v.Tangent, Code = "T.E." });
                if (inside(v.Pk + v.Tangent)) pts.Add(new GradeLonPoint { Pk = v.Pk + v.Tangent, Code = "T.S." });
            }
            // Orden por PK; en un mismo PK queda el punto con código
            var res = new List<GradeLonPoint>();
            foreach (var p in pts.OrderBy(p => p.Pk).ThenBy(p => p.Code.Length == 0 ? 1 : 0))
            {
                if (res.Count > 0 && p.Pk - res[res.Count - 1].Pk < 1e-6) continue;
                p.Elevation = GradeQuery.ElevationAt(line, Math.Min(Math.Max(p.Pk, line.StartPk), line.EndPk));
                res.Add(p);
            }
            return res;
        }

        public static string ToText(List<GradeLonPoint> points)
        {
            var sb = new StringBuilder();
            foreach (var p in points)
                sb.Append(p.Pk.ToString("0.000", Inv)).Append(' ').Append(p.Elevation.ToString("0.000", Inv)).Append(' ').Append((p.Code ?? "").PadRight(4)).Append("\r\n");
            return sb.ToString();
        }
    }
}
