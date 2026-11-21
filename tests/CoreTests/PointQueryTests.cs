using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string Names(IEnumerable<EditPoint> pts) { return string.Join(",", pts.Select(p => p.Name)); }

        /// <summary>Spec 021, RF-1: orden natural de los nombres de punto.</summary>
        static void TestPointNames()
        {
            Check(PointNames.IsNumeric("007") && PointNames.IsNumeric("5") && !PointNames.IsNumeric("") && !PointNames.IsNumeric(null) && !PointNames.IsNumeric("5a") && !PointNames.IsNumeric("-5"), "IsNumeric");
            Check(PointNames.Compare("2", "10") < 0 && PointNames.Compare("10", "2") > 0, "2 va antes que 10 (por valor)");
            Check(PointNames.Compare("007", "7") != 0 && PointNames.Compare("7", "007") != 0 && PointNames.Compare("007", "8") < 0, "007 y 7 valen lo mismo pero no son iguales");
            Check(PointNames.Compare("99999999999999999999", "100000000000000000000") < 0, "números enormes por valor");
            Check(PointNames.Compare("500", "A1") < 0 && PointNames.Compare("A1", "500") > 0, "los numéricos antes que el resto");
            Check(PointNames.Compare("A2", "A10") < 0 && PointNames.Compare("a1", "A2") < 0 && PointNames.Compare("B1", "a9") > 0, "orden natural sin mayúsculas");
            Check(PointNames.Compare("A1", "A1") == 0 && PointNames.Compare(null, "") == 0, "iguales y nulos");
            Check(PointNames.Compare("A", "A1") < 0, "el prefijo va antes");
            var sorted = PointNames.Sort(new[] { EP("B2", 0, 0, 0), EP("10", 0, 0, 0), EP("a10", 0, 0, 0), EP("2", 0, 0, 0), EP("a2", 0, 0, 0), EP("2", 1, 1, 1) });
            Check(Names(sorted) == "2,2,10,a2,a10,B2", "ordenar: " + Names(sorted));
            Check(sorted[0].X == 0 && sorted[1].X == 1, "la ordenación es estable");
        }

        static List<EditPoint> Demo(params string[] names)
        {
            var l = new List<EditPoint>();
            for (int i = 0; i < names.Length; i++) l.Add(EP(names[i], i * 10, 0, 100 + i));
            return l;
        }

        /// <summary>Spec 021, RF-1: selección por números (lista y rangos expandidos) y «todos» e invertir.</summary>
        static void TestSelectionNumbers()
        {
            var pts = Demo("5", "15", "25", "35", "45", "A3", "x-1", "007");
            var w = new List<string>();
            Check(Names(new PointQuery().Apply(pts)) == "5,007,15,25,35,45,A3,x-1", "sin criterios entran todos y ordenados: " + Names(new PointQuery().Apply(pts)));
            Check(!new PointQuery().HasCriteria && new PointQuery { Numbers = "1" }.HasCriteria, "HasCriteria");

            Check(Names(new PointQuery { Numbers = "5-35" }.Apply(pts)) == "5,007,15,25,35", "rango 5-35 (incluye el 007 = 7): " + Names(new PointQuery { Numbers = "5-35" }.Apply(pts)));
            Check(Names(new PointQuery { Numbers = "15-35" }.Apply(pts)) == "15,25,35", "rango 15-35 expande a los existentes (los extremos incluidos)");
            Check(Names(new PointQuery { Numbers = "35-15" }.Apply(pts)) == "15,25,35", "rango invertido");
            Check(Names(new PointQuery { Numbers = "5, 45 ; 25" }.Apply(pts)) == "5,25,45", "lista con comas, punto y coma y espacios");
            Check(Names(new PointQuery { Numbers = "a3" }.Apply(pts)) == "A3", "nombre exacto sin mayúsculas");
            Check(Names(new PointQuery { Numbers = "x-1" }.Apply(pts)) == "x-1", "un nombre con guion no numérico no es un rango");
            Check(Names(new PointQuery { Numbers = "15-35,5" }.Apply(pts)) == "5,15,25,35", "rango y nombre juntos");
            Check(new PointQuery { Numbers = "100-200" }.Apply(pts, w).Count == 0 && w.Count == 1 && w[0].Contains("100") && w[0].Contains("200"), "rango sin puntos avisa");
            w.Clear();
            Check(new PointQuery { Numbers = "Z9,5" }.Apply(pts, w).Count == 1 && w.Count == 1 && w[0].Contains("Z9"), "nombre que no existe avisa: " + string.Join("|", w));

            // Invertir
            Check(Names(new PointQuery { Numbers = "5-25", Invert = true }.Apply(pts)) == "35,45,A3,x-1", "invertir: " + Names(new PointQuery { Numbers = "5-25", Invert = true }.Apply(pts)));
            Check(new PointQuery { Invert = true }.Apply(pts).Count == 0, "invertir «todos» no elige nada");

            // Oráculo de el programa de referencia (p15): en el estado de p8 los puntos son 5, 15, 25…; el grupo «5-35» da 5, 15, 25, 35 (4 puntos)
            var p8 = ReadPointDump(Path.Combine(Pruebas25("puntos021"), "p8_renum_5_inc10.txt"));
            var sel = new PointQuery { Numbers = "5-35" }.Apply(p8);
            Check(Names(sel) == "5,15,25,35", "rango 5-35 expandido a los puntos existentes, como el programa de referencia (p15): " + Names(sel));
            Check(new PointQuery { Numbers = "1000-1005,15" }.Apply(p8).Count == 1, "1000-1005 no existe: solo queda el 15 (p15, primer intento)");
        }

        /// <summary>Spec 021, RF-1: selección por código, nivel, capa, cotas, ventana y grupo.</summary>
        static void TestSelectionFilters()
        {
            var pts = new List<EditPoint> {
                EP("1", 0, 0, 10, "LBD", "LBD", 1), EP("2", 10, 0, 20, "LBD I", "LBD", 1), EP("3", 20, 0, 30, "LEL,CAS", "LEL", 2),
                EP("4", 30, 0, double.NaN, "", "PUNTOS", 0), EP("5", 40, 0, 50, "ALB I,PT", "ALB", 3), EP("6", 50, 0, 60, "pte", "PTE", 3), EP("7", 5, 5, 25, "BR1", "BR", 4) };
            Func<PointQuery, string> n = q => Names(q.Apply(pts));
            Check(n(new PointQuery { Code = "LBD" }) == "1,2", "código exacto (y con sufijo ' I'): " + n(new PointQuery { Code = "LBD" }));
            Check(n(new PointQuery { Code = "lbd" }) == "1,2", "sin mayúsculas");
            Check(n(new PointQuery { Code = "CAS" }) == "3", "parte de un código compuesto con coma");
            Check(n(new PointQuery { Code = "PT" }) == "5", "parte final de un compuesto con sufijo en otra parte");
            Check(n(new PointQuery { Code = "L*" }) == "1,2,3", "comodín *");
            Check(n(new PointQuery { Code = "BR?" }) == "7", "comodín ?");
            Check(n(new PointQuery { Code = "LEL, ALB" }) == "3,5", "varios códigos separados por comas");
            Check(n(new PointQuery { Code = "" }) == "4", "código vacío: los puntos sin código");
            Check(n(new PointQuery { Code = "ZZZ" }) == "", "código que no existe");
            Check(n(new PointQuery { Levels = new List<int> { 3, 4 } }) == "5,6,7", "niveles");
            Check(n(new PointQuery { Levels = new List<int> { 0 } }) == "4", "nivel 0");
            Check(n(new PointQuery { Layer = "L*" }) == "1,2,3", "capa con comodín");
            Check(n(new PointQuery { Layer = "pte,alb" }) == "5,6", "varias capas");
            Check(n(new PointQuery { ZFrom = 20, ZTo = 50 }) == "2,3,5,7", "cotas entre 20 y 50 (incluidas; el punto sin Z queda fuera)");
            Check(n(new PointQuery { ZFrom = 50, ZTo = 20 }) == "2,3,5,7", "cotas invertidas");
            Check(n(new PointQuery { ZFrom = 55 }) == "6", "solo cota mínima");
            Check(n(new PointQuery { ZTo = 15 }) == "1", "solo cota máxima");
            Check(n(new PointQuery { Windows = new List<PointWindow> { PointWindow.Rect(0, 0, 20, 0.0001) } }) == "1,2,3", "ventana rectangular: borde incluido");
            Check(n(new PointQuery { Windows = new List<PointWindow> { PointWindow.Rect(20, -1, 0, 6) } }) == "1,2,3,7", "ventana con esquinas invertidas: " + n(new PointQuery { Windows = new List<PointWindow> { PointWindow.Rect(20, -1, 0, 6) } }));
            var tri = new PointWindow { X = new double[] { 0, 12, 0 }, Y = new double[] { -1, -1, 12 } };
            Check(n(new PointQuery { Windows = new List<PointWindow> { tri } }) == "1,2,7", "ventana poligonal (triángulo)");
            Check(n(new PointQuery { Windows = new List<PointWindow> { PointWindow.Rect(0, -1, 1, 1), PointWindow.Rect(49, -1, 51, 1) } }) == "1,6", "varias ventanas");
            Check(n(new PointQuery { Windows = new List<PointWindow>() }) == "1,2,3,4,5,6,7", "sin ventanas no filtra");
            Check(n(new PointQuery { GroupNames = new HashSet<string> { "2", "5", "99" } }) == "2,5", "grupo (nombres de punto; los que no existen se ignoran)");
            Check(n(new PointQuery { GroupNames = new HashSet<string>() }) == "", "grupo vacío no elige nada");
            // Combinación con «y»
            Check(n(new PointQuery { Code = "L*", Levels = new List<int> { 1 }, ZFrom = 15 }) == "2", "código y nivel y cota");
            Check(n(new PointQuery { Layer = "LBD", Invert = true }) == "3,4,5,6,7", "capa invertida");
            Check(n(new PointQuery { Numbers = "1-6", Code = "L*", Invert = true }) == "4,5,6,7", "números y código, invertido");
        }
    }
}
