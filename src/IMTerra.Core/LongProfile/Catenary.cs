using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un apoyo colocado sobre el perfil: PK, cota del terreno y cota de la cabeza.</summary>
    public sealed class CatenaryPost
    {
        public string Name;
        public double Pk, Ground, Head;
        public bool Suspension;
    }

    /// <summary>Un punto de la catenaria (PK, cota).</summary>
    public sealed class CatenaryPoint
    {
        public double Pk, Z;
    }

    /// <summary>Un punto que no cumple la distancia mínima: Diferencia = Z catenaria − Z terreno − distancia mínima (&lt; 0).</summary>
    public sealed class CatenaryError
    {
        public double Pk, ZCatenary, ZGround, Difference;
    }

    /// <summary>La línea calculada: apoyos ordenados, puntos de la curva y avisos.</summary>
    public sealed class CatenaryLine
    {
        public readonly List<CatenaryPost> Supports = new List<CatenaryPost>();
        public readonly List<CatenaryPoint> Points = new List<CatenaryPoint>();
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>Catenaria de una línea eléctrica sobre un perfil longitudinal (spec 064c, RF-2 a RF-5). Como el programa de referencia, cada vano es la
    /// catenaria z = K·cosh((PK − m)/K) + c que pasa por las cabezas de sus dos apoyos (terreno + altura libre); la cadena de aisladores
    /// y el ángulo no intervienen.</summary>
    public static class Catenary
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Vano entre (a, za) y (b, zb) con parámetro K: devuelve m (PK del vértice) y c, en forma cerrada.</summary>
        public static void Span(double a, double za, double b, double zb, double k, out double m, out double c)
        {
            if (!(k > 0)) throw new ArgumentException("El parámetro K debe ser positivo.");
            double half = (b - a) / (2 * k);
            m = Math.Abs(half) < 1e-15 ? (a + b) / 2 : (a + b) / 2 - k * Asinh((zb - za) / (2 * k * Math.Sinh(half)));
            c = za - k * Math.Cosh((a - m) / k);
        }

        public static double SpanZ(double pk, double m, double c, double k) { return k * Math.Cosh((pk - m) / k) + c; }

        static double Asinh(double x) { return Math.Log(x + Math.Sqrt(x * x + 1)); }

        /// <summary>Cota del terreno en un PK, interpolada entre los vértices (NaN fuera del perfil).</summary>
        public static double GroundAt(IList<LonPoint> terrain, double pk)
        {
            if (terrain == null || terrain.Count == 0) return double.NaN;
            const double eps = 1e-6;
            if (pk < terrain[0].Pk - eps || pk > terrain[terrain.Count - 1].Pk + eps) return double.NaN;
            for (int i = 1; i < terrain.Count; i++)
            {
                var p = terrain[i - 1]; var q = terrain[i];
                if (pk <= q.Pk + eps)
                {
                    double d = q.Pk - p.Pk;
                    if (d <= 1e-12) return q.Elevation;
                    double t = Math.Max(0, Math.Min(1, (pk - p.Pk) / d));
                    return p.Elevation + (q.Elevation - p.Elevation) * t;
                }
            }
            return terrain[terrain.Count - 1].Elevation;
        }

        /// <summary>Apoyos sobre el terreno y puntos de la curva: en cada vano, desde su apoyo inicial cada <paramref name="step"/> m de PK,
        /// y el apoyo final de la línea (sin repetir los de los apoyos intermedios).</summary>
        public static CatenaryLine Build(CatenaryDoc doc, IList<LonPoint> terrain, double step)
        {
            var line = new CatenaryLine();
            if (!(step > 0)) step = 0.5;
            var sorted = doc.Supports.Select((s, i) => new { s, i }).OrderBy(x => x.s.Pk).ThenBy(x => x.i).Select(x => x.s).ToList();
            foreach (var s in sorted)
            {
                double g = GroundAt(terrain, s.Pk);
                if (double.IsNaN(g)) { line.Warnings.Add("El apoyo «" + s.Name + "» (PK " + s.Pk.ToString("0.000", Inv) + ") está fuera del perfil: no se tiene en cuenta."); continue; }
                line.Supports.Add(new CatenaryPost { Name = s.Name, Pk = s.Pk, Ground = g, Head = g + s.Height, Suspension = s.Suspension });
            }
            for (int i = 1; i < line.Supports.Count; i++)
                if (Math.Abs(line.Supports[i].Pk - line.Supports[i - 1].Pk) < 1e-6)
                    line.Warnings.Add("Los apoyos «" + line.Supports[i - 1].Name + "» y «" + line.Supports[i].Name + "» están en el mismo PK: entre ellos no hay vano.");
            if (line.Supports.Count < 2) { line.Warnings.Add("Hacen falta al menos dos apoyos sobre el perfil para calcular la catenaria."); return line; }
            if (!(doc.K > 0)) { line.Warnings.Add("El parámetro K debe ser positivo."); return line; }
            for (int i = 1; i < line.Supports.Count; i++)
            {
                var a = line.Supports[i - 1]; var b = line.Supports[i];
                if (b.Pk - a.Pk < 1e-6) continue;
                double m, c;
                Span(a.Pk, a.Head, b.Pk, b.Head, doc.K, out m, out c);
                int n = (int)Math.Ceiling((b.Pk - a.Pk) / step - 1e-9);
                for (int j = 0; j < n; j++)
                {
                    double pk = a.Pk + j * step;
                    line.Points.Add(new CatenaryPoint { Pk = pk, Z = j == 0 ? a.Head : SpanZ(pk, m, c, doc.K) });
                }
            }
            var last = line.Supports[line.Supports.Count - 1];
            line.Points.Add(new CatenaryPoint { Pk = last.Pk, Z = last.Head });
            return line;
        }

        /// <summary>Puntos de la curva que no cumplen la distancia mínima al terreno (Diferencia &lt; 0).</summary>
        public static List<CatenaryError> Verify(CatenaryLine line, IList<LonPoint> terrain, double minClearance)
        {
            var res = new List<CatenaryError>();
            foreach (var p in line.Points)
            {
                double g = GroundAt(terrain, p.Pk);
                if (double.IsNaN(g)) continue;
                double d = p.Z - g - minClearance;
                if (d < 0) res.Add(new CatenaryError { Pk = p.Pk, ZCatenary = p.Z, ZGround = g, Difference = d });
            }
            return res;
        }

        /// <summary>Lista «Catenaria. Errores de distancia» de el programa de referencia.</summary>
        public static ListingTable ErrorTable(IList<CatenaryError> errors)
        {
            var t = new ListingTable("Catenaria. Errores de distancia");
            t.Columns.Add(new ListingColumn("Pk", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Z Catenaria", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Z Terreno", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Diferencia", ListingAlign.Right, 3));
            foreach (var e in errors) t.AddRow(e.Pk, e.ZCatenary, e.ZGround, e.Difference);
            return t;
        }

        /// <summary>«Catenaria. Listados de Vanos» de el programa de referencia: los parámetros y la tabla de apoyos.</summary>
        public static List<ListingTable> ListingTables(CatenaryDoc doc)
        {
            var p = new ListingTable("Catenaria. Listados de Vanos");
            p.Columns.Add(new ListingColumn("Parámetros", ListingAlign.Left, 3));
            p.Columns.Add(new ListingColumn("", ListingAlign.Right, 3));
            p.AddRow("K", doc.K);
            p.AddRow("Distancia mínima al Terreno", doc.MinClearance);
            p.AddRow("Longitud Cadena Aisladores", doc.Insulator);
            var s = new ListingTable("Catenaria. Apoyos");
            s.Columns.Add(new ListingColumn("Nombre", ListingAlign.Right, -1));
            s.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            s.Columns.Add(new ListingColumn("Altura", ListingAlign.Right, 3));
            s.Columns.Add(new ListingColumn("Ángulo (g)", ListingAlign.Right, 3));
            s.Columns.Add(new ListingColumn("Tipo", ListingAlign.Right, -1));
            foreach (var a in doc.Supports) s.AddRow(a.Name, a.Pk, a.Height, a.Angle, a.Suspension ? "Suspensión" : "Amarre");
            return new List<ListingTable> { p, s };
        }

        /// <summary>Nombre del apoyo siguiente: el mayor número usado + 1 (como el cuadro de el programa de referencia).</summary>
        public static string NextName(IEnumerable<CatenarySupport> supports)
        {
            int max = 0;
            foreach (var s in supports) { int v; if (int.TryParse(s.Name, NumberStyles.Integer, Inv, out v)) max = Math.Max(max, v); }
            return (max + 1).ToString(Inv);
        }
    }
}
