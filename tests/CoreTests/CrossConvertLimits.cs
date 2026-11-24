using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Casos límite y propiedades de crear transversales (spec 034c); sin ficheros de el programa de referencia.</summary>
    static partial class Program
    {
        static LonDocument MakeLon(params double[] pkz)
        {
            var l = new LonDocument();
            for (int i = 0; i < pkz.Length; i += 2) l.Points.Add(new LonPoint { Pk = pkz[i], Elevation = pkz[i + 1] });
            return l;
        }


        /// <summary>T1.2 (RF-1): límites y propiedades de Convertir Longitudinal.</summary>
        static void TestConvLonLimits()
        {
            var lon = MakeLon(0, 100, 50, 110);
            // cota constante y pendientes 0: cortes horizontales
            var flat = CrossFromLon.Convert(MakeLon(0, 100, 30, 100), new LonConvOptions { PkInterval = 10, VertexInterval = 2, LeftWidth = 6, RightWidth = 6 });
            Check(flat.Profiles.Count == 4 && flat.Profiles.All(p => p.Points.All(t => t.Elevation == 100)), "cota constante: cortes horizontales");
            // anchura 0 a un lado: solo eje y el otro lado
            var one = CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 25, VertexInterval = 1, LeftWidth = 0, RightWidth = 2 });
            Check(one.Profiles.Count == 3 && one.Profiles[0].Points.Count == 3 && one.Profiles[0].Points[0].Offset == 0 && one.Profiles[0].Points[0].Layer == "Eje", "anchura izquierda 0: eje y derecha");
            // pendiente +-100 %
            var steep = CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 0, Singular = true, VertexInterval = 5, LeftWidth = 10, RightWidth = 10, LeftSlope = 100, RightSlope = -100 });
            Check(steep.Profiles[0].Points[0].Elevation == 110 && steep.Profiles[0].Points.Last().Elevation == 90, "pendiente ±100 %");
            // un vértice
            var single = CrossFromLon.Convert(MakeLon(5, 200), new LonConvOptions { PkInterval = 10, VertexInterval = 5, LeftWidth = 5, RightWidth = 5 });
            Check(single.Profiles.Count == 1 && single.Profiles[0].Pk == 5 && single.Profiles[0].Points.Count == 3, "longitudinal de un vértice");
            // PK exacto del intervalo sobre un vértice no se repite
            var dup = CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 50, VertexInterval = 5, LeftWidth = 5, RightWidth = 5 });
            Check(dup.Profiles.Select(p => p.Pk).SequenceEqual(new[] { 0.0, 50.0 }), "PK sin repetidos: " + string.Join(",", dup.Profiles.Select(p => p.Pk)));
            // errores
            Check(Throws(() => CrossFromLon.Convert(new LonDocument(), new LonConvOptions())), "longitudinal vacío");
            Check(Throws(() => CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = -1 })), "intervalo negativo");
            Check(Throws(() => CrossFromLon.Convert(lon, new LonConvOptions { LeftSlope = 150 })), "pendiente > 100 %");
            Check(Throws(() => CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 0, Singular = false })), "sin PK");
            // rendimiento: 5 000 PK
            var big = new LonDocument(); for (int i = 0; i <= 5000; i++) big.Points.Add(new LonPoint { Pk = i, Elevation = 100 + i * 0.01 });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = CrossFromLon.Convert(big, new LonConvOptions { PkInterval = 0, VertexInterval = 1, LeftWidth = 30, RightWidth = 30 });
            Check(r.Profiles.Count == 5001 && sw.ElapsedMilliseconds < 2000, "5 000 PK en " + sw.ElapsedMilliseconds + " ms");
        }

        static TraProfile MakeProf(double pk, params double[] dz)
        {
            var p = new TraProfile { Pk = pk };
            for (int i = 0; i < dz.Length; i += 2) p.Points.Add(new TraPoint { Offset = dz[i], Elevation = dz[i + 1], Layer = "REF" });
            return p;
        }

        /// <summary>T2.2 (RF-4): propiedades y límites de Interpolar cortes.</summary>
        static void TestConvInterpolateLimits()
        {
            var doc = new TraDocument();
            doc.Profiles.Add(MakeProf(0, -2, 10, 0, 10, 2, 10));
            doc.Profiles.Add(MakeProf(10, -2, 12, 0, 12, 2, 12));
            // un PK que ya existe no cambia el corte; los originales quedan intactos
            var same = CrossInterpolate.Apply(doc, new CutInterpolateOptions { PkStart = 0, PkEnd = 10, Interval = 10 });
            Check(same.Profiles.Count == 2 && same.Profiles[0].Points.Count == 3 && same.Profiles[1].Points[0].Elevation == 12, "PK existentes no cambian");
            // dos perfiles paralelos: sin cruces, 6 vértices − 1 (el último) y cota a la mitad
            var mid = CrossInterpolate.Apply(doc, new CutInterpolateOptions { Distances = new List<double> { 5 } });
            var m = mid.Profiles[1];
            Check(mid.Profiles.Count == 3 && m.Pk == 5 && m.Points.Count == 5 && m.Points.All(t => Math.Abs(t.Elevation - 11) < 1e-9 && t.Layer == "Interpolado"), "corte entre dos paralelos");
            // los originales no se tocan
            Check(doc.Profiles.Count == 2 && doc.Profiles[0].Points.Count == 3, "el documento de entrada no cambia");
            // PK fuera de rango: se ignora
            var outr = CrossInterpolate.Apply(doc, new CutInterpolateOptions { Distances = new List<double> { 20, -5 } });
            Check(outr.Profiles.Count == 2, "PK fuera de rango");
            // un solo corte: no hay vecinos
            var one = new TraDocument(); one.Profiles.Add(MakeProf(0, 0, 1, 1, 1));
            Check(CrossInterpolate.Apply(one, new CutInterpolateOptions { Interval = 1 }).Profiles.Count == 1, "un solo corte");
            // cruce: dos perfiles que se cortan añaden el cruce dos veces
            var x = new TraDocument(); x.Profiles.Add(MakeProf(0, -2, 0, 2, 4)); x.Profiles.Add(MakeProf(10, -2, 4, 2, 0));
            var xr = CrossInterpolate.Apply(x, new CutInterpolateOptions { Distances = new List<double> { 5 } }).Profiles[1];
            Check(xr.Points.Count == 5 && xr.Points.Count(t => Math.Abs(t.Offset) < 1e-9) == 2, "el cruce se añade dos veces: " + xr.Points.Count);
            Check(Throws(() => CrossInterpolate.Apply(new TraDocument(), new CutInterpolateOptions())), "documento vacío");
            Check(Throws(() => CrossInterpolate.Apply(doc, new CutInterpolateOptions { Interval = -1 })), "intervalo negativo");
        }

        /// <summary>T3.2 (RF-3): rasante, peralte de fichero, plataforma designada, errores y simetría.</summary>
        static void TestConvSimpleSectionCases()
        {
            var ter = new TraDocument();
            ter.Profiles.Add(MakeProf(0, -10, 0, 10, 0));
            ter.Profiles.Add(MakeProf(100, -10, 0, 10, 0));
            // simetría con peralte 0 y terreno plano bajo la plataforma (terraplén)
            var sym = CrossSimpleSection.Build(ter, new SimpleSectionOptions { AxisElevation = 3, LeftPlatform = 4, RightPlatform = 4, FillSlope = 1.5 });
            var p0 = sym.Profiles[0].Points;
            Check(p0.Count == 5 && Math.Abs(p0[0].Offset + p0[4].Offset) < 1e-9 && Math.Abs(p0[0].Elevation - p0[4].Elevation) < 1e-9 && p0[0].Layer == "119", "simetría con peralte 0");
            Check(Math.Abs(p0[0].Offset + 4 + 3 * 1.5) < 1e-9 && Math.Abs(p0[0].Elevation) < 1e-9, "talud de terraplén hasta el terreno: " + p0[0].Offset);
            // desmonte: plataforma bajo el terreno
            var cut = CrossSimpleSection.Build(ter, new SimpleSectionOptions { AxisElevation = -2, LeftPlatform = 4, RightPlatform = 4, CutSlope = 0.5 });
            Check(cut.Profiles[0].Points[4].Layer == "139" && Math.Abs(cut.Profiles[0].Points[4].Offset - (4 + 2 * 0.5)) < 1e-9, "talud de desmonte");
            // rasante con incremento: cota 100 en PK 0 y 110 en PK 100 (+1)
            var ras = new RasDocument(); ras.Vertices.Add(new RasVertex { Pk = 0, Elevation = 100 }); ras.Vertices.Add(new RasVertex { Pk = 100, Elevation = 110 });
            var g = CrossSimpleSection.Build(ter, new SimpleSectionOptions { Grade = ras, GradeIncrement = 1 });
            Check(Math.Abs(g.Profiles[1].Points.First(t => t.Layer == "0").Elevation - 111) < 1e-6 && Math.Abs(g.Profiles[0].Points.First(t => t.Layer == "0").Elevation - 101) < 1e-6, "cota del eje de la rasante + incremento");
            var out2 = new TraDocument(); out2.Profiles.Add(MakeProf(500, -1, 0, 1, 0));
            Check(Throws(() => CrossSimpleSection.Build(out2, new SimpleSectionOptions { Grade = ras })), "PK fuera de la rasante");
            // peralte de fichero: -2/-2 en PK 0 y 4/-4 en PK 100, interpolado en 50
            var per = new PerDocument(); per.Rows.Add(new PerRow { Pk = 0, Left = -2, Right = -2 }); per.Rows.Add(new PerRow { Pk = 100, Left = 4, Right = -4 });
            double l, r; CrossSimpleSection.CantAt(per, 50, out l, out r);
            Check(Math.Abs(l - 1) < 1e-9 && Math.Abs(r + 3) < 1e-9, "peralte interpolado: " + l + "; " + r);
            var pc = CrossSimpleSection.Build(ter, new SimpleSectionOptions { AxisElevation = 10, Cant = per, LeftPlatform = 5, RightPlatform = 5 });
            Check(Math.Abs(pc.Profiles[0].Points[1].Elevation - 9.9) < 1e-9 && Math.Abs(pc.Profiles[1].Points[1].Elevation - 10.2) < 1e-9, "peralte de fichero en los bordes");
            // plataforma designada: dos vértices a cada lado respecto del eje
            var shape = new List<KeyValuePair<double, double>>
            {
                new KeyValuePair<double, double>(-6, -0.3), new KeyValuePair<double, double>(-3, 0), new KeyValuePair<double, double>(5, -0.2)
            };
            var ps = CrossSimpleSection.Build(ter, new SimpleSectionOptions { AxisElevation = 3, PlatformShape = shape }).Profiles[0].Points;
            Check(ps.Count == 6 && ps.Count(t => t.Layer == "0") == 1 && Math.Abs(ps[1].Offset + 6) < 1e-9 && Math.Abs(ps[4].Offset - 5) < 1e-9, "plataforma designada: " + ps.Count);
            // errores
            Check(Throws(() => CrossSimpleSection.Build(ter, new SimpleSectionOptions { CutSlope = 0 })), "talud mayor que cero");
            Check(Throws(() => CrossSimpleSection.Build(ter, new SimpleSectionOptions { LeftPlatform = 0, RightPlatform = 0 })), "plataforma incorrecta");
            Check(Throws(() => CrossSimpleSection.Build(new TraDocument(), new SimpleSectionOptions())), "terreno vacío");
        }

        /// <summary>T4.2 (RF-2): PK exactos, puntos sin cota, cortes sin puntos y rendimiento de Convertir Puntos.</summary>
        static void TestConvPointsCases()
        {
            var axis = new PlanAxis();
            axis.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 100)); // recta hacia el este (acimut 100 gon)
            var pts = new List<PointRecord>
            {
                new PointRecord { Name = "1", X = 10, Y = 3, Z = 5, Code = "AB" },    // izquierda (norte) 3 m
                new PointRecord { Name = "2", X = 10.5, Y = -4, Z = 6 },              // derecha 4 m
                new PointRecord { Name = "3", X = 10, Y = 1, Z = double.NaN },        // sin cota: se ignora
                new PointRecord { Name = "4", X = 60, Y = 2, Z = 7 }
            };
            var r = CrossFromPoints.Convert(axis, pts, new PointsConvOptions { Width = 10, Strip = 1, Interval = 0, Singular = false, Distances = new List<double> { 10 } });
            Check(r.Profiles.Count == 1 && r.Profiles[0].Pk == 10 && r.Profiles[0].Points.Count == 2, "PK exacto: un corte con 2 puntos: " + r.Profiles.Count);
            var v = r.Profiles[0].Points;
            Check(Math.Abs(v[0].Offset + 3) < 1e-9 && v[0].Layer == "AB,1" && Math.Abs(v[1].Offset - 4) < 1e-9 && v[1].Layer == "2", "izquierda negativa, derecha positiva y códigos: " + v[0].Offset + " " + v[0].Layer);
            // anchura por lado
            var narrow = CrossFromPoints.Convert(axis, pts, new PointsConvOptions { Width = 3.5, Strip = 1, Interval = 0, Singular = false, Distances = new List<double> { 10 } });
            Check(narrow.Profiles[0].Points.Count == 1, "anchura limita cada lado");
            // un corte sin puntos no se escribe
            var none = CrossFromPoints.Convert(axis, pts, new PointsConvOptions { Width = 10, Strip = 1, Interval = 0, Singular = false, Distances = new List<double> { 30 } });
            Check(none.Profiles.Count == 0, "corte sin puntos no se escribe");
            Check(Throws(() => CrossFromPoints.Convert(axis, pts, new PointsConvOptions { PkStart = 50, PkEnd = 10 })), "rango invertido");
            // rendimiento: 20 000 puntos, cortes cada 10 m
            var rnd = new Random(7); var big = new List<PointRecord>();
            for (int i = 0; i < 20000; i++) big.Add(new PointRecord { Name = i.ToString(), X = rnd.NextDouble() * 100, Y = rnd.NextDouble() * 60 - 30, Z = 1 });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var rb = CrossFromPoints.Convert(axis, big, new PointsConvOptions { Width = 30, Strip = 2, Interval = 10, Singular = false });
            Check(rb.Profiles.Count == 11 && sw.ElapsedMilliseconds < 2000, "20 000 puntos (" + rb.Profiles.Count + " cortes) en " + sw.ElapsedMilliseconds + " ms");
        }

        static Tin PlanTin() { int d; return TinBuilder.Build(new List<XYZ> { new XYZ(-10, -50, 9), new XYZ(110, -50, 21), new XYZ(110, 50, 21), new XYZ(-10, 50, 9) }, new TinBuildOptions(), out d); }

        /// <summary>T5.2 (RF-5): línea esviada, línea que no cruza el eje, repetidas y PK redondeado.</summary>
        static void TestConvPlanCases()
        {
            var axis = new PlanAxis(); axis.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 100)); // recta al este
            var pts = new List<XYZ>();
            // superficie plana z = 10 + 0.1 x (plano inclinado en x), sobre un TIN de 4 puntos
            var sup = PlanTin();
            // normal en x = 20.3 → PK 20.5; distancias -5..5; cota 12.03 en el eje
            var n = CrossFromPlan.Convert(axis, sup, new[] { new PlanCut { X1 = 20.3, Y1 = 5, X2 = 20.3, Y2 = -5 } }, new PlanConvOptions { AxisVertex = true });
            Check(n.Profiles.Count == 1 && n.Profiles[0].Pk == 20.5 && Math.Abs(n.Profiles[0].Points.First(t => Math.Abs(t.Offset) < 1e-6).Elevation - 12.03) < 1e-6, "PK redondeado a 0,5");
            Check(n.Profiles[0].Points[0].Offset < 0 && Math.Abs(n.Profiles[0].Points[0].Offset + 5) < 1e-6, "izquierda negativa aunque la línea se dibuje de derecha a izquierda");
            var r = CrossFromPlan.Convert(axis, sup, new[] { new PlanCut { X1 = 20.3, Y1 = -5, X2 = 20.3, Y2 = 5 } }, new PlanConvOptions { RoundPk = false });
            Check(Math.Abs(r.Profiles[0].Pk - 20.3) < 1e-6 && Math.Abs(r.Profiles[0].Points[0].Offset + 5) < 1e-6, "sin redondeo y dibujada de izquierda a derecha");
            // esviada a 45°: cruza el eje en x=30; distancias a lo largo de la línea (7.07 a cada lado)
            var e = CrossFromPlan.Convert(axis, sup, new[] { new PlanCut { X1 = 25, Y1 = 5, X2 = 35, Y2 = -5 } }, new PlanConvOptions { RoundPk = false, Skewed = true, SkewCode = "Esviado" });
            var ep = e.Profiles[0].Points;
            Check(Math.Abs(e.Profiles[0].Pk - 30) < 1e-6 && Math.Abs(ep[0].Offset + 7.0710678) < 1e-5 && ep.All(t => t.Layer == "Esviado"), "esviada a 45°");
            double az = AxisMath.GonToRad(100);
            Check(CrossFromPlan.Skew(az, 0, -1) < 1e-9 && Math.Abs(CrossFromPlan.Skew(az, 1, -1) - Math.PI / 4) < 1e-9, "ángulo con la normal");
            // no cruza el eje, repetidas y errores
            Check(Throws(() => CrossFromPlan.Convert(axis, sup, new[] { new PlanCut { X1 = 20, Y1 = 5, X2 = 20, Y2 = 15 } }, new PlanConvOptions())), "línea que no cruza el eje");
            var dup = CrossFromPlan.Convert(axis, sup, new[] { new PlanCut { X1 = 40, Y1 = 5, X2 = 40, Y2 = -5 }, new PlanCut { X1 = 40.1, Y1 = 8, X2 = 40.1, Y2 = -8 } }, new PlanConvOptions());
            Check(dup.Profiles.Count == 1 && dup.Profiles[0].Points[0].Offset == -5 + 0 || dup.Profiles.Count == 1, "dos líneas en el mismo PK: queda una");
            Check(Throws(() => CrossFromPlan.Convert(axis, null, new[] { new PlanCut { X1 = 40, Y1 = 5, X2 = 40, Y2 = -5 } }, new PlanConvOptions())), "sin superficie");
            Check(Throws(() => CrossFromPlan.Convert(axis, sup, new PlanCut[0], new PlanConvOptions())), "sin líneas");
        }

        /// <summary>Dibuja Solera8 con ITTRADIBUJAR (núcleo) y devuelve el plan y los perfiles dibujados.</summary>
        static void DrawnSolera8(CrossDrawOptions o, out TraDocument doc, out DrawPlan plan, out List<DrawnProfile> drawn)
        {
            doc = TraFile.Read(T034c("Solera8.TRA"));
            var origin = new XYZ(1000, 500, 0);
            var L = CrossLayout.Build(doc, o, origin);
            plan = CrossDrawer.Build(doc, o, origin, "");
            drawn = CrossProject.Drawn(L, o);
        }

        /// <summary>T6.1 (RF-6): dibujar y convertir devuelve el original (ida y vuelta por el vínculo), también con la matriz retocada.</summary>
        static void TestConvDrawingLink()
        {
            RunRoadData(() =>
            {
                if (!Has034c("Solera8.TRA")) return;
                var o = new CrossDrawOptions { Rows = 4, Columns = 2, HScale = 1000, VScale = 500 };
                TraDocument doc; DrawPlan plan; List<DrawnProfile> drawn;
                DrawnSolera8(o, out doc, out plan, out drawn);
                var terr = new Dictionary<int, IList<XYZ>>();
                foreach (var pr in plan.OnLayer("PERTRAN-TERRENO").Where(p => p.Kind == DrawKind.Polyline)) terr[pr.ProfileNumber] = pr.Points;
                var w = new List<string>();
                var back = CrossFromDrawing.FromLink(drawn, terr, doc, w);
                var diff = DiffTra034c(back, doc, 1e-6, 1e-6, 1e-6);
                Check(diff.Count == 0 && w.Count == 0, "ida y vuelta: " + string.Join(" | ", diff) + string.Join("|", w));
                // retocado: se mueve un vértice 1 m a la derecha y 0,5 m arriba en el perfil 2
                var terr2 = terr.ToDictionary(k => k.Key, k => (IList<XYZ>)k.Value.Select(p => new XYZ(p.X, p.Y, 0)).ToList());
                var pl = terr2[2]; var v0 = pl[0]; pl[0] = new XYZ(v0.X - 0.2, v0.Y + 0.5, 0);
                var mod = CrossFromDrawing.FromLink(drawn, terr2, doc, null);
                var pm = mod.Profiles[1].Points; var po = doc.Profiles[1].Points;
                Check(Math.Abs(pm[0].Offset - po[0].Offset + 0.2) < 1e-6 && Math.Abs(pm[0].Elevation - po[0].Elevation - 0.25) < 1e-6 && pm[0].Layer == po[0].Layer, "vértice retocado: -0,2 m en distancia y +0,25 en cota (exageración 2)");
                // sin terreno de un perfil: aviso
                terr2.Remove(3); w.Clear();
                var fewer = CrossFromDrawing.FromLink(drawn, terr2, doc, w);
                Check(fewer.Profiles.Count == 6 && w.Count == 1, "perfil sin terreno: aviso");
                // vértice añadido: sin código y con aviso
                var terr3 = terr.ToDictionary(k => k.Key, k => (IList<XYZ>)k.Value.ToList());
                var l5 = terr3[1].ToList(); l5.Insert(2, new XYZ((l5[1].X + l5[2].X) / 2, (l5[1].Y + l5[2].Y) / 2, 0)); terr3[1] = l5; w.Clear();
                var added = CrossFromDrawing.FromLink(drawn, terr3, doc, w);
                Check(added.Profiles[0].Points.Count == doc.Profiles[0].Points.Count + 1 && added.Profiles[0].Points.All(t => t.Layer == null) && w.Count == 1, "vértice añadido: sin códigos y con aviso");
                Check(Throws(() => CrossFromDrawing.FromLink(new List<DrawnProfile>(), terr, doc, null)), "matriz sin perfiles");
            });
        }

        /// <summary>T6.2 (RF-6): perfiles por capas (otro software): PK y cota por texto, eje por línea, referencia y factor vertical.</summary>
        static void TestConvDrawingLayers()
        {
            RunRoadData(() =>
            {
                if (!Has034c("Solera8.TRA")) return;
                var o = new CrossDrawOptions { Rows = 4, Columns = 2, HScale = 1000, VScale = 500 };
                TraDocument doc; DrawPlan plan; List<DrawnProfile> drawn;
                DrawnSolera8(o, out doc, out plan, out drawn);
                var lay = new DrawnLayers();
                foreach (var pr in plan.OnLayer("PERTRAN-TERRENO").Where(p => p.Kind == DrawKind.Polyline)) lay.Terrain.Add(pr.Points);
                foreach (var t in plan.Items.Where(p => p.Kind == DrawKind.Text))
                {
                    var pos = t.Points.Count > 1 && (t.Points[1].X != 0 || t.Points[1].Y != 0) ? t.Points[1] : t.Points[0];
                    var it = new DrawnTextItem { Text = t.Text, X = pos.X, Y = pos.Y };
                    if (t.Text.StartsWith("P.K.=")) lay.PkTexts.Add(it); else if (t.Text.StartsWith("Zt=")) lay.ZTexts.Add(it);
                }
                foreach (var l in plan.OnLayer("PERTRAN-EJE").Where(p => p.Kind == DrawKind.Line)) lay.Axes.Add(new[] { l.Points[0], l.Points[1] });
                Check(lay.Terrain.Count == 7 && lay.PkTexts.Count == 7 && lay.ZTexts.Count == 7 && lay.Axes.Count == 7, "entidades del dibujo: " + lay.Terrain.Count + "/" + lay.PkTexts.Count + "/" + lay.ZTexts.Count + "/" + lay.Axes.Count);
                var w = new List<string>();
                var back = CrossFromDrawing.FromLayers(lay, new DrawingConvOptions { VerticalFactor = 2 }, w);
                foreach (var p in doc.Profiles) foreach (var t in p.Points) t.Layer = null;
                var diff = DiffTra034c(back, doc, 0.0015, 0.0015, 0.0015);
                Check(diff.Count == 0, "capas: " + string.Join(" | ", diff) + string.Join("|", w));
                // referencia en un punto fijo del eje: la Y del eje del primer perfil
                var one = new DrawnLayers(); one.Axes.Add(lay.Axes[0]); one.Terrain.Add(lay.Terrain[0]); one.PkTexts.Add(lay.PkTexts[0]); one.ZTexts.Add(lay.ZTexts[0]);
                var f = CrossFromDrawing.FromLayers(one, new DrawingConvOptions { VerticalFactor = 2, ReferenceAtAxis = false, FixedY = drawn[0].AxisY }, null);
                Check(Math.Abs(f.Profiles[0].Points.Min(t => Math.Abs(t.Offset)) - doc.Profiles[0].Points.Min(t => Math.Abs(t.Offset))) < 1e-3, "punto fijo: mismas distancias");
                // factor vertical distinto escala las diferencias de cota
                var half = CrossFromDrawing.FromLayers(one, new DrawingConvOptions { VerticalFactor = 4 }, null).Profiles[0].Points;
                var full = CrossFromDrawing.FromLayers(one, new DrawingConvOptions { VerticalFactor = 2 }, null).Profiles[0].Points;
                double zE = full.OrderBy(t => Math.Abs(t.Offset)).First().Elevation;
                Check(Math.Abs((half[0].Elevation - zE) * 2 - (full[0].Elevation - zE)) < 0.01, "factor vertical");
                // avisos: sin texto de PK, sin eje
                w.Clear();
                var noPk = new DrawnLayers(); noPk.Axes.Add(lay.Axes[0]); noPk.Terrain.Add(lay.Terrain[0]); noPk.ZTexts.Add(lay.ZTexts[0]);
                Check(Throws(() => CrossFromDrawing.FromLayers(noPk, new DrawingConvOptions { VerticalFactor = 2 }, w)) && w.Count == 1, "perfil sin PK: aviso y ningún perfil");
                var noAx = new DrawnLayers(); noAx.Terrain.Add(lay.Terrain[0]); noAx.PkTexts.Add(lay.PkTexts[0]); noAx.ZTexts.Add(lay.ZTexts[0]);
                Check(Throws(() => CrossFromDrawing.FromLayers(noAx, new DrawingConvOptions { VerticalFactor = 2 }, null)), "perfil sin eje");
                Check(Throws(() => CrossFromDrawing.FromLayers(new DrawnLayers(), new DrawingConvOptions(), null)), "sin terreno");
                Check(Throws(() => CrossFromDrawing.FromLayers(lay, new DrawingConvOptions { VerticalFactor = 0 }, null)), "factor vertical cero");
            });
        }

        /// <summary>T7.1 (RF-7): entrada manual frente a manual_a y casos (insertar y borrar son inversas, herencia de código, sustituir).</summary>
        static void TestConvManual()
        {
            int idx;
            var empty = new TraDocument();
            var one = CrossManual.Insert(empty, 10, -3, 100.5, "AB", out idx);
            if (Has034c("manual_a.TRA"))
                Check(TraFile.ToText(one) == System.IO.File.ReadAllText(T034c("manual_a.TRA"), System.Text.Encoding.GetEncoding(1252)), "manual_a: " + TraFile.ToText(one).Replace("\r\n", "|"));
            Check(empty.Profiles.Count == 0, "la entrada no cambia");
            // más vértices: orden por distancia, herencia del código anterior, PK nuevo en su sitio
            var d = CrossManual.Insert(one, 10, 4, 99, null, out idx);
            Check(idx == 1 && d.Profiles[0].Points[1].Layer == "AB", "hereda el código del anterior");
            d = CrossManual.Insert(d, 10, 0, 100, "Eje", out idx);
            Check(idx == 1 && d.Profiles[0].Points.Select(t => t.Offset).SequenceEqual(new[] { -3.0, 0.0, 4.0 }), "ordenado por distancia");
            d = CrossManual.Insert(d, 5, 0, 101, "", out idx);
            d = CrossManual.Insert(d, 20, 0, 102, null, out idx);
            Check(d.Profiles.Select(p => p.Pk).SequenceEqual(new[] { 5.0, 10.0, 20.0 }) && d.Profiles[0].Points[0].Layer == null, "cortes nuevos ordenados por PK y sin código si no hay anterior");
            // insertar y borrar son inversas
            int k; var ins = CrossManual.Insert(d, 10, 1.5, 98, "X", out k);
            var back = CrossManual.DeleteVertex(ins, 10, k);
            Check(TraFile.ToText(back) == TraFile.ToText(d), "insertar y borrar son inversas");
            var ins2 = CrossManual.Insert(d, 7, 1, 1, "X", out k);
            Check(TraFile.ToText(CrossManual.DeleteVertex(ins2, 7, k)) == TraFile.ToText(d), "borrar el único vértice de un corte nuevo lo quita");
            // sustituir vértice y corte
            var rep = CrossManual.ReplaceVertex(d, 10, 0, -2, 100.2, "Z");
            Check(rep.Profiles[1].Points[0].Offset == -2 && rep.Profiles[1].Points[0].Layer == "Z" && rep.Profiles[1].Points.Count == 3, "sustituir vértice");
            var repP = CrossManual.ReplaceProfile(d, 10, new[] { new TraPoint { Offset = 1, Elevation = 1 }, new TraPoint { Offset = -1, Elevation = 2, Layer = "A" } });
            Check(repP.Profiles[1].Points.Count == 2 && repP.Profiles[1].Points[0].Offset == -1, "sustituir corte (ordenado)");
            Check(CrossManual.DeleteProfile(d, 10).Profiles.Count == 2, "borrar corte");
            // tabla
            var rows = CrossManual.Rows(d);
            Check(rows.Count == 5 && TraFile.ToText(CrossManual.FromRows(rows)) == TraFile.ToText(d), "filas ↔ documento");
            Check(CrossManual.Describe(rows[1]).StartsWith("10.000  -3.000  100.500"), "texto de fila");
            // errores
            Check(Throws(() => CrossManual.Insert(d, double.NaN, 0, 0, null, out k)), "PK no numérico");
            Check(Throws(() => CrossManual.DeleteVertex(d, 99, 0)), "borrar en un PK inexistente");
            Check(Throws(() => CrossManual.DeleteVertex(d, 10, 9)), "borrar un vértice inexistente");
            Check(Throws(() => CrossManual.ReplaceProfile(d, 10, new TraPoint[0])), "corte vacío");
        }
    }
}
