using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Construcción de rasantes y ficheros .RAS (spec 006c, RF-1 y RF-7).</summary>
    static partial class Program
    {
        /// <summary>T4 (RF-7): rasante desde vértices, con acuerdo automático, desde el terreno y con el marco del perfil.</summary>
        static void TestGradeBuild()
        {
            var pk = new[] { 0.0, 100, 200, 300 }; var z = new[] { 100.0, 102, 99, 101 };
            var g = GradeBuild.FromVertices(pk, z, 1000, false, false);
            Check(g.Vertices[1].Curve == GradeCurve.Parabolic && Near(g.Vertices[1].Tangent, 1000 * 0.05 / 2, 1e-9) && g.Vertices[0].Curve == GradeCurve.None && g.Vertices[3].Curve == GradeCurve.None, "acuerdo por defecto en los interiores");
            var big = GradeBuild.FromVertices(pk, z, 20000, false, true);
            Check(GradeCheck.Check(big, 0).Count == 0 && big.Vertices[1].Parameter < 20000 && Near(big.Vertices[1].Tangent, 50, 1e-6), "automático: reduce Kv hasta no solapar (T = " + big.Vertices[1].Tangent + ")");
            var auto = GradeBuild.FromVertices(pk, z, 0, true, true);
            Check(GradeCheck.Check(auto, 0).Count == 0 && auto.Vertices[2].Curve == GradeCurve.Circular, "automático con Kv 0: el máximo, circular");
            Check(GradeBuild.FromVertices(pk, z, 0, false, false).Vertices.All(v => v.Curve == GradeCurve.None), "sin acuerdos");
            Check(GradeThrows(() => GradeBuild.FromVertices(new[] { 0.0, 0 }, new[] { 1.0, 2 }, 0, false, false)) && GradeThrows(() => GradeBuild.FromVertices(new[] { 0.0 }, new[] { 1.0 }, 0, false, false)), "PK repetidos o un solo vértice: error");

            var terr = new[] { new ProfilePoint { Dist = 0, Z = 10 }, new ProfilePoint { Dist = 5, Z = double.NaN }, new ProfilePoint { Dist = 10, Z = 12 }, new ProfilePoint { Dist = 10, Z = 13 }, new ProfilePoint { Dist = 20, Z = 11 } };
            var t = GradeBuild.FromTerrain(terr, 1000, -0.5);
            Check(t.Vertices.Count == 3 && Near(t.Vertices[1].Pk, 1010, 0) && Near(t.Vertices[1].Elevation, 11.5, 0), "terreno: NaN y PK repetidos se saltan, PK inicial y desplazamiento de cota");

            var f = new ProfileFrame { OriginX = 500, OriginY = 200, Datum = 1230, Pk0 = 100, Exaggeration = 5 };
            double x, y, pk2, z2;
            f.ToDrawing(150, 1234, out x, out y); f.FromDrawing(x, y, out pk2, out z2);
            Check(Near(x, 550, 1e-12) && Near(y, 220, 1e-12) && Near(pk2, 150, 1e-12) && Near(z2, 1234, 1e-12), "marco del perfil: ida y vuelta");
            var d = GradeBuild.FromDrawingPoints(new[] { 500.0, 600, 700 }, new[] { 200.0, 230, 210 }, f, 0, false, false);
            Check(Near(d.Vertices[1].Pk, 200, 1e-12) && Near(d.Vertices[1].Elevation, 1236, 1e-12), "vértices desde puntos del dibujo");
            Check(GradeThrows(() => GradeBuild.FromDrawingPoints(new[] { 0.0, 1 }, new[] { 0.0, 1 }, new ProfileFrame { Exaggeration = 0 }, 0, false, false)), "marco no válido: error");
        }

        /// <summary>T4 (RF-1, RF-7): .RAS de 2, 6 y 8 campos, P/C, y Eje1.RAS generado desde Eje1.LON (oráculo de el programa de referencia).</summary>
        static void TestGradeFiles()
        {
            var g = GradeCircAsym();
            string text = RasFile.ToText(GradeRas.ToDocument(g));
            var back = GradeRas.FromDocument(RasFile.Parse(text, "x.RAS"));
            Check(GradeSame(g, back) && back.Vertices[1].Curve == GradeCurve.Circular && back.Vertices[2].HasExit && Near(back.Vertices[2].ExitParameter, 800, 0), "ida y vuelta con circular y asimétrico (8 campos)");
            var two = GradeRas.FromDocument(RasFile.Parse("     0.000   61.448 \r\n    22.430   69.206 \r\n", "Eje2.ras"));
            Check(two.Vertices.Count == 2 && two.Vertices.All(v => v.Curve == GradeCurve.None) && Near(two.Vertices[1].Elevation, 69.206, 0), "dos columnas: sin acuerdos");

            if (Pruebas25Dir == null) { Console.WriteLine("       (Eje1.RAS omitida: falta ITCP_PRUEBAS25)"); return; }
            if (!File.Exists(Pruebas25("Eje1.LON")) || !File.Exists(Pruebas25("Eje1.RAS"))) { Console.WriteLine("       (Eje1.RAS omitida: faltan Eje1.LON o Eje1.RAS en ITCP_PRUEBAS25)"); return; }
            var lon = LonFile.Read(Pruebas25("Eje1.LON"));
            var t = GradeBuild.FromTerrain(lon.Points.Select(p => new ProfilePoint { Dist = p.Pk, Z = p.Elevation }).ToList(), 0, 0);
            string got = RasFile.ToText(GradeRas.ToDocument(t));
            string want = File.ReadAllText(Pruebas25("Eje1.RAS"), System.Text.Encoding.GetEncoding(28591)).Replace("\r\n", "\n").Replace("\n", "\r\n");
            Check(t.Vertices.Count == 36 && got == want, "Eje1.RAS idéntico al de el programa de referencia generado desde Eje1.LON (" + t.Vertices.Count + " vértices)");
        }
    }
}
