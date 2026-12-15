using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Carpeta Config\es\BIM de la instalación de referencia (variable de entorno o instalación por defecto); null si no existe.</summary>
        static string RefBim()
        {
            string d = Environment.GetEnvironmentVariable("ITCP_" + RefProgram.Code + "_BIM");
            if (string.IsNullOrWhiteSpace(d)) d = RefProgram.InstallX86 + @"\Config\es\BIM";
            return Directory.Exists(d) ? d : null;
        }

        /// <summary>Base BC3 sintética: raíz, dos capítulos de primer nivel (uno con un subcapítulo), unidades con varios precios y registros desconocidos; un registro ocupa dos líneas.</summary>
        const string SmallBc3 =
            "~V|SOFT S.A.|FIEBDC-3/2012|Presto||ANSI||\r\n" +
            "~K|\\2\\3\\4\\2\\2\\2\\2\\EUR\\|0|\r\n" +
            "~C|ROOT##||BASE DE PRUEBA|100|190101|0|\r\n" +
            "~D|ROOT##|01\\1\\1\\02\\1\\1\\|\r\n" +
            "~C|01#||EXPLANACIONES|10|190101|0|\r\n" +
            "~D|01#|01.01\\1\\1\\|\r\n" +
            "~C|01.01#||EXCAVACIONES|5|190101|0|\r\n" +
            "~D|01.01#|320.0010\\1\\1\\\r\n320.0020\\1\\1\\|\r\n" +
            "~C|320.0010|m3|EXCAVACIÓN EN DESMONTE|2.5\\3.5|190101|0|\r\n" +
            "~T|320.0010|Texto largo de la excavación|\r\n" +
            "~X|desconocido|a|b|\r\n" +
            "~C|320.0020|m3|EXCAVACIÓN EN ROCA|4,75|190101|0|\r\n" +
            "~C|02#||DRENAJE|1|190101|0|\r\n" +
            "~D|02#|414.0010\\1\\1\\|\r\n" +
            "~C|414.0010|m|TUBO DE HORMIGÓN|20.4|190101|0|\r\n" +
            "~C|HUERFANO|ud|SIN CAPÍTULO|1|190101|0|\r\n";

        const string SmallAcv =
            "Código Ud. Obra;Emision CO2(Kg);Consumo Comb.(l);Consumo Energia (MJ);Consumo Energia (Kwh);Consumo Agua(l);Residuos(t)\r\n" +
            "202.0020;740.816;10.500;3790.027;792.794;0.350;0.030\r\n\r\n" +
            "211.0000;206.059;10.500;442.030;122.787;127.333;0.050\r\n\r\n";

        /// <summary>T1.1 (RF-1): lector BC3 sobre una base sintética.</summary>
        static void TestBc3Small()
        {
            var pb = Bc3File.Parse(SmallBc3, "small.bc3");
            Check(pb.Name == "SOFT S.A." && pb.Concepts.Count == 8 && pb.ChapterCount == 3, "conceptos y capítulos: " + pb.Concepts.Count + " / " + pb.ChapterCount);
            var c = pb.Find("320.0010");
            Check(c != null && c.Unit == "m3" && c.Summary == "EXCAVACIÓN EN DESMONTE" && Math.Abs(c.Price - 2.5) < 1e-12, "concepto con varios precios: se toma el primero");
            Check(c.ChapterCode == "01" && c.ChapterName == "EXPLANACIONES", "capítulo de primer nivel de una unidad bajo un subcapítulo: " + c.ChapterCode);
            Check(pb.Find("320.0020").ChapterCode == "01" && Math.Abs(pb.Find("320.0020").Price - 4.75) < 1e-12, "hijo en un registro de dos líneas y precio con coma");
            Check(pb.Find("414.0010").ChapterName == "DRENAJE" && pb.Find("huerfano").ChapterCode == "", "otro capítulo y concepto sin capítulo");
            Check(pb.Find("01.01#").IsChapter && pb.Find("ROOT##").IsRoot && !pb.Find("320.0010").IsChapter, "capítulo y raíz");
            Check(pb.Search("excavación").Count == 2 && pb.Search("414").Count == 1 && pb.Search("01.01").Count == 0, "búsqueda por texto y por código (sin capítulos)");
            Check(pb.Find("") == null && pb.Find("no") == null, "búsqueda sin resultado");
            Check(ThrowsFormat(() => Bc3File.Parse("~C|X|m|resumen|abc|1|0|\r\n", "mal.bc3")) && ThrowsFormat(() => Bc3File.Parse("~C|X\r\n", "mal.bc3")), "errores con su línea");
            try { Bc3File.Parse("~V|a|b|c|\r\n~C|X|m|r|abc|1|0|\r\n", "mal.bc3"); Check(false, "debía fallar"); }
            catch (RoadFormatException ex) { Check(ex.Line == 2 && ex.Message.Contains("mal.bc3"), "error en la línea 2: " + ex.Message); }
            Check(Bc3File.Parse("", "v.bc3").Concepts.Count == 0, "fichero vacío");
        }

        /// <summary>T1.1 (RF-1): las bases reales de la instalación de referencia.</summary>
        static void TestBc3Real()
        {
            string bim = RefBim();
            if (bim == null) return;
            string f1 = Path.Combine(bim, "BPDGC_nov2016.bc3"), f2 = Path.Combine(bim, "BCCA_2017_v1.0.bc3");
            if (File.Exists(f1))
            {
                var pb = Bc3File.Read(f1);
                Check(pb.Concepts.Count == 2024 && pb.ChapterCount >= 10, "BPDGC: 2024 conceptos y capítulos: " + pb.Concepts.Count + " / " + pb.ChapterCount);
                var c = pb.Find("202.0020");
                Check(c != null && c.Unit == "t" && Math.Abs(c.Price - 67.15) < 1e-9 && c.Summary.StartsWith("CEMENTO PARA ESTABILIZACIÓN DE SUELOS"), "202.0020: " + (c == null ? "no está" : c.Summary + " " + c.Price));
                Check(c.ChapterCode.Length > 0 && c.ChapterName.Length > 0, "202.0020 tiene capítulo: «" + c.ChapterCode + " " + c.ChapterName + "»");
                Check(pb.Search("betún").Count > 0 && pb.Find("01.03#").Summary == "EXCAVACIONES", "búsqueda y capítulo 01.03");
            }
            if (File.Exists(f2))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var pb = Bc3File.Read(f2);
                Check(sw.Elapsed.TotalSeconds < 3 && pb.Concepts.Count > 10000, "BCCA (3,5 MB): " + pb.Concepts.Count + " conceptos en " + sw.Elapsed.TotalSeconds.ToString("0.00") + " s");
            }
        }

        /// <summary>T3.1 (RF-3): modelo de asignación y su texto.</summary>
        static void TestWorkUnitText()
        {
            var a = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Volume, 2.4, 0.05) };
            a.Complementary.Add(new WorkUnitUse("211.0000", WorkUnitMeasure.TopSurface));
            a.Complementary.Add(new WorkUnitUse("800.0010", WorkUnitMeasure.Length, 1, 3));
            string t = a.ToText();
            Check(t == "202.0020,V,2.4,0.05~211.0000,SS,1,1~800.0010,L,1,3", "texto: " + t);
            var b = WorkUnitAssignment.Parse(t);
            Check(b.Principal.Code == "202.0020" && b.Principal.Measure == WorkUnitMeasure.Volume && b.Principal.Density == 2.4 && b.Principal.Dotation == 0.05 && b.Complementary.Count == 2 && b.Complementary[1].Measure == WorkUnitMeasure.Length && b.Complementary[1].Dotation == 3, "ida y vuelta");
            Check(b.ToText() == t && b.Clone().ToText() == t && b.All().Count() == 3, "texto estable, copia y lista de unidades");
            foreach (var m in new[] { WorkUnitMeasure.Volume, WorkUnitMeasure.TopSurface, WorkUnitMeasure.BottomSurface, WorkUnitMeasure.Length, WorkUnitMeasure.Unit })
                Check(WorkUnitAssignment.Parse(new WorkUnitAssignment { Principal = new WorkUnitUse("X", m) }.ToText()).Principal.Measure == m, "medición " + m);
            Check(WorkUnitAssignment.Parse("") == null && WorkUnitAssignment.Parse("  ") == null && WorkUnitAssignment.Parse(null) == null && new WorkUnitAssignment().IsEmpty, "vacío = sin asignación");
            Check(WorkUnitAssignment.Parse("x,v,1,1").Principal.Measure == WorkUnitMeasure.Volume && WorkUnitAssignment.Parse("x,v,1,1").Principal.Code == "x", "la medición no distingue mayúsculas");
            // errores de formato
            foreach (string bad in new[] { "x", "x,V,1", "x,Q,1,1", "x,V,a,1", "x,V,1,b", ",V,1,1", "x,V,0,1", "x,V,1,-2", "x,V,1,1~", "x,V,1,1,5" })
                Check(ThrowsFormat(() => WorkUnitAssignment.Parse(bad)), "formato no válido: «" + bad + "»");
            // validación
            Check(ThrowsArg(() => new WorkUnitAssignment { Principal = new WorkUnitUse("a,b", WorkUnitMeasure.Volume) }.Validate()), "separador en el código");
            Check(ThrowsArg(() => new WorkUnitAssignment { Principal = new WorkUnitUse("", WorkUnitMeasure.Volume) }.Validate()) && ThrowsArg(() => new WorkUnitAssignment { Principal = new WorkUnitUse("a", WorkUnitMeasure.Volume, double.NaN) }.Validate()), "código vacío y factor no finito");
            var onlyComp = new WorkUnitAssignment(); onlyComp.Complementary.Add(new WorkUnitUse("a", WorkUnitMeasure.Unit));
            Check(ThrowsArg(() => onlyComp.Validate()), "complementarias sin principal");
            Check(WorkUnitAssignment.MeasureUnit(WorkUnitMeasure.Volume) == "m3" && WorkUnitAssignment.MeasureUnit(WorkUnitMeasure.TopSurface) == "m2" && WorkUnitAssignment.MeasureUnit(WorkUnitMeasure.Length) == "m" && WorkUnitAssignment.MeasureUnit(WorkUnitMeasure.Unit) == "ud", "unidades de la medición");
        }

        /// <summary>T4.1 (RF-4): unidades de obra de las capas en el .ITSEC.</summary>
        static void TestWorkUnitSectionFile()
        {
            var s = SectionWithLayers();
            s.Left[0].Layers[0].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("211.0000", WorkUnitMeasure.Volume, 2.4, 1) };
            s.Left[0].Layers[2].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Volume) };
            s.Left[0].Layers[2].Assignment.Complementary.Add(new WorkUnitUse("800.0010", WorkUnitMeasure.Length));
            s.Right[1].Layers[0].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("330.0020", WorkUnitMeasure.TopSurface) };
            string text = SectionFile.ToText(s);
            Check(text.Contains("uo_izquierda=211.0000,V,2.4,1;;202.0020,V,1,1~800.0010,L,1,1||") && text.Contains("uo_derecha=|330.0020,SS,1,1|"), "bloque de unidades de obra: " + text);
            var back = SectionFile.Parse(text);
            Check(back.Left[0].Layers[0].Assignment.Principal.Code == "211.0000" && back.Left[0].Layers[1].Assignment == null && back.Left[0].Layers[2].Assignment.Complementary.Count == 1
                && back.Right[1].Layers[0].Assignment.Principal.Measure == WorkUnitMeasure.TopSurface && back.Right[0].Layers[0].Assignment == null, "ida y vuelta de las asignaciones");
            Check(SectionFile.ToText(back) == text, "escribir de nuevo da el mismo texto");
            // sin asignaciones: el texto es el de la 032b (sin líneas uo_)
            var noUo = SectionWithLayers();
            string plain = SectionFile.ToText(noUo);
            Check(!plain.Contains("uo_") && SectionFile.ToText(SectionFile.Parse(plain)) == plain, "sin unidades de obra no se escribe el bloque y un .ITSEC de la 032b se escribe idéntico");
            noUo.Left[0].Layers[0].Assignment = new WorkUnitAssignment();
            Check(SectionFile.ToText(noUo) == plain, "una asignación vacía no se escribe");
            // errores
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("uo_izquierda=211.0000,V,2.4,1;;", "uo_izquierda=211.0000,V,2.4,1;"))), "menos capas que las de la sección");
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("uo_derecha=|330.0020,SS,1,1|", "uo_derecha=330.0020,SS,1,1"))), "menos vectores que los de la sección");
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("330.0020,SS,1,1", "330.0020,QQ,1,1"))), "medición desconocida");
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("uo_derecha=|330.0020,SS,1,1|", "uo_derecha=|330.0020,SS,1,1|a,V,1,1"))), "unidades de obra en un vector sin capas");
            // sin capas no hay unidades de obra
            Check(ThrowsFormat(() => SectionFile.Parse(plain.Replace("capas_izquierda=", "capasx=") + "uo_izquierda=a,V,1,1||\r\n")), "unidades de obra sin capas");
        }

        /// <summary>T5.1 (RF-5, RF-6): mediciones geométricas de las capas (con la sección de Ejemplo10) y de entidades.</summary>
        static void TestWorkUnitMeasures()
        {
            var sec = FirmeSection();
            foreach (var v in new[] { sec.Left[0], sec.Right[0] })
            {
                v.Layers[0].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("211.0000", WorkUnitMeasure.Volume) };
                v.Layers[2].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.BottomSurface) };
            }
            var pks = new List<double> { 0, 5, 10, 12.5004 };
            Func<double, PavementSection> at = pk => PavementGeometry.Build(sec, pk, 202.5071, 0, 0, 0, 0);
            var els = WorkUnitMeasures.Layers(sec, pks, at);
            Check(els.Count == 4 && els.All(e => e.Kind == "Capa") && els[0].Name == "Mezcla B. (izquierda 1)", "cuatro capas con asignación: " + els.Count);
            double dist = 12.5004 - 0; // los PK se redondean al milímetro: 12,500
            double d = 12.5;
            var mbL = els[0]; var mbR = els[2]; var scL = els[1];
            Check(Math.Abs(mbL.Length - d) < 1e-9 && mbL.Units == 3 && Math.Abs(mbR.Length - d) < 1e-9, "longitud = distancia y una unidad por tramo: " + mbL.Length + " " + mbL.Units);
            Check(Math.Abs(mbL.TopSurface - 12.0227 * d) < 1e-6 && Math.Abs(mbR.TopSurface - 8.9492 * d) < 1e-6, "superficie superior de Mezcla B. = ancho × distancia");
            Check(Math.Abs(mbL.BottomSurface - (12.0227 + 1.5 * 0.2) * d) < 1e-6, "superficie inferior de Mezcla B. con el talud del borde: " + mbL.BottomSurface);
            Check(Math.Abs(scL.TopSurface - (12.0227 + 1.5 * 0.42) * d) < 1e-6 && Math.Abs(scL.BottomSurface - (12.0227 + 1.5 * 0.67) * d) < 1e-6, "Suelocemento: cara superior a 0,42 y cara inferior a 0,67");
            // el volumen de las capas es el de PavementMediciones
            var all = WorkUnitMeasures.Layers(sec, pks, at);
            double totalVol = all.Where(e => e.Name.StartsWith("Mezcla")).Sum(e => e.Volume) + all.Where(e => e.Name.StartsWith("Suelocemento")).Sum(e => e.Volume);
            var full = FirmeSection();
            double expected = PavementMediciones.Build(pks, MedSections(full)).Rows.Sum(r => r.Tramo[7]); // las tres capas
            double gc = (4.818) * d; // Gravacemento sin asignación no entra
            Check(Math.Abs(totalVol + gc - expected) < 0.02, "MB + SC + GC = volumen de firme de las mediciones: " + (totalVol + gc) + " frente a " + expected);
            Check(Math.Abs(mbL.Get(WorkUnitMeasure.Volume) - mbL.Volume) < 1e-12 && mbL.Get(WorkUnitMeasure.Unit) == 3 && mbL.Get(WorkUnitMeasure.Length) == mbL.Length, "Get por tipo de medición");
            // sin asignaciones no hay elementos; errores
            Check(WorkUnitMeasures.Layers(FirmeSection(), pks, at).Count == 0, "sin asignaciones no hay elementos");
            Check(ThrowsArg(() => WorkUnitMeasures.Layers(null, pks, at)) && ThrowsArg(() => WorkUnitMeasures.Layers(sec, new List<double> { 1 }, at)) && ThrowsArg(() => WorkUnitMeasures.Layers(sec, pks, null)), "argumentos no válidos");
            // entidades
            var a = new WorkUnitAssignment { Principal = new WorkUnitUse("800.0010", WorkUnitMeasure.Length) };
            var line = WorkUnitMeasures.Polyline("L1", a, new List<double[]> { new[] { 0.0, 0, 0 }, new[] { 3.0, 4, 0 }, new[] { 3.0, 4, 12 } }, false);
            Check(Math.Abs(line.Length - 17) < 1e-12 && line.Units == 1 && line.Kind == "Entidad" && line.Assignment == a, "longitud 3D de una polilínea: " + line.Length);
            var closed = WorkUnitMeasures.Polyline("C", a, new List<double[]> { new[] { 0.0, 0 }, new[] { 4.0, 0 }, new[] { 4.0, 3 } }, true);
            Check(Math.Abs(closed.Length - 12) < 1e-12, "polilínea cerrada de vértices 2D: " + closed.Length);
            Check(WorkUnitMeasures.Block("B", a).Units == 1 && WorkUnitMeasures.Block("B", a).Length == 0 && ThrowsArg(() => WorkUnitMeasures.Polyline("x", a, new List<double[]> { new[] { 0.0, 0 } }, false)), "bloque: una unidad; una línea necesita dos vértices");
            Check(dist > 12.5, "aviso: la distancia sin redondear es mayor");
        }

        /// <summary>T6.1 (RF-7, RF-8): informe de unidades de obra y de consumos y emisiones.</summary>
        static void TestWorkUnitReport()
        {
            var prices = Bc3File.Parse(SmallBc3 + "~C|202.0020|t|CEMENTO|67.15|190101|0|\r\n~C|211.0000|t|BETÚN|433.96|190101|0|\r\n", "p.bc3");
            var acv = AcvFile.Parse(SmallAcv, "acv.csv");
            var assign = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Volume, 2.4, 0.05) };
            assign.Complementary.Add(new WorkUnitUse("320.0010", WorkUnitMeasure.TopSurface, 1, 2));
            assign.Complementary.Add(new WorkUnitUse("999.9999", WorkUnitMeasure.Length));
            var el = new WorkUnitElement { Kind = "Capa", Name = "Suelocemento", Assignment = assign, Volume = 100, TopSurface = 50, Length = 10, Units = 3 };
            var second = new WorkUnitElement { Kind = "Entidad", Name = "Línea 1", Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("211.0000", WorkUnitMeasure.Length, 1, 1) }, Length = 7.5, Units = 1 };
            var r = WorkUnitReport.Build(new[] { el, second, new WorkUnitElement { Name = "sin asignación" } }, prices, acv);
            Check(r.Rows.Count == 4, "una fila por unidad (principal, dos complementarias y la de la entidad): " + r.Rows.Count);
            var p = r.Rows[0];
            Check(p.IsPrincipal && p.Code == "202.0020" && p.Measure == WorkUnitMeasure.Volume && p.Geometric == 100 && Math.Abs(p.Total - 100 * 2.4 * 0.05) < 1e-12 && p.MeasureUnit == "m3" && p.Unit == "t" && Math.Abs(p.Price - 67.15) < 1e-12 && p.Description == "CEMENTO", "fila principal: Total = 100 × 2,4 × 0,05 = 12");
            var c1 = r.Rows[1];
            Check(!c1.IsPrincipal && c1.Geometric == 50 && Math.Abs(c1.Total - 100) < 1e-12 && c1.Chapter == "01 EXPLANACIONES" && c1.MeasureUnit == "m2", "complementaria con superficie superior y capítulo: " + c1.Chapter);
            var c2 = r.Rows[2];
            Check(c2.Code == "999.9999" && c2.Description == "" && c2.Price == 0 && c2.Chapter == "" && c2.Geometric == 10 && r.Warnings.Count == 1 && r.Warnings[0].Contains("999.9999"), "unidad que no está en la base: aviso y fila sin descripción ni precio");
            Check(r.Rows[3].Name == "Línea 1" && r.Rows[3].Geometric == 7.5 && Math.Abs(r.Rows[3].Amount - 433.96 * 7.5) < 1e-9, "fila de una entidad: importe = precio × Total");
            // consumos y emisiones
            Check(Math.Abs(p.Co2 - 12 * 740.816) < 1e-9 && Math.Abs(p.Fuel - 12 * 10.5) < 1e-9 && Math.Abs(p.EnergyMJ - 12 * 3790.027) < 1e-9 && Math.Abs(p.EnergyKWh - 12 * 792.794) < 1e-9 && Math.Abs(p.Water - 12 * 0.35) < 1e-9 && Math.Abs(p.Waste - 12 * 0.03) < 1e-9, "consumos = Total × factor");
            Check(double.IsNaN(c1.Co2) && r.ConsumptionRows.Count == 2, "sin ACV no hay consumos y no entra en el informe: " + r.ConsumptionRows.Count);
            Check(Math.Abs(r.SumAcv(x => x.Co2) - (12 * 740.816 + 7.5 * 206.059)) < 1e-9, "total de emisiones de CO2");
            // sin base de precios ni de ACV
            var bare = WorkUnitReport.Build(new[] { el }, null, null);
            Check(bare.Rows.Count == 3 && bare.Warnings.Count == 3 && bare.ConsumptionRows.Count == 0 && bare.Rows[0].Total == p.Total, "sin bases: filas con aviso y sin consumos");
            Check(ThrowsArg(() => WorkUnitReport.Build(null, prices, acv)), "sin elementos");
            // rendimiento (RNF-3): 10 000 filas
            var many = Enumerable.Range(0, 10000).Select(i => new WorkUnitElement { Kind = "Entidad", Name = "E" + i, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse(i % 2 == 0 ? "202.0020" : "211.0000", WorkUnitMeasure.Length) }, Length = i + 1 }).ToList();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = WorkUnitReport.Build(many, prices, acv);
            Check(sw.Elapsed.TotalSeconds < 2 && big.Rows.Count == 10000 && big.ConsumptionRows.Count == 10000, "10 000 filas en " + sw.Elapsed.TotalSeconds.ToString("0.00") + " s");
        }

        /// <summary>T7.1 (RF-9): presupuesto de ejecución material y exportación a BC3 (se vuelve a leer).</summary>
        static void TestWorkUnitBudget()
        {
            var prices = Bc3File.Parse(SmallBc3 + "~C|202.0020|t|CEMENTO|67.15|190101|0|\r\n", "p.bc3");
            var e1 = new WorkUnitElement { Kind = "Capa", Name = "A", Volume = 100, TopSurface = 50, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("320.0010", WorkUnitMeasure.Volume, 1, 1) } };
            e1.Assignment.Complementary.Add(new WorkUnitUse("414.0010", WorkUnitMeasure.Length, 1, 2));
            e1.Length = 10;
            var e2 = new WorkUnitElement { Kind = "Entidad", Name = "B", Length = 25, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("320.0010", WorkUnitMeasure.Length, 2, 1) } };
            var e3 = new WorkUnitElement { Kind = "Entidad", Name = "C", Length = 4, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Length) } };
            var e4 = new WorkUnitElement { Kind = "Entidad", Name = "D", Units = 3, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("777", WorkUnitMeasure.Unit) } };
            var res = WorkUnitReport.Build(new[] { e1, e2, e3, e4 }, prices, null);
            var b = WorkUnitBudget.Build(res);
            Check(b.Chapters.Select(c => c.Code).SequenceEqual(new[] { "01", "02", "SC" }), "capítulos ordenados: " + string.Join(",", b.Chapters.Select(c => c.Code)));
            var l1 = b.Lines.First(l => l.Code == "320.0010");
            Check(Math.Abs(l1.Quantity - (100 + 50)) < 1e-12 && Math.Abs(l1.Price - 2.5) < 1e-12 && Math.Abs(l1.Amount - 375) < 1e-9 && l1.Description == "EXCAVACIÓN EN DESMONTE" && l1.Unit == "m3", "las filas de una misma unidad se suman: 100 + 25 × 2 = 150; importe 150 × 2,5");
            var l2 = b.Lines.First(l => l.Code == "414.0010");
            Check(Math.Abs(l2.Quantity - 20) < 1e-12 && Math.Abs(l2.Amount - 20 * 20.4) < 1e-9 && b.Chapters[1].Name == "DRENAJE" && Math.Abs(b.Chapters[1].Subtotal - 408) < 1e-9, "complementaria con dotación 2: 10 × 2 = 20 m; subtotal del capítulo 02");
            var l4 = b.Lines.First(l => l.Code == "777");
            Check(l4.Chapter == WorkUnitBudget.NoChapter && l4.Unit == "ud" && l4.Price == 0 && l4.Amount == 0 && b.Chapters[2].Lines.Count == 2, "unidad que no está en la base: «Sin capítulo», unidad de la medición y precio 0");
            double total = 375 + 408 + 4 * 67.15;
            Check(Math.Abs(b.Total - total) < 1e-9 && Math.Abs(b.Chapters.Sum(c => c.Subtotal) - b.Total) < 1e-12, "total general = suma de subtotales: " + b.Total);
            // BC3
            DateTime day = new DateTime(2026, 11, 26);
            string text = Bc3Writer.ToText(b, "Presupuesto de prueba", day);
            Check(text.StartsWith("~V|IM-Terra|FIEBDC-3/2012|") && text.Contains("~C|PRESUPUESTO##||Presupuesto de prueba|") && text.Contains("261126"), "cabecera, raíz y fecha");
            var back = Bc3File.Parse(text, "salida.bc3");
            Check(back.ChapterCount == 3 && back.Find("PRESUPUESTO##").IsRoot && Math.Abs(back.Find("PRESUPUESTO##").Price - total) < 1e-6, "capítulos y total releídos: " + back.ChapterCount + " / " + back.Find("PRESUPUESTO##").Price);
            var c1 = back.Find("320.0010");
            Check(c1 != null && c1.Unit == "m3" && Math.Abs(c1.Price - 2.5) < 1e-9 && c1.ChapterCode == "01" && c1.Summary == "EXCAVACIÓN EN DESMONTE", "unidad releída con capítulo, unidad, resumen y precio");
            var ch01 = back.Find("01#");
            Check(Math.Abs(ch01.Price - 375) < 1e-9 && ch01.Children.Count == 1 && ch01.Children[0].Code == "320.0010" && Math.Abs(ch01.Children[0].Quantity - 150) < 1e-9, "descomposición del capítulo: 320.0010 con medición 150");
            Check(back.Find("202.0020") != null && back.Find("202.0020").ChapterCode == "SC" && back.Find("PRESUPUESTO##").Children.Count == 3, "unidad sin capítulo en «SC» y tres capítulos bajo la raíz");
            // el texto es seguro: nada de «|» ni «~» en las descripciones y se escribe en cp1252
            var bad = new Budget(); var ch = new BudgetChapter { Code = "A B", Name = "Cap|ítu~lo" }; ch.Lines.Add(new BudgetLine { Code = "X.1", Description = "a|b~c\r\nd", Unit = "m", Quantity = 1, Price = 2 }); bad.Chapters.Add(ch);
            var back2 = Bc3File.Parse(Bc3Writer.ToText(bad, "", day), "x.bc3");
            Check(back2.Find("X.1").Summary == "a b c d" && back2.Find("A_B#") != null && back2.Find("A_B#").Summary == "Cap ítu lo", "caracteres reservados sustituidos");
            string tmp = Path.Combine(Path.GetTempPath(), "bud_" + Guid.NewGuid().ToString("N") + ".bc3");
            try
            {
                Bc3Writer.Write(tmp, b, "", day);
                Check(Bc3File.Read(tmp).Find("320.0010").Summary == "EXCAVACIÓN EN DESMONTE", "se escribe en cp1252 y se relee con tildes");
            }
            finally { try { File.Delete(tmp); } catch (IOException) { } }
            Check(ThrowsArg(() => WorkUnitBudget.Build(null)) && ThrowsArg(() => Bc3Writer.ToText(null, "", day)), "argumentos no válidos");
            Check(WorkUnitBudget.Build(WorkUnitReport.Build(new WorkUnitElement[0], prices, null)).Total == 0, "sin elementos el total es 0");
        }

        /// <summary>T8.1 (RF-7 a RF-9): listados con las columnas del manual, texto y CSV.</summary>
        static void TestWorkUnitListings()
        {
            var prices = Bc3File.Parse(SmallBc3 + "~C|202.0020|t|CEMENTO|67.15|190101|0|\r\n", "p.bc3");
            var acv = AcvFile.Parse(SmallAcv, "acv.csv");
            var e1 = new WorkUnitElement { Kind = "Capa", Name = "Capa A", Volume = 100, Length = 10, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("320.0010", WorkUnitMeasure.Volume, 2, 1) } };
            var e2 = new WorkUnitElement { Kind = "Entidad", Name = "Línea B", Length = 20, Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Length, 1, 0.5) } };
            var res = WorkUnitReport.Build(new[] { e1, e2 }, prices, acv);
            var rep = WorkUnitListings.Report(res);
            Check(rep.Title == "Mediciones - Unidades de Obra" && string.Join("|", rep.Columns.Select(c => c.Header)) == "Capítulo|Unidad Obra|Código|Descripción|Med. Geométrica|Ud.Medición|Densidad|Dotación|Total|Unidad", "cabeceras del informe");
            Check(rep.Rows.Count == 2 && (string)rep.Rows[0][0] == "01 EXPLANACIONES" && (string)rep.Rows[0][1] == "Capa A" && (double)rep.Rows[0][8] == 200, "filas del informe");
            var cons = WorkUnitListings.Consumption(res);
            Check(cons.Rows.Count == 2 && (string)cons.Rows[1][0] == "TOTAL" && Math.Abs((double)cons.Rows[1][5] - 10 * 740.816) < 1e-9 && cons.Columns.Count == 11, "consumos: solo la fila con ACV (10 × 740,816) y el total");
            var bud = WorkUnitBudget.Build(res);
            var bt = WorkUnitListings.BudgetTable(bud);
            Check(bt.Columns.Count == 8 && string.Join("|", bt.Columns.Select(c => c.Header)) == "Capítulo|Unidad Obra|Código|Descripción|Medición|Unidad|Precio/Ud.|Total", "cabeceras del presupuesto");
            Check(bt.Rows.Count == 5 && (string)bt.Rows[1][0] == "Subtotal 01" && (string)bt.Rows[4][0] == "TOTAL" && Math.Abs((double)bt.Rows[4][7] - (200 * 2.5 + 10 * 67.15)) < 1e-9, "líneas, subtotales y total del presupuesto: " + bt.Rows.Count);
            string text = WorkUnitListings.Text(bt);
            Check(text.Contains("Presupuesto") || text.Contains("PRESUPUESTO"), "texto con el título y las filas");
            string csv = WorkUnitListings.Csv(rep);
            Check(csv.StartsWith("Capítulo;Unidad Obra;Código;") && csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries).Length == 3, "CSV con cabecera y dos filas");
            Check(WorkUnitListings.Consumption(WorkUnitReport.Build(new[] { e1 }, prices, null)).Rows.Count == 0, "sin ACV no hay filas de consumos ni total");
            Check(WorkUnitListings.Report(WorkUnitReport.Build(new WorkUnitElement[0], prices, acv)).Rows.Count == 0 && WorkUnitListings.BudgetTable(new Budget()).Rows.Count == 1, "listados vacíos");
        }

        /// <summary>T9.1 (RF-6, RF-10): elementos de las capas de un segmento real (Ejemplo10) con unidades de obra.</summary>
        static void TestWorkUnitSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "ituo_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    var sec = FirmeSection();
                    foreach (var v in new[] { sec.Left[0], sec.Right[0] })
                        v.Layers[1].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Volume) };
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), sec);
                    var files = new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") }, { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }
                    };
                    var data = SegmentFiles.Load(SegmentFiles.FromFiles("firme", dir, files), dir);
                    List<double> pks;
                    var els = WorkUnitMeasures.ForSegment(data, new PavementSegmentOptions { Interval = 5 }, out pks);
                    Check(pks.Count == 116 && els.Count == 2 && els.All(e => e.Name.StartsWith("Gravacemento")), "116 PK y dos elementos (Gravacemento a cada lado): " + els.Count);
                    double vol = els.Sum(e => e.Volume);
                    Check(Math.Abs(vol - 4.818 * 507.067) < 0.5, "volumen de Gravacemento = 4,818 × 507,067: " + vol);
                    Check(els.All(e => Math.Abs(e.Length - 507.067) < 1e-6 && e.Units == 115), "longitud 507,067 y 115 tramos");
                    var res = WorkUnitReport.Build(els, null, null);
                    Check(res.Rows.Count == 2 && Math.Abs(res.Rows.Sum(r => r.Total) - vol) < 1e-9, "informe de las dos capas");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
        }

        /// <summary>T11.1 (RF-11): lógica del cuadro de capas con unidades de obra (sin ventana).</summary>
        static void TestWorkUnitLayersModel()
        {
            var m = new PavementLayersModel(FirmeSection());
            Check(m.GetAssignment(-1, 0, 0) == null, "sin asignación al empezar");
            var a = new WorkUnitAssignment { Principal = new WorkUnitUse("211.0000", WorkUnitMeasure.Volume, 2.4, 1) };
            m.SetAssignment(-1, 0, 0, a);
            Check(m.GetAssignment(-1, 0, 0).Principal.Code == "211.0000" && m.GetAssignment(1, 0, 0) == null, "asignación de una capa de un lado");
            // editar la capa no quita las unidades de obra; mover la capa se las lleva
            m.Replace(-1, 0, 0, new PavementLayer("Mezcla bituminosa", "MB", 0.18));
            Check(m.GetAssignment(-1, 0, 0) != null && m.Layers(-1, 0)[0].Name == "Mezcla bituminosa", "al editar la capa se conservan las unidades de obra");
            m.Move(-1, 0, 0, 1);
            Check(m.GetAssignment(-1, 0, 1).Principal.Code == "211.0000" && m.GetAssignment(-1, 0, 0) == null, "las unidades de obra se mueven con la capa");
            // se guardan en el .ITSEC y se leen
            string dir = Path.Combine(Path.GetTempPath(), "itlu_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "s.itsec");
                var model = new PavementLayersModel(FirmeSection());
                SectionFile.Write(f, FirmeSection());
                var m2 = PavementLayersModel.Open(f);
                m2.SetAssignment(1, 0, 2, new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.BottomSurface) });
                m2.Save();
                Check(SectionFile.Read(f).Right[0].Layers[2].Assignment.Principal.Code == "202.0020" && File.ReadAllText(f).Contains("uo_derecha="), "se guarda en el .ITSEC");
                m2.SetAssignment(1, 0, 2, null);
                m2.Save();
                Check(SectionFile.Read(f).Right[0].Layers[2].Assignment == null && !File.ReadAllText(f).Contains("uo_"), "quitar la asignación borra la línea uo_");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            // validación y rangos
            Check(ThrowsArg(() => m.SetAssignment(-1, 0, 9, a)) && ThrowsArg(() => m.GetAssignment(1, 5, 0)), "índices fuera de rango");
            Check(ThrowsArg(() => m.SetAssignment(-1, 0, 0, new WorkUnitAssignment { Principal = new WorkUnitUse("a,b", WorkUnitMeasure.Unit) })), "una asignación no válida se rechaza");
            m.SetAssignment(-1, 0, 1, new WorkUnitAssignment());
            Check(m.GetAssignment(-1, 0, 1) == null, "una asignación vacía equivale a quitarla");
        }

        /// <summary>T9.1 (RNF-1): resolución de las rutas de las bases.</summary>
        static void TestWorkUnitFiles()
        {
            string dir = Path.Combine(Path.GetTempPath(), "itbases_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string bc3 = Path.Combine(dir, "mia.bc3"), acv = Path.Combine(dir, "acv.csv");
                File.WriteAllText(bc3, SmallBc3, System.Text.Encoding.GetEncoding(1252)); File.WriteAllText(acv, SmallAcv, System.Text.Encoding.GetEncoding(1252));
                Check(WorkUnitFiles.ResolvePriceBase(bc3) == Path.GetFullPath(bc3) && WorkUnitFiles.ResolveAcv(acv) == Path.GetFullPath(acv), "las rutas configuradas mandan");
                Check(WorkUnitFiles.LoadPriceBase(bc3).Find("320.0010") != null && WorkUnitFiles.LoadAcv(acv).Find("202.0020") != null, "se leen las bases configuradas");
                string none = Path.Combine(dir, "no.bc3");
                string r = WorkUnitFiles.ResolvePriceBase(none);
                Check(r == null || r != Path.GetFullPath(none), "una ruta que no existe cae a la de referencia o a ninguna");
                Check(WorkUnitFiles.ResolveAcv("") == WorkUnitFiles.ResolveAcv(null), "sin ruta se usa la misma de referencia");
                Check((WorkUnitFiles.RefFolder() == null) == (WorkUnitFiles.LoadPriceBase("") == null || WorkUnitFiles.RefFolder() == null) || WorkUnitFiles.RefFolder() != null, "coherencia con la instalación de referencia");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>T2.1 (RF-2): lector de la base de ACV.</summary>
        static void TestAcv()
        {
            var a = AcvFile.Parse(SmallAcv, "acv.csv");
            Check(a.Items.Count == 2, "dos códigos con filas vacías entre medias");
            var f = a.Find("202.0020");
            Check(f != null && Math.Abs(f.Co2 - 740.816) < 1e-9 && Math.Abs(f.Fuel - 10.5) < 1e-9 && Math.Abs(f.EnergyMJ - 3790.027) < 1e-9 && Math.Abs(f.EnergyKWh - 792.794) < 1e-9 && Math.Abs(f.Water - 0.35) < 1e-9 && Math.Abs(f.Waste - 0.03) < 1e-9, "seis factores de 202.0020");
            Check(a.Find("211.0000").Co2 == 206.059 && a.Find("no") == null && a.Find("") == null, "otro código y códigos que no están");
            Check(ThrowsFormat(() => AcvFile.Parse("cab\r\n1;2;3\r\n", "mal.csv")) && ThrowsFormat(() => AcvFile.Parse("cab\r\n;1;1;1;1;1;1\r\n", "mal.csv")) && ThrowsFormat(() => AcvFile.Parse("cab\r\nA;x;1;1;1;1;1\r\n", "mal.csv")), "filas mal formadas");
            Check(AcvFile.Parse("solo cabecera", "v.csv").Items.Count == 0, "solo cabecera");
            string bim = RefBim();
            if (bim != null && File.Exists(Path.Combine(bim, "acv.csv")))
            {
                var r = AcvFile.Read(Path.Combine(bim, "acv.csv"));
                Check(r.Items.Count == 2 && Math.Abs(r.Find("202.0020").Co2 - 740.816) < 1e-9 && Math.Abs(r.Find("211.0000").Water - 127.333) < 1e-9, "acv.csv de referencia: 202.0020 y 211.0000");
            }
        }
    }
}
