using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Cubicación: capas de volúmenes (RF-13). el programa de referencia no muestra el reparto (solo sale por su listado externo), así que
    /// se prueba el diseño propio: «Separación» = profundidad acumulada desde la primera superficie.
    /// </summary>
    static partial class Program
    {
        static VolumeResult rn0(ISurface a, ISurface b) => VolumeEngine.Compute(a, b, new VolumeOptions());

        static VolumeLayer VL(string name, double depth) => new VolumeLayer { Name = name, Depth = depth };

        static void TestVolumeLayers()
        {
            var terrain = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var lower = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);   // desmonte uniforme de 1 m (100 m²)
            var higher = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 12); // terraplén uniforme de 2 m

            // Desmonte de 1 m: la capa «A» hasta 0,4 m, «B» de 0,4 a 1,0 m y «C» de 1,0 a 3,0 m (vacía)
            var o = new VolumeOptions { CutLayers = new List<VolumeLayer> { VL("A", 0.4), VL("B", 1.0), VL("C", 3.0) } };
            var r = VolumeEngine.Compute(terrain, lower, o);
            Check(r.CutLayers.Count == 3 && r.FillLayers.Count == 0, "capas del resultado");
            Check(r.CutLayers[0].Name == "A" && r.CutLayers[1].Name == "B" && r.CutLayers[2].Name == "C", "orden de las capas");
            VolNear(r.CutLayers[0].Volume, 40, 1e-9, "capa A"); VolNear(r.CutLayers[1].Volume, 60, 1e-9, "capa B"); VolNear(r.CutLayers[2].Volume, 0, 1e-12, "capa C");
            VolNear(r.CutRest, 0, 1e-12, "sin resto"); VolNear(r.Cut, 100, 1e-9, "el total no cambia");

            // El reparto se hace ordenando por profundidad (da igual el orden de la lista) y lo que pasa de la última va al «resto»
            var o2 = new VolumeOptions
            {
                CutLayers = new List<VolumeLayer> { VL("Honda", 0.8), VL("Somera", 0.25) },
                FillLayers = new List<VolumeLayer> { VL("T1", 0.5), VL("T2", 1.5) }
            };
            var r2 = VolumeEngine.Compute(terrain, lower, o2);
            Check(r2.CutLayers[0].Name == "Somera" && r2.CutLayers[1].Name == "Honda", "ordenadas por profundidad");
            VolNear(r2.CutLayers[0].Volume, 25, 1e-9, "capa somera"); VolNear(r2.CutLayers[1].Volume, 55, 1e-9, "capa honda"); VolNear(r2.CutRest, 20, 1e-9, "resto del desmonte");
            var f2 = VolumeEngine.Compute(terrain, higher, o2);
            VolNear(f2.FillLayers[0].Volume, 50, 1e-9, "T1"); VolNear(f2.FillLayers[1].Volume, 100, 1e-9, "T2"); VolNear(f2.FillRest, 50, 1e-9, "resto del terraplén");
            VolNear(f2.FillLayers.Sum(x => x.Volume) + f2.FillRest, f2.FillRaw, 1e-9, "capas + resto = terraplén calculado");

            // Cuña: Δ = 0,1·x (hasta 1,05 m): la suma de capas y resto es el volumen calculado
            var wedge = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 5 + 0.1 * x);
            var flat = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 5);
            var ow = new VolumeOptions { CutLayers = new List<VolumeLayer> { VL("a", 0.3), VL("b", 0.6), VL("c", 0.9) } };
            var rw = VolumeEngine.Compute(wedge, flat, ow);
            VolNear(rw.CutLayers.Sum(x => x.Volume) + rw.CutRest, rw.CutRaw, 1e-6, "cuña: capas + resto = desmonte calculado");
            VolNear(rw.CutLayers[0].Volume, 0.3 * (100 - 10), 1e-4, "cuña: la capa de 0,3 m recibe 0,3 en las columnas con Δ ≥ 0,3 y Δ en las otras");

            // Con factor: cada capa se multiplica por el factor; el volumen inicial va solo al total
            var of = new VolumeOptions { CutFactor = 2, InitialCut = 7, CutLayers = new List<VolumeLayer> { VL("A", 0.4), VL("B", 1.0) } };
            var rf = VolumeEngine.Compute(terrain, lower, of);
            VolNear(rf.CutLayers[0].Volume, 80, 1e-9, "capa A con factor 2"); VolNear(rf.CutLayers[1].Volume, 120, 1e-9, "capa B con factor 2"); VolNear(rf.Cut, 207, 1e-9, "total con factor e inicial");

            // El informe y el CSV incluyen el reparto por capas
            string text = VolumeReport.ToText(r2, o2, "a", "b", new DateTime(2026, 11, 20));
            VolHas(text, "Desmonte por capas de volúmenes"); VolHas(text, "Somera (hasta 0.250 m): 25.000 m³"); VolHas(text, "Honda (hasta 0.800 m): 55.000 m³");
            VolHas(text, "Resto (por debajo de la última capa): 20.000 m³");
            string csv = VolumeReport.ToResultsCsv(r2, o2, "a", "b", new DateTime(2026, 11, 20));
            VolHas(csv, "Desmonte capa Somera (hasta 0.250 m);25.000;m³"); VolHas(csv, "Desmonte resto;20.000;m³");
            Check(!VolumeReport.ToText(rn0(terrain, lower), new VolumeOptions(), "a", "b", DateTime.Now).Contains("por capas"), "sin capas no hay sección");

            // Validación: profundidades no válidas o repetidas; nombres en blanco
            VolExpectError("profundidad 0", new VolumeOptions { CutLayers = new List<VolumeLayer> { VL("A", 0) } }.Validate, "capa");
            VolExpectError("profundidad negativa", new VolumeOptions { FillLayers = new List<VolumeLayer> { VL("A", -1) } }.Validate, "capa");
            VolExpectError("profundidad NaN", new VolumeOptions { CutLayers = new List<VolumeLayer> { VL("A", double.NaN) } }.Validate, "capa");
            VolExpectError("profundidades repetidas", new VolumeOptions { CutLayers = new List<VolumeLayer> { VL("A", 1), VL("B", 1) } }.Validate, "capa");
            VolExpectError("capa sin nombre", new VolumeOptions { CutLayers = new List<VolumeLayer> { VL("", 1) } }.Validate, "capa");

            // Sin capas: listas vacías y resto = 0; con el método exacto no se admiten
            var rn = VolumeEngine.Compute(terrain, lower, new VolumeOptions());
            Check(rn.CutLayers.Count == 0 && rn.FillLayers.Count == 0 && rn.CutRest == 0, "sin capas");
            var tri = VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10); var tri2 = VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 9);
            VolExpectError("capas con el método exacto", () => VolumeEngine.Compute(tri, tri2, new VolumeOptions { Method = VolumeMethod.ExactTin, CutLayers = new List<VolumeLayer> { VL("A", 1) } }), "método de mallas");
        }

        static void TestVolumeLayersExample()
        {
            // Ejemplo03: el reparto de las capas suma el volumen calculado (internamente coherente; sin referencia de el programa de referencia)
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var o = new VolumeOptions
            {
                CutLayers = new List<VolumeLayer> { VL("AB", 0.5), VL("A", 1.0), VL("ABC", 3.0) },
                FillLayers = new List<VolumeLayer> { VL("T1", 2.0), VL("T2", 5.0) }
            };
            var r = VolumeEngine.Compute(a, b, o);
            VolNear(r.Cut, 1162.234, 0.01, "los totales no cambian"); VolNear(r.Fill, 15874.731, 0.01, "los totales no cambian");
            VolNear(r.CutLayers.Sum(x => x.Volume) + r.CutRest, r.CutRaw, 1e-6, "desmonte = capas + resto");
            VolNear(r.FillLayers.Sum(x => x.Volume) + r.FillRest, r.FillRaw, 1e-6, "terraplén = capas + resto");
            Console.WriteLine("       desmonte por capas: {0}; resto {1:F3}", string.Join(" ", r.CutLayers.Select(x => x.Name + "=" + x.Volume.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))), r.CutRest);
            Console.WriteLine("       terraplén por capas: {0}; resto {1:F3}", string.Join(" ", r.FillLayers.Select(x => x.Name + "=" + x.Volume.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))), r.FillRest);
        }

        static void TestVolumeLayerText()
        {
            var l = VolumeLayerText.Parse("A=0.5; B = 1 ;Roca madre=2,5");
            Check(l.Count == 3 && l[0].Name == "A" && l[1].Name == "B" && l[2].Name == "Roca madre", "nombres");
            VolNear(l[0].Depth, 0.5, 1e-12, "A"); VolNear(l[1].Depth, 1, 1e-12, "B"); VolNear(l[2].Depth, 2.5, 1e-12, "coma decimal");
            Check(VolumeLayerText.Parse("").Count == 0 && VolumeLayerText.Parse("  ").Count == 0 && VolumeLayerText.Parse(null).Count == 0, "vacío = sin capas");
            Check(VolumeLayerText.Parse("A=1;;B=2;").Count == 2, "elementos vacíos");
            Check(VolumeLayerText.Format(new[] { VL("Honda", 2), VL("Somera", 0.25) }) == "Somera=0.25;Honda=2", "formato ordenado: " + VolumeLayerText.Format(new[] { VL("Honda", 2), VL("Somera", 0.25) }));
            Check(VolumeLayerText.Parse(VolumeLayerText.Format(l)).Count == 3, "ida y vuelta");
            VolExpectError("sin igual", () => VolumeLayerText.Parse("A"), "formato");
            VolExpectError("profundidad no numérica", () => VolumeLayerText.Parse("A=x"), "formato");
            VolExpectError("sin nombre", () => VolumeLayerText.Parse("=2"), "formato");
        }
    }
}
