using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de los transversales como fichero (spec 034a). En T0.2 están en rojo a propósito; cada bloque las pone en verde.</summary>
    static partial class Program
    {
        static string T034(string file) { return Pruebas25(Path.Combine("transversales_034", file)); }

        /// <summary>PK distintos de un .TRA.</summary>
        static List<double> TraPks(string path)
        {
            return TraFile.Read(path).Profiles.Select(p => Math.Round(p.Pk, 3)).Distinct().OrderBy(x => x).ToList();
        }

        /// <summary>T1.1 (RF-1): muestreo de PK frente a los oráculos obt_* y Solera (spec 034a, §43).</summary>
        static void TestCrossSampler()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.EJE"))) return;
                var axis = AxisEje.Read(T034("Solera.EJE"));
                var cases = new[]
                {
                    new { File = "obt_recta.TRA", A = 33.0, B = 50.0, I = 5.0, C = 5.0 },
                    new { File = "obt_curva.TRA", A = 60.0, B = 100.0, I = 10.0, C = 2.0 },
                    new { File = "obt_ext_cortar.TRA", A = 0.0, B = 20.0, I = 10.0, C = 2.0 },
                    new { File = "obt_ext_repetir.TRA", A = 0.0, B = 20.0, I = 10.0, C = 2.0 },
                    new { File = "obt_ext_interpolar.TRA", A = 0.0, B = 20.0, I = 10.0, C = 2.0 }
                };
                foreach (var c in cases)
                {
                    var got = CrossSampler.Stations(axis, new CrossSamplerOptions { PkStart = c.A, PkEnd = c.B, Interval = c.I, CurveInterval = c.C, Singular = true })
                        .Select(x => Math.Round(x, 3)).ToList();
                    var want = TraPks(T034(c.File));
                    Check(got.SequenceEqual(want), c.File + ": PK " + string.Join(" ", got) + " frente a " + string.Join(" ", want));
                }
                var all = CrossSampler.Stations(axis, new CrossSamplerOptions { PkStart = 0, PkEnd = axis.EndPk, Interval = 2, CurveInterval = 2, Singular = true }).Select(x => Math.Round(x, 3)).ToList();
                string whole = Pruebas25(Path.Combine("transversales_varias_sup", "Solera_Solera_SUP_original.TRA"));
                if (File.Exists(whole)) Check(all.SequenceEqual(TraPks(whole)), "Solera completo: 194 PK");
            });
        }

        /// <summary>Primera diferencia entre dos .TRA a la tolerancia dada (offset, cota, código); null si son iguales.</summary>
        static string DiffTra(TraDocument got, TraDocument want, double tol, bool skipExtendZ = false)
        {
            if (got.Profiles.Count != want.Profiles.Count) return "perfiles: " + got.Profiles.Count + " frente a " + want.Profiles.Count;
            for (int i = 0; i < want.Profiles.Count; i++)
            {
                var g = got.Profiles[i]; var w = want.Profiles[i];
                if (Math.Abs(g.Pk - w.Pk) > 5e-4) return "PK " + g.Pk + " frente a " + w.Pk;
                if (g.Points.Count != w.Points.Count)
                    return "PK " + w.Pk + ": " + g.Points.Count + " vértices frente a " + w.Points.Count + "\n   mío: " + string.Join(" ", g.Points.Select(p => p.Offset.ToString("0.#####"))) + "\n   real: " + string.Join(" ", w.Points.Select(p => p.Offset.ToString("0.###")));
                for (int k = 0; k < w.Points.Count; k++)
                {
                    var a = g.Points[k]; var b = w.Points[k];
                    if (Math.Abs(a.Offset - b.Offset) > tol || (!(skipExtendZ && b.Layer == "Interpolado") && Math.Abs(a.Elevation - b.Elevation) > tol))
                        return "PK " + w.Pk + " vértice " + k + ": (" + a.Offset.ToString("0.0000") + "; " + a.Elevation.ToString("0.0000") + ") frente a (" + b.Offset + "; " + b.Elevation + ")";
                    if ((a.Layer ?? "") != (b.Layer ?? "")) return "PK " + w.Pk + " vértice " + k + ": código " + a.Layer + " frente a " + b.Layer;
                }
            }
            return null;
        }

        /// <summary>Número de perfiles iguales (mismos vértices a la tolerancia) entre dos .TRA con los mismos PK.</summary>
        static int CountEqualProfiles(TraDocument got, TraDocument want, double tol, out int total)
        {
            total = want.Profiles.Count;
            int same = 0;
            for (int i = 0; i < want.Profiles.Count && i < got.Profiles.Count; i++)
            {
                var one = new TraDocument(); one.Profiles.Add(got.Profiles[i]);
                var two = new TraDocument(); two.Profiles.Add(want.Profiles[i]);
                if (DiffTra(one, two, tol) == null) same++;
            }
            return same;
        }

        static Tin SoleraSurface() { return SupFile.Read(Pruebas25(Path.Combine("seg032", "Ejemplo11", "Solera.SUP"))); }

        static void CheckCrossCase(PlanAxis axis, Tin sup, string file, double a, double b, double i1, double i2, CrossEnds ends, bool skipExtendZ = false)
        {
            var o = new CrossGenOptions { Left = 30, Right = 30, Ends = ends, Sampling = new CrossSamplerOptions { PkStart = a, PkEnd = b, Interval = i1, CurveInterval = i2 } };
            var got = CrossGenerate.Generate(axis, sup, o);
            string d = DiffTra(got, TraFile.Read(T034(file)), 0.0015, skipExtendZ);
            Check(d == null, file + ": " + d);
        }

        /// <summary>T1.2 (RF-1): generar frente a obt_recta, obt_curva y obt_ext_cortar (±1,5 mm).</summary>
        static void TestCrossGenerate()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.EJE"))) return;
                var axis = AxisEje.Read(T034("Solera.EJE"));
                var sup = SoleraSurface();
                CheckCrossCase(axis, sup, "obt_recta.TRA", 33, 50, 5, 5, CrossEnds.Cut);
                CheckCrossCase(axis, sup, "obt_curva.TRA", 60, 100, 10, 2, CrossEnds.Cut);
                CheckCrossCase(axis, sup, "obt_ext_cortar.TRA", 0, 20, 10, 2, CrossEnds.Cut);
            });
        }

        /// <summary>T1.3 (RF-1): extremos Repetir e Interpolar frente a obt_ext_repetir y obt_ext_interpolar.</summary>
        static void TestCrossGenerateEnds()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.EJE"))) return;
                var axis = AxisEje.Read(T034("Solera.EJE"));
                var sup = SoleraSurface();
                CheckCrossCase(axis, sup, "obt_ext_repetir.TRA", 0, 20, 10, 2, CrossEnds.Repeat);
                // La cota exacta de los vértices extrapolados no se reproduce (§43.3): se comprueba su posición, su código y el PK 0 a 1 cm
                CheckCrossCase(axis, sup, "obt_ext_interpolar.TRA", 0, 20, 10, 2, CrossEnds.Interpolate, true);
                var g0 = CrossGenerate.Generate(axis, sup, new CrossGenOptions { Left = 30, Right = 30, Ends = CrossEnds.Interpolate, Sampling = new CrossSamplerOptions { PkStart = 0, PkEnd = 20, Interval = 10, CurveInterval = 2 } }).Profiles[0];
                Check(Math.Abs(g0.Points[0].Elevation - 1229.034) < 0.01 && Math.Abs(g0.Points[g0.Points.Count - 1].Elevation - 1230.620) < 0.01, "PK 0: cotas extrapoladas a 1 cm: " + g0.Points[0].Elevation + " y " + g0.Points[g0.Points.Count - 1].Elevation);
            });
        }

        /// <summary>T1.4 (RF-1): todo Solera.EJE con Solera.SUP frente al .TRA de varias superficies generado por el programa de referencia (194 PK, ±1,5 mm).</summary>
        static void TestCrossGenerateSolera()
        {
            RunRoadData(() =>
            {
                string want = Pruebas25(Path.Combine("transversales_varias_sup", "Solera_Solera_SUP_original.TRA"));
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.EJE")) || !File.Exists(want)) return;
                var axis = AxisEje.Read(T034("Solera.EJE"));
                var got = CrossGenerate.Generate(axis, SoleraSurface(), new CrossGenOptions { Left = 30, Right = 30, Sampling = new CrossSamplerOptions { PkStart = 0, PkEnd = axis.EndPk, Interval = 2, CurveInterval = 2 } });
                int total; var wantDoc = TraFile.Read(want); int same = CountEqualProfiles(got, wantDoc, 0.0015, out total); Console.WriteLine("       Solera completa: " + same + " de " + total + " perfiles idénticos a el programa de referencia");
                Check(got.Profiles.Count == 194 && same >= 192, "Solera completa: " + same + " de " + total + " perfiles idénticos (se esperan ≥ 192 de 194)");
            });
        }

        /// <summary>T3.1 (RF-5): desplazar PK +250 frente a out_despk_250b.TRA (ignorando la cabecera).</summary>
        static void TestCrossShiftPk()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.TRA"))) return;
                var src = TraFile.Read(T034("Solera.TRA"));
                var got = CrossEdit.ShiftPk(src, 250);
                var want = TraFile.Read(T034("out_despk_250b.TRA"));
                Check(got.Profiles.Count == want.Profiles.Count && got.Profiles[0].Pk == 250 && Math.Abs(got.Profiles[3].Pk - want.Profiles[3].Pk) < 1e-9, "PK desplazados +250");
            });
        }
    }
}
