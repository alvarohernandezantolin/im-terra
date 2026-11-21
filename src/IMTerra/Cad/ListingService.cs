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
        /// <summary>Dibuja el listado con su origen en <paramref name="origin"/>; devuelve el número de tablas creadas.</summary>
        public static int DrawTables(Transaction tr, Database db, ListingTable listing, ListingOptions o, Point3d origin)
        {
            var blocks = ListingSplit.Blocks(listing, o.LinesPerTable);
            var ms = CadUtil.ModelSpace(tr, db);
            string layer = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(o.Layer) ? "ITCP-LISTADOS" : o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 7);
            double h = o.TextHeight > 0 ? o.TextHeight : 2.5;
            double x = origin.X;
            foreach (var block in blocks)
            {
                double width = DrawNativeTable(tr, db, ms, block, o, layer, new Point3d(x, origin.Y, origin.Z), h);
                x += width + 2 * h;
            }
            return blocks.Count;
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
