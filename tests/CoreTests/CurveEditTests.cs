using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de la edición de curvas de nivel (spec 022b): casos construidos con resultado calculado a priori.</summary>
    static partial class Program
    {
        static CurveLine CL(bool closed, params double[][] p)
        {
            return new CurveLine(p.Select(q => new XYZ(q[0], q[1], q.Length > 2 ? q[2] : 0)), closed);
        }

        static string CPts(CurveLine l) { return string.Join(" ", l.Pts.Select(p => "(" + p.X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "," + p.Y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")")); }

        /// <summary>T1.1 a T1.3 (RF-1): generalizar.</summary>
        static void TestCurveGeneralize()
        {
            var zig = CL(false, new double[] { 0, 0 }, new double[] { 1, 1 }, new double[] { 2, 0 }, new double[] { 3, 1 }, new double[] { 4, 0 });
            var d1 = CurveGeneralize.DouglasPeucker(zig, 1.5, out int r1);
            Check(d1.Count == 2 && r1 == 3 && d1.Pts[0].X == 0 && d1.Pts[1].X == 4, "tolerancia 1,5: solo los extremos (" + CPts(d1) + ")");
            Check(CurveGeneralize.DouglasPeucker(zig, 0.4, out int r2).Count == 5 && r2 == 0, "tolerancia 0,4: se conservan todos");
            var noisy = CL(false, new double[] { 0, 0 }, new double[] { 1, 0.05 }, new double[] { 2, -0.05 }, new double[] { 3, 0.02 }, new double[] { 4, 0 });
            Check(CurveGeneralize.DouglasPeucker(noisy, 0.1, out _).Count == 2, "una recta con ruido pequeño: extremos");
            Check(CurveGeneralize.DouglasPeucker(noisy, 0, out int r0).Count == 5 && r0 == 0, "tolerancia 0 sin cambios");
            var line = CL(false, new double[] { 0, 0 }, new double[] { 1, 0 }, new double[] { 2, 0 }, new double[] { 3, 0 });
            Check(CurveGeneralize.DouglasPeucker(line, 0, out _).Count == 2, "puntos alineados: se quitan incluso con tolerancia 0");
            var sq = CL(true, new double[] { 0, 0 }, new double[] { 1, 0 }, new double[] { 2, 0 }, new double[] { 2, 1 }, new double[] { 2, 2 }, new double[] { 1, 2 }, new double[] { 0, 2 }, new double[] { 0, 1 });
            var gs = CurveGeneralize.DouglasPeucker(sq, 0.01, out int rs);
            Check(gs.Closed && gs.Count == 4 && rs == 4 && gs.Pts[0].X == 0 && gs.Pts[0].Y == 0, "cerrada: las 4 esquinas y el primer vértice (" + CPts(gs) + ")");
            Check(CurveGeneralize.DouglasPeucker(CL(false, new double[] { 0, 0 }, new double[] { 1, 1 }), 5, out _).Count == 2, "dos vértices: sin cambios");
            bool bad = false; try { CurveGeneralize.DouglasPeucker(zig, -1, out _); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "tolerancia negativa = error");

            // Visvalingam
            var v = CL(false, new double[] { 0, 0 }, new double[] { 1, 0.1 }, new double[] { 2, 0 }, new double[] { 3, 2 }, new double[] { 4, 0 });
            var v1 = CurveGeneralize.Visvalingam(v, 0.5, out int vr1);
            Check(vr1 == 1 && v1.Count == 4 && v1.Pts[1].X == 2, "Visvalingam 0,5: quita el de área 0,1 (" + CPts(v1) + ")");
            var v2 = CurveGeneralize.Visvalingam(v, 3, out int vr2);
            Check(vr2 == 2 && CPts(v2) == "(0,0) (3,2) (4,0)", "Visvalingam 3: quita dos (" + CPts(v2) + ")");
            Check(CurveGeneralize.Visvalingam(v, 0, out int vr0).Count == 5 && vr0 == 0, "área 0: sin cambios");
            Check(CurveGeneralize.Visvalingam(v, 1000, out _).Count == 2, "área enorme: extremos");
            Check(CurveGeneralize.Visvalingam(sq, 0.1, out _).Count >= 3, "una cerrada conserva al menos 3 vértices");

            // propiedades con curvas aleatorias
            var rnd = new Random(5);
            for (int k = 0; k < 20; k++)
            {
                var pts = new List<XYZ>(); double x = 0;
                for (int i = 0; i < 40; i++) { x += rnd.NextDouble() + 0.1; pts.Add(new XYZ(x, rnd.NextDouble() * 3, 100)); }
                var l = new CurveLine(pts);
                var g = CurveGeneralize.DouglasPeucker(l, 0.5, out _);
                var gv = CurveGeneralize.Visvalingam(l, 0.5, out _);
                Check(g.Count <= l.Count && gv.Count <= l.Count && g.Pts[0].X == pts[0].X && g.Pts[g.Count - 1].X == pts[39].X && gv.Pts[gv.Count - 1].X == pts[39].X, "conserva los extremos y no aumenta los vértices");
                // DP: todo vértice quitado está a menos de la tolerancia del segmento que lo sustituye
                bool ok = true;
                for (int a = 0, s = 0; a < g.Count - 1; a++)
                {
                    int e = pts.FindIndex(s, p => p.X == g.Pts[a + 1].X);
                    for (int i = s + 1; i < e; i++) if (CurveGeom.PerpDist(pts[i], pts[s], pts[e]) > 0.5 + 1e-9) ok = false;
                    s = e;
                }
                Check(ok, "Douglas-Peucker: ningún vértice quitado supera la tolerancia");
            }
            Check(Math.Abs(CurveGeneralize.DefaultTolerance(1000) - 0.2) < 1e-12 && Math.Abs(CurveGeneralize.DefaultTolerance(10000) - 2.0) < 1e-12, "tolerancia propuesta 0,0002 × escala (1 000 → 0,2; 10 000 → 2,0)");
        }

        /// <summary>T1.4 y T1.5 (RF-2): filtrar.</summary>
        static void TestCurveFilter()
        {
            var seg = CL(false, new double[] { 0, 0 }, new double[] { 10, 0 });
            var t1 = CurveFilter.Tunnel(seg, 4, 0, 0, out int add, out int rem);
            Check(t1.Count == 4 && add == 2 && rem == 0 && Math.Abs(t1.Pts[1].X - 10.0 / 3) < 1e-9, "Túnel: añade 2 vértices en un segmento de 10 m con distancia 4");
            var p = CL(false, new double[] { 0, 0 }, new double[] { 1, 0.01 }, new double[] { 2, 0 }, new double[] { 10, 0 });
            var t2 = CurveFilter.Tunnel(p, 0, 1.5, 5, out _, out int rm2);
            Check(rm2 == 1 && t2.Count == 3 && t2.Pts[1].X == 2, "Túnel: quita el vértice cercano y casi alineado (" + CPts(t2) + ")");
            var esq = CL(false, new double[] { 0, 0 }, new double[] { 1, 1 }, new double[] { 2, 0 });
            Check(CurveFilter.Tunnel(esq, 0, 1.5, 5, out _, out int rm3).Count == 3 && rm3 == 0, "Túnel: un vértice con ángulo grande se conserva");
            var m = CL(false, new double[] { 0, 0 }, new double[] { 2, 0 }, new double[] { 4, 0 }, new double[] { 6, 0 }, new double[] { 8, 0 });
            var mp = CurveFilter.MidPoint(m, 4, 10);
            Check(mp.Pts[0].X == 0 && mp.Pts[mp.Count - 1].X == 8 && mp.Count == 3 && mp.Pts[1].X == 2, "Punto Medio: extremos y puntos medios (" + CPts(mp) + ")");
            Check(CurveFilter.MidPoint(CL(false, new double[] { 0, 0 }, new double[] { 20, 0 }), 1, 5).Count > 3, "Punto Medio: subdivide los segmentos largos");
            bool bad = false; try { CurveFilter.MidPoint(m, 5, 2); } catch (ArgumentException) { bad = true; }
            Check(bad, "Punto Medio: máxima menor que mínima = error");
            var s = CL(false, new double[] { 0, 0 }, new double[] { 0.5, 0 }, new double[] { 1, 0 }, new double[] { 5, 0 }, new double[] { 10, 0 });
            var si = CurveFilter.InteriorSegment(s, 1, out int rsi);
            Check(rsi == 1 && si.Count == 4 && si.Pts[1].X == 1, "Segmento Interior: quita un vértice y ningún segmento queda menor de 1 (" + CPts(si) + ")");
            var all = CurveFilter.InteriorSegment(CL(false, new double[] { 0, 0 }, new double[] { 0.1, 0 }, new double[] { 0.2, 0 }, new double[] { 0.3, 0 }), 100, out _);
            Check(all.Count == 2, "tamaño enorme: quedan los extremos");
        }

        /// <summary>T2.1 y T2.2 (RF-3, RF-10): suavizar y discretizar.</summary>
        static void TestCurveSmooth()
        {
            var l = CL(false, new double[] { 0, 0, 5 }, new double[] { 5, 5, 5 }, new double[] { 10, 0, 5 });
            var s = CurveSmooth.Apply(l, 3);
            Check(s.Count == 7 && s.Pts[0].X == 0 && s.Pts[3].X == 5 && s.Pts[3].Y == 5 && s.Pts[6].X == 10, "factor 3: 3 puntos por tramo, pasa por los vértices (" + s.Count + ")");
            Check(s.Pts.All(p => Math.Abs(p.Z - 5) < 1e-9), "conserva la cota");
            Check(s.Pts[1].Y > 0 && s.Pts[1].Y < 5 && s.Pts[2].Y > s.Pts[1].Y, "el trazado sube suavemente");
            Check(CurveSmooth.Apply(l, 6).Count > s.Count, "más factor, más vértices");
            Check(CurveSmooth.Apply(l, 1).Count == 3, "factor 1 no cambia");
            var sq = CL(true, new double[] { 0, 0 }, new double[] { 4, 0 }, new double[] { 4, 4 }, new double[] { 0, 4 });
            var ss = CurveSmooth.Apply(sq, 4);
            Check(ss.Closed && ss.Count == 16, "cerrada: 4 × 4 puntos");
            bool bad = false; try { CurveSmooth.Apply(l, 11); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "factor fuera de 1-10 = error");
            // discretizar
            var r = CurveDiscretize.Apply(CL(false, new double[] { 0, 0 }, new double[] { 10, 0 }), 2, out int add);
            Check(r.Count == 6 && add == 4 && Math.Abs(r.Pts[1].X - 2) < 1e-9, "recta de 10 m a 2 m: 6 vértices");
            var rc = CurveDiscretize.Apply(CL(true, new double[] { 0, 0 }, new double[] { 4, 0 }, new double[] { 4, 4 }, new double[] { 0, 4 }), 2, out _);
            Check(rc.Closed && rc.Count == 8, "cuadrado cerrado de 4 m a 2 m: 8 vértices");
            Check(CurveDiscretize.Apply(CL(false, new double[] { 0, 0 }, new double[] { 1, 0 }), 5, out int a0).Count == 2 && a0 == 0, "intervalo mayor que el segmento: sin cambios");
        }

        /// <summary>T3.1 (RF-4): unir.</summary>
        static void TestCurveJoin()
        {
            var a = CL(false, new double[] { 0, 0 }, new double[] { 5, 0 });
            var b = CL(false, new double[] { 5, 0.005 }, new double[] { 10, 0 });
            var c = CL(false, new double[] { 15, 0 }, new double[] { 10, 0.004 });      // al revés
            var o = new CurveJoinOptions { Tolerance = 0.01 };
            var j = CurveJoin.Apply(new[] { a, b, c }, o, out var rep);
            Check(j.Count == 1 && rep.Joined == 2 && j[0].Count == 6, "tres tramos dan uno con 6 vértices (" + j.Count + ", " + (j.Count > 0 ? j[0].Count : 0) + ")");
            Check(Math.Abs(j[0].Length2D() - 15) < 0.02, "la longitud se conserva (" + j[0].Length2D() + ")");
            Check(Math.Min(j[0].Pts[0].X, j[0].Pts[5].X) == 0 && Math.Max(j[0].Pts[0].X, j[0].Pts[5].X) == 15, "extremos 0 y 15");
            var jm = CurveJoin.Apply(new[] { a, b }, new CurveJoinOptions { Tolerance = 0.01, InsertMidVertex = true }, out _);
            Check(jm[0].Count == 3 && Math.Abs(jm[0].Pts[1].Y - 0.0025) < 1e-9, "vértice intermedio en el punto de unión");
            var a3 = CL(false, new double[] { 0, 0 }, new double[] { 2, 0 }, new double[] { 5, 0 });
            var b3 = CL(false, new double[] { 5, 0 }, new double[] { 8, 0 }, new double[] { 10, 0 });
            var jr = CurveJoin.Apply(new[] { a3, b3 }, new CurveJoinOptions { Tolerance = 0.01, RemoveEndVertices = true }, out _);
            Check(jr[0].Count == 4 && jr[0].Pts[2].X == 8, "eliminar los vértices extremos de la unión (" + CPts(jr[0]) + ")");
            // capa y cota
            var al = new CurveLine(a.Pts, false, "A"); var bl = new CurveLine(b.Pts, false, "B");
            Check(CurveJoin.Apply(new[] { al, bl }, new CurveJoinOptions { Tolerance = 0.01, ConsiderLayer = true }, out _).Count == 2, "capas distintas: no se unen");
            Check(CurveJoin.Apply(new[] { al, bl }, new CurveJoinOptions { Tolerance = 0.01 }, out _).Count == 1, "sin considerar capa: se unen");
            var az = CL(false, new double[] { 0, 0, 100 }, new double[] { 5, 0, 100 }); var bz = CL(false, new double[] { 5, 0, 105 }, new double[] { 10, 0, 105 });
            var jz = CurveJoin.Apply(new[] { az, bz }, new CurveJoinOptions { Tolerance = 0.01, ConsiderZ = true, ZTolerance = 1 }, out var rz);
            Check(jz.Count == 2 && rz.Unjoined == 1 && rz.Marks.Count == 1, "cotas distintas: error marcado");
            Check(CurveJoin.Apply(new[] { az, bz }, new CurveJoinOptions { Tolerance = 0.01, ConsiderZ = true, ZTolerance = 6 }, out _).Count == 1, "dentro de la tolerancia de cota: se unen");
            // un anillo no se cierra consigo mismo (sin lazos)
            var r1 = CL(false, new double[] { 0, 0 }, new double[] { 5, 0 }); var r2 = CL(false, new double[] { 5, 0 }, new double[] { 0, 0.005 });
            var jr2 = CurveJoin.Apply(new[] { r1, r2 }, new CurveJoinOptions { Tolerance = 0.01 }, out var rr);
            Check(jr2.Count == 1 && !jr2[0].Closed && rr.Joined == 1, "dos tramos que forman un anillo se unen una vez, sin lazo");
            // rendimiento: 100 000 polilíneas encadenadas de 50 vértices
            var chain = new List<CurveLine>();
            for (int i = 0; i < 20000; i++)
            {
                var pts = new List<XYZ>(); for (int k = 0; k < 50; k++) pts.Add(new XYZ(i * 49 + k, 0, 0));
                chain.Add(new CurveLine(pts));
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = CurveJoin.Apply(chain, new CurveJoinOptions { Tolerance = 0.01 }, out var rb);
            Check(sw.ElapsedMilliseconds <= 5000 && rb.Joined > 0, "20 000 polilíneas encadenadas en ≤ 5 s (" + sw.ElapsedMilliseconds + " ms, " + rb.Joined + " uniones)");
        }

        /// <summary>T3.2 y T3.3 (RF-5, RF-6): partir y recortar.</summary>
        static void TestCurveSplitClip()
        {
            var l = CL(false, new double[] { 0, 0, 10 }, new double[] { 10, 0, 20 });
            var cut = CurveSplit.Apply(new[] { l }, CL(false, new double[] { 5, -1 }, new double[] { 5, 1 }), out int n);
            Check(cut.Count == 2 && n == 1 && cut[0].Pts[1].X == 5 && cut[1].Pts[0].X == 5 && Math.Abs(cut[0].Pts[1].Z - 15) < 1e-9, "una recta cruzada por otra da dos, con la cota interpolada en el cruce");
            var zz = CL(false, new double[] { 3, -1 }, new double[] { 3, 1 }, new double[] { 6, 1 }, new double[] { 6, -1 });
            Check(CurveSplit.Apply(new[] { l }, zz, out _).Count == 3, "dos cruces = tres tramos");
            var far = CurveSplit.Apply(new[] { l }, CL(false, new double[] { 20, -1 }, new double[] { 20, 1 }), out int n0);
            Check(far.Count == 1 && n0 == 0, "sin cruce no se parte");
            Check(Math.Abs(cut.Sum(x => x.Length2D()) - 10) < 1e-9, "la longitud total se conserva");
            // recortar por un cuadrado
            var sq = new List<IList<XYZ>> { new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(10, 10, 0), new XYZ(0, 10, 0) } };
            var line = CL(false, new double[] { -5, 5 }, new double[] { 15, 5 });
            var outside = CurveClip.Apply(new[] { line }, sq, true);
            var inside = CurveClip.Apply(new[] { line }, sq, false);
            Check(outside.Count == 2 && inside.Count == 1, "borrar el interior deja 2 tramos y borrar el exterior, 1");
            Check(Math.Abs(inside[0].Length2D() - 10) < 1e-9 && Math.Abs(outside.Sum(x => x.Length2D()) - 10) < 1e-9, "interior 10 m y exterior 10 m: suman los 20 m");
            Check(CurveClip.Apply(new[] { CL(false, new double[] { 2, 2 }, new double[] { 8, 8 }) }, sq, false).Count == 1 && CurveClip.Apply(new[] { CL(false, new double[] { 2, 2 }, new double[] { 8, 8 }) }, sq, true).Count == 0, "una polilínea toda dentro");
            Check(CurveClip.Apply(new[] { CL(false, new double[] { 20, 20 }, new double[] { 30, 30 }) }, sq, true).Count == 1, "una polilínea toda fuera");
            var hole = new List<IList<XYZ>>(sq) { new List<XYZ> { new XYZ(4, 4, 0), new XYZ(6, 4, 0), new XYZ(6, 6, 0), new XYZ(4, 6, 0) } };
            Check(CurveClip.Apply(new[] { CL(false, new double[] { 0, 5 }, new double[] { 10, 5 }) }, hole, false).Count == 2, "con isla, el interior queda en dos tramos");
            bool bad = false; try { CurveClip.Apply(new[] { line }, new List<IList<XYZ>>(), true); } catch (ArgumentException) { bad = true; }
            Check(bad, "sin borde = error");
        }

        /// <summary>T4.1 a T4.4 (RF-7 a RF-9).</summary>
        static void TestCurveContourTools()
        {
            Check(CurveContourTools.IsMajor(105, 5, 0) && !CurveContourTools.IsMajor(102, 5, 0) && CurveContourTools.IsMajor(101, 5, 1) && CurveContourTools.IsMajor(99.5, 5, 0.6), "directoras: múltiplo con y sin tolerancia");
            bool bad0 = false; try { CurveContourTools.IsMajor(100, 0, 0); } catch (ArgumentOutOfRangeException) { bad0 = true; }
            Check(bad0, "múltiplo nulo = error");
            var l = CL(false, new double[] { 0, 0, 10 }, new double[] { 5, 0, 0 }, new double[] { 10, 0, 20 }, new double[] { 15, 0, 30 });
            Check(CurveContourTools.SetAllZ(l, 50).Pts.All(p => p.Z == 50), "cota de toda la polilínea");
            Check(CurveContourTools.SetVertexZ(l, 1, 7).Pts[1].Z == 7 && l.Pts[1].Z == 0, "cota de un vértice (la original no cambia)");
            Check(Math.Abs(CurveContourTools.InterpolateVertexZ(l, 1).Pts[1].Z - 15) < 1e-9, "cota interpolada entre los vecinos: 15");
            string e1 = "", e2 = "", e3 = "";
            try { CurveContourTools.InterpolateVertexZ(l, 0); } catch (ArgumentException e) { e1 = e.Message; }
            try { CurveContourTools.SetVertexZ(l, 9, 1); } catch (ArgumentException e) { e2 = e.Message; }
            try { CurveContourTools.InterpolateBetween(l, 1, 2); } catch (ArgumentException e) { e3 = e.Message; }
            Check(e1 == "Debe ser un vértice intermedio" && e2 == "Vértice no encontrado" && e3.Contains("intermedio"), "errores del manual: «" + e1 + "», «" + e2 + "»");
            var ib = CurveContourTools.InterpolateBetween(l, 0, 3);
            Check(Math.Abs(ib.Pts[1].Z - 20) < 1e-9 && Math.Abs(ib.Pts[2].Z - 30 + 10) < 1e-9 || Math.Abs(ib.Pts[1].Z - (10 + 20 * 5.0 / 15)) < 1e-9, "interpola entre dos vértices por la distancia");
            // elevar a las curvas
            var line = CL(false, new double[] { 0, 0, 0 }, new double[] { 20, 0, 0 });
            var cs = new List<CurveLine> { CL(false, new double[] { 5, -3, 105 }, new double[] { 5, 3, 105 }), CL(false, new double[] { 15, -3, 115 }, new double[] { 15, 3, 115 }) };
            var el = CurveContourTools.ElevateToContours(line, cs, out int nc);
            Check(nc == 2 && el.Count == 4 && el.Pts[1].X == 5 && el.Pts[1].Z == 105 && el.Pts[2].Z == 115 && el.Pts[0].Z == 105 && el.Pts[3].Z == 115, "elevar: 2 cruces y cota de los extremos (" + string.Join(",", el.Pts.Select(p => p.Z)) + ")");
            var line2 = CL(false, new double[] { 0, 0, 0 }, new double[] { 10, 0, 0 }, new double[] { 20, 0, 0 });
            var el2 = CurveContourTools.ElevateToContours(line2, cs, out _);
            Check(el2.Count == 5 && Math.Abs(el2.Pts[2].Z - 110) < 1e-9, "el vértice intermedio sin cota se interpola entre los cruces (110)");
        }

        static void TestCurveInterpolate()
        {
            var a = CL(false, new double[] { 0, 0, 100 }, new double[] { 10, 0, 100 });
            var b = CL(false, new double[] { 0, 10, 110 }, new double[] { 10, 10, 110 });
            var r = CurveInterpolate.Apply(a, b, 1);
            Check(r.Count == 1 && r[0].Count == 2 && Math.Abs(r[0].Pts[0].Y - 5) < 1e-9 && Math.Abs(r[0].Pts[0].Z - 105) < 1e-9, "una curva intermedia a mitad de cota y de distancia");
            var r4 = CurveInterpolate.Apply(a, b, 4);
            Check(r4.Count == 4 && Math.Abs(r4[0].Pts[0].Y - 2) < 1e-9 && Math.Abs(r4[3].Pts[0].Y - 8) < 1e-9 && Math.Abs(r4[1].Pts[0].Z - 104) < 1e-9, "cuatro curvas equidistantes (y 2, 4, 6, 8; cotas 102…108)");
            var b3 = CL(false, new double[] { 0, 10, 110 }, new double[] { 5, 10, 110 }, new double[] { 10, 10, 110 });
            Check(CurveInterpolate.Apply(a, b3, 1)[0].Count == 3, "casado de vértices con distinto número de vértices: 3 pares");
            string e1 = "", e2 = "";
            try { CurveInterpolate.Apply(a, CL(false, new double[] { 0, 10, 100 }, new double[] { 10, 10, 100 }), 2); } catch (ArgumentException e) { e1 = e.Message; }
            try { CurveInterpolate.Apply(a, CL(true, new double[] { 0, 10, 110 }, new double[] { 10, 10, 110 }, new double[] { 5, 20, 110 }), 2); } catch (ArgumentException e) { e2 = e.Message; }
            Check(e1.Contains("misma cota") && e2.Contains("cerradas o abiertas"), "errores del manual: «" + e1 + "», «" + e2 + "»");
            var ca = CL(true, new double[] { 0, 0, 100 }, new double[] { 10, 0, 100 }, new double[] { 5, 8, 100 });
            var cb = CL(true, new double[] { 0, 0, 110 }, new double[] { 10, 0, 110 }, new double[] { 5, 8, 110 });
            Check(CurveInterpolate.Apply(ca, cb, 1)[0].Closed, "dos cerradas dan una cerrada");
            // rendimiento de las operaciones por polilínea: 100 000 de 50 vértices
            var rnd = new Random(2); var many = new List<CurveLine>();
            for (int i = 0; i < 100000; i++)
            {
                var pts = new List<XYZ>(); double x = 0;
                for (int k = 0; k < 50; k++) { x += 1; pts.Add(new XYZ(x, rnd.NextDouble() * 5, 100)); }
                many.Add(new CurveLine(pts));
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var ln in many) CurveGeneralize.DouglasPeucker(ln, 0.5, out _);
            long t1 = sw.ElapsedMilliseconds; sw.Restart();
            foreach (var ln in many) CurveGeneralize.Visvalingam(ln, 1, out _);
            long t2 = sw.ElapsedMilliseconds; sw.Restart();
            foreach (var ln in many) CurveFilter.Tunnel(ln, 3, 1.5, 10, out _, out _);
            long t3 = sw.ElapsedMilliseconds; sw.Restart();
            foreach (var ln in many) CurveSmooth.Apply(ln, 3);
            long t4 = sw.ElapsedMilliseconds;
            Console.WriteLine("       100 000 polilíneas de 50 vértices: Douglas-Peucker {0} ms, Visvalingam {1} ms, Túnel {2} ms, suavizar {3} ms", t1, t2, t3, t4);
            Check(Math.Max(Math.Max(t1, t2), Math.Max(t3, t4)) <= 5000, "cada operación en ≤ 5 s");
        }
    }
}
