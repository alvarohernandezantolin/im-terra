using System;
using System.IO;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del segmento de vial propio (spec 032a). En T0.2 están en rojo a propósito; cada bloque las pone en verde.</summary>
    static partial class Program
    {
        /// <summary>T1 (RF-1, RF-2): validación e ida y vuelta del .ITSEG.</summary>
        static void TestSegmentModel()
        {
            var s = new RoadSegment { Name = "Solera" };
            string why;
            Check(!s.IsValid(out why) && why.Contains("eje"), "sin eje no es válido");
            s.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Eje, RelativePath = "Solera.EJE", PkStart = 0, PkEnd = 358.332 });
            Check(!s.IsValid(out why) && why.Contains("longitudinal"), "sin longitudinal no es válido");
            s.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Longitudinal, RelativePath = "Solera.LON", PkStart = 0, PkEnd = 358.332 });
            Check(s.IsValid(out why), "con eje y longitudinal es válido");

            var back = SegmentText.Parse(SegmentText.ToText(s), "Solera.ITSEG");
            Check(back.Name == "Solera" && back.Components.Count == 2 && back.Find(SegmentComponentKind.Eje).RelativePath == "Solera.EJE", "ida y vuelta del .ITSEG");

            // Ida y vuelta completa: rutas con subcarpeta (siempre «/»), PK y fecha exactos; carpeta movida (RF-2, RNF-3)
            var full = new RoadSegment { Name = "Tramo 1" };
            var when = new DateTime(2026, 11, 24, 10, 30, 15, DateTimeKind.Utc);
            full.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Eje, RelativePath = @"sub\Solera.EJE", PkStart = 100.5, PkEnd = 200.125, SavedUtc = when });
            full.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Longitudinal, RelativePath = "sub/Solera.LON", PkStart = 100.5, PkEnd = 200.125, SavedUtc = when });
            full.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Seccion, RelativePath = "Solera.ITSEC", PkStart = 100.5, PkEnd = 200.125, SavedUtc = when });
            string text = SegmentText.ToText(full);
            Check(text.IndexOf('\\') < 0 && text.IndexOf(':') < 0,"el .ITSEG no lleva rutas absolutas ni barras invertidas");
            var b2 = SegmentText.Parse(text, "t.ITSEG");
            Check(b2.Name == "Tramo 1" && b2.Components.Count == 3, "tres componentes");
            Check(b2.Components[0].RelativePath == "sub/Solera.EJE" && b2.Components[0].PkStart == 100.5 && b2.Components[0].PkEnd == 200.125 && b2.Components[0].SavedUtc == when, "valores exactos");
            Check(b2.Find(SegmentComponentKind.Seccion).RelativePath == "Solera.ITSEC" && b2.Find(SegmentComponentKind.Rasante) == null, "sección y rasante ausente");
            Check(SegmentText.ToText(b2) == text, "escribir lo leído da el mismo texto");

            // Errores con su línea
            foreach (var bad in new[] { "segmento=X\r\nsin igual\r\n", "segmento=X\r\neje=a.EJE;0;1\r\n", "segmento=X\r\nxyz=a;0;1;0\r\n", "segmento=X\r\neje=a;abc;1;0\r\n" })
            {
                try { SegmentText.Parse(bad, "e.ITSEG"); throw new Exception("Comprobación fallida: debía fallar: " + bad); }
                catch (FormatException e) { Check(e.Message.Contains("línea 2"), "línea 2 en: " + e.Message); }
            }

            // Fichero real en disco
            string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "t.ITSEG");
                SegmentText.Write(f, full);
                Check(SegmentText.ToText(SegmentText.Read(f)) == text, "ida y vuelta en disco");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>T1.2 (RF-1, RF-2): sección tipo .ITSEC.</summary>
        static void TestSegmentSectionFile()
        {
            var s = TypicalSection.Solera();
            string t = SectionFile.ToText(s);
            var b = SectionFile.Parse(t);
            Check(SectionFile.ToText(b) == t, "ida y vuelta del .ITSEC");
            Check(b.Left.Count == s.Left.Count && b.Right.Count == s.Right.Count && b.FirmThickness == s.FirmThickness && b.Cut.Count == s.Cut.Count, "mismos valores");
            try { SectionFile.Parse("izquierda=C 2 -2 P\r\n"); throw new Exception("Comprobación fallida: falta derecha"); }
            catch (FormatException e) { Check(e.Message.Contains("derecha"), e.Message); }
            try { SectionFile.Parse("basura\r\n"); throw new Exception("Comprobación fallida: línea sin igual"); }
            catch (FormatException e) { Check(e.Message.Contains("Línea 1"), e.Message); }
        }

        /// <summary>T2.1 (RF-3): «Automático» con Solera.</summary>
        static void TestSegmentAuto()
        {
            RunRoadData(() =>
            {
                var seg = SegmentAuto.Build(Ex25("Ejemplo11"), "Solera");
                string why;
                Check(seg.IsValid(out why), "Solera es válido: " + why);
                foreach (var k in new[] { SegmentComponentKind.Eje, SegmentComponentKind.Longitudinal, SegmentComponentKind.Transversales, SegmentComponentKind.Rasante, SegmentComponentKind.Peraltes, SegmentComponentKind.Sobreanchos })
                    Check(seg.Find(k) != null, "Solera tiene " + k);
                Check(seg.Find(SegmentComponentKind.Seccion) == null, "Solera no tiene .ITSEC");
                var eje = seg.Find(SegmentComponentKind.Eje);
                Check(Math.Abs(eje.PkStart) < 1e-9 && Math.Abs(eje.PkEnd - 358.332) < 0.001, "PK del eje 0-358.332: " + eje.PkEnd);
                var ras = seg.Find(SegmentComponentKind.Rasante);
                Check(Math.Abs(ras.PkEnd - 358.333) < 1e-9, "PK de la rasante");
                Check(seg.Find(SegmentComponentKind.Peraltes).RelativePath.Equals("solera.PER", StringComparison.OrdinalIgnoreCase), "nombre del .PER sin distinguir mayúsculas");
                var back = SegmentText.Parse(SegmentText.ToText(seg), "Solera.ITSEG");
                Check(back.Components.Count == seg.Components.Count, "el segmento automático se guarda y se lee");
            });
            // Carpeta inexistente y vacía
            try { SegmentAuto.Build(Path.Combine(Path.GetTempPath(), "no_existe_" + Guid.NewGuid().ToString("N")), "X"); throw new Exception("Comprobación fallida: carpeta inexistente"); }
            catch (DirectoryNotFoundException) { }
            string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string why2;
                var empty = SegmentAuto.Build(dir, "Nada");
                Check(empty.Components.Count == 0 && !empty.IsValid(out why2), "carpeta sin ficheros: segmento vacío e inválido");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>T2.2 (RF-4): informe por rango de PK sobre Solera.</summary>
        static void TestSegmentReport()
        {
            RunRoadData(() =>
            {
                string folder = Ex25("Ejemplo11");
                var seg = SegmentAuto.Build(folder, "Solera");
                var t = SegmentReport.Build(seg, folder, new SegmentReportOptions { PkStart = 0, PkEnd = 100, Interval = 10, Singular = true });
                Check(t.Columns.Count == 11, "11 columnas");
                // Intervalo cada 10 m (11 filas) más los singulares del eje, la rasante y el peralte dentro de [0, 100]
                var pks = new System.Collections.Generic.List<double>();
                foreach (var r in t.Rows) pks.Add(Convert.ToDouble(r[0]));
                Check(Math.Abs(pks[0]) < 1e-9 && Math.Abs(pks[pks.Count - 1] - 100) < 1e-9, "extremos 0 y 100");
                for (int i = 1; i < pks.Count; i++) Check(pks[i] > pks[i - 1], "PK crecientes sin repetidos");
                Check(pks.Exists(p => Math.Abs(p - 19.458) < 0.001) && pks.Exists(p => Math.Abs(p - 21.027) < 0.001) && pks.Exists(p => Math.Abs(p - 51.349) < 0.001), "singulares: 19.458, 21.027 y 51.349");
                // PK 0: cota de la rasante y posición del eje
                var r0 = t.Rows[0];
                Check(Math.Abs(Convert.ToDouble(r0[1]) - 468415.70081285) < 1e-3 && Math.Abs(Convert.ToDouble(r0[2]) - 4169237.55121388) < 1e-3, "posición en el PK 0");
                Check(Math.Abs(Convert.ToDouble(r0[5]) - 1234.047) < 1e-6, "cota de la rasante en el PK 0");
                // Solo intervalo, sin singulares
                var t2 = SegmentReport.Build(seg, folder, new SegmentReportOptions { PkStart = 0, PkEnd = 100, Interval = 25, Singular = false });
                Check(t2.Rows.Count == 5, "0, 25, 50, 75, 100: " + t2.Rows.Count);
                // Texto y CSV con el formato de la 009
                Check(ListingText.Render(t, false).Contains("Informe del segmento Solera") && ListingCsv.ToText(t, FieldSeparator.PuntoYComa, true, true).Split('\n').Length > 12, "texto y CSV");
            });
            // Sin eje: mensaje de el programa de referencia
            try { SegmentReport.Build(new RoadSegment { Name = "X" }, ".", new SegmentReportOptions { PkStart = 0, PkEnd = 1 }); throw new Exception("Comprobación fallida: sin eje"); }
            catch (InvalidOperationException e) { Check(e.Message == "Para generar el informe debe importar el Eje en el Vial/Segmento", e.Message); }
        }

        /// <summary>T3 (RF-5): sin rasante da aviso; sin eje da error.</summary>
        static void TestSegmentVerify()
        {
            var s = new RoadSegment { Name = "X" };
            var issues = new System.Collections.Generic.List<SegmentIssue>();
            Check(SegmentVerify.Check(s, ".", issues) == SegmentState.NoGenerado && issues.Count > 0, "segmento vacío: no generado con errores");
            Check(issues.Exists(i => i.Code == "SEG001" && i.IsError) && issues.Exists(i => i.Code == "SEG002" && i.IsError), "vacío: sin eje (SEG001) y sin longitudinal (SEG002)");

            RunRoadData(() =>
            {
                string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string ext in new[] { ".EJE", ".LON", ".TRA", ".RAS", ".PER", ".SOB" })
                        File.Copy(Ex25(@"Ejemplo11\Solera" + ext), Path.Combine(dir, "Solera" + ext));
                    var seg = SegmentAuto.Build(dir, "Solera");

                    // Solera tal cual: sin errores; solo el aviso de que no tiene sección tipo propia
                    var ok = new System.Collections.Generic.List<SegmentIssue>();
                    var st = SegmentVerify.Check(seg, dir, ok);
                    Check(st == SegmentState.GeneradoConAvisos && ok.Count == 1 && ok[0].Code == "SEG026" && !ok[0].IsError, "Solera: solo SEG026: " + string.Join("; ", ok));

                    // Con una sección .ITSEC: sin ningún aviso
                    SectionFile.Write(Path.Combine(dir, "Solera.ITSEC"), TypicalSection.Solera());
                    var seg2 = SegmentAuto.Build(dir, "Solera");
                    var ok2 = new System.Collections.Generic.List<SegmentIssue>();
                    Check(SegmentVerify.Check(seg2, dir, ok2) == SegmentState.GeneradoSinErrores && ok2.Count == 0, "Solera con sección: generado sin errores: " + string.Join("; ", ok2));

                    // Sin rasante: aviso SEG020
                    var noRas = SegmentAuto.Build(dir, "Solera");
                    noRas.Components.RemoveAll(c => c.Kind == SegmentComponentKind.Rasante);
                    var i1 = new System.Collections.Generic.List<SegmentIssue>();
                    Check(SegmentVerify.Check(noRas, dir, i1) == SegmentState.GeneradoConAvisos && i1.Exists(i => i.Code == "SEG020" && !i.IsError), "sin rasante: SEG020");

                    // Rasante que termina antes del eje (PK 200): error SEG021 con el rango que falta
                    File.WriteAllText(Path.Combine(dir, "Solera.RAS"), "     0.000000 1234.047000     0.000    0.000    0.000 P\r\n   200.000000 1234.500000     0.000    0.000    0.000 P\r\n");
                    var i2 = new System.Collections.Generic.List<SegmentIssue>();
                    Check(SegmentVerify.Check(SegmentAuto.Build(dir, "Solera"), dir, i2) == SegmentState.NoGenerado, "rasante corta: no generado");
                    var e21 = i2.Find(i => i.Code == "SEG021");
                    Check(e21 != null && e21.IsError && Math.Abs(e21.PkStart - 200) < 1e-9 && Math.Abs(e21.PkEnd - 358.332) < 0.001, "SEG021 de 200 a 358.332");

                    // Fichero que falta tras guardar el segmento: error SEG010; y más nuevo que la fecha guardada: aviso SEG011
                    File.WriteAllText(Path.Combine(dir, "Solera.RAS"), File.ReadAllText(Ex25(@"Ejemplo11\Solera.RAS")));
                    var seg3 = SegmentAuto.Build(dir, "Solera");
                    File.SetLastWriteTimeUtc(Path.Combine(dir, "Solera.PER"), DateTime.UtcNow.AddMinutes(5));
                    File.Delete(Path.Combine(dir, "Solera.SOB"));
                    var i3 = new System.Collections.Generic.List<SegmentIssue>();
                    Check(SegmentVerify.Check(seg3, dir, i3) == SegmentState.NoGenerado, "falta un fichero: no generado");
                    Check(i3.Exists(i => i.Code == "SEG010" && i.IsError) && i3.Exists(i => i.Code == "SEG011" && !i.IsError), "SEG010 y SEG011");

                    // Fichero ilegible: SEG012
                    File.WriteAllText(Path.Combine(dir, "Solera.EJE"), "");
                    var i4 = new System.Collections.Generic.List<SegmentIssue>();
                    Check(SegmentVerify.Check(seg3, dir, i4) == SegmentState.NoGenerado && i4.Exists(i => i.Code == "SEG012" && i.IsError), "eje vacío: SEG012");
                }
                finally { Directory.Delete(dir, true); }
            });
        }

        /// <summary>T4 (RF-6): extraer un tramo conserva PK y cotas; extraer dos tramos y unirlos reproduce el original.</summary>
        static void TestSegmentExtract()
        {
            // Rasante sintética con acuerdos: V0 0/100, V1 100/102 con Kv 1000, V2 200/99 con Kv 800, V3 300/101
            var g = new GradeLine();
            g.Vertices.Add(new GradeVertex(0, 100));
            g.Vertices.Add(new GradeVertex(100, 102) { Curve = GradeCurve.Parabolic, Parameter = 1000 });
            g.Vertices.Add(new GradeVertex(200, 99) { Curve = GradeCurve.Parabolic, Parameter = 800 });
            g.Vertices.Add(new GradeVertex(300, 101));
            GradeCurves.Refresh(g, 1); GradeCurves.Refresh(g, 2);
            Check(g.Vertices[1].Tangent > 0 && g.Vertices[2].Tangent > 0, "los acuerdos tienen tangente");
            // Cortes: sobre recta, dentro de un acuerdo, en ambos extremos dentro del mismo acuerdo y partiendo dos acuerdos
            var cuts = new[] { new[] { 20.0, 80.0 }, new[] { 50.0, 105.0 }, new[] { 98.0, 103.0 }, new[] { 105.0, 195.0 }, new[] { 90.0, 215.0 }, new[] { 0.0, 300.0 }, new[] { 150.0, 300.0 } };
            foreach (var c in cuts)
            {
                var cut = SegmentExtract.CutGrade(g, c[0], c[1]);
                Check(Math.Abs(cut.StartPk - c[0]) < 1e-9 && Math.Abs(cut.EndPk - c[1]) < 1e-9, "PK originales conservados en [" + c[0] + ", " + c[1] + "]");
                for (double pk = c[0]; pk <= c[1] + 1e-9; pk += (c[1] - c[0]) / 200)
                {
                    double p = Math.Min(pk, c[1]);
                    double z0 = GradeQuery.ElevationAt(g, p), z1 = GradeQuery.ElevationAt(cut, p);
                    Check(Math.Abs(z0 - z1) < 1e-9, "cota igual en el PK " + p.ToString("0.###") + " del tramo [" + c[0] + ", " + c[1] + "]: " + z0 + " frente a " + z1);
                }
            }
            // Extraer y unir: [0, 150] y [150, 300] reproducen la rasante original
            var a = SegmentExtract.CutGrade(g, 0, 150); var b = SegmentExtract.CutGrade(g, 150, 300);
            for (double pk = 0; pk <= 300; pk += 0.5)
            {
                double z = GradeQuery.ElevationAt(pk <= 150 ? a : b, pk);
                Check(Math.Abs(z - GradeQuery.ElevationAt(g, pk)) < 0.001, "unión a 1 mm en el PK " + pk);
            }
            try { SegmentExtract.CutGrade(g, 100, 100); throw new Exception("Comprobación fallida: PK iguales"); } catch (ArgumentException) { }
            try { SegmentExtract.CutGrade(g, -5, 100); throw new Exception("Comprobación fallida: fuera de rango"); } catch (ArgumentException) { }

            // Longitudinal: extremos interpolados
            var pts = new System.Collections.Generic.List<LonPoint> { new LonPoint { Pk = 0, Elevation = 10 }, new LonPoint { Pk = 10, Elevation = 20 }, new LonPoint { Pk = 20, Elevation = 20 } };
            var lc = SegmentExtract.CutLon(pts, 5, 15);
            Check(lc.Count == 3 && lc[0].Pk == 5 && Math.Abs(lc[0].Elevation - 15) < 1e-9 && lc[1].Pk == 10 && lc[2].Pk == 15 && Math.Abs(lc[2].Elevation - 20) < 1e-9, "longitudinal 5-15");

            RunRoadData(() =>
            {
                string folder = Ex25("Ejemplo11");
                string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
                string src = Path.Combine(dir, "origen"), outDir = Path.Combine(dir, "salida");
                Directory.CreateDirectory(src); Directory.CreateDirectory(outDir);
                try
                {
                    foreach (string ext in new[] { ".EJE", ".LON", ".TRA", ".RAS", ".PER", ".SOB" }) File.Copy(Ex25(@"Ejemplo11\Solera" + ext), Path.Combine(src, "Solera" + ext));
                    SectionFile.Write(Path.Combine(src, "Solera.ITSEC"), TypicalSection.Solera());
                    var seg = SegmentAuto.Build(src, "Solera");
                    var ext1 = SegmentExtract.Extract(seg, src, 100, 200, outDir, "Solera_100_200");

                    Check(File.Exists(Path.Combine(outDir, "Solera_100_200.ITSEG")) && File.Exists(Path.Combine(outDir, "Solera_100_200", "Solera_100_200.RAS")), "ficheros en la subcarpeta");
                    Check(ext1.Find(SegmentComponentKind.Eje).RelativePath == "Solera_100_200/Solera_100_200.EJE", "ruta relativa con subcarpeta");
                    string itseg = File.ReadAllText(Path.Combine(outDir, "Solera_100_200.ITSEG"));
                    Check(itseg.IndexOf(':') < 0 && itseg.IndexOf('\\') < 0, "el .ITSEG extraído no tiene rutas absolutas (el programa de referencia sí, §38)");
                    var back = SegmentText.Read(Path.Combine(outDir, "Solera_100_200.ITSEG"));
                    Check(Math.Abs(back.Find(SegmentComponentKind.Eje).PkStart - 100) < 1e-6 && Math.Abs(back.Find(SegmentComponentKind.Eje).PkEnd - 200) < 1e-6, "PK 100-200 conservados (D-3)");

                    // Mismo resultado que el original en el tramo: eje, rasante y peralte
                    var dOr = SegmentFiles.Load(seg, src);
                    var dEx = SegmentFiles.Load(back, outDir);
                    for (double pk = 100; pk <= 200; pk += 2.5)
                    {
                        var p0 = AxisQuery.PointAt(dOr.Axis, pk); var p1 = AxisQuery.PointAt(dEx.Axis, pk);
                        Check(Math.Abs(p0.X - p1.X) < 1e-6 && Math.Abs(p0.Y - p1.Y) < 1e-6, "eje igual en el PK " + pk);
                        Check(Math.Abs(GradeQuery.ElevationAt(dOr.Grade, pk) - GradeQuery.ElevationAt(dEx.Grade, pk)) < 0.001, "rasante igual a 1 mm en el PK " + pk + ": " + GradeQuery.ElevationAt(dOr.Grade, pk) + " frente a " + GradeQuery.ElevationAt(dEx.Grade, pk));
                        var s0 = new SectionParameters { Per = dOr.Per, Sob = dOr.Sob }; var s1 = new SectionParameters { Per = dEx.Per, Sob = dEx.Sob };
                        Check(Math.Abs(s0.LeftPercent(pk) - s1.LeftPercent(pk)) < 0.002 && Math.Abs(s0.RightWidening(pk) - s1.RightWidening(pk)) < 0.002 /* .PER y .SOB guardan 3 decimales */, "peralte y sobreancho iguales en el PK " + pk + ": " + s0.LeftPercent(pk) + "/" + s1.LeftPercent(pk) + " " + s0.RightWidening(pk) + "/" + s1.RightWidening(pk));
                    }
                    foreach (var p in dEx.Tra.Profiles) Check(p.Pk >= 100 - 1e-9 && p.Pk <= 200 + 1e-9, "transversal dentro del tramo: " + p.Pk);
                    Check(dEx.Tra.Profiles.Count > 10, "transversales conservadas");
                    Check(dEx.Lon.Points[0].Pk == 100 && dEx.Lon.Points[dEx.Lon.Points.Count - 1].Pk == 200, "la longitudinal empieza y acaba en 100 y 200");
                    Check(dEx.Section != null, "la sección se copia");

                    // El segmento extraído verifica sin errores
                    var issues = new System.Collections.Generic.List<SegmentIssue>();
                    var st = SegmentVerify.Check(back, outDir, issues);
                    Check(st != SegmentState.NoGenerado, "el extraído verifica: " + string.Join("; ", issues));

                    // Errores
                    try { SegmentExtract.Extract(seg, src, 200, 100, outDir, "x"); throw new Exception("Comprobación fallida: PK invertidos"); } catch (ArgumentException e) { Check(e.Message.Contains("inicial"), e.Message); }
                    try { SegmentExtract.Extract(seg, src, 100, 400, outDir, "x"); throw new Exception("Comprobación fallida: fuera del eje"); } catch (ArgumentException e) { Check(e.Message.Contains("sale del eje"), e.Message); }
                    try { SegmentExtract.Extract(seg, src, 100, 200, outDir, ""); throw new Exception("Comprobación fallida: sin nombre"); } catch (ArgumentException) { }
                }
                finally { Directory.Delete(dir, true); }
            });
        }

        /// <summary>T5.1 y T5.2 (RF-7): segmento → polilínea 3D (oráculo de Solera, §38 y §40) y polilínea 3D → segmento.</summary>
        static void TestSegmentPolyline()
        {
            RunRoadData(() =>
            {
                string folder = Ex25("Ejemplo11");
                var seg = SegmentAuto.Build(folder, "Solera");
                var v = SegmentPolyline.ToVertices(seg, folder, 0.5);
                // §38: longitud 358,331 m, extremos y número de vértices (el programa de referencia: 533; la regla exacta no se dedujo, §40)
                double len = 0;
                for (int i = 1; i < v.Count; i++) len += Math.Sqrt((v[i][0] - v[i - 1][0]) * (v[i][0] - v[i - 1][0]) + (v[i][1] - v[i - 1][1]) * (v[i][1] - v[i - 1][1]));
                Check(Math.Abs(len - 358.331) < 0.002, "longitud en planta 358,331 m: " + len);
                Check(Math.Abs(v[0][0] - 468415.701) < 0.001 && Math.Abs(v[0][1] - 4169237.551) < 0.001 && Math.Abs(v[0][2] - 1234.047) < 0.001, "extremo inicial");
                var e = v[v.Count - 1];
                Check(Math.Abs(e[0] - 468588.321) < 0.001 && Math.Abs(e[1] - 4169534.538) < 0.001 && Math.Abs(e[2] - 1234.651) < 0.001, "extremo final: " + e[0] + " " + e[1] + " " + e[2]);
                Check(v.Count >= 400 && v.Count <= 700, "número de vértices próximo a los 533 de el programa de referencia: " + v.Count);
                for (int i = 1; i < v.Count; i++) Check(v[i][0] != v[i - 1][0] || v[i][1] != v[i - 1][1], "sin vértices repetidos");

                // Pendientes rotuladas por el programa de referencia en Solera (§38): las seis, en orden inverso al del listado
                var sl = SegmentPolyline.Slopes(SegmentFiles.Load(seg, folder).Grade);
                var oracle = new[] { 0.824, -1.419, 3.304, -0.633, 1.497, -1.101 }; // en §38 van de la última a la primera
                Check(sl.Count == 6, "seis pendientes");
                for (int i = 0; i < 6; i++) Check(Math.Abs(sl[i] - oracle[i]) < 0.0006, "pendiente " + (i + 1) + ": " + sl[i].ToString("0.0000") + " frente a " + oracle[i]);

                // Con un intervalo mayor hay menos vértices; con uno menor, más
                Check(SegmentPolyline.ToVertices(seg, folder, 2).Count < v.Count && SegmentPolyline.ToVertices(seg, folder, 0.25).Count > v.Count, "el intervalo cambia el número de vértices");
                try { SegmentPolyline.ToVertices(seg, folder, 0); throw new Exception("Comprobación fallida: intervalo cero"); } catch (ArgumentException) { }

                // Polilínea → segmento → vértices (ida y vuelta)
                string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
                try
                {
                    var s2 = SegmentPolyline.FromVertices(v, "Polilinea", dir, 0);
                    string why;
                    Check(s2.IsValid(out why) && s2.Find(SegmentComponentKind.Eje) != null && s2.Find(SegmentComponentKind.Longitudinal) != null, "segmento con eje y longitudinal: " + why);
                    var d2 = SegmentFiles.Load(s2, dir);
                    Check(Math.Abs(d2.Axis.Length - len) < 0.002, "longitud del eje igual a la de la polilínea: " + d2.Axis.Length);
                    Check(d2.Lon.Points.Count == v.Count && Math.Abs(d2.Lon.Points[d2.Lon.Points.Count - 1].Elevation - e[2]) < 0.001, "la longitudinal tiene la Z de cada vértice");
                    for (int i = 0; i < v.Count; i += 37)
                    {
                        var p = AxisQuery.PointAt(d2.Axis, d2.Lon.Points[i].Pk);
                        Check(Math.Abs(p.X - v[i][0]) < 0.002 && Math.Abs(p.Y - v[i][1]) < 0.002, "el eje pasa por el vértice " + i);
                    }
                    // Vértices duplicados se unen; menos de dos vértices distintos es un error
                    var dup = new System.Collections.Generic.List<double[]> { new[] { 0.0, 0, 5 }, new[] { 0.0, 0, 6 }, new[] { 10.0, 0, 7 } };
                    var s3 = SegmentPolyline.FromVertices(dup, "Dup", dir, 100);
                    var d3 = SegmentFiles.Load(s3, dir);
                    Check(d3.Lon.Points.Count == 2 && d3.Lon.Points[0].Pk == 100 && Math.Abs(d3.Lon.Points[1].Pk - 110) < 1e-9 && d3.Lon.Points[0].Elevation == 5, "duplicado unido y PK inicial 100");
                    try { SegmentPolyline.FromVertices(new System.Collections.Generic.List<double[]> { new[] { 1.0, 1, 1 }, new[] { 1.0, 1, 2 } }, "Mal", dir, 0); throw new Exception("Comprobación fallida: vértices coincidentes"); } catch (ArgumentException) { }
                    try { SegmentPolyline.FromVertices(new System.Collections.Generic.List<double[]> { new[] { 1.0, 1, 1 } }, "Mal", dir, 0); throw new Exception("Comprobación fallida: un vértice"); } catch (ArgumentException) { }
                    try { SegmentPolyline.FromVertices(dup, "a/b", dir, 0); throw new Exception("Comprobación fallida: nombre no válido"); } catch (ArgumentException) { }
                }
                finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            });
        }

        /// <summary>T5.3 (RF-8): segmento a partir de un eje y puntos, con resultado analítico sobre un eje recto.</summary>
        static void TestSegmentFromPoints()
        {
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 100.0 }, new[] { 0.0, 0.0 }, null, 0, false); // eje hacia el Este, PK = x
            var pts = new System.Collections.Generic.List<double[]>();
            for (int x = 0; x <= 100; x += 10) { pts.Add(new[] { (double)x, 0.5, 10 + 0.02 * x }); pts.Add(new[] { (double)x, -0.5, 10 + 0.02 * x }); }
            pts.Add(new[] { 55.0, 20.0, 999.0 });   // fuera de la franja
            pts.Add(new[] { 150.0, 0.0, 999.0 });   // más allá del final del eje
            int used;
            var g = SegmentFromPoints.Grade(axis, pts, 2, 1, out used);
            Check(used == 22 && g.Vertices.Count == 11, "22 puntos en la franja y 11 vértices (los pares se promedian): " + used + "/" + g.Vertices.Count);
            for (int i = 0; i < g.Vertices.Count; i++) Check(Math.Abs(g.Vertices[i].Pk - 10 * i) < 1e-9 && Math.Abs(g.Vertices[i].Elevation - (10 + 0.02 * 10 * i)) < 1e-9, "vértice " + i);
            Check(Math.Abs(GradeQuery.SlopeAt(g, 50) - 0.02) < 1e-9, "pendiente del 2 %");
            // Sin separación mínima cada punto es un vértice (los pares con el mismo PK se unen igualmente)
            var g0 = SegmentFromPoints.Grade(axis, pts, 2, 0, out used);
            Check(g0.Vertices.Count == 11, "mismo número con separación 0: " + g0.Vertices.Count);
            // Una franja más estrecha deja fuera todos
            try { SegmentFromPoints.Grade(axis, pts, 0.1, 1, out used); throw new Exception("Comprobación fallida: franja estrecha"); } catch (ArgumentException e) { Check(e.Message.Contains("menos de dos"), e.Message); }
            try { SegmentFromPoints.Grade(axis, pts, 0, 1, out used); throw new Exception("Comprobación fallida: franja cero"); } catch (ArgumentException) { }

            string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
            try
            {
                var seg = SegmentFromPoints.Write(axis, g, "Puntos", dir);
                string why;
                Check(seg.IsValid(out why) && seg.Find(SegmentComponentKind.Rasante) != null, "segmento válido con rasante: " + why);
                var d = SegmentFiles.Load(seg, dir);
                Check(Math.Abs(GradeQuery.ElevationAt(d.Grade, 55) - 11.1) < 0.001 && d.Lon.Points.Count == 11, "se escribe y se lee");
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        /// <summary>T6.1 (RF-2, RF-11): segmento desde ficheros sueltos con rutas relativas (incluso a otra carpeta).</summary>
        static void TestSegmentFromFiles()
        {
            Check(SegmentFiles.Relative(@"C:\a\b", @"C:\a\b\x.EJE") == "x.EJE", "mismo nivel");
            Check(SegmentFiles.Relative(@"C:\a\b", @"C:\a\b\sub\x.EJE") == "sub/x.EJE", "subcarpeta");
            Check(SegmentFiles.Relative(@"C:\a\b", @"C:\a\c\x.EJE") == "../c/x.EJE", "carpeta hermana");
            Check(SegmentFiles.Relative(@"C:\a\b", @"C:\a\c con espacio\ñ.EJE") == "../c con espacio/ñ.EJE", "espacios y eñe");
            RunRoadData(() =>
            {
                string src = Ex25("Ejemplo11");
                string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    var files = new System.Collections.Generic.Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(src, "Solera.EJE") }, { SegmentComponentKind.Longitudinal, Path.Combine(src, "Solera.LON") },
                        { SegmentComponentKind.Rasante, Path.Combine(src, "Solera.RAS") }, { SegmentComponentKind.Peraltes, "" }
                    };
                    var seg = SegmentFiles.FromFiles("Mio", dir, files);
                    string why;
                    Check(seg.IsValid(out why) && seg.Components.Count == 3, "tres componentes (el vacío se omite)");
                    Check(seg.Find(SegmentComponentKind.Eje).RelativePath.StartsWith("../") && seg.Find(SegmentComponentKind.Eje).RelativePath.EndsWith("Solera.EJE"), "ruta relativa hacia el origen: " + seg.Find(SegmentComponentKind.Eje).RelativePath);
                    Check(Math.Abs(seg.Find(SegmentComponentKind.Eje).PkEnd - 358.332) < 0.001, "rango del eje");
                    // Se puede guardar y verificar desde esa carpeta
                    string f = Path.Combine(dir, "Mio.ITSEG");
                    SegmentText.Write(f, seg);
                    var back = SegmentText.Read(f);
                    var issues = new System.Collections.Generic.List<SegmentIssue>();
                    Check(SegmentVerify.Check(back, dir, issues) != SegmentState.NoGenerado, "verifica sin errores: " + string.Join("; ", issues));
                    files[SegmentComponentKind.Peraltes] = Path.Combine(src, "no_existe.PER");
                    try { SegmentFiles.FromFiles("Mio", dir, files); throw new Exception("Comprobación fallida: fichero inexistente"); } catch (FileNotFoundException) { }
                }
                finally { Directory.Delete(dir, true); }
            });
        }

        /// <summary>T3.2 (RNF-2): un segmento de 5 km con 5 000 transversales se carga y verifica en ≤ 2 s.</summary>
        static void TestSegmentPerformance()
        {
            string dir = Path.Combine(Path.GetTempPath(), "itseg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                File.WriteAllText(Path.Combine(dir, "Largo.EJE"),
                    string.Format(inv, "{0,16:0.00000000} {1,16:0.00000000} {2,16:0.00000000} {3,16:0.00000000} {4,16:0.00000000} {5,16:0.00000000}\r\n", 0.0, 1000.0, 2000.0, 100.0, 0.0, 0.0)
                    + string.Format(inv, "{0,16:0.00000000} {1,16:0.00000000} {2,16:0.00000000} {3,16:0.00000000} {4,16:0.00000000} {5,16:0.00000000}\r\n", 5000.0, 6000.0, 2000.0, 100.0, 0.0, 0.0));
                var lon = new System.Text.StringBuilder();
                var ras = new System.Text.StringBuilder();
                var tra = new System.Text.StringBuilder();
                for (int i = 0; i <= 5000; i++)
                {
                    lon.AppendFormat(inv, "{0,9:0.000} {1,9:0.000} REF\r\n", (double)i, 100 + i * 0.01);
                    tra.AppendFormat(inv, "{0,8:0.000} {1,8:0.000} {2,8:0.000} REF\r\n", (double)i, -3.0, 100 + i * 0.01);
                    tra.AppendFormat(inv, "{0,8:0.000} {1,8:0.000} {2,8:0.000} REF\r\n", (double)i, 3.0, 100 + i * 0.01);
                }
                for (int i = 0; i <= 5000; i += 500) ras.AppendFormat(inv, "{0,12:0.000000} {1,12:0.000000} {2,9:0.000} {3,9:0.000} {4,9:0.000} P\r\n", (double)i, 100 + i * 0.01, 0.0, 0.0, 0.0);
                File.WriteAllText(Path.Combine(dir, "Largo.LON"), lon.ToString());
                File.WriteAllText(Path.Combine(dir, "Largo.RAS"), ras.ToString());
                File.WriteAllText(Path.Combine(dir, "Largo.TRA"), tra.ToString());
                var seg = SegmentAuto.Build(dir, "Largo");
                var issues = new System.Collections.Generic.List<SegmentIssue>();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var seg2 = SegmentText.Parse(SegmentText.ToText(SegmentAuto.Build(dir, "Largo")), "Largo.ITSEG");
                var st = SegmentVerify.Check(seg2, dir, issues);
                sw.Stop();
                Check(Math.Abs(seg.Find(SegmentComponentKind.Transversales).PkEnd - 5000) < 1e-9, "5 000 transversales leídas");
                Check(st != SegmentState.NoGenerado, "el segmento largo no tiene errores: " + string.Join("; ", issues));
                Check(sw.ElapsedMilliseconds <= 2000, "RNF-2: " + sw.ElapsedMilliseconds + " ms");
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
