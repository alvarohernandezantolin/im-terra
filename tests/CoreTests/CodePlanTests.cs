using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static CodeDrawPlan PlanOf(string pun, CodePlanOptions o, string bdc = "es_REF.BDC")
        {
            string dir = Pruebas25("codigos010");
            var lines = PointFile.ReadLines(Path.Combine(dir, pun));
            var pts = PointFile.Parse(lines, PointFile.Guess(lines), null);
            var table = BdcFile.Read(Path.Combine(dir, "bdc", bdc)).Entries;
            return CodePlanner.Build(pts, table, o);
        }

        static string SymText(CodeSymbol s) => s.Entry.Layer + ":" + s.Entry.Element + "@" + N(s.Point.X) + "," + N(s.Point.Y) + "x" + N(s.Scale);

        /// <summary>Spec 010, RF-11 y RF-12: plan de dibujo (líneas, símbolos con escala e informe) con codigos_prueba.pun frente a el programa de referencia.</summary>
        static void TestCodePlan()
        {
            // Todo por defecto, con conjuntos alfanuméricos (salida_1/salida_3 de el programa de referencia) y escala 1000
            var plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { AlphaSets = true });
            Check(plan.Lines.Count == 13, "13 líneas: " + plan.Lines.Count);
            var syms = plan.Symbols.Select(SymText).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var expected = new[]
            {
                "ARBOLES:Arbol@0,170x10", "BASES:Arbol@0,70x1", "BASES:Arbol@10,70x1",
                "LINEA_ELEC:Cas@0,80x1", "LINEA_ELEC:Cas@10,80x1", "LINEA_ELEC:Cas@20,80x1",
            }.OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(syms.SequenceEqual(expected), "símbolos: " + string.Join(" | ", syms));

            // Informe: lo que no se dibuja y totales
            var r = plan.Report;
            Check(r.Unknown.Count == 1 && r.Unknown[0].Code == "XXX" && r.Unknown[0].Points == 2, "códigos sin definición: " + string.Join(",", r.Unknown.Select(u => u.Code + "×" + u.Points)));
            Check(r.Unsupported.Count == 2 && r.Unsupported.Any(u => u.Code == "ARBOL2" && u.Points == 2) && r.Unsupported.Any(u => u.Code == "ARBOL3" && u.Points == 3), "tipos 2 y 3 sin soporte: " + string.Join(",", r.Unsupported.Select(u => u.Code + "×" + u.Points)));
            Check(r.PointsRead == 63 && r.PointsSelected == 63 && r.Excluded == 0, "puntos leídos y seleccionados: " + r.PointsRead + "/" + r.PointsSelected);
            Check(r.LinesDrawn == 13 && r.ClosedLines == 1 && r.Arcs == 1 && r.SymbolsDrawn == 6, "totales: " + r.LinesDrawn + " líneas, " + r.ClosedLines + " cerradas, " + r.Arcs + " arcos, " + r.SymbolsDrawn + " símbolos");
            Check(r.DiscardedLines == 1, "líneas de un solo vértice descartadas (AT I seguido de AT I): " + r.DiscardedLines);
            Check(r.Warnings.Count == 0, "sin avisos");

            // Capas que «Borrar capas» limpia: las de las filas de la BDC de los códigos procesados (líneas y bloques), sin repetir
            var capas = plan.Layers.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var capasEsperadas = new[] { "ALTO_TALUD", "ARBOLES", "BAJO_TALUD", "BASES", "CAMINO", "CT", "EJE", "EXP", "LBD", "LBI", "LINEA_ELEC" };
            Check(capas.SequenceEqual(capasEsperadas), "capas del plan: " + string.Join(",", capas));
            var soloBt = PlanOf("codigos_prueba.pun", new CodePlanOptions { OnlyCode = "BT", AlphaSets = true });
            Check(soloBt.Layers.Count == 1 && soloBt.Layers.Contains("BAJO_TALUD"), "con un solo código, solo su capa: " + string.Join(",", soloBt.Layers));
            var rango = PlanOf("codigos_prueba.pun", new CodePlanOptions { From = "40", To = "135" });
            Check(!rango.Layers.Contains("CT") && !rango.Layers.Contains("EXP") && rango.Layers.Contains("ARBOLES"), "con rango solo las capas de los puntos procesados: " + string.Join(",", rango.Layers.OrderBy(x => x)));

            // Escala de bloques 500 y rango 40-135 sin alfanuméricos (salida_11 de el programa de referencia): 8 líneas y bloques a 0,5 y 5
            plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { From = "40", To = "135", BlockScale = 500 });
            Check(plan.Lines.Count == 8, "rango 40-135: " + plan.Lines.Count + " líneas");
            syms = plan.Symbols.Select(SymText).OrderBy(x => x, StringComparer.Ordinal).ToList();
            expected = new[]
            {
                "ARBOLES:Arbol@0,170x5", "BASES:Arbol@0,70x0.5", "BASES:Arbol@10,70x0.5",
                "LINEA_ELEC:Cas@0,80x0.5", "LINEA_ELEC:Cas@10,80x0.5", "LINEA_ELEC:Cas@20,80x0.5",
            }.OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(syms.SequenceEqual(expected), "símbolos con escala 500: " + string.Join(" | ", syms));
            Check(plan.Report.Excluded > 0 && plan.Report.PointsSelected + plan.Report.Excluded == plan.Report.PointsRead, "excluidos por el rango: " + plan.Report.Excluded);
            Check(!plan.Lines.Any(l => l.Entry.Layer == "EJE" || l.Entry.Layer == "CT"), "los puntos fuera del rango no dibujan");

            // Sin sufijos y con el rango por defecto: las 10 líneas de salida_2 y los mismos bloques
            plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { UseSuffixes = false, From = "1", To = "141" });
            Check(plan.Lines.Count == 10 && plan.Symbols.Count == 6 && plan.Report.ClosedLines == 0 && plan.Report.Arcs == 0, "sin sufijos: " + plan.Lines.Count + " líneas, " + plan.Symbols.Count + " símbolos");

            // Elegir un solo código de la BDC
            plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { OnlyCode = "BT", AlphaSets = true });
            Check(plan.Lines.Count == 3 && plan.Lines.All(l => l.Entry.Code == "BT") && plan.Symbols.Count == 0 && plan.Report.Unknown.Count == 0, "solo BT: " + plan.Lines.Count + " líneas");
            plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { OnlyCode = "cas" });
            Check(plan.Lines.Count == 0 && plan.Symbols.Count == 3 && plan.Symbols.All(s => s.Entry.Code == "CAS"), "solo CAS (sin mayúsculas): " + plan.Symbols.Count);
            plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { OnlyCode = "BR*" });
            Check(plan.Symbols.Count == 2, "solo la fila BR*: " + plan.Symbols.Count);

            // Escala de bloques no válida: 1000 con aviso
            plan = PlanOf("codigos_prueba.pun", new CodePlanOptions { BlockScale = 0 });
            Check(plan.Symbols.Any(s => s.Entry.Code == "ARBOL" && s.Scale == 10) && plan.Report.Warnings.Count == 1, "escala 0: se usa 1000 y se avisa");

            // Código compuesto: línea y símbolo del mismo punto
            var table = new List<CodeEntry>
            {
                new CodeEntry { Code = "LB", Kind = CodeKind.Line, Layer = "LB" },
                new CodeEntry { Code = "CAS", Kind = CodeKind.Block, Layer = "ELEC", Element = "Cas", ScalePlan = 2 },
                new CodeEntry { Code = "TIPO?", Kind = CodeKind.Unknown, Layer = "X" },
            };
            var pts = new List<PointRecord>
            {
                new PointRecord { Name = "1", X = 0, Y = 0, Z = 0, Code = "LB I,CAS" }, new PointRecord { Name = "2", X = 1, Y = 0, Z = 0, Code = "LB" },
                new PointRecord { Name = "3", X = 2, Y = 0, Z = 0, Code = "TIPOX" }, new PointRecord { Name = "4", X = 3, Y = 0, Z = 0, Code = "CAS F" },
            };
            plan = CodePlanner.Build(pts, table, new CodePlanOptions());
            Check(plan.Lines.Count == 1 && plan.Lines[0].Vertices.Count == 2 && plan.Symbols.Count == 2 && plan.Symbols.All(s => s.Scale == 2), "LB I,CAS: línea de 2 vértices y 2 símbolos de escala 2");
            Check(plan.Report.Unsupported.Count == 1 && plan.Report.Unsupported[0].Code == "TIPOX", "fila de tipo desconocido: no soportada");

            // Entradas vacías
            Check(CodePlanner.Build(null, table, new CodePlanOptions()).Lines.Count == 0 && CodePlanner.Build(pts, null, new CodePlanOptions()).Report.Unknown.Count == 3, "puntos nulos y BDC nula");
            plan = CodePlanner.Build(new List<PointRecord>(), table, new CodePlanOptions());
            Check(plan.Lines.Count == 0 && plan.Symbols.Count == 0 && plan.Report.PointsRead == 0, "sin puntos");

            // Rendimiento: 50.000 puntos con códigos mezclados
            var rnd = new Random(11);
            string[] cods = { "BT", "BT", "BT", "BT F", "BT I", "CAS", "XX", "LB I,CAS", "LB", "", "CT C", "CT I", "CT", "BT CI", "BT CC", "BT CF" };
            var tab = new List<CodeEntry>
            {
                new CodeEntry { Code = "BT", Kind = CodeKind.Line, Layer = "BT" }, new CodeEntry { Code = "CT", Kind = CodeKind.Line, Layer = "CT" },
                new CodeEntry { Code = "LB", Kind = CodeKind.Line, Layer = "LB" }, new CodeEntry { Code = "CAS", Kind = CodeKind.Block, Layer = "ELEC", Element = "Cas" },
            };
            var grandes = Enumerable.Range(1, 50000).Select(i => new PointRecord { Name = i.ToString(), X = rnd.NextDouble() * 1000, Y = rnd.NextDouble() * 1000, Z = rnd.NextDouble() * 50, Code = cods[rnd.Next(cods.Length)] }).OrderBy(p => rnd.Next()).ToList();
            var sw = Stopwatch.StartNew();
            var g = CodePlanner.Build(grandes, tab, new CodePlanOptions());
            sw.Stop();
            Check(g.Report.PointsRead == 50000 && g.Lines.Count > 100 && g.Symbols.Count > 1000 && sw.ElapsedMilliseconds < 1500, "50.000 puntos: " + g.Lines.Count + " líneas y " + g.Symbols.Count + " símbolos en " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
