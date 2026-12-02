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
        sealed class Circle051
        {
            public string Layer;
            public double X, Y, Z, R;
        }

        /// <summary>Los círculos de un volcado: <c>CIRCLE h=… capa=… color=… centro=x y z radio=r</c>.</summary>
        static List<Circle051> ReadCircles051(string name)
        {
            var res = new List<Circle051>();
            foreach (string raw in File.ReadAllLines(K051(name + ".txt")))
            {
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 8 || f[0] != "CIRCLE") continue;
                res.Add(new Circle051
                {
                    Layer = f[2].Substring(5),
                    X = N050(f[4].Substring(7)), Y = N050(f[5]), Z = N050(f[6]),
                    R = N050(f[7].Substring(6))
                });
            }
            return res;
        }

        static List<RotMark> Marks051(RotVerifyResult r, RotErrorKind kind) { return r.Marks.Where(m => m.Kind == kind).ToList(); }

        /// <summary>Las marcas son las de los círculos de el programa de referencia, como conjunto y sin sus repetidos.</summary>
        static void SameMarks051(List<RotMark> got, List<Circle051> want, string what, double tol, bool radius)
        {
            var distinct = new List<Circle051>();
            foreach (var c in want)
                if (!distinct.Any(d => Math.Abs(d.X - c.X) < 1e-6 && Math.Abs(d.Y - c.Y) < 1e-6 && Math.Abs(d.R - c.R) < 1e-6)) distinct.Add(c);
            Func<double, string> f = v => v.ToString("F4", CultureInfo.InvariantCulture);
            string text = " (IM-Terra: " + string.Join(" · ", got.Select(m => f(m.X) + "," + f(m.Y) + "," + f(m.Z) + " r" + f(m.Radius))) + ")";
            Check(got.Count == distinct.Count, what + ": " + got.Count + " marcas y el programa de referencia tiene " + distinct.Count + text);
            foreach (var c in distinct)
                Check(got.Any(m => Math.Abs(m.X - c.X) <= tol && Math.Abs(m.Y - c.Y) <= tol && Math.Abs(m.Z - c.Z) <= tol && (!radius || Math.Abs(m.Radius - c.R) <= tol)),
                    what + ": falta " + c.X + "," + c.Y + "," + c.Z + " r" + c.R + text);
        }

        // ------------------------------------------------------------------ T3 y T4: vértices, puntos en línea, cotas y cruces

        static void TestRotVerifyOracle()
        {
            var lines = ReadDump051("w1_todo");
            var circles = ReadCircles051("w1_todo");
            var pts = Points051(false);
            var o = new RotVerifyOptions { LooseVertices = true, PointsOnLine = true, Crossings = true };
            var r = RotVerify.Run(lines, pts, o, null);

            SameMarks051(Marks051(r, RotErrorKind.LooseVertex), circles.Where(c => c.Layer == "SUP-ERROR-VERTICES").ToList(), "vértices sueltos (w1)", 0.001, false);
            SameMarks051(Marks051(r, RotErrorKind.PointOnLine), circles.Where(c => c.Layer == "PUNTOS-ERROR").ToList(), "puntos en línea (w1)", 0.001, false);
            SameMarks051(Marks051(r, RotErrorKind.Crossing), circles.Where(c => c.Layer == "SUP-ERROR-CRUCES").ToList(), "cruces (w1)", 0.001, false);
            Check(r.Polylines == 6, "polilíneas revisadas: " + r.Polylines);
            Check(r.Messages.SequenceEqual(new[] { "1 puntos en línea", "6 vértices erróneos", "2 cruces en líneas de rotura" }), "mensajes: " + string.Join(" · ", r.Messages));

            // con los puntos que creó «Crear Puntos» ya no hay vértices sueltos
            r = RotVerify.Run(lines, Points051(true), o, null);
            Check(r.Count(RotErrorKind.LooseVertex) == 0 && r.Count(RotErrorKind.Crossing) == 2, "con los puntos creados: sin vértices sueltos y los dos cruces");

            // sin ninguna clase no hay nada que decir
            r = RotVerify.Run(lines, pts, new RotVerifyOptions { LooseVertices = false, PointsOnLine = false, Crossings = false }, null);
            Check(r.Marks.Count == 0 && r.Messages.SequenceEqual(new[] { "No se han encontrado errores" }), "sin clases: «No se han encontrado errores»");
        }

        static void TestRotVerify()
        {
            // cotas distintas (D-2): solo las 3D, con su tolerancia
            var pts = new List<PointRecord> { Pt050("1", 0, 0, 10), Pt050("2", 10, 0, 20), Pt050("3", 10, 10, 30) };
            var l3 = Line051("A", true, false, 0, 0, 10.0005, 10, 0, 20.5, 10, 10, 30);
            var l2 = Line051("A", false, false, 0, 0, 99, 10, 0, 99);
            var o = new RotVerifyOptions { LooseVertices = true, PointsOnLine = false, Crossings = false, Elevations = true };
            var r = RotVerify.Run(new[] { l3, l2 }, pts, o, null);
            Check(r.Count(RotErrorKind.Elevation) == 1 && r.Count(RotErrorKind.LooseVertex) == 0, "solo el vértice (10, 0): " + string.Join(" · ", r.Messages));
            var e = Marks051(r, RotErrorKind.Elevation)[0];
            Check(Math.Abs(e.X - 10) < 1e-9 && Math.Abs(e.Y) < 1e-9 && Math.Abs(e.Z - 20.5) < 1e-9, "marca en el vértice con su cota");
            Check(r.Messages.SequenceEqual(new[] { "1 vértices con cota distinta a la de su punto" }), "mensaje: " + string.Join(" · ", r.Messages));
            o.Elevations = false;
            Check(RotVerify.Run(new[] { l3 }, pts, o, null).Count(RotErrorKind.Elevation) == 0, "sin la clase no marca");

            // un vértice suelto repetido en dos líneas se marca una vez; sin puntos todo es suelto y se avisa
            var a = Line051("A", true, false, 0, 0, 0, 5, 5, 5);
            var b = Line051("A", true, false, 5, 5, 5, 9, 9, 9);
            r = RotVerify.Run(new[] { a, b }, new List<PointRecord>(), new RotVerifyOptions { PointsOnLine = false, Crossings = false }, null);
            Check(r.Count(RotErrorKind.LooseVertex) == 3 && r.Warnings.Count == 1, "sin puntos: tres sueltos y un aviso");

            // la tolerancia vértice-punto (P-3)
            var near = new List<PointRecord> { Pt050("1", 0.004, 0, 0), Pt050("2", 5.004, 5, 0) };
            Check(RotVerify.Run(new[] { a }, near, new RotVerifyOptions { PointsOnLine = false, Crossings = false, VertexTolerance = 0.001 }, null).Count(RotErrorKind.LooseVertex) == 2, "a 4 mm con tolerancia de 1 mm: sueltos");
            Check(RotVerify.Run(new[] { a }, near, new RotVerifyOptions { PointsOnLine = false, Crossings = false, VertexTolerance = 0.01 }, null).Count(RotErrorKind.LooseVertex) == 0, "a 4 mm con tolerancia de 1 cm: no");

            // puntos en línea: uno sobre un tramo; en un vértice o a más de la tolerancia, no; con tolerancia mayor sí; cada punto una vez
            var on = new List<PointRecord> { Pt050("a", 0, 0, 1), Pt050("b", 10, 0, 2), Pt050("c", 4, 0.0005, 3), Pt050("d", 7, 0.5, 4) };
            var line = Line051("A", true, false, 0, 0, 1, 10, 0, 2);
            var line2 = Line051("B", true, false, 4, -5, 0, 4, 5, 0);
            r = RotVerify.Run(new[] { line, line2 }, on, new RotVerifyOptions { LooseVertices = false, Crossings = false }, null);
            Check(r.Count(RotErrorKind.PointOnLine) == 1 && Math.Abs(Marks051(r, RotErrorKind.PointOnLine)[0].X - 4) < 1e-9, "un punto en línea: " + r.Count(RotErrorKind.PointOnLine));
            r = RotVerify.Run(new[] { line }, on, new RotVerifyOptions { LooseVertices = false, Crossings = false, LineTolerance = 0.6 }, null);
            Check(r.Count(RotErrorKind.PointOnLine) == 2, "con 0,6 m también el (7; 0,5)");

            // cruces: en X sí; en T, en extremos comunes y paralelas no; una polilínea que se cruza a sí misma sí
            var xA = Line051("A", true, false, 0, 0, 0, 10, 10, 0);
            var xB = Line051("A", true, false, 0, 10, 0, 10, 0, 0);
            var co = new RotVerifyOptions { LooseVertices = false, PointsOnLine = false };
            var none = new List<PointRecord>();
            r = RotVerify.Run(new[] { xA, xB }, none, co, null);
            Check(r.Count(RotErrorKind.Crossing) == 1 && Math.Abs(Marks051(r, RotErrorKind.Crossing)[0].X - 5) < 1e-9 && Marks051(r, RotErrorKind.Crossing)[0].Z == 0, "cruce en X a cota 0");
            var tB = Line051("A", true, false, 5, 5, 0, 5, 0, 0);   // empieza sobre xA
            Check(RotVerify.Run(new[] { xA, tB }, none, co, null).Count(RotErrorKind.Crossing) == 0, "un extremo sobre otro tramo (T) no es cruce");
            var shared = Line051("A", true, false, 10, 10, 0, 20, 0, 0);
            Check(RotVerify.Run(new[] { xA, shared }, none, co, null).Count(RotErrorKind.Crossing) == 0, "extremos que se tocan");
            var par = Line051("A", true, false, 0, 1, 0, 10, 11, 0);
            Check(RotVerify.Run(new[] { xA, par }, none, co, null).Count(RotErrorKind.Crossing) == 0, "paralelas");
            var bow = Line051("A", true, false, 0, 0, 0, 10, 10, 0, 10, 0, 0, 0, 10, 0);
            Check(RotVerify.Run(new[] { bow }, none, co, null).Count(RotErrorKind.Crossing) == 1, "una polilínea que se cruza a sí misma");
            // cerrada: el tramo de cierre cuenta
            var closed = Line051("A", true, true, 0, 0, 0, 10, 0, 0, 10, 10, 0, 0, 10, 0);
            var cut = Line051("B", true, false, 5, -5, 0, 5, 5, 0);
            Check(RotVerify.Run(new[] { closed, cut }, none, co, null).Count(RotErrorKind.Crossing) == 1, "cruce con un lado de una cerrada");
        }

        static void TestRotVerifyGrid()
        {
            // la rejilla da lo mismo que comparar todos los tramos con todos en 700 tramos al azar
            var rnd = new Random(51);
            var lines = new List<RotLine>();
            for (int i = 0; i < 70; i++)
            {
                var l = new RotLine { Layer = "R" };
                double x = rnd.NextDouble() * 300, y = rnd.NextDouble() * 300;
                for (int k = 0; k < 11; k++) { l.Add(new XYZ(x, y, 0)); x += rnd.NextDouble() * 60 - 30; y += rnd.NextDouble() * 60 - 30; }
                lines.Add(l);
            }
            var co = new RotVerifyOptions { LooseVertices = false, PointsOnLine = false };
            int fast = RotVerify.Run(lines, new List<PointRecord>(), co, null).Count(RotErrorKind.Crossing);
            var segs = new List<double[]>();
            foreach (var l in lines) for (int i = 0; i + 1 < l.Pts.Count; i++) segs.Add(new[] { l.Pts[i].X, l.Pts[i].Y, l.Pts[i + 1].X, l.Pts[i + 1].Y });
            int brute = 0;
            for (int i = 0; i < segs.Count; i++)
                for (int j = i + 1; j < segs.Count; j++)
                {
                    var s = segs[i]; var t = segs[j];
                    double rx = s[2] - s[0], ry = s[3] - s[1], sx = t[2] - t[0], sy = t[3] - t[1], d = rx * sy - ry * sx;
                    if (Math.Abs(d) < 1e-12) continue;
                    double u = ((t[0] - s[0]) * sy - (t[1] - s[1]) * sx) / d, v = ((t[0] - s[0]) * ry - (t[1] - s[1]) * rx) / d;
                    double lr = Math.Sqrt(rx * rx + ry * ry), ls = Math.Sqrt(sx * sx + sy * sy);
                    if (u > 0.001 / lr && u < 1 - 0.001 / lr && v > 0.001 / ls && v < 1 - 0.001 / ls) brute++;
                }
            Check(brute > 20 && fast == brute, "cruces con rejilla " + fast + " y comparando todos " + brute);

            // 20 000 tramos en menos de 5 s (RNF-4)
            var big = new List<RotLine>();
            var pts = new List<PointRecord>();
            for (int i = 0; i < 200; i++)
            {
                var l = new RotLine { Layer = "R" };
                double x = rnd.NextDouble() * 5000, y = rnd.NextDouble() * 5000;
                for (int k = 0; k < 101; k++)
                {
                    l.Add(new XYZ(x, y, 0));
                    pts.Add(new PointRecord { Name = pts.Count.ToString(), X = x, Y = y, Z = 0 });
                    x += rnd.NextDouble() * 40 - 20; y += rnd.NextDouble() * 40 - 20;
                }
                big.Add(l);
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = RotVerify.Run(big, pts, new RotVerifyOptions { Elevations = true }, null);
            sw.Stop();
            Check(sw.ElapsedMilliseconds < 5000, "20 000 tramos: " + sw.ElapsedMilliseconds + " ms");
            Check(r.SegmentsChecked == 200 * 100 && r.Count(RotErrorKind.LooseVertex) == 0, "tramos revisados: " + r.SegmentsChecked);
        }

        // ------------------------------------------------------------------ T5: segmentos sin incluir, marcas y encuadre

        static void TestRotSegmentsOracle()
        {
            var lines = ReadDump051("w7_superficie");
            var circles = ReadCircles051("w7_superficie");
            var mesh = SupFile.ReadMesh(K051("base050.SUP")).Mesh;
            var o = new RotVerifyOptions { LooseVertices = false, PointsOnLine = false, Crossings = false, Segments = true };
            var r = RotVerify.Run(lines, Points051(true), o, mesh);
            Check(circles.Count == 7, "el programa de referencia dibujó 7 círculos (dos repetidos): " + circles.Count);
            SameMarks051(Marks051(r, RotErrorKind.Segment), circles.Where(c => c.Layer == "SUP-ERROR-LINEAS").ToList(), "segmentos sin incluir (w7)", 0.001, true);
            Check(r.Messages.SequenceEqual(new[] { "5 segmentos sin incluir en superficie" }), "mensaje: " + string.Join(" · ", r.Messages));

            // sin superficie se avisa y no se marca nada
            r = RotVerify.Run(lines, Points051(true), o, null);
            Check(r.Count(RotErrorKind.Segment) == 0 && r.Warnings.Any(s => s.Contains("superficie")), "sin superficie: aviso");
        }

        static void TestRotMarks()
        {
            Check(RotMarks.LayerOf(RotErrorKind.Crossing) == "SUP-ERROR-CRUCES" && RotMarks.LayerOf(RotErrorKind.LooseVertex) == "SUP-ERROR-VERTICES"
                  && RotMarks.LayerOf(RotErrorKind.PointOnLine) == "PUNTOS-ERROR" && RotMarks.LayerOf(RotErrorKind.Segment) == "SUP-ERROR-LINEAS"
                  && RotMarks.LayerOf(RotErrorKind.Elevation) == "SUP-ERROR-COTAS", "capas de las clases");
            RotErrorKind k;
            Check(RotMarks.TryKind("sup-error-cruces", out k) && k == RotErrorKind.Crossing && !RotMarks.TryKind("0", out k), "clase por capa, sin distinguir mayúsculas");
            Check(RotMarks.AllLayers.Count == 5, "cinco capas");

            var marks = new List<RotMarkRef>
            {
                new RotMarkRef { Kind = RotErrorKind.LooseVertex, X = 1, Y = 1, Order = 0x184 },
                new RotMarkRef { Kind = RotErrorKind.Crossing, X = 2, Y = 2, Order = 0x18C },
                new RotMarkRef { Kind = RotErrorKind.Crossing, X = 3, Y = 3, Order = 0x18D },
                new RotMarkRef { Kind = RotErrorKind.PointOnLine, X = 4, Y = 4, Order = 0x187 }
            };
            Check(RotMarks.Next(marks, null).X == 3, "la última creada de todas");
            Check(RotMarks.Next(marks, new HashSet<RotErrorKind> { RotErrorKind.LooseVertex, RotErrorKind.PointOnLine }).X == 4, "la última de las clases pedidas");
            Check(RotMarks.Next(marks, new HashSet<RotErrorKind> { RotErrorKind.Segment }) == null && RotMarks.Next(new List<RotMarkRef>(), null) == null, "sin marcas, nada");
            Check(RotMarks.Next(marks, null).X == 3, "repite la misma mientras exista");
            marks.RemoveAt(2);
            Check(RotMarks.Next(marks, null).X == 2, "al borrarla pasa a la anterior");

            double cx, cy, h;
            RotMarks.Frame(marks[1], 20, out cx, out cy, out h);
            Check(cx == 2 && cy == 2 && Math.Abs(h - 40) < 1e-9, "encuadre: centrado y altura 2 × margen");
            RotMarks.Frame(marks[1], RotMarks.DefaultMargin / 2, out cx, out cy, out h);
            Check(Math.Abs(h - 20) < 1e-9, "con margen 10, altura 20");
        }
    }
}
