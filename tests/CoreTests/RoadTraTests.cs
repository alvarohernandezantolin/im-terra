using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del formato .TRA (spec 020: RF-4, RF-9 a RF-14).</summary>
    static partial class Program
    {
        const string TraText =
            ("*C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.EJE\r\n") +
            ("*C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.SUP\r\n") +
            ("   0.000   -3.758 1233.718 " + RefProgram.Code + "\r\n") +
            ("   0.000   -2.216 1233.993 " + RefProgram.Code + "\r\n") +
            ("   0.000   -0.000 1234.047 " + RefProgram.Code + "\r\n") +
            ("   0.000    1.777 1234.013 " + RefProgram.Code + "\r\n") +
            ("   5.000   -3.345 1233.985 " + RefProgram.Code + "\r\n");

        static bool IsNegZero(double v) { return v == 0 && BitConverter.DoubleToInt64Bits(v) < 0; }

        /// <summary>T4.3 (RF-4): lectura de .TRA.</summary>
        static void TestRoadTraRead()
        {
            var d = TraFile.Parse(TraText, "Solera.TRA");
            Check(d.HeaderLines.Count == 2 && d.EjePath == ("C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.EJE") && d.SurfacePath == ("C:\\" + RefProgram.Product25 + "_Ejemplos\\Ejemplo08\\Solera.SUP"), "cabecera");
            Check(d.Profiles.Count == 2 && d.Issues.Count == 0 && d.RawLines.Count == 0, "dos perfiles sin avisos");
            Check(d.Profiles[0].Pk == 0 && d.Profiles[0].Points.Count == 4 && d.Profiles[1].Pk == 5 && d.Profiles[1].Points.Count == 1, "agrupación por PK");
            var p = d.Profiles[0].Points;
            Check(p[0].Offset == -3.758 && p[0].Elevation == 1233.718 && p[0].Layer == RefProgram.Code && p[0].Line == 3, "primer punto");
            Check(IsNegZero(p[2].Offset) && p[2].Elevation == 1234.047 && p[3].Offset == 1.777, "-0.000 conserva el signo");

            // Cabeceras de 0 y de 1 línea; capas distintas de la del terreno (también con espacios) y sin capa
            var h0 = TraFile.Parse("   0.000   -1.000   10.000 Eje\r\n   0.000    1.000   11.000 Capa uno\r\n   0.000    2.000   12.000\r\n", "h0.TRA");
            Check(h0.HeaderLines.Count == 0 && h0.EjePath == null && h0.Profiles.Count == 1, "sin cabecera");
            var pts = h0.Profiles[0].Points;
            Check(pts[0].Layer == "Eje" && pts[1].Layer == "Capa uno" && pts[2].Layer == null, "capas");
            var h1 = TraFile.Parse(("*C:\\x\\s.SUP\r\n   0.000   -1.000   10.000 " + RefProgram.Code + "\r\n"), "h1.TRA");
            Check(h1.EjePath == null && h1.SurfacePath == "C:\\x\\s.SUP", "solo superficie");

            // PK no consecutivos con el mismo valor: perfiles distintos (se respeta el orden del fichero)
            var rep = TraFile.Parse(("   0.000   -1.000   10.000 " + RefProgram.Code + "\r\n   5.000   -1.000   10.000 " + RefProgram.Code + "\r\n   0.000   -1.000   10.000 " + RefProgram.Code + "\r\n"), "rep.TRA");
            Check(rep.Profiles.Count == 3, "PK repetido no consecutivo");

            // Una línea marcada con * tras los datos (perfil incompleto según el manual, sin ejemplo real): aviso y se conserva
            var inc = TraFile.Parse(("   0.000   -1.000   10.000 " + RefProgram.Code + "\r\n*  5.000   -1.000   10.000 " + RefProgram.Code + "\r\n   5.000    1.000   11.000 " + RefProgram.Code + "\r\nsuelta\r\n"), "inc.TRA");
            Check(inc.Profiles.Count == 2 && inc.RawLines.Count == 2 && inc.RawLines[0].Text.StartsWith("*  5.000") && inc.RawLines[0].Position == 1
                  && inc.RawLines[1].Text == "suelta" && inc.RawLines[1].Position == 2 && inc.Issues.Count == 2 && inc.Issues[0].Line == 2, "líneas no reconocidas");

            // Errores de estructura
            AssertRoadError(() => TraFile.Parse(("   abc   -1.000   10.000 " + RefProgram.Code + "\r\n"), "e.TRA"), 1, "PK");
            AssertRoadError(() => TraFile.Parse(("   0.000   --1   10.000 " + RefProgram.Code + "\r\n"), "e.TRA"), 1, "desplazamiento");
            AssertRoadError(() => TraFile.Parse(("   0.000   -1.000   NaN " + RefProgram.Code + "\r\n"), "e.TRA"), 1, "cota");
            AssertRoadError(() => TraFile.Parse("", "v.TRA"), 0, "vacío");
            AssertRoadError(() => TraFile.Parse("*C:\\x\\e.EJE\r\n", "c.TRA"), 0, "puntos");

            RunRoadData(() =>
            {
                var s = TraFile.Read(Ex25(@"Ejemplo08\Resultados\Solera.TRA"));
                Check(s.HeaderLines.Count == 2 && s.Issues.Count == 0 && s.Profiles.Count > 10, "Solera.TRA");
                Check(s.Profiles.SelectMany(q => q.Points).Count(x => IsNegZero(x.Offset)) == 12, "Solera.TRA tiene 12 desplazamientos -0.000");
                Check(s.Profiles.All(q => q.Points.Zip(q.Points.Skip(1), (a, b) => a.Offset <= b.Offset).All(ok => ok)), "desplazamientos crecientes en cada perfil");
            });
            RunRoadPruebas(() =>
            {
                var t = TraFile.Read(Pruebas25("prueba_puntos.TRA"));
                Check(t.Profiles.Count == 66 && t.Profiles.Sum(q => q.Points.Count) == 983 && t.HeaderLines.Count == 2 && t.Issues.Count == 0, "prueba_puntos.TRA: " + t.Profiles.Count);
                Check(t.Profiles[0].Pk == 0 && t.Profiles.Last().Pk == 121.272 && t.Profiles.SelectMany(q => q.Points).Min(x => x.Offset) == -30, "prueba_puntos.TRA valores");
                string acc = Pruebas25("ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3\\Eje1.TRA");
                if (File.Exists(acc))
                {
                    var a = TraFile.Read(acc);
                    Check(a.HeaderLines.Count == 1 && a.SurfacePath == null && a.EjePath.Contains("ruta \u00f1and\u00fa \u00e1\u00e9\u00ed\u00f3\\Eje1.EJE"), "TRA con rutas acentuadas: " + a.EjePath);
                }
            });
        }
    }
}
