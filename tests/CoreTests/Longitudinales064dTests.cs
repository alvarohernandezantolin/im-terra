using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 064d (Longitudinales ▸ Hojas de Cartografía y Sección en Perfil) con los oráculos de el programa de referencia de
        // ITCP_PRUEBAS25\longitudinales_064d\ (§87): Solera de Ejemplo08\Resultados, HOJAS.DAT de el programa de referencia y los 4 marcos de paso0_064d_hojas.dxf
        // (DIN-A3, 1:500, 1:100, solapes 5 y 5, ocupación 148,5).

        static readonly CultureInfo Inv064d = CultureInfo.InvariantCulture;
        static string Pr064d(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "longitudinales_064d", name); }
        static bool Have064d(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr064d(n))); }
        static void Skip064d() { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\longitudinales_064d)"); }

        static void TestPaperFormats064d()
        {
            var d = PaperFormats.Defaults;
            Check(d.Count == 5 && d.Select(f => f.Name).SequenceEqual(new[] { "DIN-A0", "DIN-A1", "DIN-A2", "DIN-A3", "USER" }), "cinco formatos por defecto");
            var a3 = PaperFormats.ByName(d, "din-a3");
            Check(a3 != null && a3.Width == 420 && a3.Height == 297 && a3.Left == 60 && a3.Right == 40 && a3.Top == 40 && a3.Bottom == 30, "DIN-A3 por defecto");
            var parsed = PaperFormats.Parse("DIN-A3 420.000 297.000 60.000 40.000 40.000 30.000\r\n\r\nMIO 500 300 10 10 10 10\r\n");
            Check(parsed.Count == 2 && parsed[1].Name == "MIO" && parsed[1].Width == 500, "lectura de líneas sueltas");
            Check(ThrowsFormat(() => PaperFormats.Parse("DIN-A3 420 297 60\r\n")), "línea con menos de 7 campos");
            if (!Have064d("HOJAS.DAT")) { Skip064d(); return; }
            var f = PaperFormats.Read(Pr064d("HOJAS.DAT"));
            Check(f.Count == 5, f.Count + " formatos en HOJAS.DAT");
            Check(f.Zip(d, (x, y) => x.Name == y.Name && x.Width == y.Width && x.Height == y.Height && x.Left == y.Left && x.Right == y.Right && x.Top == y.Top && x.Bottom == y.Bottom).All(b => b),
                "los valores por defecto son los de HOJAS.DAT de el programa de referencia");
        }

        static void TestSheetLength064d()
        {
            var a3 = PaperFormats.ByName(PaperFormats.Defaults, "DIN-A3");
            Check(Math.Abs(CartoSheets.LengthPerSheet(a3, 500) - 110) < 1e-9, "DIN-A3 a 1:500: 110 m (el programa de referencia, §87): " + CartoSheets.LengthPerSheet(a3, 500));
            Check(Math.Abs(CartoSheets.LengthPerSheet(a3, 1000) - 220) < 1e-9, "DIN-A3 a 1:1000: 220 m");
            Check(Math.Abs(CartoSheets.LengthPerSheet(a3, 500, 50) - 135) < 1e-9, "con 50 mm de títulos: 135 m");
            Check(Math.Abs(CartoSheets.Occupation(a3) - 148.5) < 1e-9, "ocupación por defecto: la mitad de la altura (148,5)");
        }

        static void TestCartoSheets064d()
        {
            if (!Have064d("Solera.EJE", "paso0_064d_hojas.dxf")) { Skip064d(); return; }
            var axis = AxisEje.Read(Pr064d("Solera.EJE"));
            var sheets = CartoSheets.Build(axis, axis.StartPk, axis.EndPk, 110, 5, 5, 148.5, 500);
            Check(sheets.Count == 4, sheets.Count + " hojas");
            // Las 4 LWPOLYLINE de la capa 0 de paso0_064d_hojas.dxf, en su orden (número de hoja de los datos extendidos 0 a 3)
            var want = DxfEntities064c(Pr064d("paso0_064d_hojas.dxf"))
                .Where(e => e.Item1 == "LWPOLYLINE" && e.Item2 == "0")
                .Select(e => e.Item3.Where(p => p.Key == 10).Select(p => D064c(p.Value)).Zip(e.Item3.Where(p => p.Key == 20).Select(p => D064c(p.Value)), (x, y) => new[] { x, y }).ToList())
                .ToList();
            Check(want.Count == 4, want.Count + " marcos en el DXF");
            double worst = 0;
            for (int i = 0; i < Math.Min(4, Math.Min(want.Count, sheets.Count)); i++)
                for (int k = 0; k < 4; k++)
                    worst = Math.Max(worst, Math.Max(Math.Abs(sheets[i].Corners[k][0] - want[i][k][0]), Math.Abs(sheets[i].Corners[k][1] - want[i][k][1])));
            Check(worst < 0.01, "las esquinas de los 4 marcos coinciden con el programa de referencia (peor diferencia " + worst.ToString("0.0000", Inv064d) + " m)");
            if (sheets.Count == 4)
            {
                Check(sheets.Select(s => s.PkStart).SequenceEqual(new[] { -5.0, 105, 215, 325 }) && sheets.Select(s => s.PkEnd).SequenceEqual(new[] { 115.0, 225, 335, 445 }), "PK de cada hoja");
                Check(sheets.All(s => Math.Abs(Dist064d(s.Corners[0], s.Corners[1]) - 120) < 1e-6 && Math.Abs(Dist064d(s.Corners[1], s.Corners[2]) - 74.25) < 1e-6), "120 × 74,25 m");
            }
            // Un eje más corto que una hoja: una sola
            Check(CartoSheets.Build(axis, 0, 50, 110, 5, 5, 148.5, 500).Count == 1, "eje corto: una hoja");
            Check(ThrowsArg(() => CartoSheets.Build(axis, 0, 100, 0, 5, 5, 148.5, 500)), "longitud por hoja nula");
        }

        static double Dist064d(double[] a, double[] b) { return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1])); }

        /// <summary>Segmento de Solera con los componentes de Ejemplo08 (eje, rasante, transversales, peraltes y sobreanchos) y la sección tipo «Solera» de IM-Terra
        /// (el .SCC de el programa de referencia es binario y no se lee).</summary>
        static SegmentData Segment064d(out string dir)
        {
            dir = Path.Combine(Path.GetTempPath(), "it064d_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            foreach (string e in new[] { "Solera.EJE", "Solera.RAS", "Solera.TRA", "Solera.LON", "solera.PER", "Solera.SOB" }) File.Copy(Pr064d(e), Path.Combine(dir, e));
            SectionFile.Write(Path.Combine(dir, "Solera.ITSEC"), TypicalSection.Solera());
            var files = new Dictionary<SegmentComponentKind, string>
            {
                { SegmentComponentKind.Eje, Path.Combine(dir, "Solera.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "Solera.RAS") },
                { SegmentComponentKind.Transversales, Path.Combine(dir, "Solera.TRA") }, { SegmentComponentKind.Longitudinal, Path.Combine(dir, "Solera.LON") },
                { SegmentComponentKind.Peraltes, Path.Combine(dir, "solera.PER") }, { SegmentComponentKind.Sobreanchos, Path.Combine(dir, "Solera.SOB") },
                { SegmentComponentKind.Seccion, Path.Combine(dir, "Solera.ITSEC") }
            };
            var seg = SegmentFiles.FromFiles("Solera", dir, files);
            return SegmentFiles.Load(seg, dir);
        }

        static void TestProfileSection064d()
        {
            if (!Have064d("Solera.EJE", "Solera.RAS", "Solera.TRA", "Solera.LON", "solera.PER", "Solera.SOB")) { Skip064d(); return; }
            string dir;
            var d = Segment064d(out dir);
            try
            {
                var o = new AreaOptions();
                foreach (double pk in new[] { 60.0, 200.0 })
                {
                    var r = ProfileSection.At(d, pk, o);
                    var p = AreasSegment.At(d, new List<double> { pk }, true).Profiles[0];
                    var a = AreaMeasure.Measure(p, o, d.Section.EarthThickness, d.Section.TransitThickness, d.Section.TopsoilThickness);
                    Check(r.UsedPk == pk && Math.Abs(r.Cut - a.Cut) < 1e-9 && Math.Abs(r.Fill - a.Fill) < 1e-9 && r.Cut + r.Fill > 0,
                        "PK " + pk + ": Sd " + r.Cut.ToString("0.000", Inv064d) + " y St " + r.Fill.ToString("0.000", Inv064d) + " como ITAREAS");
                    string t = "P.K.:" + pk.ToString("0.000", Inv064d) + "  Sd:" + r.Cut.ToString("0.000", Inv064d) + "  St:" + r.Fill.ToString("0.000", Inv064d);
                    Check(r.Text == t, "texto: «" + r.Text + "»");
                    // Listado de áreas del segmento en ese PK: desmonte = tierra + tránsito + roca, terraplén
                    AreasProfiles info;
                    var rows = AreasSegment.Areas(d, new AreasSegmentOptions { PkStart = pk, PkEnd = pk + 5, Interval = 5, Singular = false }, out info).Rows;
                    var row = rows.FirstOrDefault(x => Math.Abs(x.Pk - pk) < 1e-6);
                    Check(row != null && Math.Abs(row.Earth + row.Transit + row.Rock - r.Cut) < 1e-6 && Math.Abs(row.Fill - r.Fill) < 1e-6, "la fila del Listado de Áreas en el PK " + pk);
                }
                var far = ProfileSection.At(d, 1000, o);
                Check(far.UsedPk < 1000 && far.UsedPk >= d.Axis.EndPk - 5 && far.Text.Contains("(más cercano a 1000.000)"), "PK fuera del segmento: el más cercano (" + far.UsedPk + "): «" + far.Text + "»");
                // Dibujo (D-28): rasante del eje en el punto designado, horizontal 1:1 y exageración vertical, marco con margen
                var r60 = ProfileSection.At(d, 60, o);
                var g = ProfileSection.Drawing(r60, 1000, 2000, 10, 2);
                double zAxis = GradeQuery.ElevationAt(d.Grade, 60);
                var v0 = r60.Profile.Vertices.OrderBy(v => Math.Abs(v.X)).First();
                var top = g.Section.First(q => Math.Abs(q[0] - (1000 + v0.X)) < 1e-9);
                Check(Math.Abs(top[1] - (2000 + (v0.ZTop - zAxis) * 10)) < 1e-9, "la rasante del eje cae en el punto designado (y × 10)");
                Check(g.Terrain.Count == r60.Profile.Terrain.Count && g.Frame.Length == 4, "terreno y marco");
                double minX = g.Section.Concat(g.Terrain).Min(q => q[0]), maxX = g.Section.Concat(g.Terrain).Max(q => q[0]);
                Check(Math.Abs(g.Frame[0][0] - (minX - 2)) < 1e-9 && Math.Abs(g.Frame[1][0] - (maxX + 2)) < 1e-9, "marco con 2 m de margen");
                Check(g.TextAt[1] < g.Frame[0][1], "el texto va debajo del marco");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            // Sin terreno
            var noTra = new SegmentData { Axis = d.Axis, Grade = d.Grade, Section = d.Section };
            Check(Throws(() => ProfileSection.At(noTra, 60, new AreaOptions())), "sin .TRA: error");
        }

        static void TestProfileLinkSegment064d()
        {
            var l = new ProfileLink { Name = "Solera", SegmentPath = @"C:\v ía\Solera.ITSEG", Frame = Frame064b() };
            var b = ProfileLink.Parse(l.ToText());
            Check(b.SegmentPath == l.SegmentPath && b.Name == "Solera", "SEGMENT= de ida y vuelta");
            var old = ProfileLink.Parse("VERSION=1\nNAME=" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Viejo")) + "\n");
            Check(old.Name == "Viejo" && old.SegmentPath == "", "un vínculo sin SEGMENT= se sigue leyendo");
            Check(!new ProfileLink().ToText().Contains("SEGMENT="), "sin segmento no se escribe la línea");
        }
    }
}
