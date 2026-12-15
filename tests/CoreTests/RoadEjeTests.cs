using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del formato .EJE (spec 020: RF-1, RF-2, RF-9, RF-10, RF-12, RF-13, RF-16).</summary>
    static partial class Program
    {
        /// <summary>Registro de elemento con el formato de columnas de referencia (se construye aparte del escritor con literales).</summary>
        const string EjeRec1 = "     0.00000000      335085.95782221     4084594.13214501    102.44211593      0.00000000      0.00000000";
        const string EjeRec2 = "    18.99449570      335104.93834404     4084593.40368217    102.44211593      0.00000000    -31.37500000";
        const string EjeRec3 = "    61.44254784      335136.49228510     4084616.80403191     16.31217396      0.00000000     23.00000000";
        const string EjeRec4 = "   105.65074198      335171.87073117     4084629.85938397    138.67656736     20.00000000      0.00000000";

        const string EjeWithHeader = ("* ES-" + RefProgram.Code + "3   80.000 0\r\n\r\n") + EjeRec1 + "\r\n" + EjeRec2 + "\r\n" + EjeRec3 + "\r\n" + EjeRec4 + "\r\n";
        const string EjeNoHeader = EjeRec1 + "\r\n" + EjeRec2 + "\r\n" + EjeRec3 + "\r\n";

        /// <summary>T5.1 (RF-1): lectura de la cabecera y los elementos del .EJE.</summary>
        static void TestRoadEjeRead()
        {
            var d = EjeFile.Parse(EjeWithHeader, "Eje1.EJE");
            Check(d.HasHeader && d.Norm == ("ES-" + RefProgram.Code + "3") && d.Speed == 80 && d.Extra == "0" && d.Elements.Count == 4 && d.Issues.Count == 0 && d.Alignments.Count == 0, "con cabecera");
            var e = d.Elements[1];
            Check(e.Pk == 18.9944957 && e.X == 335104.93834404 && e.Y == 4084593.40368217 && e.Azimuth == 102.44211593 && e.ClothoidParameter == 0 && e.Radius == -31.375 && e.Line == 4, "segundo elemento");
            var c = d.Elements[3];
            Check(c.ClothoidParameter == 20 && c.Radius == 0 && c.Azimuth == 138.67656736, "clotoide de salida");

            // Sin cabecera ni línea en blanco inicial
            var n = EjeFile.Parse(EjeNoHeader, "Solera.EJE");
            Check(!n.HasHeader && n.Norm == null && n.Elements.Count == 3 && n.Elements[0].Line == 1, "sin cabecera");

            // Otras cabeceras y velocidades; PK inicial distinto de 0
            var h = EjeFile.Parse("* ES-31IC-1   60.000 0\r\n\r\n    100.00000000        1.00000000        2.00000000      3.00000000      0.00000000      0.00000000\r\n", "h.EJE");
            Check(h.Norm == "ES-31IC-1" && h.Speed == 60 && h.Elements[0].Pk == 100 && h.Elements[0].Azimuth == 3, "ES-31IC-1 y PK inicial 100");

            // Cabecera que no encaja (se conserva y se avisa), línea de otro tipo (se conserva) y líneas en blanco (se ignoran)
            var odd = EjeFile.Parse("* algo raro\r\n\r\n" + EjeRec1 + "\r\nsuelta\r\n\r\n" + EjeRec2 + "\r\n", "odd.EJE");
            Check(odd.HasHeader && odd.Norm == null && odd.HeaderRaw == "* algo raro" && odd.Issues.Count == 2 && odd.Issues[0].Line == 1, "cabecera no reconocida");
            Check(odd.Elements.Count == 2 && odd.RawLines.Count == 1 && odd.RawLines[0].Text == "suelta" && odd.RawLines[0].Position == 1 && odd.Issues[1].Line == 4, "línea no reconocida");
            // Un «*» en cualquier otra posición no es cabecera
            var star = EjeFile.Parse(EjeRec1 + "\r\n* comentario\r\n" + EjeRec2 + "\r\n", "star.EJE");
            Check(!star.HasHeader && star.RawLines.Count == 1 && star.Issues.Count == 1, "asterisco fuera de la cabecera");

            // Errores de estructura
            AssertRoadError(() => EjeFile.Parse(EjeRec1.Replace("335085.95782221", "abc") + "\r\n", "e.EJE"), 1, "X");
            AssertRoadError(() => EjeFile.Parse(EjeRec1.Replace("102.44211593", "NaN") + "\r\n", "e.EJE"), 1, "azimut");
            AssertRoadError(() => EjeFile.Parse("", "v.EJE"), 0, "vacío");
            AssertRoadError(() => EjeFile.Parse(("* ES-" + RefProgram.Code + "3   80.000 0\r\n\r\n"), "c.EJE"), 0, "elementos");

            RunRoadData(() =>
            {
                var r = EjeFile.Read(Ex25(@"Ejemplo03\Eje1.EJE"));
                Check(r.HasHeader && r.Norm == ("ES-" + RefProgram.Code + "3") && r.Speed == 80 && r.Elements.Count == 14 && r.Issues.Count == 0 && r.Alignments.Count == 0, "Ejemplo03\\Eje1.EJE");
                Check(r.Elements[0].X == 335085.95782221 && r.Elements[0].Y == 4084594.13214501 && r.Elements[1].Radius == -31.375 && r.Elements[5].ClothoidParameter == 45 && r.Elements[5].Radius == -50, "valores de Ejemplo03");
                var s = EjeFile.Read(Ex25(@"Ejemplo11\Solera.EJE"));
                Check(!s.HasHeader && s.Elements.Count > 5 && s.Issues.Count == 0 && s.Elements[0].Pk == 0, "Ejemplo11\\Solera.EJE sin cabecera");
            });
        }
    }
}
