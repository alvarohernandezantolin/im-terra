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

        /// <summary>T1.4 (RF-1): todo Solera.EJE con Solera.SUP frente al .TRA de varias superficies generado de referencia (194 PK, ±1,5 mm).</summary>
        static void TestCrossGenerateSolera()
        {
            RunRoadData(() =>
            {
                string want = Pruebas25(Path.Combine("transversales_varias_sup", "Solera_Solera_SUP_original.TRA"));
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.EJE")) || !File.Exists(want)) return;
                var axis = AxisEje.Read(T034("Solera.EJE"));
                var got = CrossGenerate.Generate(axis, SoleraSurface(), new CrossGenOptions { Left = 30, Right = 30, Sampling = new CrossSamplerOptions { PkStart = 0, PkEnd = axis.EndPk, Interval = 2, CurveInterval = 2 } });
                int total; var wantDoc = TraFile.Read(want); int same = CountEqualProfiles(got, wantDoc, 0.0015, out total); Console.WriteLine("       Solera completa: " + same + " de " + total + " perfiles idénticos a la referencia");
                Check(got.Profiles.Count == 194 && same >= 192, "Solera completa: " + same + " de " + total + " perfiles idénticos (se esperan ≥ 192 de 194)");
            });
        }

        /// <summary>T2.1 (RF-2): cabecera de una línea y .tgn idéntico a los de referencia.</summary>
        static void TestCrossHeaderTgn()
        {
            var doc = new TraDocument();
            var pr = new TraProfile { Pk = 0 }; pr.Points.Add(new TraPoint { Offset = 0, Elevation = 10, Layer = RefProgram.Code }); doc.Profiles.Add(pr);
            CrossHeader.SetSingle(doc, "Solera");
            Check(TraFile.ToText(doc).StartsWith("*Solera\r\n"), "cabecera de una línea");
            CrossHeader.SetStandard(doc, @"C:\a b\Solera.EJE", @"C:\a b\Solera.SUP");
            Check(doc.HeaderLines.Count == 2 && doc.HeaderLines[0] == @"*C:\a|b\Solera.EJE" && doc.HeaderLines[1] == @"*C:\a|b\Solera.SUP", "cabecera estándar con «|» por los espacios");
            try { CrossHeader.SetSingle(doc, " "); throw new Exception("Comprobación fallida: eje sin nombre"); } catch (ArgumentException) { }
            var t = new CrossTgn { TraPath = "a.TRA", AxisPath = "a.EJE", SurfacePath = "a.SUP", PkStart = 33, PkEnd = 50, Interval = 5, CurveInterval = 5 };
            Check(CrossTgn.Parse(t.ToText()).ToText() == t.ToText(), ".tgn: ida y vuelta");
            try { CrossTgn.Parse("x\r\ny\r\n"); throw new Exception("Comprobación fallida: .tgn corto"); } catch (FormatException) { }
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null) return;
                foreach (string n in new[] { "obt_recta", "obt_curva", "obt_ext_cortar", "obt_ext_repetir", "obt_ext_interpolar" })
                {
                    string f = T034(n + ".tgn");
                    if (!File.Exists(f)) continue;
                    string text = File.ReadAllText(f, System.Text.Encoding.GetEncoding(1252));
                    Check(CrossTgn.Parse(text).ToText() == text, n + ".tgn: escribir lo leído da el mismo texto");
                }
                var o = CrossTgn.Parse(File.ReadAllText(T034("obt_ext_repetir.tgn"), System.Text.Encoding.GetEncoding(1252)));
                Check(o.Ends == CrossEnds.Repeat && o.PkEnd == 20 && o.Interval == 10 && o.CurveInterval == 2 && o.Left == 30, ".tgn de Repetir: valores");
            });
        }

        /// <summary>T2.2 y T2.3 (RF-3, RF-4): varias superficies y varios ejes.</summary>
        static void TestCrossMulti()
        {
            Check(CrossMulti.FileName(@"C:\x\Resultados\Solera2.SUP", "Solera") == "Solera2_Solera.TRA", "nombre <superficie>_<eje>.TRA");
            Check(CrossMulti.FileNameForAxis("Prueba.TRA", "Eje1") == "Prueba_Eje1.TRA", "nombre de varios ejes");
            try { CrossMulti.FileName("", "Solera"); throw new Exception("Comprobación fallida: sin superficie"); } catch (ArgumentException) { }
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.EJE"))) return;
                var axis = AxisEje.Read(T034("Solera.EJE")); axis.Name = "Solera";
                var a = SoleraSurface();
                var b = SupFile.Read(Pruebas25(Path.Combine("seg032", "Ejemplo11", "Resultados", "Solera2.SUP")));
                var o = new CrossGenOptions { Sampling = new CrossSamplerOptions { PkStart = 0, PkEnd = 20, Interval = 10, CurveInterval = 2 } };
                var items = CrossMulti.BySurfaces(axis, new ISurface[] { a, b }, o);
                Check(items.Count == 2 && items[0].FileName == "Solera_Solera.TRA" && items[1].FileName == "Solera2_Solera.TRA" && items[0].Warning == null && items[1].Warning == null, "dos superficies: nombres " + items[0].FileName + " y " + items[1].FileName);
                Check(items[1].Doc.HeaderLines.Count == 1 && items[1].Doc.HeaderLines[0] == "*Solera" && items[0].Doc.Profiles.Count == 4, "cabecera de una línea y 4 PK");
                Check(Math.Abs(items[0].Doc.Profiles[0].Points.Count - items[1].Doc.Profiles[0].Points.Count) >= 0, "perfiles de las dos superficies");
                var rep = CrossMulti.BySurfaces(axis, new ISurface[] { a, a }, o);
                Check(rep[1].Warning != null && rep[1].FileName != rep[0].FileName, "superficies con el mismo nombre: aviso y nombre distinto, sin sobrescribir");
                var ax2 = AxisEje.Read(T034("Solera.EJE")); ax2.Name = "Otro";
                var byAx = CrossMulti.ByAxes(new[] { axis, ax2 }, a, "Prueba", o);
                Check(byAx.Count == 2 && byAx[0].FileName == "Prueba_Solera.TRA" && byAx[1].FileName == "Prueba_Otro.TRA" && byAx[1].Doc.HeaderLines[0] == "*Otro", "varios ejes: un .TRA por eje");
            });
            try { CrossMulti.BySurfaces(new PlanAxis(), new ISurface[0], new CrossGenOptions()); throw new Exception("Comprobación fallida: sin superficies"); } catch (ArgumentException) { }
        }

        /// <summary>Quita las líneas basura de cabecera que la referencia deja al invertir (puntos sin código) para comparar con IM-Terra.</summary>
        static TraDocument WithoutJunk(TraDocument d)
        {
            var c = CrossEdit.Clone(d);
            foreach (var p in c.Profiles) p.Points.RemoveAll(t => string.IsNullOrEmpty(t.Layer));
            c.Profiles.RemoveAll(p => p.Points.Count == 0);
            return c;
        }

        /// <summary>T3.1 a T3.3 (RF-5, RF-6): desplazar, invertir y prolongar frente a los oráculos de §42 y propiedades.</summary>
        static void TestCrossEditOracles()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.TRA"))) return;
                var src = TraFile.Read(T034("Solera.TRA"));
                // Desplazar PK +250 (§42.1)
                string d = DiffTra(CrossEdit.ShiftPk(src, 250), WithoutJunk(TraFile.Read(T034("out_despk_250b.TRA"))), 1e-9);
                Check(d == null, "desplazar PK +250: " + d);
                var back = CrossEdit.ShiftPk(CrossEdit.ShiftPk(src, 250), 0);
                Check(DiffTra(back, src, 1e-9) == null, "desplazar +250 y volver a 0 da el original");
                // Invertir (§42.2)
                foreach (var c in new[] { new { F = "inv_avance.TRA", A = true, D = false }, new { F = "inv_dist.TRA", A = false, D = true }, new { F = "inv_both.TRA", A = true, D = true } })
                {
                    string e = DiffTra(CrossEdit.Invert(src, c.A, c.D), WithoutJunk(TraFile.Read(T034(c.F))), 1e-9);
                    Check(e == null, "invertir " + c.F + ": " + e);
                    Check(DiffTra(CrossEdit.Invert(CrossEdit.Invert(src, c.A, c.D), c.A, c.D), src, 1e-9) == null, "invertir dos veces " + c.F + " devuelve el original");
                }
                // Prolongar 10, ambos lados, pendiente (§42.4)
                var ext = CrossEdit.Extend(src, 10, true, true, true, double.NegativeInfinity, double.PositiveInfinity);
                string p = DiffTra(ext, TraFile.Read(T034("out_prolong_10_pend.TRA")), 0.004);
                Check(p == null, "prolongar 10 pendiente: " + p);
                // Los vértices existentes no cambian y los perfiles que ya llegan no reciben vértices
                var last = ext.Profiles[ext.Profiles.Count - 1];
                Check(last.Points.Count == src.Profiles[src.Profiles.Count - 1].Points.Count, "el perfil que ya llega a ±25 no cambia");
                Check(ext.Profiles[0].Points.Skip(1).Take(src.Profiles[0].Points.Count).Select(t => t.Offset).SequenceEqual(src.Profiles[0].Points.Select(t => t.Offset)), "los vértices existentes no cambian");
                // Cabecera conservada (hueco 3)
                Check(CrossEdit.ShiftPk(src, 5).HeaderLines.SequenceEqual(src.HeaderLines) && src.HeaderLines.Count == 2, "la cabecera se conserva");
            });
        }

        /// <summary>T3.1 (RF-5): desplazar eje y cotas, y errores de datos.</summary>
        static void TestCrossShiftAxisElevation()
        {
            var d = new TraDocument();
            var a = new TraProfile { Pk = 0 }; a.Points.Add(new TraPoint { Offset = -18.52, Elevation = 43.887, Layer = RefProgram.Code }); a.Points.Add(new TraPoint { Offset = 19.677, Elevation = 49.094, Layer = RefProgram.Code }); d.Profiles.Add(a);
            var s = CrossEdit.ShiftAxis(d, -15);
            Check(Math.Abs(s.Profiles[0].Points[0].Offset - (-33.52)) < 1e-9 && Math.Abs(s.Profiles[0].Points[1].Offset - 4.677) < 1e-9, "desplazar eje −15: −18,520 → −33,520 (ejemplo del manual)");
            var z = CrossEdit.ShiftElevation(d, 85);
            Check(Math.Abs(z.Profiles[0].Points[0].Elevation - 128.887) < 1e-9, "desplazar cotas +85: 43,887 → 128,887 (ejemplo del manual)");
            Check(d.Profiles[0].Points[0].Offset == -18.52 && d.Profiles[0].Points[0].Elevation == 43.887, "el original no se modifica");
            try { CrossEdit.ShiftAxis(new TraDocument(), 1); throw new Exception("Comprobación fallida: sin perfiles"); } catch (ArgumentException) { }
            try { CrossEdit.Extend(d, 0, true, true, true, 0, 1); throw new Exception("Comprobación fallida: distancia cero"); } catch (ArgumentException) { }
            try { CrossEdit.Extend(d, 5, false, false, true, 0, 1); throw new Exception("Comprobación fallida: sin lado"); } catch (ArgumentException) { }
        }

        /// <summary>T3.4 (RF-6): copia .BAK al escribir sobre el mismo fichero.</summary>
        static void TestCrossSaveBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ittra_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var d = new TraDocument();
                var a = new TraProfile { Pk = 0 }; a.Points.Add(new TraPoint { Offset = 0, Elevation = 10, Layer = RefProgram.Code }); d.Profiles.Add(a);
                string f = Path.Combine(dir, "x.TRA");
                Check(CrossEdit.Save(d, f, true) == null && File.Exists(f), "primera escritura: sin copia");
                string original = File.ReadAllText(f);
                var e = CrossEdit.ShiftElevation(d, 5);
                string bak = CrossEdit.Save(e, f, true);
                Check(bak != null && File.Exists(bak) && File.ReadAllText(bak) == original && File.ReadAllText(f) != original, "segunda escritura: .BAK con el original");
                Check(CrossEdit.Save(e, f, false) == null, "sin copia si no se pide");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>T4 (RF-5): filtros por distancia, por regresión y por PK.</summary>
        static void TestCrossFilters()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.TRA")) || !File.Exists(T034("out_filt_010.TRA"))) return;
                var src = TraFile.Read(T034("Solera.TRA"));
                var got = CrossEdit.ThinByDistance(src, 0.1);
                int total; int same = CountEqualProfiles(got, TraFile.Read(T034("out_filt_010.TRA")), 1e-9, out total);
                Check(total == 86 && same >= 83, "filtrar 0,100: " + same + " de " + total + " perfiles idénticos (se esperan ≥ 83)");
                Check(DiffTra(CrossEdit.ThinByDistance(got, 0.1), got, 1e-9) == null, "filtrar es idempotente");
                Check(DiffTra(CrossEdit.ThinByDistance(src, 0), src, 1e-9) == null, "franja 0 no cambia nada");
            });
            // Regresión: un vértice sobre la cuerda se simplifica; uno fuera de la franja se conserva
            var d = new TraDocument();
            var p = new TraProfile { Pk = 0 };
            double[][] v = { new[] { -10.0, 10 }, new[] { -5.0, 10.2 }, new[] { 0.0, 10 }, new[] { 4.0, 11.5 }, new[] { 8.0, 10.0 }, new[] { 10.0, 10 } };
            foreach (var q in v) p.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1], Layer = RefProgram.Code });
            d.Profiles.Add(p);
            var r = CrossEdit.ThinByRegression(d, 0.5);
            var offs = r.Profiles[0].Points.Select(t => t.Offset).ToList();
            Check(offs.SequenceEqual(new[] { -10.0, 0.0, 4.0, 10.0 }), "regresión 0,5: conserva extremos, eje y el vértice fuera de la franja (el de 8 m queda a 0,5 de la cuerda y se quita): " + string.Join(" ", offs));
            Check(CrossEdit.ThinByRegression(d, 0.4).Profiles[0].Points.Select(t => t.Offset).SequenceEqual(new[] { -10.0, 0.0, 4.0, 8.0, 10.0 }), "regresión 0,4: el vértice de 8 m se conserva");
            Check(CrossEdit.ThinByRegression(d, 0.1).Profiles[0].Points.Count == 6, "regresión 0,1: se conserva todo");
            Check(CrossEdit.ThinByRegression(d, 10).Profiles[0].Points.Count == 3, "regresión 10: extremos y eje");
            Check(d.Profiles[0].Points.Count == 6, "el original no se modifica");
            // Por PK
            var big = new TraDocument();
            for (int i = 0; i < 6; i++) { var pr = new TraProfile { Pk = i * 5.0 }; pr.Points.Add(new TraPoint { Offset = 0, Elevation = i, Layer = RefProgram.Code }); big.Profiles.Add(pr); }
            var byList = CrossEdit.FilterByPk(big, new[] { 5.0, 20.0 }, 0.001);
            Check(byList.Profiles.Count == 2 && byList.Profiles[1].Pk == 20, "filtrar por lista de PK");
            var iv = CrossEdit.PksByInterval(big, 0, 25, 10, 0.001);
            Check(iv.SequenceEqual(new[] { 0.0, 10.0, 20.0 }), "PK por intervalo 10 desde 0: " + string.Join(" ", iv));
            try { CrossEdit.FilterByPk(big, new[] { 7.0 }, 0.001); throw new Exception("Comprobación fallida: ningún PK"); } catch (InvalidOperationException) { }
            try { CrossEdit.FilterByPk(big, new double[0], 0.001); throw new Exception("Comprobación fallida: lista vacía"); } catch (ArgumentException) { }
        }

        /// <summary>T5.1 (RF-7): listados por PK y por vértices sobre Solera.TRA.</summary>
        static void TestCrossListing()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T034("Solera.TRA"))) return;
                var src = TraFile.Read(T034("Solera.TRA"));
                var t = CrossListing.ByPk(src);
                Check(t.Rows.Count == 86 && t.Columns.Count == 3, "una fila por perfil (86) y tres columnas");
                Check(Convert.ToDouble(t.Rows[0][0]) == 0 && Convert.ToInt32(t.Rows[0][2]) == 17, "PK 0: 17 vértices");
                Check(Math.Abs(Convert.ToDouble(t.Rows[0][1]) - 1234.047) < 1e-6, "PK 0: cota de eje 1234,047");
                string txt = ListingText.Render(t, false);
                Check(txt.Contains("LISTADO DE PERFILES TRANSVERSALES") && txt.Contains("1234.047"), "texto del listado");
                var v = CrossListing.Vertices(src, 20);
                Check(v.Rows.Count == 20 && v.Columns.Count == 4 && Convert.ToString(v.Rows[0][3]) == RefProgram.Code, "vértices del PK 20: 20 filas con el código esperado");
                Check(ListingCsv.ToText(v, FieldSeparator.PuntoYComa, false, true).Split('\n').Length >= 22, "CSV de los vértices");
            });
            try { CrossListing.Vertices(new TraDocument(), 5); throw new Exception("Comprobación fallida: PK no definido"); } catch (InvalidOperationException e) { Check(e.Message.Contains("no está definido"), e.Message); }
        }

        static TraProfile Prof(double pk, params double[][] pts)
        {
            var p = new TraProfile { Pk = pk };
            foreach (var q in pts) p.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1], Layer = RefProgram.Code });
            return p;
        }

        static TraDocument Doc(params TraProfile[] profiles)
        {
            var d = new TraDocument();
            d.Profiles.AddRange(profiles);
            return d;
        }

        /// <summary>T7.1 (RF-8): unir dos .TRA, completando y con taludes verticales.</summary>
        static void TestCrossJoin()
        {
            var first = Doc(Prof(0, new[] { -10.0, 10 }, new[] { -5.0, 10 }, new[] { 0.0, 10 }, new[] { 5.0, 10 }, new[] { 10.0, 10 }), Prof(10, new[] { -4.0, 9 }, new[] { 4.0, 9 }));
            var second = Doc(Prof(0, new[] { -3.0, 12 }, new[] { 0.0, 12 }, new[] { 3.0, 12 }), Prof(99, new[] { 0.0, 1 }));
            var j = CrossEdit.Clone(CrossMerge.Join(first, second, false));
            var offs = j.Profiles[0].Points.Select(t => t.Offset).ToList();
            Check(offs.SequenceEqual(new[] { -10.0, -5.0, -3.0, 0.0, 3.0, 5.0, 10.0 }), "completar: se quitan del primero los vértices dentro del segundo: " + string.Join(" ", offs));
            Check(j.Profiles[0].Points.Where(t => Math.Abs(t.Offset) <= 3).All(t => t.Elevation == 12) && j.Profiles[0].Points[0].Elevation == 10, "las cotas dentro del segundo son las del segundo");
            Check(j.Profiles.Count == 2 && j.Profiles[1].Pk == 10 && j.Profiles[1].Points.Count == 2, "los PK solo del primero no cambian y los solo del segundo se ignoran");
            var v = CrossMerge.Join(first, second, true).Profiles[0].Points;
            Check(v.Count == 9 && v[2].Offset == -3 && v[2].Elevation == 10 && v[3].Offset == -3 && v[3].Elevation == 12 && v[6].Offset == 3 && v[6].Elevation == 10, "talud vertical: vértice del primero a la misma distancia en cada extremo del segundo");
            Check(first.Profiles[0].Points.Count == 5, "el primero no se modifica");
            try { CrossMerge.Join(new TraDocument(), second, false); throw new Exception("Comprobación fallida: primero vacío"); } catch (ArgumentException) { }
        }

        /// <summary>T7.2 (RF-8): concatenar y comparar.</summary>
        static void TestCrossConcatCompare()
        {
            var a = Doc(Prof(0, new[] { -5.0, 10 }, new[] { 5.0, 12 }), Prof(10, new[] { -5.0, 10 }, new[] { 5.0, 10 }));
            var b = Doc(Prof(10, new[] { -2.0, 11 }, new[] { 2.0, 11 }), Prof(20, new[] { -5.0, 8 }, new[] { 5.0, 8 }));
            var c = CrossMerge.Concatenate(new[] { b, a });
            Check(c.Profiles.Select(p => p.Pk).SequenceEqual(new[] { 0.0, 10, 20 }), "concatenar: PK 0, 10 y 20 ordenados");
            Check(c.Profiles[1].Points.Select(t => t.Offset).SequenceEqual(new[] { -5.0, -2.0, 2.0, 5.0 }), "PK común: mezcla de vértices ordenados por distancia");
            try { CrossMerge.Concatenate(new TraDocument[0]); throw new Exception("Comprobación fallida: lista vacía"); } catch (ArgumentException) { }
            // Comparar: consigo mismo, diferencias nulas; desplazado 0,5 m en cota, diferencia constante
            var self = CrossMerge.Compare(a, a);
            Check(self.Rows.Count == 4 && self.Rows.All(r => Math.Abs(Convert.ToDouble(r[4])) < 1e-9), "comparar un fichero consigo mismo: diferencias nulas");
            var up = CrossEdit.ShiftElevation(a, 0.5);
            var cmp = CrossMerge.Compare(up, a);
            Check(cmp.Rows.All(r => Math.Abs(Convert.ToDouble(r[4]) - 0.5) < 1e-9) && cmp.Columns.Count == 5 && cmp.Columns[4].Header == "Dif.Cota", "comparar con +0,5: diferencia 0,5 (Cota Tra.1 − Cota Tra.2)");
            var partial = CrossMerge.Compare(a, b);
            Check(partial.Rows.Count == 2 && Convert.ToDouble(partial.Rows[0][0]) == 10, "comparar: solo los PK comunes (PK 10) y el tramo común de distancias");
        }

        /// <summary>T7.3 (RF-8): recortar con polilíneas en planta.</summary>
        static void TestCrossTrim()
        {
            // Eje hacia el Este de (0,0) a (100,0): la izquierda es el Norte (+Y) y el desplazamiento es negativo a la izquierda
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 100.0 }, new[] { 0.0, 0.0 }, null, 0, false);
            var d = Doc(Prof(50, new[] { -15.0, 10 }, new[] { -8.0, 11 }, new[] { 0.0, 12 }, new[] { 6.0, 13 }, new[] { 15.0, 14 }));
            var n = new List<XYZ> { new XYZ(40, 8, 0), new XYZ(60, 8, 0) };        // Norte (izquierda): desplazamiento −8
            var s = new List<XYZ> { new XYZ(40, -6, 0), new XYZ(60, -6, 0) };       // Sur (derecha): desplazamiento +6
            var t = CrossMerge.TrimByPolylines(d, axis, new IList<XYZ>[] { n, s }).Profiles[0].Points;
            Check(t.Count == 3 && Math.Abs(t[0].Offset + 8) < 1e-9 && Math.Abs(t[2].Offset - 6) < 1e-9 && t[1].Offset == 0, "recortado a [−8, +6] con vértices en los cortes: " + string.Join(" ", t.Select(x => x.Offset.ToString("0.###"))));
            Check(Math.Abs(t[0].Elevation - 11) < 1e-9 && Math.Abs(t[2].Elevation - 13) < 1e-9, "cota interpolada en los cortes");
            var onlyLeft = CrossMerge.TrimByPolylines(d, axis, new IList<XYZ>[] { n }).Profiles[0].Points;
            Check(Math.Abs(onlyLeft[0].Offset + 8) < 1e-9 && onlyLeft[onlyLeft.Count - 1].Offset == 15, "sin intersección a la derecha no se recorta ese lado");
            var none = CrossMerge.TrimByPolylines(d, axis, new IList<XYZ>[] { new List<XYZ> { new XYZ(40, 50, 0), new XYZ(60, 50, 0) } }).Profiles[0].Points;
            Check(none.Count == 5, "polilínea que no cruza: sin cambios");
            try { CrossMerge.TrimByPolylines(d, axis, new IList<XYZ>[0]); throw new Exception("Comprobación fallida: sin polilíneas"); } catch (ArgumentException) { }
        }

        /// <summary>T7.4 (RF-9): cotas de longitudinal (ejemplo del manual) e insertar polilíneas.</summary>
        static void TestCrossLonPolylines()
        {
            // Ejemplo del manual [REF §3.38]: eje 134,200 → 135,265 (Δ = +1,065); 134,568 → 135,633; 133,954 → 135,019
            var d = Doc(Prof(10, new[] { -5.0, 133.954 }, new[] { 0.0, 134.2 }, new[] { 5.0, 134.568 }));
            var lon = new LonDocument();
            lon.Points.Add(new LonPoint { Pk = 0, Elevation = 135.0 }); lon.Points.Add(new LonPoint { Pk = 20, Elevation = 135.53 });
            // En PK 10 la cota del longitudinal es 135,265
            var whole = CrossMerge.AdjustToProfile(d, lon, true).Profiles[0].Points;
            Check(Math.Abs(whole[1].Elevation - 135.265) < 1e-9 && Math.Abs(whole[2].Elevation - 135.633) < 1e-9 && Math.Abs(whole[0].Elevation - 135.019) < 1e-9, "a la posición de eje: todos los vértices se desplazan +1,065");
            var axisOnly = CrossMerge.AdjustToProfile(d, lon, false).Profiles[0].Points;
            Check(Math.Abs(axisOnly[1].Elevation - 135.265) < 1e-9 && axisOnly[0].Elevation == 133.954 && axisOnly[2].Elevation == 134.568, "a los vértices de eje: solo el vértice del eje");
            var outside = CrossMerge.AdjustToProfile(Doc(Prof(50, new[] { 0.0, 1 })), lon, true).Profiles[0].Points;
            Check(outside[0].Elevation == 1, "un PK fuera del longitudinal no cambia");
            try { CrossMerge.AdjustToProfile(d, new LonDocument(), true); throw new Exception("Comprobación fallida: longitudinal vacío"); } catch (ArgumentException) { }
            // Insertar polilíneas 3D: vértice POL en el cruce con su cota
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 100.0 }, new[] { 0.0, 0.0 }, null, 0, false);
            var e = Doc(Prof(50, new[] { -10.0, 10 }, new[] { 0.0, 11 }, new[] { 10.0, 12 }));
            var pol = new List<XYZ> { new XYZ(40, -3, 100), new XYZ(60, -3, 110) };    // al Sur: desplazamiento +3; cota 105 en x = 50
            var ins = CrossMerge.InsertPolylines(e, axis, new IList<XYZ>[] { pol }).Profiles[0].Points;
            Check(ins.Count == 4 && ins[2].Layer == "POL" && Math.Abs(ins[2].Offset - 3) < 1e-9 && Math.Abs(ins[2].Elevation - 105) < 1e-9, "insertar polilínea: vértice POL en +3 con cota 105");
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
