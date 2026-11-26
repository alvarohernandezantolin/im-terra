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
        /// <summary>Carpeta de las bocinas de Ejemplo14 (variable ITCP_EJEMPLOS o C:\REF25_Ejemplos); null si no existe.</summary>
        static string Ejemplo14Resultado()
        {
            string d = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            d = Path.Combine(string.IsNullOrWhiteSpace(d) ? @"C:\REF25_Ejemplos" : d, "Ejemplo14", "resultado");
            return Directory.Exists(d) ? d : null;
        }

        static JunctionRoad StraightRoad(string name, double x0, double y0, double x1, double y1, double z0 = 100, double z1 = 100)
        {
            var axis = AxisBuilder.FromVertices(new[] { x0, x1 }, new[] { y0, y1 }, null, 0, false);
            var g = new GradeLine { Name = name };
            g.Vertices.Add(new GradeVertex { Pk = 0, Elevation = z0 });
            g.Vertices.Add(new GradeVertex { Pk = axis.EndPk, Elevation = z1 });
            return new JunctionRoad { Name = name, Axis = axis, Grade = g };
        }

        /// <summary>Comprobaciones comunes de tangencia: empieza en P0 con la dirección del principal y acaba en P1 con la del secundario.</summary>
        static void CheckJunctionEnds(JunctionGeometry j, JunctionRoad main, JunctionHook hm, JunctionRoad sec, JunctionHook hs, string what)
        {
            var a = j.Axis;
            var e0 = a.Elements[0];
            double ex, ey; a.EndPoint(out ex, out ey);
            double ax, ay, azM, bx, by, azS;
            JunctionAxis.Hook(main.Axis, hm, "principal", out ax, out ay, out azM);
            JunctionAxis.Hook(sec.Axis, hs, "secundario", out bx, out by, out azS);
            Check(Math.Abs(e0.X - ax) < 1e-6 && Math.Abs(e0.Y - ay) < 1e-6 && Math.Abs(ex - bx) < 1e-6 && Math.Abs(ey - by) < 1e-6, what + ": empieza y acaba en los enganches");
            // la dirección inicial es la del vial principal (en uno de los dos sentidos) y la final la del secundario
            double dm = Math.Abs(AxisMath.DiffGon(e0.Azimuth, azM)), ds = Math.Abs(AxisMath.DiffGon(a.Elements[a.Elements.Count - 1].EndAzimuth, azS));
            Check((dm < 1e-6 || Math.Abs(dm - 200) < 1e-6) && (ds < 1e-6 || Math.Abs(ds - 200) < 1e-6), what + ": tangente a los dos viales en los extremos (" + dm.ToString("0.#####", CultureInfo.InvariantCulture) + " y " + ds.ToString("0.#####", CultureInfo.InvariantCulture) + " gon)");
            // continuidad de azimut y de punto entre elementos
            for (int i = 0; i + 1 < a.Elements.Count; i++)
            {
                double px, py; a.Elements[i].EndPoint(out px, out py);
                Check(Math.Abs(px - a.Elements[i + 1].X) < 1e-6 && Math.Abs(py - a.Elements[i + 1].Y) < 1e-6 && Math.Abs(AxisMath.DiffGon(a.Elements[i].EndAzimuth, a.Elements[i + 1].Azimuth)) < 1e-6, what + ": continuidad en el elemento " + i);
            }
        }

        /// <summary>T0.1 (RF-1): los ficheros de las bocinas de Ejemplo14 se leen y cumplen sus invariantes.</summary>
        static void TestJunctionReference()
        {
            string dir = Ejemplo14Resultado();
            if (dir == null) return;
            foreach (var c in new[] { new { Name = "Eje1-Eje2-Final-Izquierda", End = 26.4702, Kv = 49.205, Per = 25, Arc = 14.686, Sign = -1 }, new { Name = "Eje1-Eje2-Final-Derecha", End = 23.9996, Kv = 32.409, Per = 25, Arc = 16.730, Sign = 1 } })
            {
                string f = Path.Combine(dir, c.Name, c.Name);
                var axis = AxisEje.Read(f + ".EJE");
                Check(axis.Elements.Count == 3 && axis.Elements[0].Kind == AxisKind.Line && axis.Elements[1].Kind == AxisKind.Arc && axis.Elements[2].Kind == AxisKind.Line, c.Name + ": la bocina de el programa de referencia es recta – curva – recta");
                Check(Math.Abs(axis.Elements[1].Radius - c.Sign * 10) < 1e-6 && Math.Abs(axis.Elements[1].Length - c.Arc) < 2e-3, c.Name + ": circular de radio 10 (" + (c.Sign < 0 ? "a izquierdas" : "a derechas") + ") y " + c.Arc + " m de arco: " + axis.Elements[1].Radius + " / " + axis.Elements[1].Length);
                // Observado: en la bocina izquierda la recta final va en sentido contrario a la tangente del arco (cambio de 200 gon en el azimut); solo se exige continuidad hasta el arco
                for (int i = 0; i + 1 < axis.Elements.Count; i++)
                {
                    if (c.Sign < 0 && i == 1) continue;
                    double px, py; axis.Elements[i].EndPoint(out px, out py);
                    Check(Math.Abs(px - axis.Elements[i + 1].X) < 2e-3 && Math.Abs(py - axis.Elements[i + 1].Y) < 2e-3, c.Name + ": continuidad del eje en el elemento " + i + ": dx " + (px - axis.Elements[i + 1].X).ToString("0.#####", CultureInfo.InvariantCulture) + " dy " + (py - axis.Elements[i + 1].Y).ToString("0.#####", CultureInfo.InvariantCulture) + " az " + axis.Elements[i].EndAzimuth.ToString("0.#####", CultureInfo.InvariantCulture) + " frente a " + axis.Elements[i + 1].Azimuth.ToString("0.#####", CultureInfo.InvariantCulture));
                }
                var ras = GradeRas.FromDocument(RasFile.Read(f + ".RAS"));
                Check(ras.Vertices.Count == 5 && Math.Abs(ras.EndPk - c.End) < 1e-3 && ras.Vertices.Any(v => v.Curve != GradeCurve.None && Math.Abs(v.Parameter - c.Kv) < 1e-3), c.Name + ": rasante de cinco vértices con un acuerdo de Kv " + c.Kv);
                Check(Math.Abs(ras.Vertices[1].Elevation - 487.41) < 1e-6, c.Name + ": el vértice insertado tiene la cota 487,41 de los viales");
                var per = PerFile.Read(f + ".PER");
                Check(per.Rows.Count == c.Per && per.Rows.All(r => Math.Abs(r.Left + r.Right) < 1e-9), c.Name + ": una fila de peralte por metro, con valores simétricos: " + per.Rows.Count);
            }
        }

        /// <summary>T1.1 (RF-1, RF-2): bocina recta–curva–recta en un cruce a 90°.</summary>
        static void TestJunctionAxisRcr()
        {
            var main = StraightRoad("Eje1", 0, 0, 0, 1000);
            var sec = StraightRoad("Eje2", 400, 300, 0, 300); // hacia el oeste hasta cortar al principal
            var hm = new JunctionHook(250, 5); var hs = new JunctionHook(100, 5); // el desplazamiento a la derecha del principal es +x; el del secundario (rumbo oeste) es +y
            var o = new JunctionOptions { Type = JunctionType.LineCurveLine, Radius = 20 };
            var j = JunctionAxis.Build(main, hm, sec, hs, o);
            CheckJunctionEnds(j, main, hm, sec, hs, "90°");
            Check(Math.Abs(j.X0 - 5) < 1e-9 && Math.Abs(j.Y0 - 250) < 1e-9 && Math.Abs(j.X1 - 300) < 1e-9 && Math.Abs(j.Y1 - 305) < 1e-9, "enganches P0 (5; 250) y P1 (300; 305)");
            Check(Math.Abs(j.Xi - 5) < 1e-9 && Math.Abs(j.Yi - 305) < 1e-9 && Math.Abs(j.T1 - 55) < 1e-9 && Math.Abs(j.T2 - 295) < 1e-9, "PI (5; 305), tangentes de 55 y 295 m");
            Check(Math.Abs(j.DeltaGon - 100) < 1e-9 && Math.Abs(j.Tangent - 20) < 1e-9, "giro de 100 gon a derechas y tangente del arco R·tan(Δ/2) = 20");
            double expected = j.T1 + j.T2 - 2 * j.Tangent + 20 * Math.PI / 2;
            Check(Math.Abs(j.Axis.Length - expected) < 1e-6 && Math.Abs(expected - 341.4159265) < 1e-6, "longitud analítica 341,416: " + j.Axis.Length);
            var arc = j.Axis.Elements.Single(e => e.Kind == AxisKind.Arc);
            Check(Math.Abs(arc.Radius - 20) < 1e-9 && Math.Abs(arc.Length - 20 * Math.PI / 2) < 1e-9, "una circular de radio 20 (a derechas)");
            Check(j.Axis.Elements.Count == 3 && j.Axis.Elements[0].Kind == AxisKind.Line && j.Axis.Elements[2].Kind == AxisKind.Line, "recta – curva – recta");
            // enganche a la izquierda del principal: el giro sale al otro lado
            var hl = new JunctionHook(250, -5);
            var jl = JunctionAxis.Build(main, hl, sec, new JunctionHook(100, -5), o);
            CheckJunctionEnds(jl, main, hl, sec, new JunctionHook(100, -5), "izquierda");
            Check(jl.Axis.Elements.Any(e => e.Kind == AxisKind.Arc), "enganches a la izquierda también dan una bocina");
            // cruce agudo: el secundario llega con 60 gon respecto del principal
            var sec2 = StraightRoad("Eje2", 300, 600, 0, 140); // dirección sur-oeste
            var hs2 = new JunctionHook(50, 3);
            var j2 = JunctionAxis.Build(main, new JunctionHook(300, 4), sec2, hs2, new JunctionOptions { Radius = 15 });
            CheckJunctionEnds(j2, main, new JunctionHook(300, 4), sec2, hs2, "agudo");
            double lenA = j2.T1 + j2.T2 - 2 * j2.Tangent + 15 * Math.Abs(AxisMath.GonToRad(j2.DeltaGon));
            Check(Math.Abs(j2.Axis.Length - lenA) < 1e-6 && Math.Abs(j2.Tangent - 15 * Math.Tan(Math.Abs(AxisMath.GonToRad(j2.DeltaGon)) / 2)) < 1e-9, "longitud analítica con el ángulo de giro: " + j2.Axis.Length + " frente a " + lenA);
            // nombre y errores
            var jn = JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Radius = 20, Name = "Eje1-Eje2-Final-Derecha" });
            Check(jn.Axis.Name == "Eje1-Eje2-Final-Derecha", "nombre del eje");
            var par = StraightRoad("Eje3", 50, 0, 50, 1000);
            Check(ThrowsArg(() => JunctionAxis.Build(main, hm, par, new JunctionHook(100, 0), o)), "viales paralelos: no existe intersección");
            Check(ThrowsArg(() => JunctionAxis.Build(main, new JunctionHook(5000, 5), sec, hs, o)) && ThrowsArg(() => JunctionAxis.Build(main, hm, sec, new JunctionHook(-5, 5), o)), "tangencia fuera del eje");
            try { JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Radius = 60 }); Check(false, "debía fallar"); }
            catch (ArgumentException ex) { Check(ex.Message.Contains("no cabe") && ex.Message.Contains("60"), "radio que no cabe: " + ex.Message); }
            Check(ThrowsArg(() => JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Radius = 0 })) && ThrowsArg(() => JunctionAxis.Build(null, hm, sec, hs, o)) && ThrowsArg(() => JunctionAxis.Build(main, null, sec, hs, o)), "radio nulo y argumentos nulos");
            // radio justo (la tangente iguala el tramo corto): sin vértice de la recta inicial
            var jt = JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Radius = 55 });
            Check(jt.Axis.Elements[0].Kind == AxisKind.Arc && Math.Abs(jt.Tangent - 55) < 1e-9, "radio igual al tramo: la curva empieza en el enganche");
        }

        /// <summary>T2.1 (RF-1, RF-2, RNF-2): clotoide–curva–clotoide y «Designar».</summary>
        static void TestJunctionAxisClothoid()
        {
            var main = StraightRoad("Eje1", 0, 0, 0, 1000);
            var sec = StraightRoad("Eje2", 400, 300, 0, 300);
            var hm = new JunctionHook(250, 5); var hs = new JunctionHook(100, 5);
            var o = new JunctionOptions { Type = JunctionType.ClothoidCurveClothoid, Radius = 20, A1 = 10, A2 = 10 };
            var j = JunctionAxis.Build(main, hm, sec, hs, o);
            CheckJunctionEnds(j, main, hm, sec, hs, "clotoide");
            var cl = j.Axis.Elements.Where(e => e.Kind == AxisKind.Clothoid).ToList();
            Check(cl.Count == 2 && cl.All(e => Math.Abs(e.ClothoidA - 10) < 1e-9) && cl[0].Entering && !cl[1].Entering, "dos clotoides de parámetro 10 (entrada y salida)");
            Check(j.Axis.Elements.Any(e => e.Kind == AxisKind.Arc && Math.Abs(Math.Abs(e.Radius) - 20) < 1e-9), "circular de radio 20");
            // sumas de ángulo: Δ = τ1 + τ2 + arco
            double L1 = 10 * 10 / 20.0, tau = L1 / (2 * 20.0);
            var arc = j.Axis.Elements.Single(e => e.Kind == AxisKind.Arc);
            Check(Math.Abs(arc.Length / 20 + 2 * tau - Math.PI / 2) < 1e-9, "ángulo del arco = Δ − τ1 − τ2");
            var o2 = new JunctionOptions { Type = JunctionType.ClothoidCurveClothoid, Radius = 20, A1 = 12, A2 = 8 };
            var j2 = JunctionAxis.Build(main, hm, sec, hs, o2);
            Check(j2.Axis.Elements.Where(e => e.Kind == AxisKind.Clothoid).Select(e => Math.Round(e.ClothoidA, 6)).SequenceEqual(new[] { 12.0, 8.0 }), "parámetros de entrada y salida distintos");
            CheckJunctionEnds(j2, main, hm, sec, hs, "clotoide asimétrica");
            Check(ThrowsArg(() => JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Type = JunctionType.ClothoidCurveClothoid, Radius = 20, A1 = 80, A2 = 80 })), "parámetros que no caben dan el error");
            Check(ThrowsArg(() => JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Type = JunctionType.ClothoidCurveClothoid, Radius = 20, A1 = 0, A2 = 10 })), "parámetro nulo");
            // Designar: el propio eje calculado es tangente; uno desplazado no
            var des = JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Type = JunctionType.Designated, Designated = j.Axis });
            Check(des.Axis != j.Axis && Math.Abs(des.Axis.Length - j.Axis.Length) < 1e-9, "«Designar» acepta un eje tangente (copia)");
            var shifted = AxisBuilder.FromVertices(new[] { 5.0, 5, 300 }, new[] { 251.0, 305, 305 }, null, 0, false);
            Check(ThrowsArg(() => JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Type = JunctionType.Designated, Designated = shifted })), "un eje que no empieza en el enganche se rechaza");
            var wrongDir = AxisBuilder.FromVertices(new[] { 5.0, 300 }, new[] { 250.0, 305 }, null, 0, false);
            Check(ThrowsArg(() => JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Type = JunctionType.Designated, Designated = wrongDir })) && ThrowsArg(() => JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Type = JunctionType.Designated })), "dirección no tangente y sin eje designado");
            // rendimiento (RNF-2): 1 000 ejes en menos de 50 ms cada uno
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) JunctionAxis.Build(main, hm, sec, hs, o);
            Check(sw.Elapsed.TotalMilliseconds / 1000 < 50, "cada eje en " + (sw.Elapsed.TotalMilliseconds / 1000).ToString("0.000") + " ms");
        }
    }
}
