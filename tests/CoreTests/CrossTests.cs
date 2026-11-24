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
