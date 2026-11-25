using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: identificación de zonas (RF-14; Funciones_probadas.md §19.9).</summary>
    static partial class Program
    {
        /// <summary>
        /// Malla de 11 x 11 nodos (celda 1 m, nodos 0,5..10,5) con la superficie «a» a cota 10 y la «b» modificada en grupos de nodos:
        /// cada nodo de un grupo con z = 9 (desmonte) o 11 (terraplén) hace que las celdas que lo tocan tengan diferencia no nula.
        /// </summary>
        static GridDem VolZoneB(Func<double, double, double> dz)
            => VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10 - dz(x, y));

        static void TestVolumeZones()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            // Desmonte en nodos x ≤ 2,5 e y ≥ 8,5 (3 x 3 nodos -> 9 celdas) y terraplén en x ≥ 8,5 e y ≤ 2,5 (9 celdas)
            var b = VolZoneB((x, y) => x <= 2.6 && y >= 8.4 ? 1 : (x >= 8.4 && y <= 2.6 ? -1 : 0));
            var o = new VolumeOptions { IdentifyZones = true };
            var r = VolumeEngine.Compute(a, b, o);
            Check(r.Zones.Count == 2, "dos zonas: " + r.Zones.Count);
            Check(r.Zones[0].Id == "Vol1" && r.Zones[1].Id == "Vol2", "identificadores Vol1 y Vol2");
            Check(r.Zones[0].Cells == 9 && r.Zones[1].Cells == 9, "9 celdas cada una");
            VolNear(r.Zones[0].Area, 9, 1e-9, "área de la zona 1");
            // La primera en el barrido (norte) es el desmonte; empate de áreas: se conserva el orden de aparición
            Check(r.Zones[0].Cut > 0 && r.Zones[0].Fill == 0 && r.Zones[1].Fill > 0 && r.Zones[1].Cut == 0, "zona 1 = desmonte y zona 2 = terraplén");
            VolNear(r.Zones.Sum(z => z.Cut), r.Cut, 1e-9, "las zonas suman el desmonte"); VolNear(r.Zones.Sum(z => z.Fill), r.Fill, 1e-9, "las zonas suman el terraplén");
            VolNear(r.Zones[0].Net, r.Zones[0].Cut - r.Zones[0].Fill, 1e-12, "neto = desmonte - terraplén");
            Check(r.ZonesIgnored == 0, "ninguna ignorada");
            Check(r.Zones[0].Kind == VolumeClass.Cut && r.Zones[1].Kind == VolumeClass.Fill, "tipo de la zona");

            // Prefijo del identificador
            var rp = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true, ZonePrefix = "Z" });
            Check(rp.Zones[0].Id == "Z1" && rp.Zones[1].Id == "Z2", "prefijo Z");

            // Ordenadas por área decreciente: un desmonte grande y uno pequeño
            var b2 = VolZoneB((x, y) => (x <= 3.6 && y >= 7.4) ? 1 : (x >= 9.4 && y <= 1.6 ? 1 : 0)); // 4x4 nodos y 2x2 nodos
            var r2 = VolumeEngine.Compute(a, b2, new VolumeOptions { IdentifyZones = true });
            Check(r2.Zones.Count == 2 && r2.Zones[0].Area > r2.Zones[1].Area, "orden por área decreciente: " + string.Join(", ", r2.Zones.Select(z => z.Area.ToString())));
            Check(r2.Zones[0].Id == "Vol1" && r2.Zones[1].Id == "Vol2", "ids según el orden");

            // Ignorar zonas pequeñas: el umbral es un área en m²; las ignoradas se cuentan y la numeración sigue desde 1
            var ri = VolumeEngine.Compute(a, b2, new VolumeOptions { IdentifyZones = true, UseZoneMinArea = true, ZoneMinArea = r2.Zones[1].Area + 0.5 });
            Check(ri.Zones.Count == 1 && ri.ZonesIgnored == 1 && ri.Zones[0].Id == "Vol1", "una zona ignorada");
            VolNear(ri.Zones[0].Area, r2.Zones[0].Area, 1e-9, "queda la grande");
            var rj = VolumeEngine.Compute(a, b2, new VolumeOptions { IdentifyZones = true, UseZoneMinArea = true, ZoneMinArea = r2.Zones[1].Area }); // igual al área: no se ignora
            Check(rj.Zones.Count == 2, "una zona con el área mínima no se ignora");
            var rk = VolumeEngine.Compute(a, b2, new VolumeOptions { IdentifyZones = true, UseZoneMinArea = false, ZoneMinArea = 1000 });
            Check(rk.Zones.Count == 2, "sin activar la opción no se ignora nada");

            // Zona mixta (desmonte y terraplén en contacto) y separación
            var b3 = VolZoneB((x, y) => (x <= 4.6 && y >= 6.4) ? 1 : (x >= 6.4 && x <= 8.6 && y >= 6.4 ? -1 : 0));
            var rm = VolumeEngine.Compute(a, b3, new VolumeOptions { IdentifyZones = true });
            Check(rm.Zones.Count == 1 && rm.Zones[0].Kind == VolumeClass.None && rm.Zones[0].Cut > 0 && rm.Zones[0].Fill > 0, "zona mixta: " + rm.Zones.Count);
            var rs = VolumeEngine.Compute(a, b3, new VolumeOptions { IdentifyZones = true, ZoneSeparate = true });
            Check(rs.Zones.Count == 2 && rs.Zones.All(z => z.Kind != VolumeClass.None), "separadas por tipo: " + rs.Zones.Count);
            Check(rs.Zones.Any(z => z.Kind == VolumeClass.Cut) && rs.Zones.Any(z => z.Kind == VolumeClass.Fill), "una de cada tipo");
            VolNear(rs.Zones.Sum(z => z.Cut), rm.Zones[0].Cut, 1e-9, "mismos volúmenes"); VolNear(rs.Zones.Sum(z => z.Fill), rm.Zones[0].Fill, 1e-9, "mismos volúmenes");

            // Conectividad por lados (4 vecinas): dos grupos que solo se tocan por una esquina son dos zonas
            var b4 = VolZoneB((x, y) => (Math.Abs(x - 4.5) < 0.1 && Math.Abs(y - 6.5) < 0.1) || (Math.Abs(x - 6.5) < 0.1 && Math.Abs(y - 4.5) < 0.1) ? 1 : 0);
            // un nodo con diferencia 1 afecta a 4 celdas; los de (4,5; 6,5) y (6,5; 4,5) no comparten celda ni lado: separados
            var rd = VolumeEngine.Compute(a, b4, new VolumeOptions { IdentifyZones = true });
            Check(rd.Zones.Count == 2, "grupos sin lado común: " + rd.Zones.Count);
            var b5 = VolZoneB((x, y) => (Math.Abs(x - 4.5) < 0.1 && Math.Abs(y - 6.5) < 0.1) || (Math.Abs(x - 5.5) < 0.1 && Math.Abs(y - 5.5) < 0.1) ? 1 : 0);
            Check(VolumeEngine.Compute(a, b5, new VolumeOptions { IdentifyZones = true }).Zones.Count == 1, "nodos en diagonal comparten una celda: una zona");

            // Con factores: los volúmenes de zona llevan el factor, igual que los totales
            var rf = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true, CutFactor = 2, FillFactor = 3 });
            VolNear(rf.Zones[0].Cut, r.Zones[0].Cut * 2, 1e-9, "factor de desmonte en la zona"); VolNear(rf.Zones[1].Fill, r.Zones[1].Fill * 3, 1e-9, "factor de terraplén en la zona");

            // Sin la opción no hay zonas
            Check(VolumeEngine.Compute(a, b, new VolumeOptions()).Zones.Count == 0, "sin IdentifyZones no hay zonas");

            // Validación y método exacto
            VolExpectError("prefijo vacío", new VolumeOptions { IdentifyZones = true, ZonePrefix = "" }.Validate, "prefijo");
            VolExpectError("área mínima negativa", new VolumeOptions { IdentifyZones = true, UseZoneMinArea = true, ZoneMinArea = -1 }.Validate, "zona");
            var t1 = VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10); var t2 = VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 9);
            VolExpectError("zonas con el método exacto", () => VolumeEngine.Compute(t1, t2, new VolumeOptions { Method = VolumeMethod.ExactTin, IdentifyZones = true }), "método de mallas");
        }

        static void TestVolumeZonesExample()
        {
            // el programa de referencia, mallas de Ejemplo03 (§19.9): por defecto 2 zonas; separando 3; separando e ignorando < 2000 m², 1
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true });
            Check(r.Zones.Count == 2, "2 zonas: " + r.Zones.Count);
            VolNear(r.Zones[0].Cut, 1162.234, 0.01, "Vol1 desmonte"); VolNear(r.Zones[0].Fill, 11657.001, 0.01, "Vol1 terraplén"); VolNear(r.Zones[0].Area, 4150.0, 1e-6, "Vol1 área");
            VolNear(r.Zones[1].Cut, 0, 1e-9, "Vol2 desmonte"); VolNear(r.Zones[1].Fill, 4217.729, 0.01, "Vol2 terraplén"); VolNear(r.Zones[1].Area, 1611.0, 1e-6, "Vol2 área");
            VolNear(r.Zones[0].Net, 1162.234 - 11657.001, 0.02, "Vol1 neto (el programa de referencia −10 494.767)");

            var s = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true, ZoneSeparate = true });
            Check(s.Zones.Count == 3, "3 zonas separando: " + s.Zones.Count);
            VolNear(s.Zones[0].Fill, 11657.001, 0.01, "Vol1 = terraplén 11 657.001"); VolNear(s.Zones[1].Fill, 4217.729, 0.01, "Vol2 = terraplén 4 217.729"); VolNear(s.Zones[2].Cut, 1162.234, 0.01, "Vol3 = desmonte 1 162.234");
            Check(s.Zones[2].Id == "Vol3", "Vol3");

            var g = VolumeEngine.Compute(a, b, new VolumeOptions { IdentifyZones = true, ZoneSeparate = true, UseZoneMinArea = true, ZoneMinArea = 2000 });
            Check(g.Zones.Count == 1 && g.ZonesIgnored == 2, "ignorando < 2000 m²: 1 zona y 2 ignoradas (" + g.Zones.Count + ", " + g.ZonesIgnored + ")");
            VolNear(g.Zones[0].Fill, 11657.001, 0.01, "queda Vol1");
        }
    }
}
