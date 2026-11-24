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
        }
    }
}
