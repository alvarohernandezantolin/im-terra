using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 027a: bases de replanteo y replanteo por eje, por PK y por puntos. Oráculos de el programa de referencia en _pruebas\replanteo_027 (§57).
    static partial class Program
    {
        static string K027(string file) { return Pruebas25(Path.Combine("replanteo_027", file)); }

        /// <summary>T1.1 (RF-1): modelo de base, validación, duplicados y código PK/desplazamiento.</summary>
        static void TestStakeBase()
        {
            Check(StakeBase.ValidName("BR1") && StakeBase.ValidName("P1607") && StakeBase.ValidName("ABCDEFGH") && StakeBase.ValidName("a"), "nombres válidos");
            Check(!StakeBase.ValidName("") && !StakeBase.ValidName(null) && !StakeBase.ValidName("ABCDEFGHI") && !StakeBase.ValidName("A B") && !StakeBase.ValidName("A-1") && !StakeBase.ValidName("A,1"), "nombres inválidos (vacío, más de 8, espacio, signos)");
            Check(StakeBase.ValidCode("") && StakeBase.ValidCode(null) && StakeBase.ValidCode("PK100,-5") && StakeBase.ValidCode("12345678901234") && !StakeBase.ValidCode("123456789012345"), "código de hasta 14 caracteres");
            var b = new StakeBase { Name = "BR1", X = 10, Y = 20, Z = 5, Code = "PK1,0" };
            Check(b.Validate() == null && b.Scale == 1, "base válida con anamorfosis 1 por defecto");
            Check(new StakeBase { Name = "BASE_LARGA_1", X = 0, Y = 0 }.Validate() != null && new StakeBase { Name = "A", X = double.NaN, Y = 0 }.Validate() != null && new StakeBase { Name = "A", X = 0, Y = 0, Scale = 0 }.Validate() != null && new StakeBase { Name = "A", X = 0, Y = 0, Code = "123456789012345" }.Validate() != null, "bases inválidas con su mensaje");
            var list = new List<StakeBase> { b, new StakeBase { Name = "BR2", X = 30, Y = 40, Z = 0 } };
            Check(StakeBase.FindDuplicate(list, new StakeBase { Name = "br1", X = 99, Y = 99 }) != null, "mismo nombre (sin distinguir mayúsculas) es duplicado");
            Check(StakeBase.FindDuplicate(list, new StakeBase { Name = "NUEVA", X = 30.0004, Y = 40 }) != null, "mismas X, Y (a 0,5 mm) es duplicado");
            Check(StakeBase.FindDuplicate(list, new StakeBase { Name = "NUEVA", X = 30.002, Y = 40 }) == null && StakeBase.FindDuplicate(list, new StakeBase { Name = "NUEVA", X = 1, Y = 1 }) == null, "distinta posición y nombre no es duplicado");
            Check(StakeBase.FindDuplicate(list, list[0]) == null,"una base no es duplicado de sí misma");
            // código PK y desplazamiento (observado: printf %.0f, medio entero al par)
            Check(StakeCode.Format(100, -5) == "PK100,-5" && StakeCode.Format(110.5, 3) == "PK110,3" && StakeCode.Format(250.25, 10) == "PK250,10" && StakeCode.Format(507.067, -2.5) == "PK507,-2", "códigos PK100,-5, PK110,3, PK250,10 y PK507,-2 (los de el programa de referencia)");
            Check(StakeCode.Format(495.2, -5) == "PK495,-5" && StakeCode.Format(8, -5) == "PK8,-5" && StakeCode.Format(0, 0) == "PK0,0" && StakeCode.Format(111.5, 0.2) == "PK112,0" && StakeCode.Format(1, -0.2) == "PK1,0", "otros redondeos y el −0 se escribe 0");
            Check(StakeCode.Format(123456.4, -123456.4).Length <= 14 && StakeCode.Format(12345678901, 5).Length == 14, "el código nunca pasa de 14 caracteres");
        }

        /// <summary>T2.1 (RF-3): azimut centesimal desde el norte en sentido horario y distancia.</summary>
        static void TestStakingAzimuth()
        {
            Check(Math.Abs(Staking.Azimuth(0, 0, 0, 1)) < 1e-12 && Math.Abs(Staking.Azimuth(0, 0, 1, 0) - 100) < 1e-9 && Math.Abs(Staking.Azimuth(0, 0, 0, -1) - 200) < 1e-9 && Math.Abs(Staking.Azimuth(0, 0, -1, 0) - 300) < 1e-9, "norte 0, este 100, sur 200 y oeste 300 gon");
            Check(Math.Abs(Staking.Azimuth(0, 0, 1, 1) - 50) < 1e-9 && Math.Abs(Staking.Azimuth(0, 0, -1, -1) - 250) < 1e-9, "diagonales a 50 y 250 gon");
            Check(Staking.Azimuth(5, 5, 5, 5) == 0 && Staking.Distance(5, 5, 5, 5) == 0, "dos puntos iguales: azimut 0 y distancia 0");
            Check(Math.Abs(Staking.Distance(0, 0, 3, 4) - 5) < 1e-12, "distancia 3-4-5");
            var r = new Random(27);
            double maxErr = 0;
            for (int i = 0; i < 1000; i++)
            {
                double x1 = r.NextDouble() * 1e6, y1 = r.NextDouble() * 5e6, x2 = x1 + (r.NextDouble() - .5) * 400, y2 = y1 + (r.NextDouble() - .5) * 400;
                double a = Staking.Azimuth(x1, y1, x2, y2), b = Staking.Azimuth(x2, y2, x1, y1);
                double d = Math.Abs(((a - b) % 400 + 400) % 400 - 200);
                maxErr = Math.Max(maxErr, d);
                if (a < 0 || a >= 400) { Check(false, "azimut fuera de [0, 400): " + a); return; }
            }
            Check(maxErr < 1e-7, "A→B y B→A difieren en 200 gon (error máximo " + maxErr.ToString("0.0e+0", CultureInfo.InvariantCulture) + ")");
            // oráculo de el programa de referencia (rep_eje_pol.txt, estación BR1); los puntos vienen redondeados al milímetro: tolerancia de 0,006 gon a 10 m
            double bx = 335139.421, by = 4084662.823;
            var rows = new[] { new[] { 335140.388, 4084652.870, 193.8343, 10.000 }, new[] { 335151.485, 4084661.241, 108.3020, 12.168 }, new[] { 335147.984, 4084651.874, 157.7478, 13.900 }, new[] { 335161.549, 4084654.691, 122.4197, 23.575 }, new[] { 335154.534, 4084647.564, 150.3052, 21.476 } };
            double maxA = 0, maxD = 0;
            foreach (var q in rows)
            {
                maxA = Math.Max(maxA, Math.Abs(Staking.Azimuth(bx, by, q[0], q[1]) - q[2]));
                maxD = Math.Max(maxD, Math.Abs(Staking.Distance(bx, by, q[0], q[1]) - q[3]));
            }
            Check(maxA < 0.006 && maxD < 0.0011, "5 filas de el programa de referencia desde BR1: azimut " + maxA.ToString("0.0000", CultureInfo.InvariantCulture) + " gon, distancia " + maxD.ToString("0.0000", CultureInfo.InvariantCulture) + " m");
            Check(Math.Abs(Staking.Azimuth(335139.421, 4084662.823, 335094.144, 4084598.822) - 239.1969) < 0.0005 && Math.Abs(Staking.Distance(335139.421, 4084662.823, 335094.144, 4084598.822) - 78.397) < 0.0006, "BR1→BR2: 239,1969 gon y 78,397 m (cabecera de el programa de referencia)");
            // unidades
            Check(Math.Abs(Staking.Convert(100, AngleUnit.Degrees) - 90) < 1e-12 && Staking.Convert(123.4567, AngleUnit.Gon) == 123.4567 && Math.Abs(Staking.Convert(400 - 1e-13, AngleUnit.Degrees) - 360) < 1e-9, "conversión a grados y gon");
            Check(Math.Abs(Staking.FromUnit(90, AngleUnit.Degrees) - 100) < 1e-12 && Staking.UnitSymbol(AngleUnit.Gon) == "g" && Staking.UnitSymbol(AngleUnit.Degrees) == "°", "conversión inversa y símbolos");
            Check(Math.Abs(Staking.Normalize(-50) - 350) < 1e-12 && Math.Abs(Staking.Normalize(450) - 50) < 1e-12 && Staking.Normalize(400) == 0 && Staking.Normalize(0) == 0, "normalizar a [0, 400)");
        }

        /// <summary>T2.2 (RF-4): polar, bisección según coordenadas y bisección por cero recíproco (oráculos de el programa de referencia: estación BR1, referencia BR2).</summary>
        static void TestStakeFrame()
        {
            var br1 = new StakeBase { Name = "BR1", X = 335139.421, Y = 4084662.823, Z = 50 };
            var br2 = new StakeBase { Name = "BR2", X = 335094.144, Y = 4084598.822, Z = 250.5 };
            var pts = new[] { new[] { 335140.388, 4084652.870 }, new[] { 335151.485, 4084661.241 }, new[] { 335147.984, 4084651.874 }, new[] { 335161.549, 4084654.691 }, new[] { 335154.534, 4084647.564 } };
            // bisección según coordenadas: Az/Dist 1 (de BR1) y Az/Dist 2 (de BR2) [APP §57]
            var coord = new[] { new[] { 193.8343, 10.000, 45.0560, 71.132 }, new[] { 108.3020, 12.168, 47.3025, 84.759 }, new[] { 157.7478, 13.900, 50.4693, 75.586 }, new[] { 122.4197, 23.575, 55.9399, 87.549 }, new[] { 150.3052, 21.476, 56.7690, 77.607 } };
            var fb = StakeFrame.Create(br1, br2, StakeMethod.Bisection);
            Check(Math.Abs(fb.HeaderAzimuth - 239.1969) < 0.0005 && Math.Abs(fb.HeaderDistance - 78.397) < 0.0006 && fb.HasSecond, "cabecera: BR1→BR2 a 239,1969 gon y 78,397 m");
            double m = 0;
            for (int i = 0; i < pts.Length; i++)
            {
                var r = fb.Read(pts[i][0], pts[i][1]);
                m = Math.Max(m, Math.Max(Math.Max(Math.Abs(r.Az1 - coord[i][0]), Math.Abs(r.Dist1 - coord[i][1])), Math.Max(Math.Abs(r.Az2 - coord[i][2]), Math.Abs(r.Dist2 - coord[i][3]))));
            }
            Check(m < 0.006, "bisección según coordenadas: 5 filas de el programa de referencia, error máximo " + m.ToString("0.0000", CultureInfo.InvariantCulture));
            // cero recíproco: Az 1 = az(E→P) − az(E→R); Az 2 = az(R→P) − az(R→E) [APP §57]
            var fz = StakeFrame.Create(br1, br2, StakeMethod.ZeroReciprocal);
            Check(Math.Abs(fz.ZeroReading - 160.8031) < 0.0005, "C.H = 400 − az(BR1→BR2) = 160,8031 gon: " + fz.ZeroReading.ToString("0.0000", CultureInfo.InvariantCulture));
            var zero = new[] { new[] { 354.6374, 5.8591 }, new[] { 269.1051, 8.1056 }, new[] { 318.5509, 11.2724 } };
            m = 0;
            for (int i = 0; i < zero.Length; i++)
            {
                var r = fz.Read(pts[i][0], pts[i][1]);
                m = Math.Max(m, Math.Max(Math.Abs(r.Az1 - zero[i][0]), Math.Abs(r.Az2 - zero[i][1])));
                Check(Math.Abs(r.Dist1 - coord[i][1]) < 0.0011 && Math.Abs(r.Dist2 - coord[i][3]) < 0.0011, "cero recíproco: las distancias son las mismas (fila " + (i + 1) + ")");
            }
            Check(m < 0.006, "cero recíproco: 3 filas de el programa de referencia, error máximo " + m.ToString("0.0000", CultureInfo.InvariantCulture));
            // polar: solo la estación; con referencia la cabecera lleva su azimut y distancia
            var fp = StakeFrame.Create(br1, null, StakeMethod.Polar);
            var rp = fp.Read(pts[0][0], pts[0][1]);
            Check(!fp.HasSecond && double.IsNaN(fp.HeaderAzimuth) && Math.Abs(rp.Az1 - 193.8343) < 0.006 && double.IsNaN(rp.Az2) && double.IsNaN(rp.Dist2), "polar sin referencia: sin cabecera ni segunda pareja");
            var fpr = StakeFrame.Create(br1, br2, StakeMethod.Polar);
            Check(!fpr.HasSecond && Math.Abs(fpr.HeaderAzimuth - 239.1969) < 0.0005 && Math.Abs(fpr.HeaderDistance - 78.397) < 0.0006, "polar con referencia: cabecera con su azimut y distancia, una sola pareja");
            // propiedades
            var onRef = fz.Read(br2.X, br2.Y);
            Check(Math.Abs(onRef.Az1) < 1e-9 || Math.Abs(onRef.Az1 - 400) < 1e-9, "cero recíproco: la referencia como punto da 0 gon desde la estación");
            var onSt = fz.Read(br1.X, br1.Y);
            Check(onSt.Dist1 == 0 && Math.Abs(onSt.Dist2 - 78.397) < 0.0006, "el punto en la estación: distancia 0 a la estación y la distancia entre bases a la referencia");
            Check(Math.Abs(fb.Read(br2.X, br2.Y).Dist2) == 0, "el punto en la referencia: distancia 0 a la referencia");
            // errores
            bool t1 = false, t2 = false, t3 = false, t4 = false;
            try { StakeFrame.Create(null, br2, StakeMethod.Polar); } catch (ArgumentException) { t1 = true; }
            try { StakeFrame.Create(br1, null, StakeMethod.Bisection); } catch (ArgumentException) { t2 = true; }
            try { StakeFrame.Create(br1, new StakeBase { Name = "IGUAL", X = br1.X, Y = br1.Y }, StakeMethod.ZeroReciprocal); } catch (InvalidOperationException) { t3 = true; }
            try { StakeFrame.Create(br1, null, StakeMethod.ZeroReciprocal); } catch (ArgumentException) { t4 = true; }
            Check(t1 && t2 && t3 && t4, "errores: sin estación, bisección o cero recíproco sin referencia, y estación igual a la referencia");
            var same = StakeFrame.Create(br1, new StakeBase { Name = "IGUAL", X = br1.X, Y = br1.Y }, StakeMethod.Polar);
            Check(double.IsNaN(same.HeaderAzimuth) && same.Warning != null, "polar con la referencia en la estación: aviso y cabecera vacía");
        }

        /// <summary>T3.1 (RF-5): PK de replanteo de un eje (inicial, intervalos, final y singulares sin fundir) y desplazamientos por lado.</summary>
        static void TestStakeAxisPks()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K027("rep_eje_a.txt")) && File.Exists(K027("firme.EJE")))
            {
                var axis = AxisEje.Read(K027("firme.EJE"));
                // en la prueba de el programa de referencia el cuadro quedó con PK inicial 0,0001 y final 507,061307 (valores escritos a mano), intervalo 10 y singulares
                var pks = StakeAxis.Pks(axis, 0.0001, 507.061307, 10, true);
                var lines = File.ReadAllLines(K027("rep_eje_a.txt")).Where(l => l.Trim().Length > 0).ToArray();
                Check(pks.Count == lines.Length && lines.Length == 67, "67 PK como el listado de el programa de referencia: " + pks.Count + " frente a " + lines.Length);
                int bad = 0; string first = "";
                for (int i = 0; i < Math.Min(pks.Count, lines.Length); i++)
                {
                    var f = lines[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    bool star = f.Length >= 8 && f[7] == "*";
                    if (pks[i].Pk.ToString("0.000", inv) != f[0] || pks[i].Singular != star) { bad++; if (first == "") first = "fila " + (i + 1) + ": " + pks[i].Pk.ToString("0.000", inv) + (pks[i].Singular ? "*" : "") + " frente a " + lines[i].Trim(); }
                }
                Check(bad == 0, "PK y marcas de singular idénticos a el programa de referencia (" + bad + " distintos) " + first);
                Check(pks.Count(p => p.Singular) == 15 && pks[0].Singular && !pks[1].Singular && Math.Abs(pks[0].Pk - pks[1].Pk) < 0.001, "el PK 0 sale dos veces: primero el singular");
            }
            // casos construidos: eje recto de 0 a 100 con un punto singular a mitad (dos elementos)
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 50, 100 }, new[] { 0.0, 0, 0 }, null, 0, false);
            var p = StakeAxis.Pks(ax, 0, 100, 25, true);
            Check(string.Join(" ", p.Select(q => q.Pk.ToString("0") + (q.Singular ? "*" : ""))) == "0* 0 25 50* 50 75 100", "0* 0 25 50* 50 75 100: " + string.Join(" ", p.Select(q => q.Pk.ToString("0") + (q.Singular ? "*" : ""))));
            p = StakeAxis.Pks(ax, 0, 100, 30, false);
            Check(string.Join(" ", p.Select(q => q.Pk.ToString("0"))) == "0 30 60 90 100", "sin singulares: el final se añade aunque no sea múltiplo: " + string.Join(" ", p.Select(q => q.Pk.ToString("0"))));
            p = StakeAxis.Pks(ax, 20, 70, 50, true);
            Check(string.Join(" ", p.Select(q => q.Pk.ToString("0") + (q.Singular ? "*" : ""))) == "20 50* 70", "rango parcial: solo los singulares de dentro: " + string.Join(" ", p.Select(q => q.Pk.ToString("0") + (q.Singular ? "*" : ""))));
            p = StakeAxis.Pks(ax, 0, 100, 50, false);
            Check(p.Count == 3 && p[2].Pk == 100, "el final que es múltiplo del intervalo no se repite");
            bool e1 = false, e2 = false, e3 = false, e4 = false, e5 = false;
            try { StakeAxis.Pks(ax, 0, 100, 0, true); } catch (ArgumentException) { e1 = true; }
            try { StakeAxis.Pks(ax, 0, 100, -5, true); } catch (ArgumentException) { e2 = true; }
            try { StakeAxis.Pks(ax, 60, 40, 10, true); } catch (ArgumentException) { e3 = true; }
            try { StakeAxis.Pks(ax, -10, 40, 10, true); } catch (ArgumentException) { e4 = true; }
            try { StakeAxis.Pks(ax, 0, 140, 10, true); } catch (ArgumentException) { e5 = true; }
            Check(e1 && e2 && e3 && e4 && e5, "errores: intervalo 0 o negativo, PK invertidos y PK fuera del eje");
            Check(StakeAxis.Pks(ax, 40, 40, 10, false).Count == 1, "PK inicial igual al final: un solo PK");
            // desplazamientos por lado (el valor se da en absoluto)
            Check(string.Join(" ", StakeAxis.Offsets(5, StakeSide.Both)) == "-5 5" && string.Join(" ", StakeAxis.Offsets(5, StakeSide.Left)) == "-5" && string.Join(" ", StakeAxis.Offsets(5, StakeSide.Right)) == "5" && string.Join(" ", StakeAxis.Offsets(-5, StakeSide.Right)) == "5", "izquierda −d, derecha +d y ambos −d, +d");
            Check(StakeAxis.Offsets(0, StakeSide.Both).Count == 2, "desplazamiento 0 con ambos: dos filas");
        }

        /// <summary>T3.2 (RF-6, RF-8): puntos a PK y desplazamiento (oráculo `pkd_listado.txt`) y lectura del `.PKD`.</summary>
        static void TestStakePointsAt()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K027("pkd_listado.txt")) && File.Exists(K027("pkd1.PKD")) && File.Exists(K027("firme.EJE")))
            {
                var axis = AxisEje.Read(K027("firme.EJE"));
                var warn = new List<string>();
                var pairs = PkdFile.Read(K027("pkd1.PKD"), warn);
                Check(pairs.Count == 6 && warn.Count == 0 && pairs[1].Pk == 110.5 && pairs[2].Offset == 10 && pairs[5].Offset == -2.5, "pkd1.PKD: 6 parejas sin avisos");
                var w2 = new List<string>();
                var pts = StakeAxis.PointsAt(axis, pairs, w2);
                var lines = File.ReadAllLines(K027("pkd_listado.txt")).Where(l => l.Trim().Length > 0).ToArray();
                Check(pts.Count == 5 && lines.Length == 5 && w2.Count == 1 && w2[0].Contains("600"), "5 puntos (el PK 600 queda fuera del eje, con aviso): " + pts.Count);
                double mx = 0, ma = 0, mr = 0; int badCode = 0, badOrder = 0;
                for (int i = 0; i < Math.Min(pts.Count, lines.Length); i++)
                {
                    var f = lines[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    double pk = double.Parse(f[0], inv), off = double.Parse(f[1], inv), x = double.Parse(f[2], inv), y = double.Parse(f[3], inv), az = double.Parse(f[5], inv), rad = double.Parse(f[6], inv);
                    if (Math.Abs(pts[i].Pk - pk) > 0.0006 || Math.Abs(pts[i].Offset - off) > 1e-9) badOrder++;
                    mx = Math.Max(mx, Math.Max(Math.Abs(pts[i].X - x), Math.Abs(pts[i].Y - y)));
                    ma = Math.Max(ma, Math.Abs(pts[i].Azimuth - az)); // azimut de la perpendicular del punto al eje (az + 100 a la izquierda, az − 100 a la derecha)
                    mr = Math.Max(mr, Math.Abs(pts[i].Radius - rad));
                    if (pts[i].Code != f[7]) badCode++;
                }
                Check(badOrder == 0, "los 5 puntos salen ordenados por PK como en el programa de referencia");
                Check(mx < 0.0011 && ma < 0.0011 && mr < 0.0011, "X, Y, azimut y radio a 0,001: " + mx.ToString("0.0000", inv) + ", " + ma.ToString("0.0000", inv) + ", " + mr.ToString("0.0000", inv));
                Check(badCode == 0, "códigos PK0,0, PK100,-5, PK110,3, PK250,10 y PK507,-2 idénticos");
            }
            // eje recto de 0 a 100 hacia el este (azimut 100 gon): la derecha del sentido es el sur
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, 0, false);
            var q = StakeAxis.PointsAt(ax, new[] { new StakePkOffset { Pk = 40, Offset = 3 }, new StakePkOffset { Pk = 10, Offset = -2 } }, null);
            Check(q.Count == 2 && q[0].Pk == 10 && Math.Abs(q[0].X - 10) < 1e-9 && Math.Abs(q[0].Y - 2) < 1e-9 && Math.Abs(q[1].X - 40) < 1e-9 && Math.Abs(q[1].Y + 3) < 1e-9 && Math.Abs(q[1].AxisAzimuth - 100) < 1e-9 && Math.Abs(q[1].Azimuth) < 1e-9 && Math.Abs(q[0].Azimuth - 200) < 1e-9 && q[1].Radius == 0, "recta al este: derecha (+) al sur e izquierda (−) al norte, y orden por PK");
            var w = new List<string>();
            q = StakeAxis.PointsAt(ax, new[] { new StakePkOffset { Pk = -1, Offset = 0 }, new StakePkOffset { Pk = 100.0004, Offset = 0 }, new StakePkOffset { Pk = 100.01, Offset = 0 }, new StakePkOffset { Pk = double.NaN, Offset = 0 } }, w);
            Check(q.Count == 1 && w.Count == 3, "PK fuera del eje (más de 0,5 mm) o no válido: omitidos con un aviso cada uno");
            Check(StakeAxis.PointsAt(ax, new StakePkOffset[0], null).Count == 0, "sin parejas: ninguna fila");
            // filas del replanteo del eje: cada PK con cada desplazamiento
            var rows = StakeAxis.PointsAtOffsets(ax, StakeAxis.Pks(ax, 0, 100, 50, false), StakeAxis.Offsets(5, StakeSide.Both));
            Check(rows.Count == 6 && rows[0].Offset == -5 && rows[1].Offset == 5 && rows[0].Pk == 0 && rows[2].Pk == 50 && Math.Abs(rows[3].Y + 5) < 1e-9 && !rows[0].Singular, "PK × desplazamientos: 3 PK × 2 lados");
            var sing = StakeAxis.PointsAtOffsets(ax, StakeAxis.Pks(ax, 0, 100, 50, true), StakeAxis.Offsets(0, StakeSide.Right));
            Check(sing.Count == 4 && sing[0].Singular && sing[0].Pk == 0 && !sing[1].Singular && sing[1].Pk == 0, "las filas arrastran la marca de singular");
            // .PKD
            var pw = new List<string>();
            var pd = PkdFile.Parse("# comentario\r\n100 -5\r\n  110,5\t3 \r\n\r\nabc 2\r\n7\r\n250.25 10 extra\r\n; otra\r\n", pw);
            Check(pd.Count == 3 && pd[0].Pk == 100 && pd[0].Offset == -5 && pd[1].Pk == 110.5 && pd[1].Offset == 3 && pd[2].Pk == 250.25 && pd[2].Offset == 10, "PKD: espacios, tabuladores, comas decimales, comentarios y campos de más");
            Check(pw.Count == 2 && pw.Any(m => m.Contains("abc")) && pw.Any(m => m.Contains("7")), "PKD: dos líneas ilegibles con aviso: " + string.Join(" | ", pw));
            Check(PkdFile.Parse("", null).Count == 0 && PkdFile.Format(pd).StartsWith("100.000 -5.000\r\n110.500 3.000\r\n"), "PKD vacío y formato de escritura");
        }

        /// <summary>T3.3 (RF-7): PK y desplazamiento de puntos respecto a un eje (oráculo de «Replanteo de Puntos con Respecto a Eje») e ida y vuelta.</summary>
        static void TestStakeProjectPoints()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K027("bases1.BSE")) && File.Exists(K027("firme.EJE")))
            {
                var axis = AxisEje.Read(K027("firme.EJE"));
                var bases = BaseFile.Read(K027("bases1.BSE"), null);
                var pts = bases.Select(b => new PointRecord { Name = b.Name, X = b.X, Y = b.Y, Z = b.Z, Code = b.Code }).ToList();
                var w = new List<string>();
                var res = StakeAxis.ProjectPoints(axis, pts, w);
                // el programa de referencia: PK 8,000, 59,999, 100,000 y 495,200 con desplazamiento −5,000 (BR2, BR3, BR1 y BR4), ordenados por PK
                var exp = new[] { new object[] { "BR2", 8.000, 250.5 }, new object[] { "BR3", 59.999, 0.0 }, new object[] { "BR1", 100.000, 50.0 }, new object[] { "BR4", 495.200, 70.0 } };
                Check(res.Count == 4 && w.Count == 0, "4 puntos proyectados sin avisos");
                double mp = 0, mo = 0;
                for (int i = 0; i < Math.Min(4, res.Count); i++)
                {
                    Check(res[i].Name == (string)exp[i][0] && res[i].Z == (double)exp[i][2], "orden por PK y cota del punto: " + res[i].Name);
                    mp = Math.Max(mp, Math.Abs(res[i].Pk - (double)exp[i][1]));
                    mo = Math.Max(mo, Math.Abs(res[i].Offset + 5));
                }
                Check(mp < 0.0011 && mo < 0.0011, "PK a 0,001 y desplazamiento −5,000 a 0,001: " + mp.ToString("0.0000", inv) + ", " + mo.ToString("0.0000", inv));
                Check(res[0].Code == "PK8,-5" && res[2].Code == "PK100,-5", "el código del punto se conserva");
                // ida y vuelta: puntos a PK y desplazamiento → X, Y → PK y desplazamiento (el eje de Ejemplo10 tiene rectas, arcos de 22 m y clotoides)
                var rnd = new Random(1027);
                double maxPk = 0, maxOff = 0;
                var pairs = new List<StakePkOffset>();
                for (int i = 0; i < 300; i++) pairs.Add(new StakePkOffset { Pk = 0.5 + rnd.NextDouble() * (axis.EndPk - 1), Offset = (rnd.NextDouble() - 0.5) * 20 });
                var fwd = StakeAxis.PointsAt(axis, pairs, null);
                var back = StakeAxis.ProjectPoints(axis, fwd.Select(p => new PointRecord { Name = "P", X = p.X, Y = p.Y, Z = 0 }), null);
                Check(back.Count == fwd.Count, "300 puntos de ida y vuelta");
                for (int i = 0; i < Math.Min(back.Count, fwd.Count); i++)
                {
                    maxPk = Math.Max(maxPk, Math.Abs(back[i].Pk - fwd[i].Pk));
                    maxOff = Math.Max(maxOff, Math.Abs(back[i].Offset - fwd[i].Offset));
                }
                Check(maxPk < 0.001 && maxOff < 0.001, "ida y vuelta PK y desplazamiento ↔ X, Y a 1 mm: " + maxPk.ToString("0.000000", inv) + ", " + maxOff.ToString("0.000000", inv));
            }
            // casos construidos: eje recto de 0 a 100 hacia el este
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, 0, false);
            var w2 = new List<string>();
            var r = StakeAxis.ProjectPoints(ax, new[] { new PointRecord { Name = "B", X = 60, Y = -4, Z = 7 }, new PointRecord { Name = "A", X = 20, Y = 3 }, new PointRecord { Name = "FUERA", X = 120, Y = 0 }, new PointRecord { Name = "ANTES", X = -3, Y = 1 }, new PointRecord { Name = "NAN", X = double.NaN, Y = 0 }, new PointRecord { Name = "FIN", X = 100.0004, Y = 2 } }, w2);
            Check(r.Count == 3 && r[0].Name == "A" && Math.Abs(r[0].Pk - 20) < 1e-9 && Math.Abs(r[0].Offset + 3) < 1e-9 && double.IsNaN(r[0].Z), "A: PK 20 y desplazamiento −3 (al norte del eje hacia el este = izquierda), sin cota");
            Check(r[1].Name == "B" && Math.Abs(r[1].Offset - 4) < 1e-9 && r[1].Z == 7 && r[2].Name == "FIN", "B: PK 60 y +4 (al sur = derecha), con cota; el punto en el extremo (0,4 mm) se acepta");
            Check(w2.Count == 3 && w2.Any(m => m.Contains("FUERA")) && w2.Any(m => m.Contains("ANTES")) && w2.Any(m => m.Contains("NAN")), "los puntos más allá de los extremos o no válidos se omiten con un aviso");
            Check(StakeAxis.ProjectPoints(ax, new PointRecord[0], null).Count == 0, "sin puntos: ninguna fila");
        }

        static string[] Tok027(string line) { return line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); }

        /// <summary>T4.1 (RF-9): textos, `.PUN`, CSV y tabla de los listados de replanteo (textos iguales línea a línea que los de el programa de referencia).</summary>
        static void TestStakeListing()
        {
            var inv = CultureInfo.InvariantCulture;
            Func<string, double> D = s => double.Parse(s, inv);
            if (Pruebas25Dir != null && File.Exists(K027("rep_eje_pol.txt")) && File.Exists(K027("bases1.BSE")))
            {
                var bases = BaseFile.Read(K027("bases1.BSE"), null);
                Func<string, StakeBase> B = n => bases.First(b => b.Name == n);
                // A) polar con bases: las lecturas se toman del fichero y se comprueba el formato (idéntico línea a línea)
                var lines = File.ReadAllLines(K027("rep_eje_pol.txt")).Where(l => l.Trim().Length > 0).ToArray();
                var frame = StakeFrame.Create(B("BR1"), B("BR2"), StakeMethod.Polar);
                var t = new StakeTable { Kind = StakeTableKind.AxisPoints, Frame = frame };
                foreach (string l in lines)
                {
                    var f = Tok027(l);
                    t.Rows.Add(new StakeRow { Pk = D(f[0]), Offset = D(f[1]), X = D(f[2]), Y = D(f[3]), Z = D(f[4]), Reading = new StakeReading { Az1 = D(f[5]), Dist1 = D(f[6]) } });
                }
                var got = StakeListing.Text(t).Split(new[] { "\r\n" }, StringSplitOptions.None);
                int diff = 0; string first = "";
                for (int i = 0; i < lines.Length; i++) if (got[i] != lines[i]) { diff++; if (first == "") first = "[" + got[i] + "] frente a [" + lines[i] + "]"; }
                Check(diff == 0 && got.Length == lines.Length + 1 && got[lines.Length] == "", "texto polar idéntico a rep_eje_pol.txt (" + diff + " líneas distintas) " + first);
                // B) sin bases: coordenadas y marca de singular; el programa de referencia añade dos columnas al origen que no se replican (D-4)
                var la = File.ReadAllLines(K027("rep_eje_a.txt")).Where(l => l.Trim().Length > 0).ToArray();
                var pts = new List<StakePoint>();
                foreach (string l in la)
                {
                    var f = Tok027(l);
                    pts.Add(new StakePoint { Pk = D(f[0]), Offset = D(f[1]), X = D(f[2]), Y = D(f[3]), Z = D(f[4]), Singular = f.Length > 7 && f[7] == "*" });
                }
                var tn = StakeTable.FromPoints(StakeTableKind.AxisPoints, null, pts);
                var gn = StakeListing.Text(tn).Split(new[] { "\r\n" }, StringSplitOptions.None);
                diff = 0; first = "";
                for (int i = 0; i < la.Length; i++)
                {
                    string exp = la[i].Substring(0, 52) + " " + (la[i].TrimEnd().EndsWith("*") ? "*" : "");
                    if (gn[i] != exp) { diff++; if (first == "") first = "[" + gn[i] + "] frente a [" + exp + "]"; }
                }
                Check(diff == 0 && la.Length == 67, "texto sin bases: las seis primeras columnas y la marca * de el programa de referencia, sin las del origen (" + diff + " distintas) " + first);
                // C) listado completo de PK y desplazamiento
                var lp = File.ReadAllLines(K027("pkd_listado.txt")).Where(l => l.Trim().Length > 0).ToArray();
                var pp = new List<StakePoint>();
                foreach (string l in lp)
                {
                    var f = Tok027(l);
                    pp.Add(new StakePoint { Pk = D(f[0]), Offset = D(f[1]), X = D(f[2]), Y = D(f[3]), Z = D(f[4]), Azimuth = D(f[5]), Radius = D(f[6]), Code = f[7] });
                }
                var gp = StakeListing.Text(StakeTable.FromPoints(StakeTableKind.PkOffset, null, pp)).Split(new[] { "\r\n" }, StringSplitOptions.None);
                diff = 0; first = "";
                for (int i = 0; i < lp.Length; i++) if (gp[i] != lp[i]) { diff++; if (first == "") first = "[" + gp[i] + "] frente a [" + lp[i] + "]"; }
                Check(diff == 0, "listado completo idéntico a pkd_listado.txt (" + diff + " distintas) " + first);
                // D) puntos con estación BR3: el código es «nombre,código»; las lecturas se calculan con las bases (tolerancia por el redondeo de los puntos)
                var lq = File.ReadAllLines(K027("reppun_pol.txt")).Where(l => l.Trim().Length > 0).ToArray();
                var qq = new List<StakePoint>();
                foreach (string l in lq)
                {
                    var f = Tok027(l);
                    int c = f[7].IndexOf(',');
                    qq.Add(new StakePoint { Name = f[7].Substring(0, c), Code = f[7].Substring(c + 1), X = D(f[2]), Y = D(f[3]), Z = D(f[4]) });
                }
                var fr3 = StakeFrame.Create(B("BR3"), null, StakeMethod.Polar);
                var tq = StakeTable.FromPoints(StakeTableKind.Points, fr3, qq);
                var gq = StakeListing.Text(tq).Split(new[] { "\r\n" }, StringSplitOptions.None);
                diff = 0; first = "";
                for (int i = 0; i < lq.Length; i++)
                {
                    var a = Tok027(gq[i]); var e = Tok027(lq[i]);
                    bool ok = a.Length == e.Length && a[7] == e[7];
                    for (int k = 0; ok && k < 7; k++) ok = Math.Abs(D(a[k]) - D(e[k])) < 0.00051;
                    if (!ok) { diff++; if (first == "") first = "[" + gq[i] + "] frente a [" + lq[i] + "]"; }
                }
                Check(diff == 0 && lq.Length == 4, "texto de puntos con estación BR3 a 0,0005 y códigos «nombre,código» (" + diff + " distintas) " + first);
                string pun = StakeListing.Pun(tq);
                string punExp = string.Join("\r\n", File.ReadAllLines(K027("reppun_pol.PUN"))) + "\r\n";
                Check(pun == punExp, "fichero de puntos .PUN idéntico a reppun_pol.PUN: [" + pun.Replace("\r\n", "|") + "]");
                // E) cabecera de bases en la tabla
                var tb = StakeListing.Table(t);
                Check(tb.Title.Contains("BR1") && tb.Title.Contains("239.1969") && tb.Title.Contains("78.397"), "la tabla lleva en el título la estación y su azimut y distancia a la referencia: " + tb.Title);
            }
            // formatos propios (D-4): bisección con dos parejas, cero recíproco, grados y CSV
            var s = new StakeBase { Name = "E1", X = 0, Y = 0 }; var r = new StakeBase { Name = "R1", X = 0, Y = 100 };
            var pts2 = new List<StakePoint> { new StakePoint { Pk = 10, Offset = -2, X = 50, Y = 0, Z = 3.5, Code = "PK10,-2", Singular = true }, new StakePoint { Pk = 20, Offset = 2, X = -30, Y = -40, Code = "" } };
            var tbis = StakeTable.FromPoints(StakeTableKind.AxisPoints, StakeFrame.Create(s, r, StakeMethod.Bisection), pts2);
            var l2 = StakeListing.Text(tbis).Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(l2.Length == 3 && l2[0] == "    10.000   -2.000      50.000       0.000    3.500 100.0000   50.000 170.4833  111.803 *" && l2[1] == "    20.000    2.000     -30.000     -40.000    0.000 240.9666   50.000 213.4386  143.178 ", "bisección: una línea por punto con las dos parejas de azimut y distancia: [" + l2[0] + "] [" + l2[1] + "]");
            var tcero = StakeTable.FromPoints(StakeTableKind.AxisPoints, StakeFrame.Create(s, r, StakeMethod.ZeroReciprocal), pts2);
            var h = StakeListing.Headers(tcero);
            Check(string.Join("|", h) == "P.K.|RET|Coord. X|Coord. Y|Coord. Z|C.H 1 (g)|Dist. 1|C.H 2 (g)|Dist. 2|Código", "encabezados del cero recíproco: " + string.Join("|", h));
            var tdeg = StakeTable.FromPoints(StakeTableKind.AxisPoints, StakeFrame.Create(s, null, StakeMethod.Polar), pts2); tdeg.Unit = AngleUnit.Degrees;
            var gdeg = StakeListing.Text(tdeg).Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(gdeg[0].Contains("  90.0000") && StakeListing.Headers(tdeg).Contains("Azimut (°)"), "azimut en grados decimales (50 m al este = 90°): [" + gdeg[0] + "]");
            string csv = StakeListing.Csv(tbis);
            var cl = csv.Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(cl[0].StartsWith("Estación E1") && cl[1].StartsWith("Referencia R1") && cl[2] == "P.K.;RET;Coord. X;Coord. Y;Coord. Z;Az 1 (g);Dist. 1;Az 2 (g);Dist. 2;Código" && cl[3] == "10.000;-2.000;50.000;0.000;3.500;100.0000;50.000;170.4833;111.803;*", "CSV con las bases, la cabecera y una fila por punto: " + string.Join(" | ", cl.Take(4)));
            var tpt = StakeTable.FromPoints(StakeTableKind.Points, null, new[] { new StakePoint { Name = "P1", X = 1, Y = 2, Z = 3 } });
            Check(StakeListing.Headers(tpt).Count == 4 && StakeListing.Headers(tpt)[0] == "Coord. X" && tpt.Rows[0].Code == "P1", "puntos sin eje: sin columnas de PK y RET; sin código solo el nombre");
            Check(StakeListing.Text(new StakeTable { Kind = StakeTableKind.AxisPoints }) == "" && StakeListing.Pun(new StakeTable()) == "", "tabla vacía: texto vacío");
        }

        /// <summary>T4.2 (RF-5 a RF-9, RF-10): orquestación de los replanteos y de las bases frente a los oráculos de el programa de referencia.</summary>
        static void TestStakeOut()
        {
            var inv = CultureInfo.InvariantCulture;
            Func<string, double> D = s => double.Parse(s, inv);
            Func<double, double, double, StakeBaseRequest> Q = (pk, off, z) => new StakeBaseRequest { Pk = pk, Offset = off, Z = z };
            if (Pruebas25Dir != null && File.Exists(K027("firme.EJE")) && File.Exists(K027("rep_eje_pol.txt")) && File.Exists(K027("bases1.BSE")))
            {
                var axis = AxisEje.Read(K027("firme.EJE"));
                // bases a partir del eje (las del oráculo): BR1…BR4 con desplazamiento −5 y las cotas dadas
                var w = new List<string>();
                var bs = StakeOut.BasesFromAxis(axis, 1, new[] { Q(100, -5, 50), Q(8, -5, 250.5), Q(60, -5, 0), Q(495.2, -5, 70) }, w);
                var exp = BaseFile.Read(K027("bases1.BSE"), null);
                Check(bs.Count == 4 && w.Count == 0, "4 bases desde el eje sin avisos");
                double mxy = 0; int badMeta = 0;
                for (int i = 0; i < Math.Min(4, bs.Count); i++)
                {
                    mxy = Math.Max(mxy, Math.Max(Math.Abs(bs[i].X - exp[i].X), Math.Abs(bs[i].Y - exp[i].Y)));
                    if (bs[i].Name != exp[i].Name || bs[i].Code != exp[i].Code || bs[i].Z != exp[i].Z || bs[i].Scale != 1) badMeta++;
                }
                Check(mxy < 0.0006 && badMeta == 0, "BR1…BR4 como las de el programa de referencia: X, Y a 0,0006 (" + mxy.ToString("0.00000", inv) + "), nombre, código y cota");
                Check(BaseFile.Format(bs) == File.ReadAllText(K027("bases1.BSE")), "el .BSE de las bases creadas desde el eje es idéntico al de el programa de referencia");
                // replanteo de puntos del eje con estación BR1 y referencia BR2, polar: filas de rep_eje_pol.txt
                var frame = StakeFrame.Create(bs[0], bs[1], StakeMethod.Polar);
                var t = StakeOut.AxisPoints(axis, new StakeAxisOptions { PkStart = 100, PkEnd = 120, Interval = 10, Offset = 5, Side = StakeSide.Both }, frame);
                var lines = File.ReadAllLines(K027("rep_eje_pol.txt")).Where(l => l.Trim().Length > 0).ToArray();
                Check(t.Rows.Count == 6 && lines.Length == 6 && t.Kind == StakeTableKind.AxisPoints, "6 filas: 3 PK × izquierda y derecha");
                double mx = 0, ma = 0, md = 0, mp = 0;
                for (int i = 0; i < Math.Min(6, t.Rows.Count); i++)
                {
                    var f = Tok027(lines[i]);
                    mp = Math.Max(mp, Math.Max(Math.Abs(t.Rows[i].Pk - D(f[0])), Math.Abs(t.Rows[i].Offset - D(f[1]))));
                    mx = Math.Max(mx, Math.Max(Math.Abs(t.Rows[i].X - D(f[2])), Math.Abs(t.Rows[i].Y - D(f[3]))));
                    if (i == 0) continue; // la primera fila cae sobre la propia estación (0,001 m): el azimut no tiene sentido
                    ma = Math.Max(ma, Math.Abs(t.Rows[i].Reading.Az1 - D(f[5])));
                    md = Math.Max(md, Math.Abs(t.Rows[i].Reading.Dist1 - D(f[6])));
                }
                Check(mp < 0.0006 && mx < 0.0006 && ma < 0.004 && md < 0.001, "filas de rep_eje_pol.txt: PK, desplazamiento, X, Y a 0,0006 (" + mx.ToString("0.00000", inv) + "), azimut a 0,004 gon (0,6 mm a 10 m: " + ma.ToString("0.00000", inv) + ") y distancia a 0,001 (" + md.ToString("0.00000", inv) + ")");
                // por defecto: todo el eje cada 10 m, a la derecha y sin singulares: 0, 10 … 500 y 507,067 → 52 PK
                var td = StakeOut.AxisPoints(axis, null, null);
                Check(td.Rows.Count == 52 && td.Rows.All(r => r.Offset == 0 && r.Reading == null) && Math.Abs(td.Rows[51].Pk - axis.EndPk) < 1e-9, "valores por defecto: 52 filas, desplazamiento 0, sin bases: " + td.Rows.Count);
                // singulares: los de el programa de referencia (15 inicios de elemento) más los PK de intervalo
                var ts = StakeOut.AxisPoints(axis, new StakeAxisOptions { Singular = true }, null);
                Check(ts.Rows.Count == 52 + 15 && ts.Rows.Count(r => r.Singular) == 15 && ts.Rows.Where(r => r.Singular).All(r => r.Code == "*"), "con singulares: 15 filas más marcadas con *");
                // rendimiento: 100 000 PK con bases
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var big = StakeOut.AxisPoints(axis, new StakeAxisOptions { Interval = 0.005, Offset = 3, Side = StakeSide.Both }, frame);
                string txt = StakeListing.Text(big);
                sw.Stop();
                Check(big.Rows.Count > 200000 && sw.ElapsedMilliseconds < 3000, "200 000 filas con bases y su texto en " + sw.ElapsedMilliseconds + " ms (≤ 3000)");
                // PK y desplazamiento (pkd1.PKD): el PK 600 queda fuera con aviso
                var pw = new List<string>();
                var pd = StakeOut.PkOffsets(axis, PkdFile.Read(K027("pkd1.PKD"), pw));
                Check(pd.Rows.Count == 5 && pd.Warnings.Count == 1 && pd.Rows[0].Code == "PK0,0" && pd.Kind == StakeTableKind.PkOffset && !pd.HasFrame, "pkd1.PKD: 5 filas, aviso del PK 600, sin bases");
                // puntos y puntos con respecto a eje: las cuatro bases como puntos, estación BR3
                var pts = bs.Select(b => new PointRecord { Name = b.Name, X = b.X, Y = b.Y, Z = b.Z, Code = b.Code }).ToList();
                var fr3 = StakeFrame.Create(bs[2], null, StakeMethod.Polar);
                var tp = StakeOut.Points(pts, fr3);
                var lq = File.ReadAllLines(K027("reppun_pol.txt")).Where(l => l.Trim().Length > 0).ToArray();
                double mq = 0;
                for (int i = 0; i < 4; i++) { var f = Tok027(lq[i]); mq = Math.Max(mq, Math.Max(Math.Abs(tp.Rows[i].Reading.Az1 - D(f[5])), Math.Abs(tp.Rows[i].Reading.Dist1 - D(f[6])))); }
                Check(tp.Rows.Count == 4 && mq < 0.004 && tp.Rows[0].Code == "BR1,PK100,-5", "Replanteo de Puntos con estación BR3: azimut y distancia a 0,004 (" + mq.ToString("0.00000", inv) + ")");
                var tr = StakeOut.PointsOnAxis(axis, pts, fr3);
                var exp2 = new[] { new object[] { "BR2", 8.000, 241.1113, 36.059 }, new object[] { "BR3", 59.999, 0.0, 0.0 }, new object[] { "BR1", 100.000, 37.5676, 42.368 }, new object[] { "BR4", 495.200, 86.0291, 299.205 } };
                double m2 = 0; int badName = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (tr.Rows[i].Code != (string)exp2[i][0]) badName++;
                    m2 = Math.Max(m2, Math.Max(Math.Abs(tr.Rows[i].Offset + 5), Math.Abs(tr.Rows[i].Pk - (double)exp2[i][1])));
                    m2 = Math.Max(m2, i == 1 ? 0 : Math.Max(Math.Abs(tr.Rows[i].Reading.Az1 - (double)exp2[i][2]), Math.Abs(tr.Rows[i].Reading.Dist1 - (double)exp2[i][3])));
                }
                // el programa de referencia da el PK 59,999 (redondeo de las coordenadas); desde el eje con precisión completa sale 60,000: tolerancia de 1 mm
                Check(tr.Rows.Count == 4 && badName == 0 && m2 < 0.0011, "Replanteo de Puntos con Respecto a Eje: PK y desplazamiento a 1 mm, orden por PK y azimut y distancia (" + m2.ToString("0.00000", inv) + ")");
            }
            // casos construidos
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, 0, false);
            var w3 = new List<string>();
            var cb = StakeOut.BasesFromAxis(ax, 5, new[] { Q(10, 2, 1), Q(500, 0, 1), Q(20, -2, 3) }, w3);
            Check(cb.Count == 2 && cb[0].Name == "BR5" && cb[1].Name == "BR6" && cb[1].Code == "PK20,-2" && w3.Count == 1 && w3[0].Contains("no pertenece al eje"), "bases desde el eje: el PK fuera del eje se omite con aviso y la numeración no se salta");
            bool threw = false;
            try { StakeOut.AxisPoints(ax, new StakeAxisOptions { Interval = 0 }, null); } catch (ArgumentException) { threw = true; }
            bool threw2 = false;
            try { StakeOut.PkOffsets(ax, new[] { new StakePkOffset { Pk = 500, Offset = 0 } }); } catch (InvalidOperationException e) { threw2 = e.Message.StartsWith("No existen elementos a replantear"); }
            bool threw3 = false;
            try { StakeOut.Points(new PointRecord[0], null); } catch (InvalidOperationException) { threw3 = true; }
            Check(threw && threw2 && threw3, "errores: intervalo 0, nada que replantear en PK y en puntos");
            // bases desde puntos
            var existing = new List<StakeBase> { new StakeBase { Name = "P1607", X = 1, Y = 1 } };
            var fp = StakeOut.BasesFromPoints(new[] { new PointRecord { Name = "1607", X = 5, Y = 5, Z = 3 }, new PointRecord { Name = "12", X = 1, Y = 1, Z = 0, Code = "ARBOL" }, new PointRecord { Name = "13", X = 7, Y = 8, Z = double.NaN, Code = "CODIGO LARGO DE MAS" }, new PointRecord { Name = "A-4", X = 9, Y = 9 }, new PointRecord { Name = "12345678", X = 20, Y = 20 }, new PointRecord { Name = "14", X = 7, Y = 8 } }, existing);
            Check(fp.Added.Count == 1 && fp.Added[0].Name == "P13" && fp.Added[0].Code == "CODIGO LARGO D" && fp.Added[0].Z == 0 && fp.Skipped.Count == 5, "bases desde puntos: nombre P<n>, código recortado a 14, omitidas las repetidas por nombre o posición y las de nombre inválido: " + string.Join(" | ", fp.Skipped));
            // puntos desde bases
            int skipped;
            var pb = StakeOut.PointsFromBases(new[] { new StakeBase { Name = "B1", X = 1, Y = 2, Z = 3, Code = "C" }, new StakeBase { Name = "B2", X = 1.0003, Y = 2, Z = 4 }, new StakeBase { Name = "B3", X = 9, Y = 9, Z = 5 } }, new[] { new PointRecord { Name = "X", X = 9, Y = 9.0002 } }, out skipped);
            Check(pb.Count == 1 && pb[0].Name == "B1" && pb[0].Code == "C" && pb[0].Z == 3 && skipped == 2, "puntos desde bases: se descartan las bases donde ya hay un punto (también entre sí)");
            // orden natural de las bases
            var ord = StakeOut.OrderByName(new[] { new StakeBase { Name = "BR10" }, new StakeBase { Name = "br2" }, new StakeBase { Name = "A1" }, new StakeBase { Name = "BR1" }, new StakeBase { Name = "BR02" }, new StakeBase { Name = "P1607" } });
            Check(string.Join(" ", ord.Select(b => b.Name)) == "A1 BR1 br2 BR02 BR10 P1607" || string.Join(" ", ord.Select(b => b.Name)) == "A1 BR1 BR02 br2 BR10 P1607", "orden natural: " + string.Join(" ", ord.Select(b => b.Name)));
            // importar
            var mg = StakeOut.Merge(new[] { new StakeBase { Name = "A", X = 1, Y = 1 } }, new[] { new StakeBase { Name = "A", X = 5, Y = 5 }, new StakeBase { Name = "B", X = 1, Y = 1 }, new StakeBase { Name = "C", X = 3, Y = 3 }, new StakeBase { Name = "c", X = 4, Y = 4 } });
            Check(mg.Added.Count == 1 && mg.Added[0].Name == "C" && mg.Skipped.Count == 3, "importar: se añaden las que no repiten nombre (sin mayúsculas) ni posición");
        }

        /// <summary>T1.2 (RF-2): fichero de bases `.BSE` de el programa de referencia (`nombre X Y Z anamorfosis código`).</summary>
        static void TestBaseFile()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K027("bases1.BSE")))
            {
                byte[] orig = File.ReadAllBytes(K027("bases1.BSE"));
                var warn = new List<string>();
                var bases = BaseFile.Read(K027("bases1.BSE"), warn);
                Check(bases.Count == 4 && warn.Count == 0, "bases1.BSE: 4 bases sin avisos (" + bases.Count + ", " + warn.Count + ")");
                Check(bases[0].Name == "BR1" && Math.Abs(bases[0].X - 335139.421) < 1e-9 && Math.Abs(bases[0].Y - 4084662.823) < 1e-9 && bases[0].Z == 50 && bases[0].Scale == 1 && bases[0].Code == "PK100,-5", "primera base BR1 (X, Y, Z, anamorfosis y código)");
                Check(bases[1].Z == 250.5 && bases[2].Z == 0 && bases[3].Code == "PK495,-5", "cotas y códigos de BR2, BR3 y BR4");
                string tmp = Path.Combine(Path.GetTempPath(), "bases027_" + Guid.NewGuid().ToString("N") + ".BSE");
                try
                {
                    BaseFile.Write(tmp, bases);
                    byte[] again = File.ReadAllBytes(tmp);
                    Check(again.SequenceEqual(orig), "el .BSE reescrito es idéntico byte a byte (" + again.Length + " frente a " + orig.Length + ")");
                }
                finally { try { File.Delete(tmp); } catch { } }
            }
            // formato
            string txt = BaseFile.Format(new[] { new StakeBase { Name = "A1", X = 1.23456, Y = -2.5, Z = 0.0005, Scale = 2, Code = "ESQ N" }, new StakeBase { Name = "B2", X = 100, Y = 200, Z = 3 } });
            Check(txt == "A1 1.235 -2.500 0.001 2.00000000 ESQ N\r\nB2 100.000 200.000 3.000 1.00000000\r\n", "formato: tres decimales, ocho en la anamorfosis, CRLF y sin espacio final con el código vacío");
            // lectura tolerante
            var w = new List<string>();
            var rd = BaseFile.Parse("* cabecera\r\n\r\nB1\t10,5\t20,25\t3\t1\tPK1,0\r\nB2 30 40 5\r\n; otra\r\nMALA 1 2\r\nB3 x 2 3 1\r\nNOMBRELARGO 1 2 3 1 C\r\nB4 5 6 7 0 C\r\nB5 1 2 3 1 CODIGO MUY LARGO X\r\n   B6   7   8   9   1.5   un codigo  \r\n", w);
            Check(rd.Count == 3 && rd[0].Name == "B1" && rd[0].X == 10.5 && rd[0].Y == 20.25 && rd[0].Z == 3 && rd[0].Code == "PK1,0", "tabuladores, comas decimales y comentarios");
            Check(rd[1].Name == "B2" && rd[1].Scale == 1 && rd[1].Code == "", "cuatro campos: anamorfosis 1 y código vacío");
            Check(rd[2].Name == "B6" && rd[2].Scale == 1.5 && rd[2].Code == "un codigo", "espacios sobrantes y código con espacios");
            Check(w.Count == 5 && w.Any(m => m.Contains("MALA")) && w.Any(m => m.Contains("B3")) && w.Any(m => m.Contains("NOMBRELARGO")) && w.Any(m => m.Contains("B4")) && w.Any(m => m.Contains("B5")), "cinco líneas con aviso (pocos campos, número ilegible, nombre largo, anamorfosis 0 y código largo): " + string.Join(" | ", w));
            var empty = BaseFile.Parse("", new List<string>());
            Check(empty.Count == 0, "fichero vacío: ninguna base");
            bool threw = false;
            try { BaseFile.Write(Path.Combine(Path.GetTempPath(), "x027.BSE"), new[] { new StakeBase { Name = "NOMBRE MALO", X = 1, Y = 1 } }); } catch (ArgumentException) { threw = true; }
            Check(threw, "no se escribe una base inválida");
            Check(BaseFile.Format(new StakeBase[0]) == "", "sin bases, texto vacío");
        }
    }
}
