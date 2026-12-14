using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 056 (Alineaciones ▸ Dibujo de elementos) con los oráculos de el programa de referencia (§72 de Funciones_probadas.md;
        // geometría de entrada de _pruebas\alineaciones_056\volcado.txt).

        static void Near056(double got, double exp, double tol, string what)
        {
            Check(Math.Abs(got - exp) <= tol, what + ": " + got.ToString("R", CultureInfo.InvariantCulture) + " y se esperaba " + exp.ToString("R", CultureInfo.InvariantCulture));
        }

        static void NearGon056(double got, double exp, string what)
        {
            Check(Math.Abs(AxisMath.DiffGon(got, exp)) <= 1e-5, what + ": " + got.ToString("R", CultureInfo.InvariantCulture) + " gon y se esperaba " + exp.ToString("R", CultureInfo.InvariantCulture));
        }

        static void Pt056(double x, double y, double ex, double ey, string what, double tol = 1e-3)
        {
            Check(Math.Abs(x - ex) <= tol && Math.Abs(y - ey) <= tol, what + ": (" + x.ToString("0.####", CultureInfo.InvariantCulture) + ", " + y.ToString("0.####", CultureInfo.InvariantCulture)
                + ") y se esperaba (" + ex.ToString("0.####", CultureInfo.InvariantCulture) + ", " + ey.ToString("0.####", CultureInfo.InvariantCulture) + ")");
        }

        static void End056(TraceElement e, double ex, double ey, string what) { double x, y; e.EndPoint(out x, out y); Pt056(x, y, ex, ey, what); }

        static void Throws056(Action a, string what, string message = null)
        {
            try { a(); }
            catch (TraceException e)
            {
                Check(message == null || e.Message == message, what + ": mensaje «" + e.Message + "» y se esperaba «" + message + "»");
                return;
            }
            throw new Exception("Comprobación fallida: " + what + " debería dar error");
        }

        /// <summary>Continuidad de la cadena: cada elemento empieza donde acaba el anterior, con el mismo azimut y la misma curvatura.</summary>
        static void Continuous056(IList<TraceElement> chain, string what)
        {
            for (int i = 1; i < chain.Count; i++)
            {
                double x, y; chain[i - 1].EndPoint(out x, out y);
                Pt056(chain[i].X, chain[i].Y, x, y, what + ": unión " + i, 1e-6);
                NearGon056(chain[i].Azimuth, chain[i - 1].EndAzimuth, what + ": azimut en la unión " + i);
                if (chain[i].Kind == TraceKind.Clothoid || chain[i - 1].Kind == TraceKind.Clothoid)
                    Near056(chain[i].CurvatureAt(0), chain[i - 1].CurvatureAt(chain[i - 1].Length), 1e-6, what + ": curvatura en la unión " + i);
            }
        }

        // Rectas del vértice de §72 (L1 al este hasta el vértice 420100, L2 a 50 gon) a la altura Y; picks a media recta.
        static TraceRef L1_056(double y) { return TraceRef.Line(420000, y, 420100, y, 420050, y); }
        static TraceRef L2_056(double y) { return TraceRef.Line(420100, y, 420170.710678, y + 70.710678, 420135, y + 35); }

        // Semicircunferencia superior (como un ARC de 0 a π) con el pick arriba.
        static TraceRef Upper056(double cx, double cy, double r) { return TraceRef.Arc(cx, cy, r, 0, Math.PI, cx, cy + r); }

        // ------------------------------------------------------------- T1: elemento, aislados y detalles

        static void TestElement056()
        {
            // recta, curva y clotoide 0 ↔ R como AxisElement
            var cases = new[]
            {
                TraceElement.NewLine(100, 200, 37.5, 80),
                TraceElement.NewArc(100, 200, 37.5, 60, 80), TraceElement.NewArc(100, 200, 337.5, -60, 80),
                TraceElement.NewClothoid(100, 200, 37.5, 0, 60, 50), TraceElement.NewClothoid(100, 200, 37.5, 0, -60, 50),
                TraceElement.NewClothoid(100, 200, 37.5, 60, 0, 50), TraceElement.NewClothoid(100, 200, 37.5, -60, 0, 50),
            };
            foreach (var t in cases)
            {
                var a = t.ToAxisElement();
                for (double s = 0; s <= t.Length + 1e-9; s += t.Length / 7)
                {
                    double x1, y1, z1, x2, y2, z2;
                    t.PointAt(s, out x1, out y1, out z1); a.PointAt(s, out x2, out y2, out z2);
                    Pt056(x1, y1, x2, y2, t + " frente a AxisElement en s=" + s, 1e-9);
                    NearGon056(z1, z2, t + ": azimut en s=" + s);
                    Near056(t.RadiusAt(s), a.RadiusAt(s), 1e-6 * Math.Max(1, Math.Abs(a.RadiusAt(s))), t + ": radio en s=" + s);
                }
            }

            // clotoide R1 ↔ R2 = tramo de la clotoide 0 ↔ R2 (creciente) y de su inversa (decreciente)
            foreach (int sg in new[] { 1, -1 })
            {
                var b = TraceElement.NewClothoid(1000, 2000, 123.4, 0, sg * 50, 70); // L 98
                double s0 = 70.0 * 70 / 100, x, y, az;
                b.PointAt(s0, out x, out y, out az);
                var g = TraceElement.NewClothoid(x, y, az, sg * 100, sg * 50, 70);
                Near056(g.Length, b.Length - s0, 1e-9, "longitud de R100 → R50");
                double ex, ey, eaz; b.EndPoint(out ex, out ey); eaz = b.EndAzimuth;
                var gd = TraceElement.NewClothoid(ex, ey, eaz + 200, -sg * 50, -sg * 100, 70);
                for (double s = 0; s <= g.Length + 1e-9; s += g.Length / 9)
                {
                    double x1, y1, z1, x2, y2, z2;
                    g.PointAt(s, out x1, out y1, out z1); b.PointAt(s0 + s, out x2, out y2, out z2);
                    Pt056(x1, y1, x2, y2, "R100 → R50 (" + sg + ") en s=" + s, 1e-9);
                    NearGon056(z1, z2, "R100 → R50: azimut en s=" + s);
                    gd.PointAt(s, out x1, out y1, out z1); b.PointAt(b.Length - s, out x2, out y2, out z2);
                    Pt056(x1, y1, x2, y2, "R50 → R100 (" + sg + ") en s=" + s, 1e-9);
                    NearGon056(z1, z2 + 200, "R50 → R100: azimut en s=" + s);
                }
                Near056(g.RadiusAt(0), sg * 100, 1e-6, "radio inicial"); Near056(g.RadiusAt(g.Length), sg * 50, 1e-6, "radio final");
                // invertir dos veces = el original
                var rr = g.Reversed().Reversed();
                Pt056(rr.X, rr.Y, g.X, g.Y, "invertir dos veces", 1e-7); NearGon056(rr.Azimuth, g.Azimuth, "invertir dos veces: azimut");
                Check(rr.Re == g.Re && rr.Rs == g.Rs, "invertir dos veces: radios");
            }

            // discretización: un vértice por metro más el final [§72: L 32 → 33, L 36 → 37, L 49,19 → 51]
            Check(TraceElement.NewClothoid(0, 0, 0, 0, 50, 40).Sample(1).Count == 33, "L 32: 33 vértices");
            Check(TraceElement.NewClothoid(0, 0, 0, 0, 100, 60).Sample(1).Count == 37, "L 36: 37 vértices");
            var cl = TraceElement.NewClothoid(0, 0, 0, 100, 50, 70.1374789747376);
            Check(cl.Sample(1).Count == 51, "L 49,19: 51 vértices: " + cl.Sample(1).Count);
        }

        static void TestIsolated056()
        {
            // Recta [§72 cuadro «Recta»]
            var l = TraceBuild.Line(420300, 4173000, 50, 100);
            End056(l, 420370.710678, 4173070.710678, "recta: F");
            var dl = TraceDetails.Of(l);
            Pt056(TraceDetails.Get(dl, "F").X, TraceDetails.Get(dl, "F").Y, 420370.711, 4173070.711, "recta: detalle F");
            Throws056(() => TraceBuild.Line(0, 0, 0, 0), "recta de longitud 0");

            // Curva [§72 cuadro «Curva Circular»]: Az 0, R 50, L 40 → arco y azimut de salida 50,929582; ARC de centro 420450/4173000
            var c = TraceBuild.ArcByLength(420400, 4173000, 0, 50, 40);
            NearGon056(c.EndAzimuth, 50.929582, "curva: azimut de salida");
            double cx, cy; c.Center(out cx, out cy); Pt056(cx, cy, 420450, 4173000, "curva: centro");
            var c2 = TraceBuild.ArcByAngle(420400, 4173000, 0, 50, 50.929582);
            Near056(c2.Length, 40, 1e-5, "curva por arco: longitud");
            var c3 = TraceBuild.ArcByExitAzimuth(420400, 4173000, 0, 50, 50.929582);
            Near056(c3.Length, 40, 1e-5, "curva por azimut de salida: longitud");
            Near056(TraceBuild.ArcLengthKeepingAngle(50, 40, 100), 80, 1e-9, "cambiar el radio conserva el arco");
            Throws056(() => TraceBuild.ArcByLength(0, 0, 0, 0, 10), "curva de radio 0");

            var d = TraceDetails.Of(c);
            Func<string, double> V = n => TraceDetails.Get(d, n).Value;
            Action<string, double, double> P = (n, x, y) => Pt056(TraceDetails.Get(d, n).X, TraceDetails.Get(d, n).Y, x, y, "detalles de la curva: " + n);
            P("Te", 420400, 4173000); P("Ts", 420415.165, 4173035.868); P("O", 420450, 4173000); P("V", 420400, 4173021.140); P("B", 420403.947, 4173019.471);
            Near056(V("R"), 50, 1e-3, "R"); Near056(V("TeV"), 21.140, 1e-3, "TeV"); Near056(V("VB"), 4.285, 1e-3, "VB"); Near056(V("D"), 40, 1e-3, "D");
            Near056(V("C"), 38.942, 1e-3, "C"); Near056(V("C/2"), 19.471, 1e-3, "C/2"); Near056(V("BM"), 3.947, 1e-3, "BM");
            Near056(V("Ac"), 50.929582, 1e-6, "Ac"); Near056(V("Av"), 149.070418, 1e-6, "Av"); Near056(V("Atc"), 25.464791, 1e-6, "Atc");

            // Clotoide [§72 cuadro «Clotoide»]: Az 100, Re 0, Rs 100, A 60 → L 36, Az salida 111,459156
            var k = TraceBuild.Clothoid(420500, 4173000, 100, 0, 100, 60);
            Near056(k.Length, 36, 1e-9, "clotoide: L"); NearGon056(k.EndAzimuth, 111.459156, "clotoide: azimut de salida");
            End056(k, 420535.884, 4172997.845, "clotoide: Ts");
            Near056(TraceBuild.ClothoidByLength(420500, 4173000, 100, 0, 100, 36).A, 60, 1e-9, "clotoide por longitud: A");
            Near056(TraceBuild.ClothoidByExitAzimuth(420500, 4173000, 100, 0, 100, 111.459156).Length, 36, 1e-4, "clotoide por azimut de salida: L");
            var dk = TraceDetails.Of(k);
            Func<string, double> W = n => TraceDetails.Get(dk, n).Value;
            Pt056(TraceDetails.Get(dk, "Ts").X, TraceDetails.Get(dk, "Ts").Y, 420535.884, 4172997.845, "detalles de la clotoide: Ts");
            Pt056(TraceDetails.Get(dk, "V").X, TraceDetails.Get(dk, "V").Y, 420524.041, 4173000, "detalles de la clotoide: V");
            Near056(W("R"), 100, 1e-3, "R"); Near056(W("A"), 60, 1e-3, "A"); Near056(W("L"), 36, 1e-3, "L");
            Near056(W("X"), 35.884, 1e-3, "X"); Near056(W("Y"), 2.155, 1e-3, "Y"); Near056(W("X0"), 17.981, 1e-3, "X0"); Near056(W("Y0"), 100.539, 1e-3, "Y0");
            Near056(W("TC"), 12.037, 1e-3, "TC"); Near056(W("TL"), 24.041, 1e-3, "TL"); Near056(W("Tau"), 11.459156, 1e-6, "Tau"); Near056(W("incR"), 0.539, 1e-3, "incR");
            // la invertida da los mismos detalles
            var dki = TraceDetails.Of(k.Reversed());
            Near056(TraceDetails.Get(dki, "TL").Value, 24.041, 1e-3, "invertida: TL");

            // Invertir [§72]: origen = Ts, Az 311,459156, Re −100, Rs 0; dibujada de Ts al origen
            var inv = k.Reversed();
            Pt056(inv.X, inv.Y, 420535.883534829, 4172997.8449937, "invertida: origen");
            NearGon056(inv.Azimuth, 311.45915590112, "invertida: azimut");
            Check(inv.Re == -100 && inv.Rs == 0, "invertida: Re −100 y Rs 0: " + inv.Re + " " + inv.Rs);
            NearGon056(inv.EndAzimuth, 300, "invertida: azimut de salida");
            var smp = inv.Sample(1);
            Pt056(smp[smp.Count - 1][0], smp[smp.Count - 1][1], 420500, 4173000, "invertida: último vértice");
            Check(smp.Count == 37, "invertida: 37 vértices");

            Throws056(() => TraceBuild.Clothoid(0, 0, 0, 0, 0, 10), "clotoide con los dos radios nulos");
            Throws056(() => TraceBuild.Clothoid(0, 0, 0, 50, -100, 10), "clotoide con radios de distinto signo");
            Throws056(() => TraceBuild.Clothoid(0, 0, 0, 50, 50, 10), "clotoide con radios iguales");
            Throws056(() => TraceBuild.Clothoid(0, 0, 0, 0, 10, 100), "clotoide de más de 200 gon");
        }

        static void TestByPoints056()
        {
            // [§72] tres puntos a derechas: ARC de centro 420050/4167947,5, R 72,5, de 0,80978 a 2,33181 (sentido −1 = horario)
            var a = TraceBuild.ArcThreePoints(420000, 4168000, 420050, 4168020, 420100, 4168000);
            double cx, cy; a.Center(out cx, out cy);
            Pt056(cx, cy, 420050, 4167947.5, "3 puntos horario: centro"); Near056(a.Radius, 72.5, 1e-6, "3 puntos horario: radio +");
            End056(a, 420100, 4168000, "3 puntos horario: final");
            Near056(a.Length, 72.5 * (2.33180908122473 - 0.80978357277527), 1e-6, "3 puntos horario: longitud");
            var b = TraceBuild.ArcThreePoints(420000, 4168100, 420050, 4168080, 420100, 4168100);
            b.Center(out cx, out cy);
            Pt056(cx, cy, 420050, 4168152.5, "3 puntos antihorario: centro"); Near056(b.Radius, -72.5, 1e-6, "3 puntos antihorario: radio −");
            Throws056(() => TraceBuild.ArcThreePoints(0, 0, 10, 10, 20, 20), "3 puntos alineados", "No se puede calcular curva (3 puntos)");

            // origen, centro y final aproximado (D-6): de 420000/4168300 al cuarto de arriba por el camino más corto (horario)
            var o = TraceBuild.ArcOriginCenter(420000, 4168300, 420050, 4168300, 420050, 4168400);
            Near056(o.Radius, 50, 1e-9, "origen y centro: R +50"); Near056(o.Length, 25 * Math.PI, 1e-9, "origen y centro: un cuarto");
            End056(o, 420050, 4168350, "origen y centro: final proyectado");
            var o2 = TraceBuild.ArcOriginCenter(420000, 4168300, 420050, 4168300, 420060, 4168200);
            Near056(o2.Radius, -50, 1e-9, "origen y centro hacia abajo: a izquierdas");
            var o3 = TraceBuild.ArcOriginCenter(420000, 4168300, 420050, 4168300, 420150, 4168300);
            Near056(o3.Radius, 50, 1e-9, "final enfrente: horario"); Near056(o3.Length, 50 * Math.PI, 1e-9, "final enfrente: media circunferencia");
        }

        // ------------------------------------------------------------- T2: curvas y rectas entre elementos

        static void TestArcTangent056()
        {
            // [§72] rectas que forman 50 gon; radio, recorte de la recta 1 y PK de la cadena
            var cases = new[]
            {
                new { By = TraceCurveBy.Radius, V = 50.0, Dy = 0, R = 50.0, Cut = 420079.289321881, Pk3 = 118.559230050961 },
                new { By = TraceCurveBy.Length, V = 50.0, Dy = 200, R = 63.6619772201331, Cut = 420073.630345628, Pk3 = 123.630345614735 },
                new { By = TraceCurveBy.Chord, V = 40.0, Dy = 400, R = 52.2625185821158, Cut = 420078.352155999, Pk3 = 119.399042108083 },
                new { By = TraceCurveBy.Tangent, V = 25.0, Dy = 600, R = 60.3553390418207, Cut = 420075.000000008, Pk3 = 122.402972442185 },
                new { By = TraceCurveBy.Sagitta, V = 5.0, Dy = 800, R = 65.6853558888556, Cut = 420072.792234742, Pk3 = 124.381392618551 },
                new { By = TraceCurveBy.Point, V = 0.0, Dy = 1000, R = 135.327027769744, Cut = 420043.945709742, Pk3 = 150.231308810337 },
            };
            foreach (var t in cases)
            {
                double y = 4169000 + t.Dy;
                var s = TraceCurves.ArcTangent(L1_056(y), L2_056(y), t.By, t.V, 420095, 4170010);
                var arc = s.New[0];
                Near056(arc.Radius, -t.R, 1e-3, t.By + ": radio (a izquierdas)");
                End056(s.Ref1, t.Cut, y, t.By + ": recta 1 recortada");
                Pt056(s.Ref1.X, s.Ref1.Y, 420000, y, t.By + ": la recta 1 empieza donde estaba");
                End056(s.Ref2, 420170.710678, y + 70.710678, t.By + ": la recta 2 acaba donde estaba");
                var ch = s.ChainElements();
                Continuous056(ch, t.By.ToString());
                Near056(ch[1].Pk, t.Cut - 420000, 1e-3, t.By + ": PK de la curva");
                Near056(ch[2].Pk, t.Pk3, 1e-3, t.By + ": PK de la recta 2");
                Check(s.Message.StartsWith("Curva R=", StringComparison.Ordinal), "mensaje: " + s.Message);
            }
            // da igual dónde se designe cada recta mientras sea del mismo lado del vértice
            var s2 = TraceCurves.ArcTangent(TraceRef.Line(420100, 4169000, 420000, 4169000, 420010, 4169000), L2_056(4169000), TraceCurveBy.Radius, 50);
            End056(s2.Ref1, 420079.289321881, 4169000, "recta 1 dibujada al revés");
            Throws056(() => TraceCurves.ArcTangent(L1_056(0), TraceRef.Line(0, 10, 100, 10, 50, 10), TraceCurveBy.Radius, 50), "rectas paralelas", TraceCurves.Parallel);
            Throws056(() => TraceCurves.ArcTangent(L1_056(4169000), L2_056(4169000), TraceCurveBy.Radius, 500), "curva que no cabe");
            Throws056(() => TraceCurves.ArcTangent(L1_056(4170000), L2_056(4170000), TraceCurveBy.Point, 0, 420050, 4170000), "punto sobre una recta", "El punto pertenece a una recta");
        }

        static void TestArcBetween056()
        {
            // [§72] dos curvas de R 30 (centros 420330 y 420450), picks arriba, R 40: todas las soluciones son tangentes
            double y = 4173300;
            var r1 = Upper056(420330, y, 30); var r2 = Upper056(420450, y, 30);
            var all = TraceCurves.ArcBetweenCandidates(r1, r2, 40);
            Check(all.Count >= 4, "al menos 4 soluciones: " + all.Count);
            foreach (var s in all)
            {
                Continuous056(s.ChainElements(), "curva entre curvas");
                double cx, cy; s.New[0].Center(out cx, out cy);
                double d1 = Math.Sqrt((cx - 420330) * (cx - 420330) + (cy - y) * (cy - y)), d2 = Math.Sqrt((cx - 420450) * (cx - 420450) + (cy - y) * (cy - y));
                Check((Math.Abs(d1 - 70) < 1e-3 || Math.Abs(d1 - 10) < 1e-3) && (Math.Abs(d2 - 70) < 1e-3 || Math.Abs(d2 - 10) < 1e-3), "centro tangente: " + d1 + " " + d2);
                Near056(Math.Abs(s.New[0].Radius), 40, 1e-9, "radio 40");
            }
            // la automática: tangente exterior a las dos (centro a 70 de cada una), por arriba (D-4: la de los picks)
            var best = TraceCurves.ArcBetween(r1, r2, 40);
            double bx, by; best.New[0].Center(out bx, out by);
            Pt056(bx, by, 420390, y + 36.0555128, "automática: centro (por arriba)");
            // recta y curva
            var lc = TraceCurves.ArcBetween(TraceRef.Line(420200, y - 100, 420400, y - 100, 420250, y - 100), Upper056(420450, y - 100, 30), 40);
            Continuous056(lc.ChainElements(), "curva entre recta y curva");
            Throws056(() => TraceCurves.ArcBetween(r1, Upper056(420330, y, 30), 40), "la misma curva", "Las curvas deben ser distintas");
        }

        static void TestLineBetween056()
        {
            // [§72 rec2c] curvas R 30 en 420050 y 420250 (Y 4168600), picks arriba → recta por arriba y arcos recortados en π/2
            double y = 4168600;
            var s = TraceCurves.LineBetween(Upper056(420050, y, 30), Upper056(420250, y, 30));
            Pt056(s.New[0].X, s.New[0].Y, 420050, y + 30, "recta entre curvas: inicio");
            End056(s.New[0], 420250, y + 30, "recta entre curvas: final");
            Pt056(s.Ref1.X, s.Ref1.Y, 420020, y, "curva 1 desde su extremo izquierdo"); Near056(s.Ref1.Radius, 30, 1e-9, "curva 1 a derechas (sentido −1)");
            Near056(s.Ref1.Length, 15 * Math.PI, 1e-6, "curva 1: un cuarto");
            End056(s.Ref2, 420280, y, "curva 2 hasta su extremo derecho"); Near056(s.Ref2.Radius, 30, 1e-9, "curva 2 a derechas");
            var ch = s.ChainElements();
            Continuous056(ch, "recta entre curvas");
            Near056(ch[1].Pk, 47.12388981, 1e-6, "PK de la recta"); Near056(ch[2].Pk, 247.12388981, 1e-6, "PK de la curva 2");
            Throws056(() => TraceCurves.LineBetween(Upper056(0, 0, 30), Upper056(0, 0, 50)), "curvas concéntricas");
        }

        // ------------------------------------------------------------- T3: clotoides

        static void TestClothoidsLines056()
        {
            // [§72 clcurcl2r] R 50, A1 = A2 = 40 → L 32; recta 1 recortada en 420062,9916; recta 2 desde 420126,1689
            double y = 4170200;
            var s = TraceClothoids.CurveClothoidLines(L1_056(y), L2_056(y), 50, 40, 40);
            Check(s.New.Count == 3, "C-C-C: 3 elementos: " + s.New.Count);
            Near056(s.New[0].Length, 32, 1e-9, "C-C-C: L 32"); Check(s.New[0].Re == 0 && s.New[0].Rs == -50, "C-C-C: clotoide 0 → −50");
            End056(s.Ref1, 420062.991607756, y, "C-C-C: recta 1");
            Pt056(s.Ref2.X, s.Ref2.Y, 420126.168885116, 4170226.16888512, "C-C-C: recta 2");
            Pt056(s.New[1].X, s.New[1].Y, 420094.66547754, 4170203.38844843, "C-C-C: inicio de la curva");
            var ch = s.ChainElements();
            Continuous056(ch, "C-C-C");
            Near056(ch[2].Pk, 94.9916077561211, 1e-6, "C-C-C: PK de la curva"); Near056(ch[4].Pk, 134.26151591119, 1e-6, "C-C-C: PK de la recta 2");
            Throws056(() => TraceClothoids.CurveClothoidLines(L1_056(y), L2_056(y), 50, 80, 80), "clotoides demasiado largas", "La longitud de las clotoides es demasiado larga");
            Throws056(() => TraceClothoids.CurveClothoidLines(L1_056(0), TraceRef.Line(0, 5, 100, 5, 50, 5), 50, 40, 40), "rectas paralelas", "Las rectas no se cortan");

            // [§72 clcl2r] R 50 → A 44,311 (L = R·θ = 39,270); recta 1 recortada en 420059,2255
            y = 4170400;
            var c = TraceClothoids.ClothoidClothoidLines(L1_056(y), L2_056(y), 50);
            Near056(c.New[0].A, 44.3113462784238, 1e-6, "C-C: A"); Near056(c.New[0].Length, 50 * Math.PI / 4, 1e-9, "C-C: L = R·θ");
            End056(c.Ref1, 420059.225482764, y, "C-C: recta 1");
            End056(c.New[0], 420097.894107854, 4170405.08407338, "C-C: punto común");
            Pt056(c.Ref2.X, c.Ref2.Y, 420128.831937637, 4170428.83193764, "C-C: recta 2");
            Continuous056(c.ChainElements(), "C-C");
            Near056(c.ChainElements()[3].Pk, 137.765299123861, 1e-6, "C-C: PK de la recta 2");
        }

        static void TestClothoidsCurves056()
        {
            // [§72 clreccl2c] R 30 (420050) y R 40 (420250), A 25 y 30, picks arriba
            double y = 4170800;
            var s = TraceClothoids.ClothoidLineClothoid(Upper056(420050, y, 30), Upper056(420250, y, 40), 25, 30);
            Check(s.New.Count == 3, "C-R-C: 3 elementos");
            Pt056(s.New[0].X, s.New[0].Y, 420038.403973369, 4170827.66825198, "C-R-C: inicio de la clotoide 1");
            Check(s.New[0].Re == 30 && s.New[0].Rs == 0, "C-R-C: clotoide 30 → 0");
            Pt056(s.New[1].X, s.New[1].Y, 420058.843527449, 4170831.07740992, "C-R-C: inicio de la recta");
            End056(s.New[1], 420236.782201101, 4170839.91907133, "C-R-C: final de la recta");
            End056(s.New[2], 420259.18146076, 4170838.93200199, "C-R-C: final de la clotoide 2");
            var ch = s.ChainElements();
            Continuous056(ch, "C-R-C");
            Near056(ch[2].Pk, 56.0511003039132, 1e-3, "C-R-C: PK de la recta");

            // [§72 clcl2c] R 30 (420050) y R 40 (420160): tangencia y curvatura 0 en la unión (D-4: lo de el programa de referencia no se exige)
            y = 4171000;
            var cc = TraceClothoids.ClothoidClothoidCurves(Upper056(420050, y, 30), Upper056(420160, y, 40));
            Check(cc.New.Count == 2, "C-C entre curvas: 2 clotoides");
            Continuous056(cc.ChainElements(), "C-C entre curvas");
            Near056(cc.New[0].Rs, 0, 0, "C-C entre curvas: curvatura 0 en la unión");
            Near056(cc.New[0].A / cc.New[1].A, 0.75, 1e-9, "C-C entre curvas: A1/A2 = R1/R2");
            Console.WriteLine("       C-C entre curvas: A1 {0:0.###}, A2 {1:0.###} (el programa de referencia: 55,516 y 74,021)", cc.New[0].A, cc.New[1].A);

            // [§72 cl2c (2)] R 100 (420100) y R 50 (420149), holgura 1 → A 70,137 desde 420197,0146 / 4172724,2520
            y = 4172700;
            var big = TraceRef.Arc(420100, y, 100, -Math.PI / 2, Math.PI / 2, 420100 + 100 * Math.Cos(0.5), y + 100 * Math.Sin(0.5));
            var small = TraceRef.Arc(420149, y, 50, -Math.PI / 2, Math.PI / 2, 420149 + 50 * Math.Cos(-0.8), y + 50 * Math.Sin(-0.8));
            var e = TraceClothoids.ClothoidBetweenCurves(big, small);
            Near056(e.New[0].A, 70.1374789747376, 1e-3, "clotoide entre dos curvas: A (tolerancia de el programa de referencia)");
            Check(e.New[0].Re == 100 && e.New[0].Rs == 50, "clotoide entre dos curvas: 100 → 50");
            Pt056(e.New[0].X, e.New[0].Y, 420197.014636374, 4172724.25202601, "clotoide entre dos curvas: inicio");
            End056(e.New[0], 420193.047609879, 4172676.33973661, "clotoide entre dos curvas: final");
            // centros de curvatura de los extremos en los de las curvas (exacto); frente a el programa de referencia, a su tolerancia (0,001 en A y en gon)
            {
                double ax, ay, bx, by; e.New[0].CenterAt(0, out ax, out ay); e.New[0].CenterAt(e.New[0].Length, out bx, out by);
                Pt056(ax, ay, 420100, y, "clotoide entre dos curvas: centro inicial", 1e-6); Pt056(bx, by, 420149, y, "clotoide entre dos curvas: centro final", 1e-6);
            }
            Check(Math.Abs(AxisMath.DiffGon(e.New[0].Azimuth, 184.405091897793)) < 1e-3, "clotoide entre dos curvas: azimut inicial " + e.New[0].Azimuth);
            Continuous056(e.ChainElements(), "clotoide entre dos curvas");
            Throws056(() => TraceClothoids.ClothoidBetweenCurves(Upper056(0, 0, 100), Upper056(80, 0, 50)), "círculos no interiores", "Un circulo debe ser interior al otro");
            Throws056(() => TraceClothoids.ClothoidLineClothoid(Upper056(0, 0, 30), Upper056(5, 0, 40), 25, 30), "una curva dentro de la otra");
        }

        static void TestClothoidsTangent056()
        {
            // [§72 tancur (2)] recta 420000-420200, curva de centro 420150 / Y+51 y R 50 (retranqueo 1) → A 41,661, recta recortada en 420132,7131
            double y = 4172300;
            var curve = TraceRef.Arc(420150, y + 51, 50, Math.PI, 2 * Math.PI, 420150, y + 1);
            var s = TraceClothoids.ClothoidLineCurve(TraceRef.Line(420000, y, 420200, y, 420090, y), curve);
            // el programa de referencia itera hasta su tolerancia (con su A el retranqueo es 0,99984, no 1): A y el recorte a 0,002; la nuestra es exacta
            {
                double L, t, m, pp; TraceClothoids_Shift056(s.New[0].A, 50, out L, out t, out m, out pp);
                Near056(pp, 1, 1e-9, "tangente a recta y curva: retranqueo exacto");
            }
            Near056(s.New[0].A, 41.6609848540385, 2e-3, "tangente a recta y curva: A (tolerancia de el programa de referencia)");
            Check(s.New[0].Re == 0 && s.New[0].Rs == -50, "tangente a recta y curva: 0 → −50");
            { double x, yy; s.Ref1.EndPoint(out x, out yy); Pt056(x, yy, 420132.713103888, y, "tangente a recta y curva: recta recortada (tolerancia de el programa de referencia)", 2e-3); }
            { double x, yy; s.New[0].EndPoint(out x, out yy); Pt056(x, yy, 420167.009903929, 4172303.9822279, "tangente a recta y curva: final de la clotoide (tolerancia de el programa de referencia)", 2e-3); }
            Continuous056(s.ChainElements(), "tangente a recta y curva");
            // [§72 tancur] retranqueo 30 con la curva en el otro lado: sin solución
            y = 4171800;
            Throws056(() => TraceClothoids.ClothoidLineCurve(TraceRef.Line(420000, y, 420100, y, 420090, y), TraceRef.Arc(420150, y + 80, 50, 0, Math.PI, 420150, y + 30)).ToString(), "retranqueo 30 sin solución");

            // [§72 tanpun] recta 420000-420100 y punto 420160 / Y+20 → Rs −33,898, A 47,293, termina en el punto
            y = 4172000;
            var p = TraceClothoids.ClothoidLineEndPoint(TraceRef.Line(420000, y, 420100, y, 420090, y), 420160, y + 20);
            Near056(p.New[0].Rs, -33.8979226356232, 1e-3, "tangente a recta y punto: Rs");
            Near056(p.New[0].A, 47.2931075385431, 1e-3, "tangente a recta y punto: A");
            Pt056(p.New[0].X, p.New[0].Y, 420100, y, "tangente a recta y punto: desde el extremo");
            { double x, yy; p.New[0].EndPoint(out x, out yy); Pt056(x, yy, 420160, y + 20, "tangente a recta y punto: final exacto", 1e-6); }
            Check(!p.Chain && p.Ref1 == null, "tangente a recta y punto: la recta no se agrupa");
            Throws056(() => TraceClothoids.ClothoidLineEndPoint(TraceRef.Line(420000, y, 420100, y, 420090, y), 420050, y + 20), "punto detrás", "El punto no puede proyectarse sobre la recta");
        }

        static void TraceClothoids_Shift056(double a, double r, out double l, out double tau, out double m, out double p)
        {
            l = a * a / r; tau = l / (2 * r); double x, y; ClothoidMath.Local(a, l, out x, out y); m = x - r * Math.Sin(tau); p = y + r * Math.Cos(tau) - r;
        }

        static void TestSpeed056()
        {
            var sw = Stopwatch.StartNew();
            int n = 0;
            for (int i = 0; i < 10; i++)
            {
                TraceCurves.ArcTangent(L1_056(0), L2_056(0), TraceCurveBy.Point, 0, 420095, 10); n++;
                TraceCurves.ArcBetweenCandidates(Upper056(420330, 0, 30), Upper056(420450, 0, 30), 40); n++;
                TraceClothoids.ClothoidClothoidCurves(Upper056(420050, 0, 30), Upper056(420160, 0, 40)); n++;
                TraceClothoids.ClothoidBetweenCurves(Upper056(420100, 0, 100), Upper056(420149, 0, 50)); n++;
                TraceClothoids.ClothoidLineCurve(TraceRef.Line(420000, 0, 420200, 0, 420090, 0), TraceRef.Arc(420150, 51, 50, Math.PI, 2 * Math.PI, 420150, 1)); n++;
                TraceClothoids.ClothoidLineEndPoint(TraceRef.Line(420000, 0, 420100, 0, 420090, 0), 420160, 20); n++;
            }
            double ms = sw.Elapsed.TotalMilliseconds / n;
            Check(ms <= 50, "una construcción en ≤ 50 ms: " + ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            sw.Restart();
            var k = TraceElement.NewClothoid(0, 0, 0, 0, 2000, 2000); // L 2000
            var pts = k.Sample(1);
            Check(pts.Count == 2001 && sw.ElapsedMilliseconds < 1000, "clotoide de 2 km discretizada en < 1 s: " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
