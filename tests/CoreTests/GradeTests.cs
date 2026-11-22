using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de la rasante (spec 006c): oráculos de el programa de referencia (Solera.RAS y §32 de Funciones_probadas).</summary>
    static partial class Program
    {
        static GradeLine GradeCircAsym()
        {
            // _pruebas\Rasante_circular_asimetrica.RAS: 0/100, 100/102 circular R 1000, 200/99 parabólico asimétrico Kv 1500/800, 300/101
            var g = new GradeLine();
            g.Vertices.Add(new GradeVertex(0, 100));
            g.Vertices.Add(new GradeVertex(100, 102) { Curve = GradeCurve.Circular, Parameter = 1000, Tangent = 24.999, Sag = 0.312 });
            g.Vertices.Add(new GradeVertex(200, 99) { Curve = GradeCurve.Parabolic, Parameter = 1500, Tangent = 37.5, Sag = 0.469, HasExit = true, ExitParameter = 800, ExitTangent = 20 });
            g.Vertices.Add(new GradeVertex(300, 101));
            return g;
        }

        static void GradeNear(GradeLine g, double pk, double z, double slope, string what)
        {
            double ez = GradeQuery.ElevationAt(g, pk), es = GradeQuery.SlopeAt(g, pk);
            Check(Math.Abs(ez - z) <= 1.5e-3, what + " PK " + pk + ": cota " + ez + " ≠ " + z);
            if (!double.IsNaN(slope)) Check(Math.Abs(es - slope) <= 1.5e-5, what + " PK " + pk + ": pendiente " + es + " ≠ " + slope);
        }

        /// <summary>T0/T1 (RF-1 a RF-3): evaluación con las 21 filas del listado de el programa de referencia (circular y asimétrico).</summary>
        static void TestGradeEvalOracles()
        {
            var g = GradeCircAsym();
            double n = double.NaN;
            GradeNear(g, 0, 100.000, 0.02, "recta"); GradeNear(g, 20, 100.400, 0.02, "recta"); GradeNear(g, 40, 100.800, 0.02, "recta"); GradeNear(g, 60, 101.200, 0.02, "recta");
            GradeNear(g, 75.001, 101.500, 0.02, "circular tangencia entrada");
            GradeNear(g, 80, 101.588, 0.015001, "circular"); GradeNear(g, 100, 101.688, -0.004999, "circular vértice");
            GradeNear(g, 120, 101.388, -0.024999, "circular"); GradeNear(g, 124.999, 101.250, -0.029998, "circular tangencia salida");
            GradeNear(g, 140, 100.800, -0.03, "recta");
            GradeNear(g, 162.5, 100.125, -0.03, "asim. entrada"); GradeNear(g, 180, 99.702, -0.018333, "asim.");
            GradeNear(g, 200, 99.469, -0.005, "asim. vértice"); GradeNear(g, 220, 99.502, 0.008333, "asim."); GradeNear(g, 237.5, 99.750, 0.02, "asim. salida");
            GradeNear(g, 240, 99.800, 0.02, "recta"); GradeNear(g, 260, 100.200, 0.02, "recta"); GradeNear(g, 280, 100.600, 0.02, "recta"); GradeNear(g, 300, 101.000, 0.02, "recta");
            Check(double.IsNaN(GradeQuery.ElevationAt(g, -1)) && double.IsNaN(GradeQuery.ElevationAt(g, 301)), "fuera del rango: NaN");
        }

        /// <summary>T0/T1/T4 (RF-1 a RF-3): Solera.RAS reconstruido desde PK, cota y Kv, y cotas del listado de el programa de referencia.</summary>
        static void TestGradeSolera()
        {
            if (Skip25 || !File.Exists(Ex25(@"Ejemplo11\Solera.RAS"))) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = RasFile.Read(Ex25(@"Ejemplo11\Solera.RAS"));
            var g = GradeRas.FromDocument(doc);
            Check(g.Vertices.Count == 7, "Solera: 7 vértices");
            GradeNear(g, 50, 1233.809, double.NaN, "Solera"); GradeNear(g, 100, 1233.331, double.NaN, "Solera"); GradeNear(g, 300, 1234.893, double.NaN, "Solera");
            GradeNear(g, 13.739, 1234.047 + 0.008238 * 13.739, 0.008238, "Solera tangencia");
            GradeNear(g, 315.143060, 1235.000, double.NaN, "Solera vértice 315,143"); GradeNear(g, 21.027291, 1234.220228 - 0.041, -0.00297406, "Solera vértice 21,027 (pendiente media)");
            // reconstruir desde PK, cota y Kv: tangente y flecha como las del fichero (1 mm)
            var b = new GradeLine();
            foreach (var v in doc.Vertices)
                b.Vertices.Add(new GradeVertex(v.Pk, v.Elevation) { Curve = v.Parameter == 0 ? GradeCurve.None : GradeCurve.Parabolic, Parameter = v.Parameter });
            for (int i = 0; i < b.Vertices.Count; i++) GradeCurves.Refresh(b, i);
            for (int i = 0; i < b.Vertices.Count; i++)
                Check(Math.Abs(b.Vertices[i].Tangent - doc.Vertices[i].Tangent) < 5.1e-4 && Math.Abs(b.Vertices[i].Sag - doc.Vertices[i].Sag) < 5.1e-4,
                    "Solera vértice " + (i + 1) + ": T " + b.Vertices[i].Tangent + " F " + b.Vertices[i].Sag);
            string text = RasFile.ToText(GradeRas.ToDocument(b));
            Check(text == File.ReadAllText(Ex25(@"Ejemplo11\Solera.RAS"), System.Text.Encoding.GetEncoding(28591)).Replace("\r\n", "\n").Replace("\n", "\r\n"), "Solera.RAS escrito idéntico byte a byte");
        }

        /// <summary>T1.4 (RF-2, RF-3): relaciones Kv/T/F en los dos sentidos y continuidad de cota y pendiente en las tangencias.</summary>
        static void TestGradeProperties()
        {
            double g1 = 0.03, g2 = -0.045;
            double t = GradeCurves.TangentFromKv(800, g1, g2);
            Check(Near(GradeCurves.KvFromTangent(t, g1, g2), 800, 1e-9) && Near(GradeCurves.TangentFromSag(GradeCurves.SagFromTangent(t, 800), 800), t, 1e-9), "Kv ↔ T ↔ F en los dos sentidos");
            double tr = GradeCurves.TangentFromRadius(1200, g1, g2);
            Check(Near(GradeCurves.RadiusFromTangent(tr, g1, g2), 1200, 1e-8), "R ↔ T en los dos sentidos");
            Check(GradeCurves.KvFromTangent(5, 0.01, 0.01) == 0 && GradeCurves.RadiusFromTangent(5, 0.01, 0.01) == 0, "Δi = 0: sin acuerdo");

            foreach (var kind in new[] { GradeCurve.Parabolic, GradeCurve.Circular })
            {
                var g = new GradeLine();
                g.Vertices.Add(new GradeVertex(0, 100));
                g.Vertices.Add(new GradeVertex(200, 106) { Curve = kind, Parameter = 1000 });
                g.Vertices.Add(new GradeVertex(400, 97));
                for (int i = 0; i < 3; i++) GradeCurves.Refresh(g, i);
                double ts = g.CurveStart(1), te = g.CurveEnd(1);
                double e = 1e-6;
                double zA = GradeQuery.ElevationAt(g, ts - e), zB = GradeQuery.ElevationAt(g, ts + e);
                Check(Math.Abs(zA - zB) < 1e-4, kind + ": cota continua en la tangencia de entrada");
                double sA = GradeQuery.SlopeAt(g, ts - e), sB = GradeQuery.SlopeAt(g, ts + e);
                Check(Math.Abs(sA - sB) < 1e-5, kind + ": pendiente continua en la entrada");
                double zC = GradeQuery.ElevationAt(g, te - e), zD = GradeQuery.ElevationAt(g, te + e);
                Check(Math.Abs(zC - zD) < (kind == GradeCurve.Circular ? 1e-3 : 1e-4), kind + ": cota continua en la salida");
                Check(Math.Abs(GradeQuery.SlopeAt(g, te - e) - GradeQuery.SlopeAt(g, te + e)) < 1e-4, kind + ": pendiente continua en la salida (1e-4)");
            }
        }
    }
}
