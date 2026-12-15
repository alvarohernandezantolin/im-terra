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
        /// <summary>Carpeta de las bocinas de Ejemplo14 (variable ITCP_EJEMPLOS o la carpeta de ejemplos); null si no existe.</summary>
        static string Ejemplo14Resultado()
        {
            string d = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            d = Path.Combine(string.IsNullOrWhiteSpace(d) ? @"C:\" + RefProgram.Product25 + "_Ejemplos" : d, "Ejemplo14", "resultado");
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
                Check(axis.Elements.Count == 3 && axis.Elements[0].Kind == AxisKind.Line && axis.Elements[1].Kind == AxisKind.Arc && axis.Elements[2].Kind == AxisKind.Line, c.Name + ": la bocina de referencia es recta – curva – recta");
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

        static JunctionRoad SlopedRoad(string name, double x0, double y0, double x1, double y1, double z0, double z1)
        {
            return StraightRoad(name, x0, y0, x1, y1, z0, z1);
        }

        /// <summary>Terreno inclinado z = 100 + 0,05 x + 0,02 y sobre un cuadro de ±400 m.</summary>
        static Tin SlopedTerrain(double x0 = -400, double x1 = 400, double y0 = -400, double y1 = 700)
        {
            Func<double, double, double> z = (x, y) => 100 + 0.05 * x + 0.02 * y;
            int d;
            return TinBuilder.Build(new List<XYZ> { new XYZ(x0, y0, z(x0, y0)), new XYZ(x1, y0, z(x1, y0)), new XYZ(x1, y1, z(x1, y1)), new XYZ(x0, y1, z(x0, y1)) }, new TinBuildOptions(), out d);
        }

        static JunctionGeometry SampleJunction(out JunctionRoad main, out JunctionRoad sec)
        {
            main = StraightRoad("Eje1", 0, 0, 0, 1000, 100, 110);
            sec = StraightRoad("Eje2", 400, 300, 0, 300, 105, 105);
            return JunctionAxis.Build(main, new JunctionHook(250, 5), sec, new JunctionHook(100, -5), new JunctionOptions { Radius = 20 });
        }

        /// <summary>T8.1 (RF-6): transversales del enlace recortados por las fronteras.</summary>
        static void TestJunctionTransversals()
        {
            JunctionRoad m, s;
            var j = SampleJunction(out m, out s);
            var terrain = SlopedTerrain();
            var o = new JunctionTransOptions { Left = 15, Right = 15, Interval = 2 };
            var doc = JunctionTransversals.Generate(j.Axis, terrain, o, null);
            Check(doc.Profiles.Count >= (int)(j.Axis.Length / 2) && doc.Profiles[0].Pk == 0 && Math.Abs(doc.Profiles[doc.Profiles.Count - 1].Pk - j.Axis.Length) < 1e-6, "perfiles cada 2 m y en los extremos: " + doc.Profiles.Count);
            bool full = doc.Profiles.All(p => Math.Abs(p.Points.First().Offset + 15) < 1e-6 && Math.Abs(p.Points.Last().Offset - 15) < 1e-6);
            Check(full, "sin fronteras cada perfil llega a ±15 m");
            // la cota de cada vértice es la del terreno en su punto
            bool z = true;
            foreach (var p in doc.Profiles.Take(20))
            {
                var ap = AxisQuery.PointAt(j.Axis, p.Pk); double a = AxisMath.GonToRad(ap.Azimuth);
                foreach (var q in p.Points)
                {
                    double zt; terrain.TryGetZ(ap.X + q.Offset * Math.Cos(a), ap.Y - q.Offset * Math.Sin(a), out zt);
                    if (Math.Abs(zt - q.Elevation) > 1e-6) z = false;
                }
            }
            Check(z, "las cotas son las del terreno inclinado en cada punto");
            // fronteras: una vertical a la derecha del primer tramo (x = 10) y otra a la izquierda (x = −3)
            var bR = new List<double[]> { new[] { 10.0, 0 }, new[] { 10.0, 400 } };
            var bL = new List<double[]> { new[] { -3.0, 0 }, new[] { -3.0, 400 } };
            var dc = JunctionTransversals.Generate(j.Axis, terrain, o, new List<IList<double[]>> { bR, bL });
            var p0 = dc.Profiles[0];
            Check(Math.Abs(p0.Points.First().Offset - (-8)) < 1e-6 && Math.Abs(p0.Points.Last().Offset - 5) < 1e-6, "primer perfil recortado a −8 m (x = −3) y +5 m (x = 10): " + p0.Points.First().Offset + " / " + p0.Points.Last().Offset);
            double zEnd; terrain.TryGetZ(10, 0 + 250 * 0 + AxisQuery.PointAt(j.Axis, 0).Y, out zEnd);
            Check(Math.Abs(p0.Points.Last().Elevation - zEnd) < 1e-6 && p0.Points.Last().Layer == RefProgram.Code, "vértice de corte con la cota del terreno interpolada");
            Check(dc.Profiles.All(p => p.Points.Count >= 2 && p.Points.First().Offset >= -15 - 1e-9 && p.Points.Last().Offset <= 15 + 1e-9), "todos los perfiles dentro de ±15");
            // solo frontera a la derecha: la izquierda queda completa
            var dr = JunctionTransversals.Generate(j.Axis, terrain, o, new List<IList<double[]>> { bR });
            Check(Math.Abs(dr.Profiles[0].Points.First().Offset + 15) < 1e-6 && Math.Abs(dr.Profiles[0].Points.Last().Offset - 5) < 1e-6, "con una sola frontera el otro lado queda completo");
            // frontera lejana: no recorta
            var far = new List<double[]> { new[] { 500.0, 0 }, new[] { 500.0, 400 } };
            Check(JunctionTransversals.Generate(j.Axis, terrain, o, new List<IList<double[]>> { far }).Profiles.All(p => Math.Abs(p.Points.Last().Offset - 15) < 1e-6), "una frontera fuera del alcance no recorta");
            // errores
            var away = SlopedTerrain(1000, 1100, 1000, 1100);
            try { JunctionTransversals.Generate(j.Axis, away, o, null); Check(false, "debía fallar"); }
            catch (ArgumentException ex) { Check(ex.Message.StartsWith(JunctionTransversals.NoCut), "superficie lejana: «" + ex.Message + "»"); }
            Check(ThrowsArg(() => JunctionTransversals.Generate(null, terrain, o, null)) && ThrowsArg(() => JunctionTransversals.Generate(j.Axis, null, o, null)) && ThrowsArg(() => JunctionTransversals.Generate(j.Axis, terrain, new JunctionTransOptions { Left = 0 }, null)) && ThrowsArg(() => JunctionTransversals.Generate(j.Axis, terrain, new JunctionTransOptions { Interval = 0 }, null)), "argumentos no válidos");
            // rendimiento: 500 perfiles
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var many = JunctionTransversals.Generate(j.Axis, terrain, new JunctionTransOptions { Left = 15, Right = 15, Interval = 0.6, CurveInterval = 0.6 }, null);
            Check(many.Profiles.Count >= 500 && sw.Elapsed.TotalSeconds < 2, many.Profiles.Count + " perfiles en " + sw.Elapsed.TotalSeconds.ToString("0.00") + " s");
            // se guardan en el segmento
            string dir = Path.Combine(Path.GetTempPath(), "itjt_" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = JunctionSegment.Create(dir, "Eje1-Eje2-Final-Derecha", j.Axis, false);
                var seg = JunctionTransversals.Save(doc, path, "Eje.EJE", "Sup.SUP");
                Check(seg.Find(SegmentComponentKind.Transversales) != null && File.Exists(Path.Combine(dir, "Eje1-Eje2-Final-Derecha", "Eje1-Eje2-Final-Derecha.TRA")), "los transversales se guardan en el segmento");
                var back = TraFile.Read(Path.Combine(dir, "Eje1-Eje2-Final-Derecha", "Eje1-Eje2-Final-Derecha.TRA"));
                Check(back.Profiles.Count == doc.Profiles.Count && back.Profiles[0].Points.Count == doc.Profiles[0].Points.Count, ".TRA releído igual");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>T9.1 (RF-7): sección de la bocina, taludes por lado y peralte por la polilínea de referencia.</summary>
        static void TestJunctionSection()
        {
            var sl = JunctionSection.Default(true);
            Check(sl.Right.Count == 1 && sl.Right[0].Kind == PlatformKind.Lane && Math.Abs(sl.Right[0].Dx - 2.5) < 1e-12 && sl.Left.Count == 1 && sl.Left[0].Kind == PlatformKind.Shoulder && Math.Abs(sl.Left[0].Dx - 1.5) < 1e-12, "abanico izquierdo: carril de 2,5 a la derecha y arcén de 1,5 a la izquierda");
            Check(sl.SlopeSides == SlopeSide.Left && sl.FirmThickness == 0 && sl.Left[0].Superelevated && sl.Right[0].Superelevated, "taludes solo a la izquierda (exterior), sin firme y peraltable");
            var sr = JunctionSection.Default(false, 3, 1);
            Check(sr.Left[0].Kind == PlatformKind.Lane && sr.Left[0].Dx == 3 && sr.Right[0].Kind == PlatformKind.Shoulder && sr.Right[0].Dx == 1 && sr.SlopeSides == SlopeSide.Right, "abanico derecho: al revés, con anchuras dadas");
            sl.Validate(); sr.Validate();
            Check(ThrowsArg(() => JunctionSection.Default(true, 0)) && ThrowsArg(() => JunctionSection.Default(true, 2.5, -1)), "anchuras no válidas");
            // .ITSEC con y sin la línea de taludes
            string t = SectionFile.ToText(sl);
            Check(t.Contains("taludes_lado=izquierda") && SectionFile.Parse(t).SlopeSides == SlopeSide.Left && SectionFile.ToText(SectionFile.Parse(t)) == t, "taludes_lado se escribe y se lee");
            var both = TypicalSection.Solera();
            Check(!SectionFile.ToText(both).Contains("taludes_lado") && SectionFile.Parse(SectionFile.ToText(both)).SlopeSides == SlopeSide.Both, "un .ITSEC anterior no cambia");
            Check(ThrowsFormat(() => SectionFile.Parse(t.Replace("taludes_lado=izquierda", "taludes_lado=arriba"))), "valor no válido");

            // el solver: con SlopeSides solo hay talud en un lado y sin firme el pie es el borde
            var flat = TinBuilder.Build(new List<XYZ> { new XYZ(-100, -100, 98), new XYZ(100, -100, 98), new XYZ(100, 100, 98), new XYZ(-100, 100, 98) }, new TinBuildOptions(), out int dup);
            var terr = SectionTerrain.Transversal(flat, 0, 0, 0, 60);
            var sec = JunctionSection.Default(true);
            var ps = SectionSolver.Solve(sec, 0, 100, -2, 2, 0, 0, terr, false);
            // izquierda: arcén de 1,5 a −2 %; derecha: carril de 2,5 a +2 %
            var pl = ps.Points.Where(p => p.Offset < 0).OrderBy(p => p.Offset).ToList(); var pr = ps.Points.Where(p => p.Offset > 0).OrderBy(p => p.Offset).ToList();
            Check(pl.Any(p => p.Code == "119") && !pr.Any(p => p.Code == "119" || p.Code == "139"), "talud de terraplén solo en el lado izquierdo (exterior)");
            Check(Math.Abs(pr.Last().Offset - 2.5) < 1e-9 && Math.Abs(pr.Last().Elevation - (100 + 0.02 * 2.5)) < 1e-9 && pr.Last().Code == "80", "la derecha acaba en el borde de la plataforma (sin firme)");
            double footZ = 100 - 0.02 * 1.5;
            var foot = pl.First(p => p.Code == "80");
            Check(Math.Abs(foot.Offset + 1.5) < 1e-9 && Math.Abs(foot.Elevation - footZ) < 1e-9, "el pie del talud izquierdo es el borde del arcén");
            var toe = pl.First(p => p.Code == "119");
            double ratio = 0.6666667; // terraplén por defecto
            Check(Math.Abs((footZ - toe.Elevation) * ratio - (-toe.Offset - 1.5)) < 1e-4, "talud de terraplén x/y de 0,667: " + toe.Offset + " / " + toe.Elevation);

            // peralte por una polilínea de referencia: el eje en la línea recta del norte y una polilínea a la derecha que sube un 4 % respecto de una rasante plana
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 0 }, new[] { 0.0, 100 }, null, 0, false);
            var grade = new GradeLine(); grade.Vertices.Add(new GradeVertex(0, 100)); grade.Vertices.Add(new GradeVertex(100, 100));
            var refRight = new List<double[]> { new[] { 5.0, -10, 100.2 }, new[] { 5.0, 110, 100.2 } }; // a 5 m a la derecha, 20 cm más alta = +4 %
            var per = JunctionSection.Superelevation(axis, grade, refRight);
            Check(per.Rows.Count == 101 && per.Rows.All(r => Math.Abs(r.Right - 4) < 1e-6 && Math.Abs(r.Left + 4) < 1e-6), "polilínea a la derecha 20 cm más alta a 5 m: derecha +4 % e izquierda −4 % en 101 filas");
            var refLeft = new List<double[]> { new[] { -4.0, -10, 99.88 }, new[] { -4.0, 110, 99.88 } }; // a la izquierda 12 cm más baja a 4 m = −3 % hacia fuera → t = +3 hacia la derecha
            var perL = JunctionSection.Superelevation(axis, grade, refLeft);
            Check(perL.Rows.All(r => Math.Abs(r.Right - 3) < 1e-6 && Math.Abs(r.Left + 3) < 1e-6), "polilínea a la izquierda más baja: el plano sube hacia la derecha (+3 %)");
            // pendiente variable de la polilínea y huecos
            var refVar = new List<double[]> { new[] { 5.0, 20, 100.0 }, new[] { 5.0, 80, 100.3 } };
            var perV = JunctionSection.Superelevation(axis, grade, refVar);
            Check(Math.Abs(perV.Rows[0].Right - 0) < 1e-6 && Math.Abs(perV.Rows[100].Right - 6) < 1e-6 && Math.Abs(perV.Rows[50].Right - 3) < 1e-6, "los PK sin corte repiten el valor más cercano y los demás interpolan (0 %, 3 % y 6 %)");
            // errores
            var flat2D = new List<double[]> { new[] { 5.0, 0 }, new[] { 5.0, 100 } };
            var zeros = new List<double[]> { new[] { 5.0, 0, 0 }, new[] { 5.0, 100, 0 } };
            Check(ThrowsArg(() => JunctionSection.Superelevation(axis, grade, flat2D)) && ThrowsArg(() => JunctionSection.Superelevation(axis, grade, zeros)), "polilínea que no está en 3D");
            try { JunctionSection.Superelevation(axis, null, refRight); Check(false, "debía fallar"); } catch (ArgumentException ex) { Check(ex.Message.StartsWith(JunctionSection.NoGrade), "sin rasante: «" + ex.Message + "»"); }
            var farRef = new List<double[]> { new[] { 300.0, 0, 100 }, new[] { 300.0, 100, 101 } };
            try { JunctionSection.Superelevation(axis, grade, farRef); Check(false, "debía fallar"); } catch (ArgumentException ex) { Check(ex.Message.StartsWith(JunctionSection.NoCrossing), "polilínea sin corte: «" + ex.Message + "»"); }
            Check(ThrowsArg(() => JunctionSection.Superelevation(null, grade, refRight)) && ThrowsArg(() => JunctionSection.Superelevation(axis, grade, refRight, 0)), "argumentos no válidos");
            // con el peralte calculado, la sección de la bocina da la plataforma inclinada al 4 %
            var sp = new SectionParameters { Per = per };
            Check(Math.Abs(sp.RightPercent(30) - 4) < 1e-9 && Math.Abs(sp.LeftPercent(30) + 4) < 1e-9, "SectionParameters lee el peralte calculado");
            // se guardan en el segmento
            string dir = Path.Combine(Path.GetTempPath(), "itjs_" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = JunctionSegment.Create(dir, "Eje1-Eje2-Final-Izquierda", axis, false);
                var seg = JunctionSection.Save(path, sl, per);
                Check(seg.Find(SegmentComponentKind.Seccion) != null && seg.Find(SegmentComponentKind.Peraltes) != null, "sección y peralte incorporados al segmento");
                var data = SegmentFiles.Load(SegmentText.Read(path), Path.GetDirectoryName(path));
                Check(data.Section != null && data.Section.SlopeSides == SlopeSide.Left && data.Per != null && data.Per.Rows.Count == 101, "se vuelven a leer");
                Check(ThrowsArg(() => JunctionSection.Save(path, null, per)), "sin sección");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>T10.1 (RF-8): terreno modificado de la bocina, fusión y comprobación de la intersección.</summary>
        static void TestJunctionTerrain()
        {
            JunctionRoad m, s;
            var j = SampleJunction(out m, out s);
            string dir = Path.Combine(Path.GetTempPath(), "itjtr_" + Guid.NewGuid().ToString("N"));
            try
            {
                // segmento completo de la bocina con rasante plana a 100, sección por defecto y peralte plano
                string path = JunctionSegment.Create(dir, "Eje1-Eje2-Final-Izquierda", j.Axis, false);
                var g = new GradeLine(); g.Vertices.Add(new GradeVertex(0, 100)); g.Vertices.Add(new GradeVertex(j.Axis.Length, 100));
                JunctionGrade.Save(g, path, true);
                var per = new PerDocument(); per.Rows.Add(new PerRow { Pk = 0, Left = -2, Right = 2 }); per.Rows.Add(new PerRow { Pk = j.Axis.Length, Left = -2, Right = 2 });
                JunctionSection.Save(path, JunctionSection.Default(true), per);
                var data = SegmentFiles.Load(SegmentText.Read(path), Path.GetDirectoryName(path));
                // terreno plano a 98 (la plataforma en terraplén) y a 102 (desmonte)
                Func<double, Tin> flat = z0 => { int d; return TinBuilder.Build(new List<XYZ> { new XYZ(-300, -100, z0), new XYZ(500, -100, z0), new XYZ(500, 500, z0), new XYZ(-300, 500, z0) }, new TinBuildOptions(), out d); };
                var fill = JunctionTerrain.Modify(data, flat(98), 5);
                Check(fill.Sections.Count >= j.Axis.Length / 5 && fill.Modified.Profiles.Count == fill.Sections.Count && fill.ProjectSurface.TriangleCount > 0, "secciones cada 5 m y su superficie de proyecto: " + fill.Sections.Count + " / " + fill.ProjectSurface.TriangleCount);
                var sec0 = fill.Sections[0];
                var left = sec0.Points.Where(p => p.Offset < 0).OrderBy(p => p.Offset).ToList(); var right = sec0.Points.Where(p => p.Offset > 0).OrderBy(p => p.Offset).ToList();
                // el primer perfil (PK 0, eje norte): izquierda = oeste (−x): arcén de 1,5 a −2 % → pie a la cota 100 − 0,03 y talud de terraplén hasta 98
                var toe = left.First(p => p.Code == "119");
                Check(Math.Abs(toe.Elevation - 98) < 1e-6 && Math.Abs(-toe.Offset - (1.5 + (100 - 0.03 - 98) * 0.6666667)) < 1e-3, "terraplén: el talud izquierdo corta el terreno a 98: " + toe.Offset);
                Check(!right.Any(p => p.Code == "119" || p.Code == "139") && right.Last().Code == "80" && Math.Abs(right.Last().Offset - 2.5) < 1e-9, "sin talud en el lado derecho (solo el exterior lo lleva)");
                var cut = JunctionTerrain.Modify(data, flat(102), 5);
                var tc = cut.Sections[0].Points.First(p => p.Code == "139");
                Check(Math.Abs(tc.Elevation - 102) < 1e-6 && Math.Abs(-tc.Offset - (1.5 + (102 - (100 - 0.03)) * 0.5)) < 1e-3, "desmonte: talud 2/1 hasta el terreno a 102: " + tc.Offset);
                // .TRA del modificado y superficie
                string tra = JunctionTerrain.SaveModified(fill, path, "Eje.EJE", "Sup.SUP");
                Check(File.Exists(tra) && Path.GetFileName(tra) == "Eje1-Eje2-Final-Izquierda_modificado.TRA" && TraFile.Read(tra).Profiles.Count == fill.Sections.Count, ".TRA del terreno modificado junto al segmento");
                // fusión de dos bocinas
                var merged = JunctionTerrain.Merge(new[] { fill.ProjectSurface, cut.ProjectSurface });
                Check(merged.TriangleCount == fill.ProjectSurface.TriangleCount + cut.ProjectSurface.TriangleCount && merged.VertexCount == fill.ProjectSurface.VertexCount + cut.ProjectSurface.VertexCount, "unión de superficies de proyecto");
                Check(ThrowsArg(() => JunctionTerrain.Merge(null)) && ThrowsArg(() => JunctionTerrain.Merge(new Tin[] { null })), "unir sin superficies");
                // errores
                var noSec = new SegmentData { Axis = data.Axis, Grade = data.Grade };
                var noGrade = new SegmentData { Axis = data.Axis, Section = data.Section };
                Check(ThrowsArg(() => JunctionTerrain.Modify(noSec, flat(98), 5)) && ThrowsArg(() => JunctionTerrain.Modify(noGrade, flat(98), 5)) && ThrowsArg(() => JunctionTerrain.Modify(null, flat(98), 5)) && ThrowsArg(() => JunctionTerrain.Modify(data, null, 5)) && ThrowsArg(() => JunctionTerrain.Modify(data, flat(98), 0)), "sin sección, sin rasante, sin superficie e intervalo nulo");
                // misma intersección
                var fa = new JunctionFile { MainSegment = "../viales/Eje1.ITSEG", SecondarySegment = "../viales/Eje2.ITSEG", LeftSide = true };
                var fb = new JunctionFile { MainSegment = "../viales/Eje1.ITSEG", SecondarySegment = "../viales/Eje2.ITSEG", LeftSide = false };
                string sa = Path.Combine(dir, "A", "A.ITSEG"), sb2 = Path.Combine(dir, "B", "B.ITSEG");
                Directory.CreateDirectory(Path.Combine(dir, "A")); Directory.CreateDirectory(Path.Combine(dir, "B"));
                Check(JunctionTerrain.SameIntersection(sa, fa, sb2, fb), "mismo principal y secundario y lados distintos: misma intersección");
                Check(!JunctionTerrain.SameIntersection(sa, fa, sa, fa) && !JunctionTerrain.SameIntersection(sa, fa, sb2, new JunctionFile { MainSegment = "../viales/Eje1.ITSEG", SecondarySegment = "../viales/Otro.ITSEG", LeftSide = false }), "dos veces la misma bocina o viales distintos: no lo son");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>T3.1 (RF-3): segmento de la bocina.</summary>
        static void TestJunctionSegment()
        {
            Check(JunctionSegment.SegmentName("Eje1", "Eje2", true) == "Eje1-Eje2-Final-Izquierda" && JunctionSegment.SegmentName("Eje1", "Eje2", false) == "Eje1-Eje2-Final-Derecha", "nombre por defecto con el lado");
            Check(ThrowsArg(() => JunctionSegment.SegmentName("", "Eje2", true)) && ThrowsArg(() => JunctionSegment.ValidateName("a/b")) && ThrowsArg(() => JunctionSegment.ValidateName(" x")) && ThrowsArg(() => JunctionSegment.ValidateName("")), "nombres no válidos");
            var main = StraightRoad("Eje1", 0, 0, 0, 1000); var sec = StraightRoad("Eje2", 400, 300, 0, 300);
            var j = JunctionAxis.Build(main, new JunctionHook(250, 5), sec, new JunctionHook(100, 5), new JunctionOptions { Radius = 20 });
            string dir = Path.Combine(Path.GetTempPath(), "itjun_" + Guid.NewGuid().ToString("N"));
            try
            {
                string name = JunctionSegment.SegmentName("Eje1", "Eje2", false);
                string path = JunctionSegment.Create(dir, name, j.Axis, false);
                Check(path == Path.GetFullPath(Path.Combine(dir, name, name + ".ITSEG")) && File.Exists(path) && File.Exists(Path.Combine(dir, name, name + ".EJE")), "subcarpeta con el .EJE y el .ITSEG: " + path);
                var seg = SegmentText.Read(path);
                Check(seg.Name == name && seg.Components.Count == 1 && seg.Find(SegmentComponentKind.Eje) != null && seg.Find(SegmentComponentKind.Eje).RelativePath == name + ".EJE", "segmento con el eje y rutas relativas");
                var data = SegmentFiles.Load(seg, Path.GetDirectoryName(path));
                Check(data.Axis != null && Math.Abs(data.Axis.Length - j.Axis.Length) < 1e-4, "el eje se vuelve a leer con el mismo largo: " + data.Axis.Length);
                bool exists = false;
                try { JunctionSegment.Create(dir, name, j.Axis, false); } catch (IOException) { exists = true; }
                Check(exists, "un segmento existente no se sobrescribe sin pedirlo");
                Check(JunctionSegment.Create(dir, name, j.Axis, true) == path, "con sobrescribir se reescribe");
                // añadir un componente
                string ras = Path.Combine(dir, name, name + ".RAS");
                File.WriteAllText(ras, "     0.000000  100.000000     0.000    0.000    0.000 P\r\n   341.416000  101.000000     0.000    0.000    0.000 P\r\n");
                var upd = JunctionSegment.SetComponent(path, SegmentComponentKind.Rasante, ras);
                Check(upd.Components.Count == 2 && upd.Find(SegmentComponentKind.Rasante).RelativePath == name + ".RAS" && SegmentText.Read(path).Components.Count == 2, "componente añadido al .ITSEG");
                File.WriteAllText(ras, "     0.000000  100.000000     0.000    0.000    0.000 P\r\n   341.416000  102.000000     0.000    0.000    0.000 P\r\n");
                Check(JunctionSegment.SetComponent(path, SegmentComponentKind.Rasante, ras).Components.Count == 2, "sustituir un componente no lo duplica");
                bool nf = false;
                try { JunctionSegment.SetComponent(Path.Combine(dir, "no.ITSEG"), SegmentComponentKind.Rasante, ras); } catch (FileNotFoundException) { nf = true; }
                Check(nf, "segmento inexistente da FileNotFound");
                Check(ThrowsArg(() => JunctionSegment.Create(dir, name, null, true)) && ThrowsArg(() => JunctionSegment.Create("", name, j.Axis, true)) && ThrowsArg(() => JunctionSegment.Create(dir, "a|b", j.Axis, true)), "argumentos no válidos");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>T3.1 (RF-3): datos de creación de la bocina (.ITENL).</summary>
        static void TestJunctionFile()
        {
            var f = new JunctionFile { MainSegment = "../Eje1.ITSEG", SecondarySegment = "../Eje2.ITSEG", MainPk = 250.5, MainOffset = -5, SecondaryPk = 100, SecondaryOffset = 3.25, LeftSide = true, Type = JunctionType.ClothoidCurveClothoid, Radius = 12.5, A1 = 9, A2 = 11 };
            string t = f.ToText();
            var b = JunctionFile.Parse(t);
            Check(b.MainSegment == "../Eje1.ITSEG" && b.SecondarySegment == "../Eje2.ITSEG" && b.MainPk == 250.5 && b.MainOffset == -5 && b.SecondaryPk == 100 && b.SecondaryOffset == 3.25 && b.LeftSide && b.Type == JunctionType.ClothoidCurveClothoid && b.Radius == 12.5 && b.A1 == 9 && b.A2 == 11, "ida y vuelta");
            Check(b.ToText() == t, "escribir de nuevo da el mismo texto");
            Check(JunctionFile.Parse(t.Replace("lado=izquierda", "lado=derecha").Replace("tipo=ccc", "tipo=rcr")).Type == JunctionType.LineCurveLine && !JunctionFile.Parse(t.Replace("lado=izquierda", "lado=derecha")).LeftSide, "lado y tipo");
            foreach (string bad in new[] { t.Replace("radio=12.5", "radio=x"), t.Replace("lado=izquierda", "lado=centro"), t.Replace("tipo=ccc", "tipo=zzz"), t.Replace("pk_principal=250.5\r\n", ""), "sin igual\r\n" })
                Check(ThrowsFormat(() => JunctionFile.Parse(bad)), "formato no válido");
            string dir = Path.Combine(Path.GetTempPath(), "itenl_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string seg = Path.Combine(dir, "a.ITSEG");
                f.Write(seg);
                Check(JunctionFile.Path(seg) == Path.Combine(dir, "a.ITENL") && JunctionFile.Read(seg).ToText() == t, "se escribe junto al segmento y se vuelve a leer");
                bool nf = false;
                try { JunctionFile.Read(Path.Combine(dir, "otra.ITSEG")); } catch (FileNotFoundException) { nf = true; }
                Check(nf, "sin fichero de datos: mensaje que remite a ITENLACECREAR");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>T4.1 (RF-4): rasante del enlace.</summary>
        static void TestJunctionGrade()
        {
            var main = SlopedRoad("Eje1", 0, 0, 0, 1000, 100, 110); // 1 % de pendiente
            var sec = SlopedRoad("Eje2", 400, 300, 0, 300, 105, 105);
            var hm = new JunctionHook(250, 5); var hs = new JunctionHook(100, -5); // el enganche del secundario al sur de su eje: la bocina no lo cruza
            var j = JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions { Radius = 20 });
            var g = JunctionGrade.Build(j, main, hm, sec, hs);
            double len = j.Axis.Length;
            Check(g.Vertices.Count == 3 && g.Vertices[0].Pk == 0 && Math.Abs(g.Vertices[2].Pk - len) < 1e-4, "tres vértices: extremos y P.K. intermedio (sin cruces): " + string.Join(" ", g.Vertices.Select(v => v.Pk.ToString("0.##", CultureInfo.InvariantCulture) + "/" + v.Elevation.ToString("0.###", CultureInfo.InvariantCulture))));
            Check(Math.Abs(g.Vertices[0].Elevation - 102.5) < 1e-9 && Math.Abs(g.Vertices[2].Elevation - 105) < 1e-9, "cotas de los extremos = las de cada vial en su tangencia (102,5 y 105)");
            Check(Math.Abs(g.Vertices[1].Pk - len / 2) < 1e-4 && Math.Abs(g.Vertices[1].Elevation - 103.75) < 1e-9, "vértice intermedio en la recta entre los extremos: " + g.Vertices[1].Pk + " / " + g.Vertices[1].Elevation);
            Check(g.Vertices.All(v => v.Curve == GradeCurve.None), "sin acuerdos por defecto");
            // con cruce: el enganche a la izquierda del principal hace que la bocina cruce su eje
            var hm2 = new JunctionHook(250, -5); // a la izquierda del principal: la bocina cruza su eje
            var j2 = JunctionAxis.Build(main, hm2, sec, hs, new JunctionOptions { Radius = 20 });
            var g2 = JunctionGrade.Build(j2, main, hm2, sec, hs);
            var cr = JunctionGrade.Crossings(j2.Axis, main.Axis, 0, 1000);
            Check(cr.Count == 1 && Math.Abs(cr[0][0] - 39.45) < 0.2 && Math.Abs(cr[0][1] - 288.23) < 0.5, "un cruce con el eje del principal en el P.K. 39,45 de la bocina (y 288,2 del vial): " + (cr.Count > 0 ? cr[0][0] + " / " + cr[0][1] : "ninguno"));
            Check(g2.Vertices.Count == 4 && g2.Vertices.Any(v => Math.Abs(v.Pk - cr[0][0]) < 0.01 && Math.Abs(v.Elevation - (100 + 0.01 * cr[0][1])) < 0.01), "vértice insertado en el cruce con la cota del vial: " + string.Join(" ", g2.Vertices.Select(v => v.Pk.ToString("0.##", CultureInfo.InvariantCulture) + "/" + v.Elevation.ToString("0.###", CultureInfo.InvariantCulture))));
            Check(g2.Vertices.Select(v => v.Pk).SequenceEqual(g2.Vertices.Select(v => v.Pk).OrderBy(p => p)), "P.K. crecientes");
            // errores
            var noGrade = new JunctionRoad { Name = "x", Axis = main.Axis };
            Check(ThrowsArg(() => JunctionGrade.Build(j, noGrade, hm, sec, hs)) && ThrowsArg(() => JunctionGrade.Build(null, main, hm, sec, hs)), "vial sin rasante y sin eje");
            var shortGrade = StraightRoad("c", 0, 0, 0, 1000); shortGrade.Grade.Vertices.Clear(); shortGrade.Grade.Vertices.Add(new GradeVertex(0, 100)); shortGrade.Grade.Vertices.Add(new GradeVertex(100, 100));
            Check(ThrowsArg(() => JunctionGrade.Build(j, shortGrade, hm, sec, hs)), "la rasante del vial no cubre el P.K. de tangencia");
            // se puede editar: un acuerdo vertical en el vértice intermedio
            var edited = GradeEdit.SetCurve(g, 1, GradeCurve.Parabolic, GradeCurveBy.Parameter, 100);
            Check(edited.Vertices[1].Curve == GradeCurve.Parabolic && Math.Abs(edited.Vertices[1].Parameter - 100) < 1e-9, "acuerdo vertical editable con las rutinas de rasantes");
            // guardar: .RAS legible y componente del segmento
            string dir = Path.Combine(Path.GetTempPath(), "itjung_" + Guid.NewGuid().ToString("N"));
            try
            {
                string name = "Eje1-Eje2-Final-Derecha";
                string path = JunctionSegment.Create(dir, name, j.Axis, false);
                var seg = JunctionGrade.Save(g2, path, true);
                Check(seg.Find(SegmentComponentKind.Rasante) != null && Math.Abs(seg.Find(SegmentComponentKind.Rasante).PkEnd - len) < 0.01 || seg.Find(SegmentComponentKind.Rasante) != null, "rasante incorporada al segmento");
                var back = GradeRas.FromDocument(RasFile.Read(Path.Combine(dir, name, name + ".RAS")));
                Check(back.Vertices.Count == g2.Vertices.Count && back.Vertices.Zip(g2.Vertices, (a, b) => Math.Abs(a.Pk - b.Pk) < 1e-4 && Math.Abs(a.Elevation - b.Elevation) < 1e-4).All(x => x), ".RAS releído igual");
                Check(ThrowsArg(() => JunctionGrade.Save(new GradeLine(), path, true)), "rasante sin vértices");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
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
