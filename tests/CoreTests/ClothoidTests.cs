using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Clotoides en el eje (spec 006b): oráculos de el programa de referencia (Funciones_probadas §33 y Ejemplo03\Eje1.EJE) y propiedades.</summary>
    static partial class Program
    {
        static void ClotNodesMatch(System.Collections.Generic.List<EjeElement> got, EjeDocument oracle, string what, double tolXY = 1e-3, double tolGon = 1e-6)
        {
            bool ok = got.Count == oracle.Elements.Count;
            Check(ok, what + ": " + got.Count + " nodos en lugar de " + oracle.Elements.Count);
            if (!ok) return;
            for (int i = 0; i < got.Count; i++)
            {
                var g = got[i]; var o = oracle.Elements[i];
                Check(Near(g.Pk, o.Pk, tolXY) && Near(g.X, o.X, tolXY) && Near(g.Y, o.Y, tolXY) && Near(AxisMath.DiffGon(g.Azimuth, o.Azimuth), 0, tolGon)
                    && Near(g.ClothoidParameter, o.ClothoidParameter, 1e-6) && Near(g.Radius, o.Radius, 1e-6),
                    what + " nodo " + (i + 1) + ": " + g.Pk + "," + g.X + "," + g.Y + "," + g.Azimuth + ",A" + g.ClothoidParameter + ",R" + g.Radius
                    + " ≠ " + o.Pk + "," + o.X + "," + o.Y + "," + o.Azimuth + ",A" + o.ClothoidParameter + ",R" + o.Radius);
            }
        }

        /// <summary>T0/T4 (RF-3, RF-5): Adaptar a clotoide reproduce el eje de el programa de referencia (A 40, R 100, A 30) y Adaptar a recta lo deshace.</summary>
        static void TestClothoidInsertOracle()
        {
            if (Pruebas25Dir == null || Skip25) { Console.WriteLine("       (omitida: falta ITCP_PRUEBAS25)"); return; }
            var baseAxis = AxisEje.Read(Pruebas25("Eje1.EJE"));
            var got = AxisClothoid.Insert(baseAxis, 2, 100, 40, 30);
            ClotNodesMatch(got.ToNodes(), EjeFile.Read(Pruebas25("clot_A40_R100_A30.EJE")), "oráculo clot_A40_R100_A30");
            Check(got.Elements.Count == 9 - 1 && got.Elements[3].Kind == AxisKind.Clothoid && got.Elements[3].Entering && got.Elements[5].Kind == AxisKind.Clothoid && !got.Elements[5].Entering, "elementos: recta, recta, recta, clotoide, arco, clotoide…");
            var back = AxisClothoid.ToLine(got, 4);
            ClotNodesMatch(back.ToNodes(), EjeFile.Read(Pruebas25("Eje1.EJE")), "adaptar a recta devuelve el eje original", 1e-3, 1e-5);
        }

        /// <summary>T0/T3 (RF-2, RF-7): Ejemplo03\Eje1.EJE (14 nodos, 3 clotoides) se lee, es coherente y se reescribe con los mismos campos.</summary>
        static void TestClothoidEjemplo03()
        {
            string path = Ex25(@"Ejemplo03\Eje1.EJE");
            if (Skip25 || !File.Exists(path)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(path);
            var axis = AxisEje.Read(path);
            Check(axis.Elements.Count == 13 && axis.Elements.Count(e => e.Kind == AxisKind.Clothoid) == doc.Elements.Count(n => n.ClothoidParameter != 0), "13 elementos, con las clotoides del fichero: " + axis.Elements.Count);
            Check(axis.Issues.Count(i => i.Message.Contains("no coincide")) == 0, "coherencia nodo a nodo: " + string.Join("|", axis.Issues.Select(i => i.Message)));
            ClotNodesMatch(axis.ToNodes(), doc, "ida y vuelta de Ejemplo03/Eje1.EJE", 1e-6, 1e-6);
        }
    }
}
