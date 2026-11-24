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
