using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 038: mediciones de áreas (Listado de Áreas y Mediciones de Plataforma, de Transversales y de Taludes).
    static partial class Program
    {
        static TypicalSection AreasBaseSection()
        {
            var s = new TypicalSection();
            s.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
            s.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
            return s;
        }

        /// <summary>T1.2 (RF-2): cuneta en el solver, solo en desmonte; sin cuneta el resultado no cambia.</summary>
        static void TestAreasSolverDitch()
        {
            var s = AreasBaseSection();
            foreach (var v in s.Left.Concat(s.Right)) { v.SlopePercent = 0; v.Superelevated = false; }
            // terreno plano a 102 (desmonte): pie de firme y talud calculados a mano (firme 0,4, talud de firme 1,5, subrasante 4 %, talud de desmonte 0,5 x/y)
            var plain = SectionSolver.Solve(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60), false);
            double t = (100 - (100 - 0.4 - 0.04 * 3.5)) / (1 - 0.04 * 1.5), up = 3.5 + 1.5 * t, zp = 100 - t;
            var pie = plain.Points.Last(p => p.Code == "80");
            Check(Math.Abs(pie.Offset - up) < 1e-6 && Math.Abs(pie.Elevation - zp) < 1e-6, "pie de firme sin cuneta");
            var end0 = plain.Points[plain.Points.Count - 1];
            Check(end0.Code == "139" && Math.Abs(end0.Offset - (up + (102 - zp) * 0.5)) < 1e-6, "talud de desmonte sin cuneta desde el pie");
            Check(plain.Points.All(p => p.Code != "150"), "sin cuneta no hay puntos 150");

            s.DitchRight.Add(new DitchPoint(0.8, -0.5)); s.DitchRight.Add(new DitchPoint(1.8, 0.1));
            var res = SectionSolver.Solve(s, 0, 100, 0, 0, 0, 0, SecFlat(102, 60), false);
            var d = res.Points.Where(p => p.Code == "150").ToList();
            Check(d.Count == 2 && Math.Abs(d[0].Offset - (up + 0.8)) < 1e-6 && Math.Abs(d[0].Elevation - (zp - 0.5)) < 1e-6 && Math.Abs(d[1].Offset - (up + 1.8)) < 1e-6 && Math.Abs(d[1].Elevation - (zp + 0.1)) < 1e-6, "dos vértices de cuneta a la derecha desde el pie");
            var end = res.Points[res.Points.Count - 1];
            double su = up + 1.8, sz = zp + 0.1;
            Check(end.Code == "139" && Math.Abs(end.Offset - (su + (102 - sz) * 0.5)) < 1e-6 && Math.Abs(end.Elevation - 102) < 1e-6, "el talud arranca del borde exterior de la cuneta");
            var left = res.Points.First();
            Check(left.Code == "139" && Math.Abs(left.Offset + (up + (102 - zp) * 0.5)) < 1e-6, "el lado izquierdo, sin cuneta, no cambia");
            // en terraplén la cuneta no se inserta
            var fill = SectionSolver.Solve(s, 0, 100, 0, 0, 0, 0, SecFlat(95, 60), false);
            Check(fill.Points.All(p => p.Code != "150") && fill.Points[fill.Points.Count - 1].Code == "119", "en terraplén no hay cuneta");
        }

        /// <summary>T1.1 (RF-2): cuneta, geología, tierra vegetal y muro en la sección tipo y en el .ITSEC.</summary>
        static void TestAreasSectionFile()
        {
            var s = AreasBaseSection();
            Check(s.DitchLeft.Count == 0 && s.DitchRight.Count == 0 && s.EarthThickness == 0 && s.TransitThickness == 0 && s.TopsoilThickness == 0 && s.WallLeft == 0 && s.WallRight == 0, "por defecto no hay cuneta, geología, tierra vegetal ni muro");
            string plain = SectionFile.ToText(s);
            Check(!plain.Contains("cuneta") && !plain.Contains("geologia") && !plain.Contains("tierra_vegetal") && !plain.Contains("muro"), "una sección sin esos datos se escribe igual que antes");
            Check(SectionFile.ToText(SectionFile.Parse(plain)) == plain, "un .ITSEC anterior sale idéntico");

            s.DitchLeft.Add(new DitchPoint(0.8135, -0.6325)); s.DitchLeft.Add(new DitchPoint(1.8079, 0.1807));
            s.EarthThickness = 0.5; s.TransitThickness = 1.25; s.TopsoilThickness = 0.3; s.WallRight = 2;
            string text = SectionFile.ToText(s);
            Check(text.Contains("cuneta_izquierda=0.8135:-0.6325;1.8079:0.1807") && !text.Contains("cuneta_derecha"), "la cuneta se escribe «dx:dz» separada por «;»");
            Check(text.Contains("geologia=tierra:0.5;transito:1.25") && text.Contains("tierra_vegetal=0.3") && text.Contains("muro_derecha=2") && !text.Contains("muro_izquierda"), "geología, tierra vegetal y muro");
            var back = SectionFile.Parse(text);
            Check(back.DitchLeft.Count == 2 && Math.Abs(back.DitchLeft[1].Dx - 1.8079) < 1e-9 && Math.Abs(back.DitchLeft[1].Dz - 0.1807) < 1e-9 && back.DitchRight.Count == 0, "la cuneta vuelve igual");
            Check(back.EarthThickness == 0.5 && back.TransitThickness == 1.25 && back.TopsoilThickness == 0.3 && back.WallLeft == 0 && back.WallRight == 2, "los demás datos vuelven iguales");
            Check(SectionFile.ToText(back) == text, "ida y vuelta idéntica");

            // errores de formato
            string baseText = plain;
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "cuneta_izquierda=1:2:3\r\n")), "cuneta con tres campos");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "cuneta_izquierda=1:-0.5;0.5:0\r\n")), "cuneta con dx que no crece");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "cuneta_derecha=0:-0.5\r\n")), "cuneta con dx no positivo");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "geologia=tierra:-1;transito:0\r\n")), "espesor de tierra negativo");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "geologia=roca:1\r\n")), "capa de geología desconocida");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "tierra_vegetal=-0.1\r\n")), "tierra vegetal negativa");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "muro_izquierda=-2\r\n")), "muro negativo");
            Check(ThrowsFormat(() => SectionFile.Parse(baseText + "muro_izquierda=abc\r\n")), "muro no numérico");
            Check(ThrowsArg(() => { var t = AreasBaseSection(); t.TopsoilThickness = -1; t.Validate(); }), "Validate: tierra vegetal negativa");
            Check(ThrowsArg(() => { var t = AreasBaseSection(); t.DitchLeft.Add(new DitchPoint(1, 0)); t.DitchLeft.Add(new DitchPoint(0.5, 0)); t.Validate(); }), "Validate: cuneta con dx que no crece");
        }
    }
}
