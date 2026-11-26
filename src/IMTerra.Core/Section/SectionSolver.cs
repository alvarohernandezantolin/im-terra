using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Cálculo de la sección de proyecto de un PK (spec 007, RF-3 a RF-6).</summary>
    public static class SectionSolver
    {
        /// <summary>
        /// Sección de proyecto en un PK: plataforma desde la cota de rasante <paramref name="z0"/>, subrasante, pie de firme y taludes hasta el terreno.
        /// </summary>
        /// <param name="leftPercent">Pendiente de los vectores peraltables a la izquierda (% hacia fuera; −2 = baja un 2 %).</param>
        /// <param name="rightPercent">Ídem a la derecha.</param>
        /// <param name="leftWidening">Sobreancho a la izquierda (se suma al carril).</param>
        /// <param name="rightWidening">Ídem a la derecha.</param>
        /// <param name="terrain">Transversal del terreno (desplazamiento, cota) de izquierda a derecha.</param>
        /// <param name="subgradeLevel">true = nivel de la subrasante (terreno modificado «Tierra»): el firme en vez de la plataforma.</param>
        public static ProjectSection Solve(TypicalSection section, double pk, double z0, double leftPercent, double rightPercent,
            double leftWidening, double rightWidening, IList<TraPoint> terrain, bool subgradeLevel)
        {
            if (section == null) throw new ArgumentException("falta la sección tipo");
            var res = new ProjectSection { Pk = pk };
            double q = section.SubgradePercent / 100.0;
            var eje = new SectionPoint { Offset = 0, Elevation = subgradeLevel ? z0 - section.FirmThickness : z0, Code = "0" };
            var left = Side(section, pk, z0, -1, leftPercent, leftWidening, terrain, subgradeLevel, res);
            var right = Side(section, pk, z0, +1, rightPercent, rightWidening, terrain, subgradeLevel, res);
            for (int i = left.Count - 1; i >= 0; i--) res.Points.Add(left[i]);
            res.Points.Add(eje);
            res.Points.AddRange(right);
            return res;
        }


        /// <summary>
        /// Puntos de la plataforma de un lado, de dentro hacia fuera, sin terreno ni taludes (spec 032b1, RF-4): desplazamiento al eje (con signo: negativo a la izquierda),
        /// cota y código de cada fin de vector, con la misma regla que <see cref="Solve"/> (el sobreancho se suma al último carril; los vectores peraltables toman el
        /// peralte y el resto su pendiente).
        /// </summary>
        /// <param name="side">−1 izquierda, +1 derecha.</param>
        public static List<SectionPoint> Platform(TypicalSection sec, int side, double z0, double percent, double widening)
        {
            if (sec == null) throw new ArgumentException("falta la sección tipo");
            var pts = new List<SectionPoint>();
            var vectors = side < 0 ? sec.Left : sec.Right;
            int lastLane = -1;
            for (int i = 0; i < vectors.Count; i++) if (vectors[i].Kind == PlatformKind.Lane) lastLane = i;
            double u0 = 0, z = z0;
            for (int i = 0; i < vectors.Count; i++)
            {
                var v = vectors[i];
                double dx = v.Dx + (i == lastLane ? widening : 0);
                double slope = (v.Superelevated ? percent : v.SlopePercent) / 100.0;
                u0 += dx; z += slope * dx;
                pts.Add(new SectionPoint { Offset = side * u0, Elevation = z, Code = v.Code });
            }
            return pts;
        }
        static string F(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>Puntos de un lado del eje, de dentro hacia fuera (s = −1 izquierda, +1 derecha).</summary>
        static List<SectionPoint> Side(TypicalSection sec, double pk, double z0, int s, double percent, double widening,
            IList<TraPoint> terrain, bool subgradeLevel, ProjectSection res)
        {
            var pts = new List<SectionPoint>();
            string lado = s < 0 ? "izquierda" : "derecha";
            var vectors = s < 0 ? sec.Left : sec.Right;
            double q = sec.SubgradePercent / 100.0, e = sec.FirmThickness, f = sec.FirmRatio;
            double qs = percent > 0 ? q : -q; // la subrasante sube o baja hacia fuera como el peralte (deducido de el programa de referencia)
            Func<double, double> zs = u => z0 - e + qs * u; // subrasante a u metros del eje

            // plataforma: el sobreancho se suma al último carril
            int lastLane = -1;
            for (int i = 0; i < vectors.Count; i++) if (vectors[i].Kind == PlatformKind.Lane) lastLane = i;
            double u0 = 0, z = z0;
            for (int i = 0; i < vectors.Count; i++)
            {
                var v = vectors[i];
                double dx = v.Dx + (i == lastLane ? widening : 0);
                double slope = (v.Superelevated ? percent : v.SlopePercent) / 100.0;
                u0 += dx; z += slope * dx;
                pts.Add(new SectionPoint { Offset = s * u0, Elevation = subgradeLevel ? zs(u0) : z, Code = v.Code });
            }
            double ub = u0, zb = z; // borde de la plataforma

            // pie de firme: el talud de firme desde el borde corta la subrasante
            double den = 1 + qs * f;
            double t = e <= 0 ? 0 : (den > 1e-9 ? (zb - zs(ub)) / den : -1); // sin firme (espesor 0): el pie es el borde de la plataforma (spec 032d)
            if (e > 0 && t <= 1e-9)

            {
                res.Warnings.Add("PK " + F(pk) + ", " + lado + ": la plataforma queda por debajo de la subrasante; no hay pie de firme");
                return pts;
            }
            double up = ub + f * t, zp = zb - t;

            // terreno hacia fuera
            var ter = Outward(terrain, s);
            if (ter.Count == 0)
            {
                res.Warnings.Add("PK " + F(pk) + ", " + lado + ": no hay terreno a ese lado");
                pts.Add(new SectionPoint { Offset = s * up, Elevation = zp, Code = "80" });
                return pts;
            }
            double uEnd = ter[ter.Count - 1][0];
            if (uEnd < up - 1e-9)
            {
                // el terreno acaba antes del pie: la sección se corta en el último punto del terreno (80,99 sobre el talud de firme y 100 en el terreno)
                if (uEnd > ub)
                    pts.Add(new SectionPoint { Offset = s * uEnd, Elevation = subgradeLevel ? zs(uEnd) : zb - (uEnd - ub) / f, Code = "80,99" });
                pts.Add(new SectionPoint { Offset = s * uEnd, Elevation = ter[ter.Count - 1][1], Code = "100" });
                res.Warnings.Add("PK " + F(pk) + ", " + lado + ": el terreno acaba antes del pie de firme (" + F(uEnd) + " m del eje)");
                return pts;
            }

            double zt = ZAt(ter, up);
            double diff = zt - zp;
            if (Math.Abs(diff) <= 2e-3)
            {
                pts.Add(new SectionPoint { Offset = s * up, Elevation = zp, Code = diff >= 0 ? "80,139" : "80,119" });
                return pts;
            }
            pts.Add(new SectionPoint { Offset = s * up, Elevation = zp, Code = "80" });
            if (sec.SlopeSides != SlopeSide.Both && (sec.SlopeSides == SlopeSide.Left) != (s < 0)) return pts; // sin talud en este lado (bocina: solo en el exterior)
            bool cut = diff > 0;
            var table = cut ? sec.Cut : sec.Fill;
            double ratio = Ratio(table, 0);
            // cuneta (spec 038, RF-2): solo en desmonte; el talud arranca del borde exterior de la cuneta
            double su = up, sz = zp;
            var ditch = s < 0 ? sec.DitchLeft : sec.DitchRight;
            if (cut && ditch.Count > 0)
            {
                foreach (var dp in ditch) pts.Add(new SectionPoint { Offset = s * (up + dp.Dx), Elevation = zp + dp.Dz, Code = "150" });
                su = up + ditch[ditch.Count - 1].Dx; sz = zp + ditch[ditch.Count - 1].Dz;
            }
            double uc = double.NaN, zc = double.NaN;
            for (int iter = 0; iter < 4; iter++)
            {
                if (!Intersect(ter, su, sz, cut, ratio, sec.MaxDistance, out uc, out zc)) { uc = double.NaN; break; }
                double nr = Ratio(table, Math.Abs(zc - zp));
                if (Math.Abs(nr - ratio) < 1e-12) break;
                ratio = nr;
            }
            if (double.IsNaN(uc))
            {
                res.Warnings.Add("PK " + F(pk) + ", " + lado + ": el talud de " + (cut ? "desmonte" : "terraplén") + " no corta el terreno" + (uEnd > su + sec.MaxDistance ? " dentro de " + F(sec.MaxDistance) + " m" : ""));
                // cierra en el último punto del terreno sobre la línea del talud
                double ue = Math.Min(uEnd, su + sec.MaxDistance);
                pts.Add(new SectionPoint { Offset = s * ue, Elevation = sz + (cut ? 1 : -1) * (ue - su) / ratio, Code = "100" });
                return pts;
            }
            pts.Add(new SectionPoint { Offset = s * uc, Elevation = zc, Code = cut ? "139" : "119" });
            return pts;
        }

        static double Ratio(List<SlopeRow> table, double height)
        {
            double r = table.Count > 0 ? table[0].Ratio : 1;
            foreach (var row in table) if (height >= row.Height - 1e-12) r = row.Ratio;
            return r;
        }

        /// <summary>Terreno de un lado como (u, z) con u la distancia al eje hacia fuera, ascendente.</summary>
        static List<double[]> Outward(IList<TraPoint> terrain, int s)
        {
            var l = new List<double[]>();
            if (terrain != null)
                foreach (var p in terrain) l.Add(new[] { s * p.Offset, p.Elevation });
            l.Sort((a, b) => a[0].CompareTo(b[0]));
            return l;
        }

        static double ZAt(List<double[]> ter, double u)
        {
            if (u <= ter[0][0]) return ter[0][1];
            for (int i = 1; i < ter.Count; i++)
                if (ter[i][0] >= u)
                {
                    double u1 = ter[i - 1][0], u2 = ter[i][0];
                    return u2 - u1 < 1e-12 ? ter[i][1] : ter[i - 1][1] + (ter[i][1] - ter[i - 1][1]) * (u - u1) / (u2 - u1);
                }
            return ter[ter.Count - 1][1];
        }

        /// <summary>Primer corte del talud (desde (up, zp), hacia arriba si cut) con el terreno, a menos de maxDistance de up.</summary>
        static bool Intersect(List<double[]> ter, double up, double zp, bool cut, double ratio, double maxDistance, out double uc, out double zc)
        {
            double dir = cut ? 1 : -1;
            double s0 = cut ? 1 : -1; // signo de (terreno − talud) al empezar
            uc = zc = double.NaN;
            for (int i = 1; i < ter.Count; i++)
            {
                double u1 = ter[i - 1][0], u2 = ter[i][0];
                if (u2 <= up + 1e-12) continue;
                double ua = Math.Max(u1, up);
                double za = u2 - u1 < 1e-12 ? ter[i][1] : ter[i - 1][1] + (ter[i][1] - ter[i - 1][1]) * (ua - u1) / (u2 - u1);
                double fa = za - (zp + dir * (ua - up) / ratio);
                double fb = ter[i][1] - (zp + dir * (u2 - up) / ratio);
                if (s0 * fb <= 0)
                {
                    double tt = Math.Abs(fa - fb) < 1e-15 ? 0 : fa / (fa - fb);
                    uc = ua + (u2 - ua) * tt;
                    zc = zp + dir * (uc - up) / ratio;
                    return uc - up <= maxDistance + 1e-9;
                }
                if (u2 - up > maxDistance) return false;
            }
            return false;
        }
    }

    /// <summary>Lista de PK de una sección de proyecto (spec 007, RF-7).</summary>
    public static class SectionPks
    {
        /// <summary>PK de cada múltiplo del intervalo, los inicios de elemento del eje y el final (sin repetidos).</summary>
        public static List<double> Build(PlanAxis axis, double interval)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (!(interval > 0)) throw new ArgumentException("el intervalo debe ser positivo");
            double a = axis.StartPk, b = axis.EndPk;
            if ((b - a) / interval > 200000) throw new ArgumentException("demasiadas secciones: aumente el intervalo");
            var all = new List<double> { a, b };
            for (double pk = Math.Ceiling(a / interval - 1e-9) * interval; pk <= b + 1e-9; pk += interval) all.Add(pk);
            foreach (var e in axis.Elements) all.Add(e.Pk);
            all.Sort();
            var res = new List<double>();
            foreach (double pk in all)
            {
                if (pk < a - 1e-9 || pk > b + 1e-9) continue;
                if (res.Count > 0 && pk - res[res.Count - 1] < 1e-6) continue;
                res.Add(Math.Min(Math.Max(pk, a), b));
            }
            return res;
        }
    }
}
