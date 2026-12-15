using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de pendientes, orientaciones, flechas y zonas (spec 023, RF-4 a RF-6).</summary>
    static partial class Program
    {
        /// <summary>Un triángulo de un plano z = a·x + b·y + c.</summary>
        static TerrainTriangles PlaneTri(double a, double b, double c = 0)
        {
            double[] x = { 0, 10, 0 }, y = { 0, 0, 10 };
            return new TerrainTriangles(x, y, new[] { c, a * 10 + c, b * 10 + c });
        }

        static Palette SlopePal(bool negative)
        {
            var p = new Palette();
            if (!negative)
            {
                p.Add(0, 2, 1); p.Add(2, 5, 2); p.Add(5, 10, 3); p.Add(10, 15, 4); p.Add(15, 100, 5);
            }
            else
            {
                p.Add(-10000, -15, 15); p.Add(-15, -10, 14); p.Add(-10, -5, 13); p.Add(-5, -2, 12); p.Add(-2, 0, 11);
            }
            return p;
        }

        static string ConfMapas(string file)
        {
            return Path.GetFullPath(Path.Combine(Pruebas25Dir, "..", "_fuentes_locales", "instalacion_es", "Config", "es", "mapas", file));
        }

        static string FaceKey(IEnumerable<double[]> v)
        {
            return string.Join("|", v.Select(p => p[0].ToString("F4", CultureInfo.InvariantCulture) + "," + p[1].ToString("F4", CultureInfo.InvariantCulture) + "," + p[2].ToString("F4", CultureInfo.InvariantCulture)).OrderBy(s => s, StringComparer.Ordinal));
        }

        static string TriKey(TerrainTriangles t, int i)
        {
            return FaceKey(Enumerable.Range(0, 3).Select(k => new[] { t.X[3 * i + k], t.Y[3 * i + k], t.Z[3 * i + k] }));
        }

        /// <summary>T3.1 y T3.2 (RF-4): pendiente por triángulo, con signo por dirección, rango y negativas.</summary>
        static void TestSlopeMap()
        {
            var pos = SlopeMapOptionsFor(SlopeDirection.Max);
            // z = 0,1·x: 10 % hacia el este; la pendiente máxima no tiene signo
            var t = PlaneTri(0.1, 0);
            var r = SlopeMap.Compute(t, pos);
            Check(Math.Abs(r.Slope[0] - 10) < 1e-9 && r.Class[0] == 3 && r.Uncolored == 0, "pendiente máxima del plano 0,1·x = 10 % (" + r.Slope[0] + ")");
            Check(SlopeMap.ColorOf(r, pos, 0) == 4, "10 % cae en [10, 15) → color 4");
            Check(Math.Abs(SlopeMap.Compute(PlaneTri(0.3, -0.4), pos).Slope[0] - 50) < 1e-9, "máxima de (0,3; −0,4) = 50 %");
            Check(SlopeMap.Compute(PlaneTri(1, 0), pos).Class[0] == -1 && SlopeMap.Compute(PlaneTri(1, 0), pos).Uncolored == 1, "100 % queda fuera de la paleta (0-100): sin color");
            Check(SlopeMap.Compute(PlaneTri(0, 0), pos).Class[0] == 0, "plano horizontal: 0 % en el primer intervalo");

            // con signo: sube hacia el este → positiva Oeste-Este y negativa Este-Oeste; Norte-Sur y Sur-Norte, nula
            var o = SlopeMapOptionsFor(SlopeDirection.WestEast); o.Negative = SlopePal(true);
            Check(Math.Abs(SlopeMap.Compute(t, o).Slope[0] - 10) < 1e-9, "Oeste-Este: +10 %");
            o.Direction = SlopeDirection.EastWest;
            var re = SlopeMap.Compute(t, o);
            Check(Math.Abs(re.Slope[0] + 10) < 1e-9 && re.IsNegative[0] && re.Class[0] == 2, "Este-Oeste: −10 % con la paleta de negativas [−10, −5) → clase 2 (" + re.Slope[0] + ", " + re.Class[0] + ")");
            o.Direction = SlopeDirection.NorthSouth;
            Check(Math.Abs(SlopeMap.Compute(t, o).Slope[0]) < 1e-9, "Norte-Sur: 0 % en un plano que solo sube hacia el este");
            var north = PlaneTri(0, 0.2);    // sube hacia el norte
            o.Direction = SlopeDirection.NorthSouth; Check(Math.Abs(SlopeMap.Compute(north, o).Slope[0] + 20) < 1e-9, "sube al norte: Norte-Sur = −20 % (baja yendo hacia el sur)");
            o.Direction = SlopeDirection.SouthNorth; Check(Math.Abs(SlopeMap.Compute(north, o).Slope[0] - 20) < 1e-9, "Sur-Norte = +20 %");
            // dirección designada por dos puntos: (1,1) → 100·0,1/√2
            var oc = SlopeMapOptionsFor(SlopeDirection.Custom); oc.DirX = 5; oc.DirY = 5;
            Check(Math.Abs(SlopeMap.Compute(t, oc).Slope[0] - 100 * 0.1 / Math.Sqrt(2)) < 1e-9, "dirección designada (1, 1)");
            bool bad = false; try { oc.DirX = 0; oc.DirY = 0; SlopeMap.Compute(t, oc); } catch (ArgumentException) { bad = true; }
            Check(bad, "dirección sin longitud");
            // ignorar sentido: el valor absoluto con la paleta de positivas
            var oi = SlopeMapOptionsFor(SlopeDirection.EastWest); oi.Negative = SlopePal(true); oi.IgnoreSign = true;
            var ri = SlopeMap.Compute(t, oi);
            Check(!ri.IsNegative[0] && ri.Class[0] == 3, "ignorar sentido: 10 % positivo");
            // rango: lo que queda fuera no tiene color
            var or_ = SlopeMapOptionsFor(SlopeDirection.Max); or_.ApplyRange = true; or_.RangeMin = 11; or_.RangeMax = 20;
            Check(SlopeMap.Compute(t, or_).Class[0] == -1 && SlopeMap.Compute(PlaneTri(0.12, 0), or_).Class[0] == 3, "rango 11-20 %");
            // negativas con una pendiente de −1112 %: coloreada con la paleta de negativas; positiva ≥ 100: sin color
            var steep = PlaneTri(-11.12, 0);
            var os = SlopeMapOptionsFor(SlopeDirection.WestEast); os.Negative = SlopePal(true);
            Check(SlopeMap.Compute(steep, os).Class[0] == 0 && SlopeMap.Compute(PlaneTri(11.12, 0), os).Class[0] == -1, "−1112 % con negativas; +1112 % sin color");

            // triángulo vertical y degenerado
            var vert = new TerrainTriangles(new double[] { 0, 10, 5 }, new double[] { 0, 0, 0 }, new double[] { 0, 0, 5 });
            Check(SlopeMap.Compute(vert, pos).Class[0] == -1 && SlopeMap.Compute(vert, pos).Uncolored == 1, "triángulo vertical: sin color");
            var deg = new TerrainTriangles(new double[] { 0, 1, 2 }, new double[] { 0, 0, 0 }, new double[] { 0, 0, 0 });
            Check(double.IsNaN(SlopeMap.Compute(deg, pos).Slope[0]) && SlopeMap.Compute(deg, pos).Class[0] == -1, "triángulo degenerado: NaN y sin color");
        }

        static SlopeMapOptions SlopeMapOptionsFor(SlopeDirection d) { return new SlopeMapOptions { Direction = d, Positive = SlopePal(false) }; }

        /// <summary>T3.1 y T3.2 (RF-4): pendientes de prueba_puntos frente a las caras que dibuja el programa de referencia.</summary>
        static void TestSlopeMapOracle()
        {
            var tin = SupFile.Read(Path.Combine(Pruebas25Dir, "prueba_puntos.SUP"));
            var t = TerrainTriangles.From(tin);
            Check(t.Count == 178, "prueba_puntos.SUP tiene 178 triángulos (" + t.Count + ")");
            var pos = PaletteIO.ReadColorsDat(ConfMapas("coloresPendientes.dat"));
            var neg = PaletteIO.ReadColorsDat(ConfMapas("coloresPendientes2.dat"));

            // pendiente máxima (167 con color, 11 sin color)
            var faces = ReadFaceDump(M023("pend_maxima_caras.txt"));
            Check(faces.Count == 167, "167 caras de la pendiente máxima");
            var dict = faces.ToDictionary(f => FaceKey(f.V), f => f.Color);
            var o = new SlopeMapOptions { Direction = SlopeDirection.Max, Positive = pos };
            var r = SlopeMap.Compute(t, o);
            int wrong = 0, extra = 0;
            for (int i = 0; i < t.Count; i++)
            {
                string k = TriKey(t, i);
                int col = SlopeMap.ColorOf(r, o, i);
                if (dict.TryGetValue(k, out int exp)) { if (col != exp) wrong++; }
                else if (col != -1) extra++;
            }
            Check(wrong == 0 && extra == 0 && r.Uncolored == 11, "pendiente máxima: color distinto " + wrong + ", con color que el programa de referencia no dibuja " + extra + ", sin color " + r.Uncolored + " (esperado 11)");

            // Norte-Sur con paleta de negativas (177 con color, 1 sin color)
            var facesNs = ReadFaceDump(M023("pend_NS.txt"));
            Check(facesNs.Count == 177, "177 caras de Norte-Sur");
            var dns = facesNs.ToDictionary(f => FaceKey(f.V), f => f.Color);
            var on = new SlopeMapOptions { Direction = SlopeDirection.NorthSouth, Positive = pos, Negative = neg };
            var rn = SlopeMap.Compute(t, on);
            int w2 = 0, e2 = 0;
            for (int i = 0; i < t.Count; i++)
            {
                string k = TriKey(t, i);
                int col = SlopeMap.ColorOf(rn, on, i);
                if (dns.TryGetValue(k, out int exp)) { if (col != exp) w2++; }
                else if (col != -1) e2++;
            }
            Check(w2 == 0 && e2 == 0 && rn.Uncolored == 1, "Norte-Sur: color distinto " + w2 + ", con color de más " + e2 + ", sin color " + rn.Uncolored + " (esperado 1)");
        }

        /// <summary>T3.3 (RF-5): ocho sectores de 50 gon por el acimut del descenso.</summary>
        static void TestAspectMap()
        {
            var sectors = new Palette();
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW", "N" };
            double[] lim = { 0, 25, 75, 125, 175, 225, 275, 325, 375, 400 };
            for (int i = 0; i < 9; i++) sectors.Add(lim[i], lim[i + 1], i, names[i]);
            // z = 0,1·x sube al este: el descenso mira al oeste (300 gon)
            Check(Math.Abs(AspectMap.DownhillAzimuthGon(PlaneTri(0.1, 0), 0) - 300) < 1e-9, "sube al este → descenso al oeste: 300 gon");
            Check(Math.Abs(AspectMap.DownhillAzimuthGon(PlaneTri(-0.1, 0), 0) - 100) < 1e-9, "baja al este: 100 gon");
            Check(Math.Abs(AspectMap.DownhillAzimuthGon(PlaneTri(0, 0.1), 0) - 200) < 1e-9, "sube al norte → descenso al sur: 200 gon");
            Check(Math.Abs(AspectMap.DownhillAzimuthGon(PlaneTri(0, -0.1), 0)) < 1e-9, "baja al norte: 0 gon");
            // límites exactos de sector (0, 25, 75 …): 25 gon pertenece a NE
            double[] gons = { 0, 24.999, 25, 74.999, 75, 124.999, 125, 174.999, 175, 224.999, 225, 274.999, 275, 324.999, 325, 374.999, 375, 399.999 };
            int[] expect = { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8 };
            for (int k = 0; k < gons.Length; k++)
                Check(sectors.Classify(gons[k]) == expect[k], "sector de " + gons[k] + " gon");
            var cls = AspectMap.Compute(PlaneTri(0.1, 0), sectors, out int unc);
            Check(cls[0] == 6 && unc == 0, "oeste = sector W");
            var flat = AspectMap.Compute(PlaneTri(0, 0), sectors, out int uf);
            Check(flat[0] == -1 && uf == 1, "plano horizontal: sin color (D-B)");
            var vert = new TerrainTriangles(new double[] { 0, 10, 5 }, new double[] { 0, 0, 0 }, new double[] { 0, 0, 5 });
            var cv = AspectMap.Compute(vert, sectors, out _);
            Check(cv[0] >= 0, "un triángulo vertical sí tiene orientación (la de su normal)");
            // en una malla: triángulos de celdas
            var g = new GridDem(3, 3, 0, 3, 1, 1, new float[] { 0, 1, 2, 0, 1, 2, 0, 1, 2 });
            var tg = TerrainTriangles.From(g);
            Check(tg.Count == 8, "una malla de 3×3 nodos da 8 triángulos");
            var cg = AspectMap.Compute(tg, sectors, out _);
            Check(cg.All(c => c == 2 || c == 6) || cg.All(c => c == 6), "sube al este: todos al oeste: " + string.Join(",", cg));
            var holes = new GridDem(3, 3, 0, 3, 1, 1, new float[] { 0, 1, 2, 0, float.NaN, 2, 0, 1, 2 });
            Check(TerrainTriangles.From(holes).Count == 0, "con un nodo central sin dato las cuatro celdas quedan incompletas");
        }

        /// <summary>T3.3 (RF-5): orientaciones de prueba_puntos frente a las caras de el programa de referencia.</summary>
        static void TestAspectMapOracle()
        {
            var tin = SupFile.Read(Path.Combine(Pruebas25Dir, "prueba_puntos.SUP"));
            var t = TerrainTriangles.From(tin);
            var pal = PaletteIO.ReadColorsDat(ConfMapas("coloresDirPendientes.dat"));
            var faces = ReadFaceDump(M023("dir_caras.txt"));
            var dict = new Dictionary<string, int>();
            foreach (var f in faces) dict[FaceKey(f.V.Take(3))] = f.Color;
            var cls = AspectMap.Compute(t, pal, out int unc);
            int found = 0, wrong = 0;
            for (int i = 0; i < t.Count; i++)
            {
                if (!dict.TryGetValue(TriKey(t, i), out int exp)) continue;
                found++;
                int col = cls[i] < 0 ? -1 : pal.Intervals[cls[i]].Color;
                if (col != exp) wrong++;
            }
            // el programa de referencia no dibuja el único triángulo horizontal (z = 51,12 en los tres vértices): sin color, como D-B
            int horizontal = Enumerable.Range(0, t.Count).Count(i => !dict.ContainsKey(TriKey(t, i)));
            Check(found == 177 && horizontal == 1 && unc == 1 && wrong == 0, "orientaciones de prueba_puntos: " + found + " triángulos encontrados, " + horizontal + " sin cara, " + unc + " sin color, color distinto " + wrong);
        }

        /// <summary>T3.4 (RF-6): flechas de pendiente.</summary>
        static void TestArrowMap()
        {
            var a = ArrowMap.Compute(PlaneTri(0.1, 0), 0.8);
            Check(a.Count == 1 && a[0].Text == "10.000" && Math.Abs(a[0].SlopePercent - 10) < 1e-9, "texto 10.000 (3 decimales)");
            // el descenso mira al oeste (270°): ángulo matemático 180°, giro 180° − 90° = 90°
            Check(Math.Abs(a[0].Rotation - Math.PI / 2) < 1e-9, "giro de 90° para el descenso hacia el oeste (" + a[0].Rotation + ")");
            Check(Math.Abs(ArrowMap.Compute(PlaneTri(-0.1, 0), 1)[0].Rotation - 3 * Math.PI / 2) < 1e-9, "descenso al este: giro de 270°");
            Check(ArrowMap.Compute(PlaneTri(0, 0), 1).Count == 0, "un triángulo horizontal no lleva flecha");
            Check(ArrowMap.Compute(new TerrainTriangles(new double[] { 0, 10, 5 }, new double[] { 0, 0, 0 }, new double[] { 0, 0, 5 }), 1).Count == 0, "uno vertical tampoco");
            var f = ArrowMap.Compute(PlaneTri(0.1, 0), 0.5)[0];
            // extensión del triángulo en el descenso (oeste): de x=0 a x=10 → 10 m; ×0,5 = 5 m, centrada en el baricentro (10/3)
            Check(Math.Abs(f.Scale - 5) < 1e-9 && Math.Abs(f.X - (10.0 / 3 + 2.5)) < 1e-9 && Math.Abs(f.TextX - 10.0 / 3) < 1e-9, "escala y posición de diseño propio");
            Check(ArrowMap.Compute(PlaneTri(0.1, 0), 1, 1)[0].Text == "10.0", "decimales configurables");
        }

        /// <summary>T3.4 (RF-6): flechas de prueba_puntos frente a las de el programa de referencia (texto, giro y número).</summary>
        static void TestArrowMapOracle()
        {
            var tin = SupFile.Read(Path.Combine(Pruebas25Dir, "prueba_puntos.SUP"));
            var t = TerrainTriangles.From(tin);
            var arrows = ArrowMap.Compute(t, 0.8);
            var refData = new List<Tuple<string, double>>();
            foreach (string line in File.ReadAllLines(M023("flechas.txt")))
            {
                string[] p = line.Split('|');
                if (p[0] == "TEXT") { refData.Add(Tuple.Create(p[2], double.NaN)); }
                else if (p[0] == "INSERT" && refData.Count > 0) refData[refData.Count - 1] = Tuple.Create(refData[refData.Count - 1].Item1, double.Parse(p[4].Substring(4), CultureInfo.InvariantCulture));
            }
            Check(refData.Count == 177 && arrows.Count == 177, "177 flechas (el programa de referencia " + refData.Count + ", mías " + arrows.Count + ")");
            int matched = 0, badRot = 0;
            var byText = arrows.GroupBy(x => x.Text).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var e in refData)
            {
                if (!byText.TryGetValue(e.Item1, out var l)) continue;
                matched++;
                if (!l.Any(x => Math.Abs(Math.IEEERemainder(x.Rotation - e.Item2, 2 * Math.PI)) < 1e-4)) badRot++;
            }
            Check(matched == 177 && badRot == 0, "texto igual en " + matched + " de 177 flechas y giro distinto en " + badRot);
        }

        /// <summary>T3.5 (RF-4b): contornos de zonas.</summary>
        static void TestZoneContours()
        {
            // malla de 3×2 celdas con clases: columnas 0-1 clase 0, columna 2 clase 1
            var z = new float[4 * 3];
            var g = new GridDem(4, 3, 0, 3, 1, 1, z);
            var t = TerrainTriangles.From(g);
            Check(t.Count == 12, "6 celdas = 12 triángulos");
            var cls = new int[t.Count];
            for (int i = 0; i < t.Count; i++)
            {
                t.Centroid(i, out double cx, out _, out _);
                cls[i] = cx < 2.5 ? 0 : 1;      // los nodos están en x = 0,5; 1,5; 2,5; 3,5: las columnas de celdas 0 y 1 → clase 0; la 2 → clase 1
            }
            var zones = ZoneContours.Build(t, cls);
            Check(zones.Count == 2, "dos zonas");
            var z0 = zones.First(q => q.Class == 0); var z1 = zones.First(q => q.Class == 1);
            Check(z0.TriangleCount == 8 && z1.TriangleCount == 4 && Math.Abs(z0.Area - 4) < 1e-9 && Math.Abs(z1.Area - 2) < 1e-9, "triángulos y áreas");
            Check(z0.Loops.Count == 1 && z0.Loops[0].Count == 4 && z1.Loops.Count == 1 && z1.Loops[0].Count == 4, "cada zona es un rectángulo de 4 vértices (sin puntos colineales)");
            // zona con hueco: 3×3 celdas con la central de otra clase
            var g3 = new GridDem(4, 4, 0, 4, 1, 1, new float[16]);
            var t3 = TerrainTriangles.From(g3);
            var c3 = new int[t3.Count];
            for (int i = 0; i < t3.Count; i++) { t3.Centroid(i, out double cx, out double cy, out _); c3[i] = (cx > 1.5 && cx < 2.5 && cy > 1.5 && cy < 2.5) ? 1 : 0; }
            var zh = ZoneContours.Build(t3, c3);
            var outer = zh.First(q => q.Class == 0);
            Check(outer.Loops.Count == 2, "la zona con hueco tiene dos contornos (exterior y hueco): " + outer.Loops.Count);
            // sin color: no forman zona
            var cn = new int[t.Count]; for (int i = 0; i < cn.Length; i++) cn[i] = -1;
            Check(ZoneContours.Build(t, cn).Count == 0, "sin clase, sin zonas");
            // dos zonas separadas de la misma clase
            var sep = new int[t.Count];
            for (int i = 0; i < t.Count; i++) { t.Centroid(i, out double cx, out _, out _); sep[i] = (cx > 1.5 && cx < 2.5) ? 1 : 0; }
            Check(ZoneContours.Build(t, sep).Count(q => q.Class == 0) == 2, "dos agrupaciones de la clase 0 separadas por la clase 1");
        }
    }
}
