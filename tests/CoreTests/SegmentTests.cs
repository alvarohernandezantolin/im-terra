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
                Check(seg.Find(SegmentComponentKind.Eje) != null && seg.Find(SegmentComponentKind.Rasante) != null, "Solera: eje y rasante");
            });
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
