using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 044: diagrama de masas. Oráculos de el programa de referencia en _pruebas\masas_044 (§60, Ejemplo03).
    static partial class Program
    {
        static string K044(string file) { return Pruebas25(Path.Combine("masas_044", file)); }

        static List<MassStretch> Stretches03(MassOptions o)
        {
            var ini = TraFile.Read(K044("topograficoInicial.TRA")); var fin = TraFile.Read(K044("topograficoFinal.TRA"));
            return MassCalc.FromCross(CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions()), o);
        }

        /// <summary>Registros de 40 B (PK, volumen neto con signo, 3 columnas) de un .DMS de el programa de referencia: se localizan por la secuencia de PK 5, 10 y 15 a 40 B.</summary>
        static List<double[]> refDmsRows(string path)
        {
            var d = File.ReadAllBytes(path);
            Func<int, double> D = o => BitConverter.ToDouble(d, o);
            // la tabla de 56 B (PK, terraplén…) también tiene 5, 10 y 15 pero a 56 B: se exige el paso de 40 B y que la tabla llegue hasta un PK mayor de 100
            for (int o = 0; o + 120 < d.Length; o++)
            {
                if (Math.Abs(D(o) - 5.0) > 1e-9 || Math.Abs(D(o + 40) - 10.0) > 1e-9 || Math.Abs(D(o + 80) - 15.0) > 1e-9) continue;
                var rows = new List<double[]>();
                int p = o - 40;
                while (p + 40 <= d.Length)
                {
                    double pk = D(p);
                    if (rows.Count > 0 && pk <= rows[rows.Count - 1][0] + 1e-9 && !(rows.Count == 1 && pk > 0)) break;
                    if (pk < 0 || pk > 1e6 || double.IsNaN(pk)) break;
                    rows.Add(new[] { pk, D(p + 8) });
                    p += 40;
                }
                if (rows.Count > 30) return rows;
            }
            throw new Exception("No se encuentran los registros de perfil del .DMS");
        }

        /// <summary>T1.1 (RF-1): tramos con los factores de desmonte y de terraplén.</summary>
        static void TestMassStretches()
        {
            // 1,0/1,0: son los volúmenes de ITTRAVOLUMEN (diferencia de los acumulados)
            var plain = Stretches03(null);
            var ini = TraFile.Read(K044("topograficoInicial.TRA")); var fin = TraFile.Read(K044("topograficoFinal.TRA"));
            var cross = CrossVolumeCalc.Run(ini, fin, new CrossVolumeOptions());
            Check(plain.Count == 97 && plain[0].PkStart == 0 && Math.Abs(plain.Last().Pk - 421.096) < 1e-9, "97 tramos de PK 0 a 421,096 (" + plain.Count + ")");
            Check(Math.Abs(plain.Sum(s => s.Cut) - cross.TotalCut) < 1e-6 && Math.Abs(plain.Sum(s => s.Fill) - cross.TotalFill) < 1e-6, "la suma de los tramos es el total de ITTRAVOLUMEN (" + cross.TotalCut.ToString("0.0", CultureInfo.InvariantCulture) + " / " + cross.TotalFill.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            // 1,1/0,9: los de el programa de referencia, comparados con los registros del .DMS que generó (≤ 0,01 m³)
            var ref = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var rows = refDmsRows(K044("A0.DMS"));
            Check(rows.Count == 98 && Math.Abs(rows[rows.Count - 1][0] - 421.096) < 1e-9, "el .DMS de el programa de referencia tiene 98 registros de perfil (" + rows.Count + ")");
            double worst = 0;
            for (int k = 0; k < ref.Count; k++)
            {
                Check(Math.Abs(rows[k + 1][0] - ref[k].Pk) < 1e-3, "el PK del tramo " + k + " coincide con el del .DMS");
                worst = Math.Max(worst, Math.Abs(rows[k + 1][1] - ref[k].Net));
            }
            Console.WriteLine("       tramos frente al .DMS de el programa de referencia: 97 tramos, diferencia máxima {0:0.000000} m³", worst);
            Check(worst <= 0.01, "los volúmenes de los tramos (× 1,1 y × 0,9) coinciden con los del .DMS de el programa de referencia a ≤ 0,01 m³ (" + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            // el signo: terraplén negativo y desmonte positivo
            Check(ref.Where(s => s.Net > 0).All(s => s.Cut > 0) && ref.Any(s => s.Net < 0), "desmonte positivo y terraplén negativo");
        }

        /// <summary>T1.2 (RF-2): bloques de desmonte y de terraplén.</summary>
        static void TestMassBlocks()
        {
            var st = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var b = MassBlocks.Build(st);
            Check(b.Count == 3 && b[0].Name == "T1" && b[1].Name == "D1" && b[2].Name == "T2", "tres bloques T1, D1 y T2 (" + string.Join(",", b.Select(x => x.Name)) + ")");
            Check(Math.Abs(b[0].PkStart - 5) < 1e-9 && Math.Abs(b[0].PkEnd - 185) < 1e-9 && Math.Abs(b[1].PkEnd - 320) < 1e-9 && Math.Abs(b[2].PkStart - 320) < 1e-9 && Math.Abs(b[2].PkEnd - 421.096) < 1e-9, "límites de PK 5, 185, 320 y 421,096");
            Check(Math.Abs(b[0].Volume - 4950.8) < 0.1 && Math.Abs(b[1].Volume - 1174.7) < 0.1 && Math.Abs(b[2].Volume - 11640.5) < 0.1, "volúmenes 4 950,8, 1 174,7 y 11 640,5 (" + string.Join(" / ", b.Select(x => x.Volume.ToString("0.0", CultureInfo.InvariantCulture))) + ")");
            Check(b[0].Label == "T1-4951 m3" || b[0].Label == "T1-4950 m3", "texto del bloque (" + b[0].Label + ")");
            Check(b[1].Label == "D1-1175 m3" || b[1].Label == "D1-1174 m3", "texto de D1 (" + b[1].Label + ")");
            Check(Math.Abs(b[0].Height - (-27.504)) < 0.01 && Math.Abs(b[1].Height - 8.701) < 0.01 && Math.Abs(b[2].Height - (-115.143)) < 0.01, "alto = volumen ÷ ancho: −27,504, 8,701 y −115,143");
            // propiedades: la suma de los bloques con su signo es el neto de la obra
            double net = st.Sum(s => s.Net), sum = b.Sum(x => x.IsCut ? x.Volume : -x.Volume);
            Check(Math.Abs(net - sum) < 1e-6, "la suma de los bloques con signo es el neto de la obra");
            // casos límite: un solo signo, todo cero, perfiles de volumen cero al principio y al final
            var onlyFill = new List<MassStretch> { new MassStretch { PkStart = 0, Pk = 10, Fill = 5 }, new MassStretch { PkStart = 10, Pk = 20, Fill = 7 } };
            var one = MassBlocks.Build(onlyFill);
            Check(one.Count == 1 && one[0].Name == "T1" && Math.Abs(one[0].PkStart - 10) < 1e-9 && Math.Abs(one[0].PkEnd - 20) < 1e-9 && Math.Abs(one[0].Volume - 12) < 1e-9, "todo terraplén: un solo bloque");
            Check(MassBlocks.Build(new List<MassStretch>()).Count == 0 && MassBlocks.Build(new List<MassStretch> { new MassStretch { PkStart = 0, Pk = 5 } }).Count == 0, "sin volumen: ningún bloque");
        }

        static List<double[]> DumpPolyline(string file, string layer, int which)
        {
            int k = 0;
            foreach (string line in File.ReadAllLines(K044(file)))
            {
                if (!line.Contains("\"LWPOLYLINE\"") || !line.Contains("(8 . \"" + layer + "\")")) continue;
                if (k++ != which) continue;
                return Regex.Matches(line, @"\(10 ([-\d.eE]+) ([-\d.eE]+)\)").Cast<Match>().Select(m => new[] { double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) }).ToList();
            }
            throw new Exception("No está la polilínea " + layer + " en " + file);
        }

        /// <summary>T1.3 (RF-3): curva por tramos frente al dibujo de el programa de referencia.</summary>
        static void TestMassCurve()
        {
            var st = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var c = MassCurve.Build(st);
            var dDes = DumpPolyline("dump_lineal.txt", "DMASAS_DES", 0); var dTer = DumpPolyline("dump_lineal.txt", "DMASAS_TER", 0);
            Check(c.Cut.Count == 99 && c.Fill.Count == 99 && dDes.Count == 99 && dTer.Count == 99, "99 vértices por polilínea (" + c.Cut.Count + ")");
            double worst = 0;
            for (int i = 0; i < 99; i++)
            {
                worst = Math.Max(worst, Math.Max(Math.Abs(c.Cut[i][0] - dDes[i][0]), Math.Abs(c.Cut[i][1] - dDes[i][1])));
                worst = Math.Max(worst, Math.Max(Math.Abs(c.Fill[i][0] - dTer[i][0]), Math.Abs(c.Fill[i][1] - dTer[i][1])));
            }
            Console.WriteLine("       curva por tramos frente a el programa de referencia: 2 × 99 vértices, diferencia máxima {0:0.000000}", worst);
            Check(worst <= 0.0011, "los vértices coinciden con los de el programa de referencia a ≤ 0,001 (" + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            Check(Math.Abs(c.MaxCut - 295.521) < 0.001 && Math.Abs(c.MinFill - (-897.834)) < 0.001 && Math.Abs(c.Shift - 5) < 1e-9, "extremos 295,521 y −897,834 y desfase de 5 m");
        }

    }
}
