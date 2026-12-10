using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Fila del listado de una rasante.</summary>
    public sealed class GradeRow
    {
        public string Kind = "";
        public double Pk, Elevation, Slope;
        /// <summary>Kv o radio, tangente y flecha (0 si no procede).</summary>
        public double Parameter, Tangent, Sag;
        /// <summary>Cota del terreno (NaN si no hay terreno) y cota roja = terreno − rasante (desmonte +, terraplén −), como el programa de referencia (spec 063, D-5).</summary>
        public double Ground = double.NaN, Red = double.NaN;
    }

    /// <summary>Listado de una rasante con cota roja (spec 006c, RF-6).</summary>
    public static class GradeReport
    {
        /// <summary>Filas: vértices (con la cota sobre la curva), puntos de tangencia y, si interval &gt; 0, un PK cada «interval» desde el inicio.
        /// Ordenadas por PK. <paramref name="ground"/> da la cota del terreno en un PK (NaN = sin dato); puede ser null.</summary>
        public static List<GradeRow> Rows(GradeLine line, bool vertices, bool tangents, double interval, Func<double, double> ground)
        {
            var rows = new List<GradeRow>();
            var vs = line.Vertices;
            if (vs.Count < 2) return rows;
            for (int i = 0; i < vs.Count; i++)
            {
                var v = vs[i];
                bool curve = v.Curve != GradeCurve.None && v.Parameter != 0 && i > 0 && i < vs.Count - 1;
                if (vertices) rows.Add(Make(line, curve ? "Vértice" : (i == 0 ? "Inicio" : i == vs.Count - 1 ? "Fin" : "Vértice"), v.Pk, curve ? v : null, ground));
                if (tangents && curve)
                {
                    rows.Add(Make(line, "Tangencia de entrada", v.Pk - v.Tangent, null, ground));
                    rows.Add(Make(line, "Tangencia de salida", v.Pk + v.Tangent, null, ground));
                }
            }
            if (interval > 0)
                for (double pk = vs[0].Pk; pk <= vs[vs.Count - 1].Pk + 1e-9; pk += interval)
                    rows.Add(Make(line, "Intervalo", Math.Min(pk, vs[vs.Count - 1].Pk), null, ground));
            rows.Sort((a, b) => a.Pk.CompareTo(b.Pk));
            return rows;
        }

        static GradeRow Make(GradeLine line, string kind, double pk, GradeVertex v, Func<double, double> ground)
        {
            var r = new GradeRow { Kind = kind, Pk = pk };
            double z, s;
            GradeQuery.Eval(line, pk, out z, out s);
            r.Elevation = z; r.Slope = s;
            if (v != null) { r.Parameter = v.Parameter; r.Tangent = v.Tangent; r.Sag = v.Sag; }
            if (ground != null)
            {
                double g = ground(pk);
                if (!double.IsNaN(g) && !double.IsNaN(z)) { r.Ground = g; r.Red = g - z; }
            }
            return r;
        }

        /// <summary>Máximos de la cota roja: terraplén (el valor más negativo) y desmonte (el más positivo); NaN si no hay.</summary>
        public static void RedExtremes(List<GradeRow> rows, out double maxFill, out double maxCut, out double fillPk, out double cutPk)
        {
            maxFill = double.NaN; maxCut = double.NaN; fillPk = double.NaN; cutPk = double.NaN;
            foreach (var r in rows)
            {
                if (double.IsNaN(r.Red)) continue;
                if (r.Red < 0 && (double.IsNaN(maxFill) || r.Red < maxFill)) { maxFill = r.Red; fillPk = r.Pk; }
                if (r.Red > 0 && (double.IsNaN(maxCut) || r.Red > maxCut)) { maxCut = r.Red; cutPk = r.Pk; }
            }
        }

        /// <summary>Texto del listado (columnas Tipo, PK, Cota, Kv/Radio, Tangente, Flecha, Pendiente y, con terreno, Terreno y Cota roja).</summary>
        public static string ToText(GradeLine line, List<GradeRow> rows)
        {
            var ci = CultureInfo.InvariantCulture;
            bool g = rows.Exists(r => !double.IsNaN(r.Ground));
            var sb = new StringBuilder();
            sb.AppendLine("Rasante " + line.Name + ": " + line.Vertices.Count + " vértices, PK " + line.StartPk.ToString("0.000", ci) + " a " + line.EndPk.ToString("0.000", ci));
            sb.AppendLine(string.Format(ci, "{0,-21}{1,12}{2,12}{3,10}{4,10}{5,8}{6,11}", "Tipo", "PK", "Cota", "Kv/Radio", "Tangente", "Flecha", "Pendiente") + (g ? string.Format(ci, "{0,12}{1,12}", "Terreno", "Cota roja") : ""));
            foreach (var r in rows)
            {
                sb.Append(string.Format(ci, "{0,-21}{1,12:0.000}{2,12:0.000}{3,10:0.###}{4,10:0.000}{5,8:0.000}{6,11:0.000000}", r.Kind, r.Pk, r.Elevation, r.Parameter, r.Tangent, r.Sag, r.Slope));
                if (g) sb.Append(double.IsNaN(r.Ground) ? string.Format(ci, "{0,12}{1,12}", "-", "-") : string.Format(ci, "{0,12:0.000}{1,12:0.000}", r.Ground, r.Red));
                sb.AppendLine();
            }
            if (g)
            {
                double mf, mc, pf, pc;
                RedExtremes(rows, out mf, out mc, out pf, out pc);
                sb.AppendLine("Máximo terraplén: " + (double.IsNaN(mf) ? "-" : mf.ToString("0.000", ci) + " en PK " + pf.ToString("0.000", ci)));
                sb.AppendLine("Máximo desmonte: " + (double.IsNaN(mc) ? "-" : mc.ToString("0.000", ci) + " en PK " + pc.ToString("0.000", ci)));
            }
            return sb.ToString();
        }
    }
}
