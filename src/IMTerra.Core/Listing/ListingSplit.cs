using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Reparto de un listado en bloques de N líneas (spec 009, RF-6 y RF-7).</summary>
    public static class ListingSplit
    {
        /// <summary>Líneas por tabla para repartir <paramref name="rows"/> filas en <paramref name="tables"/> tablas (spec 055, RF-6).</summary>
        public static int LinesFor(int rows, int tables)
        {
            if (rows <= 0) return 0;
            if (tables <= 0) return rows;
            return (rows + tables - 1) / tables;
        }

        /// <summary>Tablas necesarias para <paramref name="rows"/> filas de <paramref name="lines"/> líneas (al menos una).</summary>
        public static int TablesFor(int rows, int lines)
        {
            if (rows <= 0 || lines <= 0) return 1;
            return (rows + lines - 1) / lines;
        }

        /// <summary>
        /// Bloques de como máximo <paramref name="linesPerBlock"/> filas, cada uno con el título y las columnas del original.
        /// Con 0 filas o con N ≤ 0 sale un solo bloque (con todo, o vacío).
        /// </summary>
        public static IList<ListingTable> Blocks(ListingTable table, int linesPerBlock)
        {
            var res = new List<ListingTable>();
            int n = linesPerBlock <= 0 ? Math.Max(1, table.Rows.Count) : linesPerBlock;
            int count = table.Rows.Count == 0 ? 1 : (table.Rows.Count + n - 1) / n;
            for (int b = 0; b < count; b++)
            {
                var block = new ListingTable(table.Title);
                block.Columns.AddRange(table.Columns);
                int from = b * n, to = Math.Min(table.Rows.Count, from + n);
                for (int i = from; i < to; i++) block.Rows.Add(table.Rows[i]);
                res.Add(block);
            }
            return res;
        }
    }
}
