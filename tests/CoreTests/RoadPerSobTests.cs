using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de lectura de .PER y .SOB (spec 020: RF-6, RF-12, RF-13).</summary>
    static partial class Program
    {
        const string PerText =
            "   0.000 -2.000 -2.000 B\r\n" +
            "   3.318 -2.000 -2.000 B\r\n" +
            "  11.318 -2.000  0.000\r\n" +
            "  22.088 -4.070  4.070\r\n" +
            "   8.000 -10.885 10.885\r\n" +
            "  37.349  0.000 -2.000\r\n" +
            "  40.000 -0.000 -0.000\r\n";

        /// <summary>T6.1 (RF-6): lectura de peraltes (.PER) y sobreanchos (.SOB).</summary>
        static void TestRoadPerSobRead()
        {
            var d = PerFile.Parse(PerText, "solera.PER");
            Check(d.Rows.Count == 7 && d.Issues.Count == 0 && d.RawLines.Count == 0, "siete filas sin avisos");
            Check(d.Rows[0].Pk == 0 && d.Rows[0].Left == -2 && d.Rows[0].Right == -2 && d.Rows[0].Mark == "B" && d.Rows[0].Line == 1, "fila con marca B");
            Check(d.Rows[2].Left == -2 && d.Rows[2].Right == 0 && d.Rows[2].Mark == null, "fila sin marca");
            Check(d.Rows[4].Pk == 8 && d.Rows[4].Left == -10.885 && d.Rows[4].Right == 10.885, "valores de dos cifras enteras");
            Check(IsNegZero(d.Rows[6].Left) && IsNegZero(d.Rows[6].Right), "-0.000 conserva el signo");

            // Marca desconocida: aviso y se conserva; línea que no encaja: aviso y se conserva en su posición
            var u = PerFile.Parse("   0.000 -2.000 -2.000 X\r\nsuelta\r\n   5.000 -2.000 -2.000\r\n", "u.PER");
            Check(u.Rows[0].Mark == "X" && u.Rows.Count == 2 && u.RawLines.Count == 1 && u.RawLines[0].Text == "suelta" && u.RawLines[0].Position == 1
                  && u.Issues.Count == 2 && u.Issues[0].Line == 1 && u.Issues[1].Line == 2, "marca y línea no reconocidas");
            AssertRoadError(() => PerFile.Parse("   0.000 abc -2.000\r\n", "e.PER"), 1, "izquierdo");
            AssertRoadError(() => PerFile.Parse("   0.000 -2.000 NaN B\r\n", "e.PER"), 1, "derecho");
            AssertRoadError(() => PerFile.Parse("", "v.PER"), 0, "vacío");
            AssertRoadError(() => PerFile.Parse("\r\n", "b.PER"), 0, "filas");

            var s = SobFile.Parse("    0.000  0.000  0.000\r\n   58.849  0.135  0.135\r\n  123.385  0.046  0.046\r\n", "Solera.SOB");
            Check(s.Rows.Count == 3 && s.Issues.Count == 0 && s.Rows[1].Pk == 58.849 && s.Rows[1].Left == 0.135 && s.Rows[1].Right == 0.135, "SOB");
            var su = SobFile.Parse("    0.000  0.000  0.000\r\n1 2\r\n", "su.SOB");
            Check(su.Rows.Count == 1 && su.RawLines.Count == 1 && su.Issues.Count == 1, "SOB con línea no reconocida");
            AssertRoadError(() => SobFile.Parse("    0.000  x  0.000\r\n", "e.SOB"), 1, "izquierdo");
            AssertRoadError(() => SobFile.Parse("", "v.SOB"), 0, "vacío");

            RunRoadData(() =>
            {
                var pers = FilesWithExt(Examples25Dir, ".PER", true);
                var sobs = FilesWithExt(Examples25Dir, ".SOB", true);
                Check(pers.Length == 5 && sobs.Length == 3, "se esperaban 5 .PER y 3 .SOB y hay " + pers.Length + " y " + sobs.Length);
                foreach (string f in pers) { var p = PerFile.Read(f); Check(p.Issues.Count == 0 && p.RawLines.Count == 0 && p.Rows.Count > 2, "avisos en " + f + ": " + string.Join("; ", p.Issues)); }
                foreach (string f in sobs) { var p = SobFile.Read(f); Check(p.Issues.Count == 0 && p.RawLines.Count == 0 && p.Rows.Count > 2, "avisos en " + f + ": " + string.Join("; ", p.Issues)); }
                var solera = PerFile.Read(Ex25(@"Ejemplo11\solera.PER"));
                Check(solera.Rows.Count == 39 && solera.Rows.Count(r => r.Mark == "B") == 9, "solera.PER: 39 filas y 9 con marca B");
                var sob = SobFile.Read(Ex25(@"Ejemplo11\Solera.SOB"));
                Check(sob.Rows.Count == 16 && sob.Rows[2].Pk == 58.849 && sob.Rows[2].Left == 0.135, "Solera.SOB: 16 filas");
                var izq = PerFile.Read(Ex25(@"Ejemplo14\resultado\Eje1-Eje2-Final-Izquierda\Eje1-Eje2-Final-Izquierda.PER"));
                Check(izq.Rows.Count == 25 && izq.Rows.Any(r => r.Left == -10.885 || r.Right == 10.885) && izq.Rows.Count(r => IsNegZero(r.Left) || IsNegZero(r.Right)) > 0, "PER de Ejemplo14 (valores amplios y -0.000)");
            });
            RunRoadPruebas(() =>
            {
                // Lo que genera el programa de referencia desde Solera.EJE coincide con los ficheros de el editor del programa de referencia
                RunRoadData(() =>
                {
                    var a = PerFile.Read(Ex25(@"Ejemplo11\solera.PER")); var b = PerFile.Read(Pruebas25("Solera_generado.PER"));
                    Check(a.Rows.Count == b.Rows.Count && a.Rows.Zip(b.Rows, (x, y) => x.Pk == y.Pk && x.Left == y.Left && x.Right == y.Right && x.Mark == y.Mark).All(ok => ok), "Solera_generado.PER ≡ solera.PER");
                    var c = SobFile.Read(Ex25(@"Ejemplo11\Solera.SOB")); var e = SobFile.Read(Pruebas25("Solera_gen_turismo.SOB"));
                    Check(c.Rows.Count == e.Rows.Count && c.Rows.Zip(e.Rows, (x, y) => x.Pk == y.Pk && x.Left == y.Left && x.Right == y.Right).All(ok => ok), "Solera_gen_turismo.SOB ≡ Solera.SOB");
                });
                var cam = SobFile.Read(Pruebas25("Solera_gen_camion_articulado.SOB"));
                Check(cam.Rows.Count == 16 && cam.Issues.Count == 0, "SOB de camión articulado");
            });
        }
    }
}
