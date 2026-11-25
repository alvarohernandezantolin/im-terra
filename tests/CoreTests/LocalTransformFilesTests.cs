using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de ángulos, .NTR, informe, planas-proyectadas y ficheros de las transformaciones (spec 024).</summary>
    static partial class Program
    {
        static LocalTransform TruthOf(TransformMethod m)
        {
            switch (m)
            {
                case TransformMethod.Translation2D: return Truth(m, 5, -3);
                case TransformMethod.Helmert2D: return Truth(m, 400100, 4200200, 1.0003, 0.5);
                case TransformMethod.Affine2D: return Truth(m, 1.0002, 0.0003, 400000, -0.0002, 0.9998, 4200000);
                case TransformMethod.Projective2D: return Truth(m, 1.01, 0.02, 100, -0.015, 0.99, 200, 1e-6, -2e-6);
                case TransformMethod.Translation3D: return Truth(m, 10, 20, -5);
                case TransformMethod.Helmert3D: return Truth(m, 100000, 200000, 300, 0.04, 0.1, -2.36, 1.00001);
                case TransformMethod.Helmert2DVertical: return Truth(m, 400000, 4200000, 1.0001, 0.2, 2.5);
                default: return Truth(m, 400000, 4200000, 1.0, 0.1, 2.0, 0.001, -0.002, 1000, 2000);
            }
        }

        /// <summary>T3.3 (RF-4): ángulos sexagesimales.</summary>
        static void TestTransformAngles()
        {
            double rad = -(135 + 27 / 60.0 + 12.5 / 3600.0) * Math.PI / 180;
            string s = AngleFormat.ToDms(rad, 1);
            Check(s == "-135°27′12.5″", "ToDms: " + s);
            Check(AngleFormat.TryParseDms(s, out double back) && Near(back, rad, 1e-12), "ida y vuelta del texto");
            Check(AngleFormat.TryParseDms("2 17 0", out double a) && Near(a, (2 + 17 / 60.0) * Math.PI / 180, 1e-12), "«g m s» con espacios");
            Check(AngleFormat.TryParseDms("-2.5", out double b) && Near(b, -2.5 * Math.PI / 180, 1e-12), "grados decimales con signo");
            Check(AngleFormat.TryParseDms("-0 30 0", out double c) && c < 0 && Near(c, -0.5 * Math.PI / 180, 1e-12), "el signo vale para todo el ángulo (-0° 30′)");
            Check(!AngleFormat.TryParseDms("abc", out _) && !AngleFormat.TryParseDms("", out _), "texto no válido");
            Check(AngleFormat.ToDms(0.0000000001, 3).StartsWith("0°00′00."), "ángulo casi 0");
            Check(TruthOf(TransformMethod.Helmert3D).IsSimilarity, "Helmert 3D es semejanza");
        }

        static bool ThrowsFormat(Action a) { try { a(); return false; } catch (FormatException) { return true; } }
        static bool ThrowsRange(Action a) { try { a(); return false; } catch (ArgumentOutOfRangeException) { return true; } }
        static bool ThrowsArg(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }

        /// <summary>T4 (RF-5): .NTR e informe.</summary>
        static void TestTransformNtr()
        {
            var methods = (TransformMethod[])Enum.GetValues(typeof(TransformMethod));
            foreach (var m in methods)
            {
                var pairs = MakePairs(TruthOf(m), TrPts);
                pairs[1].Used = false;
                if (m >= TransformMethod.Translation3D) pairs[2].Control = ControlUse.Horizontal;
                var t = LocalTransformFit.Fit(pairs, m);
                string text = NtrFile.ToText(t);
                var back = NtrFile.Parse(text.Split('\n'));
                bool ok = back.Method == m;
                for (int i = 0; i < t.P.Length; i++) if (!Near(back.P[i], t.P[i], 1e-12 * Math.Max(1, Math.Abs(t.P[i])))) ok = false;
                Check(ok, ".NTR ida y vuelta de " + LocalTransform.DisplayName(m) + ": parámetros");
                Check(back.Pairs.Count == 6 && !back.Pairs[1].Used && back.Pairs[2].Control == pairs[2].Control && Near(back.Pairs[0].Source.X, pairs[0].Source.X, 1e-12) && Near(back.Mse3D, t.Mse3D, 1e-9),
                    ".NTR ida y vuelta de " + LocalTransform.DisplayName(m) + ": pares y estadísticos");
            }

            var h = LocalTransformFit.Fit(MakePairs(TruthOf(TransformMethod.Helmert3D), TrPts), TransformMethod.Helmert3D);
            string txt = NtrFile.ToText(h);
            string[] order = { "[Type]", "[Parameters]", "[Inverse Parameters]", "[MSE]", "[Inverse MSE]", "[Standard Deviation]", "[Max X Residual]", "[Max Y Residual]", "[Max Z Residual]", "[Control Points]" };
            int pos = -1; bool inOrder = true;
            foreach (var k in order) { int q = txt.IndexOf(k, StringComparison.Ordinal); if (q <= pos) inOrder = false; pos = q; }
            Check(inOrder, "secciones del .NTR en el orden del manual");
            Check(txt.Contains("3D Helmert (7-parameter similarity transformation)") && txt.Contains("Point Used HControl VControl XSource YSource ZSource XTarget YTarget ZTarget XRes YRes ZRes") && txt.Contains("(Control Point"),
                "texto del tipo, cabecera de columnas y residuo máximo con su punto");

            var byParams = NtrFile.Parse(NtrFile.ToText(Truth(TransformMethod.Helmert2D, 1, 2, 1.1, 0.3)).Split('\n'));
            Check(byParams.Pairs.Count == 0 && Near(byParams.P[2], 1.1, 1e-15), ".NTR por parámetros (sin pares de control)");

            var lines = new[] { "", "[type]", "2D Translation", "", "[PARAMETERS]", "TX 5", "TY = -3", "[Control Points]", "0" };
            var tol = NtrFile.Parse(lines);
            Check(tol.Method == TransformMethod.Translation2D && tol.P[0] == 5 && tol.P[1] == -3, "lector tolerante (mayúsculas, líneas en blanco, «=»)");
            Check(ThrowsFormat(() => NtrFile.Parse(new[] { "[Type]", "Tipo raro", "[Parameters]", "TX 1" })), "tipo desconocido = error");
            Check(ThrowsFormat(() => NtrFile.Parse(new[] { "hola", "mundo" })), "fichero que no es .NTR = error");
            Check(ThrowsFormat(() => NtrFile.Parse(new[] { "[Type]", "2D Helmert (4-parameter similarity transformation)", "[Parameters]", "TX 1", "TY 1", "Scale 0", "Rotation 0" })), "escala 0 = error");
            Check(ThrowsFormat(() => NtrFile.Read(@"C:\no_existe\x.ntr")), "fichero inexistente = error");

            var rep = TransformReport.ToText(h, "prueba.ntr");
            Check(rep.Contains("DATOS DE TRANSFORMACIÓN") && rep.Contains("Matriz de rotación") && rep.Contains("PUNTOS DE CONTROL") && rep.Contains("Helmert 3D") && rep.Contains("°"), "informe de texto");
            var html = TransformReport.ToHtml(h, "a<b>.ntr");
            Check(html.Contains("<table>") && html.Contains("Puntos de control") && html.Contains("a&lt;b&gt;.ntr") && html.StartsWith("<!DOCTYPE html>"), "informe HTML (con texto escapado)");
        }

        /// <summary>T5 (RF-6, RF-7): planas↔proyectadas y ficheros de pares.</summary>
        static void TestTransformHomothety()
        {
            Check(Near(ScaleHomothety.UtmFactor(500000), 0.9996, 1e-15), "UTM: E = 500 000 → 0,9996");
            double d = 200000, expected = 0.9996 * (1 + d * d / (2 * 6371000.0 * 6371000.0));
            Check(Near(ScaleHomothety.UtmFactor(700000), expected, 1e-15) && Near(ScaleHomothety.UtmFactor(300000), expected, 1e-15) && Near(expected, 1.000093, 1e-6), "UTM a 200 km del meridiano: " + expected.ToString("0.000000"));

            var c = ScaleHomothety.Centroid(new[] { new XYZ(0, 0, 5), new XYZ(10, 0, 5), new XYZ(10, 10, 5), new XYZ(0, 10, 5) });
            Check(Near(c.X, 5, 1e-12) && Near(c.Y, 5, 1e-12), "centroide de un cuadrado");
            Check(Throws(() => ScaleHomothety.Centroid(new XYZ[0])), "centroide sin puntos = «Imposible calcular centroide»");

            var p = new XYZ(1100, 2200, 40);
            var q = ScaleHomothety.Apply(p, 1000, 2000, 0.9996);
            Check(Near(q.X, 1000 + 100 * 0.9996, 1e-9) && Near(q.Y, 2000 + 200 * 0.9996, 1e-9) && q.Z == 40, "homotecia: X, Y escaladas desde el origen y Z intacta");
            var back = ScaleHomothety.Apply(q, 1000, 2000, 0.9996, false);
            Check(Near(back.X, p.X, 1e-9) && Near(back.Y, p.Y, 1e-9), "la inversa es exacta");
            Check(Near(ScaleHomothety.Apply(new XYZ(1000, 2000, 0), 1000, 2000, 1.5).X, 1000, 1e-12), "el origen no se mueve");
            var tr = ScaleHomothety.AsTransform(1000, 2000, 0.9996);
            Check(tr.IsSimilarity && Near(tr.Apply(p).X, q.X, 1e-9), "como transformación (semejanza)");
            Check(ThrowsRange(() => ScaleHomothety.AsTransform(0, 0, 0)), "factor 0 = error");

            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "imterra_tr_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string a = System.IO.Path.Combine(dir, "origen.txt"), b = System.IO.Path.Combine(dir, "destino.txt"), o = System.IO.Path.Combine(dir, "salida.pun");
                System.IO.File.WriteAllText(a, "# origen\n1 100 200 10\n2,150,250,12\n3\t100\t300\n4 120 220 11\n1 101 201 10\nmal línea\n");
                var errs = new List<string>();
                var src = PairFiles.ReadPoints(a, errs);
                Check(src.Count == 4 && Near(src[0].X, 101, 0) && src.Count(x => x.HasZ) == 3 && errs.Count == 1, "lectura: separadores mixtos y el mismo identificador se reemplaza (" + src.Count + " puntos, " + errs.Count + " errores)");
                System.IO.File.WriteAllText(b, "1 1100 2200 10\n2 1150 2250 12\n3 1100 2300\n9 0 0 0\n");
                var dst = PairFiles.ReadPoints(b, null);
                var warns = new List<string>();
                var pairs = PairFiles.Match(src, dst, warns);
                Check(pairs.Count == 3 && pairs[0].Control == ControlUse.Full && pairs[2].Control == ControlUse.Horizontal && warns.Count == 2, "casar por identificador: 3 pares (el 3 sin cota es horizontal) y " + warns.Count + " avisos");
                var t = LocalTransformFit.Fit(pairs, TransformMethod.Translation2D);
                Check(Near(t.P[0], 1000, 1.0) && Near(t.P[1], 2000, 1.0), "traslación desde los pares");
                var th = Truth(TransformMethod.Helmert2D, 0, 0, 1, 0);
                var fr = PairFiles.TransformFile(a, o, th);
                var outLines = System.IO.File.ReadAllLines(o);
                Check(fr.Read == 4 && fr.Transformed == 4 && fr.Errors.Count == 1 && outLines[0] == "1 101.000 201.000 10.000" && outLines[2] == "3 100.000 300.000", "transformar un fichero: " + string.Join(" | ", outLines));
                Check(ThrowsArg(() => PairFiles.TransformFile(a, a, th)), "origen = destino = error");
                var fr3 = PairFiles.TransformFile(a, o, Truth(TransformMethod.Translation3D, 1, 1, 1));
                Check(fr3.Transformed == 3 && fr3.Errors.Any(e => e.Contains("no tiene cota")), "método 3D: los puntos sin cota se avisan");
            }
            finally { try { System.IO.Directory.Delete(dir, true); } catch { } }
        }

        /// <summary>T5.3 (RNF-2): rendimiento.</summary>
        static void TestTransformPerformance()
        {
            var rnd = new Random(11);
            var th = Truth(TransformMethod.Helmert2D, 400100, 4200200, 1.0003, 0.5);
            var src = new List<XYZ>();
            for (int i = 0; i < 10000; i++) src.Add(new XYZ(rnd.NextDouble() * 5000, rnd.NextDouble() * 5000, rnd.NextDouble() * 100));
            var pairs = MakePairs(th, src);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var h = LocalTransformFit.Fit(pairs, TransformMethod.Helmert2D);
            LocalTransformFit.Fit(pairs, TransformMethod.Affine2D);
            LocalTransformFit.Fit(pairs, TransformMethod.Helmert3D);
            LocalTransformFit.Fit(pairs, TransformMethod.Projective2D);
            long fit = sw.ElapsedMilliseconds;
            Check(Near(h.P[3], 0.5, 1e-9) && fit < 3000, "10 000 pares con 4 métodos en " + fit + " ms");
            sw.Restart();
            double acc = 0;
            for (int i = 0; i < 1000000; i++) { var q = h.Apply(new XYZ(i % 5000, (i * 7) % 5000, 0)); acc += q.X; }
            long ap = sw.ElapsedMilliseconds;
            Check(acc != 0 && ap < 2000, "1 000 000 de puntos transformados en " + ap + " ms");
        }

        /// <summary>T6.2 (RF-9): puntos transformados en su sitio o creados con prefijo.</summary>
        static void TestTransformPoints()
        {
            var pts = new List<EditPoint> {
                new EditPoint { Name = "1", X = 100, Y = 200, Z = 10, Code = "ALB", Level = 1 },
                new EditPoint { Name = "2", X = 150, Y = 250, Z = double.NaN, Code = "" } };
            var t = Truth(TransformMethod.Helmert2D, 1000, 2000, 1, 0);
            var inPlace = PointTransforms.Apply(pts, t, false);
            Check(inPlace.Modified.Count == 2 && inPlace.Added.Count == 0 && Near(inPlace.Modified[0].X, 1100, 1e-9) && Near(inPlace.Modified[0].Y, 2200, 1e-9) && inPlace.Modified[0].Z == 10 && double.IsNaN(inPlace.Modified[1].Z), "en su sitio: X, Y cambian y la cota no");
            Check(pts[0].X == 100, "los puntos de entrada no se modifican");
            var keep = PointTransforms.Apply(pts, t, true, "T.", 3, "TR");
            Check(keep.Added.Count == 2 && keep.Modified.Count == 0 && keep.Added[0].Name == "T.1" && keep.Added[0].Level == 3 && keep.Added[0].Code == "TR" && keep.Added[0].Tag == null, "con originales: prefijo, nivel y código");
            var keep2 = PointTransforms.Apply(pts, t, true, "T.", 0, "");
            Check(keep2.Added[0].Code == "ALB", "sin código nuevo se conserva el original");
            var t3 = Truth(TransformMethod.Translation3D, 1, 1, 1);
            var w = PointTransforms.Apply(pts, t3, false);
            Check(w.Modified.Count == 1 && w.Warnings.Count == 1 && Near(w.Modified[0].Z, 11, 1e-12), "método 3D: el punto sin cota se avisa y no se transforma");
        }
    }
}
