using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del dibujo de transversales (spec 034b). Oráculos: volcados CSV de el programa de referencia en <c>_pruebas\transversales_034b</c> (formato de <c>vuelca2.lsp</c>).</summary>
    static partial class Program
    {
        static string T034b(string file) { return Pruebas25(Path.Combine("transversales_034b", file)); }

        static XYZ CsvPt(string s)
        {
            var p = s.Split(',');
            return new XYZ(double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture), p.Length > 2 && p[2].Length > 0 ? double.Parse(p[2], CultureInfo.InvariantCulture) : 0);
        }

        static double CsvD(string s) { return s.Length == 0 ? 0 : double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Carga un volcado de <c>vuelca2.lsp</c> como <see cref="DrawPlan"/> (T0.2).</summary>
        static DrawPlan LoadDrawCsv(string path)
        {
            var plan = new DrawPlan();
            foreach (string line in File.ReadAllLines(path, Encoding.GetEncoding(1252)))
            {
                if (line.Length == 0) continue;
                var f = line.Split(';');
                string type = f[0];
                int color = f.Length > 2 ? (int)CsvD(f[2]) : 256;
                switch (type)
                {
                    case "TEXT":
                        plan.Add(DrawPrim.TextAt(f[1], f[3], CsvPt(f[4]), CsvPt(f[5]), CsvD(f[6]), CsvD(f[7]), (int)CsvD(f[8]), (int)CsvD(f[9]), f.Length > 10 ? f[10] : "", color));
                        break;
                    case "LINE": plan.Add(DrawPrim.Line(f[1], CsvPt(f[3]), CsvPt(f[4]), color)); break;
                    case "CIRCLE": plan.Add(DrawPrim.CircleAt(f[1], CsvPt(f[3]), CsvD(f[4]), color)); break;
                    case "POINT": plan.Add(DrawPrim.PointAt(f[1], CsvPt(f[3]), color)); break;
                    case "POLYLINE":
                    case "LWPOLYLINE":
                        plan.Add(DrawPrim.Polyline(f[1], f.Length > 5 && f[5].Length > 0 ? f[5].Split('|').Select(CsvPt) : new XYZ[0], f[4] == "1", color));
                        break;
                    case "INSERT":
                        var ins = DrawPrim.InsertAt(f[1], f[3], CsvPt(f[4]), CsvD(f[5]), CsvD(f[6]), CsvD(f[7]), color);
                        if (f.Length > 8 && f[8].Length > 0)
                            foreach (string a in f[8].Split('|')) { int i = a.IndexOf('='); ins.Attributes.Add(new KeyValuePair<string, string>(a.Substring(0, i), a.Substring(i + 1))); }
                        plan.Add(ins);
                        break;
                }
            }
            return plan;
        }

        /// <summary>T0.2 (RF-1…RF-7): el plan de primitivas y su comparación por tipo y capa.</summary>
        static void TestDrawPlan()
        {
            var a = new DrawPlan();
            a.Add(DrawPrim.Line("L1", new XYZ(0, 0, 0), new XYZ(1, 0, 0)));
            a.Add(DrawPrim.TextAt("T1", "x", new XYZ(0, 0, 0), new XYZ(2, 3, 0), 1.5));
            a.Add(DrawPrim.TextAt("T1", "y", new XYZ(0, 0, 0), new XYZ(2, 3, 0), 1.5));
            var c = a.CountsByKindLayer();
            Check(c["LINE;L1"] == 1 && c["TEXT;T1"] == 2 && c.Count == 2, "recuento por tipo y capa");
            var b = new DrawPlan(); b.Add(DrawPrim.Line("L1", new XYZ(5, 5, 0), new XYZ(6, 5, 0)));
            var d = a.DiffCounts(b);
            Check(d.Count == 1 && d[0] == "TEXT;T1: 2 ≠ 0", "diferencias de recuento: " + string.Join(" | ", d));
            Check(a.DiffCounts(a).Count == 0, "un plan no difiere de sí mismo");
            var t = a.Translated(10, -2);
            Check(t.Items[1].Points[1].X == 12 && t.Items[1].Points[1].Y == 1 && a.Items[1].Points[1].X == 2, "desplazar copia sin tocar el original");
            var e = t.Extents();
            Check(e.MinX == 10 && e.MaxX == 12 && e.MinY == -2 && e.MaxY == 1, "envolvente");
        }

        /// <summary>T0.3/T1.1 (RF-1): propuesta de filas × columnas y longitud de celda (reglas propias, calibradas con los dos oráculos de el programa de referencia).</summary>
        static void TestDrawLayoutRules()
        {
            int r, c;
            CrossLayout.ProposeGrid(194, out r, out c);
            Check(r == 15 && c == 13, "194 perfiles: 15 × 13 como el programa de referencia (" + r + " × " + c + ")");
            CrossLayout.ProposeGrid(1, out r, out c);
            Check(r == 1 && c == 1, "1 perfil: 1 × 1");
            for (int n = 1; n <= 400; n++)
            {
                CrossLayout.ProposeGrid(n, out r, out c);
                Check(r * c >= n && (r - 1) * c < n + c, "caben los " + n + " perfiles y sin filas vacías (" + r + " × " + c + ")");
            }
            if (Pruebas25Dir == null || !File.Exists(T034b("Solera8.TRA"))) return;
            var s8 = TraFile.Read(T034b("Solera8.TRA"));
            Check(Math.Abs(CrossLayout.CellLengthFor(s8, 0, 0) - 22) < 1e-9, "celda de Solera8.TRA: 22 (" + CrossLayout.CellLengthFor(s8, 0, 0) + ")");
            string multi = Pruebas25(Path.Combine("transversales_varias_sup", "Solera2_Solera.TRA"));
            if (File.Exists(multi)) Check(Math.Abs(CrossLayout.CellLengthFor(TraFile.Read(multi), 0, 0) - 66) < 1e-9, "celda de Solera2_Solera.TRA: 66");
        }

        /// <summary>T0.3/T1.1 (RF-1): disposición de Solera8 (4 × 2): celda 22 × 70, paso 26 × 84, orden por columnas, normal e invertido [APP §44.1, §44.3].</summary>
        static void TestDrawLayoutBuild()
        {
            if (Pruebas25Dir == null || !File.Exists(T034b("Solera8.TRA"))) return;
            var doc = TraFile.Read(T034b("Solera8.TRA"));
            var o = new CrossDrawOptions { Rows = 4, Columns = 2 };
            var origin = new XYZ(434.8444, 144, 0);
            var L = CrossLayout.Build(doc, o, origin);
            Check(L.Rows == 4 && L.Columns == 2 && L.Cells.Count == 7, "4 × 2 con 7 perfiles");
            Check(Math.Abs(L.CellLength - 22) < 1e-9 && L.CellHeight == 70 && Math.Abs(L.PitchX - 26) < 1e-9 && L.PitchY == 84, "celda 22 × 70 y paso 26 × 84");
            Check(L.Cells[0].Row == 0 && L.Cells[0].Column == 0 && L.Cells[3].Row == 3 && L.Cells[3].Column == 0 && L.Cells[4].Row == 0 && L.Cells[4].Column == 1, "orden por columnas, de arriba abajo");
            Check(Math.Abs(L.Cells[0].AxisX - 445.8444) < 1e-6 && Math.Abs(L.Cells[4].AxisX - 471.8444) < 1e-6, "ejes en x = 445,8444 y 471,8444 (d05b)");
            Check(Math.Abs(L.Cells[0].Top - L.Cells[1].Top - 84) < 1e-9 && Math.Abs(L.Cells[0].Top - L.Cells[4].Top) < 1e-9, "84 entre filas y la misma altura entre columnas");
            var inv = CrossLayout.Build(doc, new CrossDrawOptions { Rows = 4, Columns = 2, Order = DrawOrder.Inverted }, origin);
            Check(inv.Cells[0].Row == 3 && inv.Cells[3].Row == 0 && inv.Cells[4].Row == 3 && Math.Abs(inv.Cells[3].Top - L.Cells[0].Top) < 1e-9, "invertido: el perfil 1 abajo de su columna (d03b)");
            var auto = CrossLayout.Build(doc, new CrossDrawOptions(), origin);
            Check(auto.Rows * auto.Columns >= 7, "sin filas ni columnas se propone una matriz que cabe");
        }

        /// <summary>T0.2: los volcados de el programa de referencia se cargan con el recuento observado.</summary>
        static void TestDrawOracleLoad()
        {
            if (Pruebas25Dir == null || !File.Exists(T034b("d05b_proyectar_pol.csv"))) return;
            var d05 = LoadDrawCsv(T034b("d05b_proyectar_pol.csv"));
            Check(d05.Count == 1021, "d05b: 1021 entidades (" + d05.Count + ")");
            var def = new DrawPlan(); def.AddRange(d05.Items.Where(p => p.Layer.StartsWith("PERTRAN-", StringComparison.Ordinal)));
            var cd = def.CountsByKindLayer();
            Check(def.Count == 1013 && cd["LINE;PERTRAN-GUITARRA"] == 414 && cd["TEXT;PERTRAN-GUITARRA"] == 415 && cd["POLYLINE;PERTRAN-TERRENO"] == 7, "por defecto (parte PERTRAN-* de d05b): 1013 entidades");
            var terCounts = def.OnLayer("PERTRAN-TERRENO").Select(p => p.Points.Count).OrderBy(x => x).ToList();
            var traCounts = TraFile.Read(T034b("Solera8.TRA")).Profiles.Select(p => p.Points.Count).OrderBy(x => x).ToList();
            Check(terCounts.SequenceEqual(traCounts), "las 7 polilíneas de terreno tienen los vértices de los 7 perfiles del .TRA: " + string.Join(",", terCounts) + " / " + string.Join(",", traCounts));
            var titulo = def.OfKind(DrawKind.Text).First(p => p.Layer == "PERTRAN-TEXTO" && p.Text.StartsWith("ESCALA"));
            Check(titulo.Text == "ESCALA 1:1000" && titulo.Height == 1.5 && titulo.HJust == 2, "texto con alineación y altura");
            Check(d05.OfKind(DrawKind.Insert).Count(p => p.BlockName == "Alz-Arbol1") == 7, "7 inserciones del bloque proyectado");
            Check(LoadDrawCsv(T034b("d01b_defecto.csv")).Count == 243 && LoadDrawCsv(T034b("d02b_perfil_marcas.csv")).Count == 1661 && LoadDrawCsv(T034b("d03b_rejilla_invertido_agrupado.csv")).Count == 1682 && LoadDrawCsv(T034b("d04b_planta.csv")).Count == 262, "d01b 243, d02b 1661, d03b 1682, d04b 262");
        }
    }
}
