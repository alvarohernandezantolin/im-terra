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
        /// <summary>Carpeta Config\es\BIM de REF (variable Iel programa de referencia_BIM o la instalación por defecto); null si no existe.</summary>
        static string REFBim()
        {
            string d = Environment.GetEnvironmentVariable("Iel programa de referencia_BIM");
            if (string.IsNullOrWhiteSpace(d)) d = @"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\BIM";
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

        /// <summary>T1.1 (RF-1): las bases reales de REF.</summary>
        static void TestBc3Real()
        {
            string bim = REFBim();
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
            string bim = REFBim();
            if (bim != null && File.Exists(Path.Combine(bim, "acv.csv")))
            {
                var r = AcvFile.Read(Path.Combine(bim, "acv.csv"));
                Check(r.Items.Count == 2 && Math.Abs(r.Find("202.0020").Co2 - 740.816) < 1e-9 && Math.Abs(r.Find("211.0000").Water - 127.333) < 1e-9, "acv.csv de REF: 202.0020 y 211.0000");
            }
        }
    }
}
