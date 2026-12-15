using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de las capas de firme, el catálogo y la medición de capas (spec 032b1). Oráculos de el programa de referencia en <c>_pruebas\firmes_032b</c> (§49).</summary>
    static partial class Program
    {
        static string F032(string file) { return Pruebas25(Path.Combine("firmes_032b", file)); }

        /// <summary>Carpeta Config\es\Secciones de REF (variable Iel programa de referencia_SECCIONES o la instalación por defecto); null si no existe.</summary>
        static string RefSecciones()
        {
            string d = Environment.GetEnvironmentVariable("Iel programa de referencia_SECCIONES");
            if (string.IsNullOrWhiteSpace(d)) d = @"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\Secciones";
            return Directory.Exists(d) ? d : null;
        }

        /// <summary>Una fila del fichero de datos de «Medición de Capas de Firme» de el programa de referencia (<c>$$$.fir</c>).</summary>
        sealed class FirRow
        {
            public double Pk, Area, Volume, FactorVolume;
            public string Layer;
        }

        static List<FirRow> ReadFir(string path, out double total)
        {
            var rows = new List<FirRow>();
            total = double.NaN;
            var inv = CultureInfo.InvariantCulture;
            foreach (string raw in File.ReadAllLines(path, System.Text.Encoding.GetEncoding(28591)))
            {
                string l = raw.TrimEnd();
                if (l.Length == 0) continue;
                if (l.StartsWith("Volumen Total", StringComparison.Ordinal)) { total = double.Parse(l.Substring(l.IndexOf(':') + 1).Replace("m3", "").Trim(), inv); continue; }
                string[] t = l.Split('\t');
                if (t.Length < 5) continue;
                rows.Add(new FirRow { Pk = double.Parse(t[0].Trim(), inv), Layer = t[1].Trim(), Area = double.Parse(t[2].Trim(), inv), Volume = double.Parse(t[3].Trim(), inv), FactorVolume = double.Parse(t[4].Trim(), inv) });
            }
            return rows;
        }

        /// <summary>Líneas de la capa CAPASFIRME de un volcado de dibujo: (x0, y0, x1, y1).</summary>
        static List<double[]> ReadLayerLines(string csv)
        {
            var list = new List<double[]>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(csv, System.Text.Encoding.GetEncoding(1252)))
            {
                string[] f = l.Split(';');
                if (f.Length < 5 || f[0] != "LINE" || f[1] != "CAPASFIRME") continue;
                string[] a = f[3].Split(','), b = f[4].Split(',');
                list.Add(new[] { double.Parse(a[0], inv), double.Parse(a[1], inv), double.Parse(b[0], inv), double.Parse(b[1], inv) });
            }
            return list;
        }

        static TypicalSection SectionWithLayers()
        {
            var s = TypicalSection.Solera();
            s.FirmThickness = 0.67;
            s.Left[0].Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.2));
            s.Left[0].Layers.Add(new PavementLayer("Gravacemento", "GC", 0.22));
            s.Left[0].Layers.Add(new PavementLayer("Suelocemento", "SC", 0.25));
            s.Right[0].Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.2));
            s.Right[1].Layers.Add(new PavementLayer("Zahorra Art.", "ZA", 0.3));
            return s;
        }

        /// <summary>T1.1 (RF-1): las capas de firme en el .ITSEC (ida y vuelta y ficheros anteriores).</summary>
        static void TestPavementLayersFile()
        {
            var s = SectionWithLayers();
            string text = SectionFile.ToText(s);
            Check(text.Contains("capas_izquierda=Mezcla B.,MB,0.2;Gravacemento,GC,0.22;Suelocemento,SC,0.25||") && text.Contains("capas_derecha=Mezcla B.,MB,0.2|Zahorra Art.,ZA,0.3|"), "bloque de capas: " + text);
            var back = SectionFile.Parse(text);
            Check(back.Left[0].Layers.Count == 3 && back.Left[0].Layers[1].Name == "Gravacemento" && back.Left[0].Layers[1].Material == "GC" && back.Left[0].Layers[1].Thickness == 0.22
                && back.Left[1].Layers.Count == 0 && back.Right[1].Layers.Count == 1 && back.Right[1].Layers[0].Material == "ZA", "ida y vuelta de las capas");
            Check(SectionFile.ToText(back) == text, "escribir de nuevo da el mismo texto");

            // Sin capas: igual que antes (sin líneas nuevas) y un .ITSEC anterior se lee y se escribe idéntico
            var plain = TypicalSection.Solera();
            string old = SectionFile.ToText(plain);
            Check(!old.Contains("capas_"), "sin capas no se escribe el bloque");
            var parsed = SectionFile.Parse(old);
            Check(parsed.Left.All(v => v.Layers.Count == 0) && SectionFile.ToText(parsed) == old, "un .ITSEC anterior se lee y se escribe idéntico");
            string oldFixed = "# Seccion tipo de IM-Terra\r\nizquierda=" + SectionText.FormatVectors(plain.Left) + "\r\nderecha=" + SectionText.FormatVectors(plain.Right)
                + "\r\nfirme=0.4\r\nsubrasante=4\r\ntalud_firme=1.5\r\ndesmonte=" + SectionText.FormatSlopes(plain.Cut) + "\r\nterraplen=" + SectionText.FormatSlopes(plain.Fill) + "\r\ndistancia_maxima=60\r\n";
            Check(SectionFile.ToText(SectionFile.Parse(oldFixed)) == oldFixed, "un fichero escrito a mano sin capas se escribe igual");

            // Errores
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("Gravacemento,GC,0.22", "Gravacemento,GC"))), "capa con dos campos");
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("capas_derecha=Mezcla B.,MB,0.2|Zahorra Art.,ZA,0.3|", "capas_derecha=Mezcla B.,MB,0.2|Zahorra Art.,ZA,0.3"))), "menos vectores que los de la sección");
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("0.22", "abc"))), "espesor no numérico");
            Check(ThrowsFormat(() => SectionFile.Parse(text.Replace("firme=0.67", "firme=0.3"))), "capas que superan el firme al leer");
        }

        /// <summary>T1.1 (RF-2): validación de las capas con los mensajes del manual.</summary>
        static void TestPavementValidation()
        {
            Check(SectionWithLayers().Left[0].Layers.Count == 3, "caso base");
            var ok = SectionWithLayers(); ok.Validate();
            var tooThick = SectionWithLayers(); tooThick.FirmThickness = 0.5;
            Check(ThrowsArg(() => tooThick.Validate()), "suma de capas mayor que el firme");
            try { tooThick.Validate(); } catch (ArgumentException e) { Check(e.Message.Contains("El espesor de firme debe de ser igual o superior al de sus capas de firme") && e.Message.Contains("izquierda"), "mensaje del manual con el vector: " + e.Message); }
            var edge = SectionWithLayers(); edge.FirmThickness = 0.67; edge.Validate();

            var zero = SectionWithLayers(); zero.Left[0].Layers[0].Thickness = 0;
            Check(ThrowsArg(() => zero.Validate()), "espesor 0");
            var neg = SectionWithLayers(); neg.Left[0].Layers[0].Thickness = -0.1;
            Check(ThrowsArg(() => neg.Validate()), "espesor negativo");
            var nan = SectionWithLayers(); nan.Left[0].Layers[0].Thickness = double.NaN;
            Check(ThrowsArg(() => nan.Validate()), "espesor no finito");
            var sep = SectionWithLayers(); sep.Left[0].Layers[0].Name = "Mezcla, B.";
            Check(ThrowsArg(() => sep.Validate()), "nombre con coma");
            var pipe = SectionWithLayers(); pipe.Left[0].Layers[0].Material = "M|B";
            Check(ThrowsArg(() => pipe.Validate()), "material con barra");
            var empty = SectionWithLayers(); empty.Left[0].Layers[0].Material = " ";
            Check(ThrowsArg(() => empty.Validate()), "capa sin material");
            Check(ThrowsArgNull(() => PavementCheck.Validate(null)), "sin sección");
        }

        /// <summary>Sección «firme» de Ejemplo10 (§49): plataforma plana de 12,0227 a la izquierda y 8,9492 a la derecha, tres capas 0,20 / 0,22 / 0,25 y talud de firme 1,5.</summary>
        static TypicalSection FirmeSection()
        {
            var s = new TypicalSection { FirmThickness = 0.67, FirmRatio = 1.5 };
            s.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 12.0227, SlopePercent = 0, Superelevated = false });
            s.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 8.9492, SlopePercent = 0, Superelevated = false });
            foreach (var v in new[] { s.Left[0], s.Right[0] })
            {
                v.Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.20));
                v.Layers.Add(new PavementLayer("Gravacemento", "GC", 0.22));
                v.Layers.Add(new PavementLayer("Suelocemento", "SC", 0.25));
            }
            return s;
        }

        static string SegKey(double x0, double z0, double x1, double z1)
        {
            if (x1 < x0 || (x1 == x0 && z1 < z0)) { var tx = x0; x0 = x1; x1 = tx; var tz = z0; z0 = z1; z1 = tz; }
            return x0.ToString("0.000", CultureInfo.InvariantCulture) + "," + z0.ToString("0.000", CultureInfo.InvariantCulture) + ">" + x1.ToString("0.000", CultureInfo.InvariantCulture) + "," + z1.ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>T2.1 (RF-4): las líneas de capa de el programa de referencia (dib_capas_ej10.csv, primer perfil) a 1 mm.</summary>
        static void TestPavementGeometryOracle()
        {
            var sec = FirmeSection();
            var ps = PavementGeometry.Build(sec, 0, 202.5071, 0, 0, 0, 0);
            Check(ps.Layers.Count == 6, "seis capas (3 por lado): " + ps.Layers.Count);
            Check(ps.Boundaries.Count == 8, "ocho segmentos de separación (2 líneas × 4 tramos): " + ps.Boundaries.Count);
            // por construcción, sin oráculo: la capa superior tiene profundidad 0 y 0,20
            Check(Math.Abs(ps.Layers[0].Top) < 1e-12 && Math.Abs(ps.Layers[0].Bottom - 0.2) < 1e-12 && Math.Abs(ps.Layers[2].Bottom - 0.67) < 1e-9, "profundidades acumuladas");
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(F032("dib_capas_ej10.csv"))) return;
                const double axisX = 36.1113;
                var want = new List<string>();
                foreach (var l in ReadLayerLines(F032("dib_capas_ej10.csv")))
                    if (Math.Abs(l[1] - 202.0871) < 1e-3 || Math.Abs(l[1] - 202.3071) < 1e-3) want.Add(SegKey(l[0] - axisX, l[1], l[2] - axisX, l[3]));
                Check(want.Count == 8, "ocho líneas del primer perfil en el oráculo: " + want.Count);
                var got = ps.Boundaries.Select(b => SegKey(b.X0, b.Z0, b.X1, b.Z1)).ToList();
                foreach (string w in want) Check(got.Contains(w), "falta la línea " + w + " entre: " + string.Join(" ", got));
            });
        }

        /// <summary>T3.1 (RF-5): superficie de cada capa (oráculo 4,254 / 4,818 / 5,652) y propiedades.</summary>
        static void TestPavementAreaOracle()
        {
            var ps = PavementGeometry.Build(FirmeSection(), 0, 202.5071, 0, 0, 0, 0);
            Func<string, double> area = m => ps.Layers.Where(l => l.Material == m).Sum(l => l.Area);
            Check(Math.Abs(area("MB") - 4.254) < 1e-3 && Math.Abs(area("GC") - 4.818) < 1e-3 && Math.Abs(area("SC") - 5.652) < 1e-3, "superficies 4,254 / 4,818 / 5,652: " + area("MB").ToString("0.0000") + " " + area("GC").ToString("0.0000") + " " + area("SC").ToString("0.0000"));
            // el firme completo en una sola capa de 0,67 tiene la suma de las tres
            var one = FirmeSection(); foreach (var v in new[] { one.Left[0], one.Right[0] }) { v.Layers.Clear(); v.Layers.Add(new PavementLayer("Firme", "FI", 0.67)); }
            Check(Math.Abs(PavementGeometry.Build(one, 0, 100, 0, 0, 0, 0).Layers.Sum(l => l.Area) - ps.Layers.Sum(l => l.Area)) < 1e-9, "la suma de las capas = el firme completo");
            // talud 0: rectángulo ancho × espesor
            var flat = FirmeSection(); flat.FirmRatio = 1e-9;
            var pf = PavementGeometry.Build(flat, 0, 100, 0, 0, 0, 0);
            Check(Math.Abs(pf.Layers.Where(l => l.Material == "MB").Sum(l => l.Area) - (12.0227 + 8.9492) * 0.2) < 1e-6, "talud 0: ancho × espesor");
            // un vector con pendiente: paralelogramo (ancho × espesor vertical); sin capas en el exterior no hay talud
            var sl = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1.5 };
            sl.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
            sl.Left.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 1.5, SlopePercent = -4 });
            sl.Left[0].Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.1));
            sl.Left[0].Layers.Add(new PavementLayer("Zahorra", "ZA", 0.3));
            var pl = PavementGeometry.Build(sl, 10, 100, -5, 0, 0, 0);
            Check(Math.Abs(pl.Layers[0].Area - 3.5 * 0.1) < 1e-9 && Math.Abs(pl.Layers[1].Area - 3.5 * 0.3) < 1e-9, "vector con peralte: ancho × espesor y sin talud (no es el último): " + pl.Layers[0].Area + " " + pl.Layers[1].Area);
            Check(pl.Boundaries.Count == 1 && pl.Layers.All(l => l.Side == -1), "una línea entre las dos capas");
            // con capas también en el último vector, el talud suma a la capa
            sl.Left[1].Layers.Add(new PavementLayer("Zahorra", "ZA", 0.2));
            var pt = PavementGeometry.Build(sl, 10, 100, -5, 0, 0, 0);
            double expected = 1.5 * 0.2 + 1.5 * (0 + 0.2) / 2 * 0.2;
            Check(Math.Abs(pt.Layers[2].Area - expected) < 1e-9, "último vector con talud: " + pt.Layers[2].Area + " frente a " + expected);
            // sobreancho: se suma al último carril
            var wide = PavementGeometry.Build(sl, 10, 100, -5, 0, 0.5, 0);
            Check(Math.Abs(wide.Layers[0].Area - 4.0 * 0.1) < 1e-9, "sobreancho de 0,5 al carril: " + wide.Layers[0].Area);
            // sección sin capas: nada
            Check(PavementGeometry.Build(TypicalSection.Solera(), 0, 100, -2, -2, 0, 0).Layers.Count == 0, "sin capas no hay capas");
            Check(ThrowsArg(() => PavementGeometry.Build(null, 0, 0, 0, 0, 0, 0)), "sin sección");
            Check(Math.Abs(PavementGeometry.PolygonArea(new List<double[]> { new[] { 0.0, 0 }, new[] { 4.0, 0 }, new[] { 4.0, 3 }, new[] { 0.0, 3 } }) - 12) < 1e-12, "área de un rectángulo 4 × 3");
        }

        static Func<double, PavementSection> ConstSection()
        {
            var sec = FirmeSection();
            return pk => PavementGeometry.Build(sec, pk, 202.5071, 0, 0, 0, 0);
        }

        /// <summary>T4.1 (RF-6): volúmenes frente al .fir de el programa de referencia (116 PK); Mezcla B. documentada.</summary>
        static void TestPavementVolumeOracle()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(F032("med_capas_ej10_porPK_defecto.fir"))) return;
                double total;
                var want = ReadFir(F032("med_capas_ej10_porPK_defecto.fir"), out total);
                var pks = want.Select(r => r.Pk).Distinct().OrderBy(p => p).ToList();
                var factors = new Dictionary<string, double>();
                foreach (var g in want.GroupBy(r => r.Layer)) factors[g.Key] = g.First().FactorVolume / g.First().Volume;
                var opt = new PavementMeasureOptions { FactorOverride = m => m == "MB" ? factors["Mezcla B."] : m == "GC" ? factors["Gravacemento"] : factors["Suelocemento"] };
                var res = PavementMeasure.Measure(pks, ConstSection(), opt);
                Check(res.Rows.Count == 348, "348 filas: " + res.Rows.Count);
                foreach (var w in want)
                {
                    var r = res.Rows.First(q => Math.Abs(q.Pk - w.Pk) < 1e-9 && q.Layer == w.Layer);
                    Check(Math.Abs(r.Area - w.Area) < 1e-3, w.Layer + " superficie en " + w.Pk);
                    // Mezcla B.: el programa de referencia da la mitad (reserva, spec 032b D-6): se documenta y no se reproduce
                    double expectedVolume = w.Layer == "Mezcla B." ? w.Volume * 2 : w.Volume;
                    Check(Math.Abs(r.Volume - expectedVolume) < 2e-3 * Math.Max(1, expectedVolume / 20), w.Layer + " volumen en " + w.Pk + ": " + r.Volume + " frente a " + expectedVolume);
                    double expectedF = w.Layer == "Mezcla B." ? w.FactorVolume * 2 : w.FactorVolume;
                    Check(Math.Abs(r.FactorVolume - expectedF) < 0.03 * Math.Max(1, expectedF / 20), w.Layer + " volumen con factor en " + w.Pk);
                }
                Check(res.Rows.Where(r => r.Pk == pks.Last()).All(r => r.Volume == 0), "el último P.K. vale 0");
                double sinMezcla = res.Rows.Where(r => r.Layer != "Mezcla B.").Sum(r => r.Volume) + res.Rows.Where(r => r.Layer == "Mezcla B.").Sum(r => r.Volume) / 2;
                Check(Math.Abs(sinMezcla - total) < 0.1, "total de el programa de referencia con Mezcla B. a la mitad: " + sinMezcla.ToString("0.000"));
            });
            // casos construidos: áreas medias y prismatoide con secciones que cambian
            var s1 = FirmeSection();
            Func<double, PavementSection> lin = pk =>
            {
                var s = FirmeSection(); s.Left[0].Dx = 10 + pk / 10; // ancho creciente
                return PavementGeometry.Build(s, pk, 100, 0, 0, 0, 0);
            };
            var two = new List<double> { 0, 10 };
            var vn = PavementMeasure.Measure(two, lin, new PavementMeasureOptions { Rule = VolumeRule.NextDistance });
            var vm = PavementMeasure.Measure(two, lin, new PavementMeasureOptions { Rule = VolumeRule.MeanAreas });
            var vp = PavementMeasure.Measure(two, lin, new PavementMeasureOptions { Rule = VolumeRule.Prismatoid });
            double a0 = vn.Rows[0].Area, a1 = PavementMeasure.Areas(lin(10), null)[0].Area;
            Check(Math.Abs(vn.Rows[0].Volume - a0 * 10) < 1e-9, "distancia al siguiente");
            Check(Math.Abs(vm.Rows[0].Volume - (a0 + a1) / 2 * 10) < 1e-9, "áreas medias");
            Check(Math.Abs(vp.Rows[0].Volume - vm.Rows[0].Volume) < 1e-9, "prismatoide = áreas medias si la variación es lineal: " + vp.Rows[0].Volume + " " + vm.Rows[0].Volume);
            // lista de P.K.
            var l = PavementMeasure.PkList(0, 12, 5, new[] { 7.5, 5.0, 20 });
            Check(l.SequenceEqual(new[] { 0, 5, 7.5, 10, 12 }), "lista de P.K.: " + string.Join(" ", l));
            Check(PavementMeasure.PkList(2, 2, 5, null).Count == 1, "un solo P.K.");
            Check(ThrowsArg(() => PavementMeasure.PkList(5, 1, 5, null)) && ThrowsArg(() => PavementMeasure.PkList(0, 10, 0, null)), "rango e intervalo no válidos");
            Check(ThrowsArg(() => PavementMeasure.Measure(new List<double>(), lin, null)), "sin P.K.");
            // rendimiento (RNF-2): 10 000 P.K.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = PavementMeasure.Measure(PavementMeasure.PkList(0, 49995, 5, null), ConstSection(), null);
            Check(sw.Elapsed.TotalSeconds < 5 && big.Rows.Count == 30000, "10 000 P.K. en " + sw.Elapsed.TotalSeconds.ToString("0.00") + " s");
            // bermas
            var vs = FirmeSection(); vs.Right.Add(new PlatformVector { Kind = PlatformKind.Verge, Dx = 1, SlopePercent = 0 });
            vs.Right[1].Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.2));
            var psv = PavementGeometry.Build(vs, 0, 100, 0, 0, 0, 0);
            Check(PavementMeasure.Areas(psv, new PavementMeasureOptions { IncludeVerges = false }).First(r => r.Layer == "Mezcla B.").Area < PavementMeasure.Areas(psv, null).First(r => r.Layer == "Mezcla B.").Area, "sin bermas la superficie es menor");
        }

        /// <summary>T5.1 (RF-3): sección del catálogo aplicada a un vector.</summary>
        static void TestPavementCatalogApply()
        {
            var cat = CatFile.Parse("*Normativa: prueba\r\nT-1,MB 0.20,GC 0.22,SC 0.25\r\nT-2,XX 0.30\r\n", "cat");
            var lib = MtrFile.Parse("1,1,1.1,Mezcla B.,MB\r\n2,1,1.2,Gravacemento,GC\r\n3,1,1.3,Suelocemento,SC\r\n", "mtr");
            var v = new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5 };
            v.Layers.Add(new PavementLayer("Vieja", "VI", 1));
            var w = CatFile.Apply(cat, "t-1", lib, v, 0.67);
            Check(w.Count == 0 && v.Layers.Count == 3, "T-1 sin avisos y con tres capas (sustituye las anteriores): " + string.Join("|", w));
            Check(v.Layers[0].Name == "Mezcla B." && v.Layers[0].Material == "MB" && v.Layers[2].Name == "Suelocemento" && Math.Abs(v.Layers[1].Thickness - 0.22) < 1e-12, "nombres, abreviaturas y espesores");
            w = CatFile.Apply(cat, "T-2", lib, v, 0.2);
            Check(w.Count == 2 && v.Layers.Count == 1 && v.Layers[0].Name == "XX", "abreviatura desconocida y suma mayor que el firme: " + string.Join("|", w));
            Check(ThrowsArg(() => CatFile.Apply(cat, "NO", lib, v, 1)) && ThrowsArg(() => CatFile.Apply(cat, "T-1", lib, null, 1)), "sección inexistente y vector nulo");
            RunRoadData(() =>
            {
                string dir = RefSecciones();
                if (dir == null || !File.Exists(Path.Combine(dir, "firmes.cat")) || !File.Exists(Path.Combine(dir, "REF.mtr"))) return;
                var vv = new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5 };
                var ww = CatFile.Apply(CatFile.Read(Path.Combine(dir, "firmes.cat")), "T00-E3-0033", MtrFile.Read(Path.Combine(dir, "REF.mtr")), vv, 0.67);
                Check(ww.Count == 0 && vv.Layers.Select(l => l.Name).SequenceEqual(new[] { "Mezcla B.", "Gravacemento", "Suelocemento" }) && Math.Abs(vv.Layers.Sum(l => l.Thickness) - 0.67) < 1e-9, "T00-E3-0033 da las tres capas del oráculo: " + string.Join("|", ww));
            });
        }

        /// <summary>T7.1 (RF-6, RF-9): medición de un segmento con el eje y la rasante reales de Ejemplo10: los 116 P.K. del oráculo salen solos.</summary>
        static void TestPavementSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(F032("med_capas_ej10_porPK_defecto.fir"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "itfirme_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), FirmeSection());
                    var files = new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") }, { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }
                    };
                    var seg = SegmentFiles.FromFiles("firme", dir, files);
                    List<double> pks;
                    var res = PavementSegment.Measure(seg, dir, new PavementSegmentOptions { Interval = 5 }, out pks);
                    double total;
                    var want = ReadFir(F032("med_capas_ej10_porPK_defecto.fir"), out total);
                    var wantPks = want.Select(r => r.Pk).Distinct().OrderBy(p => p).ToList();
                    Check(pks.Count == wantPks.Count && pks.Zip(wantPks, (a, b) => Math.Abs(a - b) < 0.0015).All(x => x), "los P.K. del segmento coinciden con los de el programa de referencia: " + pks.Count + " frente a " + wantPks.Count + "; sobran " + string.Join(" ", pks.Where(p => !wantPks.Any(q => Math.Abs(p - q) < 0.0015)).Select(p => p.ToString("0.000"))) + "; faltan " + string.Join(" ", wantPks.Where(p => !pks.Any(q => Math.Abs(p - q) < 0.0015)).Select(p => p.ToString("0.000"))));
                    foreach (var w in want.Where(r => r.Layer != "Mezcla B."))
                    {
                        var r = res.Rows.First(q => Math.Abs(q.Pk - w.Pk) < 0.0015 && q.Layer == w.Layer);
                        Check(Math.Abs(r.Volume - w.Volume) < 0.01, w.Layer + " volumen en " + w.Pk + ": " + r.Volume + " frente a " + w.Volume);
                    }
                    // sin capas, sin rasante y rango no válido
                    var plain = TypicalSection.Solera();
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), plain);
                    List<double> unused;
                    Check(Throws(() => PavementSegment.Measure(SegmentFiles.Load(seg, dir), new PavementSegmentOptions(), out unused)), "una sección sin capas se rechaza");
                    Check(ThrowsArg(() => PavementSegment.Pks(SegmentFiles.Load(seg, dir), new PavementSegmentOptions { PkStart = 400, PkEnd = 300 })), "rango no válido");
                    Check(ThrowsArg(() => PavementSegment.Pks(SegmentFiles.Load(seg, dir), new PavementSegmentOptions { Interval = 0, Singular = false })), "sin intervalo ni singulares");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
        }

        /// <summary>T6.1 (RF-9, RF-2): lógica del cuadro de capas sin ventana.</summary>
        static void TestPavementLayersModel()
        {
            var orig = FirmeSection();
            var m = new PavementLayersModel(orig);
            Check(m.VectorCount(-1) == 1 && m.VectorCount(1) == 1 && m.Label(-1, 0).StartsWith("Izquierda 1 · Carril"), "vectores y etiqueta: " + m.Label(-1, 0));
            m.Remove(-1, 0, 2);
            Check(orig.Left[0].Layers.Count == 3 && m.Layers(-1, 0).Count == 2, "trabaja sobre una copia");
            Check(Math.Abs(m.Sum(-1, 0) - 0.42) < 1e-9 && m.Check() == null, "suma 0,42 y válida");
            m.Add(-1, 0, new PavementLayer("Extra", "XX", 0.5));
            Check(m.Check() != null && m.Check().Contains("espesor de firme"), "suma mayor que el firme: " + m.Check());
            Check(ThrowsInvalid(() => m.Save(Path.Combine(Path.GetTempPath(), "nunca.itsec"))), "no se guarda si no es válida");
            Check(m.Move(-1, 0, 2, -1) == 1 && m.Layers(-1, 0)[1].Name == "Extra" && m.Move(-1, 0, 0, -1) == 0, "mover una capa");
            Check(ThrowsArg(() => m.Remove(-1, 0, 9)) && ThrowsArg(() => m.Add(-1, 5, new PavementLayer("a", "b", 1))), "índices fuera de rango");
            m.Remove(-1, 0, 1);
            m.Replace(-1, 0, 0, new PavementLayer("Mezcla", "MB", 0.3));
            Check(m.Check() == null && m.Layers(-1, 0)[0].Thickness == 0.3, "reemplazar una capa");
            var cat = CatFile.Parse("T-1,MB 0.20,GC 0.22,SC 0.25\r\n", "c");
            var w = m.ApplyCatalogToKind(cat, null, "T-1", PlatformKind.Lane);
            Check(m.Layers(-1, 0).Count == 3 && m.Layers(1, 0).Count == 3 && w.Count == 3, "catálogo a todos los carriles; un aviso por material sin librería: " + w.Count);
            Check(m.ApplyCatalog(cat, MtrFile.Parse("1,1,1,Mezcla B.,MB\r\n", "m"), "T-1", 1, 0).Count == 2, "avisos de materiales que faltan en la librería");
            string dir = Path.Combine(Path.GetTempPath(), "itcapas_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "s.itsec");
                SectionFile.Write(f, TypicalSection.Solera());
                var m2 = PavementLayersModel.Open(f);
                m2.Section.FirmThickness = 0.7;
                m2.Add(-1, 0, new PavementLayer("Mezcla B.", "MB", 0.2));
                string saved = m2.Save();
                Check(saved == Path.GetFullPath(f) && File.Exists(Path.ChangeExtension(f, ".BAK")), "guarda con copia .BAK");
                Check(SectionFile.Read(f).Left[0].Layers.Count == 1, "la capa queda en el .ITSEC");
                bool noFile = false; try { PavementLayersModel.Open(Path.Combine(dir, "no.itsec")); } catch (FileNotFoundException) { noFile = true; }
                Check(noFile, "fichero inexistente");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        static bool ThrowsInvalid(Action a) { try { a(); return false; } catch (InvalidOperationException) { return true; } }

        /// <summary>Una fila del listado «Mediciones de Firmes» de el programa de referencia (<c>med_firmes_ej10.txt</c>); NaN = celda vacía.</summary>
        sealed class MedRow
        {
            public double Pk = double.NaN;      // NaN en las filas de acumulado
            public double[] V = new double[8];  // LBII, LBID, LBEI, LBED, S.CALZADA, S.ARCEN I, S.ARCEN D, VOL.FIRME
        }

        /// <summary>Lee el listado exportado: columnas de ancho fijo según la línea de guiones; devuelve las filas y la tabla de totales (clave → valor).</summary>
        static List<MedRow> ReadMed(string path, Dictionary<string, double> totals)
        {
            var rows = new List<MedRow>();
            var inv = CultureInfo.InvariantCulture;
            var lines = File.ReadAllLines(path, new System.Text.UTF8Encoding(false));
            int dash = Array.FindIndex(lines, l => l.TrimStart().StartsWith("-------", StringComparison.Ordinal));
            var cols = new List<int[]>();
            for (int i = 0, s = -1; i <= lines[dash].Length; i++)
            {
                bool d = i < lines[dash].Length && lines[dash][i] == '-';
                if (d && s < 0) s = i;
                if (!d && s >= 0) { cols.Add(new[] { s, i - s }); s = -1; }
            }
            Func<string, int, double> cell = (l, c) =>
            {
                int a = cols[c][0], n = cols[c][1];
                if (l.Length <= a) return double.NaN;
                string t = l.Substring(a, Math.Min(n, l.Length - a)).Trim();
                return t.Length == 0 ? double.NaN : double.Parse(t, inv);
            };
            int k = dash + 1;
            for (; k < lines.Length && lines[k].Trim().Length > 0; k++)
            {
                var r = new MedRow { Pk = cell(lines[k], 0) };
                for (int c = 0; c < 8; c++) r.V[c] = cell(lines[k], c + 1);
                rows.Add(r);
            }
            for (k++; k < lines.Length; k++)
            {
                string l = lines[k].Trim();
                if (l.Length == 0 || l.StartsWith("TOTALES") || l.StartsWith("---")) continue;
                int sp = l.LastIndexOf(' ');
                totals[l.Substring(0, sp).Trim()] = double.Parse(l.Substring(sp + 1), inv);
            }
            return rows;
        }

        /// <summary>Un perfil del volcado de dibujo con capas: x del eje, cota del terreno en el eje (y del dibujo) y las líneas de CAPASFIRME.</summary>
        sealed class DrawnFirmLayers
        {
            public double AxisX, TerrainAxisY;
            public List<double[]> Lines = new List<double[]>();
        }

        static List<DrawnFirmLayers> ReadDrawnLayers(string csv)
        {
            var res = new List<DrawnFirmLayers>();
            var inv = CultureInfo.InvariantCulture;
            var axes = new List<double>(); var terrains = new List<List<double[]>>(); var layerLines = new List<double[]>();
            foreach (string l in File.ReadAllLines(csv, System.Text.Encoding.GetEncoding(1252)))
            {
                string[] f = l.Split(';');
                if (f.Length < 5) continue;
                if (f[0] == "LINE" && f[1] == "PERTRAN-EJE") axes.Add(double.Parse(f[3].Split(',')[0], inv));
                else if (f[0] == "LINE" && f[1] == "CAPASFIRME") layerLines.Add(new[] { double.Parse(f[3].Split(',')[0], inv), double.Parse(f[3].Split(',')[1], inv), double.Parse(f[4].Split(',')[0], inv), double.Parse(f[4].Split(',')[1], inv) });
                else if (f[0] == "POLYLINE" && f[1] == "PERTRAN-TERRENO") terrains.Add(f[5].Split('|').Select(p => p.Split(',')).Select(p => new[] { double.Parse(p[0], inv), double.Parse(p[1], inv) }).ToList());
            }
            for (int i = 0; i < axes.Count; i++)
            {
                var d = new DrawnFirmLayers { AxisX = axes[i] };
                var t = terrains[i];
                for (int j = 0; j + 1 < t.Count; j++)
                    if (t[j][0] <= d.AxisX && d.AxisX <= t[j + 1][0]) { d.TerrainAxisY = t[j][1] + (t[j + 1][1] - t[j][1]) * (d.AxisX - t[j][0]) / (t[j + 1][0] - t[j][0]); break; }
                d.Lines.AddRange(layerLines.Skip(i * 8).Take(8));
                res.Add(d);
            }
            return res;
        }

        /// <summary>T0.1 (spec 032b2): los cargadores de los oráculos de Mediciones de Firmes y del dibujo de capas.</summary>
        static void TestMedicionesOracleFiles()
        {
            RunRoadData(() =>
            {
                string f = F032("med_firmes_ej10.txt");
                if (Pruebas25Dir == null || !File.Exists(f)) return;
                var totals = new Dictionary<string, double>();
                var rows = ReadMed(f, totals);
                var tramos = rows.Where(r => !double.IsNaN(r.Pk)).ToList();
                Check(tramos.Count == 115 && rows.Count == 230, "115 tramos con su fila de acumulado (116 PK sin el último): " + tramos.Count + " / " + rows.Count);
                Check(Math.Abs(tramos[0].V[4] - 104.859) < 1e-9 && Math.Abs(tramos[0].V[7] - 66.252) < 1e-9, "primer tramo: calzada 104,859 y firme 66,252");
                var last = tramos[tramos.Count - 1];
                Check(last.Pk == 505 && double.IsNaN(last.V[4]) && Math.Abs(last.V[7] - 27.389) < 1e-9, "último tramo: superficies vacías y volumen 27,389");
                Check(Math.Abs(rows[rows.Count - 1].V[4] - 10634.136) < 1e-9 && Math.Abs(rows[rows.Count - 1].V[7] - 6718.818) < 1e-9, "acumulado final 10634,136 y 6718,818");
                Check(Math.Abs(totals["Superficie de Calzada"] - 10634.136) < 1e-9 && Math.Abs(totals["Volumen de Firme"] - 6718.818) < 1e-9 && totals.Count == 8, "tabla de totales: " + totals.Count + " filas");
            });
            RunRoadData(() =>
            {
                string f = F032("dib_capas_ej10.csv");
                if (Pruebas25Dir == null || !File.Exists(f)) return;
                var d = ReadDrawnLayers(f);
                Check(d.Count == 3 && d.All(x => x.Lines.Count == 8), "tres perfiles con ocho líneas cada uno");
                Check(Math.Abs(d[0].AxisX - 36.1113) < 1e-9 && Math.Abs(d[0].TerrainAxisY - 201.9203) < 1e-9, "primer perfil: eje 36,1113 y terreno 201,9203 en el eje");
            });
        }

        static Func<double, MedicionesSection> MedSections(TypicalSection sec) { return pk => PavementMediciones.Section(sec, pk, 202.5071, 0, 0, 0, 0); }

        /// <summary>T1.1 (RF-1 a RF-4): Mediciones de Firmes frente a el programa de referencia en Ejemplo10, propiedades y bandas con arcén.</summary>
        static void TestMedicionesTable()
        {
            RunRoadData(() =>
            {
                string f = F032("med_firmes_ej10.txt");
                if (Pruebas25Dir == null || !File.Exists(f)) return;
                var totals = new Dictionary<string, double>();
                var want = ReadMed(f, totals);
                var pks = ReadFir(F032("med_capas_ej10_porPK_defecto.fir"), out double unused).Select(r => r.Pk).Distinct().OrderBy(p => p).ToList();
                var res = PavementMediciones.Build(pks, MedSections(FirmeSection()));
                var tramos = want.Where(r => !double.IsNaN(r.Pk)).ToList();
                Check(res.Rows.Count == tramos.Count && res.Rows.Count == 115, "115 tramos: " + res.Rows.Count);
                for (int i = 0; i < tramos.Count; i++)
                {
                    var r = res.Rows[i]; var w = tramos[i]; var wa = want[2 * i + 1];
                    Check(Math.Abs(r.Pk - w.Pk) < 0.0015, "PK del tramo " + i);
                    Check(double.IsNaN(w.V[4]) ? double.IsNaN(r.Tramo[4]) : Math.Abs(r.Tramo[4] - w.V[4]) < 1.5e-3, "calzada del tramo " + w.Pk + ": " + r.Tramo[4] + " frente a " + w.V[4]);
                    Check(Math.Abs(r.Acc[4] - wa.V[4]) < 0.002 + 6e-4 * (i + 1), "calzada acumulada en " + w.Pk + ": " + r.Acc[4] + " frente a " + wa.V[4]);
                    Check(r.Tramo.Skip(0).Take(4).All(x => double.IsNaN(x) || x == 0) && (double.IsNaN(r.Tramo[5]) || r.Tramo[5] == 0), "bandas y arcenes a 0 sin arcén");
                    // volumen de firme: diferencia declarada del 10 % con el programa de referencia (D-2)
                    Check(Math.Abs(r.Tramo[7] / w.V[7] - 1) < 0.12 && r.Tramo[7] > w.V[7], "volumen de firme en " + w.Pk + " dentro del 12 % por encima: " + r.Tramo[7] + " frente a " + w.V[7]);
                }
                Check(double.IsNaN(res.Rows[res.Rows.Count - 1].Tramo[4]) && res.Rows[res.Rows.Count - 1].Tramo[7] > 0, "último tramo con celdas de superficie vacías y volumen");
                Check(Math.Abs(res.Totals[4] - totals["Superficie de Calzada"]) < 0.08, "calzada total 10634,136: " + res.Totals[4]);
                // factor de volumen 0,9 (spec 032b2, D-5): el volumen de cada tramo cuadra con el programa de referencia a 0,15 % y el total a 1 m3
                var f9 = PavementMediciones.Build(pks, MedSections(FirmeSection()), 0.9);
                for (int i = 0; i < tramos.Count; i++) Check(Math.Abs(f9.Rows[i].Tramo[7] - tramos[i].V[7]) <= 0.0015 * tramos[i].V[7] + 0.001, "volumen con factor 0,9 en " + tramos[i].Pk + ": " + f9.Rows[i].Tramo[7] + " frente a " + tramos[i].V[7]);
                Check(Math.Abs(f9.Totals[7] - totals["Volumen de Firme"]) < 1.0, "volumen total con factor 0,9: " + f9.Totals[7] + " frente a " + totals["Volumen de Firme"]);
                Check(Math.Abs(PavementMediciones.Build(pks, MedSections(FirmeSection()), 0).Totals[7]) < 1e-12 && ThrowsArg(() => PavementMediciones.Build(pks, MedSections(FirmeSection()), -1)), "factor 0 anula el volumen y uno negativo se rechaza");
            });
            // propiedades con una sección construida: carril 3,5 + arcén 1,5 a cada lado, tres capas, firme 0,5
            var s = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1.5 };
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 1.5, SlopePercent = -4 });
                side[0].Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.2)); side[0].Layers.Add(new PavementLayer("Zahorra", "ZA", 0.3));
                side[1].Layers.Add(new PavementLayer("Zahorra", "ZA", 0.3));
            }
            var pk4 = new List<double> { 0, 10, 25, 30 };
            var m = PavementMediciones.Build(pk4, MedSections(s));
            Check(m.Rows.Count == 3 && Math.Abs(m.Rows[0].Tramo[2] - 10) < 1e-9 && Math.Abs(m.Rows[1].Tramo[3] - 15) < 1e-9 && m.Rows[0].Tramo[0] == 0 && m.Rows[0].Tramo[1] == 0, "bandas exteriores = distancia; las interiores 0");
            Check(Math.Abs(m.Rows[0].Tramo[4] - 7 * 10) < 1e-9 && Math.Abs(m.Rows[0].Tramo[5] - 15) < 1e-9 && Math.Abs(m.Rows[0].Tramo[6] - 15) < 1e-9, "calzada 7 × 10 y arcenes 1,5 × 10");
            double sumTramos = m.Rows.Take(2).Sum(r => r.Tramo[4]) + 7 * 5; // el último tramo tiene la celda vacía
            Check(Math.Abs(sumTramos - m.Totals[4]) < 1e-9 && Math.Abs(m.Rows[2].Acc[4] - m.Totals[4]) < 1e-9, "suma de tramos = acumulado final");
            // sin capas: el firme completo (trapecio con talud) = una sola capa de todo el espesor
            var plain = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1.5 };
            plain.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5 }); plain.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5 });
            var one = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1.5 };
            one.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5 }); one.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5 });
            one.Left[0].Layers.Add(new PavementLayer("Firme", "FI", 0.5)); one.Right[0].Layers.Add(new PavementLayer("Firme", "FI", 0.5));
            Check(Math.Abs(PavementMediciones.Section(plain, 0, 0, -2, -2, 0, 0).FirmArea - PavementMediciones.Section(one, 0, 0, -2, -2, 0, 0).FirmArea) < 1e-9, "sin capas = una capa de todo el espesor");
            var flat = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1e-9 };
            flat.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3 }); flat.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3 });
            Check(Math.Abs(PavementMediciones.Section(flat, 0, 0, 0, 0, 0, 0).FirmArea - 3.0) < 1e-6, "talud 0: rectángulo 6 × 0,5");
            // sobreancho: suma al último carril
            Check(Math.Abs(PavementMediciones.Section(s, 0, 0, -2, -2, 0.5, 0).CalzadaWidth - 7.5) < 1e-9, "sobreancho de 0,5 en la calzada");
            Check(ThrowsArg(() => PavementMediciones.Build(new List<double> { 1 }, MedSections(s))) && ThrowsArg(() => PavementMediciones.Section(null, 0, 0, 0, 0, 0, 0)), "un solo P.K. y sección nula");
        }

        /// <summary>T2.1 (RF-5): listado de Mediciones de Firmes con el formato de el programa de referencia.</summary>
        static void TestMedicionesListing()
        {
            var sec = FirmeSection();
            var res = PavementMediciones.Build(new List<double> { 0, 5, 10, 12.5 }, MedSections(sec));
            string t = PavementMedicionesListing.Text(res);
            string[] lines = t.Split(new[] { "\r\n" }, StringSplitOptions.None);
            Check(lines[0].Trim() == "Listado de Mediciones de Firmes" && lines[1].Contains("S.CALZADA") && lines[2].StartsWith("------- --------"), "cabecera");
            Check(lines.Count(l => l.Length > 0 && l.TrimStart().Length > 0 && char.IsDigit(l.TrimStart()[0])) == 6, "dos filas por tramo (tres tramos)");
            Check(t.Contains("TOTALES") && t.Contains("Volumen de Firme") && t.Contains("Superficie Arcén Derecho"), "tabla de totales");
            // el texto se lee con el mismo cargador que el listado de el programa de referencia (ancho fijo)
            string tmp = Path.Combine(Path.GetTempPath(), "med_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllText(tmp, t, new System.Text.UTF8Encoding(false));
                var totals = new Dictionary<string, double>();
                var back = ReadMed(tmp, totals);
                Check(back.Count == 6 && Math.Abs(back[0].V[4] - res.Rows[0].Tramo[4]) < 1e-3 && Math.Abs(back[5].V[4] - res.Totals[4]) < 1e-3, "ida y vuelta de las filas: " + back.Count + " " + (back.Count > 5 ? back[0].V[4] + " vs " + res.Rows[0].Tramo[4] + "; " + back[5].V[4] + " vs " + res.Totals[4] : "")); 
                Check(double.IsNaN(back[4].V[4]) && !double.IsNaN(back[4].V[7]), "último tramo con las superficies vacías");
                Check(totals.Count == 8 && Math.Abs(totals["Volumen de Firme"] - res.Totals[7]) < 1e-3, "ida y vuelta de los totales");
            }
            finally { try { File.Delete(tmp); } catch (IOException) { } }
            // la cabecera es idéntica a la de el programa de referencia
            RunRoadData(() =>
            {
                string f = F032("med_firmes_ej10.txt");
                if (Pruebas25Dir == null || !File.Exists(f)) return;
                string[] want = File.ReadAllLines(f, new System.Text.UTF8Encoding(false));
                Check(lines[0] == want[0] && lines[1] == want[1] && lines[2] == want[2], "cabecera idéntica al listado exportado por el programa de referencia");
            });
            string csv = PavementMedicionesListing.Csv(res);
            Check(csv.StartsWith("PK;L.B.I.I.;") && csv.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Length == 5 && csv.Contains("TOTALES;"), "CSV: cabecera, tres tramos y totales");
            var table = PavementMedicionesListing.Table(res);
            Check(table.Rows.Count == 3 && table.Columns.Count == 17, "tabla de listado");
        }

        /// <summary>T3.1 (RF-1): Mediciones de Firmes del segmento de Ejemplo10 (eje + rasante + sección con capas) frente al listado de el programa de referencia; 10 000 PK en ≤ 5 s.</summary>
        static void TestMedicionesSegment()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                string f = F032("med_firmes_ej10.txt");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(f)) return;
                string dir = Path.Combine(Path.GetTempPath(), "itmed_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), FirmeSection());
                    var files = new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") }, { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }
                    };
                    var seg = SegmentFiles.FromFiles("firme", dir, files);
                    List<double> pks;
                    var res = PavementSegment.Mediciones(seg, dir, new PavementSegmentOptions { Interval = 5 }, out pks);
                    var totals = new Dictionary<string, double>();
                    var want = ReadMed(f, totals).Where(r => !double.IsNaN(r.Pk)).ToList();
                    Check(pks.Count == 116 && res.Rows.Count == 115 && want.Count == 115, "116 PK y 115 tramos: " + pks.Count + " / " + res.Rows.Count);
                    int wrong = 0;
                    for (int i = 0; i < want.Count; i++)
                        if (Math.Abs(res.Rows[i].Pk - want[i].Pk) > 0.0015 || (!double.IsNaN(want[i].V[4]) && Math.Abs(res.Rows[i].Tramo[4] - want[i].V[4]) > 1.5e-3)) wrong++;
                    Check(wrong == 0, "PK y calzada de cada tramo coinciden con el programa de referencia (" + wrong + " diferencias)");
                    Check(Math.Abs(res.Totals[4] - totals["Superficie de Calzada"]) < 0.08, "calzada total: " + res.Totals[4]);
                    // sin capas el segmento también se mide (firme completo)
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), new TypicalSection { FirmThickness = 0.67, FirmRatio = 1.5, Left = { new PlatformVector { Kind = PlatformKind.Lane, Dx = 12.0227 } }, Right = { new PlatformVector { Kind = PlatformKind.Lane, Dx = 8.9492 } } });
                    var plain = PavementSegment.Mediciones(seg, dir, new PavementSegmentOptions { Interval = 5 }, out pks);
                    Check(Math.Abs(plain.Totals[7] - res.Totals[7]) < 1e-6, "sin capas el volumen de firme es el del firme completo (= suma de capas de 0,67)");
                    Check(ThrowsArg(() => PavementSegment.Mediciones(seg, dir, new PavementSegmentOptions { PkStart = 400, PkEnd = 300 }, out pks)), "rango no válido");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = PavementMediciones.Build(PavementMeasure.PkList(0, 49995, 5, null), MedSections(FirmeSection()));
            Check(sw.Elapsed.TotalSeconds < 5 && big.Rows.Count == 9999, "10 000 PK en " + sw.Elapsed.TotalSeconds.ToString("0.00") + " s");
        }

        static string RelKey(double dx0, double dy0, double dx1, double dy1)
        {
            // segmento sin orientación y a 1 cm (rejilla de 5 mm para no depender de los redondeos)
            Func<double, string> q = v => Math.Round(v * 100).ToString("0", CultureInfo.InvariantCulture);
            string a = q(dx0) + "," + q(dy0), b = q(dx1) + "," + q(dy1);
            return string.CompareOrdinal(a, b) <= 0 ? a + ">" + b : b + ">" + a;
        }

        /// <summary>T4.1 (RF-6): las líneas de capa de CAPASFIRME del dibujo de el programa de referencia (3 perfiles de Ejemplo10) a 1 cm, referidas al eje y al terreno de cada perfil.</summary>
        static void TestCrossDrawLayers()
        {
            RunRoadData(() =>
            {
                string ej = F032("ej10");
                string csv = F032("dib_capas_ej10.csv");
                if (Pruebas25Dir == null || !File.Exists(Path.Combine(ej, "firme.TRA")) || !File.Exists(csv)) return;
                string dir = Path.Combine(Path.GetTempPath(), "itdib_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    foreach (string e in new[] { "EJE", "RAS" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(dir, "firme." + e));
                    SectionFile.Write(Path.Combine(dir, "firme.ITSEC"), FirmeSection());
                    var files = new Dictionary<SegmentComponentKind, string>
                    {
                        { SegmentComponentKind.Eje, Path.Combine(dir, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "firme.RAS") }, { SegmentComponentKind.Seccion, Path.Combine(dir, "firme.ITSEC") }
                    };
                    var data = SegmentFiles.Load(SegmentFiles.FromFiles("firme", dir, files), dir);
                    var tra = TraFile.Read(Path.Combine(ej, "firme.TRA"));
                    var doc = new TraDocument();
                    foreach (var p in tra.Profiles.Where(p => p.Pk <= 10.0001)) doc.Profiles.Add(p);
                    Check(doc.Profiles.Count == 3, "tres perfiles (PK 0, 5 y 10): " + doc.Profiles.Count);
                    var o = new CrossDrawOptions { PkStart = 0, PkEnd = 10, Title = "firme" };
                    var without = CrossDrawer.Build(doc, o, new XYZ(0, 0, 0), "firme");
                    // La TRA y la RAS de la copia de Ejemplo10 no son las del .SEG con que el programa de referencia dibujó el volcado (terreno 368 frente a 202): la cabeza del firme se coloca
                    // a la altura relativa sobre el terreno del eje que da el oráculo en cada perfil (la rasante del .SEG no está en los ficheros), con la geometría de capas de IM-Terra.
                    var want = ReadDrawnLayers(csv);
                    var sectionOracle = FirmeSection();
                    o.LayerLines = pk =>
                    {
                        var prof = doc.Profiles.First(q => Math.Abs(q.Pk - pk) < 1e-6);
                        double zE = CrossDrawer.ElevationAt(prof.Points.OrderBy(t => t.Offset).ToList(), 0);
                        int idx = doc.Profiles.IndexOf(prof);
                        double zHigh = want[idx].Lines.Max(l => l[1]) - want[idx].TerrainAxisY; // la línea de 0,20 de profundidad, relativa al terreno del eje
                        return PavementGeometry.Build(sectionOracle, pk, zE + zHigh + 0.20, 0, 0, 0, 0).Boundaries;
                    };
                    var plan = CrossDrawer.Build(doc, o, new XYZ(0, 0, 0), "firme");
                    var layer = plan.Items.Where(i => i.Layer == "CAPASFIRME").ToList();
                    Check(layer.Count == 24 && layer.All(i => i.Kind == DrawKind.Line), "24 líneas en CAPASFIRME: " + layer.Count);
                    Check(plan.Items.Count == without.Items.Count + 24 && without.Items.All(i => i.Layer != "CAPASFIRME"), "sin la función la salida es la de la 034b");

                    var axes = plan.Items.Where(i => i.Layer == "PERTRAN-EJE").ToList();
                    var terrains = plan.Items.Where(i => i.Layer == "PERTRAN-TERRENO").ToList();
                    for (int k = 0; k < 3; k++)
                    {
                        double ax = axes[k].Points[0].X;
                        var t = terrains[k].Points; double ty = double.NaN;
                        for (int j = 0; j + 1 < t.Count; j++) if (t[j].X <= ax && ax <= t[j + 1].X) { ty = t[j].Y + (t[j + 1].Y - t[j].Y) * (ax - t[j].X) / (t[j + 1].X - t[j].X); break; }
                        var got = layer.Where(i => i.ProfileNumber == k + 1).Select(i => RelKey(i.Points[0].X - ax, i.Points[0].Y - ty, i.Points[1].X - ax, i.Points[1].Y - ty)).OrderBy(s => s).ToList();
                        var exp = want[k].Lines.Select(l => RelKey(l[0] - want[k].AxisX, l[1] - want[k].TerrainAxisY, l[2] - want[k].AxisX, l[3] - want[k].TerrainAxisY)).OrderBy(s => s).ToList();
                        Check(got.Count == 8 && got.SequenceEqual(exp), "perfil " + (k + 1) + ": líneas de capa a 1 cm. Obtenido: " + string.Join(" ", got) + " | esperado: " + string.Join(" ", exp));
                    }
                    Check(PavementSegment.LayerLinesAt(data, 9999).Count == 0, "fuera del eje no hay líneas");
                    // el proveedor del segmento coloca las líneas a la cota de la rasante menos la profundidad acumulada (0,20 y 0,42)
                    var seglines = PavementSegment.LayerLinesAt(data, 50);
                    double zr = GradeQuery.ElevationAt(data.Grade, 50);
                    Check(seglines.Count == 8 && seglines.All(l => Math.Abs(l.Z0 - (zr - 0.2)) < 1e-9 || Math.Abs(l.Z0 - (zr - 0.42)) < 1e-9), "LayerLinesAt: cotas = rasante − 0,20 y − 0,42 (rasante " + zr.ToString("0.###", CultureInfo.InvariantCulture) + ")");
                }
                finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
            });
        }

        /// <summary>T4.1 (RF-7): listados por P.K. y por material.</summary>
        static void TestPavementListing()
        {
            var res = PavementMeasure.Measure(new List<double> { 0, 5, 10 }, ConstSection(), null);
            string t = PavementListing.ByPk(res);
            Check(t.Contains("Volumen Total: " + res.TotalVolume.ToString("0.000", CultureInfo.InvariantCulture) + " m3") && t.Split('\n').Length == 11, "listado por P.K.: 9 filas y total");
            string m = PavementListing.ByMaterial(res);
            Check(m.Split('\n').Length == 5 && m.Contains("Gravacemento"), "listado por material: 3 capas y total");
            string c = PavementListing.Csv(res, false);
            Check(c.StartsWith("PK;Capa;Material;Superficie;Volumen;Volumen con factor") && c.Split('\n').Length == 11, "CSV por P.K.");
            Check(PavementListing.Csv(res, true).Split('\n').Length == 5, "CSV por material");
            Check(Math.Abs(res.VolumeByLayer().Sum(k => k.Value) - res.TotalVolume) < 1e-9 && res.FactorVolumeByMaterial().Count == 3, "totales por capa y por material");
        }

        /// <summary>T0.2 (RF-3): catálogo de firmes y librería de materiales (casos construidos y ficheros de REF).</summary>
        static void TestPavementCatalog()
        {
            var cat = CatFile.Parse("*Normativa: Norma de prueba\r\nT00-E3-0033,MB 0.200,GC 0.220,SC 0.250\r\nT-1,HF 0.250\r\n\r\n", "c.cat");
            Check(cat.Normative == "Norma de prueba" && cat.Sections.Count == 2, "dos secciones y la normativa");
            var s = cat.Find("T00-E3-0033");
            Check(s != null && s.Layers.Count == 3 && s.Layers[0].Code == "MB" && s.Layers[0].Thickness == 0.2 && s.Layers[2].Code == "SC" && s.Layers[2].Thickness == 0.25 && Math.Abs(s.TotalThickness - 0.67) < 1e-9, "T00-E3-0033 = MB 0,20 + GC 0,22 + SC 0,25 = 0,67");
            Check(cat.Find("t-1") != null && cat.Find("t-1").Layers.Count == 1 && cat.Find("nada") == null, "búsqueda sin distinguir mayúsculas y una sola capa");
            Check(ThrowsFormat(() => CatFile.Parse("T1,MB\r\n", "c.cat")), "capa sin espesor");
            Check(ThrowsFormat(() => CatFile.Parse("T1,MB abc\r\n", "c.cat")), "espesor no numérico");
            Check(ThrowsFormat(() => CatFile.Parse("T1,MB -0.2\r\n", "c.cat")), "espesor negativo");
            Check(ThrowsFormat(() => CatFile.Parse("T1\r\n", "c.cat")), "sección sin capas");
            Check(CatFile.Parse("", "c.cat").Sections.Count == 0, "catálogo vacío");

            var lib = MtrFile.Parse("251,1.000,1.000,Mezcla B.,MB\r\n55,1.000,0.950,Zahorra Art.,ZA\r\n", "m.mtr");
            Check(lib.Items.Count == 2 && lib.FindByCode("mb").Name == "Mezcla B." && lib.FindByCode("MB").Color == 251 && lib.FindByName("zahorra art.").Code == "ZA" && lib.FindByCode("ZA").Swelling == 0.95 && lib.FindByCode("XX") == null, "materiales");
            Check(ThrowsFormat(() => MtrFile.Parse("251,1.0,MB\r\n", "m.mtr")), "material con pocos campos");
            Check(ThrowsFormat(() => MtrFile.Parse("x,1.0,1.0,Nombre,MB\r\n", "m.mtr")), "color no numérico");

            // Resolución de la carpeta de REF (D-7)
            string tmp = Path.Combine(Path.GetTempPath(), "itt_pav_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            try
            {
                string without = PavementFiles.Resolve(tmp);
                Check(without == null || without != Path.GetFullPath(tmp), "una carpeta sin catálogo no se usa");
                File.WriteAllText(Path.Combine(tmp, "firmes.cat"), "*Normativa: x\r\nT1,MB 0.1\r\n");
                Check(PavementFiles.Resolve(tmp) == Path.GetFullPath(tmp), "la carpeta configurada con catálogo manda");
                Check(PavementFiles.CatalogPath(tmp).EndsWith("firmes.cat") && PavementFiles.MaterialsPath(tmp).EndsWith("REF.mtr"), "rutas de los ficheros");
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }

            RunRoadData(() =>
            {
                string dir = RefSecciones();
                if (dir == null || !File.Exists(Path.Combine(dir, "firmes.cat"))) return;
                var real = CatFile.Read(Path.Combine(dir, "firmes.cat"));
                Check(real.Normative.StartsWith("Norma 6.1 IC") && real.Sections.Count == 61, "firmes.cat de REF: 61 secciones: " + real.Sections.Count);
                var t = real.Find("T00-E3-0033");
                Check(t != null && t.Layers.Select(l => l.Code).SequenceEqual(new[] { "MB", "GC", "SC" }) && t.Layers.Select(l => l.Thickness).SequenceEqual(new[] { 0.2, 0.22, 0.25 }), "T00-E3-0033 de REF");
                Check(real.Find("T41-E2-4124") != null && real.Find("T41-E2-4124").Layers.Count == 1, "sección de una sola capa (HF)");
                var mat = MtrFile.Read(Path.Combine(dir, "REF.mtr"));
                Check(mat.Items.Count == 16 && mat.FindByCode("GC").Name == "Gravacemento" && mat.FindByCode("SC").Name == "Suelocemento" && mat.FindByCode("HF").Name.StartsWith("Hormig"), "REF.mtr de REF: 16 materiales");
                Check(real.Sections.SelectMany(x => x.Layers).All(l => mat.FindByCode(l.Code) != null), "todas las abreviaturas del catálogo existen en la librería");
            });
        }

        /// <summary>T0.1 (RF-5, RF-6): los oráculos de la 032b1 se leen y tienen las cifras anotadas en §49.</summary>
        static void TestPavementOracleFiles()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(F032("med_capas_ej10_porPK_defecto.fir"))) return;
                double total;
                var rows = ReadFir(F032("med_capas_ej10_porPK_defecto.fir"), out total);
                Check(rows.Count == 348, "348 filas (116 PK × 3 capas): " + rows.Count);
                Check(rows.Select(r => r.Pk).Distinct().Count() == 116, "116 PK distintos");
                Check(rows.Select(r => r.Layer).Distinct().OrderBy(s => s).SequenceEqual(new[] { "Gravacemento", "Mezcla B.", "Suelocemento" }), "tres capas");
                foreach (var g in rows.GroupBy(r => r.Layer))
                    Check(g.All(r => r.Area == g.First().Area), g.Key + ": superficie constante");
                Check(Math.Abs(rows.First(r => r.Layer == "Mezcla B.").Area - 4.254) < 1e-9 && Math.Abs(rows.First(r => r.Layer == "Gravacemento").Area - 4.818) < 1e-9 && Math.Abs(rows.First(r => r.Layer == "Suelocemento").Area - 5.652) < 1e-9, "superficies 4,254 / 4,818 / 5,652");
                Check(Math.Abs(total - 6387.679) < 1e-6 && Math.Abs(rows.Sum(r => r.Volume) - total) < 0.1, "volumen total 6387,679 (suma de la columna " + rows.Sum(r => r.Volume).ToString("0.000") + ")");
                Check(rows.Where(r => r.Pk == rows.Max(q => q.Pk)).All(r => r.Volume == 0), "el último PK vale 0");
                Check(rows.Select(r => r.Pk).Distinct().Contains(471.673), "PK singular 471,673");
            });
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(F032("dib_capas_ej10.csv"))) return;
                var lines = ReadLayerLines(F032("dib_capas_ej10.csv"));
                Check(lines.Count == 24, "24 líneas de CAPASFIRME (3 perfiles × 2 capas × 4 tramos): " + lines.Count);
                var ys = lines.Select(l => Math.Round(l[1], 4)).Distinct().OrderBy(y => y).ToList();
                Check(ys.Count == 6, "seis cotas (dos capas por perfil): " + string.Join(" ", ys));
            });
        }
    }
}
