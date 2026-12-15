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
        static List<double[]> RefDmsRows(string path)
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
            var refData = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var rows = RefDmsRows(K044("A0.DMS"));
            Check(rows.Count == 98 && Math.Abs(rows[rows.Count - 1][0] - 421.096) < 1e-9, "el .DMS de el programa de referencia tiene 98 registros de perfil (" + rows.Count + ")");
            double worst = 0;
            for (int k = 0; k < refData.Count; k++)
            {
                Check(Math.Abs(rows[k + 1][0] - refData[k].Pk) < 1e-3, "el PK del tramo " + k + " coincide con el del .DMS");
                worst = Math.Max(worst, Math.Abs(rows[k + 1][1] - refData[k].Net));
            }
            Console.WriteLine("       tramos frente al .DMS de el programa de referencia: 97 tramos, diferencia máxima {0:0.000000} m³", worst);
            Check(worst <= 0.01, "los volúmenes de los tramos (× 1,1 y × 0,9) coinciden con los del .DMS de el programa de referencia a ≤ 0,01 m³ (" + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            // el signo: terraplén negativo y desmonte positivo
            Check(refData.Where(s => s.Net > 0).All(s => s.Cut > 0) && refData.Any(s => s.Net < 0), "desmonte positivo y terraplén negativo");
        }

        /// <summary>T1.2 (RF-2): bloques de desmonte y de terraplén.</summary>
        static void TestMassBlocks()
        {
            var st = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var b = MassBlocks.Build(st);
            Check(b.Count == 3 && b[0].Name == "T1" && b[1].Name == "D1" && b[2].Name == "T2", "tres bloques T1, D1 y T2 (" + string.Join(",", b.Select(x => x.Name)) + ")");
            Check(Math.Abs(b[0].PkStart - 5) < 1e-9 && Math.Abs(b[0].PkEnd - 185) < 1e-9 && Math.Abs(b[1].PkEnd - 320) < 1e-9 && Math.Abs(b[2].PkStart - 320) < 1e-9 && Math.Abs(b[2].PkEnd - 421.096) < 1e-9, "límites de PK 5, 185, 320 y 421,096");
            Check(Math.Abs(b[0].Volume - 4950.8) < 0.1 && Math.Abs(b[1].Volume - 1174.7) < 0.1 && Math.Abs(b[2].Volume - 11640.5) < 0.1, "volúmenes 4 950,8, 1 174,7 y 11 640,5 (" + string.Join(" / ", b.Select(x => x.Volume.ToString("0.0", CultureInfo.InvariantCulture))) + ")");
            Check(b[0].Label == "T1-4950 m3", "texto del bloque (" + b[0].Label + ")");
            Check(b[1].Label == "D1-1174 m3", "texto de D1 (" + b[1].Label + ")");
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


        static MassModel Model03(double cutF = 1.1, double fillF = 0.9)
        {
            var st = Stretches03(new MassOptions { CutFactor = cutF, FillFactor = fillF });
            return new MassModel(MassBlocks.Build(st), 0, 421.096);
        }

        /// <summary>T2.1 (RF-4, RF-5): vertederos, acopios y tabla de costes.</summary>
        static void TestMassStore()
        {
            var t = CostTable.Default();
            Check(t.Rate(182.5) == 0.72 && t.Rate(0) == 0.72 && t.Rate(999.9) == 0.72 && t.Rate(1000) == 0.72 && t.Rate(1167.5) == 0.72, "tarifa 0,72 por debajo de 2 000 m (escalón inferior, sin interpolar)");
            Check(t.Rate(2000) == 0.75 && t.Rate(2999) == 0.75 && t.Rate(3000) == 0.82 && t.Rate(60000) == 3.96, "los escalones siguientes");
            var m = Model03();
            var v1 = m.AddSite(true, "V1", 100, 30, 5000);
            Check(v1.Available == 5000 && v1.Capacity == 5000 && m.Dumps.Count == 1, "el vertedero empieza con toda su capacidad disponible");
            string e1 = null, e2 = null, e3 = null, e4 = null, e5 = null;
            try { m.AddSite(true, "v1", 50, 0, 100); } catch (MassException e) { e1 = e.Message; }
            try { m.AddSite(false, "A1", 500, 0, 100); } catch (MassException e) { e2 = e.Message; }
            try { m.AddSite(true, "V2", 100, 0, 0); } catch (MassException e) { e3 = e.Message; }
            try { m.AddSite(true, " ", 100, 0, 10); } catch (MassException e) { e4 = e.Message; }
            try { m.AddSite(false, "A1", -5, 0, 10); } catch (MassException e) { e5 = e.Message; }
            Check(e1 != null && e1.Contains("Ya existe") && e2 != null && e2.Contains("no proyecta sobre el eje") && e3 != null && e3.Contains("capacidad") && e4 != null && e4.Contains("nombre") && e5 != null && e5.Contains("no proyecta"), "errores de nombre repetido, PK fuera del eje, capacidad y nombre vacío");
            // quitar sitios y recalcular costes
            m.AddSite(true, "V2", 420, 1000, 800);
            var mv = m.ToDump("D1", "V2");
            string e6 = null; try { m.RemoveSite(true, "V2"); } catch (MassException e) { e6 = e.Message; }
            Check(e6 != null && e6.Contains("tiene movimientos") && m.Dumps.Count == 2, "no se quita un vertedero con movimientos");
            double c0 = mv.Cost;
            m.Costs.Nodes.Clear(); m.Costs.Nodes.Add(new[] { 0.0, 1.44 });
            m.Recalculate();
            Check(Math.Abs(mv.Cost - 2 * c0) < 1e-9, "con la tarifa doble el coste se duplica");
            m.Remove(mv.Id); m.RemoveSite(true, "V2");
            Check(m.Dumps.Count == 1 && m.Dumps[0].Name == "V1", "tras borrar el movimiento se quita el vertedero");
            m.Costs = CostTable.Default();
            var a1 = m.AddSite(false, "A1", 380, 10, 2000);
            Check(m.Stocks.Count == 1 && a1.Available == 2000, "un acopio con su disponibilidad");
        }

        /// <summary>T2.2 (RF-6): movimientos de tierras con las reglas de el programa de referencia.</summary>
        static void TestMassMoves()
        {
            var m = Model03();
            m.AddSite(true, "V1", 100, 30, 5000); m.AddSite(true, "V2", 420, 1000, 5000);
            var b = m.Blocks;
            double d1 = b[1].Volume;
            // D1 → V1 (el programa de referencia: 1174,656 m³, 182,5 m, 154,35 €; en el vertedero quedan 3825,344)
            var mv = m.ToDump("D1", "V1");
            Check(Math.Abs(mv.Volume - 1174.656) < 0.01 && Math.Abs(mv.Distance - 182.5) < 1e-9 && Math.Abs(mv.Cost - 154.35) < 0.01, "D1 → V1: " + mv.Volume.ToString("0.000", CultureInfo.InvariantCulture) + " m³, " + mv.Distance + " m, " + mv.Cost.ToString("0.00", CultureInfo.InvariantCulture) + " €");
            Check(Math.Abs(m.Dumps[0].Available - 3825.344) < 0.01 && b[1].Remaining < 1e-9, "quedan 3 825,344 en el vertedero y nada en el desmonte");
            Check(mv.Summary.Contains("Movimiento desde D1 a V1") && mv.Summary.Contains("Distancia transporte: 182.500 m") && mv.Summary.Contains("Coste Transporte: 154.35 euros"), "resumen del movimiento como el de el programa de referencia");
            string e = null;
            try { m.ToDump("D1", "V1"); } catch (MassException ex) { e = ex.Message; }
            Check(e != null && e.Contains("No existen terrenos de tipo Tierra para mover"), "sin material en el bloque: aviso de el programa de referencia");
            double vol, cost, mean;
            m.Totals(out vol, out cost, out mean);
            Check(Math.Abs(vol - 1174.656) < 0.01 && Math.Abs(mean - 182.5) < 1e-9, "totales del listado");
            // borrar devuelve los volúmenes
            Check(m.Remove(mv.Id) && Math.Abs(b[1].Remaining - d1) < 1e-9 && Math.Abs(m.Dumps[0].Available - 5000) < 1e-9 && m.Moves.Count == 0 && !m.Remove(99), "borrar el movimiento devuelve el desmonte y la capacidad");
            // D1 → V2 (el programa de referencia: 1 167,5 m y 987,42 €)
            var mv2 = m.ToDump("D1", "V2");
            Check(Math.Abs(mv2.Distance - 1167.5) < 1e-9 && Math.Abs(mv2.Cost - 987.42) < 0.01, "D1 → V2: " + mv2.Distance + " m y " + mv2.Cost.ToString("0.00", CultureInfo.InvariantCulture) + " €");
            m.Clear();
            Check(m.Moves.Count == 0 && Math.Abs(b[1].Remaining - d1) < 1e-9 && Math.Abs(m.Dumps[1].Available - 5000) < 1e-9, "«Borrar Todo» deja el movimiento de tierras como estaba");
            // vertedero lleno: el movimiento es parcial y luego no hay espacio
            var small = m.AddSite(true, "V3", 300, 0, 500);
            var part = m.ToDump("D1", "V3");
            Check(Math.Abs(part.Volume - 500) < 1e-9 && Math.Abs(b[1].Remaining - (d1 - 500)) < 1e-9 && small.Available < 1e-9, "vertedero pequeño: el movimiento es parcial");
            e = null;
            try { m.ToDump("D1", "V3"); } catch (MassException ex) { e = ex.Message; }
            Check(e != null && e.Contains("El vertedero no tiene espacio disponible"), "vertedero lleno: «El vertedero no tiene espacio disponible»");
            m.Clear();
            // acopio → terraplén y compensar
            var a = m.AddSite(false, "A1", 380, 10, 2000);
            var fa = m.FromStock("A1", "T2");
            Check(Math.Abs(fa.Volume - 2000) < 1e-9 && Math.Abs(fa.Distance - (Math.Abs(b[2].Center - 380) + 10)) < 1e-9 && Math.Abs(b[2].Remaining - (b[2].Volume - 2000)) < 1e-9 && a.Available < 1e-9, "acopio → T2: toma lo disponible del acopio");
            var comp = m.Compensate("D1", "T1");
            Check(Math.Abs(comp.Volume - Math.Min(b[1].Volume, b[0].Volume)) < 1e-9 && Math.Abs(comp.Distance - Math.Abs(b[1].Center - b[0].Center)) < 1e-9 && Math.Abs(comp.Cost - comp.Volume * comp.Distance / 1000 * 0.72) < 1e-9, "compensar D1 → T1: volumen, distancia de centro a centro y coste");
            // propiedades: el coste es lineal en el volumen; tipos de bloque
            e = null;
            try { m.Compensate("T1", "T2"); } catch (MassException ex) { e = ex.Message; }
            Check(e != null && e.Contains("es de terraplén"), "un bloque de terraplén no se puede usar como origen de desmonte");
            m.Clear();
            Check(b.All(x => Math.Abs(x.Remaining - x.Volume) < 1e-9), "tras borrar todo, los bloques tienen su volumen entero");
        }

        /// <summary>T3.1 (RF-7): fichero .DMS propio de texto y lectura de mejor esfuerzo del de el programa de referencia.</summary>
        static void TestMassDms()
        {
            var st = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var p = MassProject.Create(st, new MassOptions { CutFactor = 1.1, FillFactor = 0.9 }, 0, 421.096);
            p.Model.AddSite(true, "V1", 100, 30, 5000); p.Model.AddSite(true, "V2", 420, 1000, 800); p.Model.AddSite(false, "A1", 380, 10, 2000);
            p.Model.Costs.Nodes.Add(new[] { 100000.0, 5.5 });
            var m1 = p.Apply("vertedero", "D1", "V1"); var m2 = p.Apply("acopio", "A1", "T2");
            string f = Path.Combine(Path.GetTempPath(), "masas044_" + Guid.NewGuid().ToString("N") + ".DMS");
            try
            {
                DmsFile.Write(f, p);
                string text = File.ReadAllText(f);
                Check(text.StartsWith("IMTERRA-DMS 1") && text.Contains("MOVIMIENTO\tvertedero\tD1\tV1"), "el fichero es texto con la firma y las operaciones");
                var q = DmsFile.Read(f);
                Check(q.Stretches.Count == st.Count && q.Model.Blocks.Count == 3 && q.Model.Dumps.Count == 2 && q.Model.Stocks.Count == 1 && q.Model.Moves.Count == 2 && q.Warnings.Count == 0, "ida y vuelta: tramos, bloques, vertederos, acopio y movimientos");
                Check(Math.Abs(q.Options.CutFactor - 1.1) < 1e-12 && Math.Abs(q.PkMax - 421.096) < 1e-12 && q.Model.Costs.Nodes.Count == 9, "factores, eje y tabla de costes");
                Check(Math.Abs(q.Model.Moves[0].Volume - m1.Volume) < 1e-9 && Math.Abs(q.Model.Moves[0].Cost - m1.Cost) < 1e-9 && Math.Abs(q.Model.Moves[1].Cost - m2.Cost) < 1e-9, "los movimientos se reproducen con los mismos volúmenes y costes");
                Check(Math.Abs(q.Model.Dumps[0].Available - p.Model.Dumps[0].Available) < 1e-9 && Math.Abs(q.Model.Blocks[2].Remaining - p.Model.Blocks[2].Remaining) < 1e-9, "lo que queda en vertederos y bloques es lo mismo");
                // borrar y volver a guardar
                Check(q.Remove(q.Model.Moves[0].Id) && q.Ops.Count == 1, "borrar un movimiento quita también su operación");
            }
            finally { try { File.Delete(f); } catch { } }
            // texto dañado: avisos y no se cae
            string bad = Path.Combine(Path.GetTempPath(), "masas044_bad_" + Guid.NewGuid().ToString("N") + ".DMS");
            try
            {
                File.WriteAllText(bad, "IMTERRA-DMS 1\nEJE\t0\t100\nTRAMO\t0\t5\t1\t0\nTRAMO\tx\nOTRA\t1\n");
                var b = DmsFile.Read(bad);
                Check(b.Stretches.Count == 1 && b.Warnings.Count == 2, "texto dañado: avisos de las líneas ilegibles y desconocidas (" + b.Warnings.Count + ")");
            }
            finally { try { File.Delete(bad); } catch { } }
            string junk = Path.Combine(Path.GetTempPath(), "masas044_junk_" + Guid.NewGuid().ToString("N") + ".DMS");
            try { File.WriteAllBytes(junk, new byte[200]); string e = null; try { DmsFile.Read(junk); } catch (IOException ex) { e = ex.Message; } Check(e != null && e.Contains("No es un fichero"), "un fichero cualquiera da un error claro"); }
            finally { try { File.Delete(junk); } catch { } }
            // el programa de referencia: registros de perfil y vertederos
            var t = DmsFile.Read(K044("A0.DMS"));
            Check(t.Stretches.Count == 97 && Math.Abs(t.PkMax - 421.096) < 1e-9 && t.Model.Blocks.Count == 3, "A0.DMS de el programa de referencia: 97 tramos y 3 bloques (" + t.Stretches.Count + ", " + t.Model.Blocks.Count + ")");
            Check(Math.Abs(t.Model.Blocks[0].Volume - 4950.8) < 0.1 && Math.Abs(t.Model.Blocks[1].Volume - 1174.7) < 0.1 && Math.Abs(t.Model.Blocks[2].Volume - 11640.5) < 0.1 && t.Model.Dumps.Count == 0, "los bloques leídos de el programa de referencia son los de su dibujo y no hay vertederos");
            var tv = DmsFile.Read(K044("Ejemplo03.DMS"));
            Check(tv.Model.Dumps.Count == 2 && tv.Model.Dumps[0].Name == "V1" && Math.Abs(tv.Model.Dumps[0].Pk - 100) < 1e-9 && Math.Abs(tv.Model.Dumps[0].Offset - 30) < 1e-9 && Math.Abs(tv.Model.Dumps[0].Capacity - 5000) < 1e-9
                && tv.Model.Dumps[1].Name == "V2" && Math.Abs(tv.Model.Dumps[1].Pk - 420) < 1e-9 && Math.Abs(tv.Model.Dumps[1].Offset - 1000) < 1e-9, "los vertederos V1 y V2 de el programa de referencia se leen con su PK, desplazamiento y capacidad");
            // el modelo leído de el programa de referencia reproduce el movimiento observado
            var mv = tv.Model.ToDump("D1", "V1");
            Check(Math.Abs(mv.Volume - 1174.656) < 0.01 && Math.Abs(mv.Distance - 182.5) < 1e-9 && Math.Abs(mv.Cost - 154.35) < 0.01, "con lo leído de el programa de referencia, D1 → V1 da 182,5 m y 154,35 €");
            // el corto (B.DMS) tiene otros PK y un solo bloque
            var tb = DmsFile.Read(K044("B.DMS"));
            Check(tb.Stretches.Count == 34 && Math.Abs(tb.PkMax - 150) < 1e-9, "B.DMS de el programa de referencia: 34 tramos hasta el PK 150 (" + tb.Stretches.Count + ")");
        }

        sealed class DumpEnt
        {
            public string Type = "", Layer = "", Text = "";
            public int Color = 256, HJust, VJust;
            public double Height, Rot;
            public List<double[]> Pts = new List<double[]>();
        }

        static List<DumpEnt> ReadDump(string file)
        {
            var res = new List<DumpEnt>();
            Func<string, string, Match> rx = (s, p) => Regex.Match(s, p);
            foreach (string line in File.ReadAllLines(K044(file)))
            {
                if (!line.StartsWith("((-1")) continue;
                var e = new DumpEnt { Type = rx(line, "\\(0 \\. \"(\\w+)\"").Groups[1].Value, Layer = rx(line, "\\(8 \\. \"([^\"]*)\"").Groups[1].Value };
                var c = rx(line, "\\(62 \\. (\\d+)\\)"); if (c.Success) e.Color = int.Parse(c.Groups[1].Value);
                Func<string, double> num = v => double.Parse(v, CultureInfo.InvariantCulture);
                if (e.Type == "TEXT")
                {
                    e.Text = rx(line, "\\(1 \\. \"([^\"]*)\"").Groups[1].Value;
                    e.Height = num(rx(line, "\\(40 \\. ([-\\d.eE]+)\\)").Groups[1].Value);
                    e.Rot = num(rx(line, "\\(50 \\. ([-\\d.eE]+)\\)").Groups[1].Value);
                    e.HJust = int.Parse(rx(line, "\\(72 \\. (\\d+)\\)").Groups[1].Value); e.VJust = int.Parse(rx(line, "\\(73 \\. (\\d+)\\)").Groups[1].Value);
                    var m = rx(line, "\\((10|11) ([-\\d.eE]+) ([-\\d.eE]+) [-\\d.eE]+\\)");
                    var ins = Regex.Matches(line, "\\(10 ([-\\d.eE]+) ([-\\d.eE]+) [-\\d.eE]+\\)").Cast<Match>().First();
                    var ali = Regex.Matches(line, "\\(11 ([-\\d.eE]+) ([-\\d.eE]+) [-\\d.eE]+\\)").Cast<Match>().First();
                    var pm = (e.HJust != 0 || e.VJust != 0) ? ali : ins;
                    e.Pts.Add(new[] { num(pm.Groups[1].Value), num(pm.Groups[2].Value) });
                }
                else if (e.Type == "LINE")
                {
                    foreach (string code in new[] { "10", "11" })
                    {
                        var m = rx(line, "\\(" + code + " ([-\\d.eE]+) ([-\\d.eE]+) [-\\d.eE]+\\)");
                        e.Pts.Add(new[] { num(m.Groups[1].Value), num(m.Groups[2].Value) });
                    }
                }
                else
                    foreach (Match m in Regex.Matches(line, "\\(10 ([-\\d.eE]+) ([-\\d.eE]+)\\)")) e.Pts.Add(new[] { num(m.Groups[1].Value), num(m.Groups[2].Value) });
                res.Add(e);
            }
            return res;
        }

        static string PlanType(DrawPrim p) { return p.Kind == DrawKind.Line ? "LINE" : p.Kind == DrawKind.Text ? "TEXT" : "LWPOLYLINE"; }

        static bool SameEntity(DumpEnt d, DrawPrim p, double tol, bool withColor)
        {
            if (d.Type != PlanType(p) || !string.Equals(d.Layer, p.Layer, StringComparison.OrdinalIgnoreCase)) return false;
            if (withColor && d.Color != p.Color) return false;
            if (d.Type == "TEXT")
            {
                if (d.Text != p.Text || Math.Abs(d.Height - p.Height) > tol || Math.Abs(d.Rot - p.Rotation) > 1e-6 || d.HJust != p.HJust || d.VJust != p.VJust) return false;
                var q = (p.HJust != 0 || p.VJust != 0) ? p.Points[1] : p.Points[0];
                return Math.Abs(d.Pts[0][0] - q.X) <= tol && Math.Abs(d.Pts[0][1] - q.Y) <= tol;
            }
            if (d.Pts.Count != p.Points.Count) return false;
            for (int i = 0; i < d.Pts.Count; i++) if (Math.Abs(d.Pts[i][0] - p.Points[i].X) > tol || Math.Abs(d.Pts[i][1] - p.Points[i].Y) > tol) return false;
            if (d.Type == "LWPOLYLINE" && !p.Closed) return false;
            return true;
        }

        /// <summary>Compara el plan con un volcado de el programa de referencia sin duplicados: cada entidad distinta del volcado está en el plan y al revés.</summary>
        static void CompareWithDump(DrawPlan plan, string file, string what)
        {
            var dump = ReadDump(file);
            // sin duplicados (las polilíneas y los ejes que el programa de referencia dibuja dos veces)
            var uniq = new List<DumpEnt>();
            foreach (var d in dump)
            {
                var asPrim = new DrawPrim { Kind = d.Type == "LINE" ? DrawKind.Line : d.Type == "TEXT" ? DrawKind.Text : DrawKind.Polyline, Layer = d.Layer, Closed = true };
                if (!uniq.Any(u => u.Type == d.Type && u.Layer == d.Layer && u.Text == d.Text && u.Pts.Count == d.Pts.Count && Math.Abs(u.Height - d.Height) < 1e-9 && Math.Abs(u.Rot - d.Rot) < 1e-9
                    && Enumerable.Range(0, d.Pts.Count).All(i => Math.Abs(u.Pts[i][0] - d.Pts[i][0]) < 1e-9 && Math.Abs(u.Pts[i][1] - d.Pts[i][1]) < 1e-9)
                    && (d.Type == "LWPOLYLINE" || u.Color == d.Color))) uniq.Add(d);
            }
            var used = new HashSet<DrawPrim>();
            var missing = new List<string>();
            foreach (var d in uniq)
            {
                var hit = plan.Items.FirstOrDefault(p => !used.Contains(p) && SameEntity(d, p, 0.0011, d.Type != "LWPOLYLINE" || what.StartsWith("curva")));
                if (hit == null) missing.Add(d.Type + " " + d.Layer + " " + d.Text + " [" + string.Join(" ", d.Pts.Take(2).Select(q => q[0].ToString("0.###", CultureInfo.InvariantCulture) + "," + q[1].ToString("0.###", CultureInfo.InvariantCulture))) + "]");
                else used.Add(hit);
            }
            var extra = plan.Items.Where(p => !used.Contains(p)).Select(p => PlanType(p) + " " + p.Layer + " " + p.Text).ToList();
            Console.WriteLine("       {0}: {1} entidades distintas de el programa de referencia ({2} con duplicados), {3} del plan; faltan {4}, sobran {5}", what, uniq.Count, dump.Count, plan.Count, missing.Count, extra.Count);
            Check(missing.Count == 0 && extra.Count == 0, what + ": mismas entidades que el programa de referencia sin duplicados (faltan: " + string.Join("; ", missing.Take(5)) + " | sobran: " + string.Join("; ", extra.Take(5)) + ")");
        }

        /// <summary>T4.1 (RF-3, RF-8): dibujo de la curva por tramos y de los bloques frente a los volcados de el programa de referencia.</summary>
        static void TestMassDraw()
        {
            var st = Stretches03(new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            var curves = MassCurve.Build(st); var blocks = MassBlocks.Build(st);
            var o = new MassDrawOptions { PkStart = 0, PkEnd = 421.096 };
            var lineal = MassDraw.Build(curves, blocks, o);
            CompareWithDump(lineal, "dump_lineal.txt", "curva por tramos");
            o.Type = MassDiagram.Blocks;
            var acum = MassDraw.Build(curves, blocks, o);
            CompareWithDump(acum, "dump_acumulado.txt", "bloques");
            Check(acum.OfKind(DrawKind.Polyline).Where(p => p.Layer != "").Select(p => p.ProfileNumber).OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 }) && acum.OfKind(DrawKind.Text).Count(t => t.ProfileNumber > 0) == 3, "cada bloque lleva su número en el rectángulo y en el texto");
            // origen y escalas
            o.OriginX = 1000; o.OriginY = 2000;
            var moved = MassDraw.Build(curves, blocks, o);
            Check(Math.Abs(moved.Extents().MinX - (acum.Extents().MinX + 1000)) < 1e-9 && Math.Abs(moved.Extents().MaxY - (acum.Extents().MaxY + 2000)) < 1e-9, "el origen desplaza todo el diagrama");
            o.OriginX = 0; o.OriginY = 0; o.HScale = 500;
            var scaled = MassDraw.Build(curves, blocks, o);
            var r = scaled.OfKind(DrawKind.Polyline).First(p => p.Layer == "DMASAS_DES");
            Check(Math.Abs(r.Points[1].X - 640) < 1e-9 && Math.Abs(r.Points[3].Y - 8.701) < 0.001, "con escala horizontal 500 el eje X se duplica y el alto no cambia");
            // tras mover tierras: el desmonte agotado desaparece y el de terraplén se reduce
            o.HScale = 1000; o.UseRemaining = true;
            var m = new MassModel(blocks, 0, 421.096); m.AddSite(true, "V1", 100, 30, 5000); m.ToDump("D1", "V1");
            var after = MassDraw.Build(curves, m.Blocks, o);
            Check(after.OfKind(DrawKind.Polyline).Count() == 2 && !after.OfKind(DrawKind.Text).Any(t => t.Text.StartsWith("D1")), "con D1 llevado al vertedero solo quedan los bloques T1 y T2");
            m.Clear();
            Check(MassDraw.Build(curves, m.Blocks, o).OfKind(DrawKind.Polyline).Count() == 3, "al borrar los movimientos vuelven los tres bloques");
            // sin datos
            var empty = MassDraw.Build(new MassCurves(), new List<MassBlock>(), new MassDrawOptions { PkStart = 0, PkEnd = 100 });
            Check(empty.Count > 0 && empty.OfKind(DrawKind.Line).Any(), "sin volúmenes se dibujan solo los ejes");
        }

        /// <summary>RNF-2 y RNF-3: la ruta por segmento da los mismos volúmenes que el listado y 4 000 perfiles se calculan y se arman en ≤ 5 s.</summary>
        static void TestMassSegmentAndPerformance()
        {
            // segmento sintético de 4 000 perfiles cada 5 m (20 km) con signo alterno cada 100 m
            var r = new CubicationResult();
            var rnd = new Random(44);
            double accC = 0, accF = 0;
            for (int i = 0; i < 4000; i++)
            {
                var row = new CubicationRow { Pk = i * 5.0 };
                bool cut = (i / 20) % 2 == 0;
                double v = i == 0 ? 0 : 10 + 90 * rnd.NextDouble();
                row.VolCut.SetSum(cut ? v / 2 : 0, cut ? v / 2 : 0); row.VolFill.SetSum(cut ? 0 : v / 2, cut ? 0 : v / 2);
                accC += row.VolCut.Total; accF += row.VolFill.Total;
                r.Rows.Add(row);
            }
            r.TotalCut.SetSum(accC / 2, accC / 2); r.TotalFill.SetSum(accF / 2, accF / 2);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var st = MassCalc.FromCubication(r, new MassOptions());
            Check(st.Count == 3999 && Math.Abs(st.Sum(s => s.Cut) - r.TotalCut.Total) < 1e-6 && Math.Abs(st.Sum(s => s.Fill) - r.TotalFill.Total) < 1e-6, "los tramos del segmento suman los totales de la cubicación (RNF-3)");
            var st2 = MassCalc.FromCubication(r, new MassOptions { CutFactor = 1.1, FillFactor = 0.9 });
            Check(Math.Abs(st2.Sum(s => s.Cut) - 1.1 * r.TotalCut.Total) < 1e-6 && Math.Abs(st2.Sum(s => s.Fill) - 0.9 * r.TotalFill.Total) < 1e-6, "los factores multiplican cada tipo (RNF-3)");
            var proj = MassProject.Create(st, new MassOptions(), st[0].PkStart, st[st.Count - 1].Pk);
            var curves = MassCurve.Build(st);
            var plan = MassDraw.Build(curves, proj.Model.Blocks, new MassDrawOptions { PkStart = 0, PkEnd = 19995, HInterval = 100 });
            var plan2 = MassDraw.Build(curves, proj.Model.Blocks, new MassDrawOptions { Type = MassDiagram.Blocks, PkStart = 0, PkEnd = 19995, HInterval = 100 });
            sw.Stop();
            Console.WriteLine("       4 000 perfiles: {0} bloques, {1} entidades (curva) y {2} (bloques) en {3} ms", proj.Model.Blocks.Count, plan.Count, plan2.Count, sw.ElapsedMilliseconds);
            Check(proj.Model.Blocks.Count == 200 && sw.ElapsedMilliseconds <= 5000, "200 bloques y todo el cálculo y el plan de dibujo en ≤ 5 s (RNF-2): " + sw.ElapsedMilliseconds + " ms");
            Check(Math.Abs(proj.Model.Blocks.Sum(b => b.IsCut ? b.Volume : -b.Volume) - st.Sum(s => s.Net)) < 1e-6, "la suma de bloques con signo es el neto de la obra");
        }
    }
}
