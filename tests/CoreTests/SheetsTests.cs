using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        // Hojas observadas en el programa de referencia (Funciones_probadas §36): ventana 0,0-5000,5000, DIN-A0 1188x840, escala 1000, redondeo 100.
        static readonly double[][] SheetOracle =
        {
            new[] { 2376.0, 4200 }, new[] { 2376.0, 3360 }, new[] { 2376.0, 2520 }, new[] { 3564.0, 2520 }, new[] { 1188.0, 1680 },
            new[] { 2376.0, 1680 }, new[] { 1188.0, 840 }, new[] { 2376.0, 840 }, new[] { 0.0, 0 }, new[] { 2376.0, 0 },
        };

        static List<Sheet> OracleSheets(SheetGrid g)
        {
            var l = new List<Sheet>();
            foreach (var o in SheetOracle)
            {
                var s = g.Sheets.FirstOrDefault(x => Near(x.X0, o[0], 1e-6) && Near(x.Y0, o[1], 1e-6));
                Check(s != null, "la hoja (" + o[0] + ", " + o[1] + ") está en la matriz");
                l.Add(s);
            }
            return l;
        }

        static string Order(SheetGrid g, NumberingSense sense, string prefix)
        {
            var sheets = OracleSheets(g);
            var nums = SheetNumbering.Number(sheets, sense);
            return string.Join(" ", sheets.OrderBy(s => nums[s.Index]).Select(s => SheetNumbering.Label(prefix, nums[s.Index]) + "@" + s.X0 + "," + s.Y0));
        }

        /// <summary>Spec 029a, RF-1 y RF-2: matriz, estimación y numeración frente a lo observado en el programa de referencia (§36).</summary>
        static void TestSheetGrid()
        {
            var g = SheetGrid.Create(0, 0, 5000, 5000, 1188, 840, 1000, 100);
            Check(Near(g.SheetWidth, 1188, 1e-9) && Near(g.SheetHeight, 840, 1e-9), "dimensión efectiva = parámetro × escala / 1000");
            Check(Near(g.OriginX, 0, 1e-9) && Near(g.OriginY, 0, 1e-9), "origen redondeado (0,0)");
            int er, ec; SheetGrid.Estimate(0, 0, 5000, 5000, 1188, 840, 1000, out er, out ec);
            Check(er == 6 && ec == 4, "estimación de el programa de referencia: 6 filas y 4 columnas (24 hojas), obtuve " + er + " × " + ec);
            SheetGrid.Estimate(0, 0, 2400, 1700, 1188, 840, 1000, out er, out ec);
            Check(er == 2 && ec == 2, "ventana de 2400 × 1700: 2 × 2");
            Check(g.Rows == 6 && g.Cols == 5 && g.Sheets.Count == 30, "la matriz cubre la ventana entera (6 × 5)");
            var s0 = g.Sheets.First(s => s.Col == 3 && s.Row == 3);
            Check(Near(s0.X0, 3564, 1e-9) && Near(s0.Y0, 2520, 1e-9) && Near(s0.X1, 4752, 1e-9) && Near(s0.Y1, 3360, 1e-9), "esquinas de la hoja (col 3, fila 3)");
            var t = s0.LabelPoint();
            Check(Near(t.X, 3564 + 0.4 * 1188, 1e-9) && Near(t.Y, 2520 + 0.4 * 840, 1e-9), "texto en (x0 + 0,4·ancho, y0 + 0,4·alto): 4039,2 y 2856");
            Check(Near(SheetGrid.TextHeight(10, 1000), 10, 1e-12) && Near(SheetGrid.TextHeight(10, 500), 5, 1e-12), "altura del texto = alt. texto × escala / 1000");

            // origen redondeado al múltiplo (hacia abajo, para cubrir la ventana) y ventana en cualquier orden
            var r = SheetGrid.Create(130, 170, -40, -90, 1188, 840, 1000, 100);
            Check(Near(r.OriginX, -100, 1e-9) && Near(r.OriginY, -100, 1e-9), "ventana invertida y origen redondeado a 100 hacia abajo: " + r.OriginX + "," + r.OriginY);
            var one = SheetGrid.Create(10, 10, 500, 500, 1188, 840, 1000, 100);
            Check(one.Sheets.Count == 1, "ventana pequeña: una sola hoja");
            Check(Near(SheetGrid.Create(0, 0, 100, 100, 1188, 840, 1000, 0).OriginX, 0, 1e-9), "redondeo 0: origen exacto");
            bool bad = false; try { SheetGrid.Create(0, 0, 100, 100, 0, 840, 1000, 100); } catch (ArgumentException) { bad = true; }
            Check(bad, "anchura nula: error");

            // numeración: los tres sentidos observados (h = Sup izq→derecha, hk = Sup izq→abajo, m = Inf izq→arriba)
            Check(Order(g, NumberingSense.SupIzqDcha, "h") == "h01@2376,4200 h02@2376,3360 h03@2376,2520 h04@3564,2520 h05@1188,1680 h06@2376,1680 h07@1188,840 h08@2376,840 h09@0,0 h10@2376,0", "numeración Sup izq → derecha: " + Order(g, NumberingSense.SupIzqDcha, "h"));
            Check(Order(g, NumberingSense.SupIzqAbajo, "hk") == "hk01@0,0 hk02@1188,1680 hk03@1188,840 hk04@2376,4200 hk05@2376,3360 hk06@2376,2520 hk07@2376,1680 hk08@2376,840 hk09@2376,0 hk10@3564,2520", "numeración Sup izq → abajo: " + Order(g, NumberingSense.SupIzqAbajo, "hk"));
            Check(Order(g, NumberingSense.InfIzqArriba, "m") == "m01@0,0 m02@2376,0 m03@1188,840 m04@2376,840 m05@1188,1680 m06@2376,1680 m07@2376,2520 m08@3564,2520 m09@2376,3360 m10@2376,4200", "numeración Inf izq → arriba: " + Order(g, NumberingSense.InfIzqArriba, "m"));
            Check(SheetNumbering.Label("h", 7) == "h07" && SheetNumbering.Label("h", 123) == "h123" && SheetNumbering.Label("", 5) == "05", "etiqueta: al menos 2 cifras");
            Check(SheetNumbering.Number(new List<Sheet>(), NumberingSense.SupIzqDcha).Count == 0, "sin hojas: sin números");

            // reconstruir la matriz desde los marcos de un esquema (T5): celdas presentes y vacías
            var frames = OracleSheets(g);
            Dictionary<int, int> present;
            var rg = SheetGrid.FromFrames(frames, out present);
            Check(Near(rg.SheetWidth, 1188, 1e-9) && Near(rg.SheetHeight, 840, 1e-9) && Near(rg.OriginX, 0, 1e-9) && Near(rg.OriginY, 0, 1e-9), "matriz reconstruida: tamaño y origen");
            Check(rg.Cols == 4 && rg.Rows == 6 && rg.Sheets.Count == 24 && present.Count == 10, "matriz reconstruida: 6 × 4 con 10 hojas presentes");
            var cell = rg.Sheets.First(s => Near(s.X0, 2376, 1e-9) && Near(s.Y0, 840, 1e-9));
            Check(present.ContainsKey(cell.Index) && Near(frames[present[cell.Index]].Y0, 840, 1e-9), "la celda (2376, 840) corresponde a su marco");
            Check(!present.ContainsKey(rg.Sheets.First(s => Near(s.X0, 0, 1e-9) && Near(s.Y0, 840, 1e-9)).Index), "la celda (0, 840) no tiene marco");
        }
    }
}
