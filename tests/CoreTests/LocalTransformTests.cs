using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de las transformaciones de coordenadas locales (spec 024): casos construidos con parámetros conocidos (no hay oráculo de el programa de referencia).</summary>
    static partial class Program
    {

        static List<ControlPair> MakePairs(LocalTransform truth, IEnumerable<XYZ> src, ControlUse use = ControlUse.Full)
        {
            int i = 1;
            return src.Select(s => new ControlPair((i++).ToString(), s, truth.Apply(s), use)).ToList();
        }

        static readonly XYZ[] TrPts = {
            new XYZ(1000, 2000, 50), new XYZ(1500, 2100, 60), new XYZ(1200, 2600, 55), new XYZ(1700, 2800, 70), new XYZ(900, 2400, 45), new XYZ(1300, 2250, 52) };

        static LocalTransform Truth(TransformMethod m, params double[] p)
        {
            var t = new LocalTransform(m);
            for (int i = 0; i < p.Length; i++) t.P[i] = p[i];
            return t;
        }

        /// <summary>T1 (RF-1, RF-3): métodos 2D.</summary>
        static void TestTransform2D()
        {
            // traslaciones
            var tr = LocalTransformFit.Fit(MakePairs(Truth(TransformMethod.Translation2D, 5, -3), TrPts), TransformMethod.Translation2D);
            Check(Near(tr.P[0], 5, 1e-9) && Near(tr.P[1], -3, 1e-9) && tr.MseH < 1e-9, "traslación 2D recupera (5,-3)");
            Check(Near(LocalTransformFit.Fit(MakePairs(Truth(TransformMethod.Translation2D, 5, -3), TrPts.Take(1)), TransformMethod.Translation2D).P[0], 5, 1e-9), "traslación con un solo par");

            // Helmert 2D exacto
            var th = Truth(TransformMethod.Helmert2D, 400100, 4200200, 1.0003, 0.5);
            var h = LocalTransformFit.Fit(MakePairs(th, TrPts), TransformMethod.Helmert2D);
            Check(Near(h.P[0], 400100, 1e-6) && Near(h.P[1], 4200200, 1e-6) && Near(h.P[2], 1.0003, 1e-9) && Near(h.P[3], 0.5, 1e-9), "Helmert 2D recupera los parámetros");
            Check(h.MseH < 1e-8 && h.Redundancy == 2 * 6 - 4, "Helmert 2D exacto: ECM ~0 y redundancia " + h.Redundancy);
            Check(Near(h.RotationRad, 0.5, 1e-9) && Near(h.ScaleX, 1.0003, 1e-9), "Helmert 2D: giro y escala derivados");

            // con ruido: igual que Transform2D
            var rnd = new Random(7);
            var noisy = MakePairs(th, TrPts);
            foreach (var p in noisy) p.Target = new XYZ(p.Target.X + (rnd.NextDouble() - 0.5) * 0.1, p.Target.Y + (rnd.NextDouble() - 0.5) * 0.1, p.Target.Z);
            var h2 = LocalTransformFit.Fit(noisy, TransformMethod.Helmert2D);
            var t2 = Transform2D.Fit(noisy.Select(p => p.Source).ToList(), noisy.Select(p => p.Target).ToList(), TransformType.Helmert);
            bool same = true;
            foreach (var p in TrPts) { var a = h2.Apply(p); t2.Apply(p.X, p.Y, out double xo, out double yo); if (!Near(a.X, xo, 1e-7) || !Near(a.Y, yo, 1e-7)) same = false; }
            Check(same && Near(h2.MseH, t2.Rms, 1e-9), "Helmert 2D con ruido = Transform2D (ECM " + h2.MseH.ToString("0.#####") + " / " + t2.Rms.ToString("0.#####") + ")");

            // afín
            var ta = Truth(TransformMethod.Affine2D, 1.0002, 0.0003, 400000, -0.0002, 0.9998, 4200000);
            var a1 = LocalTransformFit.Fit(MakePairs(ta, TrPts), TransformMethod.Affine2D);
            bool ok = true; for (int i = 0; i < 6; i++) if (!Near(a1.P[i], ta.P[i], 1e-8)) ok = false;
            Check(ok && a1.MseH < 1e-8, "afín recupera A…F");
            var a2 = LocalTransformFit.Fit(noisy, TransformMethod.Affine2D);
            var t3 = Transform2D.Fit(noisy.Select(p => p.Source).ToList(), noisy.Select(p => p.Target).ToList(), TransformType.Afin);
            Check(Near(a2.P[0], t3.A, 1e-9) && Near(a2.P[1], t3.B, 1e-9) && Near(a2.P[2], t3.C, 1e-6) && Near(a2.P[5], t3.F, 1e-6) && Near(a2.MseH, t3.Rms, 1e-9), "afín con ruido = Transform2D");
            Check(Near(a1.ScaleX, Math.Sqrt(1.0002 * 1.0002 + 0.0002 * 0.0002), 1e-12), "afín: escala X derivada");

            // proyectiva
            var tp = Truth(TransformMethod.Projective2D, 1.01, 0.02, 100, -0.015, 0.99, 200, 1e-6, -2e-6);
            var pr = LocalTransformFit.Fit(MakePairs(tp, TrPts), TransformMethod.Projective2D);
            Check(Near(pr.P[0], 1.01, 1e-7) && Near(pr.P[2], 100, 1e-4) && Near(pr.P[6], 1e-6, 1e-10) && Near(pr.P[7], -2e-6, 1e-10) && pr.MseH < 1e-6, "proyectiva recupera los 8 parámetros (ECM " + pr.MseH + ")");
            var four = MakePairs(tp, TrPts.Take(4));
            var p4 = LocalTransformFit.Fit(four, TransformMethod.Projective2D);
            bool corners = four.All(q => { var c = p4.Apply(q.Source); return Near(c.X, q.Target.X, 1e-6) && Near(c.Y, q.Target.Y, 1e-6); });
            Check(corners && p4.Redundancy == 0 && p4.StdDev.All(s => s == 0), "proyectiva con 4 pares lleva las 4 esquinas a las 4 esquinas, sin redundancia");

            // errores
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, TrPts.Take(1)), TransformMethod.Helmert2D)), "Helmert con 1 par = error");
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, TrPts.Take(2)), TransformMethod.Affine2D)), "afín con 2 pares = error");
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, TrPts.Take(3)), TransformMethod.Projective2D)), "proyectiva con 3 pares = error");
            var line = new[] { new XYZ(0, 0, 0), new XYZ(10, 10, 0), new XYZ(20, 20, 0), new XYZ(30, 30, 0) };
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, line), TransformMethod.Affine2D)), "afín con puntos alineados = error");
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, line), TransformMethod.Projective2D)), "proyectiva con puntos alineados = error");
            var same2 = new[] { new XYZ(5, 5, 0), new XYZ(5, 5, 0) };
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, same2), TransformMethod.Helmert2D)), "Helmert con origen coincidente = error");
            var zero = new[] { new ControlPair("1", new XYZ(0, 0, 0), new XYZ(7, 7, 0)), new ControlPair("2", new XYZ(10, 0, 0), new XYZ(7, 7, 0)) };
            Check(Throws(() => LocalTransformFit.Fit(zero, TransformMethod.Helmert2D)), "escala 0 = error");
        }

        static bool Throws(Action a)
        {
            try { a(); return false; } catch (ArgumentException) { return true; } catch (InvalidOperationException) { return true; }
        }

        /// <summary>T2 (RF-2): métodos 3D y 2D+1D.</summary>
        static void TestTransform3D()
        {
            var t3 = Truth(TransformMethod.Translation3D, 10, 20, -5);
            var r3 = LocalTransformFit.Fit(MakePairs(t3, TrPts), TransformMethod.Translation3D);
            Check(Near(r3.P[0], 10, 1e-9) && Near(r3.P[1], 20, 1e-9) && Near(r3.P[2], -5, 1e-9), "traslación 3D");

            // Helmert 3D con los giros del ejemplo del manual (2°17′ y −135°27′)
            double rx = (2 + 17 / 60.0) * Math.PI / 180, rz = -(135 + 27 / 60.0) * Math.PI / 180;
            var th = Truth(TransformMethod.Helmert3D, 100000, 200000, 300, rx, 0.1, rz, 1.00001);
            var h3 = LocalTransformFit.Fit(MakePairs(th, TrPts), TransformMethod.Helmert3D);
            bool ok = true; for (int i = 0; i < 7; i++) if (!Near(h3.P[i], th.P[i], 1e-7)) { ok = false; Console.WriteLine("  P" + i + " " + h3.P[i] + " vs " + th.P[i]); }
            Check(ok, "Helmert 3D recupera los 7 parámetros (giro de −135°)");
            Check(h3.Mse3D < 1e-7, "Helmert 3D exacto: ECM " + h3.Mse3D);
            // con 3 pares
            var h3b = LocalTransformFit.Fit(MakePairs(th, TrPts.Take(3)), TransformMethod.Helmert3D);
            Check(Near(h3b.P[6], 1.00001, 1e-8) && h3b.Redundancy == 9 - 7, "Helmert 3D con 3 pares, redundancia " + h3b.Redundancy);
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(th, TrPts.Take(2)), TransformMethod.Helmert3D)), "Helmert 3D con 2 pares = error");
            var flat = TrPts.Select(p => new XYZ(p.X, p.Y, 0)).ToArray();
            var hf = LocalTransformFit.Fit(MakePairs(Truth(TransformMethod.Helmert3D, 5, 6, 7, 0, 0, 0.3, 1.0), flat), TransformMethod.Helmert3D);
            Check(Near(hf.P[5], 0.3, 1e-8), "Helmert 3D con puntos coplanares");

            // pares con control H y V mezclados
            var mixed = MakePairs(th, TrPts);
            mixed[3].Control = ControlUse.Horizontal; mixed[4].Control = ControlUse.Vertical;
            var hm = LocalTransformFit.Fit(mixed, TransformMethod.Helmert3D);
            Check(Near(hm.P[6], 1.00001, 1e-8) && Near(hm.P[5], rz, 1e-8), "Helmert 3D con pares H y V");
            Check(double.IsNaN(mixed[3].ResZ) && double.IsNaN(mixed[4].ResX) && !double.IsNaN(mixed[4].ResZ), "residuos solo de las componentes que se usan");

            // 2D + 1D
            var tv = Truth(TransformMethod.Helmert2DVertical, 400000, 4200000, 1.0001, 0.2, 2.5);
            var hv = LocalTransformFit.Fit(MakePairs(tv, TrPts), TransformMethod.Helmert2DVertical);
            Check(Near(hv.P[4], 2.5, 1e-9) && Near(hv.P[3], 0.2, 1e-9) && hv.MseV < 1e-9, "Helmert 2D + vertical recupera Tz");
            var onlyV = MakePairs(tv, TrPts); onlyV[5].Control = ControlUse.Vertical;
            Check(Near(LocalTransformFit.Fit(onlyV, TransformMethod.Helmert2DVertical).P[4], 2.5, 1e-9), "2D+1D con un par solo vertical");
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(tv, TrPts.Take(1)), TransformMethod.Helmert2DVertical)), "2D+1D con 1 par = error");

            var ts = Truth(TransformMethod.Helmert2DVerticalSlopes, 400000, 4200000, 1.0, 0.1, 2.0, 0.001, -0.002, TrPts[0].X, TrPts[0].Y);
            var hs = LocalTransformFit.Fit(MakePairs(ts, TrPts), TransformMethod.Helmert2DVerticalSlopes);
            Check(Near(hs.P[4], 2.0, 1e-8) && Near(hs.P[5], 0.001, 1e-9) && Near(hs.P[6], -0.002, 1e-9) && Near(hs.P[7], TrPts[0].X, 1e-9) && hs.MseV < 1e-8, "2D+1D con pendientes recupera Tz, Px y Py");
            Check(Throws(() => LocalTransformFit.Fit(MakePairs(ts, TrPts.Take(2)), TransformMethod.Helmert2DVerticalSlopes)), "pendientes con 2 pares = error");
        }

        /// <summary>T3 (RF-3, RF-4): estadísticos, inversa y aplicar.</summary>
        static void TestTransformStats()
        {
            // traslación con residuos conocidos: la media de ±0,1 da Tx = 1, Ty = 0
            var pairs = new List<ControlPair> {
                new ControlPair("A", new XYZ(0, 0, 0), new XYZ(1.1, 0, 0)),
                new ControlPair("B", new XYZ(10, 0, 0), new XYZ(10.9, 0, 0)),
                new ControlPair("C", new XYZ(0, 10, 0), new XYZ(1, 10.1, 0)),
                new ControlPair("D", new XYZ(10, 10, 0), new XYZ(11, 9.9, 0)) };
            var t = LocalTransformFit.Fit(pairs, TransformMethod.Translation2D);
            Check(Near(t.P[0], 1, 1e-12) && Near(t.P[1], 0, 1e-12), "traslación con residuos conocidos");
            Check(Near(pairs[0].ResX, 0.1, 1e-12) && Near(pairs[1].ResX, -0.1, 1e-12) && Near(pairs[2].ResY, 0.1, 1e-12) && Near(pairs[3].ResY, -0.1, 1e-12), "residuos destino − calculado");
            Check(Near(t.MseH, 0.1, 1e-12) && Near(t.MaxResX, 0.1, 1e-12) && t.MaxResXName == "A", "ECM 0,1 y residuo máximo con su punto (" + t.MaxResXName + ")");
            Check(t.Redundancy == 6 && Near(t.StdDev[0], Math.Sqrt(0.04 / 6) / 2, 1e-9), "redundancia 6 y desviación de Tx " + t.StdDev[0]);

            // par no usado: se muestra el residuo pero no cuenta
            var rows = MakePairs(Truth(TransformMethod.Helmert2D, 10, 20, 1.0, 0.3), TrPts);
            rows[2].Target = new XYZ(rows[2].Target.X + 5, rows[2].Target.Y, rows[2].Target.Z);
            var withBad = LocalTransformFit.Fit(rows, TransformMethod.Helmert2D);
            rows[2].Used = false;
            var withoutBad = LocalTransformFit.Fit(rows, TransformMethod.Helmert2D);
            Check(withBad.MseH > 0.5 && withoutBad.MseH < 1e-8 && Near(withoutBad.P[3], 0.3, 1e-9), "quitar el par con error grosero recupera el ajuste");
            Check(Near(rows[2].ResX, 5, 1e-6), "el par no usado conserva su residuo (" + rows[2].ResX + ")");

            // inversa: todos los métodos
            var methods = new List<LocalTransform> {
                Truth(TransformMethod.Translation2D, 5, -3),
                Truth(TransformMethod.Helmert2D, 400100, 4200200, 1.0003, 0.5),
                Truth(TransformMethod.Affine2D, 1.0002, 0.0003, 400000, -0.0002, 0.9998, 4200000),
                Truth(TransformMethod.Projective2D, 1.01, 0.02, 100, -0.015, 0.99, 200, 1e-6, -2e-6),
                Truth(TransformMethod.Translation3D, 10, 20, -5),
                Truth(TransformMethod.Helmert3D, 100000, 200000, 300, 0.04, 0.1, -2.36, 1.00001),
                Truth(TransformMethod.Helmert2DVertical, 400000, 4200000, 1.0001, 0.2, 2.5),
                Truth(TransformMethod.Helmert2DVerticalSlopes, 400000, 4200000, 1.0, 0.1, 2.0, 0.001, -0.002, 1000, 2000) };
            foreach (var m in methods)
            {
                var inv = m.Inverse();
                bool ok = true;
                foreach (var p in TrPts)
                {
                    var q = m.Apply(p); var back = m.ApplyInverse(q); var back2 = inv.Apply(q);
                    if (!Near(back.X, p.X, 1e-6) || !Near(back.Y, p.Y, 1e-6) || !Near(back.Z, p.Z, 1e-6)) ok = false;
                    if (!Near(back2.X, p.X, 1e-6) || !Near(back2.Y, p.Y, 1e-6) || !Near(back2.Z, p.Z, 1e-6)) ok = false;
                }
                Check(ok, "inversa de " + LocalTransform.DisplayName(m.Method) + " (ApplyInverse y parámetros de la inversa)");
            }
            var fitted = LocalTransformFit.Fit(MakePairs(methods[1], TrPts), TransformMethod.Helmert2D);
            Check(fitted.Inverse().MseH < 1e-6, "estadísticos de la inversa");

            // ángulos y semejanza
            Check(Near(fitted.ScaleX, fitted.ScaleY, 1e-15) && fitted.IsSimilarity && !LocalTransformFit.Fit(MakePairs(methods[2], TrPts), TransformMethod.Affine2D).IsSimilarity, "IsSimilarity");
        }
    }
}
