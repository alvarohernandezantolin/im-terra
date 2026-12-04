using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Dibuja un listado como tabla en el dibujo (spec 009, RF-6): una entidad de tabla nativa del CAD por bloque de
    /// <see cref="ListingOptions.LinesPerTable"/> filas, con título, cabecera y datos (como la «Tabla de Puntos» de el programa de referencia: una fila
    /// de título, una de cabecera y las filas de datos), en la capa elegida y una junto a otra. El contenido sale ya formateado
    /// de <see cref="ListingTable.Format"/>, de modo que coincide con el CSV y el listado de texto.
    /// </summary>
    public static class ListingService
    {
        /// <summary>
        /// Dibuja el listado con su origen en <paramref name="origin"/>; devuelve el número de tablas creadas.
        /// <paramref name="fallback"/> indica que se usó el respaldo de textos y líneas (RF-7): si el CAD no puede crear la tabla
        /// nativa, o la variable de entorno de prueba <c>ITCP_SIN_TABLA</c> está definida, el mismo contenido y el mismo reparto
        /// se dibujan con líneas y textos, y se avisa una sola vez.
        /// </summary>
        public static int DrawTables(Transaction tr, Database db, ListingTable listing, ListingOptions o, Point3d origin, out bool fallback)
        {
            return DrawTables(tr, db, listing, o, origin, false, out fallback);
        }

        /// <summary>Como el anterior; con <paramref name="textsAndLines"/> se dibuja directamente con textos y líneas, sin avisar (spec 055, P-1).</summary>
        public static int DrawTables(Transaction tr, Database db, ListingTable listing, ListingOptions o, Point3d origin, bool textsAndLines, out bool fallback)
        {
            var blocks = ListingSplit.Blocks(listing, o.LinesPerTable);
            var ms = CadUtil.ModelSpace(tr, db);
            string layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(o.Layer) ? "ITCP-LISTADOS" : o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 7);
            double h = o.TextHeight > 0 ? o.TextHeight : 2.5;
            double x = origin.X;
            fallback = textsAndLines || Environment.GetEnvironmentVariable("ITCP_SIN_TABLA") != null;
            bool warn = !textsAndLines;
            string why = fallback ? "variable ITCP_SIN_TABLA" : null;
            foreach (var block in blocks)
            {
                var pos = new Point3d(x, origin.Y, origin.Z);
                double width = 0;
                if (!fallback)
                {
                    try { width = DrawNativeTable(tr, db, ms, block, o, layer, pos, h); }
                    catch (System.Exception ex) { fallback = true; why = ex.Message; }
                }
                if (fallback) width = DrawFallback(tr, db, ms, block, o, layer, pos, h);
                x += width + 2 * h;
            }
            if (fallback && warn) CadUtil.Msg("IM-Terra: no se pudo crear la tabla nativa (" + why + "); el listado se dibuja con textos y líneas.");
            return blocks.Count;
        }

        /// <summary>
        /// Respaldo: la misma tabla con líneas (retícula) y textos de una línea, con el mismo reparto, anchos, alineación y altura.
        /// Devuelve el ancho de la tabla.
        /// </summary>
        static double DrawFallback(Transaction tr, Database db, BlockTableRecord ms, ListingTable block, ListingOptions o, string layer, Point3d pos, double h)
        {
            var cells = block.Format(o.DecimalComma);
            int cols = block.Columns.Count;
            int rows = cells.Length + 2;
            double charW = h * 0.9, margin = h * 0.8, rowH = h * 2;
            var w = new double[cols];
            double total = 0;
            for (int c = 0; c < cols; c++)
            {
                int len = (block.Columns[c].Header ?? "").Length;
                foreach (var row in cells) len = Math.Max(len, row[c].Length);
                w[c] = len * charW + 2 * margin;
                total += w[c];
            }
            double titleW = (block.Title ?? "").Length * charW + 2 * margin;
            if (titleW > total) { w[cols - 1] += titleW - total; total = titleW; }
            var xs = new double[cols + 1];
            xs[0] = pos.X;
            for (int c = 0; c < cols; c++) xs[c + 1] = xs[c] + w[c];
            double bottom = pos.Y - rows * rowH;

            // Retícula: horizontales de todas las filas y verticales (las interiores no cruzan la fila del título)
            for (int r = 0; r <= rows; r++)
                CadUtil.Add(tr, ms, new Line(new Point3d(xs[0], pos.Y - r * rowH, pos.Z), new Point3d(xs[cols], pos.Y - r * rowH, pos.Z)) { Layer = layer });
            for (int c = 0; c <= cols; c++)
            {
                double top = (c == 0 || c == cols) ? pos.Y : pos.Y - rowH;
                CadUtil.Add(tr, ms, new Line(new Point3d(xs[c], top, pos.Z), new Point3d(xs[c], bottom, pos.Z)) { Layer = layer });
            }

            // Textos: título centrado y, por columna, cabecera y celdas a la izquierda o a la derecha
            AddText(tr, db, ms, block.Title ?? "", (xs[0] + xs[cols]) / 2, pos.Y - rowH / 2, pos.Z, h, layer, TextHorizontalMode.TextCenter);
            for (int c = 0; c < cols; c++)
            {
                bool right = block.Columns[c].Align == ListingAlign.Right;
                double tx = right ? xs[c + 1] - margin : xs[c] + margin;
                var mode = right ? TextHorizontalMode.TextRight : TextHorizontalMode.TextLeft;
                AddText(tr, db, ms, block.Columns[c].Header ?? "", tx, pos.Y - 1.5 * rowH, pos.Z, h, layer, mode);
                for (int r = 0; r < cells.Length; r++)
                    if (cells[r][c].Length > 0)
                        AddText(tr, db, ms, cells[r][c], tx, pos.Y - (r + 2.5) * rowH, pos.Z, h, layer, mode);
            }
            return total;
        }

        static void AddText(Transaction tr, Database db, BlockTableRecord ms, string text, double x, double y, double z, double h, string layer, TextHorizontalMode mode)
        {
            var t = new DBText { TextString = text, Height = h, Layer = layer, Position = new Point3d(x, y, z) };
            t.HorizontalMode = mode;
            t.VerticalMode = TextVerticalMode.TextVerticalMid;
            t.AlignmentPoint = new Point3d(x, y, z);
            CadUtil.Add(tr, ms, t);
            t.AdjustAlignment(db);
        }

        /// <summary>Una tabla nativa; devuelve su ancho.</summary>
        static double DrawNativeTable(Transaction tr, Database db, BlockTableRecord ms, ListingTable block, ListingOptions o, string layer, Point3d pos, double h)
        {
            var cells = block.Format(o.DecimalComma);
            int cols = block.Columns.Count;
            int rows = cells.Length;

            var t = new Table();
            t.SetDatabaseDefaults(db);
            ObjectId style = FindStyle(tr, db, o.TableStyle);
            if (!style.IsNull) t.TableStyle = style;
            t.Position = pos;
            t.Layer = layer;
            t.SetSize(rows + 2, cols);

            // Anchos: el texto más largo de cada columna (cabecera incluida) y un margen; el título no puede ser más ancho que la tabla
            double charW = h * 0.9, margin = h * 0.8;
            var widths = new double[cols];
            double total = 0;
            for (int c = 0; c < cols; c++)
            {
                int len = (block.Columns[c].Header ?? "").Length;
                foreach (var row in cells) len = Math.Max(len, row[c].Length);
                widths[c] = len * charW + 2 * margin;
                total += widths[c];
            }
            double titleW = (block.Title ?? "").Length * charW + 2 * margin;
            if (titleW > total) { widths[cols - 1] += titleW - total; total = titleW; }
            for (int c = 0; c < cols; c++) t.SetColumnWidth(c, widths[c]);
            t.SetRowHeight(h * 2);

            if (cols > 1) t.MergeCells(CellRange.Create(t, 0, 0, 0, cols - 1));
            t.SetTextString(0, 0, 0, block.Title ?? "");
            t.SetAlignment(0, 0, CellAlignment.MiddleCenter);
            for (int c = 0; c < cols; c++)
            {
                var al = block.Columns[c].Align == ListingAlign.Right ? CellAlignment.MiddleRight : CellAlignment.MiddleLeft;
                t.SetTextString(1, c, 0, block.Columns[c].Header ?? "");
                t.SetAlignment(1, c, al);
                for (int r = 0; r < rows; r++)
                {
                    t.SetTextString(r + 2, c, 0, cells[r][c]);
                    t.SetAlignment(r + 2, c, al);
                }
            }
            if (o.TextHeight > 0)
                for (int r = 0; r < rows + 2; r++)
                    for (int c = 0; c < cols; c++)
                        t.SetTextHeight(r, c, 0, h);

            t.GenerateLayout();
            CadUtil.Add(tr, ms, t);
            return total;
        }

        static ObjectId FindStyle(Transaction tr, Database db, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return ObjectId.Null;
            var dict = (DBDictionary)tr.GetObject(db.TableStyleDictionaryId, OpenMode.ForRead);
            return dict.Contains(name) ? dict.GetAt(name) : ObjectId.Null;
        }
    }
}
