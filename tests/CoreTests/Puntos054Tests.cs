using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 054 (Puntos ▸ Modificar y localizar) con los datos de el programa de referencia de _pruebas\puntos_054 (§70, Demo1.pun).

        static string T054(string file) { return Pruebas25(Path.Combine("puntos_054", file)); }

        static double D054(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Los puntos de <c>Demo1.pun</c> (NXYZ con espacios) como puntos editables.</summary>
        static List<EditPoint> Demo054()
        {
            var fmt = new PointFormat { Fields = PointFormat.ParseFields("NXYZ"), Separator = FieldSeparator.Espacios };
            var errors = new List<string>();
            var pts = PointFile.Read(T054("Demo1.pun"), fmt, errors);
            Check(errors.Count == 0, "Demo1.pun se lee sin errores: " + string.Join("; ", errors));
            return pts.Select(p => EditPoint.From(p)).ToList();
        }

        /// <summary>Volcado de <c>pdump.lsp</c>: <c>manejador|capa|x y z|nombre;código;…|…</c> → nombre y coordenadas (3 decimales).</summary>
        static Dictionary<string, XYZ> Dump054(string file)
        {
            var res = new Dictionary<string, XYZ>(StringComparer.Ordinal);
            foreach (string l in File.ReadAllLines(T054(file)))
            {
                var f = l.Split('|');
                if (f.Length < 4) continue;
                var c = f[2].Trim().Split(' ');
                string name = f[3].Split(';')[0];
                res[name] = new XYZ(D054(c[0]), D054(c[1]), D054(c[2]));
            }
            return res;
        }

        static bool Near054(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }

        // ------------------------------------------------------------- T1

        static void TestLocate054()
        {
            var pts = Demo054();
            Check(pts.Count == 101, "Demo1.pun tiene 101 puntos: " + pts.Count);
            var f = PointLocate.Find(pts, "5");
            Check(f.Count == 1, "el punto 5 existe una vez: " + f.Count);
            Check(PointLocate.Find(pts, "  5 ").Count == 1, "se buscan los nombres sin espacios alrededor");
            var v = PointLocate.View(f[0], 10);
            Check(Near054(v.CenterX, 260.736, 0.001) && Near054(v.CenterY, 284.925, 0.001), "vista centrada en el punto 5");
            Check(Near054(v.Height, 20, 1e-9), "altura de la vista = 2 × margen [APP §70]: " + v.Height);
            Check(PointLocate.Find(pts, "99999").Count == 0, "un nombre que no existe no da nada");
            Check(PointLocate.Find(pts, "").Count == 0, "un nombre vacío no da nada");
            Check(PointLocate.View(f[0], 0) == null && PointLocate.View(f[0], -3) == null, "el margen debe ser positivo");
            var mixed = new List<EditPoint> { new EditPoint { Name = "Base1" }, new EditPoint { Name = "BASE1", X = 5 } };
            Check(PointLocate.Find(mixed, "base1").Count == 2, "sin distinguir mayúsculas y con repetidos");
            Check(PointLocate.Find(mixed, "base1")[0].X == 0, "el primero, en el orden del dibujo");
        }

        static void TestScale054()
        {
            Check(Near054(PointScale.HeightForScale(2, 1000, 500), 1, 1e-12), "2 a 1:1000 → 1 a 1:500 [APP §70]");
            Check(Near054(PointScale.HeightForScale(1.5, 1000, 2000), 3, 1e-12), "1,5 a 1:1000 → 3 a 1:2000");
            Check(PointScale.HeightForScale(2, 0, 500) == 2, "escala vieja no válida: no cambia");
            Check(Near054(PointScale.Factor(2, 1), 0.5, 1e-12), "factor de 2 a 1");
            Check(PointScale.Factor(0, 1) == 1 && PointScale.Factor(2, -1) == 1, "factor con alturas no válidas: 1");

            var pts = new List<EditPoint> { new EditPoint { Name = "1", X = 100, Y = 100 }, new EditPoint { Name = "2", X = 200, Y = 200 } };
            var blocks = new List<BlockInsert>
            {
                new BlockInsert { Name = "ARBOL", X = 100.0005, Y = 100, Tag = "a" },           // a 0,5 mm: coincide
                new BlockInsert { Name = "ARBOL", X = 100.002, Y = 100, Tag = "b" },            // a 2 mm: no
                new BlockInsert { Name = "ITCP_PUNTO", X = 100, Y = 100, Tag = "c" },           // el propio punto: no
                new BlockInsert { Name = "base", X = 200, Y = 200, Tag = "d" },                 // base de replanteo: no
                new BlockInsert { Name = "FAROLA", X = 200, Y = 200, Rotation = 0.3, Tag = "e" },// girado: «dos y tres puntos»
                new BlockInsert { Name = "MURO", X = 200, Y = 200, ScaleX = 1, ScaleY = 3, Tag = "f" }, // no uniforme
                new BlockInsert { Name = "POZO", X = 200, Y = 200.0009, ScaleX = 2, ScaleY = 2, ScaleZ = 2, Tag = "g" },
            };
            var all = PointScale.MatchBlocks(blocks, pts, false).Select(b => (string)b.Tag).ToList();
            Check(string.Join(",", all) == "a,e,f,g", "bloques que coinciden sin saltar: " + string.Join(",", all));
            Check(blocks[0].Point.Name == "1" && blocks[6].Point.Name == "2", "cada bloque sabe con qué punto coincide");
            var skip = PointScale.MatchBlocks(blocks, pts, true).Select(b => (string)b.Tag).ToList();
            Check(string.Join(",", skip) == "a,g", "bloques que coinciden saltando los de dos y tres puntos: " + string.Join(",", skip));
            Check(!PointScale.IsTwoThreePoint(new BlockInsert { Rotation = 2 * Math.PI }), "un giro de 400 gon es giro 0");
        }

        // ------------------------------------------------------------- T2

        static void TestUncertainty054()
        {
            var u01 = new PointUncertainty(0.01, 0.01, 0.01);
            var u05 = new PointUncertainty(0.05, 0.02, 0.03);
            var cur = new PointUncertainty[101];
            for (int i = 0; i < 16; i++) cur[i] = u01.Clone();
            Check(Uncertainty.CountWith(cur) == 16, "16 con incertidumbres");
            // Asignar sin sobrescribir: los 16 no cambian, los otros 85 toman la nueva [APP §70]
            int changed = 0;
            for (int i = 0; i < cur.Length; i++)
            {
                var v = Uncertainty.Assign(cur[i], u05, false);
                if (v != null) { cur[i] = v; changed++; }
            }
            Check(changed == 85, "sin sobrescribir cambian 85: " + changed);
            Check(cur.Take(16).All(v => v.X == 0.01) && cur.Skip(16).All(v => v.X == 0.05 && v.Y == 0.02 && v.Z == 0.03), "valores tras asignar");
            Check(Uncertainty.Assign(cur[0], u05, true) != null, "con sobrescribir cambia");
            Check(Uncertainty.Assign(u05, u05, true) == null, "el mismo valor no cuenta como cambio");
            for (int i = 0; i < 16; i++) cur[i] = null; // eliminar
            Check(Uncertainty.CountWith(cur) == 85, "tras eliminar 16 quedan 85");
            Check(Uncertainty.Validate(u05) == null, "valores válidos");
            Check(Uncertainty.Validate(new PointUncertainty(-0.01, 0, 0)) != null, "negativos no");
            Check(Uncertainty.Validate(new PointUncertainty(double.NaN, 0, 0)) != null, "NaN no");
            Check(Uncertainty.Validate(new PointUncertainty(0, 0, 0)) == null, "0 sí");
        }

        static void TestRotate3D054()
        {
            // Punto 5 de §70
            var p5 = new EditPoint { Name = "5", X = 260.736, Y = 284.925, Z = 47.13 };
            var rx = Transform.Rotate3D(new[] { p5 }, 250, 250, 40, Axis3.X, 100);
            var q = rx.Modified.Single();
            Check(Near054(q.X, 260.736, 0.001) && Near054(q.Y, 242.870, 0.001) && Near054(q.Z, 74.925, 0.001), "eje X 100 gon: " + q);
            var rz = Transform.Rotate3D(new[] { q }, 250, 250, 40, Axis3.Z, 100);
            var q2 = rz.Modified.Single();
            Check(Near054(q2.X, 257.130, 0.001) && Near054(q2.Y, 260.736, 0.001) && Near054(q2.Z, 74.925, 0.001), "eje Z 100 gon (antihorario): " + q2);

            // Los 101 puntos del dibujo: volcados antes (q0), tras el giro en X (q6x) y tras el giro en Z (q6z)
            var before = Dump054("q0_demo1.txt");
            var afterX = Dump054("q6x_giro3d_X100_250_250_40.txt");
            var afterZ = Dump054("q6z_giro3d_Z100_tras_X.txt");
            Check(before.Count == 101 && afterX.Count == 101 && afterZ.Count == 101, "tres volcados de 101 puntos");
            var pts = before.Select(kv => new EditPoint { Name = kv.Key, X = kv.Value.X, Y = kv.Value.Y, Z = kv.Value.Z }).ToList();
            var r1 = Transform.Rotate3D(pts, 250, 250, 40, Axis3.X, 100);
            double worst = 0;
            foreach (var m in r1.Modified)
            {
                var t = afterX[m.Name];
                worst = Math.Max(worst, Math.Max(Math.Abs(m.X - t.X), Math.Max(Math.Abs(m.Y - t.Y), Math.Abs(m.Z - t.Z))));
            }
            Check(r1.Modified.Count == 101 && worst <= 0.0015, "giro en X de los 101 puntos frente a el programa de referencia, máx. " + worst.ToString("0.0000", CultureInfo.InvariantCulture));
            var r2 = Transform.Rotate3D(r1.Modified, 250, 250, 40, Axis3.Z, 100);
            worst = 0;
            foreach (var m in r2.Modified)
            {
                var t = afterZ[m.Name];
                worst = Math.Max(worst, Math.Max(Math.Abs(m.X - t.X), Math.Max(Math.Abs(m.Y - t.Y), Math.Abs(m.Z - t.Z))));
            }
            Check(r2.Modified.Count == 101 && worst <= 0.0015, "giro en Z de los 101 puntos frente a el programa de referencia, máx. " + worst.ToString("0.0000", CultureInfo.InvariantCulture));

            // Eje Y por la mano derecha: (1, 0, 0) gira 100 gon a (0, 0, −1)
            var ry = Transform.Rotate3D(new[] { new EditPoint { Name = "a", X = 1, Y = 0, Z = 0 } }, 0, 0, 0, Axis3.Y, 100).Modified.Single();
            Check(Near054(ry.X, 0, 1e-12) && Near054(ry.Y, 0, 1e-12) && Near054(ry.Z, -1, 1e-12), "eje Y: (1,0,0) → (0,0,−1): " + ry);
            // 0 y 400 gon no mueven
            Check(Transform.Rotate3D(new[] { p5 }, 250, 250, 40, Axis3.X, 0).Modified.Count == 0, "0 gon no cambia nada");
            var full = Transform.Rotate3D(new[] { p5 }, 250, 250, 40, Axis3.Z, 400);
            Check(full.Modified.All(m => Near054(m.X, p5.X, 1e-9) && Near054(m.Y, p5.Y, 1e-9)), "400 gon vuelve al sitio");
            // Sin cota: en Z se gira, en X se omite con aviso
            var nz = new EditPoint { Name = "nz", X = 260, Y = 250 };
            var a = Transform.Rotate3D(new[] { nz }, 250, 250, 40, Axis3.Z, 100);
            Check(a.Modified.Count == 1 && !a.Modified[0].HasZ && Near054(a.Modified[0].Y, 260, 1e-9), "sin cota en Z: se gira y sigue sin cota");
            var b = Transform.Rotate3D(new[] { nz }, 250, 250, 40, Axis3.X, 100);
            Check(b.Modified.Count == 0 && b.Warnings.Count == 1, "sin cota en X: se omite con aviso");
        }

        // ------------------------------------------------------------- T3

        static void TestAxisSwap054()
        {
            var op = new AxisSwapOp(AxisSource.Y, AxisSource.MinusX, AxisSource.Z);
            double x, y, z; op.Apply(100, 200, 10, out x, out y, out z);
            Check(x == 200 && y == -100 && z == 10, "X ← Y, Y ← −X: (100, 200, 10) → (200, −100, 10) [APP §70]");
            Check(op.KeepsPlan && !op.MirrorsPlan, "es un giro en planta: conserva la planta sin simetría");
            Check(op.Warnings().Count == 0, "sin avisos");
            Check(op.Example() == "(1, 2, 3) → (2, -1, 3)", "ejemplo: " + op.Example());
            Check(new AxisSwapOp(AxisSource.MinusX, AxisSource.Y, AxisSource.Z).MirrorsPlan, "−X es simetría");
            Check(new AxisSwapOp(AxisSource.Y, AxisSource.X, AxisSource.MinusZ).MirrorsPlan, "permutar X e Y es simetría");
            Check(!new AxisSwapOp(AxisSource.X, AxisSource.Y, AxisSource.MinusZ).MirrorsPlan, "solo −Z no cambia la planta");
            Check(!new AxisSwapOp(AxisSource.X, AxisSource.Z, AxisSource.Y).KeepsPlan, "X, Z, Y cambia de plano");
            var w = new AxisSwapOp(AxisSource.X, AxisSource.X, AxisSource.Z).Warnings();
            Check(w.Count == 2 && w.Any(s => s.Contains("Y no se utiliza")) && w.Any(s => s.Contains("X se utiliza 2")), "avisos: " + string.Join(" / ", w));
            AxisSource src;
            Check(AxisSwapOp.TryParse("−y", out src) && src == AxisSource.MinusY && !AxisSwapOp.TryParse("W", out src), "lectura de las opciones");

            // Fichero: Demo1.pun NXYZ → NXYZ con X ← Y, Y ← −X; el programa de referencia escribe enteros sin nombre (Demo1_ejes.PUN), nosotros nombre y 3 decimales (D-5)
            var lines = File.ReadAllLines(T054("Demo1.pun"));
            var res = AxisSwap.SwapRecords(lines, AxisSwap.Format("NXYZ", FieldSeparator.Espacios), op);
            Check(res.Errors.Count == 0 && res.Points.Count == 101, "101 puntos leídos: " + res.Points.Count + " (" + res.Errors.Count + " errores)");
            var refData = File.ReadAllLines(T054("Demo1_ejes.PUN")).Where(l => l.Trim().Length > 0).ToList();
            Check(refData.Count == 101, "Demo1_ejes.PUN tiene 101 líneas");
            for (int i = 0; i < 101; i++)
            {
                // el programa de referencia: X, Y y Z enteras (redondeadas) y el código detrás
                var tok = refData[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var f = tok.Take(3).Select(D054).ToArray();
                string code = string.Join(" ", tok.Skip(3));
                var p = res.Points[i];
                Check(Math.Abs(p.X - f[0]) <= 0.5 && Math.Abs(p.Y - f[1]) <= 0.5 && Math.Abs(p.Z - f[2]) <= 0.5,
                    "línea " + (i + 1) + ": (" + p.X + ", " + p.Y + ", " + p.Z + ") frente a " + refData[i].Trim());
                // el programa de referencia arrastra el código del punto anterior a un punto sin código (el 112 sale con «LBD»): no se copia
                string prevCode = i > 0 ? (res.Points[i - 1].Code ?? "") : "";
                bool sinCodigoArrastrado = (p.Code ?? "") == "" && code == prevCode;
                Check((p.Code ?? "") == code || sinCodigoArrastrado, "línea " + (i + 1) + ": código '" + p.Code + "' frente a '" + code + "'");
            }
            Check(res.Points[100].Name == "112" && (res.Points[100].Code ?? "") == "", "el 112 sigue sin código (el programa de referencia le pone el del anterior)");
            var written = AxisSwap.ToLines(res.Points, AxisSwap.Format("NXYZ", FieldSeparator.Espacios));
            Check(written.Count == 101, "101 líneas grabadas");
            var p5 = written.Single(l => l.StartsWith("5 ", StringComparison.Ordinal));
            Check(p5 == "5 284.925 -260.736 47.130", "el punto 5 con nombre y 3 decimales: " + p5);
            var p110 = written.Single(l => l.StartsWith("110 ", StringComparison.Ordinal));
            Check(p110 == "110 237.945 -315.551 48.250 LBD", "el 110 con su código: " + p110);
            var pc = AxisSwap.ToLines(new[] { new PointRecord { Name = "1", X = 1, Y = 2, Z = 3, Code = "A,B" } }, AxisSwap.Format("NCXYZ", FieldSeparator.Coma)).Single();
            Check(pc == "1,\"A,B\",1.000,2.000,3.000", "NCXYZ con comas y comillas: " + pc);
            // Una línea mala se cuenta y no para
            var bad = AxisSwap.SwapRecords(new[] { "1 10 20 30", "2 diez 20 30", "3 1 2" }, AxisSwap.Format("NXYZ", FieldSeparator.Espacios), op);
            Check(bad.Points.Count == 2 && bad.Errors.Count == 1 && bad.Warnings.Any(s => s.Contains("sin cota")), "línea mala contada y sin cota avisada");
            var c = AxisSwap.SwapRecords(new[] { "7,TN,1,2,3" }, AxisSwap.Format("NCXYZ", FieldSeparator.Coma), op).Points.Single();
            Check(c.Name == "7" && c.Code == "TN" && c.X == 2 && c.Y == -1 && c.Z == 3, "NCXYZ con comas");
            Check(AxisSwap.Formats.Length == 14, "14 formatos");
            bool threw = false;
            try { AxisSwap.Format("FMT_NXYZL", FieldSeparator.Espacios); } catch (ArgumentException) { threw = true; }
            Check(threw, "FMT_NXYZL queda fuera");
        }

        // ------------------------------------------------------------- T4

        static void TestPointStyle054()
        {
            var d = PointStyle.Default();
            Check(d.Name.DX == 0.5 && d.Name.DY == 0.4 && d.Z.DY == -0.9 && d.Code.DY == -2.2, "posiciones del ITCP_PUNTO de siempre");
            Check(d.Name.Height == 1 && d.Z.Height == 1 && d.Code.Height == 1 && d.Name.Justify == AttrJustify.Izquierda, "altura 1, a la izquierda");
            Check(d.Color == 256 && d.Name.Color == 0 && d.Decimals == 2 && d.Draw3D, "PorCapa, textos PorBloque, 2 decimales, 3D");
            Check(d.Validate() == null, "el de por defecto es válido");
            Check(d.ForTag("cota") == d.Z && d.ForTag("OTRO") == null, "estilo por etiqueta");
            var c = d.Clone(); c.Name.DX = 9;
            Check(d.Name.DX == 0.5, "Clone copia también los textos");
            var g = PointSymbol.Geometry(PointSymbol.DefaultCode, PointSymbol.DefaultSize);
            Check(g.Segments.Count == 2 && g.Circles.Count == 0, "el aspa de siempre");
            Check(g.Segments.Any(s => s[0] == -0.3 && s[1] == -0.3 && s[2] == 0.3 && s[3] == 0.3), "aspa de ±0,3");
            Check(PointSymbol.Codes.Length == 20, "20 símbolos");
            foreach (int code in PointSymbol.Codes)
            {
                var s = PointSymbol.Geometry(code, 2);
                Check(s.Segments.All(v => v.All(t => Math.Abs(t) <= 1 + 1e-12)) && s.Circles.All(r => r <= 1 + 1e-12), "símbolo " + code + " dentro de ±tamaño/2");
            }
            Check(PointSymbol.Geometry(1, 1).Segments.Count == 0 && PointSymbol.Geometry(99, 1).Circles.Count == 1 && PointSymbol.Geometry(99, 1).Segments.Count == 6, "1 vacío; 99 = × con círculo y cuadrado");
            Check(PointSymbol.Describe(35) == "× con círculo", "nombre del 35: " + PointSymbol.Describe(35));
            var bad = d.Clone(); bad.Symbol = 5;
            Check(bad.Validate() != null, "el 5 no es un símbolo");
            bad = d.Clone(); bad.Code.Height = 0;
            Check(bad.Validate() != null, "altura 0 no vale");
        }

        static void TestSpeed054()
        {
            var rnd = new Random(54);
            var pts = new List<EditPoint>();
            for (int i = 0; i < 100000; i++) pts.Add(new EditPoint { Name = (i + 1).ToString(CultureInfo.InvariantCulture), X = rnd.NextDouble() * 5000, Y = rnd.NextDouble() * 5000 });
            var sw = Stopwatch.StartNew();
            var f = PointLocate.Find(pts, "99999");
            Check(f.Count == 1 && sw.ElapsedMilliseconds < 500, "buscar entre 100 000 puntos en < 0,5 s: " + sw.ElapsedMilliseconds + " ms");
            var blocks = pts.Take(10000).Select((p, i) => new BlockInsert { Name = "B", X = p.X + (i % 2 == 0 ? 0.0005 : 0.01), Y = p.Y }).ToList();
            sw.Restart();
            var m = PointScale.MatchBlocks(blocks, pts.Take(10000), true);
            Check(m.Count == 5000 && sw.ElapsedMilliseconds < 1000, "10 000 bloques con 10 000 puntos en < 1 s: " + m.Count + ", " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
