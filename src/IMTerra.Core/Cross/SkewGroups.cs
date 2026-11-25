using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un grupo de cortes esviados: PK inicial, PK final, intervalo y esviaje en grados centesimales (spec 037a, RF-2).</summary>
    public sealed class SkewGroup
    {
        public double PkStart, PkEnd, Interval, Skew;
        public SkewGroup() { }
        public SkewGroup(double pkStart, double pkEnd, double interval, double skew) { PkStart = pkStart; PkEnd = pkEnd; Interval = interval; Skew = skew; }
    }

    /// <summary>Un corte esviado pedido: PK y esviaje.</summary>
    public sealed class SkewCut
    {
        public double Pk, Skew;
    }

    /// <summary>
    /// Grupos de cortes esviados del cuadro «Obtener Perfiles Esviados» (spec 037a, RF-2 y RF-5; <c>Funciones_probadas.md</c> §48.1):
    /// validación con los mensajes de el programa de referencia y expansión a la lista de cortes.
    /// </summary>
    public static class SkewGroups
    {
        /// <summary>Esviaje máximo en valor absoluto (gon): 100 gon = 90°, un corte paralelo al eje.</summary>
        public const double MaxSkew = 100;
        const double PkTol = 5e-4;
        const double Eps = 1e-9;

        /// <summary>
        /// Primer error de la lista, con el texto de el programa de referencia, o null si es correcta: sin grupos («No ha introducido cortes a procesar»), PK final
        /// menor o igual que el inicial, intervalo no positivo, esviaje fuera de −100 a 100 o dos cortes con el mismo PK y el mismo esviaje.
        /// </summary>
        public static string Validate(IList<SkewGroup> groups)
        {
            if (groups == null || groups.Count == 0) return "No ha introducido cortes a procesar";
            foreach (var g in groups)
            {
                if (!Finite(g.PkStart) || !Finite(g.PkEnd) || !(g.PkEnd > g.PkStart)) return "ERROR: Pks incorrectos";
                if (!Finite(g.Interval) || !(g.Interval > 0)) return "ERROR: Intervalo incorrecto";
                if (!Finite(g.Skew) || g.Skew < -MaxSkew || g.Skew > MaxSkew) return "ERROR: Esviaje incorrecto";
            }
            var cuts = ExpandUnchecked(groups);
            for (int i = 0; i < cuts.Count; i++)
                for (int j = i + 1; j < cuts.Count; j++)
                    if (Math.Abs(cuts[i].Pk - cuts[j].Pk) <= PkTol && Math.Abs(cuts[i].Skew - cuts[j].Skew) <= PkTol)
                        return "ERROR: Existen pks con esviaje duplicado";
            return null;
        }

        /// <summary>
        /// Cortes pedidos, en el orden de los grupos: PK inicial + n × intervalo y el PK final (sin duplicarlo si cae en la malla), cada uno con el
        /// esviaje de su grupo [APP §48.1: PK 10, 20, 30 y 40, 45, 50].
        /// </summary>
        /// <exception cref="ArgumentException">Si <see cref="Validate"/> da un error (el mensaje es el de el programa de referencia).</exception>
        public static List<SkewCut> Expand(IList<SkewGroup> groups)
        {
            string err = Validate(groups);
            if (err != null) throw new ArgumentException(err);
            return ExpandUnchecked(groups);
        }

        static List<SkewCut> ExpandUnchecked(IList<SkewGroup> groups)
        {
            var list = new List<SkewCut>();
            foreach (var g in groups)
            {
                if (!(g.PkEnd > g.PkStart) || !(g.Interval > 0)) continue;
                for (int i = 0; ; i++)
                {
                    double pk = g.PkStart + i * g.Interval; // n × intervalo, no una suma acumulada: sin deriva de redondeo
                    if (pk >= g.PkEnd - Eps) break;
                    list.Add(new SkewCut { Pk = pk, Skew = g.Skew });
                    if (i > 10000000) break;
                }
                list.Add(new SkewCut { Pk = g.PkEnd, Skew = g.Skew });
            }
            return list;
        }

        static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <summary>Los grupos en una sola línea para guardarlos en la configuración: <c>pkIni,pkFin,intervalo,esviaje;…</c> (cultura invariante).</summary>
        public static string FormatText(IList<SkewGroup> groups)
        {
            var sb = new StringBuilder();
            if (groups != null)
                foreach (var g in groups)
                {
                    if (sb.Length > 0) sb.Append(';');
                    sb.Append(g.PkStart.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(g.PkEnd.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                      .Append(g.Interval.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(g.Skew.ToString("R", CultureInfo.InvariantCulture));
                }
            return sb.ToString();
        }

        /// <summary>Inversa de <see cref="FormatText"/>; una cadena vacía da una lista vacía.</summary>
        /// <exception cref="FormatException">Un grupo no tiene cuatro números.</exception>
        public static List<SkewGroup> ParseText(string text)
        {
            var list = new List<SkewGroup>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (string part in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] t = part.Split(',');
                double a, b, c, d;
                if (t.Length != 4 || !RoadText.TryParseNumber(t[0].Trim(), out a) || !RoadText.TryParseNumber(t[1].Trim(), out b)
                    || !RoadText.TryParseNumber(t[2].Trim(), out c) || !RoadText.TryParseNumber(t[3].Trim(), out d))
                    throw new FormatException("Grupo de PK esviados no válido: «" + part.Trim() + "» (se esperaba «PkInicial,PkFinal,Intervalo,Esviaje»).");
                list.Add(new SkewGroup(a, b, c, d));
            }
            return list;
        }
    }

    /// <summary>
    /// Lista de PK esviados <c>.TED</c> de el programa de referencia (botones Leer y Grabar del cuadro de Obtener Perfiles Esviados; §48.1): ASCII Latin-1,
    /// CRLF, una línea por grupo <c>PkInicial,PkFinal,Intervalo,Esviaje</c> con tres decimales salvo el intervalo (forma más corta).
    /// </summary>
    public static class TedFile
    {
        public static List<SkewGroup> Read(string path)
        {
            return Parse(RoadText.ReadAllText(path), path);
        }

        public static List<SkewGroup> Parse(string text, string fileName)
        {
            var list = new List<SkewGroup>();
            var lines = RoadText.SplitLines(text);
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] t = line.Split(',');
                if (t.Length != 4) throw new RoadFormatException(fileName, i + 1, "se esperaban cuatro campos «PkInicial,PkFinal,Intervalo,Esviaje»");
                list.Add(new SkewGroup(
                    RoadText.ParseNumber(t[0].Trim(), fileName, i + 1, "PK inicial"),
                    RoadText.ParseNumber(t[1].Trim(), fileName, i + 1, "PK final"),
                    RoadText.ParseNumber(t[2].Trim(), fileName, i + 1, "intervalo"),
                    RoadText.ParseNumber(t[3].Trim(), fileName, i + 1, "esviaje")));
            }
            return list;
        }

        public static string ToText(IList<SkewGroup> groups)
        {
            if (groups == null) throw new ArgumentNullException("groups");
            var sb = new StringBuilder();
            foreach (var g in groups)
            {
                foreach (double v in new[] { g.PkStart, g.PkEnd, g.Interval, g.Skew })
                    if (double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentException("valor no finito en un grupo");
                sb.Append(RoadText.FormatFixed(g.PkStart, 0, 3)).Append(',').Append(RoadText.FormatFixed(g.PkEnd, 0, 3)).Append(',')
                  .Append(g.Interval.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(RoadText.FormatFixed(g.Skew, 0, 3)).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe un fichero existente salvo que se pida).</summary>
        public static void Write(IList<SkewGroup> groups, string path, bool overwrite)
        {
            RoadText.WriteNew(path, ToText(groups), overwrite);
        }
    }
}
