using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static ListingTable OneColumn(int decimals)
        {
            var t = new ListingTable("T");
            t.Columns.Add(new ListingColumn("V", ListingAlign.Right, decimals));
            return t;
        }

        static string Fmt(int decimals, object v, bool comma = false)
        {
            var t = OneColumn(decimals);
            t.AddRow(v);
            var f = t.Format(comma);
            return f.Length == 1 && f[0].Length == 1 ? f[0][0] : "<<sin celda>>";
        }

        /// <summary>Spec 009, RF-10: una sola regla de formato de números para todas las salidas del listado.</summary>
        static void TestListingFormat()
        {
            Check(Fmt(3, 257.836) == "257.836", "257.836: " + Fmt(3, 257.836));
            Check(Fmt(3, 46.57) == "46.570", "46.57 a 3 decimales: " + Fmt(3, 46.57));
            Check(Fmt(3, 100.0) == "100.000", "100 a 3 decimales");
            Check(Fmt(3, 1234567.891) == "1234567.891", "valor grande");
            Check(Fmt(0, 2.5) == "3" && Fmt(0, -2.5) == "-3" && Fmt(0, 0.4) == "0", "0 decimales: 2,5 → 3; −2,5 → −3; 0,4 → 0");
            Check(Fmt(8, 1.5) == "1.50000000", "8 decimales: " + Fmt(8, 1.5));
            // Redondeo: la mitad se aleja del cero (igual en net46 y net8)
            Check(Fmt(3, 0.0005) == "0.001" && Fmt(3, 0.0015) == "0.002" && Fmt(3, 1.0005) == "1.001", "redondeo de la mitad: " + Fmt(3, 0.0005) + " " + Fmt(3, 0.0015) + " " + Fmt(3, 1.0005));
            Check(Fmt(3, -0.0006) == "-0.001", "−0,0006 → −0.001");
            Check(Fmt(3, -0.0004) == "0.000" && Fmt(3, -1e-12) == "0.000", "nunca «-0.000»: " + Fmt(3, -0.0004));
            // Coma decimal
            Check(Fmt(3, 46.57, true) == "46,570" && Fmt(3, -1.5, true) == "-1,500" && Fmt(0, 7.0, true) == "7", "coma decimal");
            // Vacíos y NaN
            Check(Fmt(3, null) == "" && Fmt(3, double.NaN) == "" && Fmt(3, double.PositiveInfinity) == "" && Fmt(3, "") == "", "vacío, NaN e infinito dan celda vacía");
            // Texto, enteros y números en columna de texto
            Check(Fmt(-1, "Punto Singular,MDT") == "Punto Singular,MDT" && Fmt(3, "LBD") == "LBD", "el texto pasa tal cual");
            Check(Fmt(3, 12) == "12.000" && Fmt(0, 12L) == "12", "enteros con los decimales de la columna");
            Check(Fmt(-1, 3.0) == "3" && Fmt(-1, 2.5) == "2.5", "número en columna sin decimales fijos: " + Fmt(-1, 3.0) + " " + Fmt(-1, 2.5));
            // Varias filas y columnas, y repetibilidad
            var t = new ListingTable("T");
            t.Columns.Add(new ListingColumn("N"));
            t.Columns.Add(new ListingColumn("X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("C"));
            t.AddRow("2", 257.836, "");
            t.AddRow("3", 258.914, "ALB I");
            var f1 = t.Format(false);
            var f2 = t.Format(false);
            Check(f1.Length == 2 && f1[0].Length == 3 && f1[1][2] == "ALB I" && f1[0][1] == "257.836", "dos filas por tres columnas");
            Check(string.Join("|", f1.Select(r => string.Join(";", r))) == string.Join("|", f2.Select(r => string.Join(";", r))), "dos llamadas dan lo mismo");
            Check(t.Format(true)[1][1] == "258,914", "la coma decimal no cambia el texto");
        }

        static ListingTable Numbered(int rows)
        {
            var t = new ListingTable("LISTADO");
            t.Columns.Add(new ListingColumn("N"));
            t.Columns.Add(new ListingColumn("X", ListingAlign.Right, 3));
            for (int i = 1; i <= rows; i++) t.AddRow(i.ToString(), i * 1.5);
            return t;
        }

        /// <summary>Spec 009, RF-6 y RF-7: reparto en bloques de N líneas, con título y columnas en cada bloque.</summary>
        static void TestListingSplit()
        {
            var b0 = ListingSplit.Blocks(Numbered(0), 100);
            Check(b0.Count == 1 && b0[0].Rows.Count == 0 && b0[0].Columns.Count == 2, "0 filas: un bloque vacío con sus columnas (" + b0.Count + ")");
            var b1 = ListingSplit.Blocks(Numbered(1), 100);
            Check(b1.Count == 1 && b1[0].Rows.Count == 1, "1 fila: un bloque");
            var bn = ListingSplit.Blocks(Numbered(100), 100);
            Check(bn.Count == 1 && bn[0].Rows.Count == 100, "N filas: un solo bloque (" + bn.Count + ")");
            var bn1 = ListingSplit.Blocks(Numbered(101), 100);
            Check(bn1.Count == 2 && bn1[0].Rows.Count == 100 && bn1[1].Rows.Count == 1 && (string)bn1[1].Rows[0][0] == "101", "N+1 filas: dos bloques, la última fila sola");
            Check(bn1[1].Title == "LISTADO" && bn1[1].Columns.Count == 2 && bn1[1].Columns[1].Decimals == 3, "cada bloque lleva título y columnas");
            var big = ListingSplit.Blocks(Numbered(10000), 100);
            Check(big.Count == 100 && big.All(b => b.Rows.Count == 100) && (string)big[99].Rows[99][0] == "10000", "10.000 filas en bloques de 100: " + big.Count);
            var odd = ListingSplit.Blocks(Numbered(250), 100);
            Check(odd.Count == 3 && odd[2].Rows.Count == 50, "250 filas: 100, 100 y 50");
            Check(ListingSplit.Blocks(Numbered(7), 0).Count == 1 && ListingSplit.Blocks(Numbered(7), -5)[0].Rows.Count == 7, "N ≤ 0: un solo bloque con todo");
            var all = ListingSplit.Blocks(Numbered(33), 10).SelectMany(b => b.Rows).Select(r => (string)r[0]).ToList();
            Check(all.Count == 33 && all.Select((s, i) => s == (i + 1).ToString()).All(x => x), "el orden se conserva");
        }
    }
}
