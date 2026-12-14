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
        // ------------------------------------------------------------------ datos y volcados de el programa de referencia (Paso 0 de la 051, §67)

        static string K051(string file) { return Pruebas25(Path.Combine("roturas_051", file)); }

        /// <summary>Los puntos de <c>Demo1.pun</c> (<c>puntos050.txt</c>) más los seis que creó «Crear Puntos» en los vértices sueltos (113 a 118).</summary>
        static List<PointRecord> Points051(bool withCreated = true)
        {
            var res = new List<PointRecord>();
            foreach (string raw in File.ReadAllLines(K051("puntos050.txt")))
            {
                var f = raw.Split('|');
                var c = f[2].Split(' ');
                res.Add(new PointRecord { Name = f[0], Code = f[1], X = N050(c[0]), Y = N050(c[1]), Z = N050(c[2]) });
            }
            if (!withCreated) return res;
            res.Add(Pt050("113", 300, 235.064, 47.5, "ERROR"));
            res.Add(Pt050("114", 320, 235.064, 47.5, "ERROR"));
            res.Add(Pt050("115", 254, 280, 47, "ERROR"));
            res.Add(Pt050("116", 266, 280, 47, "ERROR"));
            res.Add(Pt050("117", 270, 275, 46.5, "ERROR"));
            res.Add(Pt050("118", 300, 285, 49.4, "ERROR"));
            return res;
        }

        /// <summary>Las capas del dibujo de prueba (color y tipo, como en las cabeceras de <c>exp_ref.ROT</c>).</summary>
        static List<RotLayer> Layers051()
        {
            return new List<RotLayer>
            {
                new RotLayer { Name = "ROT-ARCO", Color = 6, Linetype = "Continuous" },
                new RotLayer { Name = "ROT-CERRADA", Color = 3, Linetype = "Continuous" },
                new RotLayer { Name = "ROT-LINEAS", Color = 5, Linetype = "Continuous" },
                new RotLayer { Name = "ROT-MIXTA", Color = 1, Linetype = "Continuous" }
            };
        }

        /// <summary>Lee un volcado de <c>util051.lsp</c>: <c>POLYLINE</c> (3D) o <c>LWPOLYLINE</c> (2D), con <c>bulge=</c> tras el vértice que lo lleva.</summary>
        static List<RotLine> ReadDump051(string name)
        {
            var res = new List<RotLine>();
            foreach (string raw in File.ReadAllLines(K051(name + ".txt")))
            {
                if (raw.Trim().Length == 0) continue;
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (!raw.StartsWith("    ", StringComparison.Ordinal))
                {
                    if (f[0] == "CIRCLE") continue;
                    if (f[0] == "CIRCLE") continue;
                    Func<string, string> field = key => f.Where(x => x.StartsWith(key + "=", StringComparison.Ordinal)).Select(x => x.Substring(key.Length + 1)).FirstOrDefault();
                    string color = field("color");
                    res.Add(new RotLine
                    {
                        Layer = field("capa"),
                        Is3D = f[0] == "POLYLINE",
                        Closed = field("flags") != null && (int.Parse(field("flags"), CultureInfo.InvariantCulture) & 1) != 0,
                        Color = color == null || color == "PorCapa" ? 256 : int.Parse(color, CultureInfo.InvariantCulture)
                    });
                    continue;
                }
                var line = res[res.Count - 1];
                bool hasZ = f.Length > 2 && !f[2].StartsWith("bulge", StringComparison.Ordinal);
                line.Pts.Add(new XYZ(N050(f[0]), N050(f[1]), hasZ ? N050(f[2]) : 0));
                var bulge = f.FirstOrDefault(x => x.StartsWith("bulge=", StringComparison.Ordinal));
                line.Bulges.Add(bulge == null ? 0 : N050(bulge.Substring(6)));
            }
            return res;
        }

        static RotLine Line051(string layer, bool is3D, bool closed, params double[] xyz)
        {
            var l = new RotLine { Layer = layer, Is3D = is3D, Closed = closed };
            for (int i = 0; i + 2 < xyz.Length + 0; i += 3) { l.Pts.Add(new XYZ(xyz[i], xyz[i + 1], xyz[i + 2])); l.Bulges.Add(0); }
            return l;
        }

        static void SameLine051(RotLine got, RotLine want, string what, bool z = true)
        {
            Check(got.Layer == want.Layer, what + ": capa " + got.Layer + " y el programa de referencia " + want.Layer);
            Check(got.Is3D == want.Is3D, what + ": 3D " + got.Is3D + " y el programa de referencia " + want.Is3D);
            Check(got.Closed == want.Closed, what + ": cerrada " + got.Closed + " y el programa de referencia " + want.Closed);
            Check(got.Pts.Count == want.Pts.Count, what + ": " + got.Pts.Count + " vértices y el programa de referencia " + want.Pts.Count);
            for (int i = 0; i < got.Pts.Count; i++)
            {
                Check(Math.Abs(got.Pts[i].X - want.Pts[i].X) <= 1e-6 && Math.Abs(got.Pts[i].Y - want.Pts[i].Y) <= 1e-6, what + ", vértice " + i + ": " + got.Pts[i] + " y el programa de referencia " + want.Pts[i]);
                if (z && got.Is3D) Check(Math.Abs(got.Pts[i].Z - want.Pts[i].Z) <= 1e-6, what + ", cota del vértice " + i + ": " + got.Pts[i].Z + " y el programa de referencia " + want.Pts[i].Z);
                double gb = i < got.Bulges.Count ? got.Bulges[i] : 0, wb = i < want.Bulges.Count ? want.Bulges[i] : 0;
                Check(Math.Abs(gb - wb) <= 1e-9, what + ", bulge del vértice " + i + ": " + gb + " y el programa de referencia " + wb);
            }
        }

        // ------------------------------------------------------------------ T1: ref

        static void TestRotNumberedWriteOracle()
        {
            // el dibujo de w8, con la última entidad creada primero (como las recorre el programa de referencia)
            var lines = ReadDump051("w8_antes_exportar");
            lines.Reverse();
            var w = RotNumbered.Write(Layers051(), lines, Points051(), 0.001);
            string want = File.ReadAllText(K051("exp_ref.ROT"));
            Check(w.Text == want, "el texto es el de exp_ref.ROT.\nIM-Terra:\n" + w.Text + "\nel programa de referencia:\n" + want);
            Check(w.Written == 10, "polilíneas escritas: " + w.Written);
            Check(w.OmittedLines.Count == 1 && w.OmittedLines[0].Layer == "ROT-MIXTA", "omitida la de ROT-MIXTA (un vértice sin punto)");
        }

        static void TestRotNumberedWrite()
        {
            var pts = new List<PointRecord> { Pt050("P1", 0, 0, 1), Pt050("P2", 10, 0, 2), Pt050("P3", 4, 0.0005, 3), Pt050("P4", 7, 0, 4), Pt050("P5", 5, 1, 5), Pt050("a,b", 0, 10, 6), Pt050("Q2", 10, 10, 7) };
            var layers = new List<RotLayer> { new RotLayer { Name = "B", Color = 3, Linetype = "DASHED" } };

            // un punto que cae sobre un tramo se incorpora, en orden; uno a más de la tolerancia no
            var one = Line051("B", true, false, 0, 0, 0, 10, 0, 0);
            var w = RotNumbered.Write(layers, new[] { one }, pts, 0.001);
            Check(w.Text == "B 3 DASHED\r\nP1, P3, P4, P2\r\n\r\n", "puntos sobre el tramo: " + w.Text.Replace("\r\n", "|"));

            // la cota no cuenta
            w = RotNumbered.Write(layers, new[] { Line051("B", true, false, 0, 0, 99, 10, 0, -5) }, pts, 0.001);
            Check(w.Written == 1, "la cota no cuenta al emparejar");

            // cerrada: sin repetir el primero y con «, C»; el tramo de cierre también incorpora puntos
            w = RotNumbered.Write(layers, new[] { Line051("B", true, true, 0, 0, 0, 10, 0, 0, 10, 10, 0) }, pts, 0.001);
            Check(w.Text == "B 3 DASHED\r\nP1, P3, P4, P2, Q2, C\r\n\r\n", "cerrada: " + w.Text.Replace("\r\n", "|"));

            // un vértice sin punto la deja fuera y se anota; un nombre con coma no cabe en el formato
            w = RotNumbered.Write(layers, new[] { Line051("B", true, false, 0, 0, 0, 3, 3, 0), Line051("B", true, false, 0, 0, 0, 0, 10, 0) }, pts, 0.001);
            Check(w.Written == 0 && w.OmittedLines.Count == 2 && w.Text == "", "ninguna se escribe: " + w.Text);
            Check(w.Warnings.Any(s => s.Contains("a,b")), "avisa del nombre con coma");

            // un arco: la línea :ARC con 15 decimales y la continuación desde su final; el tramo curvo no recibe puntos
            var arc = Line051("B", true, false, 0, 0, 0, 10, 0, 0, 10, 10, 0);
            arc.Bulges[0] = 0.4;
            w = RotNumbered.Write(layers, new[] { arc }, pts, 0.001);
            Check(w.Text == "B 3 DASHED\r\n:ARC P1 P2 0.400000000000000\r\nP2, Q2\r\n\r\n", "arco al principio: " + w.Text.Replace("\r\n", "|"));
            arc.Bulges[0] = 0; arc.Bulges[1] = -0.5;
            w = RotNumbered.Write(layers, new[] { arc }, pts, 0.001);
            Check(w.Text == "B 3 DASHED\r\nP1, P3, P4, P2\r\n:ARC P2 Q2 -0.500000000000000\r\n\r\n", "arco al final: " + w.Text.Replace("\r\n", "|"));

            // capas por orden alfabético, sin las vacías, y con el color y el tipo de línea de cada una (por defecto 7 y Continuous)
            var two = new[] { Line051("bb", true, false, 0, 0, 0, 10, 0, 0), Line051("A", true, false, 0, 0, 0, 10, 0, 0), Line051("C", true, false, 0, 0, 0, 3, 3, 0) };
            w = RotNumbered.Write(layers, two, pts, 0.001);
            Check(w.Text.StartsWith("A 7 Continuous\r\n", StringComparison.Ordinal) && w.Text.IndexOf("bb 7 Continuous", StringComparison.Ordinal) > 0 && !w.Text.Contains("C 7"), "capas: " + w.Text.Replace("\r\n", "|"));

            // nombres repetidos: el primero y se dice
            var dup = new List<PointRecord> { Pt050("1", 0, 0), Pt050("2", 0, 0), Pt050("3", 5, 0) };
            w = RotNumbered.Write(layers, new[] { Line051("B", true, false, 0, 0, 0, 5, 0, 0) }, dup, 0.001);
            Check(w.Text == "B 3 DASHED\r\n1, 3\r\n\r\n" && w.Warnings.Any(s => s.Contains("más de un punto")), "dos puntos en el mismo sitio: " + w.Text.Replace("\r\n", "|"));
        }

        static void TestRotNumberedReadOracle()
        {
            var pts = Points051();
            var file = RotNumbered.Read(File.ReadAllText(K051("imp3.ROT")), pts);
            var want = ReadDump051("w10_imp3");
            Check(file.Lines.Count == 6, "seis polilíneas: " + file.Lines.Count);
            Check(file.Warnings.Count == 0, "sin avisos: " + string.Join(" · ", file.Warnings));
            string[] layers = { "IMP-H", "IMP-I", "IMP-J", "IMP-K", "CAMINO", "IMP-L" };
            int[] colors = { 3, 2, 4, 6, 2, 7 };
            for (int i = 0; i < 6; i++)
            {
                var got = file.Lines[i];
                // el programa de referencia no cerró IMP-I con la «C» suelta (D-5 de la spec: aquí sí) y tampoco dibujó el arco de IMP-K
                if (got.Layer == "IMP-I") { Check(got.Closed, "IMP-I: la C suelta la cierra"); got.Closed = false; }
                if (got.Layer == "IMP-K") { Check(Math.Abs(got.Bulges[0] - 0.4) < 1e-12, "IMP-K: el arco 12-14 con bulge 0,4"); got.Bulges[0] = 0; }
                SameLine051(got, want[i], "w10, " + layers[i]);
                Check(got.Color == colors[i], layers[i] + ": color " + got.Color);
                Check(file.Layers.Any(l => l.Name == layers[i] && l.Color == colors[i] && l.Linetype == "Continuous"), "capa " + layers[i]);
            }
            Check(file.Layers.Count == 6, "seis capas: " + file.Layers.Count);
        }

        static void TestRotNumberedRead()
        {
            var pts = new List<PointRecord> { Pt050("1", 0, 0, 10), Pt050("2", 1, 0, 11), Pt050("3", 2, 0, 12), Pt050("4", 3, 0, 13), Pt050("5", 4, 0, 14), Pt050("TPS1", 0, 5, 20), Pt050("TPS2", 1, 5, 21), Pt050("TPS3", 2, 5, 22) };

            // un número que no existe se avisa con su línea y la polilínea sigue con los demás
            var f = RotNumbered.Read("L1 5 Continuous\r\n2, 999, 3\r\n\r\n", pts);
            Check(f.Lines.Count == 1 && f.Lines[0].Pts.Count == 2 && f.Warnings.Count == 1 && f.Warnings[0] == "Punto '999' inexistente en línea 2", "inexistente: " + string.Join(" · ", f.Warnings));

            // «c» minúscula al final, LF, sin línea en blanco final y tabuladores
            f = RotNumbered.Read("L\t1\tContinuous\n1,\t2, 3, c\n", pts);
            Check(f.Lines.Count == 1 && f.Lines[0].Closed && f.Lines[0].Pts.Count == 3, "c minúscula y tabuladores");

            // BOM
            f = RotNumbered.Read("﻿L 1 Continuous\r\n1, 2\r\n", pts);
            Check(f.Lines.Count == 1 && f.Layers[0].Name == "L", "con BOM");

            // una C suelta cierra (D-5) y una cabecera de dos elementos se toma por nombres de punto
            f = RotNumbered.Read("L 1 Continuous\r\n1, 2, 3\r\nC\r\n", pts);
            Check(f.Lines.Count == 1 && f.Lines[0].Closed, "C suelta");
            f = RotNumbered.Read("L 1\r\n1, 2\r\n", pts);
            Check(f.Lines.Count == 0 && f.Warnings.Any(s => s.Contains("cabecera")), "sin cabecera de tres elementos: " + string.Join(" · ", f.Warnings));

            // intervalo con prefijo, y con signo al revés se avisa
            f = RotNumbered.Read("L 1 Continuous\r\nTPS1 TPS3 1\r\n\r\n3 1 1\r\n", pts);
            Check(f.Lines.Count == 1 && f.Lines[0].Pts.Count == 3 && f.Lines[0].Pts[0].Y == 5, "intervalo con prefijo");
            Check(f.Warnings.Count == 1 && f.Warnings[0].Contains("línea 4"), "intervalo al revés avisa con su línea: " + string.Join(" · ", f.Warnings));

            // arco en medio de una polilínea: se une con la anterior y con la continuación
            f = RotNumbered.Read("L 1 Continuous\r\n1, 2\r\n:ARC 2 4 0.5\r\n4, 5\r\n\r\n", pts);
            Check(f.Lines.Count == 1 && f.Lines[0].Pts.Count == 4, "arco medio: " + f.Lines[0].Pts.Count);
            Check(f.Lines[0].Bulges.SequenceEqual(new[] { 0, 0.5, 0, 0 }), "arco medio: bulges " + string.Join(",", f.Lines[0].Bulges));

            // líneas antes de la cabecera y polilíneas de un solo vértice
            f = RotNumbered.Read("1, 2\r\n\r\nL 1 Continuous\r\n3\r\n\r\n", pts);
            Check(f.Lines.Count == 0 && f.Warnings.Count == 2, "sin cabecera y de un vértice: " + string.Join(" · ", f.Warnings));

            // nombres con repetidos seguidos: uno solo
            f = RotNumbered.Read("L 1 Continuous\r\n1, 1, 2\r\n", pts);
            Check(f.Lines[0].Pts.Count == 2, "repetidos seguidos");
        }

        static void TestRotNumberedRoundTrip()
        {
            var pts = Points051();
            var lines = ReadDump051("w8_antes_exportar");
            lines.Reverse();
            var w = RotNumbered.Write(Layers051(), lines, pts, 0.001);
            var back = RotNumbered.Read(w.Text, pts);
            Check(back.Lines.Count == w.Written, "ida y vuelta: " + back.Lines.Count + " de " + w.Written);
            Check(back.Warnings.Count == 0, "sin avisos: " + string.Join(" · ", back.Warnings));
            var arc = back.Lines.First(l => l.Layer == "ROT-ARCO");
            Check(arc.Pts.Count == 3 && Math.Abs(arc.Bulges[0] - 0.4) < 1e-12 && arc.Is3D, "el arco vuelve");
            var closed = back.Lines.First(l => l.Layer == "ROT-CERRADA");
            Check(closed.Closed && closed.Pts.Count == 4, "la cerrada vuelve cerrada y sin repetir el primero");
        }

        // ------------------------------------------------------------------ T2: ASCII

        static void TestRotAsciiWriteOracle()
        {
            var lines = ReadDump051("w8_antes_exportar");
            lines.Reverse();
            var text = RotAscii.Write(Layers051(), lines);
            string want = File.ReadAllText(K051("exp_ascii.txt"));
            // D-4: el programa de referencia pierde la Z de la 3D de cota constante; aquí se escribe
            want = want.Replace("254.000000 280.000000 \r\n", "254.000000 280.000000 47.000000 \r\n").Replace("266.000000 280.000000 \r\n", "266.000000 280.000000 47.000000 \r\n");
            Check(text == want, "el texto es el de exp_ascii.txt salvo la Z de cota constante.\nIM-Terra:\n" + text + "\nel programa de referencia:\n" + want);
        }

        static void TestRotAsciiReadOracle()
        {
            var file = RotAscii.Read(File.ReadAllText(K051("exp_ascii.txt")));
            var all = ReadDump051("w11_tras_import_ascii");
            var want = all.Skip(all.Count - 11).ToList();
            Check(file.Lines.Count == 11, "once polilíneas: " + file.Lines.Count);
            Check(file.Warnings.Count == 0, "sin avisos: " + string.Join(" · ", file.Warnings));
            for (int i = 0; i < 11; i++) SameLine051(file.Lines[i], want[i], "w11, " + i);
            Check(file.Lines.All(l => l.Color == 256), "color 256 = PorCapa");
            Check(file.Layers.Count == 4 && file.Layers.First(l => l.Name == "ROT-ARCO").Color == 6 && file.Layers.First(l => l.Name == "ROT-LINEAS").Color == 5 && file.Layers.All(l => l.Linetype == "CONTINUOUS"), "capas con su color y tipo");
        }

        static void TestRotAscii()
        {
            // 3D con Z, 2D sin Z, cerrada repitiendo el primero, arco con Z cero
            var layers = new List<RotLayer> { new RotLayer { Name = "X", Color = 2, Linetype = "Continuous" } };
            var l3 = Line051("X", true, false, 1, 2, 3, 4, 5, 6);
            var l2 = Line051("X", false, true, 0, 0, 0, 10, 0, 0, 10, 10, 0);
            var la = Line051("X", false, false, 0, 0, 0, 5, 0, 0, 5, 5, 0);
            la.Bulges[0] = 0.25;
            var text = RotAscii.Write(layers, new[] { l3, l2, la });
            string want = "X 2 CONTINUOUS 0 0\r\n\r\n" +
                          "X 256 CONTINUOUS 0 0\r\n\r\n1.000000 2.000000 3.000000 \r\n4.000000 5.000000 6.000000 \r\n\r\n" +
                          "X 256 CONTINUOUS 0 0\r\n\r\n0.000000 0.000000 \r\n10.000000 0.000000 \r\n10.000000 10.000000 \r\n0.000000 0.000000 \r\n\r\n" +
                          "X 256 CONTINUOUS 0 0\r\n\r\n0.000000 0.000000 0.000000 0.250000000000000 \r\n5.000000 0.000000 \r\n5.000000 5.000000 \r\n\r\n";
            Check(text == want, "formato: " + text.Replace("\r\n", "|"));

            var back = RotAscii.Read(text);
            Check(back.Lines.Count == 3, "tres de vuelta");
            Check(back.Lines[0].Is3D && back.Lines[0].Pts[1].Z == 6, "la 3D conserva la Z");
            Check(!back.Lines[1].Is3D && back.Lines[1].Closed && back.Lines[1].Pts.Count == 3, "la 2D cerrada vuelve cerrada y sin repetir el primero");
            Check(!back.Lines[2].Is3D && Math.Abs(back.Lines[2].Bulges[0] - 0.25) < 1e-12 && back.Lines[2].Pts.Count == 3, "el arco vuelve con su bulge");

            // sin cabecera de capa explícita: la capa se crea con el color de la polilínea; BOM, LF y sin línea en blanco final
            back = RotAscii.Read("﻿Y 3 DASHED 0 0\n\n1 2 3\n4 5 6");
            Check(back.Lines.Count == 1 && back.Layers.Count == 1 && back.Layers[0].Name == "Y" && back.Layers[0].Color == 3 && back.Layers[0].Linetype == "DASHED", "capa deducida de la polilínea");
            Check(back.Lines[0].Color == 3, "color explícito de la polilínea");

            // líneas sin sentido avisan con su número
            back = RotAscii.Read("Z 1 CONTINUOUS 0 0\r\n\r\n1 2 3\r\nabc def\r\n4 5 6\r\n");
            Check(back.Lines.Count == 1 && back.Lines[0].Pts.Count == 2 && back.Warnings.Count == 1 && back.Warnings[0].Contains("línea 4"), "línea inválida: " + string.Join(" · ", back.Warnings));
        }
    }
}
