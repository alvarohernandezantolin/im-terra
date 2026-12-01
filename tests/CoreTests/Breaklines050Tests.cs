using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // ------------------------------------------------------------------ datos y volcados de el programa de referencia (Paso 0 de la 050)

        static string K050(string file) { return Pruebas25(Path.Combine("roturas_050", file)); }

        static double N050(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Los puntos de <c>Demo1.pun</c> tal como los tenía el programa de referencia: <c>nombre|código|x y z|nivel</c>.</summary>
        static List<PointRecord> Points050()
        {
            var res = new List<PointRecord>();
            foreach (string raw in File.ReadAllLines(K050("puntos050.txt")))
            {
                var f = raw.Split('|');
                var c = f[2].Split(' ');
                res.Add(new PointRecord { Name = f[0], Code = f[1], X = N050(c[0]), Y = N050(c[1]), Z = N050(c[2]) });
            }
            return res;
        }

        sealed class Dump050
        {
            public string Type, Layer;
            public bool Closed;
            public List<XYZ> Pts = new List<XYZ>();
        }

        /// <summary>Lee un volcado de <c>util050.lsp</c>: una línea de cabecera por entidad y una sangrada por vértice (<c>x y [z|-]</c>).</summary>
        static List<Dump050> ReadDump050(string name)
        {
            var res = new List<Dump050>();
            double elevation = 0;
            foreach (string raw in File.ReadAllLines(K050(name + ".txt")))
            {
                if (raw.Trim().Length == 0) continue;
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (!raw.StartsWith("    ", StringComparison.Ordinal))
                {
                    Func<string, string> field = key => f.Where(x => x.StartsWith(key + "=", StringComparison.Ordinal)).Select(x => x.Substring(key.Length + 1)).FirstOrDefault();
                    elevation = field("elev") == null ? 0 : N050(field("elev"));
                    res.Add(new Dump050 { Type = f[0], Layer = field("capa"), Closed = field("flags") != null && (int.Parse(field("flags"), CultureInfo.InvariantCulture) & 1) != 0 });
                    continue;
                }
                double z = f.Length > 2 && f[2] != "-" && !f[2].StartsWith("bulge", StringComparison.Ordinal) ? N050(f[2]) : elevation;
                res[res.Count - 1].Pts.Add(new XYZ(N050(f[0]), N050(f[1]), z));
            }
            return res;
        }

        static void Same050(IList<XYZ> got, IList<XYZ> want, string what, double tol = 0.001, bool z = true)
        {
            string text = " (IM-Terra: " + string.Join(" · ", got.Select(p => p.ToString())) + ")";
            Check(got.Count == want.Count, what + ": " + got.Count + " vértices y el programa de referencia tiene " + want.Count + text);
            for (int i = 0; i < got.Count; i++)
                Check(Math.Abs(got[i].X - want[i].X) <= tol && Math.Abs(got[i].Y - want[i].Y) <= tol && (!z || Math.Abs(got[i].Z - want[i].Z) <= tol),
                    what + ", vértice " + i + ": " + got[i] + " y el programa de referencia " + want[i]);
        }

        static string Names050(IEnumerable<PointRecord> pts) { return string.Join(",", pts.Select(p => p.Name)); }

        static PointRecord Pt050(string name, double x, double y, double z = 0, string code = "") { return new PointRecord { Name = name, X = x, Y = y, Z = z, Code = code }; }

        // ------------------------------------------------------------------ T1: puntos, números, intervalo y arco

        static void TestPointSequence()
        {
            var pts = new[] { 2, 3, 5, 6, 8, 9, 10, 11, 12 }.Select(n => Pt050(n.ToString(), n, 0, 100 + n)).ToList();

            Check(PointSequence.Nearest(pts, 5.4, 1).Name == "5", "el más cercano en planta");
            Check(PointSequence.Nearest(pts, 5000, 0).Name == "12", "a cualquier distancia");
            Check(PointSequence.Nearest(new List<PointRecord>(), 0, 0) == null, "sin puntos");

            var twice = new List<PointRecord> { Pt050("a1", 0, 0), Pt050("A1", 1, 0), Pt050("7", 2, 0) };
            int repeated;
            Check(PointSequence.ByName(twice, " A1 ", out repeated) == twice[0] && repeated == 1, "por nombre: el primero, sin distinguir mayúsculas, y dice cuántos más hay");
            Check(PointSequence.ByName(twice, "99", out repeated) == null, "un nombre que no existe");

            var r = PointSequence.Interval(pts, "2", "7", 1);
            Check(r.Error == null && Names050(r.Points) == "2,3,5,6", "huecos y final que falta: " + Names050(r.Points));
            Check(Names050(PointSequence.Interval(pts, "12", "8", -2).Points) == "12,10,8", "intervalo negativo");
            Check(Names050(PointSequence.Interval(pts, "4", "9", 1).Points) == "5,6,8,9", "inicial que falta");
            var wrong = PointSequence.Interval(pts, "2", "9", -1);
            Check(wrong.Error != null && wrong.Points.Count == 0, "signo al revés");
            Check(PointSequence.Interval(pts, "2", "9", 0).Error != null, "intervalo cero");
            Check(PointSequence.Interval(pts, "12", "40", 1).Error != null, "con un solo punto no hay línea");
            Check(PointSequence.Interval(pts, "ABC", "9", 1).Error != null && PointSequence.Interval(pts, "2", "x", 1).Error != null, "sin número");
            Check(PointSequence.DefaultStep("12", "8") == -1 && PointSequence.DefaultStep("2", "7") == 1, "intervalo propuesto");

            var named = new List<PointRecord> { Pt050("TPS1", 0, 0), Pt050("TPS2", 1, 0), Pt050("3", 2, 0), Pt050("TPS16", 3, 0), Pt050("TPS007", 4, 0), Pt050("TPS008", 5, 0) };
            Check(Names050(PointSequence.Interval(named, "TPS1", "16", 1).Points) == "TPS1,TPS2,TPS16", "con el prefijo del inicial: el «3» sin prefijo no entra");
            Check(Names050(PointSequence.Interval(named, "tps1", "TPS16", 1).Points) == "TPS1,TPS2,TPS16", "el final también puede llevar el prefijo");
            Check(Names050(PointSequence.Interval(named, "TPS007", "8", 1).Points) == "TPS007,TPS008", "con ceros a la izquierda");

            var line = new List<PointRecord>();
            Check(PointSequence.Append(line, pts[0]) && !PointSequence.Append(line, pts[0]) && PointSequence.Append(line, pts[1]) && PointSequence.Append(line, pts[0]), "no repite el punto seguido; sí más tarde");
            Check(line.Count == 3, "tres vértices");
            var v = PointSequence.Vertex(Pt050("z", 1, 2, double.NaN));
            Check(v.X == 1 && v.Y == 2 && v.Z == 0, "un punto sin cota va a 0");
        }

        static void TestPointSequenceOracle()
        {
            var pts = Points050();
            var line = new List<PointRecord>();
            int repeated;
            foreach (string name in new[] { "2", "3", "80", "80", "10" }) PointSequence.Append(line, PointSequence.ByName(pts, name, out repeated));
            var typed = ReadDump050("v2_numeros");
            Check(typed.Count == 1 && typed[0].Closed, "v2: una polilínea cerrada");
            Same050(line.Select(PointSequence.Vertex).ToList(), typed[0].Pts, "v2, por números");

            var interval = ReadDump050("v3_intervalo");
            Same050(PointSequence.Interval(pts, "2", "7", 1).Points.Select(PointSequence.Vertex).ToList(), interval[1].Pts, "v3 (2, 7, 1)");
            Same050(PointSequence.Interval(pts, "12", "8", -2).Points.Select(PointSequence.Vertex).ToList(), interval[2].Pts, "v3 (12, 8, -2)");
            Same050(PointSequence.Interval(pts, "4", "9", 1).Points.Select(PointSequence.Vertex).ToList(), interval[3].Pts, "v3 (4, 9, 1)");

            // el más cercano a lo que se tecleó en el programa de referencia (v8: cerca de los puntos 8 y 9)
            var near = new[] { PointSequence.Nearest(pts, 266, 301), PointSequence.Nearest(pts, 270, 311) };
            Same050(near.Select(PointSequence.Vertex).ToList(), ReadDump050("v8_cercano_recto")[1].Pts, "v8, punto más cercano");
        }

        static void TestThreePointArc()
        {
            XYZ a = new XYZ(0, 0, 10), m = new XYZ(5, 5, 12), b = new XYZ(10, 0, 20);
            foreach (var way in new[] { Tuple.Create(a, m, b), Tuple.Create(b, m, a) })
            {
                var arc = ThreePointArc.Build(way.Item1, way.Item2, way.Item3, 0.05);
                Check(CurveGeom.Dist(arc[0], way.Item1) < 1e-9 && CurveGeom.Dist(arc[arc.Count - 1], way.Item3) < 1e-9, "empieza y acaba en sus puntos");
                Check(arc.All(p => Math.Abs(CurveGeom.Dist(p, new XYZ(5, 0, 0)) - 5) < 1e-9), "todos en la circunferencia (centro 5,0 y radio 5)");
                for (int i = 1; i < arc.Count; i++)
                    Check(5 - CurveGeom.Dist(CurveGeom.Lerp(arc[i - 1], arc[i], 0.5), new XYZ(5, 0, 0)) <= 0.05 + 1e-9, "flecha de 0,05 como mucho");
                int at = arc.FindIndex(p => CurveGeom.Dist(p, m) < 1e-9);
                Check(at > 0 && Math.Abs(arc[at].Z - 12) < 1e-9, "pasa por el punto medio, con su cota");
                Check(arc.All(p => p.Y >= -1e-9), "por el lado del punto de paso");
                Check(Math.Abs(arc[0].Z - way.Item1.Z) < 1e-9 && Math.Abs(arc[arc.Count - 1].Z - way.Item3.Z) < 1e-9, "cotas de los extremos");
                // las cotas se reparten por la longitud del arco: a media longitud de un cuarto, media diferencia
                var half = arc[at / 2];
                double share = Math.Acos(Math.Max(-1, Math.Min(1, ((way.Item1.X - 5) * (half.X - 5) + way.Item1.Y * half.Y) / 25))) / (Math.PI / 2);
                Check(Math.Abs(half.Z - (way.Item1.Z + (12 - way.Item1.Z) * share)) < 1e-9, "cota según la longitud recorrida");
            }
            var straight = ThreePointArc.Build(new XYZ(0, 0, 1), new XYZ(1, 0, 2), new XYZ(2, 0, 3), 0.05);
            Check(straight.Count == 3 && straight[1].Z == 2, "alineados: dos tramos rectos");
            Check(ThreePointArc.Build(a, a, b, 0.05).Count == 2, "punto de paso repetido: un tramo recto");
        }
    }
}
