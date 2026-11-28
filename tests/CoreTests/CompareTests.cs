using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 042: comparar superficies en perfiles. Oráculos de el programa de referencia en _pruebas\comparar_042 (§58, Ejemplo03).
    static partial class Program
    {
        static string K042(string file) { return Pruebas25(Path.Combine("comparar_042", file)); }

        /// <summary>T1.1 (RF-1): conjunto de superficies del trabajo.</summary>
        static void TestSurfaceSet()
        {
            var set = new SurfaceSet();
            Check(set.Items.Count == 0 && set.NextColor() == 3, "conjunto vacío: el primer color es el 3 de el programa de referencia");
            set.Add(new WorkSurface { Name = "Original", Origin = SurfaceOrigin.File, Path = @"C:\datos\inicial.SUP", Function = SurfaceFunction.Original, Color = 3 });
            Check(set.NextColor() == 13, "el segundo color es el 13 de el programa de referencia");
            set.Add(new WorkSurface { Name = "Final", Origin = SurfaceOrigin.Current, Function = SurfaceFunction.Project, Color = 13, Visible = false });
            bool dup = false, bad1 = false, bad2 = false, bad3 = false;
            try { set.Add(new WorkSurface { Name = "original" }); } catch (ArgumentException) { dup = true; }
            try { set.Add(new WorkSurface { Name = "" }); } catch (ArgumentException) { bad1 = true; }
            try { set.Add(new WorkSurface { Name = "con\ttab" }); } catch (ArgumentException) { bad2 = true; }
            try { set.Add(new WorkSurface { Name = "a/b" }); } catch (ArgumentException) { bad3 = true; }
            Check(dup && bad1 && bad2 && bad3 && set.Items.Count == 2, "se rechazan nombres repetidos (sin distinguir mayúsculas), vacíos y con tabulador o signos de capa");
            string text = set.ToText();
            var w = new List<string>();
            var back = SurfaceSet.Parse(text, w);
            Check(w.Count == 0 && back.Items.Count == 2 && back.Items[0].Name == "Original" && back.Items[0].Path == @"C:\datos\inicial.SUP" && back.Items[0].Function == SurfaceFunction.Original && back.Items[0].Color == 3 && back.Items[0].Visible
                && back.Items[1].Origin == SurfaceOrigin.Current && !back.Items[1].Visible && back.Items[1].Function == SurfaceFunction.Project && back.Items[1].Color == 13, "ida y vuelta del texto");
            var w2 = new List<string>();
            var rd = SurfaceSet.Parse("ITSUPCONJUNTO 1\nA\tFichero\tx.SUP\tOriginal\t3\t1\nmala línea\nB\tFichero\ty.SUP\tNada\t999\t1\nA\tFichero\tz.SUP\tOtra\t5\t1\n\nC\tDibujo\t\tActual\t5\t0\n", w2);
            Check(rd.Items.Count == 3 && rd.Items[1].Name == "B" && rd.Items[1].Function == SurfaceFunction.Other && rd.Items[1].Color == 3 + 10 && rd.Items.Last().Name == "C" && !rd.Items.Last().Visible, "lectura tolerante: la función o el color ilegibles pasan a «otra» y a un color nuevo: " + string.Join(" | ", w2));
            Check(w2.Count == 4 && w2.Any(m => m.Contains("mala")) && w2.Any(m => m.Contains("Nada")) && w2.Any(m => m.Contains("«A»")), "avisos: línea ilegible, función y color desconocidos y nombre repetido");
            Check(SurfaceSet.Parse("", null).Items.Count == 0 && SurfaceSet.Parse(null, null).Items.Count == 0, "texto vacío: conjunto vacío");
            // 30 superficies con colores distintos
            var many = new SurfaceSet();
            for (int i = 0; i < 30; i++) many.Add(new WorkSurface { Name = "S" + i, Color = many.NextColor() });
            Check(many.Items.Select(s => s.Color).Distinct().Count() == 30 && many.Items.All(s => s.Color > 0 && s.Color < 256 && s.Color != 7), "30 superficies con 30 colores distintos");
            // AddFile: nombre del fichero, único, siguiente color
            var af = new SurfaceSet();
            var s1 = af.AddFile(@"C:\x\topograficoInicial.SUP");
            var s2 = af.AddFile(@"D:\y\topograficoInicial.SUP");
            Check(s1.Name == "topograficoInicial" && s2.Name == "topograficoInicial 2" && s1.Origin == SurfaceOrigin.File && s1.Color == 3 && s2.Color == 13, "añadir ficheros: nombre del fichero, único y siguiente color");
            // mover y quitar
            af.AddFile(@"C:\x\c.SUP");
            af.Move(2, -1);
            Check(af.Items[1].Name == "c" && af.Items[2].Name == "topograficoInicial 2", "mover una posición arriba");
            Check(af.Move(0, -1) == false && af.Remove("c") && af.Items.Count == 2 && !af.Remove("nada") && af.Find("TOPOGRAFICOINICIAL") != null, "no se sale por arriba; quitar y buscar sin distinguir mayúsculas");
            // la primera visible es la de referencia por defecto
            var rf = new SurfaceSet();
            rf.Add(new WorkSurface { Name = "A", Visible = false, Color = 3 }); rf.Add(new WorkSurface { Name = "B", Color = 13 });
            Check(rf.Reference().Name == "B" && new SurfaceSet().Reference() == null, "la referencia es la primera superficie visible");
        }

        static CrossGenOptions O042(PlanAxis axis, double left = 50, double right = 50, double i1 = 5, double i2 = 5)
        {
            return new CrossGenOptions { Left = left, Right = right, Ends = CrossEnds.Cut, Sampling = new CrossSamplerOptions { PkStart = axis.StartPk, PkEnd = axis.EndPk, Interval = i1, CurveInterval = i2, Singular = true } };
        }

        /// <summary>T2.1 (RF-2, RF-6): muestreo común de varias superficies y nombres de fichero.</summary>
        static void TestCompareSampling()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K042("Eje1.EJE")) && File.Exists(K042("topograficoInicial.SUP")) && File.Exists(K042("topograficoFinal.SUP")) && File.Exists(K042("topograficoInicial.TRA")))
            {
                var axis = AxisEje.Read(K042("Eje1.EJE")); axis.Name = "Eje1";
                var ini = SurfaceIO.Load(K042("topograficoInicial.SUP")); var fin = SurfaceIO.Load(K042("topograficoFinal.SUP"));
                var s = CompareSampling.Sample(axis, new[] { "Inicial", "Final" }, new ISurface[] { ini, fin }, O042(axis), true);
                Check(s.Surfaces.Count == 2 && s.Surfaces[0].Doc.Profiles.Count == s.CommonPks.Count && s.Surfaces[1].Doc.Profiles.Count == s.CommonPks.Count, "ambas superficies con los mismos perfiles: " + s.CommonPks.Count);
                var orc = TraFile.Read(K042("topograficoInicial.TRA"));
                Check(s.CommonPks.Count == 98 && orc.Profiles.Count >= 98, "98 PK comunes como el dibujo de el programa de referencia (hay " + s.CommonPks.Count + "; el .TRA de el programa de referencia tiene " + orc.Profiles.Count + ")");
                // cotas del .TRA de el programa de referencia en los mismos PK y distancias
                double max = 0; int n = 0, miss = 0;
                foreach (var p in s.Surfaces[0].Doc.Profiles)
                {
                    var op = orc.Profiles.FirstOrDefault(q => Math.Abs(q.Pk - p.Pk) < 0.0006);
                    if (op == null) { miss++; continue; }
                    foreach (var pt in op.Points)
                    {
                        double z = CrossDrawer.ElevationAt(p.Points.OrderBy(t => t.Offset).ToList(), pt.Offset);
                        if (double.IsNaN(z)) continue;
                        max = Math.Max(max, Math.Abs(z - pt.Elevation)); n++;
                    }
                }
                Check(miss == 0 && n > 1000 && max < 0.0015, "cotas del .TRA de el programa de referencia a 1,5 mm en " + n + " puntos: máx " + max.ToString("0.0000", inv) + ", PK sin pareja " + miss);
                string tmp = Path.Combine(Path.GetTempPath(), "cmp042_" + Guid.NewGuid().ToString("N"));
                try
                {
                    var paths = CompareFiles.WriteTra(s, tmp);
                    Check(paths.Count == 2 && Path.GetFileName(paths[0]) == "topograficoInicial_Eje1.TRA" && File.Exists(paths[1]) && TraFile.Read(paths[1]).Profiles.Count == 98, "dos .TRA con los nombres de el programa de referencia: " + string.Join(", ", paths.Select(Path.GetFileName)));
                }
                finally { try { Directory.Delete(tmp, true); } catch { } }
                Check(CompareFiles.LonName("topograficoFinal_Eje1.TRA") == "topograficoFinal_Eje1.LON", "nombre del .LON");
                // sin PK comunes forzados: se conservan y se avisa
                var all = CompareSampling.Sample(axis, new[] { "Inicial", "Final" }, new ISurface[] { ini, fin }, O042(axis), false);
                Check(all.CommonPks.Count == 98 && all.Surfaces[0].Doc.Profiles.Count >= 98, "sin filtrar no se quita ningún perfil");
            }
            // casos construidos: eje recto de 0 a 100; B cubre solo hasta x = 60
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, 0, false); ax.Name = "E";
            var a = FlatTin042("A", 0, 100, 10); var b = FlatTin042("B", 0, 70, 12);
            var o = new CrossGenOptions { Left = 5, Right = 5, Ends = CrossEnds.Cut, Sampling = new CrossSamplerOptions { PkStart = 0, PkEnd = 100, Interval = 20, CurveInterval = 20, Singular = false } };
            var r = CompareSampling.Sample(ax, new[] { "A", "B" }, new ISurface[] { a, b }, o, true);
            Check(string.Join(" ", r.CommonPks.Select(p => p.ToString("0"))) == "0 20 40 60" && r.OmittedPks.Count == 2 && r.Warnings.Any(m => m.Contains("«B» no cubre 2")), "PK comunes 0 20 40 60 y aviso de los dos omitidos: " + string.Join(" | ", r.Warnings));
            Check(r.Surfaces.All(x => x.Doc.Profiles.Count == 4), "las dos superficies quedan con 4 perfiles");
            var r2 = CompareSampling.Sample(ax, new[] { "A", "B" }, new ISurface[] { a, b }, o, false);
            Check(r2.Surfaces[0].Doc.Profiles.Count == 6 && r2.Surfaces[1].Doc.Profiles.Count == 4 && r2.OmittedPks.Count == 2, "sin el filtro de comunes: A conserva sus 6 y B sus 4, con aviso");
            var same = CompareSampling.Sample(ax, new[] { "A", "B" }, new ISurface[] { a, FlatTin042("A", 0, 100, 11) }, o, true);
            Check(same.Warnings.Any(m => m.Contains("mismo nombre de fichero")) && same.Surfaces[1].FileName != same.Surfaces[0].FileName, "dos superficies con el mismo nombre de fichero: aviso y sufijo");
            bool e1 = false, e2 = false, e3 = false;
            try { CompareSampling.Sample(ax, new string[0], new ISurface[0], o, true); } catch (ArgumentException) { e1 = true; }
            try { CompareSampling.Sample(ax, new[] { "A" }, new ISurface[] { a, b }, o, true); } catch (ArgumentException) { e2 = true; }
            try { CompareSampling.Sample(null, new[] { "A" }, new ISurface[] { a }, o, true); } catch (ArgumentException) { e3 = true; }
            Check(e1 && e2 && e3, "errores: sin superficies, nombres que no cuadran y sin eje");
        }

        static Tin FlatTin042(string name, double x0, double x1, double z)
        {
            var t = VolTinPlane(x0, -20, x1 - x0, 40, (x, y) => z);
            t.Name = name; t.SourcePath = "";
            return t;
        }

        /// <summary>T2.2 (RF-3): línea de corte de un perfil rápido como eje auxiliar.</summary>
        static void TestCompareLine()
        {
            var a = CompareLine.FromPoints(0, 0, 30, 40);
            Check(a.Name == "Corte" && Math.Abs(a.StartPk) < 1e-12 && Math.Abs(a.EndPk - 50) < 1e-9 && a.Elements.Count == 1, "dos puntos: recta de 50 m desde el PK 0");
            var p = AxisQuery.PointAt(a, 25);
            Check(Math.Abs(p.X - 15) < 1e-9 && Math.Abs(p.Y - 20) < 1e-9, "el PK 25 está en la mitad");
            var arc = CompareLine.FromVertices(new[] { 0.0, 100 }, new[] { 0.0, 0 }, new[] { 1.0, 0 }, 0, "Arco");
            Check(arc.Name == "Arco" && Math.Abs(arc.EndPk - Math.PI * 50) < 1e-6, "un tramo con bulge 1 es una semicircunferencia de 157,08 m: " + arc.EndPk.ToString("0.000", CultureInfo.InvariantCulture));
            var dup = CompareLine.FromVertices(new[] { 0.0, 0, 10, 10 }, new[] { 0.0, 0, 0, 0 }, null, 1000);
            Check(Math.Abs(dup.StartPk - 1000) < 1e-12 && Math.Abs(dup.EndPk - 1010) < 1e-9, "vértices repetidos quitados y PK inicial 1000");
            var poly = CompareLine.FromVertices(new[] { 0.0, 10, 10 }, new[] { 0.0, 0, 10 }, null, 0);
            Check(poly.Elements.Count == 2 && Math.Abs(poly.EndPk - 20) < 1e-9, "polilínea de dos rectas: 20 m");
            bool e1 = false, e2 = false, e3 = false;
            try { CompareLine.FromPoints(5, 5, 5, 5); } catch (ArgumentException) { e1 = true; }
            try { CompareLine.FromVertices(new[] { 0.0 }, new[] { 0.0 }, null); } catch (ArgumentException) { e2 = true; }
            try { CompareLine.FromVertices(new[] { 0.0, double.NaN }, new[] { 0.0, 1 }, null); } catch (ArgumentException) { e3 = true; }
            Check(e1 && e2 && e3, "errores: puntos iguales, un solo vértice y vértice no válido");
        }

        /// <summary>T3.1 (RF-4, RF-5, RF-9): áreas y volúmenes entre una superficie de referencia y las demás.</summary>
        static void TestCompareAreas()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K042("Eje1.EJE")) && File.Exists(K042("topograficoInicial.SUP")) && File.Exists(K042("topograficoFinal.SUP")) && File.Exists(K042("topograficoFinal.TRA")))
            {
                var axis = AxisEje.Read(K042("Eje1.EJE")); axis.Name = "Eje1";
                var ini = SurfaceIO.Load(K042("topograficoInicial.SUP")); var fin = SurfaceIO.Load(K042("topograficoFinal.SUP"));
                var s = CompareSampling.Sample(axis, new[] { "Inicial", "Final" }, new ISurface[] { ini, fin }, O042(axis), true);
                var res = CompareAreas.Compute(s, 0, new CrossVolumeOptions());
                var oracle = CrossVolumeCalc.Run(TraFile.Read(K042("topograficoInicial.TRA")), TraFile.Read(K042("topograficoFinal.TRA")), new CrossVolumeOptions { Axis = axis });
                var r = res.Pairs[0].Result;
                Check(res.Pairs.Count == 1 && res.Pairs[0].Reference == "Inicial" && res.Pairs[0].Compared == "Final" && r.Rows.Count > 90, "un par Inicial→Final con " + r.Rows.Count + " filas");
                double dc = Math.Abs(r.TotalCut - oracle.TotalCut) / Math.Max(1, oracle.TotalCut), df = Math.Abs(r.TotalFill - oracle.TotalFill) / Math.Max(1, oracle.TotalFill);
                Check(dc < 0.005 && df < 0.005, "volúmenes frente a los de los .TRA de el programa de referencia (036) a 0,5 %: desmonte " + r.TotalCut.ToString("0.0", inv) + " frente a " + oracle.TotalCut.ToString("0.0", inv) + ", terraplén " + r.TotalFill.ToString("0.0", inv) + " frente a " + oracle.TotalFill.ToString("0.0", inv));
                // propiedades: referencia cambiada, desmonte y terraplén se intercambian
                var back = CompareAreas.Compute(s, 1, new CrossVolumeOptions());
                Check(Math.Abs(back.Pairs[0].Result.TotalCut - r.TotalFill) < 0.01 * Math.Max(1, r.TotalFill) && Math.Abs(back.Pairs[0].Result.TotalFill - r.TotalCut) < 0.01 * Math.Max(1, r.TotalCut), "con la otra referencia el desmonte y el terraplén se intercambian (1 %)");
                var tab = CompareTables.Table(res);
                Check(tab.Rows.Count == r.Rows.Count && tab.Columns.Count == 5 && tab.Columns[1].Header == "Final · Desmonte m²", "tabla por PK con 5 columnas");
            }
            // casos construidos: A plana a 10, B a 12 (terraplén), C a 7 (desmonte), anchura 10 m
            var ax = AxisBuilder.FromVertices(new[] { 0.0, 120 }, new[] { 0.0, 0 }, null, 0, false); ax.Name = "E";
            var a = FlatTin042("A", 0, 120, 10); var b = FlatTin042("B", 0, 120, 12); var c = FlatTin042("C", 0, 120, 7);
            var o = new CrossGenOptions { Left = 5, Right = 5, Ends = CrossEnds.Cut, Sampling = new CrossSamplerOptions { PkStart = 0, PkEnd = 100, Interval = 20, CurveInterval = 20, Singular = false } };
            var smp = CompareSampling.Sample(ax, new[] { "A", "B", "C" }, new ISurface[] { a, b, c }, o, true);
            var cr = CompareAreas.Compute(smp, 0, new CrossVolumeOptions());
            Check(cr.Pairs.Count == 2 && Math.Abs(cr.Pairs[0].Result.TotalFill - 2000) < 1e-6 && Math.Abs(cr.Pairs[0].Result.TotalCut) < 1e-6, "B 2 m por encima de A en 10 m de ancho y 100 m: 2000 m³ de terraplén");
            Check(Math.Abs(cr.Pairs[1].Result.TotalCut - 3000) < 1e-6 && Math.Abs(cr.Pairs[1].Result.TotalFill) < 1e-6, "C 3 m por debajo de A: 3000 m³ de desmonte");
            Check(Math.Abs(cr.Pairs[0].Result.Rows[0].SupFill - 20) < 1e-9 && Math.Abs(cr.Pairs[0].Result.Rows.Last().VolFill - 2000) < 1e-6, "20 m² por PK y 2000 m³ acumulados al final");
            var same = CompareAreas.Compute(CompareSampling.Sample(ax, new[] { "A", "A2" }, new ISurface[] { a, FlatTin042("A2", 0, 120, 10) }, o, true), 0, new CrossVolumeOptions());
            Check(Math.Abs(same.Pairs[0].Result.TotalCut) < 1e-9 && Math.Abs(same.Pairs[0].Result.TotalFill) < 1e-9, "dos superficies idénticas: nada que cubicar");
            var rev = CompareAreas.Compute(smp, 1, new CrossVolumeOptions());
            Check(Math.Abs(rev.Pairs[0].Result.TotalCut - 2000) < 1e-6 && Math.Abs(rev.Pairs[0].Result.TotalFill) < 1e-6, "con B como referencia, A es desmonte");
            var tot = CompareTables.Totals(cr);
            Check(tot.Rows.Count == 2 && (string)tot.Rows[0][0] == "B" && (string)tot.Rows[0][1] == "A" && Math.Abs((double)tot.Rows[0][4] + 2000) < 1e-6 && Math.Abs((double)tot.Rows[1][4] - 3000) < 1e-6, "totales: neto −2000 para B y 3000 para C");
            var csv = CompareTables.Csv(cr).Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(csv[0].StartsWith("P.K.;B · Desmonte m²;") && csv[1].StartsWith("0.000;") && csv.Any(l => l.StartsWith("Superficie;Contra;")) && csv.Any(l => l.StartsWith("C;A;3000")), "CSV con la tabla y los totales");
            bool e1 = false, e2 = false, e3 = false;
            try { CompareAreas.Compute(CompareSampling.Sample(ax, new[] { "A" }, new ISurface[] { a }, o, true), 0, null); } catch (ArgumentException) { e1 = true; }
            try { CompareAreas.Compute(smp, 5, null); } catch (ArgumentException) { e2 = true; }
            try { CompareTables.Table(new SurfaceComparison()); } catch (ArgumentException) { e3 = true; }
            Check(e1 && e2 && e3, "errores: una sola superficie, referencia inexistente y comparación vacía");
        }
    }
}
