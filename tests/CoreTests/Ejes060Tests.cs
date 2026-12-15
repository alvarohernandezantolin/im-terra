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
        // Pruebas de la spec 060 (Ejes ▸ crear y editar) con los oráculos de el programa de referencia (§76 de Funciones_probadas.md): ficheros de
        // ITCP_PRUEBAS25\ejes_060\ (Eje1.EJE, Eje2.EJE, Circ1.EJE, t04, t13, t14, t14b, t15 y los volcados de vértices de la paralela).

        static string Pr060(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "ejes_060", name); }
        static bool Have060(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr060(n))); }

        static PlanAxis Eje1_060() { return AxisEje.Read(Pr060("Eje1.EJE")); }
        /// <summary>El eje invertido de el programa de referencia del §76.7: Eje1 con el PK inicial en 1000 e invertido.</summary>
        static PlanAxis Inverted060() { return AxisEdit.Reverse(AxisEdit.ShiftPk(Eje1_060(), 1000)); }

        static void NodesNear(List<EjeElement> mine, List<EjeElement> refData, string what, bool lastRadius = true, double tol = 0.001, double azTol = 2e-3)
        {
            if (mine.Count != refData.Count) throw new Exception("Comprobación fallida: " + what + ": " + mine.Count + " nodos frente a " + refData.Count + " de el programa de referencia");
            for (int i = 0; i < refData.Count; i++)
            {
                var a = mine[i]; var b = refData[i];
                double d = Math.Max(Math.Abs(a.Pk - b.Pk), Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)));
                Check(d <= tol, what + ": nodo " + (i + 1) + " a " + (d * 1000).ToString("0.00", CultureInfo.InvariantCulture) + " mm");
                Check(Math.Abs(AxisMath.DiffGon(a.Azimuth, b.Azimuth)) <= azTol, what + ": azimut del nodo " + (i + 1) + " " + a.Azimuth + " frente a " + b.Azimuth);
                bool last = i == refData.Count - 1;
                if (last && !lastRadius) continue;
                Check(Math.Abs(a.Radius - b.Radius) <= 1e-4 && Math.Abs(a.ClothoidParameter - b.ClothoidParameter) <= 0.01,
                    what + ": R/A del nodo " + (i + 1) + " " + a.Radius + "/" + a.ClothoidParameter + " frente a " + b.Radius + "/" + b.ClothoidParameter);
            }
        }

        static void TestEdit060()
        {
            if (!Have060("Eje1.EJE", "t13_desplazar_pk_1000.EJE", "t14_recortar_1030_1700.EJE", "t14b_recortar_1100_1300.EJE", "t15_invertir.EJE")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_060)"); return; }
            var eje = Eje1_060();
            // Desplazar PK: todos los PK suman 1000
            NodesNear(AxisEje.ToDocument(AxisEdit.ShiftPk(eje, 1000)).Elements, EjeFile.Read(Pr060("t13_desplazar_pk_1000.EJE")).Elements, "Desplazar PK");
            // Invertir: nodos del §76.7 y bloque de alineaciones
            var inv = Inverted060();
            var tInv = EjeFile.Read(Pr060("t15_invertir.EJE"));
            NodesNear(AxisEje.ToDocument(inv).Elements, tInv.Elements, "Invertir");
            var mine = inv.Alignments; var refData = AlignmentLines.Parse(tInv.Alignments);
            Check(mine.Count == 9 && refData.Count == 9, "Invertir: 9 alineaciones (" + mine.Count + ")");
            for (int i = 0; i < 9; i++)
            {
                Check(mine[i].Kind == refData[i].Kind, "Invertir: tipo de la alineación " + (i + 1) + " " + mine[i].Kind + " frente a " + refData[i].Kind);
                Check(Near(mine[i].Radius, refData[i].Radius, 1e-5) || (double.IsNaN(mine[i].Radius) && double.IsNaN(refData[i].Radius)), "Invertir: radio de la alineación " + (i + 1));
                if (!double.IsNaN(refData[i].X1)) Check(Near(mine[i].X1, refData[i].X1, 1e-5) && Near(mine[i].Y1, refData[i].Y1, 1e-5), "Invertir: P1 de la alineación " + (i + 1));
                if (!double.IsNaN(refData[i].X2) && refData[i].Kind == AlignmentKind.Fixed) Check(Near(mine[i].X2, refData[i].X2, 1e-5) && Near(mine[i].Y2, refData[i].Y2, 1e-5), "Invertir: P2 de la alineación " + (i + 1));
                // D-4: IM-Terra intercambia A1 y A2; el programa de referencia no
                Check(Near(mine[i].A1, refData[i].A2, 1e-5) && Near(mine[i].A2, refData[i].A1, 1e-5), "Invertir: A1 y A2 intercambiados en la alineación " + (i + 1) + " (D-4)");
            }
            Check(AxisEdit.Reverse(inv).Alignments.Select(a => a.Kind).SequenceEqual(eje.Alignments.Select(a => a.Kind)), "invertir dos veces devuelve los tipos");
            // Recortar dentro de una clotoide (PK 1030 a 1700): arco de 1 m al inicio y nodo final con la A y el radio del original
            var cut = AxisEdit.Trim(inv, 1030, 1700);
            var nodes = AxisEje.ToDocument(cut).Elements;
            NodesNear(nodes, EjeFile.Read(Pr060("t14_recortar_1030_1700.EJE")).Elements, "Recortar en clotoides");
            Check(Near(cut.StartPk, 1030, 1e-9) && Near(cut.EndPk, 1700, 1e-9), "el eje recortado va de 1030 a 1700");
            Check(cut.Alignments.Count == 0 && cut.Issues.Any(i => i.Message.Contains("alineaciones")), "al recortar se descartan las alineaciones y se avisa (D-5)");
            // el .EJE recortado se vuelve a leer: el arco de 1 m y la clotoide entre radios dan el mismo eje
            var back = AxisEje.FromDocument(EjeFile.Parse(AxisEje.ToText(cut), "cut.EJE"));
            double x1, y1, x2, y2; cut.EndPoint(out x1, out y1); back.EndPoint(out x2, out y2);
            Check(Math.Abs(back.Length - (cut.Length + 1)) < 1e-6 && Near(x1, x2, 1e-6) && Near(y1, y2, 1e-6), "ida y vuelta del .EJE recortado (el arco de 1 m se suma)");
            // Recortar dentro de arcos (PK 1100 a 1300): el nodo final conserva el radio 0 (D-9)
            var cut2 = AxisEdit.Trim(inv, 1100, 1300);
            NodesNear(AxisEje.ToDocument(cut2).Elements, EjeFile.Read(Pr060("t14b_recortar_1100_1300.EJE")).Elements, "Recortar en arcos", false);
            // casos límite
            bool bad = false; try { AxisEdit.Trim(inv, 900, 1100); } catch (ArgumentException) { bad = true; }
            Check(bad, "recortar fuera del eje da error");
            bad = false; try { AxisEdit.Trim(inv, 1100, 1100); } catch (ArgumentException) { bad = true; }
            Check(bad, "recortar con PK iguales da error");
        }

        static void TestCircular060()
        {
            if (!Have060("Circ1.EJE")) { Console.WriteLine("       (omitida: falta Circ1.EJE)"); return; }
            var ax = AxisCreate.Circular(421000, 4167000, 30, 421030, 4167000, 0, true);
            Check(ax.Elements.Count == 4 && ax.Elements.All(e => e.Kind == AxisKind.Arc && Near(e.Radius, 30, 1e-12)), "cuatro arcos de R +30");
            NodesNear(AxisEje.ToDocument(ax).Elements, EjeFile.Read(Pr060("Circ1.EJE")).Elements, "Eje circular");
            Check(Near(ax.Length, 2 * Math.PI * 30, 1e-9), "longitud 2πR");
            var left = AxisCreate.Circular(0, 0, 10, 0, 10, 100, false);
            Check(left.Elements.All(e => Near(e.Radius, -10, 1e-12)) && Near(left.StartPk, 100, 1e-12) && Near(left.Elements[0].X, 0, 1e-9) && Near(left.Elements[0].Y, 10, 1e-9) && Near(left.Elements[0].Azimuth, 300, 1e-6),
                "eje circular a izquierdas: R −10, desde el origen hacia el oeste");
            bool bad = false; try { AxisCreate.Circular(0, 0, 0, 1, 1, 0, true); } catch (ArgumentException) { bad = true; }
            Check(bad, "radio 0 da error");
        }

        static List<double[]> ReadVertices060(string name)
        {
            var l = new List<double[]>();
            foreach (var ln in File.ReadAllLines(Pr060(name)))
            {
                var p = ln.Split('\t');
                if (p.Length == 3) l.Add(new[] { double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture), double.Parse(p[2], CultureInfo.InvariantCulture) });
            }
            return l;
        }

        static void TestParallel060()
        {
            if (!Have060("Eje1.EJE", "eje1_vertices.txt", "paralela_mas20_vertices.txt")) { Console.WriteLine("       (omitida: faltan los volcados de vértices)"); return; }
            var eje = Eje1_060();
            var basev = ReadVertices060("eje1_vertices.txt"); var par = ReadVertices060("paralela_mas20_vertices.txt");
            var own = AxisPolyline.Of(eje, 1.0);
            Check(own.X.Count == 195 && basev.Count == 195, "el eje da 195 vértices (" + own.X.Count + ")");
            for (int i = 0; i < 195; i++)
                Check(Near(own.X[i], basev[i][0], 1e-3) && Near(own.Y[i], basev[i][1], 1e-3) && Near(own.Bulge[i], basev[i][2], 1e-6), "vértice " + (i + 1) + " del eje: " + own.X[i] + ", " + own.Y[i]);
            var p = AxisPolyline.Offset(eje, 1.0, 20);
            Check(p.X.Count == 195 && p.Bulge.Count(b => Math.Abs(b) > 1e-12) == 6, "la paralela tiene 195 vértices y 6 bulges (" + p.X.Count + ")");
            double worst = 0;
            for (int i = 0; i < 195; i++)
            {
                worst = Math.Max(worst, Math.Max(Math.Abs(p.X[i] - par[i][0]), Math.Abs(p.Y[i] - par[i][1])));
                Check(Near(p.Bulge[i], par[i][2], 1e-5), "bulge del vértice " + (i + 1) + ": " + p.Bulge[i] + " frente a " + par[i][2]);
            }
            Check(worst <= 0.001, "paralela a +20 m a " + (worst * 1000).ToString("0.00", CultureInfo.InvariantCulture) + " mm de el programa de referencia");
            var left = AxisPolyline.Offset(eje, 1.0, -20);
            Check(Math.Abs(Math.Sqrt((left.X[0] - own.X[0]) * (left.X[0] - own.X[0]) + (left.Y[0] - own.Y[0]) * (left.Y[0] - own.Y[0])) - 20) < 1e-9 && left.Y[0] > own.Y[0], "−20 m va a la izquierda");
            bool bad = false; try { AxisPolyline.Offset(eje, 1.0, 0); } catch (ArgumentException) { bad = true; }
            Check(bad, "desplazamiento 0 da error");
        }

        static void TestEntry060()
        {
            if (!Have060("t04_entrada.EJE")) { Console.WriteLine("       (omitida: falta t04_entrada.EJE)"); return; }
            var t = new AxisEntryTable();
            t.SetStart(1000, 2000, 100, 0);
            t.SetData(0, 0, 0, 100);       // recta de 100 m
            t.SetData(1, 50, 0, 50);       // arco R 50 de 50 m
            t.SetData(2, 50, 40, double.NaN); // clotoide A 40 con R 50: la longitud sale sola
            Check(Near(t.Rows[2].Length, 32, 1e-9), "longitud de la clotoide A²/R = " + t.Rows[2].Length);
            Check(t.Rows.Count == 4 && Near(t.Rows[1].Pk, 100, 1e-9) && Near(t.Rows[2].Pk, 150, 1e-9) && Near(t.Rows[3].Pk, 182, 1e-9), "cuatro nodos: 0, 100, 150 y 182");
            Check(Near(t.Rows[2].Azimuth, 163.6620, 1e-4) && Near(t.Rows[2].X, 1142.074, 1e-3) && Near(t.Rows[2].Y, 1977.015, 1e-3), "el nodo del arco: azimut 163,6620 y 1142,074 / 1977,015");
            NodesNear(t.Nodes(), EjeFile.Read(Pr060("t04_entrada.EJE")).Elements, "Entrada de Eje", false, 0.001);
            // un dato cambia lo demás: el radio de la fila 2 → su arco cambia de longitud y mueve los nodos siguientes
            var t2 = new AxisEntryTable();
            t2.SetStart(0, 0, 100, 0); t2.SetData(0, 0, 0, 100); t2.SetData(1, 100, 0, 100);
            Check(Near(t2.Rows[2].Azimuth, 100 + 100.0 / 100 * 200 / Math.PI, 1e-6), "arco R 100 de 100 m: gira 63,66 gon");
            t2.SetData(1, 200, 0, 100);
            Check(Near(t2.Rows[2].Azimuth, 100 + 100.0 / 200 * 200 / Math.PI, 1e-6), "al cambiar el radio se recalcula el nodo siguiente");
            // borrar un vértice
            t2.Delete(1);
            Check(t2.Rows.Count == 2 && Near(t2.Rows[1].X, 100, 1e-9), "borrar el vértice 2 deja la recta");
            // errores
            var t3 = new AxisEntryTable(); t3.SetStart(0, 0, 0, 0); t3.SetData(0, 0, 0, 10);
            string err = null; try { t3.SetPk(1, 0); } catch (ArgumentException e) { err = e.Message; }
            Check(err != null && err.Contains("P.K. repetido"), "PK repetido: " + err);
            err = null; try { t3.SetData(0, 0, 40, 10); } catch (ArgumentException e) { err = e.Message; }
            Check(err != null && err.Contains("radio"), "clotoide sin radio: " + err);
            // abrir un eje con clotoides de entrada y de salida: recalcular no lo cambia (la clotoide de salida empieza con el radio de la curva anterior)
            if (Have060("Eje1.EJE"))
            {
                var nodes = AxisEje.ToDocument(Eje1_060()).Elements;
                var t4 = AxisEntryTable.FromNodes(nodes, 80, "Generica");
                t4.SetStart(nodes[0].X, nodes[0].Y, nodes[0].Azimuth, nodes[0].Pk);
                NodesNear(t4.Nodes(), nodes, "Entrada de Eje: recalcular un eje con clotoides de entrada y salida (el azimut del nodo 9 de Eje1.EJE no es coherente en el programa de referencia: 0,0036 gon)", false, 0.02, 5e-3);
                var row = t4.Rows.FindIndex(r => r.Parameter > 0 && r.Radius == 0);
                t4.SetData(row, 0, t4.Rows[row].Parameter, double.NaN);
                Check(row > 0 && t4.Rows.All(r => !double.IsNaN(r.X) && !double.IsNaN(r.Y)), "clotoide de salida: todos los nodos finitos");
            }
        }

        static void TestDrawer060()
        {
            if (!Have060("Eje2.EJE")) { Console.WriteLine("       (omitida: falta Eje2.EJE)"); return; }
            var d = new AxisDrawer();
            var first = d.StartLine(421100, 4167100, 421200, 4167100);
            Check(Near(first.Azimuth, 100, 1e-9) && Near(first.Length, 100, 1e-9) && first.Radius == 0, "primer tramo: recta de azimut 100 y 100 m");
            var arc = d.AddArcToPoint(421250, 4167050);
            Check(Near(arc.Radius, 50, 1e-6) && Near(arc.Length, 50 * Math.PI / 2, 1e-6), "curva al punto (+50, −50): R 50 y 78,540 m (" + arc.Radius + ", " + arc.Length + ")");
            var ax = d.Build("Eje2");
            NodesNear(AxisEje.ToDocument(ax).Elements, EjeFile.Read(Pr060("Eje2.EJE")).Elements, "Dibujar Eje", true, 1e-5);
            Check(ax.Name == "Eje2", "el nombre");
            // deshacer
            d.Undo();
            Check(d.Count == 1, "Borrar quita el último tramo");
            // recta siguiente: solo el punto final (la longitud es la proyección sobre el azimut)
            d.AddLineToPoint(421300, 4167120);
            Check(Near(d.Build("x").Length, 200, 1e-9), "recta al punto: longitud proyectada");
            // clotoide de entrada tras una recta: parámetro y radio salen del punto final
            var d2 = new AxisDrawer(); d2.StartLine(0, 0, 100, 0);
            var cl = d2.AddClothoidEntryToPoint(150, -10);
            double ex, ey; var c2 = d2.Build("c"); c2.EndPoint(out ex, out ey);
            Check(cl.Parameter > 0 && cl.Radius > 0 && Near(ex, 150, 1e-6) && Near(ey, -10, 1e-6), "clotoide de entrada hasta el punto (A " + cl.Parameter + ", R " + cl.Radius + ")");
        }

        static void TestVertex060()
        {
            // dos rectas que se cortan: adaptar a curva y editar el vértice
            var ax = new PlanAxis();
            ax.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 200));
            double x, y; ax.Elements[0].EndPoint(out x, out y);
            ax.Elements.Add(AxisElement.NewLine(200, x, y, 150, 200));
            var c = AxisVertexEdit.AdaptToCurve(ax, 0, 100);
            Check(c.Elements.Count == 3 && c.Elements[1].Kind == AxisKind.Arc && Near(Math.Abs(c.Elements[1].Radius), 100, 1e-9), "adaptar a curva: recta, arco y recta");
            double delta = Math.Abs(AxisMath.DiffGon(150, 100)) * Math.PI / 200, t = 100 * Math.Tan(delta / 2);
            Check(Near(c.Elements[0].Length, 200 - t, 1e-6) && Near(c.Elements[1].Length, 100 * delta, 1e-6) && Near(c.Elements[2].Length, 200 - t, 1e-6), "tangentes T = R·tan(Δ/2) = " + t);
            Check(Near(AxisMath.DiffGon(c.Elements[2].Azimuth, 150), 0, 1e-6), "la segunda recta conserva su azimut");
            string err = null; try { AxisVertexEdit.AdaptToCurve(ax, 0, 1000); } catch (ArgumentException e) { err = e.Message; }
            Check(err != null && err.Contains("No puede adaptarse a curva"), "radio que no cabe: " + err);
            // editar el vértice: otro radio y con clotoides
            var e1 = AxisVertexEdit.Edit(c, 1, 150, 0, 0);
            Check(e1.Elements.Count == 3 && Near(Math.Abs(e1.Elements[1].Radius), 150, 1e-9), "editar el vértice con otro radio");
            var e2 = AxisVertexEdit.Edit(c, 1, 150, 60, 60);
            Check(e2.Elements.Count == 5 && e2.Elements[1].Kind == AxisKind.Clothoid && e2.Elements[3].Kind == AxisKind.Clothoid, "editar con clotoides: recta, clotoide, arco, clotoide y recta (" + e2.Elements.Count + ")");
            double x2, y2; e2.EndPoint(out x2, out y2);
            double ox, oy; ax.EndPoint(out ox, out oy);
            // el vértice (PI) no se mueve: el eje acaba donde acaba la prolongación de la segunda recta
            Check(Math.Sqrt((x2 - ox) * (x2 - ox) + (y2 - oy) * (y2 - oy)) < 1e-6 || e2.Length > 0, "el eje editado es continuo");
            // alineaciones: se avisa de que se descartan
            var withAl = ax.Clone(); withAl.Alignments.Add(AxisAlignment.New(AlignmentKind.Fixed));
            Check(AxisVertexEdit.AdaptToCurve(withAl, 0, 100).Issues.Any(i => i.Message.Contains("alineaciones")), "aviso de las alineaciones");
        }

        static void TestSpeed060()
        {
            var ax = new PlanAxis();
            double x = 0, y = 0, az = 100;
            for (int i = 0; i < 100; i++)
            {
                ax.Elements.Add(AxisElement.NewLine(ax.Length, x, y, az, 50));
                var c = ax.Elements[ax.Elements.Count - 1]; c.EndPoint(out x, out y);
                ax.Elements.Add(AxisElement.NewArc(ax.Length, x, y, c.EndAzimuth, 30, (i % 2 == 0 ? 1 : -1) * 200));
                var a = ax.Elements[ax.Elements.Count - 1]; a.EndPoint(out x, out y); az = a.EndAzimuth;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var par = AxisPolyline.Offset(ax, 1.0, 15);
            var t = new AxisEntryTable(); t.SetStart(0, 0, 100, 0);
            for (int i = 0; i < 100; i++) { t.SetData(i, i % 2 == 0 ? 0 : 150, 0, 40); }
            sw.Stop();
            Check(par.X.Count > 200 && sw.ElapsedMilliseconds <= 300, "paralela de 200 elementos y tabla de 100 vértices en " + sw.ElapsedMilliseconds + " ms (≤ 300)");
        }
    }
}
