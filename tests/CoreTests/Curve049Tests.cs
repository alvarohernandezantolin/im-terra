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
        // ------------------------------------------------------------------ volcados de el programa de referencia (Paso 0 de la 049)

        static string K049(string file) { return Pruebas25(Path.Combine("curvado_049", file)); }

        sealed class Dump049
        {
            public string Type, Handle, Layer, Color;
            public double Z;
            public CurveLine Line;
        }

        /// <summary>Lee un volcado de <c>vol.lsp</c> (solo las polilíneas): tipo|manejador|capa|color|elevación|cerrada|vértices|texto|xdata.</summary>
        static List<Dump049> ReadDump049(string file)
        {
            var res = new List<Dump049>();
            foreach (string raw in File.ReadAllLines(K049(file)))
            {
                var f = raw.Split('|');
                if (f.Length < 7 || f[0] != "LWPOLYLINE") continue;
                double z = double.Parse(f[4].Substring(1), CultureInfo.InvariantCulture);
                var pts = new List<XYZ>();
                foreach (string v in f[6].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (v[0] == 'b') continue;
                    var c = v.Split(',');
                    pts.Add(new XYZ(double.Parse(c[0], CultureInfo.InvariantCulture), double.Parse(c[1], CultureInfo.InvariantCulture), z));
                }
                res.Add(new Dump049 { Type = f[0], Handle = f[1], Layer = f[2], Color = f[3].Substring(1), Z = z, Line = new CurveLine(pts, f[5] == "f1", f[2]) });
            }
            return res;
        }

        // ------------------------------------------------------------------ T1: detectar errores

        /// <summary>Curvas verticales en x = 0, 2, 4… con las cotas dadas, de y = 0 a y = 10.</summary>
        static List<CurveLine> Series049(params double[] zs)
        {
            return zs.Select((z, i) => new CurveLine(new[] { new XYZ(2 * i, 0, z), new XYZ(2 * i, 10, z) })).ToList();
        }

        static ContourCheckResult RunSeries049(double interval, bool reverse, params double[] zs)
        {
            XYZ a = new XYZ(-1, 5, 0), b = new XYZ(2 * zs.Length, 5, 0);
            return ContourCheck.Run(reverse ? b : a, reverse ? a : b, Series049(zs), interval);
        }

        static string Ids049(IEnumerable<int> ids) { return string.Join(",", ids.OrderBy(i => i)); }

        static void TestContourCheck()
        {
            // las tres series de §65 (índices de curva marcados)
            var s1 = new double[] { 100, 101, 102, 105, 104, 105, 106, 108, 108.5 };
            var r = RunSeries049(1, false, s1);
            Check(r.Cuts.Count == 9 && r.CurvesCut == 9 && r.NotFlat == 0, "nueve cortadas: " + r.Cuts.Count);
            Check(r.Cuts.Select(c => c.Curve).SequenceEqual(Enumerable.Range(0, 9)), "en orden desde el punto inicial");
            Check(Ids049(r.Marked) == "3,4,7,8", "serie 1 (105, 104, 108 y 108,5): " + Ids049(r.Marked));
            r = RunSeries049(1, true, s1);
            Check(r.Cuts[0].Curve == 8, "al revés empieza por la última");
            Check(Ids049(r.Marked) == "2,3,6,7", "serie 1 al revés (108, 106, el segundo 105 y 102): " + Ids049(r.Marked));
            r = RunSeries049(1, false, 101, 100, 101, 102, 103);
            Check(Ids049(r.Marked) == "1" && r.Sense == 1, "serie 3, sentido de la mayoría (D-2): solo la de 100: " + Ids049(r.Marked));

            // sentido: empate = el primer salto que no sea cero; ceros no votan
            r = RunSeries049(1, false, 5, 6, 5);
            Check(r.Sense == 1 && Ids049(r.Marked) == "2", "empate: manda el primero (+)");
            r = RunSeries049(1, false, 5, 5, 4, 5);
            Check(r.Sense == -1 && Ids049(r.Marked) == "1,3", "empate con un cero delante: manda el primero no nulo (−): " + Ids049(r.Marked));
            r = RunSeries049(1, false, 7, 7, 7);
            Check(Ids049(r.Marked) == "1,2", "todas a la misma cota: se marcan desde la segunda");

            // intervalo decimal y tolerancia de 0,0001 m
            r = RunSeries049(0.25, false, 10, 10.25, 10.5, 10.75009, 11.0);
            Check(r.Marked.Count == 0, "dentro de la tolerancia: " + Ids049(r.Marked));
            r = RunSeries049(0.25, false, 10, 10.25, 10.5, 10.7503, 11.0);
            Check(Ids049(r.Marked) == "3,4", "fuera de la tolerancia: " + Ids049(r.Marked));
            bool threw = false;
            try { RunSeries049(0, false, 1, 2); } catch (ArgumentException) { threw = true; }
            Check(threw, "intervalo cero: error");

            // nada cortado y una sola
            r = ContourCheck.Run(new XYZ(100, 5, 0), new XYZ(200, 5, 0), Series049(1, 2), 1);
            Check(r.Cuts.Count == 0 && r.Marked.Count == 0 && r.CurvesCut == 0, "no corta nada");
            r = RunSeries049(1, false, 3);
            Check(r.CurvesCut == 1 && r.Marked.Count == 0, "una sola no se marca");

            // una curva cortada dos veces cuenta en sus dos sitios de la serie
            var u = new List<CurveLine>
            {
                new CurveLine(new[] { new XYZ(0, 0, 1), new XYZ(0, 10, 1), new XYZ(8, 10, 1), new XYZ(8, 0, 1) }),
                new CurveLine(new[] { new XYZ(2, 0, 2), new XYZ(2, 8, 2) }),
                new CurveLine(new[] { new XYZ(4, 0, 3), new XYZ(4, 8, 3) })
            };
            r = ContourCheck.Run(new XYZ(-1, 5, 0), new XYZ(9, 5, 0), u, 1);
            Check(r.Cuts.Select(c => c.Curve).SequenceEqual(new[] { 0, 1, 2, 0 }) && r.CurvesCut == 3, "cortada dos veces");
            Check(Ids049(r.Marked) == "0", "la vuelta de la U falla (1 después de 3)");

            // un corte justo en un vértice cuenta una vez
            var vertex = new List<CurveLine> { new CurveLine(new[] { new XYZ(0, 0, 1), new XYZ(0, 5, 1), new XYZ(0, 10, 1) }) };
            Check(ContourCheck.Run(new XYZ(-1, 5, 0), new XYZ(1, 5, 0), vertex, 1).Cuts.Count == 1, "corte en un vértice");

            // curvas sin cota constante: no cuentan y se dice; el tramo de cierre sí corta
            var mixed = Series049(1, 2, 3);
            mixed.Insert(1, new CurveLine(new[] { new XYZ(1, 0, 4), new XYZ(1, 10, 9) }));
            mixed.Add(new CurveLine(new[] { new XYZ(6, 8, 4), new XYZ(6, 0, 4), new XYZ(20, 0, 4), new XYZ(20, 8, 4) }, true));
            r = ContourCheck.Run(new XYZ(-1, 5, 0), new XYZ(7, 5, 0), mixed, 1);
            Check(r.NotFlat == 1 && r.CurvesCut == 4 && r.Marked.Count == 0, "una sin cota constante: " + r.NotFlat + ", " + r.CurvesCut + ", " + Ids049(r.Marked));
        }

        // ------------------------------------------------------------------ T2: modificar y añadir vértices

        static CurveLine L049(bool closed, params double[] xy)
        {
            var pts = new List<XYZ>();
            for (int i = 0; i + 1 < xy.Length; i += 2) pts.Add(new XYZ(xy[i], xy[i + 1], 0));
            return new CurveLine(pts, closed);
        }

        static string Xy049(IEnumerable<XYZ> pts) { return string.Join(" ", pts.Select(p => string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###}", p.X, p.Y))); }
        static string Xy049(VertexEdit e) { return Xy049(e.Items.Select(i => i.Point)); }
        /// <summary>De dónde sale cada vértice del resultado: el índice original o «+» si es nuevo; con «~» si el tramo que empieza ahí pasa a recto.</summary>
        static string Src049(VertexEdit e) { return string.Join(" ", e.Items.Select(i => (i.Source < 0 ? "+" : i.Source.ToString()) + (i.Straight ? "~" : ""))); }

        static string Message049(Action a)
        {
            try { a(); return ""; }
            catch (InvalidOperationException e) { return e.Message; }
        }

        static void TestCurveVertexEdit()
        {
            // referencia sobre el zigzag abierto: se quitan los vértices más cercanos a sus extremos y los de en medio
            var zig = L049(false, 0, 0, 4, 4, 8, 0, 12, 4, 16, 0, 20, 4, 24, 0);
            var refer = new[] { new XYZ(3.8, 3.7, 0), new XYZ(9, 8, 0), new XYZ(15, 7, 0), new XYZ(20.3, 4.2, 0) };
            var e = CurveVertexEdit.ReplaceByReference(zig, refer);
            Check(Xy049(e) == "0,0 3.8,3.7 9,8 15,7 20.3,4.2 24,0" && !e.Closed, "referencia: " + Xy049(e));
            Check(e.Removed == 5 && e.Added == 4, "cinco quitados y cuatro nuevos");
            Check(Src049(e) == "0~ +~ +~ +~ +~ 6", "tramos nuevos rectos: " + Src049(e));
            var back = CurveVertexEdit.ReplaceByReference(zig, refer.Reverse().ToList());
            Check(Xy049(back) == Xy049(e), "la referencia dibujada al revés da lo mismo");

            // los dos extremos junto al mismo vértice: se sustituye ese vértice, en el sentido que empalma
            var two = new[] { new XYZ(9, 1, 0), new XYZ(8, -1, 0), new XYZ(7, 1, 0) };
            e = CurveVertexEdit.ReplaceByReference(zig, two);
            Check(Xy049(e) == "0,0 4,4 7,1 8,-1 9,1 12,4 16,0 20,4 24,0" && e.Removed == 1 && e.Added == 3, "mismo vértice: " + Xy049(e));
            e = CurveVertexEdit.ReplaceByReference(zig, new[] { new XYZ(-1, 0, 0), new XYZ(1, 1, 0) });
            Check(Xy049(e) == "-1,0 1,1 4,4 8,0 12,4 16,0 20,4 24,0", "mismo vértice en el extremo: " + Xy049(e));
            // referencia igual a la curva
            e = CurveVertexEdit.ReplaceByReference(zig, zig.Pts);
            Check(Xy049(e) == Xy049(zig.Pts), "referencia igual a la curva");
            Check(Message049(() => CurveVertexEdit.ReplaceByReference(zig, new[] { new XYZ(1, 1, 0) })).Contains("referencia"), "referencia de un vértice");

            // cerrada: octógono; se quita el lado más corto (D-4), aunque pase por el primer vértice
            var oct = L049(true, 10, 0, 20, 0, 30, 10, 30, 20, 20, 30, 10, 30, 0, 20, 0, 10);
            e = CurveVertexEdit.ReplaceByReference(oct, new[] { new XYZ(20, -1, 0), new XYZ(25, -5, 0), new XYZ(31, 10, 0) });
            Check(e.Closed && Xy049(e) == "10,0 20,-1 25,-5 31,10 30,20 20,30 10,30 0,20 0,10", "cerrada, lado corto 1..2: " + Xy049(e));
            e = CurveVertexEdit.ReplaceByReference(oct, new[] { new XYZ(10, -2, 0), new XYZ(-3, 10, 0) });
            Check(Xy049(e) == "20,0 30,10 30,20 20,30 10,30 0,20 -3,10 10,-2", "cerrada, lado corto pasando por el primero: " + Xy049(e));
            Check(Src049(e) == "1 2 3 4 5 6~ +~ +~", "el cierre queda recto: " + Src049(e));
            var tri = L049(true, 0, 0, 10, 0, 5, 8);
            var flush = new[] { new XYZ(0, -1, 0), new XYZ(10, -1, 0) };
            Check(CurveVertexEdit.ReplaceByReference(tri, flush).Items.Count == 3, "triángulo: dos de la referencia y el que queda");
            // solo con arcos puede el tramo directo ser el lado largo: se quitaría todo y quedarían dos vértices
            Check(Message049(() => CurveVertexEdit.ReplaceByReference(tri, flush, new double[] { 100, 1, 1 })).Contains("tres"), "cerrada que quedaría en dos vértices");

            // por dos puntos, abierta: se quitan los intermedios y los extremos no se tocan (D-1)
            e = CurveVertexEdit.RemoveBetween(zig, 2, 4);
            Check(Src049(e) == "0 1 2~ 4 5 6" && e.Removed == 1, "3 y 5 quitan el 4: " + Src049(e));
            e = CurveVertexEdit.RemoveBetween(zig, 4, 1);
            Check(Src049(e) == "0 1~ 4 5 6" && e.Removed == 2, "2 y 5, en cualquier orden: " + Src049(e));
            Check(Message049(() => CurveVertexEdit.RemoveBetween(zig, 3, 3)).Contains("nada que quitar"), "mismo vértice");
            Check(Message049(() => CurveVertexEdit.RemoveBetween(zig, 3, 4)).Contains("nada que quitar"), "contiguos");

            // cerrada: el lado más corto en metros (D-3); un detalle corto con muchos vértices no hace borrar el resto
            var dense = L049(true, 0, 0, 1, 1, 2, 0, 3, 1, 4, 0, 50, 0, 50, 40, 0, 40);
            e = CurveVertexEdit.RemoveBetween(dense, 0, 4);
            Check(e.Closed && Src049(e) == "0~ 4 5 6 7" && e.Removed == 3, "lado corto en metros: " + Src049(e));
            e = CurveVertexEdit.RemoveBetween(dense, 7, 1);
            Check(Src049(e) == "1 2 3 4 5 6 7~" && e.Removed == 1, "lado corto por el cierre: " + Src049(e));
            // con longitudes reales (arcos), manda la que se le dé
            var square = L049(true, 0, 0, 10, 0, 10, 10, 0, 10);
            e = CurveVertexEdit.RemoveBetween(square, 0, 2, new double[] { 30, 30, 10, 10 });
            Check(Src049(e) == "0 1 2~", "longitudes dadas: " + Src049(e));
            // empate en metros (20 y 20): se toma el lado de menos vértices
            e = CurveVertexEdit.RemoveBetween(L049(true, 0, 0, 5, 0, 10, 0, 10, 10, 5, 12), 0, 3, new double[] { 5, 5, 10, 12, 8 });
            Check(Src049(e) == "0 1 2 3~" && e.Removed == 1, "empate: se quita el de menos vértices: " + Src049(e));
            var small = L049(true, 0, 0, 10, 0, 5, 8, 0, 8);
            Check(CurveVertexEdit.RemoveBetween(small, 0, 2).Items.Count == 3, "cuadrilátero a triángulo");
            Check(Message049(() => CurveVertexEdit.RemoveBetween(tri, 0, 2)).Contains("nada que quitar"), "triángulo: contiguos por el cierre");

            // tramos: el más cercano, el de cierre y la vuelta de Siguiente y Anterior
            Check(CurveVertexEdit.SegmentCount(zig) == 6 && CurveVertexEdit.SegmentCount(oct) == 8, "número de tramos");
            Check(CurveVertexEdit.NearestSegment(zig, new XYZ(10, 2.1, 0)) == 2, "tramo señalado");
            Check(CurveVertexEdit.NearestSegment(oct, new XYZ(1, 7, 0)) == 7, "tramo de cierre");
            Check(CurveVertexEdit.Step(zig, 5, 1) == 0 && CurveVertexEdit.Step(zig, 0, -1) == 5, "Siguiente y Anterior dan la vuelta");
            Check(Math.Abs(CurveVertexEdit.DistanceTo(zig, new XYZ(0, 1, 0)) - Math.Sqrt(0.5)) < 1e-9, "distancia a la polilínea");
            Check(CurveVertexEdit.NearestVertex(zig, new XYZ(11, 3, 0)) == 3, "vértice más cercano");

            // inserción
            var line = L049(false, 0, 0, 10, 0, 20, 0);
            e = CurveVertexEdit.Insert(line, 1, new XYZ(15, 4, 0));
            Check(Xy049(e) == "0,0 10,0 15,4 20,0" && Src049(e) == "0 1~ +~ 2" && e.Added == 1 && e.Removed == 0, "inserción: " + Src049(e));
            e = CurveVertexEdit.Insert(oct, 7, new XYZ(-1, 5, 0));
            Check(e.Closed && Src049(e) == "0 1 2 3 4 5 6 7~ +~", "inserción en el cierre: " + Src049(e));

            // 3D: los vértices nuevos toman la cota interpolada entre sus vecinos
            var solid = new CurveLine(new[] { new XYZ(0, 0, 100), new XYZ(10, 0, 110), new XYZ(20, 0, 130) });
            e = CurveVertexEdit.Insert(solid, 1, new XYZ(15, 0, 0));
            Check(Math.Abs(e.Items[2].Point.Z - 120) < 1e-9, "cota insertada: " + e.Items[2].Point.Z);
            var long3d = new CurveLine(new[] { new XYZ(0, 0, 100), new XYZ(10, 0, 999), new XYZ(20, 0, 999), new XYZ(30, 0, 130) });
            e = CurveVertexEdit.ReplaceByReference(long3d, new[] { new XYZ(10, 0, 0), new XYZ(20, 0, 0) });
            Check(string.Join(" ", e.Items.Select(i => i.Point.Z.ToString("0.###", CultureInfo.InvariantCulture))) == "100 110 120 130", "cotas entre vecinos: " + string.Join(" ", e.Items.Select(i => i.Point.Z)));
            e = CurveVertexEdit.ReplaceByReference(solid, new[] { new XYZ(0, 1, 0), new XYZ(5, 1, 0), new XYZ(10, 1, 0) });
            Check(Math.Abs(e.Items[0].Point.Z - 100) < 1e-9 && e.Items[1].Point.Z > 100 && e.Items[1].Point.Z < e.Items[3].Point.Z, "sin vecino delante: parte de la cota del extremo quitado");
            // una curva a cota constante la conserva
            var flat = new CurveLine(zig.Pts.Select(p => new XYZ(p.X, p.Y, 50)), false, "CV");
            var made = CurveVertexEdit.ReplaceByReference(flat, refer).ToLine("CV");
            Check(made.Pts.All(p => p.Z == 50) && made.Layer == "CV" && made.Count == 6, "conserva la cota");
        }

        /// <summary>Mismos vértices que la polilínea de el programa de referencia (≤ 1 mm), admitiendo el orden inverso.</summary>
        static bool SameAsRef049(VertexEdit mine, CurveLine refData)
        {
            if (mine.Items.Count != refData.Count) return false;
            Func<IList<XYZ>, bool> same = other => !mine.Items.Where((it, i) => CurveGeom.Dist(it.Point, other[i]) > 0.001 || Math.Abs(it.Point.Z - other[i].Z) > 0.001).Any();
            return same(refData.Pts) || same(refData.Pts.AsEnumerable().Reverse().ToList());
        }

        static CurveLine At049(string file, string handle) { return ReadDump049(file).First(d => d.Handle == handle).Line; }

        /// <summary>Zigzag de siete vértices de los guiones <c>pruebas3.lsp</c> a <c>pruebas5.lsp</c>.</summary>
        static CurveLine Zig049(double x0, double z)
        {
            return new CurveLine(Enumerable.Range(0, 7).Select(i => new XYZ(x0 + 4 * i, i % 2 == 0 ? 2030 : 2034, z)));
        }

        static void TestCurveVertexEditOracle()
        {
            // con referencia, los dos ensayos
            var e = CurveVertexEdit.ReplaceByReference(At049("v2_errores.txt", "19A"), At049("v2_errores.txt", "19B").Pts);
            Check(SameAsRef049(e, At049("v5_modif_ref.txt", "1AE")), "referencia 1: " + Xy049(e));
            e = CurveVertexEdit.ReplaceByReference(Zig049(1100, 65), new[] { new XYZ(1105.5, 2033, 0), new XYZ(1110, 2038, 0), new XYZ(1118.5, 2033, 0) });
            Check(SameAsRef049(e, At049("v6_modif_ref2.txt", "1B1")), "referencia 2: " + Xy049(e));
            // por dos puntos: 3 y 5 igual que el programa de referencia; 2 y 5, D-1
            e = CurveVertexEdit.RemoveBetween(Zig049(1130, 66), 2, 4);
            Check(SameAsRef049(e, At049("v8_modif_puntos2.txt", "1B4")), "vértices 3 y 5: " + Xy049(e));
            e = CurveVertexEdit.RemoveBetween(Zig049(1160, 67), 1, 4);
            Check(Src049(e) == "0 1~ 4 5 6", "vértices 2 y 5 (D-1): " + Src049(e));
            var refData = At049("v9_modif_puntos3.txt", "1B6");
            Check(!SameAsRef049(e, refData) && refData.Count == 5, "el programa de referencia se come los extremos: " + Xy049(refData.Pts));
            // añadir
            var straight = At049("v2_errores.txt", "19D");
            var at = new XYZ(1085, 2060, 0);
            int segment = CurveVertexEdit.NearestSegment(straight, new XYZ(1085, 2056, 0));
            e = CurveVertexEdit.Insert(straight, segment, at);
            Check(segment == 1 && SameAsRef049(e, At049("v10_anadir.txt", "1C3")), "añadir vértice: " + Xy049(e));
        }

        // ------------------------------------------------------------------ T3: cotas especiales

        static void TestSpecialContour()
        {
            // pirámide invertida: la curva intermedia es cerrada; la cota mínima y la máxima están dentro del rango
            var pit = Pit047().ToTin();
            Check(SpecialContour.InRange(pit, 102) && SpecialContour.InRange(pit, pit.MinZ) && SpecialContour.InRange(pit, pit.MaxZ), "dentro de la superficie");
            Check(!SpecialContour.InRange(pit, pit.MaxZ + 0.001) && !SpecialContour.InRange(pit, pit.MinZ - 0.001) && !SpecialContour.InRange(pit, double.NaN), "fuera de la superficie");
            var surface = pit;
            var lines = SpecialContour.Lines(surface, 102);
            Check(lines.Count == 1 && lines[0].Closed && lines[0].Count == 18, "una cerrada de 18 vértices: " + string.Join(" ", lines.Select(l => l.Count + (l.Closed ? "c" : "a"))));
            Check(lines[0].Pts.All(p => p.Z == 102) && CurveGeom.Dist(lines[0].Pts[0], lines[0].Pts[17]) > 1e-9, "sin vértice repetido y a su cota");
            Check(SpecialContour.Lines(surface, pit.MaxZ + 5).Count == 0, "fuera no hay curvas");
        }

        /// <summary>Las dos polilíneas tienen los mismos vértices (≤ 1 mm); en las abiertas vale el orden inverso y en las cerradas, además, otro principio.</summary>
        static bool SameCurve049(CurveLine a, CurveLine b)
        {
            if (a.Count != b.Count || a.Closed != b.Closed) return false;
            int n = a.Count;
            for (int shift = 0; shift < (a.Closed ? n : 1); shift++)
                foreach (int dir in new[] { 1, -1 })
                {
                    int from = a.Closed ? shift : (dir > 0 ? 0 : n - 1);
                    if (Enumerable.Range(0, n).All(i => CurveGeom.Dist(a.Pts[i], b.Pts[((from + dir * i) % n + n) % n]) <= 0.001)) return true;
                }
            return false;
        }

        static void TestSpecialContourOracle()
        {
            var surface = SupFile.Read(K049("hoyo.SUP"));
            var refData = ReadDump049("v1_curvado.txt").Where(d => d.Layer == "CV-ESPECIAL").ToList();
            foreach (var k in new[] { Tuple.Create(102.5, 1), Tuple.Create(106.25, 4) })
            {
                var mine = SpecialContour.Lines(surface, k.Item1);
                var theirs = refData.Where(d => Math.Abs(d.Z - k.Item1) < 1e-6).Select(d => d.Line).ToList();
                Check(mine.Count == k.Item2 && theirs.Count == k.Item2, "curvas a " + k.Item1 + ": " + mine.Count + " y el programa de referencia " + theirs.Count);
                foreach (var c in mine)
                {
                    var match = theirs.FirstOrDefault(t => SameCurve049(c, t));
                    Check(match != null, "curva a " + k.Item1 + " sin igual en el programa de referencia (" + c.Count + " vértices)");
                    theirs.Remove(match);
                }
                Console.WriteLine("       {0}: {1} curvas, {2} vértices, iguales que el programa de referencia", k.Item1.ToString(CultureInfo.InvariantCulture), mine.Count, mine.Sum(l => l.Count));
            }
            Check(!SpecialContour.InRange(surface, 115), "115 está fuera (máxima " + surface.MaxZ + ")");
        }

        static void TestContourCheckOracle()
        {
            // cada ensayo: volcado, línea de comprobación y curvas que deben quedar en rojo
            var cases = new[]
            {
                Tuple.Create("v2_errores.txt", 2010.0, false, "ref"), Tuple.Create("v3_errores_inv.txt", 2010.0, true, "ref"),
                Tuple.Create("v4_errores_serie.txt", 2070.0, false, "d2")
            };
            foreach (var k in cases)
            {
                var all = ReadDump049(k.Item1).Where(d => d.Layer == "CV-TEST").ToList();
                XYZ a = new XYZ(1068, k.Item2, 0), b = new XYZ(1088, k.Item2, 0);
                var res = ContourCheck.Run(k.Item3 ? b : a, k.Item3 ? a : b, all.Select(d => d.Line).ToList(), 1);
                string mine = string.Join(" ", res.Marked.Select(i => all[i].Line.Pts[0].X + "=" + all[i].Z.ToString(CultureInfo.InvariantCulture)).OrderBy(s => s));
                string refData = string.Join(" ", all.Where(d => d.Color == "1" && Math.Abs(d.Line.Pts[0].Y - (k.Item2 < 2040 ? 2000 : 2064)) < 1).Select(d => d.Line.Pts[0].X + "=" + d.Z.ToString(CultureInfo.InvariantCulture)).OrderBy(s => s));
                Console.WriteLine("       {0}: cortadas {1}; IM-Terra [{2}]; el programa de referencia [{3}]", k.Item1, res.CurvesCut, mine, refData);
                if (k.Item4 == "ref") Check(mine == refData && res.CurvesCut == 9, k.Item1 + ": las mismas que el programa de referencia");
                else Check(res.CurvesCut == 5 && mine == "1072=100" && refData.Split(' ').Length == 3, k.Item1 + ": solo la de 100 (D-2); el programa de referencia marca tres");
            }
        }
    }
}
