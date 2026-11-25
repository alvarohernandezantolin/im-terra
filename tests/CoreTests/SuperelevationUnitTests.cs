using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        const string PerSample = "   0.000 -2.000 -2.000 B\r\n  10.000 -2.000  0.000\r\n  20.000 -2.000  2.000\r\n  30.000 -4.000  4.000\r\n";

        /// <summary>RF-3: insertar, borrar, modificar, desplazar e invertir; PK crecientes y sin repetidos.</summary>
        static void TestPerSobEdit()
        {
            var d = PerFile.Parse(PerSample, "x.per");
            PerEdit.Insert(d, 15, -2, 1, false);
            Check(d.Rows.Count == 5 && Near(d.Rows[2].Pk, 15, 1e-9), "insertar mantiene el orden");
            bool dup = false; try { PerEdit.Insert(d, 15.0002, 0, 0, false); } catch (ArgumentException) { dup = true; }
            Check(dup, "no se admiten dos vértices en el mismo PK");
            PerEdit.Remove(d, 15);
            PerEdit.Modify(d, 30, -5, 5, false);
            Check(Near(d.Rows[3].Left, -5, 1e-9), "modificar");
            bool noRow = false; try { PerEdit.Remove(d, 99); } catch (ArgumentException) { noRow = true; }
            Check(noRow, "borrar un PK que no existe: error");
            string before = PerFile.ToText(d);
            PerEdit.Invert(d);
            Check(Near(d.Rows[1].Left, 0, 1e-9) && Near(d.Rows[1].Right, -2, 1e-9) && d.Rows[0].Mark == "B" && Near(d.Rows[0].Left, -2, 1e-9), "invertir intercambia los lados y mantiene el bombeo");
            PerEdit.Invert(d);
            Check(PerFile.ToText(d) == before, "invertir dos veces devuelve el original");
            PerEdit.ShiftStart(d, 1000);
            Check(Near(d.Rows[0].Pk, 1000, 1e-9) && Near(d.Rows[3].Pk, 1030, 1e-9), "desplazar el PK inicial");
            PerEdit.Validate(d);

            var s = SobFile.Parse("    0.000  0.000  0.000\r\n   10.000  0.200  0.100\r\n", "x.sob");
            SobEdit.Insert(s, 5, 0.1, 0.1);
            Check(s.Rows.Count == 3 && Near(s.Rows[1].Pk, 5, 1e-9), "sobreancho: insertar");
            bool neg = false; try { SobEdit.Modify(s, 5, -1, 0); } catch (ArgumentException) { neg = true; }
            Check(neg, "sobreancho negativo: error");
        }

        /// <summary>RF-2: listado por intervalo, PK sueltos y vértices, con interpolación lineal.</summary>
        static void TestPerSobListing()
        {
            var d = PerFile.Parse(PerSample, "x.per");
            var v = PerSobListing.AtVertices(d);
            Check(v.Count == 4 && v.All(r => r.IsVertex), "todos los vértices");
            var i = PerSobListing.AtInterval(d, 4);
            Check(Near(i[0].Pk, 0, 1e-9) && Near(i[i.Count - 1].Pk, 30, 1e-9) && i.Count == 9, "intervalo de 4 m (inicio, múltiplos y final): " + i.Count);
            var p = PerSobListing.AtPks(d, new[] { 15.0, 25 });
            Check(Near(p[0].Right, 1, 1e-9) && Near(p[1].Left, -3, 1e-9) && !p[0].IsVertex, "interpolación lineal");
            bool outside = false; try { PerSobListing.AtPks(d, new[] { 31.0 }); } catch (ArgumentException) { outside = true; }
            Check(outside, "PK fuera del fichero: error");
        }

        /// <summary>RF-4, RF-6 y RF-7: tablas de peralte y de sobreancho (valores de los .dat y .tsb de el programa de referencia) y sus errores.</summary>
        static void TestSuperTables()
        {
            var t = PeralTable.Parse("*Prueba\r\n# c\r\n@PeralteBombeo=2.000\r\n@IncL0=8.000\r\n@LongMinBombeo=8.000\r\n@LongMinMaxPer=16.000\r\n@LongTransicionEntrada=B/P*L\r\n  80.000\t 100.000\t 7.00\r\n  80.000\t 300.000\t 7.00\r\n  80.000\t1000.000\t 4.07\r\n  80.000\t2000.000\t 2.39\r\n", "t.dat");
            Check(t.Name == "Prueba" && t.HasParameters && Near(t.Parameters.IncL0, 8, 1e-12) && Near(t.Parameters.LongMinMaxPer, 16, 1e-12), "cabecera y parámetros (las expresiones se ignoran)");
            Check(Near(t.Peralte(80, 1000), 4.07, 1e-9) && Near(t.Peralte(80, 1500), 3.23, 1e-9) && Near(t.Peralte(80, 5000), 2.39, 1e-9), "interpolación entre filas y último valor por encima");
            bool lowR = false; try { t.Peralte(80, 50); } catch (ArgumentException ex) { lowR = ex.Message.Contains("Radio del peralte incorrecto"); }
            bool noV = false; try { t.Peralte(60, 300); } catch (ArgumentException ex) { noV = ex.Message.Contains("no se puede generar"); }
            Check(lowR && noV, "radio menor que la tabla y velocidad ausente: errores con los textos de el programa de referencia");
            var s = SobTable.Parse("*España: Turismo\r\n80\t25\t0.46\r\n80\t80\t0.14\r\n80\t90\t0.13\r\n80\t200\t0.06\r\n", "t.tsb");
            Check(Near(s.Value(80, 85), 0.135, 1e-9) && Near(s.Value(80, 10), 0.46, 1e-9) && Near(s.Value(80, 300), 0, 1e-12), "sobreancho: interpolación, radio pequeño y radio mayor de 250 m");
            bool noS = false; try { s.Value(70, 100); } catch (ArgumentException) { noS = true; }
            Check(noS, "sobreancho: velocidad ausente");
        }

        static PlanAxis SuperAxis(IList<double[]> els)
        {
            var ax = new PlanAxis { Name = "sint" };
            double pk = 0;
            foreach (var e in els)
            {
                ax.Elements.Add(new AxisElement { Kind = e[1] == 0 ? AxisKind.Line : AxisKind.Arc, Pk = pk, Length = e[0], Radius = e[1] });
                pk += e[0];
            }
            return ax;
        }

        /// <summary>Casos sintéticos: eje recto, una curva y propiedades del diagrama; rendimiento de 10 km con 200 elementos (RNF-2).</summary>
        static void TestSuperSynthetic()
        {
            var table = PeralTable.Parse("*S\r\n80\t100\t7.00\r\n80\t300\t7.00\r\n80\t3000\t2.00\r\n", "s.dat");
            var straight = PeralGenerator.Generate(SuperAxis(new[] { new[] { 200.0, 0 } }), table, 80, null, null);
            Check(straight.Rows.Count == 2 && straight.Rows.All(r => r.Mark == "B" && Near(r.Left, -2, 1e-12)), "eje recto: bombeo de principio a fin");
            var one = PeralGenerator.Generate(SuperAxis(new[] { new[] { 120.0, 0 }, new[] { 60.0, 300 }, new[] { 120.0, 0 } }), table, 80, null, null);
            string txt = PerFile.ToText(one);
            Check(one.Rows.Count == 8 && one.Rows[1].Mark == "B" && Near(one.Rows[1].Pk, 98, 1e-9) && Near(one.Rows[4].Pk, 134, 1e-9) && Near(one.Rows[4].Left, 7, 1e-9) && Near(one.Rows[4].Right, -7, 1e-9), "una curva a derechas: transición de 28 m centrada en el inicio");
            // la curva a izquierdas es la imagen especular
            var mir = PeralGenerator.Generate(SuperAxis(new[] { new[] { 120.0, 0 }, new[] { 60.0, -300 }, new[] { 120.0, 0 } }), table, 80, null, null);
            bool sym = one.Rows.Count == mir.Rows.Count;
            for (int i = 0; sym && i < one.Rows.Count; i++) sym = Near(one.Rows[i].Pk, mir.Rows[i].Pk, 1e-9) && Near(one.Rows[i].Left, mir.Rows[i].Right, 1e-9) && Near(one.Rows[i].Right, mir.Rows[i].Left, 1e-9);
            Check(sym, "simetría: la curva a izquierdas intercambia los lados");
            bool increasing = true; for (int i = 1; i < one.Rows.Count; i++) increasing &= one.Rows[i].Pk > one.Rows[i - 1].Pk;
            Check(increasing, "PK crecientes");
            // curva con radio menor que la tabla: se avisa y se deja el bombeo
            var warns = new List<string>();
            var bad = PeralGenerator.Generate(SuperAxis(new[] { new[] { 120.0, 0 }, new[] { 60.0, 50 }, new[] { 120.0, 0 } }), table, 80, null, warns);
            Check(warns.Count == 1 && warns[0].Contains("Radio del peralte incorrecto") && bad.Rows.Count == 2, "radio fuera de la tabla: aviso y bombeo en esa curva");
            // rendimiento: 10 km, 200 elementos
            var els = new List<double[]>();
            for (int i = 0; i < 100; i++) { els.Add(new[] { 50.0, 0 }); els.Add(new[] { 50.0, i % 2 == 0 ? 300.0 : -300.0 }); }
            var big = SuperAxis(els);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var pd = PeralGenerator.Generate(big, table, 80, null, null);
            var sd = SobGenerator.Generate(big, SobTable.Parse("*V\r\n80\t25\t0.46\r\n80\t300\t0.05\r\n", "v.tsb"), 80, null);
            sw.Stop();
            Check(sw.Elapsed.TotalSeconds < 1 && pd.Rows.Count > 100 && sd.Rows.Count > 1, "rendimiento: 200 elementos en " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
        }
    }
}
