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
        // Pruebas de la spec 062 (Ejes ▸ utilidades: distancias, intersecciones y eje a polilínea) con los volcados de el programa de referencia
        // (§78 de Funciones_probadas.md): ficheros de ITCP_PRUEBAS25\ejes_062\ (dist_*.txt, inter_listado.txt, eje2poli_i5_vertices.txt,
        // Eje1.EJE, Cruce1.EJE y Cruce2.EJE).

        static string Pr062(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "ejes_062", name); }
        static bool Have062(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr062(n))); }

        static PlanAxis Eje062(string file)
        {
            var a = AxisEje.Read(Pr062(file));
            a.Name = Path.GetFileNameWithoutExtension(file);
            return a;
        }

        static readonly CultureInfo Inv062 = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ T1: eje a polilínea (RF-4)

        static void TestToPolyline062()
        {
            if (!Have062("Eje1.EJE", "eje2poli_i5_vertices.txt")) { Console.WriteLine("    (sin los ficheros de ejes_062: se omite)"); return; }
            var axis = Eje062("Eje1.EJE");
            var oracle = new List<double[]>();
            foreach (var l in File.ReadAllLines(Pr062("eje2poli_i5_vertices.txt")).Skip(1))
            {
                var p = l.Split(' ');
                if (p.Length == 3) oracle.Add(new[] { double.Parse(p[0], Inv062), double.Parse(p[1], Inv062), double.Parse(p[2], Inv062) });
            }
            var mine = AxisToPolyline.Build(axis, 5);
            Check(mine.Count == oracle.Count, "vértices: " + mine.Count + " frente a " + oracle.Count + " de el programa de referencia");
            int bad = 0; string first = null;
            for (int i = 0; i < Math.Min(mine.Count, oracle.Count); i++)
            {
                double dx = mine[i].X - oracle[i][0], dy = mine[i].Y - oracle[i][1], db = mine[i].Bulge - oracle[i][2];
                if (Math.Sqrt(dx * dx + dy * dy) > 0.003 || Math.Abs(db) > 1e-6)
                {
                    bad++;
                    if (first == null) first = "vértice " + i + ": (" + mine[i].X.ToString("0.000", Inv062) + ", " + mine[i].Y.ToString("0.000", Inv062) + ", " + mine[i].Bulge.ToString("0.00000000", Inv062) + ") frente a (" + oracle[i][0].ToString("0.000", Inv062) + ", " + oracle[i][1].ToString("0.000", Inv062) + ", " + oracle[i][2].ToString("0.00000000", Inv062) + ")";
                }
            }
            Check(bad == 0, bad + " vértices fuera de tolerancia; el primero: " + first);
            Check(mine.Last().Bulge == 0, "el último vértice no lleva bulge");
        }

        // ------------------------------------------------------------------ T2: distancias entre ejes (RF-1)

        /// <summary>Eje de nodos rectos con quiebres: cada nodo lleva el acimut del tramo que empieza en él (como el .EJE que hace el programa de referencia al convertir una polilínea).</summary>
        static PlanAxis PolyAxis062(string name, params double[][] pts)
        {
            var sb = new System.Text.StringBuilder("* Generica   80.000 0\n\n");
            double pk = 0;
            for (int i = 0; i < pts.Length; i++)
            {
                double az;
                if (i + 1 < pts.Length) az = AxisMath.AzimuthGon(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]);
                else az = AxisMath.AzimuthGon(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]);
                sb.Append(pk.ToString("0.00000000", Inv062)).Append(' ').Append(pts[i][0].ToString("0.00000000", Inv062)).Append(' ').Append(pts[i][1].ToString("0.00000000", Inv062))
                  .Append(' ').Append(az.ToString("0.00000000", Inv062)).Append(" 0.00000000 0.00000000\n");
                if (i + 1 < pts.Length) pk += Math.Sqrt((pts[i + 1][0] - pts[i][0]) * (pts[i + 1][0] - pts[i][0]) + (pts[i + 1][1] - pts[i][1]) * (pts[i + 1][1] - pts[i][1]));
            }
            var a = AxisEje.FromDocument(EjeFile.Parse(sb.ToString(), name + ".EJE"));
            a.Name = name;
            return a;
        }

        static PlanAxis AxisA062() { return PolyAxis062("A", new[] { 0.0, 0 }, new[] { 100.0, 0 }, new[] { 200.0, 50 }, new[] { 300.0, 50 }); }
        static PlanAxis AxisB062() { return PolyAxis062("B", new[] { 150.0, -100 }, new[] { 150.0, 100 }); }

        /// <summary>Filas de un listado de el programa de referencia: «PK ; RET ; Dist. ; X ; Y ; Azimut»; las celdas vacías son NaN.</summary>
        static List<double[]> ReadListing062(string file)
        {
            var res = new List<double[]>();
            foreach (var l in File.ReadAllLines(Pr062(file)))
            {
                if (l.StartsWith("==") || l.StartsWith("#") || l.StartsWith("(")) continue;
                var p = l.Split(';');
                if (p.Length != 6) continue;
                res.Add(p.Select(s => s.Trim().Length == 0 ? double.NaN : double.Parse(s.Trim(), Inv062)).ToArray());
            }
            return res;
        }

        static void CompareDistances062(List<DistanceRow> mine, string file, string what, bool allowExtra = false)
        {
            var oracle = ReadListing062(file);
            if (allowExtra)
            {
                // el programa de referencia dejó de dar filas en el modo Secundario cuando el punto del principal pasa al otro lado del secundario (distancia > 0): motivo desconocido, se declara
                Check(mine.Count >= oracle.Count, what + ": " + mine.Count + " filas, menos que las " + oracle.Count + " de el programa de referencia");
                Check(mine.Skip(oracle.Count).Where(r => !r.IsMain).All(r => r.Distance > 0), what + ": las filas de más deben ser de distancia positiva");
                mine = mine.Take(oracle.Count).ToList();
            }
            else Check(mine.Count == oracle.Count, what + ": " + mine.Count + " filas frente a " + oracle.Count + " de el programa de referencia");
            int bad = 0; string first = null;
            for (int i = 0; i < Math.Min(mine.Count, oracle.Count); i++)
            {
                var m = mine[i]; var o = oracle[i];
                bool ok = Math.Abs(m.Pk - o[0]) < 0.0015 && Math.Abs(m.Offset - o[1]) < 0.0015
                    && (double.IsNaN(o[2]) ? double.IsNaN(m.Distance) : Math.Abs(m.Distance - o[2]) < 0.0015)
                    && Math.Abs(m.X - o[3]) < 0.003 && Math.Abs(m.Y - o[4]) < 0.003 && Math.Abs(AxisMath.DiffGon(m.Azimuth, o[5])) < 1.5e-4;
                if (!ok) { bad++; if (first == null) first = "fila " + i + ": (" + m.Pk.ToString("0.000", Inv062) + ", " + m.Offset.ToString("0.000", Inv062) + ", " + m.Distance.ToString("0.000", Inv062) + ", " + m.X.ToString("0.000", Inv062) + ", " + m.Y.ToString("0.000", Inv062) + ", " + m.Azimuth.ToString("0.0000", Inv062) + ") frente a (" + string.Join(", ", o.Select(v => v.ToString("0.0000", Inv062))) + ")"; }
            }
            Check(bad == 0, what + ": " + bad + " filas fuera de tolerancia; la primera: " + first);
        }

        static void TestDistances062()
        {
            string[] files = { "dist_principal_i50.txt", "dist_secundario_i25.txt", "dist_B_principal_i25.txt", "dist_desp10_m5_i25.txt" };
            if (!Have062(files)) { Console.WriteLine("    (sin los ficheros de ejes_062: se omite)"); return; }
            var a = AxisA062(); var b = AxisB062();
            Check(Math.Abs(a.Length - 311.803) < 0.001 && Math.Abs(b.Length - 200) < 1e-9, "longitudes de A y B: " + a.Length.ToString("0.000", Inv062) + " y " + b.Length.ToString("0.000", Inv062));
            CompareDistances062(AxisDistances.Compute(a, b, new DistanceRequest { StartPk = 0, EndPk = a.EndPk, Interval = 50, Mode = DistanceMode.Principal }), files[0], "A principal, perpendicular al principal, cada 50");
            CompareDistances062(AxisDistances.Compute(a, b, new DistanceRequest { StartPk = 0, EndPk = a.EndPk, Interval = 25, Mode = DistanceMode.Secondary }), files[1], "A principal, perpendicular al secundario, cada 25", true);
            CompareDistances062(AxisDistances.Compute(b, a, new DistanceRequest { StartPk = 0, EndPk = b.EndPk, Interval = 25, Mode = DistanceMode.Principal }), files[2], "B principal (rayos sobre tramos rectos), cada 25");
            CompareDistances062(AxisDistances.Compute(a, b, new DistanceRequest { StartPk = 0, EndPk = a.EndPk, Interval = 25, MainOffset = 10, SecondaryOffset = -5, Mode = DistanceMode.Principal }), files[3], "A desplazado 10 y B desplazado -5, cada 25");
        }

        static void TestDistancesEdge062()
        {
            var a = AxisA062(); var b = AxisB062();
            bool threw = false;
            try { AxisDistances.Compute(a, b, new DistanceRequest { StartPk = 0, EndPk = 100, Interval = 0 }); } catch (ArgumentException) { threw = true; }
            Check(threw, "intervalo 0: ArgumentException");
            threw = false;
            try { AxisDistances.Compute(a, b, new DistanceRequest { StartPk = 100, EndPk = 50, Interval = 10 }); } catch (ArgumentException) { threw = true; }
            Check(threw, "PK inicial mayor que el final: ArgumentException");
            // ejes paralelos y separados 30 m: en el modo Principal cada PK tiene su par a 30 m (a la derecha si el segundo queda a la derecha)
            var p1 = PolyAxis062("P1", new[] { 0.0, 0 }, new[] { 100.0, 0 });
            var p2 = PolyAxis062("P2", new[] { 0.0, -30 }, new[] { 100.0, -30 }); // al Sur de un eje que va al Este: a la derecha
            var rows = AxisDistances.Compute(p1, p2, new DistanceRequest { StartPk = 0, EndPk = 100, Interval = 25, Mode = DistanceMode.Principal });
            Check(rows.Count == 10, "paralelos: 5 pares de filas, no " + rows.Count);
            Check(rows.Where(r => !r.IsMain).All(r => Math.Abs(r.Distance - 30) < 1e-9), "paralelos: distancia +30 (derecha)");
            // sin solución: ejes que no se cruzan en perpendicular
            var far = PolyAxis062("F", new[] { 1000.0, 1000 }, new[] { 1100.0, 1000 });
            Check(AxisDistances.Compute(p1, far, new DistanceRequest { StartPk = 0, EndPk = 100, Interval = 25, Mode = DistanceMode.Principal }).Count == 0, "sin solución: lista vacía");
            // la tabla de listado: seis columnas y acimut con cuatro decimales
            var t = AxisDistances.ToTable(rows);
            Check(t.Columns.Count == 6 && t.Columns[0].Header == "PK" && t.Columns[1].Header == "RET" && t.Columns[2].Header == "Dist." && t.Columns[5].Header == "Azimut (g)", "cabeceras del listado");
        }

        // ------------------------------------------------------------------ T3: intersecciones entre ejes (RF-2, RF-3)

        static void TestIntersections062()
        {
            if (!Have062("Eje1.EJE", "Cruce1.EJE", "Cruce2.EJE", "inter_listado.txt")) { Console.WriteLine("    (sin los ficheros de ejes_062: se omite)"); return; }
            // el conjunto en el orden de la lista de el programa de referencia (por nombre)
            var axes = new List<PlanAxis> { Eje062("Cruce1.EJE"), Eje062("Cruce2.EJE"), Eje062("Eje1.EJE") };
            var cr = AxisIntersections.All(axes);
            var rows = new List<string[]>();
            foreach (var l in File.ReadAllLines(Pr062("inter_listado.txt")))
            {
                var p = l.Split(';');
                if (p.Length == 9 && !l.StartsWith("#")) rows.Add(p.Select(s => s.Trim()).ToArray());
            }
            Check(cr.Count == rows.Count && rows.Count == 2, "cruces: " + cr.Count + " frente a " + rows.Count + " de el programa de referencia");
            for (int i = 0; i < Math.Min(cr.Count, rows.Count); i++)
            {
                var c = cr[i]; var o = rows[i];
                Check(axes[c.First].Name == o[0] && axes[c.Second].Name == o[6], "fila " + i + ": ejes " + axes[c.First].Name + "/" + axes[c.Second].Name + " frente a " + o[0] + "/" + o[6]);
                Check(Math.Abs(c.Pk1 - double.Parse(o[1], Inv062)) < 0.0015 && Math.Abs(c.Pk2 - double.Parse(o[7], Inv062)) < 0.0015, "fila " + i + ": PK " + c.Pk1.ToString("0.000", Inv062) + " y " + c.Pk2.ToString("0.000", Inv062));
                Check(Math.Abs(c.X - double.Parse(o[3], Inv062)) < 0.003 && Math.Abs(c.Y - double.Parse(o[4], Inv062)) < 0.003, "fila " + i + ": punto (" + c.X.ToString("0.000", Inv062) + ", " + c.Y.ToString("0.000", Inv062) + ")");
            }
            // el listado de la ventana
            var t = AxisIntersections.ToTable(axes, cr);
            Check(string.Join("|", t.Columns.Select(c => c.Header)) == "Eje 1|P.K. 1|Cota Rasante|Coord. X|Coord. Y|Dif. Z|Eje|P.K.|Cota Rasante", "cabeceras del listado: " + string.Join("|", t.Columns.Select(c => c.Header)));
            var cells = t.Format(false);
            Check(cells[0][0] == "Cruce1" && cells[0][1] == "159.791" && cells[0][2] == "-" && cells[0][5] == "-" && cells[0][6] == "Eje1" && cells[0][7] == "237.401" && cells[0][8] == "-", "celdas de la primera fila: " + string.Join(" ; ", cells[0]));

            // los MTEXT de «Dibujar Todo» (altura 1,5 = Alt. Texto 1,5 con escala 1000): mismo contenido y posición que los del volcado (el orden del volcado es inverso)
            var oracle = new List<Tuple<double, double, string>>();
            foreach (var l in File.ReadAllLines(Pr062("inter_listado.txt")))
            {
                var m = System.Text.RegularExpressions.Regex.Match(l, "^\\(([-0-9.]+) ([-0-9.]+)\\) \"(.*)\"$");
                if (m.Success) oracle.Add(Tuple.Create(double.Parse(m.Groups[1].Value, Inv062), double.Parse(m.Groups[2].Value, Inv062), m.Groups[3].Value));
            }
            var labels = AxisIntersections.Labels(axes, cr, true, 1.5, 1000);
            Check(oracle.Count == 8 && labels.Count == 8, "rótulos: " + labels.Count + " frente a " + oracle.Count + " de el programa de referencia");
            foreach (var o in oracle)
                Check(labels.Any(l => l.Text == o.Item3 && Math.Abs(l.X - o.Item1) < 0.003 && Math.Abs(l.Y - o.Item2) < 0.003), "falta el rótulo «" + o.Item3 + "» en (" + o.Item1.ToString("0.000", Inv062) + ", " + o.Item2.ToString("0.000", Inv062) + ")");
            Check(labels.All(l => Math.Abs(l.Height - 1.5) < 1e-12), "altura 1,5");
            Check(AxisIntersections.Labels(axes, cr, false, 1.5, 1000).Count == 2, "sin extremos: solo los dos cruces");
            Check(AxisIntersections.Labels(axes, cr, false, 1.5, 500).All(l => Math.Abs(l.Height - 0.75) < 1e-12), "escala 500: altura × 0,5 (hipótesis)");
        }

        static void TestIntersectionsGeometry062()
        {
            // arco de R=100 a izquierdas desde (100,0) hacia el Norte (centro en el origen) contra la recta y=50: x = √(100²−50²), PK = R·asin(0,5)
            var arc = new PlanAxis { Name = "arco" };
            arc.Elements.Add(AxisElement.NewArc(0, 100, 0, 0, 100 * Math.PI / 2, -100));
            var line = PolyAxis062("recta", new[] { 0.0, 50 }, new[] { 200.0, 50 });
            var cr = AxisIntersections.Between(arc, line);
            Check(cr.Count == 1, "arco y recta: un cruce, no " + cr.Count);
            if (cr.Count == 1)
            {
                Check(Math.Abs(cr[0].X - Math.Sqrt(100 * 100 - 50 * 50)) < 1e-6 && Math.Abs(cr[0].Y - 50) < 1e-6, "punto del cruce con el arco: " + cr[0].X.ToString("0.000000", Inv062) + ", " + cr[0].Y.ToString("0.000000", Inv062));
                Check(Math.Abs(cr[0].Pk1 - 100 * Math.Asin(0.5)) < 1e-6 && Math.Abs(cr[0].Pk2 - 86.60254038) < 1e-6, "PK en cada eje: " + cr[0].Pk1.ToString("0.000000", Inv062) + " y " + cr[0].Pk2.ToString("0.000000", Inv062));
            }
            // clotoide de entrada A=40, R=80 (L=20) hacia el Este contra la recta vertical x=10: el punto de la clotoide a esa abscisa
            var clo = new PlanAxis { Name = "clotoide" };
            clo.Elements.Add(AxisElement.NewClothoid(0, 0, 0, 100, 20, 40, 80, true));
            var vert = PolyAxis062("vertical", new[] { 10.0, -50 }, new[] { 10.0, 50 });
            var cc = AxisIntersections.Between(clo, vert);
            Check(cc.Count == 1, "clotoide y recta: un cruce, no " + cc.Count);
            if (cc.Count == 1)
            {
                double x, y, az; clo.Elements[0].PointAt(cc[0].Pk1, out x, out y, out az);
                Check(Math.Abs(x - 10) < 1e-6 && Math.Abs(x - cc[0].X) < 1e-9 && Math.Abs(y - cc[0].Y) < 1e-9, "el punto de la clotoide en el PK devuelto está en la recta: x = " + x.ToString("0.000000", Inv062));
                Check(Math.Abs(cc[0].Pk2 - (cc[0].Y + 50)) < 1e-6, "PK en la recta vertical: " + cc[0].Pk2.ToString("0.000000", Inv062));
            }
            // dos arcos que se cortan en dos puntos
            var c1 = new PlanAxis { Name = "c1" }; c1.Elements.Add(AxisElement.NewArc(0, 100, 0, 0, 100 * Math.PI, -100)); // semicircunferencia desde (100,0) por el Norte hasta (-100,0)
            var c2 = new PlanAxis { Name = "c2" }; c2.Elements.Add(AxisElement.NewArc(0, 60, -60, 100, 120 * Math.PI, -60)); // circunferencia completa de centro (60,0) y R=60
            var cp = AxisIntersections.Between(c1, c2);
            Check(cp.Count == 1, "dos arcos: solo corta la mitad superior de la primera, un cruce, no " + cp.Count);
            if (cp.Count == 1) Check(Math.Abs(cp[0].X - 250.0 / 3) < 1e-6 && Math.Abs(cp[0].Y - Math.Sqrt(10000 - 250.0 * 250 / 9)) < 1e-6, "cruce de arcos en (" + cp[0].X.ToString("0.000000", Inv062) + ", " + cp[0].Y.ToString("0.000000", Inv062) + ")");
            // ejes que no se cruzan, paralelos y coincidentes
            var p1 = PolyAxis062("p1", new[] { 0.0, 0 }, new[] { 100.0, 0 });
            var p2 = PolyAxis062("p2", new[] { 0.0, 10 }, new[] { 100.0, 10 });
            Check(AxisIntersections.Between(p1, p2).Count == 0, "paralelos: sin cruce");
            Check(AxisIntersections.Between(p1, p1).Count == 0, "el mismo eje: sin cruces");
            // un cruce exactamente en un nodo no se repite
            var k1 = PolyAxis062("k1", new[] { 0.0, 0 }, new[] { 50.0, 0 }, new[] { 100.0, 0 });
            var v = PolyAxis062("v", new[] { 50.0, -10 }, new[] { 50.0, 10 });
            Check(AxisIntersections.Between(k1, v).Count == 1, "cruce en un nodo: una sola vez");
        }

        static void TestToPolylineEdge062()
        {
            // eje de una sola recta: dos vértices
            var line = new PlanAxis { Name = "recta" };
            line.Elements.Add(AxisElement.NewLine(0, 100, 200, 100, 50));
            var v = AxisToPolyline.Build(line, 1);
            Check(v.Count == 2 && Math.Abs(v[1].X - 150) < 1e-9 && Math.Abs(v[1].Y - 200) < 1e-9, "recta: dos vértices");
            // un arco a izquierdas (R<0): bulge positivo con tan(θ/4); a derechas, negativo
            var arc = new PlanAxis { Name = "arco" };
            arc.Elements.Add(AxisElement.NewArc(0, 0, 0, 0, 50, -100));
            var va = AxisToPolyline.Build(arc, 1);
            Check(va.Count == 2 && Math.Abs(va[0].Bulge - Math.Tan(0.5 / 4)) < 1e-12, "arco a izquierdas: bulge " + va[0].Bulge.ToString("0.000000", Inv062));
            arc.Elements[0].Radius = 100;
            Check(Math.Abs(AxisToPolyline.Build(arc, 1)[0].Bulge + Math.Tan(0.5 / 4)) < 1e-12, "arco a derechas: bulge negativo");
            // clotoide más corta que el intervalo: solo inicio y final
            var clo = new PlanAxis { Name = "clotoide" };
            clo.Elements.Add(AxisElement.NewClothoid(0, 0, 0, 0, 20, 40, 80, true));
            Check(AxisToPolyline.Build(clo, 50).Count == 2, "clotoide corta: dos vértices");
            Check(AxisToPolyline.Build(clo, 5).Count == 5, "clotoide de 20 m cada 5 m: cinco vértices");
            bool threw = false;
            try { AxisToPolyline.Build(line, 0); } catch (ArgumentException) { threw = true; }
            Check(threw, "intervalo 0: ArgumentException");
        }
    }
}
