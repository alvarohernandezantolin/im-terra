using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static void CheckXY(IList<EditPoint> got, string expectedFile, string what, double tol = 2e-3)
        {
            var exp = ReadPointDump(expectedFile);
            Check(got.Count == exp.Count, what + ": " + got.Count + " puntos y se esperaban " + exp.Count);
            var byName = got.ToDictionary(p => p.Name);
            foreach (var e in exp)
            {
                var g = byName[e.Name];
                Check(Math.Abs(g.X - e.X) <= tol && Math.Abs(g.Y - e.Y) <= tol && (double.IsNaN(e.Z) || Math.Abs(g.Z - e.Z) <= tol),
                    what + ": punto " + e.Name + " (" + g.X.ToString("0.####") + ", " + g.Y.ToString("0.####") + ", " + g.Z.ToString("0.####") + ") y se esperaba (" + e.X + ", " + e.Y + ", " + e.Z + ")");
            }
        }

        /// <summary>Spec 021, RF-10: girar en gradianes, sentido horario.</summary>
        static void TestRotate()
        {
            // Oráculo p9: 90 gon (= 81°) horario alrededor de (250, 250) sobre el estado p8
            var p8 = ReadPointDump(P021("p8_renum_5_inc10.txt"));
            var r = Transform.Rotate(p8, 250, 250, 90);
            Check(r.Selected == 97 && r.Modified.Count == 97, "giro de 97 puntos");
            var p9 = ApplyResult(p8, r);
            CheckXY(p9, P021("p9_giro_90_en_250_250.txt"), "girar 90 gon en (250, 250) (p9)");
            Check(p9.Zip(p8, (a, b) => a.Z == b.Z && a.Code == b.Code && a.Name == b.Name && a.Layer == b.Layer).All(x => x), "la Z y los demás datos no cambian");
            Check(p9.All(p => Math.Abs(Math.Sqrt((p.X - 250) * (p.X - 250) + (p.Y - 250) * (p.Y - 250)) - Math.Sqrt(Math.Pow(p8.First(q => q.Name == p.Name).X - 250, 2) + Math.Pow(p8.First(q => q.Name == p.Name).Y - 250, 2))) < 1e-9), "el radio se conserva");
            Check(p8[0].X == 256.992, "la entrada no cambia");

            // Sentido: 100 gon horario lleva el eje X al eje −Y (norte → este, como un acimut)
            var one = Transform.Rotate(new[] { EP("1", 10, 0, 5), EP("2", 0, 10, 5) }, 0, 0, 100).Modified;
            Check(Math.Abs(one[0].X) < 1e-9 && Math.Abs(one[0].Y + 10) < 1e-9 && Math.Abs(one[1].X - 10) < 1e-9 && Math.Abs(one[1].Y) < 1e-9, "100 gon horario: (10,0)→(0,−10) y (0,10)→(10,0)");
            Check(Transform.Rotate(new[] { EP("1", 10, 0, 5) }, 0, 0, 0).IsEmpty && Transform.Rotate(new[] { EP("1", 10, 0, 5) }, 3, 3, 400).Modified.Count <= 1, "0 gon no cambia nada y 400 gon es una vuelta");
            var full = Transform.Rotate(new[] { EP("1", 10, 7, 5) }, 3, 3, 400);
            Check(full.IsEmpty || (Math.Abs(full.Modified[0].X - 10) < 1e-9 && Math.Abs(full.Modified[0].Y - 7) < 1e-9), "400 gon vuelve al punto");
            var neg = Transform.Rotate(new[] { EP("1", 10, 0, 5) }, 0, 0, -100).Modified[0];
            Check(Math.Abs(neg.X) < 1e-9 && Math.Abs(neg.Y - 10) < 1e-9, "negativo = antihorario");
            var half = Transform.Rotate(new[] { EP("1", 10, 0, 5) }, 0, 0, 200).Modified[0];
            Check(Math.Abs(half.X + 10) < 1e-9 && Math.Abs(half.Y) < 1e-9, "200 gon = media vuelta");
            // El origen no se mueve (origen sobre un punto)
            var withOrigin = Transform.Rotate(new[] { EP("1", 4, 4, 0), EP("2", 6, 4, 0) }, 4, 4, 100);
            Check(withOrigin.Modified.Count == 1 && withOrigin.Modified[0].Name == "2", "el punto que es el origen no cambia");
            Check(Transform.FindOrigin(p8, "15").Name == "15" && Transform.FindOrigin(p8, " 15 ") != null && Transform.FindOrigin(p8, "zz") == null && Transform.FindOrigin(p8, null) == null, "buscar el origen por nombre");

            // Absoluto (p17g): ángulo 50 gon alrededor de (0, 0) sobre el estado p17f
            var p17f = ReadPointDump(P021("p17f_trasl_abs_z.txt"));
            var abs = ApplyResult(p17f, Transform.Rotate(p17f, 0, 0, 50, RotateMode.Absolute, 20));
            CheckXY(abs, P021("p17g_giro_abs50.txt"), "giro absoluto 50 gon, referencia ignorada (p17g)");
            // Relativo con referencia (p17h): ángulo 50 − referencia 20 = 30 gon, sobre el estado p17g
            var rel = ApplyResult(abs, Transform.Rotate(abs, 0, 0, 50, RotateMode.Relative, 20));
            CheckXY(rel, P021("p17h_giro_rel_ref20_ang50.txt"), "giro relativo 50 − 20 = 30 gon (p17h)");
            // Origen en un punto (p17i): 100 gon alrededor del punto 1 sobre el estado p17h
            var o = Transform.FindOrigin(rel, "1");
            var pun = ApplyResult(rel, Transform.Rotate(rel, o.X, o.Y, 100));
            CheckXY(pun, P021("p17i_giro_punto1_100.txt"), "giro de 100 gon alrededor del punto 1 (p17i)");
            Check(pun.First(p => p.Name == "1").X == o.X && pun.First(p => p.Name == "1").Y == o.Y, "el punto origen queda fijo");

            // Datos no válidos
            Check(Transform.Rotate(p8, 0, 0, double.NaN).Warnings.Count == 1 && Transform.Rotate(p8, double.NaN, 0, 10).IsEmpty, "NaN no gira ni modifica");
            Check(Transform.Rotate(new EditPoint[0], 0, 0, 10).Selected == 0, "sin puntos");
        }

        /// <summary>Spec 021, RF-11: trasladar.</summary>
        static void TestTranslate()
        {
            // Oráculo p10: relativo (10, −5), solo planimétrico, sobre el estado p9
            var p9 = ReadPointDump(P021("p9_giro_90_en_250_250.txt"));
            var r = Transform.Translate(p9, 10, -5);
            Check(r.Selected == 97 && r.Modified.Count == 97, "traslado de 97 puntos");
            CheckXY(ApplyResult(p9, r), P021("p10_trasl_10_-5.txt"), "trasladar (10, −5) (p10)", 1e-9 + 1e-3);
            Check(r.Modified.All((q) => q.Z == p9.First(p => p.Name == q.Name).Z), "la Z no cambia si es planimétrico");
            // Aunque se dé dz, planimétrico lo ignora; sin planimétrico se suma
            Check(Transform.Translate(new[] { EP("1", 0, 0, 10) }, 1, 2, 5, true).Modified[0].Z == 10, "planimétrico ignora Z");
            var z = Transform.Translate(new[] { EP("1", 0, 0, 10), EP("2", 1, 1, double.NaN) }, 1, 2, 5, false).Modified;
            Check(z[0].Z == 15 && double.IsNaN(z[1].Z) && z[1].X == 2 && z[1].Y == 3, "con Z: se suma y un punto sin cota se queda sin cota");
            Check(Transform.Translate(p9, 0, 0).IsEmpty && Transform.Translate(p9, 0, 0, 3, true).IsEmpty && !Transform.Translate(p9, 0, 0, 3, false).IsEmpty, "desplazamiento 0 no cambia nada (y solo la Z cambia sin planimétrico)");

            // Absoluto con Z (p17f): origen (10, 10, 100) → destino (1010, 2010, 105): (1000, 2000, +5), sobre el estado p17e
            var p17e = ReadPointDump(P021("p17e_filtro3d_capa.txt"));
            var abs = ApplyResult(p17e, Transform.TranslateAbsolute(p17e, 10, 10, 100, 1010, 2010, 105, false));
            CheckXY(abs, P021("p17f_trasl_abs_z.txt"), "trasladar absoluto con Z (p17f)");
            // Absoluto planimétrico: la Z no se mueve
            var abp = Transform.TranslateAbsolute(new[] { EP("1", 0, 0, 10) }, 10, 10, 100, 1010, 2010, 105, true).Modified[0];
            Check(abp.X == 1000 && abp.Y == 2000 && abp.Z == 10, "absoluto planimétrico");
            Check(Transform.Translate(p9, double.NaN, 0).Warnings.Count == 1 && Transform.Translate(p9, 0, double.PositiveInfinity).IsEmpty, "datos no válidos");
            Check(Transform.Translate(new EditPoint[0], 1, 1).Selected == 0, "sin puntos");
        }
    }
}
