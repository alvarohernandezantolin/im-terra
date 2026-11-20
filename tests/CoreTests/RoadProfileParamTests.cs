using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de lectura de .lgn y .tgn (spec 020: RF-8).</summary>
    static partial class Program
    {
        const string TgnText =
            "C:\\datos\\Eje2Malla_1.TRA\r\nC:\\datos\\Eje2.eje\r\nC:\\datos\\Malla_1.mde\r\n" +
            "0.000\t428.476\t80.000\t20.000\t0\r\n1\t1\t20.000\t20.000\r\n1\r\n\r\n";

        const string LgnText =
            "C:\\datos\\Eje1.LON\r\nC:\\datos\\Eje1.EJE\r\nC:\\datos\\prueba.SUP\r\n" +
            "0.000\r\n0\t0.000\t0.000\r\n0\t45.030\t52.810\r\n1\t1\r\n 0\t10.000\r\n0\r\n";

        /// <summary>T6.3 (RF-8): los parámetros de generación de perfiles se entregan como rutas y valores, sin interpretar.</summary>
        static void TestRoadProfileParamRead()
        {
            var t = ProfileParamFile.Parse(TgnText, "x.tgn");
            Check(t.Paths.Count == 3 && t.Paths[0] == "C:\\datos\\Eje2Malla_1.TRA" && t.Paths[1] == "C:\\datos\\Eje2.eje" && t.Paths[2] == "C:\\datos\\Malla_1.mde", "rutas del .tgn");
            Check(t.Kind == ProfileParamKind.Cross && t.Issues.Count == 0 && t.RawLines.Count == 0, "tipo transversal sin avisos");
            Check(t.ValueLines.Count == 3 && t.ValueLines[0].SequenceEqual(new[] { 0, 428.476, 80, 20, 0 }) && t.ValueLines[1].SequenceEqual(new double[] { 1, 1, 20, 20 })
                  && t.ValueLines[2].SequenceEqual(new double[] { 1 }), "valores del .tgn");

            var l = ProfileParamFile.Parse(LgnText, "x.lgn");
            Check(l.Kind == ProfileParamKind.Longitudinal && l.ValueLines.Count == 6 && l.ValueLines[2].SequenceEqual(new[] { 0, 45.03, 52.81 }) && l.ValueLines[4].SequenceEqual(new double[] { 0, 10 }), "valores del .lgn (línea con espacio inicial)");

            // En estos ficheros los espacios de las rutas se conservan; la codificación puede ser ANSI (las dos primeras) o UTF-8 (la tercera)
            var acc = ProfileParamFile.Parse("C:\\a b\\ruta \u00f1.TRA\r\nC:\\a b\\ruta \u00f1.EJE\r\nC:\\a b\\ruta \u00c3\u00b1.SUP\r\n0.000\r\n", "acc.tgn");
            Check(acc.Paths[0] == "C:\\a b\\ruta \u00f1.TRA" && acc.Paths[1] == "C:\\a b\\ruta \u00f1.EJE" && acc.Paths[2] == "C:\\a b\\ruta \u00f1.SUP", "rutas con espacios y acentos: " + string.Join(" | ", acc.Paths));
            Check(acc.RawPathLines[2] == "C:\\a b\\ruta \u00c3\u00b1.SUP", "texto bruto de las rutas conservado");

            // Línea de valores no numérica: aviso y se conserva; tipo desconocido
            var o = ProfileParamFile.Parse("a.xyz\r\nb.EJE\r\nc.SUP\r\n0.000\r\nabc\t1\r\n", "o.lgn");
            Check(o.Kind == ProfileParamKind.Unknown && o.ValueLines.Count == 1 && o.RawLines.Count == 1 && o.RawLines[0].Text == "abc\t1" && o.RawLines[0].Position == 1
                  && o.Issues.Count == 1 && o.Issues[0].Line == 5, "línea no numérica");
            AssertRoadError(() => ProfileParamFile.Parse("", "v.tgn"), 0, "vacío");
            AssertRoadError(() => ProfileParamFile.Parse("a.TRA\r\nb.EJE\r\n", "c.tgn"), 0, "rutas");

            RunRoadPruebas(() =>
            {
                var e = ProfileParamFile.Read(Pruebas25("Eje1.lgn"));
                Check(e.Kind == ProfileParamKind.Longitudinal && e.Paths[0].EndsWith("Eje1.LON") && e.Paths[1].EndsWith("Eje1.EJE") && e.Paths[2].EndsWith("prueba_puntos.SUP"), "Eje1.lgn");
                Check(e.ValueLines.Count == 6 && e.ValueLines[2].SequenceEqual(new[] { 0, 45.03, 52.81 }) && e.Issues.Count == 0, "Eje1.lgn valores");
                var g = ProfileParamFile.Read(Pruebas25("prueba_puntos.tgn"));
                Check(g.Kind == ProfileParamKind.Cross && g.ValueLines[0].SequenceEqual(new[] { 0, 121.272, 30, 30, 0 }) && g.Issues.Count == 0, "prueba_puntos.tgn");
                string folder = "ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3";
                string accLgn = Pruebas25(folder + "\\Eje1.lgn");
                if (File.Exists(accLgn))
                {
                    var a = ProfileParamFile.Read(accLgn);
                    Check(a.Paths.All(p => p.Contains(folder)), "rutas acentuadas del .lgn: " + string.Join(" | ", a.Paths));
                }
            });
            RunRoadData(() =>
            {
                string[] tgns = FilesWithExt(Examples25Dir, ".tgn", true);
                Check(tgns.Length == 2 && FilesWithExt(Examples25Dir, ".lgn", true).Length == 0, "los ejemplos traen 2 .tgn y ningún .lgn");
                foreach (string f in tgns)
                {
                    var d = ProfileParamFile.Read(f);
                    Check(d.Kind == ProfileParamKind.Cross && d.Issues.Count == 0 && d.Paths[0].EndsWith(".TRA") && d.Paths[2].EndsWith(".mde") && d.ValueLines.Count == 3, "tgn de Ejemplo07: " + f);
                }
            });
        }
    }
}
