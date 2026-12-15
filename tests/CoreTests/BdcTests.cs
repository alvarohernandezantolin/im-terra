using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Texto de una BDC de ejemplo (tabuladores; las columnas de nivel y color justificadas con espacios, como las de referencia).</summary>
        static string BdcText(params string[] rows) => string.Join("\r\n", rows.Select(r => r.Replace('|', '\t'))) + "\r\n";

        static string BdcTemp(byte[] bytes)
        {
            string f = Path.Combine(_out, "bdc_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".bdc");
            File.WriteAllBytes(f, bytes);
            return f;
        }

        /// <summary>Spec 010, RF-1: lector de la BDC con filas sintéticas (columnas, codificaciones, filas no válidas).</summary>
        static void TestBdcFormat()
        {
            // Fila completa de 13 columnas
            var r = BdcFile.Parse(BdcText(
                "ARBOL|  1|P|ARBOLES|  3|Arbol|-3.000|-|AleatorioTree| |10.000|2.000|3.000",
                "bt|  2|L|BAJO_TALUD|  6|Continuous|-3.000| | | |1.000|1.000|1.000"));
            Check(r.Entries.Count == 2 && r.Issues.Count == 0, "13 columnas: " + r.Entries.Count + " filas, " + r.Issues.Count + " avisos");
            var a = r.Entries[0];
            Check(a.Code == "ARBOL" && a.Level == 1 && a.Kind == CodeKind.Block && a.Layer == "ARBOLES" && a.Color == 3 && a.Element == "Arbol", "campos de ARBOL");
            Check(a.Thickness == -3.0 && a.ElevationBlock == "-" && a.Object3D == "AleatorioTree" && a.Description == "", "columnas 7 a 10 de ARBOL");
            Check(a.ScalePlan == 10 && a.ScaleElevation == 2 && a.Scale3D == 3, "escalas de ARBOL");
            Check(r.Entries[1].Code == "bt" && r.Entries[1].Kind == CodeKind.Line && r.Entries[1].Element == "Continuous", "se conserva el código tal cual (minúsculas)");
            Check(a.Line == 1 && r.Entries[1].Line == 2, "número de línea de cada fila");

            // Tipos P, L, 2 y 3; desconocido se conserva con aviso
            r = BdcFile.Parse(BdcText(
                "A|1|P|CA|1|B|-3|-|-| |1|1|1", "B|1|L|CB|2|Continuous|-3| | | |1|1|1",
                "C|1|2|CC|3|B2|-3|-|-| |1|1|1", "D|1|3|CD|4|B3|-3|-|-| |1|1|1", "E|1|X|CE|5|Z|-3| | | |1|1|1"));
            Check(r.Entries.Select(e => e.Kind).SequenceEqual(new[] { CodeKind.Block, CodeKind.Line, CodeKind.Block2, CodeKind.Block3, CodeKind.Unknown }), "tipos: " + string.Join(",", r.Entries.Select(e => e.Kind)));
            Check(r.Issues.Count == 1 && r.Issues[0].Line == 5 && r.Issues[0].Text.Contains("tipo"), "aviso del tipo desconocido: " + string.Join(" | ", r.Issues.Select(i => i.Line + ":" + i.Text)));

            // 12 columnas (sin descripción): las escalas son las tres últimas; 10 columnas (BDC antigua): sin escalas
            r = BdcFile.Parse(BdcText(
                "S|1|P|0|  7|Panel|-3.000| |PanelObj|25.000|1.000|25.000",
                "T|3|P|0|  7|Arvore|-3.000|-|Arvore3D|Desc"));
            Check(r.Entries.Count == 2 && r.Issues.Count == 0, "12 y 10 columnas: " + r.Entries.Count + " filas, " + r.Issues.Count + " avisos");
            Check(r.Entries[0].Description == "" && r.Entries[0].Object3D == "PanelObj" && r.Entries[0].ScalePlan == 25 && r.Entries[0].ScaleElevation == 1 && r.Entries[0].Scale3D == 25, "12 columnas: escalas = las tres últimas");
            Check(r.Entries[1].Description == "Desc" && r.Entries[1].Object3D == "Arvore3D" && r.Entries[1].ScalePlan == 1 && r.Entries[1].ScaleElevation == 1 && r.Entries[1].Scale3D == 1, "10 columnas: sin escalas valen 1");

            // Filas no válidas: pocas columnas, código vacío, color no numérico, línea en blanco y comentario
            r = BdcFile.Parse(BdcText(
                "# comentario", "", "BAD|1|P|CAPA", "|1|P|CAPA|1|B|-3|-|-| |1|1|1", "COL|1|P|CAPA|rojo|B|-3|-|-| |1|1|1", "OK|1|P|CAPA|5|B|-3|-|-| |1|1|1"));
            Check(r.Entries.Count == 1 && r.Entries[0].Code == "OK", "solo la fila válida: " + string.Join(",", r.Entries.Select(e => e.Code)));
            Check(r.Issues.Count == 3 && r.Issues.Select(i => i.Line).SequenceEqual(new[] { 3, 4, 5 }), "tres avisos en las líneas 3, 4 y 5: " + string.Join(",", r.Issues.Select(i => i.Line)));

            // Nivel o escala no numéricos: se conserva la fila con valores por defecto y un aviso
            r = BdcFile.Parse(BdcText("N|x|P|CAPA|2|B|-3|-|-| |uno|1|1"));
            Check(r.Entries.Count == 1 && r.Entries[0].Level == 0 && r.Entries[0].ScalePlan == 1 && r.Issues.Count == 2, "nivel y escala no numéricos: " + r.Issues.Count + " avisos");

            // Coma decimal y espacios alrededor
            r = BdcFile.Parse(BdcText("  CODIGO  |  2|L|CAPA|  7|Continuous|-3,000| | | |1,5|2,5|3,5"));
            Check(r.Entries.Count == 1 && r.Entries[0].Code == "CODIGO" && r.Entries[0].ScalePlan == 1.5 && r.Entries[0].Scale3D == 3.5 && r.Entries[0].Thickness == -3, "coma decimal y espacios");

            // Fin de línea LF y sin salto final
            r = BdcFile.Parse("A\t1\tP\tC\t1\tB\t-3\t-\t-\t \t1\t1\t1\nB\t1\tL\tC\t1\tContinuous\t-3\t \t \t \t1\t1\t1");
            Check(r.Entries.Count == 2 && r.Issues.Count == 0, "LF y sin salto final");

            // Codificaciones en fichero: ANSI (Windows-1252), UTF-8 con y sin BOM
            string fila = "ÁRBOL|  3|P|ÁRBOLES|  3|Árvore|-3.000|-|-| |1.000|1.000|1.000";
            string texto = BdcText(fila);
            var ansi = Encoding.GetEncoding(28591).GetBytes(texto);               // 0xC1 = Á en Windows-1252
            var utf8 = new UTF8Encoding(false).GetBytes(texto);
            var utf8Bom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(utf8).ToArray();
            foreach (var par in new[] { Tuple.Create("ANSI", ansi), Tuple.Create("UTF-8", utf8), Tuple.Create("UTF-8 con BOM", utf8Bom) })
            {
                var rr = BdcFile.Read(BdcTemp(par.Item2));
                Check(rr.Entries.Count == 1 && rr.Entries[0].Code == "ÁRBOL" && rr.Entries[0].Layer == "ÁRBOLES" && rr.Entries[0].Element == "Árvore", par.Item1 + ": " + (rr.Entries.Count > 0 ? rr.Entries[0].Code + "/" + rr.Entries[0].Element : "sin filas"));
            }

            // Fichero inexistente
            bool lanzo = false;
            try { BdcFile.Read(Path.Combine(_out, "no_existe.bdc")); } catch (IOException) { lanzo = true; }
            Check(lanzo, "un fichero inexistente lanza IOException");

            // Fichero vacío
            r = BdcFile.Read(BdcTemp(new byte[0]));
            Check(r.Entries.Count == 0 && r.Issues.Count == 0, "fichero vacío");
        }

        /// <summary>Spec 010, RF-1 y criterio 4: las seis BDC de la instalación de referencia (copias en <c>_pruebas\codigos010\bdc</c>, T0.4).</summary>
        static void TestBdcFiles()
        {
            string dir = Pruebas25("codigos010\\bdc");

            // BDC en español: 19 filas
            var es = BdcFile.Read(Path.Combine(dir, "es_" + RefProgram.BdcFile));
            Check(es.Entries.Count == 19 && es.Issues.Count == 0, "BDC en español: " + es.Entries.Count + " filas, " + es.Issues.Count + " avisos");
            Check(es.Entries.Count(e => e.Kind == CodeKind.Line) == 12 && es.Entries.Count(e => e.Kind == CodeKind.Block) == 5 && es.Entries.Count(e => e.Kind == CodeKind.Block2) == 1 && es.Entries.Count(e => e.Kind == CodeKind.Block3) == 1, "tipos de la BDC en español");
            Check(es.Entries.Count(e => e.Code.IndexOfAny(new[] { '*', '?' }) >= 0) == 2, "dos códigos con comodín (BR*, EJE*)");
            var arbol = es.Entries.First(e => e.Code == "ARBOL");
            Check(arbol.Level == 1 && arbol.Layer == "ARBOLES" && arbol.Color == 3 && arbol.Element == "Arbol" && arbol.Object3D == "AleatorioTree" && arbol.ScalePlan == 10 && arbol.ScaleElevation == 10 && arbol.Scale3D == 10, "ARBOL");
            var br = es.Entries.First(e => e.Code == "BR*");
            Check(br.Kind == CodeKind.Block && br.Level == 3 && br.Layer == "BASES" && br.Color == 4 && br.Element == "Arbol" && br.ScalePlan == 1, "BR*");
            var bt = es.Entries.First(e => e.Code == "BT");
            Check(bt.Kind == CodeKind.Line && bt.Layer == "BAJO_TALUD" && bt.Color == 6 && bt.Element == "Continuous" && bt.Level == 2, "BT");
            var cas = es.Entries.First(e => e.Code == "CAS");
            Check(cas.Kind == CodeKind.Block && cas.Layer == "LINEA_ELEC" && cas.Color == 4 && cas.Element == "Cas" && cas.Object3D == "paneles", "CAS");
            Check(es.Entries.First(e => e.Code == "ARBOL2").Kind == CodeKind.Block2 && es.Entries.First(e => e.Code == "ARBOL3").Kind == CodeKind.Block3, "ARBOL2 y ARBOL3");
            Check(es.Entries.All(e => e.Thickness == -3.0), "columna 7 = -3.000 en todas");

            // BDC en inglés y portugués: 16 filas; el bloque con espacios
            var en = BdcFile.Read(Path.Combine(dir, "en_" + RefProgram.BdcFile));
            var pt = BdcFile.Read(Path.Combine(dir, "pt_" + RefProgram.CodeTitle + ".bdc"));
            Check(en.Entries.Count == 16 && en.Issues.Count == 0 && pt.Entries.Count == 16 && pt.Issues.Count == 0, "en y pt: 16 filas");
            Check(en.Entries.Any(e => e.Element == "R_301_Speed Limit 70" && e.Code == "velocidad"), "bloque con espacios en la BDC en inglés");

            // Blocks.BDC (71 bloques) y Signals.BDC (79 señales, una fila de 12 columnas)
            var bl = BdcFile.Read(Path.Combine(dir, "Blocks.BDC"));
            Check(bl.Entries.Count == 71 && bl.Issues.Count == 0 && bl.Entries.All(e => e.Kind == CodeKind.Block), "Blocks.BDC: " + bl.Entries.Count);
            Check(bl.Entries.Count(e => e.Layer == "VARIOUS") == 49 && bl.Entries.Count(e => e.Layer == "VEGETATION") == 21 && bl.Entries.Count(e => e.Layer == "ARBOLES") == 1, "capas de Blocks.BDC");
            var sg = BdcFile.Read(Path.Combine(dir, "Signals.BDC"));
            Check(sg.Entries.Count == 79 && sg.Issues.Count == 0 && sg.Entries.All(e => e.Kind == CodeKind.Block && e.Layer == "0"), "Signals.BDC: " + sg.Entries.Count);
            var panel = sg.Entries.First(e => e.Code == "S-235a_PresignallingPanel");
            Check(panel.Description == "" && panel.ScalePlan == 25 && panel.ScaleElevation == 1 && panel.Scale3D == 25, "fila de 12 columnas de Signals.BDC: " + panel.ScalePlan + "/" + panel.ScaleElevation + "/" + panel.Scale3D);
            Check(sg.Entries.Count(e => e.ScalePlan == 25 && e.ScaleElevation == 1 && e.Scale3D == 1) == 78, "78 señales con escalas 25, 1, 1");

            // BDC de Brasil: ANSI y 10 columnas
            var brz = BdcFile.Read(Path.Combine(dir, "br_" + RefProgram.CodeTitle + ".bdc"));
            Check(brz.Entries.Count == 34 && brz.Issues.Count == 0, "BDC en portugués de Brasil: " + brz.Entries.Count + " filas, " + brz.Issues.Count + " avisos");
            Check(brz.Entries.Count(e => e.Kind == CodeKind.Block) == 22 && brz.Entries.Count(e => e.Kind == CodeKind.Line) == 12, "tipos de la BDC de Brasil");
            var arb1 = brz.Entries.First(e => e.Code == "ARB1");
            Check(arb1.Element == "Árvore1" && arb1.Level == 3 && arb1.Layer == "0" && arb1.Color == 7, "Windows-1252: «" + arb1.Element + "»");
            Check(brz.Entries.All(e => e.ScalePlan == 1 && e.ScaleElevation == 1 && e.Scale3D == 1), "10 columnas: escalas 1");
            Check(brz.Entries.Any(e => e.Code == "FAR" && e.Color == 19 && e.Description == "Candeeiro"), "FAR: color 19 y descripción");
        }
    }
}
