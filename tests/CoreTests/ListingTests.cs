using System;
using System.Collections.Generic;
using System.IO;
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
            Check(Fmt(-1, "Punto Singular,REF") == "Punto Singular,REF" && Fmt(3, "LBD") == "LBD", "el texto pasa tal cual");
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

        static ListingTable CsvSample()
        {
            var t = new ListingTable("LISTADO DE PUNTOS");
            t.Columns.Add(new ListingColumn("Nombre"));
            t.Columns.Add(new ListingColumn("Coord. X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Código"));
            t.AddRow("2", 257.836, "");
            t.AddRow("16", 287.658, "ALB I");
            return t;
        }

        /// <summary>Spec 009, RF-8: CSV con separador y decimales elegidos, escape de comillas y BOM.</summary>
        static void TestListingCsv()
        {
            var t = CsvSample();
            Check(ListingCsv.ToText(t, FieldSeparator.PuntoYComa, true, true) == "Nombre;Coord. X;Código\r\n2;257,836;\r\n16;287,658;ALB I\r\n", "punto y coma con coma decimal y cabecera: «" + ListingCsv.ToText(t, FieldSeparator.PuntoYComa, true, true).Replace("\r\n", "\\n") + "»");
            Check(ListingCsv.ToText(t, FieldSeparator.PuntoYComa, false, false) == "2;257.836;\r\n16;287.658;ALB I\r\n", "sin cabecera y con punto decimal");
            Check(ListingCsv.ToText(t, FieldSeparator.Tabulador, false, true) == "Nombre\tCoord. X\tCódigo\r\n2\t257.836\t\r\n16\t287.658\tALB I\r\n", "tabulador");
            Check(ListingCsv.ToText(t, FieldSeparator.Coma, false, false) == "2,257.836,\r\n16,287.658,ALB I\r\n", "coma con punto decimal");
            // Con espacios como separador, el texto con espacios va entre comillas
            Check(ListingCsv.ToText(t, FieldSeparator.Espacios, false, false) == "2 257.836 \r\n16 287.658 \"ALB I\"\r\n", "espacios: «" + ListingCsv.ToText(t, FieldSeparator.Espacios, false, false).Replace("\r\n", "\\n") + "»");
            // Conflicto: coma decimal con separador coma → punto y coma, y se avisa
            bool changed;
            Check(ListingCsv.Resolve(FieldSeparator.Coma, true, out changed) == FieldSeparator.PuntoYComa && changed, "coma decimal con separador coma pasa a punto y coma");
            Check(ListingCsv.Resolve(FieldSeparator.Coma, false, out changed) == FieldSeparator.Coma && !changed, "sin conflicto no cambia");
            Check(ListingCsv.Resolve(FieldSeparator.Tabulador, true, out changed) == FieldSeparator.Tabulador && !changed, "el tabulador no tiene conflicto");
            Check(ListingCsv.ToText(t, FieldSeparator.Coma, true, false) == "2;257,836;\r\n16;287,658;ALB I\r\n", "ToText aplica la resolución del conflicto");
            // Escape: separador, comillas y saltos de línea dentro del texto
            var q = new ListingTable("T");
            q.Columns.Add(new ListingColumn("A"));
            q.Columns.Add(new ListingColumn("B"));
            q.AddRow("PTE;LTE", "dice \"hola\"");
            q.AddRow("dos\nlíneas", "normal");
            q.AddRow("PTE,LTE", "");
            string s = ListingCsv.ToText(q, FieldSeparator.PuntoYComa, false, false);
            Check(s == "\"PTE;LTE\";\"dice \"\"hola\"\"\"\r\n\"dos\nlíneas\";normal\r\nPTE,LTE;\r\n", "escape de separador, comillas y salto de línea: «" + s.Replace("\r\n", "\\r\\n").Replace("\n", "\\n") + "»");
            Check(ListingCsv.ToText(q, FieldSeparator.Coma, false, false).Contains("\"PTE,LTE\""), "con separador coma, «PTE,LTE» va entre comillas");
            // Cabecera con separador: también se escapa
            var h = new ListingTable("T");
            h.Columns.Add(new ListingColumn("X;Y"));
            Check(ListingCsv.ToText(h, FieldSeparator.PuntoYComa, false, true) == "\"X;Y\"\r\n", "cabecera escapada");
            // Fichero: UTF-8 con BOM
            string f = System.IO.Path.Combine(_out, "listado_prueba.csv");
            ListingCsv.Write(f, t, FieldSeparator.PuntoYComa, true, true);
            var bytes = System.IO.File.ReadAllBytes(f);
            Check(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "el fichero empieza con el BOM de UTF-8");
            Check(System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3) == "Nombre;Coord. X;Código\r\n2;257,836;\r\n16;287,658;ALB I\r\n", "contenido del fichero (acentos)");
            Check(bytes.Skip(3).Count(b => b == 0xC3) >= 1, "«ó» en UTF-8 (2 bytes)");
            // Ruta con acentos y espacios (CSV y listado de texto)
            string acc = System.IO.Path.Combine(_out, "ruta ñandú áéíó");
            System.IO.Directory.CreateDirectory(acc);
            ListingCsv.Write(System.IO.Path.Combine(acc, "listado.csv"), t, FieldSeparator.PuntoYComa, false, true);
            ListingText.Write(System.IO.Path.Combine(acc, "listado.prn"), t, false);
            Check(System.IO.File.Exists(System.IO.Path.Combine(acc, "listado.csv")) && System.IO.File.Exists(System.IO.Path.Combine(acc, "listado.prn")), "ficheros en una ruta con acentos y espacios");
            // Fichero abierto por otro programa: la excepción llega a quien llama (la ventana y los comandos la muestran)
            string bloqueado = System.IO.Path.Combine(acc, "bloqueado.csv");
            using (var fs = new System.IO.FileStream(bloqueado, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None))
            {
                bool lanzo = false;
                try { ListingCsv.Write(bloqueado, t, FieldSeparator.PuntoYComa, false, true); }
                catch (System.IO.IOException) { lanzo = true; }
                Check(lanzo, "un CSV abierto en otro programa lanza IOException");
            }
        }

        /// <summary>Spec 009, RF-9: listado de texto idéntico, byte a byte, al «.txt» del motor de listados de el programa de referencia.</summary>
        static void TestListingText()
        {
            // Casos propios (no dependen de ficheros)
            var t = new ListingTable("LISTADO DE PUNTOS");
            t.Columns.Add(new ListingColumn("Nombre"));
            t.Columns.Add(new ListingColumn("Coord. X", ListingAlign.Right, 3));
            t.AddRow("2", 257.836);
            t.AddRow("16", 1234.5);
            // anchos 6 y 9 → línea de 6+1+9+1 = 17; título de 17 caracteres → sangría ⌊(17−17−4)/2⌋ → 0 (nunca negativa)
            string expected = "LISTADO DE PUNTOS\r\n" +
                              "Nombre Coord. X \r\n" +
                              "------ -------- \r\n" +
                              "2       257.836 \r\n" +
                              "16     1234.500 \r\n" +
                              "\r\n\r\n\r\n";
            string got = ListingText.Render(t, false);
            Check(got == expected, "listado pequeño: «" + got.Replace("\r\n", "\\n") + "»");
            // Columna de texto vacía y acentos; coma decimal
            var u = new ListingTable("LISTADO DE PUNTOS CON TÍTULO LARGO");
            u.Columns.Add(new ListingColumn("Código"));
            u.Columns.Add(new ListingColumn("Z", ListingAlign.Right, 2));
            u.AddRow("", 1.0);
            string gu = ListingText.Render(u, true);
            // ancho: 6+1+2+1 = 10 → sangría ⌊(10−34−4)/2⌋ negativa → 0
            // Columna «Z» a la derecha en 4 posiciones («1,00»): cabecera «   Z»
            Check(gu.StartsWith("LISTADO DE PUNTOS CON TÍTULO LARGO\r\nCódigo    Z \r\n------ ---- \r\n"), "título más largo que la tabla y acentos: «" + gu.Replace("\r\n", "\\n") + "»");
            Check(gu.Contains("\r\n       1,00 \r\n\r\n\r\n\r\n"), "coma decimal y columna de texto vacía: «" + gu.Replace("\r\n", "\\n") + "»");
            // Sin BOM y en UTF-8
            string f = System.IO.Path.Combine(_out, "listado_prueba.txt");
            ListingText.Write(f, u, false);
            var bytes = System.IO.File.ReadAllBytes(f);
            Check(!(bytes[0] == 0xEF && bytes[1] == 0xBB), "sin BOM");
            Check(System.Text.Encoding.UTF8.GetString(bytes) == ListingText.Render(u, false), "el fichero es el texto en UTF-8");

            RunRoadPruebas(() =>
            {
                string dir = Pruebas25("listados009");
                // Puntos: la tabla de el programa de referencia (nombre;X;Y;Z;código) más la columna constante «Nivel» del listado de el programa de referencia
                string oraclePts = dir + "\\listar_puntos_el programa de referencia.txt";
                string tabla = dir + "\\tabla_el programa de referencia.csv";
                Check(File.Exists(oraclePts) && File.Exists(tabla), "faltan los oráculos de puntos de el programa de referencia en " + dir);
                if (File.Exists(oraclePts) && File.Exists(tabla))
                {
                    var p = new ListingTable("LISTADO DE PUNTOS");
                    p.Columns.Add(new ListingColumn("Nombre"));
                    p.Columns.Add(new ListingColumn("Nivel"));
                    p.Columns.Add(new ListingColumn("Coord. X", ListingAlign.Right, 3));
                    p.Columns.Add(new ListingColumn("Coord. Y", ListingAlign.Right, 3));
                    p.Columns.Add(new ListingColumn("Coord. Z", ListingAlign.Right, 3));
                    p.Columns.Add(new ListingColumn("Código"));
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    foreach (var line in File.ReadAllLines(tabla, System.Text.Encoding.Default).Skip(2))
                    {
                        var c = line.Split(';');
                        p.AddRow(c[0], "1 Relleno", double.Parse(c[1], ci), double.Parse(c[2], ci), double.Parse(c[3], ci), c[4]);
                    }
                    string oracle = File.ReadAllText(oraclePts, new System.Text.UTF8Encoding(false));
                    string mine = ListingText.Render(p, false);
                    Check(p.Rows.Count == 101, "101 puntos del oráculo: " + p.Rows.Count);
                    Check(mine == oracle, "listado de puntos idéntico al .txt de el programa de referencia" + (mine == oracle ? "" : ": " + FirstDifference(mine, oracle)));
                }
                // Perfil: Eje1.LON con las dos filas «0.000» que el programa de referencia añade al imprimir (condicionan el ancho de la pendiente)
                string oracleLon = dir + "\\listar_perfil_el programa de referencia.txt";
                Check(File.Exists(oracleLon), "falta el oráculo del perfil de el programa de referencia en " + dir);
                if (File.Exists(oracleLon))
                {
                    var lon = LonFile.Read(Pruebas25("Eje1.LON"));
                    var q = new ListingTable("LISTADO DE PERFILES LONGITUDINALES");
                    q.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
                    q.Columns.Add(new ListingColumn("Cota", ListingAlign.Right, 3));
                    q.Columns.Add(new ListingColumn("Parcial", ListingAlign.Right, 3));
                    q.Columns.Add(new ListingColumn("Pendiente", ListingAlign.Right, 6));
                    q.Columns.Add(new ListingColumn("Código", ListingAlign.Right));
                    q.AddRow(0.0, 0.0, 0.0, 0.0, "");
                    q.AddRow(0.0, 0.0, 0.0, 100000000.0, "");
                    for (int i = 0; i < lon.Points.Count; i++)
                    {
                        var a = lon.Points[i];
                        if (i + 1 < lon.Points.Count)
                        {
                            var b = lon.Points[i + 1];
                            double parcial = b.Pk - a.Pk;
                            q.AddRow(a.Pk, a.Elevation, parcial, (b.Elevation - a.Elevation) / parcial, a.Comment ?? "");
                        }
                        else q.AddRow(a.Pk, a.Elevation, null, null, a.Comment ?? "");
                    }
                    string oracle = File.ReadAllText(oracleLon, new System.Text.UTF8Encoding(false));
                    string mine = ListingText.Render(q, false);
                    Check(mine == oracle, "listado de perfil idéntico al .txt de el programa de referencia" + (mine == oracle ? "" : ": " + FirstDifference(mine, oracle)));
                }
            });
        }

        static string Row(ListingTable t, int i) { return string.Join(";", t.Format(false)[i]); }

        /// <summary>Spec 009, RF-1: listado de puntos con campos y orden elegidos, ordenado por nombre.</summary>
        static void TestPointListing()
        {
            var pts = new[]
            {
                new PointRecord { Name = "10", X = 272.797, Y = 315.505, Z = 48.18, Code = "" },
                new PointRecord { Name = "2", X = 257.836, Y = 264.781, Z = 46.57, Code = null },
                new PointRecord { Name = "16", X = 287.658, Y = 346.885, Z = 51.14, Code = "ALB I" },
                new PointRecord { Name = "A1", X = 1, Y = 2, Z = double.NaN, Code = "PTE,LTE" },
            };
            var all = PointListing.Build(pts, PointFormat.ParseFields("NXYZC"));
            Check(all.Title == "LISTADO DE PUNTOS" && all.Columns.Count == 5, "título y cinco columnas");
            Check(all.Columns[0].Header == "Nombre" && all.Columns[1].Header == "Coord. X" && all.Columns[2].Header == "Coord. Y" && all.Columns[3].Header == "Coord. Z" && all.Columns[4].Header == "Código", "cabeceras como el programa de referencia");
            Check(all.Columns[0].Align == ListingAlign.Left && all.Columns[1].Align == ListingAlign.Right && all.Columns[4].Align == ListingAlign.Left && all.Columns[1].Decimals == 3, "alineaciones y decimales");
            // Orden: nombres numéricos de menor a mayor y después el resto
            Check(Row(all, 0) == "2;257.836;264.781;46.570;" && Row(all, 1) == "10;272.797;315.505;48.180;" && Row(all, 2).StartsWith("16;") && Row(all, 3) == "A1;1.000;2.000;;PTE,LTE", "orden por nombre y celdas vacías: " + Row(all, 0) + " | " + Row(all, 3));
            // Campos y orden elegidos, y decimales distintos para X/Y y para Z
            var sub = PointListing.Build(pts, PointFormat.ParseFields("CZN"), 2, 1);
            Check(sub.Columns.Count == 3 && sub.Columns[0].Header == "Código" && sub.Columns[1].Header == "Coord. Z" && sub.Columns[1].Decimals == 1 && Row(sub, 2) == "ALB I;51.1;16", "campos CZN con Z a 1 decimal: " + Row(sub, 2));
            Check(PointListing.Build(pts, PointFormat.ParseFields("NXYZC"), 2, 1).Columns[1].Decimals == 2, "decimales de X e Y");
            // Sin ordenar: el orden de entrada
            var raw = PointListing.Build(pts, PointFormat.ParseFields("N"), 3, 3, false);
            Check(Row(raw, 0) == "10" && Row(raw, 1) == "2", "sin ordenar");
            // Campos ignorados y repetidos: «-» no sale
            Check(PointListing.Build(pts, PointFormat.ParseFields("N-X")).Columns.Count == 2, "el campo ignorado no genera columna");
            // Sin puntos
            Check(PointListing.Build(new PointRecord[0], PointFormat.ParseFields("NXYZC")).Rows.Count == 0, "sin puntos: listado vacío");
            // Nombres iguales: orden estable
            var dup = PointListing.Build(new[] { new PointRecord { Name = "5", X = 1 }, new PointRecord { Name = "5", X = 2 }, new PointRecord { Name = "4", X = 3 } }, PointFormat.ParseFields("NX"));
            Check(Row(dup, 0) == "4;3.000" && Row(dup, 1) == "5;1.000" && Row(dup, 2) == "5;2.000", "nombres repetidos: orden estable");

            RunRoadPruebas(() =>
            {
                string tabla = Pruebas25("listados009") + "\\tabla_el programa de referencia.csv";
                Check(File.Exists(tabla), "falta el oráculo tabla_el programa de referencia.csv");
                if (!File.Exists(tabla)) return;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var lines = File.ReadAllLines(tabla, System.Text.Encoding.Default).Skip(2).ToList();
                var recs = lines.Select(l => { var c = l.Split(';'); return new PointRecord { Name = c[0], X = double.Parse(c[1], ci), Y = double.Parse(c[2], ci), Z = double.Parse(c[3], ci), Code = c[4] }; }).ToList();
                // Se mezclan los puntos y se comprueba que el listado devuelve la tabla de el programa de referencia celda a celda
                var shuffled = recs.OrderBy(r => (r.Name.GetHashCode() * 31) ^ 12345).ToList();
                var listing = PointListing.Build(shuffled, PointFormat.ParseFields("NXYZC"));
                Check(listing.Rows.Count == 101, "101 puntos: " + listing.Rows.Count);
                int bad = 0;
                for (int i = 0; i < lines.Count && i < listing.Rows.Count; i++)
                    if (Row(listing, i) != lines[i]) { if (bad++ < 3) Check(false, "fila " + i + ": «" + Row(listing, i) + "» frente a «" + lines[i] + "» de el programa de referencia"); }
                Check(bad == 0, "las 101 filas coinciden con la tabla de el programa de referencia (" + bad + " distintas)");
            });
        }

        static LonDocument LonOf(params double[] pkz)
        {
            var d = new LonDocument();
            for (int i = 0; i + 1 < pkz.Length; i += 2) d.Points.Add(new LonPoint { Pk = pkz[i], Elevation = pkz[i + 1] });
            return d;
        }

        /// <summary>Spec 009, RF-2 y RF-3: listado de un perfil longitudinal (tramo que empieza en cada fila).</summary>
        static void TestProfileListing()
        {
            var lon = LonOf(0, 10, 2, 11, 5, 11, 7, 8);
            lon.Points[0].Comment = "Punto Singular,REF"; lon.Points[1].Comment = "REF";
            var l = ProfileListing.FromLon(lon);
            Check(l.Title == "LISTADO DE PERFILES LONGITUDINALES" && l.Columns.Count == 5, "título y 5 columnas por defecto: " + l.Columns.Count);
            Check(string.Join("|", l.Columns.Select(c => c.Header)) == "P.K.|Cota|Parcial|Pendiente|Código" && l.Columns.All(c => c.Align == ListingAlign.Right), "columnas y alineación de el programa de referencia");
            Check(l.Columns[3].Decimals == 6 && l.Columns[0].Decimals == 3, "pendiente a 6 decimales y el resto a 3");
            Check(Row(l, 0) == "0.000;10.000;2.000;0.500000;Punto Singular,REF", "fila 0 (tramo 0→2): " + Row(l, 0));
            Check(Row(l, 1) == "2.000;11.000;3.000;0.000000;REF", "fila 1 (cotas iguales: pendiente 0): " + Row(l, 1));
            Check(Row(l, 2) == "5.000;11.000;2.000;-1.500000;", "fila 2 (bajada): " + Row(l, 2));
            Check(Row(l, 3) == "7.000;8.000;;;", "última fila: parcial y pendiente vacíos: " + Row(l, 3));
            // Distancia y desnivel opcionales; pendiente en %
            var x = ProfileListing.FromLon(lon, new ProfileListingOptions { Distance = true, Drop = true, SlopePercent = true });
            Check(string.Join("|", x.Columns.Select(c => c.Header)) == "P.K.|Distancia|Cota|Parcial|Desnivel|Pendiente|Código", "columnas con distancia y desnivel: " + string.Join("|", x.Columns.Select(c => c.Header)));
            Check(Row(x, 2) == "5.000;5.000;11.000;2.000;-3.000;-150.0000;", "fila 2 con distancia, desnivel y %: " + Row(x, 2));
            Check(Row(x, 3) == "7.000;7.000;8.000;;;;", "última fila con opciones: " + Row(x, 3));
            // Con PK inicial distinto de 0 la distancia sigue contando desde el primer punto
            Check(Row(ProfileListing.FromLon(LonOf(100, 5, 110, 6), new ProfileListingOptions { Distance = true }), 1) == "110.000;10.000;6.000;;;", "distancia desde el primer punto");
            // Casos límite
            Check(ProfileListing.FromLon(LonOf(0, 1)).Rows.Count == 1 && Row(ProfileListing.FromLon(LonOf(0, 1)), 0) == "0.000;1.000;;;", "un solo punto: parcial y pendiente vacíos");
            Check(Row(ProfileListing.FromLon(LonOf(5, 1, 5, 1, 6, 2)), 0) == "5.000;1.000;0.000;0.000000;", "PK repetido con la misma cota: pendiente 0");
            Check(Row(ProfileListing.FromLon(LonOf(5, 1, 5, 3, 6, 2)), 0) == "5.000;1.000;0.000;;", "PK repetido con otra cota: pendiente vacía");
            Check(ProfileListing.FromLon(new LonDocument()).Rows.Count == 0, "sin puntos");
            // Desde un perfil calculado (ProfilePoint): mismo cálculo, con PK inicial y cotas fuera de superficie
            var pp = new List<ProfilePoint> { new ProfilePoint { Dist = 0, Z = 10 }, new ProfilePoint { Dist = 2, Z = double.NaN }, new ProfilePoint { Dist = 5, Z = 11 } };
            var fp = ProfileListing.FromProfile(pp, 1000);
            Check(Row(fp, 0) == "1000.000;10.000;2.000;;" && Row(fp, 1) == "1002.000;;3.000;;" && Row(fp, 2) == "1005.000;11.000;;;", "perfil calculado con PK inicial y NaN: " + Row(fp, 0) + " | " + Row(fp, 1) + " | " + Row(fp, 2));

            RunRoadPruebas(() =>
            {
                string oracleLon = Pruebas25("listados009") + "\\listar_perfil_el programa de referencia.txt";
                Check(File.Exists(oracleLon), "falta el oráculo del perfil de el programa de referencia");
                if (!File.Exists(oracleLon)) return;
                var t = ProfileListing.FromLon(LonFile.Read(Pruebas25("Eje1.LON")));
                Check(t.Rows.Count == 36, "36 puntos de Eje1.LON: " + t.Rows.Count);
                // el programa de referencia añade al imprimir dos filas «0.000» al principio (las líneas *ruta del .LON); se ponen para comparar byte a byte
                t.Rows.Insert(0, new object[] { 0.0, 0.0, 0.0, 100000000.0, "" });
                t.Rows.Insert(0, new object[] { 0.0, 0.0, 0.0, 0.0, "" });
                string mine = ListingText.Render(t, false);
                string oracle = File.ReadAllText(oracleLon, new System.Text.UTF8Encoding(false));
                Check(mine == oracle, "las 36 filas de Eje1.LON coinciden con el listado de el programa de referencia" + (mine == oracle ? "" : ": " + FirstDifference(mine, oracle)));
            });
        }

        /// <summary>Spec 009, RF-4: listado de transversales; el CSV es el mismo que escribe ITPERTRANS.</summary>
        static void TestSectionListing()
        {
            var secs = new List<CrossSection>();
            for (int k = 0; k < 2; k++)
            {
                var s = new CrossSection { Station = 20.0 * k };
                for (int surf = 0; surf < 2; surf++)
                {
                    var pts = new List<ProfilePoint>();
                    for (int i = -1; i <= 1; i++) pts.Add(new ProfilePoint { Dist = i * 2.5, X = 500000 + k * 20 + i, Y = 4100000 + surf, Z = (k == 1 && i == 1 && surf == 1) ? double.NaN : 100 + k + surf * 0.5 + i * 0.0007 });
                    s.Terrains.Add(pts);
                }
                secs.Add(s);
            }
            var names = new[] { "Terreno", "Proyecto" };
            var t = SectionListing.FromSections(secs, names, 100);
            Check(t.Title == "LISTADO DE PERFILES TRANSVERSALES" && string.Join("|", t.Columns.Select(c => c.Header)) == "PK|Superficie|Desplazamiento|X|Y|Z", "título y columnas: " + string.Join("|", t.Columns.Select(c => c.Header)));
            Check(t.Rows.Count == 12, "2 secciones × 2 superficies × 3 puntos: " + t.Rows.Count);
            Check(t.Columns[1].Align == ListingAlign.Left && t.Columns.Skip(2).All(c => c.Align == ListingAlign.Right && c.Decimals == 3), "alineación y decimales");
            Check(Row(t, 0) == "0+100.00;Terreno;-2.500;499999.000;4100000.000;99.999", "primera fila: " + Row(t, 0));
            Check(Row(t, 11) == "0+120.00;Proyecto;2.500;500021.000;4100001.000;", "última fila con cota fuera de superficie: " + Row(t, 11));
            // El CSV del listado es idéntico al que ya escribe ITPERTRANS
            string old = Path.Combine(_out, "transversales_antiguo.csv");
            ProfileExport.WriteSectionsCsv(old, 100, names, secs);
            string viejo = File.ReadAllText(old);
            string nuevo = ListingCsv.ToText(t, FieldSeparator.PuntoYComa, false, true);
            Check(viejo.Replace("\r\n", "\n") == nuevo.Replace("\r\n", "\n"), "el CSV coincide con ProfileExport.WriteSectionsCsv" + (viejo == nuevo ? "" : ": " + FirstDifference(nuevo, viejo)));
            Check(SectionListing.FromSections(new List<CrossSection>(), names, 0).Rows.Count == 0, "sin secciones");
        }

        static string FirstDifference(string a, string b)
        {
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
            int from = Math.Max(0, i - 25);
            return "difieren en la posición " + i + " (línea " + (a.Take(i).Count(ch => ch == '\n') + 1) + "): «" +
                   a.Substring(from, Math.Min(60, a.Length - from)).Replace("\r\n", "\\n") + "» frente a «" + b.Substring(from, Math.Min(60, b.Length - from)).Replace("\r\n", "\\n") + "»";
        }
    }
}
