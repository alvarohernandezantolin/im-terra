using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 061 (Ejes ▸ acotar y rotular) con los volcados de el programa de referencia (§77 de Funciones_probadas.md): ficheros de
        // ITCP_PRUEBAS25\ejes_061\ (acot_*.txt, curv_*.txt, rotalin_*.txt) y el eje t09b_adaptar_recta.EJE de ejes_060\.

        static string Pr061(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "ejes_061", name); }
        static bool Have061(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr061(n))) && File.Exists(Pr060("t09b_adaptar_recta.EJE")); }
        static PlanAxis T09b061() { var a = AxisEje.Read(Pr060("t09b_adaptar_recta.EJE")); a.Name = "t09b_adaptar_recta"; return a; }

        /// <summary>Una entidad de un volcado de el programa de referencia: tipo, capa, tipo de línea, y los grupos que importan.</summary>
        sealed class DumpEntity
        {
            public string Handle, Type, Layer, LineType, Text;
            public double[] P10 = new double[3], P11 = new double[3];
            public double Height, Rotation;
            public int HAlign, VAlign;
            public bool Used;
            public List<KeyValuePair<string, string>> Attribs = new List<KeyValuePair<string, string>>();
        }

        static readonly Regex DxfPoint = new Regex(@"^\((\d+) (-?\d+(?:\.\d+)?(?:E[-+]?\d+)?) (-?\d+(?:\.\d+)?(?:E[-+]?\d+)?)(?: (-?\d+(?:\.\d+)?(?:E[-+]?\d+)?))?\)$");
        static readonly Regex DxfPair = new Regex(@"^\((\d+) \. (.*)\)$");

        /// <summary>Lee un volcado de <c>entget</c> (una entidad por «== handle tipo»). Los INSERT guardan sus atributos como pares tag/valor.</summary>
        static List<DumpEntity> ReadDump061(string path)
        {
            var res = new List<DumpEntity>(); DumpEntity cur = null; string attVal = null; bool inAttrib = false;
            var inv = CultureInfo.InvariantCulture;
            foreach (var l in File.ReadAllLines(path))
            {
                if (l.StartsWith("== ")) { var p = l.Split(' '); cur = p[1] == "INSERT" ? new DumpEntity { Handle = p[2], Type = "INSERT" } : new DumpEntity { Handle = p[1], Type = p[2] }; res.Add(cur); inAttrib = false; attVal = null; continue; }
                if (l.StartsWith("-- ")) { inAttrib = l.StartsWith("-- ATTRIB"); attVal = null; continue; }
                if (cur == null) continue;
                var mp = DxfPoint.Match(l);
                if (mp.Success)
                {
                    int code = int.Parse(mp.Groups[1].Value);
                    double x = double.Parse(mp.Groups[2].Value, inv), y = double.Parse(mp.Groups[3].Value, inv);
                    double z = mp.Groups[4].Success ? double.Parse(mp.Groups[4].Value, inv) : 0;
                    if (code == 10 && !inAttrib) cur.P10 = new[] { x, y, z };
                    else if (code == 11 && !inAttrib) cur.P11 = new[] { x, y, z };
                    continue;
                }
                var m = DxfPair.Match(l);
                if (!m.Success) continue;
                int c = int.Parse(m.Groups[1].Value); string v = m.Groups[2].Value;
                string unq = v.Length >= 2 && v.StartsWith("\"") && v.EndsWith("\"") ? v.Substring(1, v.Length - 2) : v;
                if (inAttrib)
                {
                    if (c == 1) attVal = unq;
                    else if (c == 2 && attVal != null) { cur.Attribs.Add(new KeyValuePair<string, string>(unq, attVal)); attVal = null; }
                    continue;
                }
                switch (c)
                {
                    case 8: cur.Layer = unq; break;
                    case 6: cur.LineType = unq; break;
                    case 1: cur.Text = unq; break;
                    case 40: cur.Height = double.Parse(unq, inv); break;
                    case 50: cur.Rotation = double.Parse(unq, inv); break;
                    case 72: cur.HAlign = int.Parse(unq); break;
                    case 73: cur.VAlign = int.Parse(unq); break;
                }
            }
            return res;
        }

        static double[] AlignPoint061(DumpEntity t) { return t.HAlign == 0 && t.VAlign == 0 ? t.P10 : t.P11; }

        /// <summary>Compara lo generado con un volcado: cada línea y cada texto del oráculo se empareja con uno propio (extremos / contenido y punto de alineación) a 3 mm.</summary>
        static void CompareDim061(DimResult mine, string dumpFile, string what, string layerOnly = null, double tol = 0.003)
        {
            var oracle = ReadDump061(Pr061(dumpFile)).Where(e => layerOnly == null || e.Layer == layerOnly).ToList();
            var lines = oracle.Where(e => e.Type == "LINE").ToList(); var texts = oracle.Where(e => e.Type == "TEXT").ToList();
            var myLines = mine.Lines.Where(l => layerOnly == null || l.Layer == layerOnly).ToList();
            var myTexts = mine.Texts.Where(t => layerOnly == null || t.Layer == layerOnly).ToList();
            Check(myLines.Count == lines.Count, what + ": " + myLines.Count + " líneas frente a " + lines.Count + " de el programa de referencia");
            Check(myTexts.Count == texts.Count, what + ": " + myTexts.Count + " textos frente a " + texts.Count + " de el programa de referencia");
            var usedL = new bool[myLines.Count]; var usedT = new bool[myTexts.Count];
            int badL = 0, badT = 0; string firstBadL = null, firstBadT = null;
            foreach (var o in lines)
            {
                int found = -1;
                for (int i = 0; i < myLines.Count && found < 0; i++)
                {
                    if (usedL[i]) continue;
                    var m = myLines[i];
                    if (Math.Abs(m.X1 - o.P10[0]) <= tol && Math.Abs(m.Y1 - o.P10[1]) <= tol && Math.Abs(m.X2 - o.P11[0]) <= tol && Math.Abs(m.Y2 - o.P11[1]) <= tol
                        && (o.LineType ?? "") == (m.LineType ?? "")) found = i;
                }
                if (found < 0) { badL++; if (firstBadL == null) firstBadL = "(" + o.P10[0].ToString("0.000", CultureInfo.InvariantCulture) + "," + o.P10[1].ToString("0.000", CultureInfo.InvariantCulture) + ")->(" + o.P11[0].ToString("0.000", CultureInfo.InvariantCulture) + "," + o.P11[1].ToString("0.000", CultureInfo.InvariantCulture) + ") " + o.LineType; } else usedL[found] = true;
            }
            Check(badL == 0, what + ": " + badL + " líneas del oráculo sin pareja, la primera " + firstBadL);
            foreach (var o in texts)
            {
                var p = AlignPoint061(o); int found = -1;
                for (int i = 0; i < myTexts.Count && found < 0; i++)
                {
                    if (usedT[i]) continue;
                    var m = myTexts[i];
                    if (m.Text == o.Text && Math.Abs(m.X - p[0]) <= tol && Math.Abs(m.Y - p[1]) <= tol && m.HAlign == o.HAlign && m.VAlign == o.VAlign
                        && Math.Abs(m.Height - o.Height) <= 1e-9 && Math.Abs(m.Rotation - o.Rotation) <= 1e-3) found = i;
                }
                if (found < 0) { badT++; if (firstBadT == null) firstBadT = "«" + o.Text + "» (" + p[0].ToString("0.000", CultureInfo.InvariantCulture) + "," + p[1].ToString("0.000", CultureInfo.InvariantCulture) + ") j=" + o.HAlign + "/" + o.VAlign + " rot=" + o.Rotation.ToString("0.0000", CultureInfo.InvariantCulture); } else usedT[found] = true;
            }
            Check(badT == 0, what + ": " + badT + " textos del oráculo sin pareja, el primero " + firstBadT);
        }

        static AxisDimOptions Textos061()
        {
            var o = new AxisDimOptions();
            o.Short = new DimMarkOptions(10, 3, 2, DimTextMode.Right);
            o.Long = new DimMarkOptions(100, 7, 15, DimTextMode.Right);
            o.Singular = new DimMarkOptions(0, 7, 30, DimTextMode.Left);
            o.CurveSide = DimCurveSide.Exterior;
            return o;
        }

        static void TestDimFormat061()
        {
            Check(AxisDimFormat.Pk(762.79833166) == " 0+762.798 ", "PK: " + AxisDimFormat.Pk(762.79833166));
            Check(AxisDimFormat.Pk(700) == " 0+700 ", "PK entero");
            Check(AxisDimFormat.Pk(0) == " 0+000 ", "PK cero");
            Check(AxisDimFormat.Pk(37.56197365) == " 0+037.562 ", "PK con ceros a la izquierda: " + AxisDimFormat.Pk(37.56197365));
            Check(AxisDimFormat.Pk(1234.5) == " 1+234.500 ", "PK de más de un km: " + AxisDimFormat.Pk(1234.5));
            Check(AxisDimFormat.Pk(999.9996) == " 1+000 ", "PK que redondea a un km: " + AxisDimFormat.Pk(999.9996));
            Check(AxisDimFormat.Trim3(40) == "40" && AxisDimFormat.Trim3(97.72738811) == "97.727" && AxisDimFormat.Trim3(400) == "400", "R sin ceros finales");
        }

        static void TestUnits061()
        {
            if (!Have061("rotalin_REF_inserts.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_061)"); return; }
            var axis = T09b061();
            var units = AxisUnits.Of(axis);
            Check(units.Count == 4, "t09b: 4 unidades de curva (" + units.Count + ")");
            Check(units[0].Kind == AxisUnitKind.ClothoidCircular && units[1].Kind == AxisUnitKind.Circular && units[2].Kind == AxisUnitKind.Circular && units[3].Kind == AxisUnitKind.CircularClothoid,
                "t09b: tipos de las unidades " + string.Join(",", units.Select(u => u.Kind.ToString())));
            // PI de MOP Chile (NC/EC de V-2 … V-5) y extremos (V-1 y V-6), a 1 mm
            var v = AxisUnits.Vertices(axis);
            double[][] pi = { new[] { 418405.354, 4167131.367 }, new[] { 418787.598, 4167211.272 }, new[] { 418873.156, 4167215.142 }, new[] { 418972.603, 4167189.556 }, new[] { 419018.105, 4167138.147 }, new[] { 419076.165, 4167150.646 } };
            Check(v.Count == 6, "t09b: 6 vértices (" + v.Count + ")");
            for (int i = 0; i < 6; i++) Check(Math.Abs(v[i].X - pi[i][0]) < 0.0015 && Math.Abs(v[i].Y - pi[i][1]) < 0.0015, "t09b: vértice V-" + (i + 1) + " (" + v[i].X.ToString("0.000", CultureInfo.InvariantCulture) + "," + v[i].Y.ToString("0.000", CultureInfo.InvariantCulture) + ")");
            // un eje de solo rectas no tiene unidades
            var straight = new PlanAxis(); straight.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 50));
            Check(AxisUnits.Of(straight).Count == 0 && AxisUnits.Vertices(straight).Count == 2, "eje sin curvas: sin unidades y con 2 vértices");
        }

        static void TestTables061()
        {
            if (!Have061("rotalin_REF_inserts.txt", "rotalin_todos_inserts.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_061)"); return; }
            // t09b: los cuatro cuadros del §77.3 (el primero va en el punto indicado)
            var axis = T09b061();
            double px = 418567.716535433, py = 4167104.96062992;
            var mine = AxisAlignmentTables.Of(axis, px, py);
            var oracle = ReadDump061(Pr061("rotalin_REF_inserts.txt")).Where(e => e.Type == "INSERT").OrderBy(e => Convert.ToInt32(e.Handle, 16)).ToList();
            Check(mine.Count == 4 && oracle.Count == 4, "t09b: 4 cuadros (" + mine.Count + ")");
            // el volcado va en orden inverso de creación: el primero (unidad 1) es el de menor manejador
            for (int i = 0; i < 4; i++)
            {
                var o = oracle[i]; var m = mine[i];
                var oAttr = o.Attribs.ToList();
                string oTitle = oAttr.First(a => a.Key == "T").Value;
                Check(m.Title == oTitle, "cuadro " + (i + 1) + ": título «" + m.Title + "» frente a «" + oTitle + "»");
                var rows = oAttr.Where(a => a.Key != "T").ToList();
                Check(rows.Count == m.Rows.Count * 2, "cuadro " + (i + 1) + ": " + m.Rows.Count + " filas frente a " + rows.Count / 2);
                for (int k = 0; k < m.Rows.Count; k++)
                {
                    Check(rows[2 * k].Value == m.Rows[k].Key, "cuadro " + (i + 1) + ", fila " + (k + 1) + ": etiqueta «" + m.Rows[k].Key + "» frente a «" + rows[2 * k].Value + "»");
                    Check(rows[2 * k + 1].Value == m.Rows[k].Value, "cuadro " + (i + 1) + ", fila " + (k + 1) + ": valor " + m.Rows[k].Value + " frente a " + rows[2 * k + 1].Value);
                }
                Check(m.BlockName == "ITCP_VERTICE" + m.Rows.Count && (o.Handle != null), "cuadro " + (i + 1) + ": bloque " + m.BlockName);
                double dx = m.X - o.P10[0], dy = m.Y - o.P10[1];
                Check(Math.Sqrt(dx * dx + dy * dy) <= 1.0, "cuadro " + (i + 1) + ": posición a " + Math.Sqrt(dx * dx + dy * dy).ToString("0.00", CultureInfo.InvariantCulture) + " m del cuadro de el programa de referencia");
            }
            // geometría del bloque: 6 segmentos y atributos de VERTICE6 (rectángulo de 20 × 15; etiquetas a 0,25 y valores a 19,75)
            var seg = AxisAlignmentTables.BlockSegments(6);
            Check(seg.Count == 6 && Math.Abs(AxisAlignmentTables.BlockHeight(6) - 15) < 1e-9 && Math.Abs(AxisAlignmentTables.BlockHeight(3) - 9) < 1e-9, "bloque: 6 segmentos y alturas 15 y 9");
            var at = AxisAlignmentTables.BlockAttributes(6);
            Check(at.Count == 13 && Math.Abs(at[1].X - 0.25) < 1e-9 && Math.Abs(at[2].X - 19.75) < 1e-9 && Math.Abs(at[12].Y + 14) < 1e-9, "bloque: atributos de VERTICE6");
            // Eje1: los seis cuadros de §77.3 (los de manejador ≥ 6C00 del volcado «todos»)
            var eje1 = Eje1_060();
            var t1 = AxisAlignmentTables.Of(eje1, px, py);
            var o1 = ReadDump061(Pr061("rotalin_todos_inserts.txt")).Where(e => e.Type == "INSERT" && Convert.ToInt32(e.Handle, 16) >= 0x6C00).OrderBy(e => Convert.ToInt32(e.Handle, 16)).ToList();
            Check(t1.Count == 6 && o1.Count == 6, "Eje1: 6 cuadros (" + t1.Count + " frente a " + o1.Count + ")");
            // orden de creación en el programa de referencia: la unidad 1 es la de menor manejador
            for (int i = 0; i < Math.Min(t1.Count, o1.Count); i++)
            {
                var oAttr = o1[i].Attribs.ToList(); var m = t1[i];
                Check(m.Title == oAttr.First(a => a.Key == "T").Value, "Eje1, cuadro " + (i + 1) + ": título «" + m.Title + "»");
                var rows = oAttr.Where(a => a.Key != "T").ToList();
                for (int k = 0; k < Math.Min(m.Rows.Count, rows.Count / 2); k++)
                    Check(rows[2 * k + 1].Value == m.Rows[k].Value, "Eje1, cuadro " + (i + 1) + ", fila " + (k + 1) + ": " + m.Rows[k].Value + " frente a " + rows[2 * k + 1].Value);
            }
        }

        static void TestDimEdge061()
        {
            var straight = new PlanAxis { Name = "Recta" }; straight.Elements.Add(AxisElement.NewLine(0, 100, 200, 50, 1234.5));
            var o = new AxisDimOptions { Intersections = true, UseSpecific = true }; o.SpecificPks.AddRange(new[] { -5.0, 5000.0, 250.0 });
            var r = AxisDimensioning.Build(straight, o);
            Check(r.Lines.All(l => l.LineType == null), "eje recto: sin tangentes de PI");
            Check(r.Texts.Any(t => t.Text == " 0+250 ") && !r.Texts.Any(t => t.Text.Contains("5000") || t.Text.Contains("-")), "PK específicos fuera del eje se ignoran y el interior se marca");
            Check(r.Texts.Any(t => t.Text == " 1+234.500 ") && r.Texts.Count(t => t.Text == "RECTA") == 2, "eje recto: PK final y una sola etiqueta RECTA por extremo");
            // intervalo 0 o sin textos: no falla y no dibuja esas marcas
            var z = new AxisDimOptions(); z.Short.Interval = 0; z.Long.Interval = 0; z.SingularOn = false;
            Check(AxisDimensioning.Build(straight, z).Lines.Count == 0, "intervalos 0 y sin singulares: sin marcas");
            // un eje de 5 km con marcas cada 10 m
            var longAxis = new PlanAxis(); double pk = 0; for (int i = 0; i < 200; i++) { longAxis.Elements.Add(AxisElement.NewLine(pk, i * 25, 0, 100, 25)); pk += 25; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = AxisDimensioning.Build(longAxis, new AxisDimOptions());
            Check(big.Lines.Count > 500 && sw.ElapsedMilliseconds < 300, "eje de 200 elementos: " + big.Lines.Count + " líneas en " + sw.ElapsedMilliseconds + " ms");
        }

        static void TestDiagram061()
        {
            if (!Have061("curv_lineas.txt", "curv_textos.txt", "curv_polilinea_vertices.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_061)"); return; }
            var axis = T09b061();
            Check(Math.Abs(CurvatureDiagram.DefaultPkEnd(axis) - 762.797) < 1e-9, "PK final propuesto " + CurvatureDiagram.DefaultPkEnd(axis));
            var dg = CurvatureDiagram.Build(axis, 0, 762.797, 1000, 3, 418451.811023622, 4167346.22047244, axis.Name);
            var vs = File.ReadAllLines(Pr061("curv_polilinea_vertices.txt")).Where(l => l.Trim().Length > 0).Select(l => l.Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToList();
            Check(dg.Polyline.Count == vs.Count, "diagrama: " + dg.Polyline.Count + " vértices frente a " + vs.Count);
            for (int i = 0; i < Math.Min(vs.Count, dg.Polyline.Count); i++)
                Check(Math.Abs(dg.Polyline[i][0] - vs[i][0]) < 0.0015 && Math.Abs(dg.Polyline[i][1] - vs[i][1]) < 0.0015, "diagrama: vértice " + (i + 1) + " (" + dg.Polyline[i][0].ToString("0.000", CultureInfo.InvariantCulture) + "," + dg.Polyline[i][1].ToString("0.000", CultureInfo.InvariantCulture) + ") frente a (" + vs[i][0] + "," + vs[i][1] + ")");
            var res = new DimResult();
            res.Lines.Add(new DimLine { X1 = dg.BaseX1, Y1 = dg.BaseY1, X2 = dg.BaseX2, Y2 = dg.BaseY2, Layer = CurvatureDiagram.LineLayer, LineType = "Continuous" });
            CompareDim061(res, "curv_lineas.txt", "diagrama: línea base");
            var rt = new DimResult(); rt.Texts.AddRange(dg.Texts);
            CompareDim061(rt, "curv_textos.txt", "diagrama: textos", null, 0.002);
            Check(dg.Name != null && dg.Name.Text == axis.Name && Math.Abs(dg.Name.Height - 6) < 1e-9 && dg.Name.HAlign == 2, "diagrama: nombre del eje a la izquierda del origen, de altura doble");
            bool thrown = false; try { CurvatureDiagram.Build(axis, 100, 50, 1000, 3, 0, 0); } catch (ArgumentException) { thrown = true; }
            Check(thrown, "PK final menor que el inicial se rechaza");
            // un tramo parcial recorta los elementos (PK 450 a 500)
            var part = CurvatureDiagram.Build(axis, 450, 500, 1000, 3, 0, 0);
            Check(part.Polyline.Count == 4 && Math.Abs(part.Polyline[0][0]) < 1e-9 && Math.Abs(part.Polyline[3][0] - 50) < 1e-9, "tramo parcial: 2 elementos recortados");
        }

        static void TestDimension061()
        {
            if (!Have061("acot_defecto_importado.txt", "acot_invertir.txt", "acot_pi.txt", "acot_esc500_nombre.txt", "eje_pk_capa.txt", "acot_textos.txt", "acot_pkesp.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_061)"); return; }
            var axis = T09b061();
            var def = AxisDimensioning.Build(axis, new AxisDimOptions());
            Check(def.Lines.Count == 87 && def.Texts.Count == 38, "acotación por defecto: 87 líneas y 38 textos (" + def.Lines.Count + " y " + def.Texts.Count + ")");
            CompareDim061(def, "acot_defecto_importado.txt", "acotación por defecto");
            CompareDim061(AxisDimensioning.Build(axis, new AxisDimOptions { InvertVertically = true }), "acot_invertir.txt", "invertir verticalmente");
            CompareDim061(AxisDimensioning.Build(axis, new AxisDimOptions { Intersections = true }), "acot_pi.txt", "puntos de intersección");
            var o5 = new AxisDimOptions { Scale = 500, TextHeight = 0.75, AxisName = true };
            var r5 = AxisDimensioning.Build(axis, o5);
            CompareDim061(r5, "acot_esc500_nombre.txt", "escala 500", "EJE-ACOTACION");
            CompareDim061(r5, "eje_pk_capa.txt", "nombre del eje", "EJE_PK");
            CompareDim061(AxisDimensioning.Build(axis, Textos061()), "acot_textos.txt", "textos en las marcas");
            var op = Textos061(); op.UseSpecific = true; op.SpecificPks.AddRange(new[] { 55.0, 275.25, 500.0 });
            CompareDim061(AxisDimensioning.Build(axis, op), "acot_pkesp.txt", "PKs específicos");
        }
    }
}
