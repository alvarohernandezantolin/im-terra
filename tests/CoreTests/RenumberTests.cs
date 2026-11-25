using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string NameList(IEnumerable<EditPoint> pts) { return string.Join(",", pts.OrderBy(p => p.Name, Comparer<string>.Create(PointNames.Compare)).Select(p => p.Name)); }

        /// <summary>Spec 021, RF-7: renumerar con las dos reglas de el programa de referencia, choques, alfanuméricos y grupos.</summary>
        static void TestRenumber()
        {
            // Oráculo p7: respetando saltos (Punto inicial 2, nuevo inicio 1000): 2→1000, 3→1001, 5→1003…
            var p6 = ReadPointDump(P021("p6_capa_por_codigo.txt"));
            var r7 = Renumber.Apply(p6, new RenumberOptions { From = "2", NewStart = 1000, KeepGaps = true });
            Check(r7.Selected == 97 && r7.Modified.Count == 97 && r7.Warnings.Count == 0, "respetar saltos: " + r7.Modified.Count + " renumerados");
            var p7 = ApplyResult(p6, r7);
            CheckAgainstDump(p7, P021("p7_renum_1000_respetar.txt"), "renumerar respetando saltos (p7)");
            Check(r7.NameMap["2"] == "1000" && r7.NameMap["3"] == "1001" && r7.NameMap["5"] == "1003", "correspondencia de nombres");
            // Sin Punto inicial se toma el menor número
            Check(Names(Renumber.Apply(p6, new RenumberOptions { NewStart = 1000, KeepGaps = true }).Modified.Where(p => p.Tag.Equals(p6[p6.Count - 1].Tag))) == Renumber.Apply(p6, new RenumberOptions { From = "2", NewStart = 1000, KeepGaps = true }).Modified.First(p => p.Tag.Equals(p6[p6.Count - 1].Tag)).Name, "sin Punto inicial se usa el menor");

            // Oráculo p8: correlativo con incremento 10 desde 5 (1000→5, 1001→15, 1003→25…) sobre el estado p7
            var r8 = Renumber.Apply(p7, new RenumberOptions { NewStart = 5, Increment = 10 });
            var p8 = ApplyResult(p7, r8);
            CheckAgainstDump(p8, P021("p8_renum_5_inc10.txt"), "renumerar correlativo con incremento 10 (p8)");
            Check(r8.NameMap["1000"] == "5" && r8.NameMap["1001"] == "15" && r8.NameMap["1003"] == "25", "correlativo: 1000→5, 1001→15, 1003→25");

            // Rangos: Inicial y Final; los que quedan fuera no cambian; invertido
            var pts = new List<EditPoint> { EP("1", 0, 0, 0), EP("5", 0, 0, 0), EP("7", 0, 0, 0), EP("10", 0, 0, 0), EP("20", 0, 0, 0), EP("A5", 0, 0, 0) };
            var rr = Renumber.Apply(pts, new RenumberOptions { From = "5", To = "10", NewStart = 100, KeepGaps = true });
            Check(rr.Selected == 3 && Names(rr.Modified) == "100,102,105" && rr.NameMap["10"] == "105", "rango 5-10 respetando saltos: " + Names(rr.Modified));
            var rv = Renumber.Apply(pts, new RenumberOptions { From = "10", To = "5", NewStart = 100, KeepGaps = true });
            Check(Names(rv.Modified) == "100,102,105", "rango invertido");
            var ro = Renumber.Apply(pts, new RenumberOptions { To = "7", NewStart = 50, Increment = 3 });
            Check(rr.Warnings.Count == 0 && Names(ro.Modified) == "50,53,56", "solo Final: " + Names(ro.Modified));
            Check(Renumber.Apply(pts, new RenumberOptions { From = "100", NewStart = 1 }).Selected == 0, "rango sin puntos");

            // Alfanuméricos: no se renumeran (con la casilla desmarcada solo avisa)
            var ra = Renumber.Apply(pts, new RenumberOptions { NewStart = 1000, Increment = 1, IgnoreAlphanumeric = false });
            Check(ra.Modified.Count == 5 && ra.Warnings.Count == 1 && ra.Modified.All(p => p.Name != "A5"), "alfanuméricos: avisa y no los toca");
            Check(Renumber.Apply(pts, new RenumberOptions { NewStart = 1000 }).Warnings.Count == 0, "ignorados sin avisar");

            // Choques: con un punto fuera de la operación y entre los nuevos; no se aplica nada
            var rc = Renumber.Apply(pts, new RenumberOptions { From = "5", To = "7", NewStart = 10, KeepGaps = true });
            Check(rc.IsEmpty && rc.Warnings.Count == 1 && rc.Warnings[0].Contains("10") && rc.NameMap.Count == 0, "choque con el punto 10 que no entra: " + string.Join("|", rc.Warnings));
            var dup = new List<EditPoint> { EP("1", 0, 0, 0), EP("1", 1, 1, 1), EP("2", 2, 2, 2) };
            dup[1].Tag = "otro";
            var rd = Renumber.Apply(dup, new RenumberOptions { NewStart = 1, KeepGaps = true });
            Check(rd.IsEmpty && rd.Warnings.Count == 1, "respetando saltos, dos puntos con el mismo nombre chocan");
            var rdc = Renumber.Apply(dup, new RenumberOptions { NewStart = 10, Increment = 1 });
            Check(rdc.Modified.Count == 3 && Names(rdc.Modified) == "10,11,12", "correlativo: los nombres repetidos reciben números distintos");
            // Intercambiar nombres dentro de la operación no es un choque (2→3 y 3→2 con inicio distinto)
            var sw = new List<EditPoint> { EP("1", 0, 0, 0), EP("2", 0, 0, 0), EP("3", 0, 0, 0) };
            var rsw = Renumber.Apply(sw, new RenumberOptions { NewStart = 2, Increment = 1 });
            Check(rsw.Modified.Count == 3 && rsw.Warnings.Count == 0 && string.Join(",", rsw.Modified.Select(p => p.Name)) == "2,3,4", "desplazar un bloque de números sobre sí mismo es válido");

            // Entradas no válidas
            Check(Renumber.Apply(pts, new RenumberOptions { From = "x", NewStart = 1 }).Warnings.Count == 1, "Inicial no numérico");
            Check(Renumber.Apply(pts, new RenumberOptions { NewStart = 1, Increment = 0 }).Warnings.Count == 1 && Renumber.Apply(pts, new RenumberOptions { NewStart = 1, Increment = -5 }).IsEmpty, "incremento 0 o negativo");
            Check(Renumber.Apply(pts, new RenumberOptions { NewStart = -50, KeepGaps = true }).Warnings.Count == 1, "negativos");
            Check(Renumber.Apply(new EditPoint[0], new RenumberOptions { NewStart = 1 }).Selected == 0, "sin puntos");
            Check(Renumber.Apply(new[] { EP("1", 0, 0, 0) }, new RenumberOptions { NewStart = long.MaxValue, KeepGaps = false, Increment = 1 }).Modified.Count == 1, "un solo punto con un número muy grande");
            var big = Renumber.Apply(new[] { EP("1", 0, 0, 0), EP("2", 0, 0, 0) }, new RenumberOptions { NewStart = long.MaxValue, Increment = 5 });
            Check(big.IsEmpty && big.Warnings.Count == 1, "desbordamiento avisa");
            // Nombres que ya son los pedidos no entran
            var same = Renumber.Apply(new[] { EP("5", 0, 0, 0), EP("6", 0, 0, 0) }, new RenumberOptions { NewStart = 5 });
            Check(same.IsEmpty && same.Selected == 2, "ya están numerados así");

            // Los grupos siguen a los puntos al renumerar
            var groups = new PointGroups();
            string err;
            groups.TrySet("G1", new[] { "1000", "1001", "1003" }, out err);
            groups.RenamePoints(r8.NameMap);
            Check(string.Join(",", groups.Find("G1").Points) == "5,15,25", "el grupo se actualiza con la correspondencia de la renumeración");
        }
    }
}
