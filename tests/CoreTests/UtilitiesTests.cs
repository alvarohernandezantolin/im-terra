using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string Util029(string rel) { return Pruebas25(@"utilidades029\" + rel); }

        /// <summary>Spec 029b, RF-1: cota de los vértices frente a la superficie (oráculo de el programa de referencia, §37) y casos sintéticos.</summary>
        static void TestUtilElevation()
        {
            // sintético: plano z = 10 + 0,1·x sobre el cuadrado 0..100
            var pts = new List<XYZ> { new XYZ(0, 0, 10), new XYZ(100, 0, 20), new XYZ(100, 100, 20), new XYZ(0, 100, 10) };
            int dup;
            var tin = TinBuilder.Build(pts, new TinBuildOptions(), out dup);
            var v = new List<PolyVertex> { new PolyVertex(20, 20, 0), new PolyVertex(50, 50, 0), new PolyVertex(150, 50, 0) };
            var r = Elevation.Polyline(tin, v, new double[] { 0, 0, 7 }, false, 0.01);
            Check(r.Points.Count == 3 && Near(r.Points[0].Z, 12, 1e-9) && Near(r.Points[1].Z, 15, 1e-9), "cota de los vértices sobre un plano: 12 y 15");
            Check(r.Outside == 1 && Near(r.Points[2].Z, 7, 1e-12), "vértice fuera de la superficie: conserva su cota previa (7) y se cuenta");
            Check(Near(r.Points[2].X, 150, 1e-12) && r.Total == 3, "las coordenadas planas no cambian");

            // arco en un tramo con bulge: se discretiza y cada punto intermedio recibe cota
            var arc = new List<PolyVertex> { new PolyVertex(10, 10, -1), new PolyVertex(50, 10, 0) }; // semicircunferencia horaria de radio 20 por encima de la cuerda
            var ra = Elevation.Polyline(tin, arc, null, false, 0.05);
            Check(ra.Points.Count > 6, "el tramo con bulge se discretiza (" + ra.Points.Count + " puntos)");
            Check(ra.Points.All(p => Near(p.Z, 10 + 0.1 * p.X, 1e-9)) && ra.Outside == 0, "los puntos del arco toman la cota del plano");
            double maxDev = 0;
            foreach (var p in ra.Points) maxDev = Math.Max(maxDev, Math.Abs(Math.Sqrt((p.X - 30) * (p.X - 30) + (p.Y - 10) * (p.Y - 10)) - 20));
            Check(maxDev < 1e-9, "los vértices del arco están sobre la circunferencia");
            // discretización de un arco suelto
            var dis = Elevation.DiscretizeArc(0, 0, 100, 0, Math.PI / 2, 0.05);
            Check(dis.Count >= 8 && Near(dis[0].X, 100, 1e-9) && Near(dis[dis.Count - 1].Y, 100, 1e-9), "arco de 90°: extremos exactos y varios tramos (" + dis.Count + ")");
            double sag = 0;
            for (int i = 0; i + 1 < dis.Count; i++)
            {
                double mx = (dis[i].X + dis[i + 1].X) / 2, my = (dis[i].Y + dis[i + 1].Y) / 2;
                sag = Math.Max(sag, 100 - Math.Sqrt(mx * mx + my * my));
            }
            Check(sag <= 0.05 + 1e-9, "la flecha de la discretización no pasa de 0,05 m: " + sag);
            // polilínea cerrada: incluye el tramo de cierre
            var sq = new List<PolyVertex> { new PolyVertex(10, 10, 0), new PolyVertex(30, 10, 0), new PolyVertex(30, 30, 0), new PolyVertex(10, 30, 0) };
            var rc = Elevation.Polyline(tin, sq, null, true, 0.05);
            Check(rc.Points.Count == 4 && rc.Outside == 0, "cerrada recta: 4 puntos");
            // entradas vacías
            Check(Elevation.Polyline(tin, new List<PolyVertex>(), null, false, 0.05).Points.Count == 0, "sin vértices: nada");

            // oráculo de el programa de referencia con u029.SUP (§37): cotas de ElevEnt ▸ Superficie
            if (Pruebas25Dir == null || !File.Exists(Util029("u029.SUP"))) { Console.WriteLine("       (oráculo omitido: falta ITCP_PRUEBAS25\\utilidades029)"); return; }
            var sup = SupFile.Read(Util029("u029.SUP"));
            double z;
            Check(sup.TryGetZ(270, 250, out z) && Near(z, 45.4991500252136, 1e-3), "cota en (270, 250) = 45,49915 (el programa de referencia): " + z);
            Check(sup.TryGetZ(290, 310, out z) && Near(z, 47.6105704442772, 1e-3), "cota en (290, 310) = 47,61057 (el programa de referencia): " + z);
            Check(!sup.TryGetZ(310, 350, out z) && !sup.TryGetZ(320, 290, out z), "(310, 350) y (320, 290) quedan fuera de la triangulación (cota 0 en el programa de referencia)");
            var line = Elevation.Polyline(sup, new List<PolyVertex> { new PolyVertex(260, 300, 0), new PolyVertex(290, 310, 0), new PolyVertex(320, 290, 0) }, null, false, 0.05);
            Check(line.Outside == 2 && Near(line.Points[0].Z, 0, 1e-12) && Near(line.Points[1].Z, 47.6105704442772, 1e-3) && Near(line.Points[2].Z, 0, 1e-12), "polilínea de el programa de referencia: extremos fuera (0,0) y vértice interior 47,61057");
        }

        /// <summary>Spec 029b, RF-2: longitudes 2D y 3D y pendiente.</summary>
        static void TestUtilMeasure()
        {
            // oráculo de el programa de referencia (§37): Pol 1 -> Dist 2D 67.678, Dist 3D 116.878
            var v = new List<PolyVertex> { new PolyVertex(260, 300, 0), new PolyVertex(290, 310, 0), new PolyVertex(320, 290, 0) };
            var m = PolyMeasure.Of(v, new[] { 0.0, 47.6105704442772, 0.0 }, false);
            Check(Near(m.L2, 67.678, 5e-4) && Near(m.L3, 116.878, 5e-4), "polilínea de el programa de referencia: 2D " + m.L2.ToString("0.0000") + " y 3D " + m.L3.ToString("0.0000"));
            // a la mano
            var m1 = PolyMeasure.Of(new List<PolyVertex> { new PolyVertex(0, 0, 0), new PolyVertex(3, 4, 0) }, new[] { 0.0, 12.0 }, false);
            Check(Near(m1.L2, 5, 1e-12) && Near(m1.L3, 13, 1e-12), "3-4-5 con desnivel 12: 2D 5 y 3D 13");
            // cerrada: el cuadrado de lado 10
            var sq = new List<PolyVertex> { new PolyVertex(0, 0, 0), new PolyVertex(10, 0, 0), new PolyVertex(10, 10, 0), new PolyVertex(0, 10, 0) };
            Check(Near(PolyMeasure.Of(sq, null, true).L2, 40, 1e-12) && Near(PolyMeasure.Of(sq, null, false).L2, 30, 1e-12), "cuadrado cerrado 40 y abierto 30");
            // semicircunferencia por bulge 1: desarrollo = π·r
            var half = PolyMeasure.Of(new List<PolyVertex> { new PolyVertex(0, 0, 1), new PolyVertex(20, 0, 0) }, null, false);
            Check(Near(half.L2, Math.PI * 10, 1e-9) && Near(half.L3, Math.PI * 10, 1e-9), "bulge 1: desarrollo π·r = " + half.L2);
            // arco con desnivel: la 3D es la hipotenusa del desarrollo y el desnivel
            var h2 = PolyMeasure.Of(new List<PolyVertex> { new PolyVertex(0, 0, 1), new PolyVertex(20, 0, 0) }, new[] { 0.0, 10.0 }, false);
            Check(Near(h2.L3, Math.Sqrt(Math.Pow(Math.PI * 10, 2) + 100), 1e-9), "arco con desnivel de 10: 3D = √(desarrollo² + 10²)");
            // casos límite
            Check(Near(PolyMeasure.Of(new List<PolyVertex> { new PolyVertex(1, 1, 0) }, null, false).L2, 0, 1e-12), "un solo vértice: longitud 0");
            Check(Near(PolyMeasure.Of(new List<PolyVertex>(), null, false).L3, 0, 1e-12), "sin vértices: longitud 0");
            Check(Near(PolyMeasure.Of(new List<PolyVertex> { new PolyVertex(1, 1, 0), new PolyVertex(1, 1, 0) }, new[] { 0.0, 5.0 }, false).L3, 5, 1e-12), "dos vértices en el mismo punto: solo el desnivel");
            // pendiente
            Check(Near(PolyMeasure.Slope(10, 12, 20), 10, 1e-12) && Near(PolyMeasure.Slope(12, 10, 20), -10, 1e-12), "pendiente con signo: +10 % y −10 %");
            Check(double.IsNaN(PolyMeasure.Slope(10, 12, 0)), "distancia nula: sin pendiente");
            Check(Near(PolyMeasure.Slope(5, 5, 30), 0, 1e-12), "mismo nivel: 0 %");
            Check(PolyMeasure.Percent(-297.4123) == "-297.4%" && PolyMeasure.Percent(10) == "10.0%" && PolyMeasure.Percent(0.04) == "0.0%", "texto de la pendiente con un decimal y %");
            Check(PolyMeasure.LengthText("Pol 1", m.L2, m.L3, true, true, true) == "Pol 1\nDist 2D:67.678\nDist 3D:116.878", "texto de longitud como el de el programa de referencia: " + PolyMeasure.LengthText("Pol 1", m.L2, m.L3, true, true, true).Replace("\n", "|"));
            Check(PolyMeasure.LengthText("Pol 2", 121.272, 121.272, true, false, false) == "Dist 2D:121.272", "solo 2D y sin nombre");
            Check(PolyMeasure.LengthText("Pol 3", 1, 2, false, true, true) == "Pol 3\nDist 3D:2.000", "solo 3D con nombre");
        }

        /// <summary>Spec 029b, RF-3: listas de capas .CAP (oráculo: el .CAP que escribió el programa de referencia).</summary>
        static void TestUtilLayerList()
        {
            Check(LayerList.ToText(new[] { "EJE", "SUP-PRUEBA_PUNTOS" }) == "EJE\r\nSUP-PRUEBA_PUNTOS\r\n", "texto del .CAP: una capa por línea, CRLF y salto final");
            var p = LayerList.Parse("EJE\r\n\r\n  PUNTOS  \r\neje\r\n");
            Check(p.SequenceEqual(new[] { "EJE", "PUNTOS" }), "leer: sin líneas vacías, sin espacios y sin repetidos (sin distinguir mayúsculas): " + string.Join(",", p));
            Check(LayerList.Parse("").Count == 0 && LayerList.Parse(null).Count == 0, "lista vacía");
            Check(LayerList.Parse("A\nB\r\nC").SequenceEqual(new[] { "A", "B", "C" }), "acepta LF, CRLF y sin salto final");
            List<string> found, missing;
            LayerList.Resolve(new[] { "eje", "NO-EXISTE", "Puntos" }, new[] { "0", "EJE", "PUNTOS" }, out found, out missing);
            Check(found.SequenceEqual(new[] { "EJE", "PUNTOS" }) && missing.SequenceEqual(new[] { "NO-EXISTE" }), "resolver contra las capas del dibujo (con su grafía) y capas que no existen");
            // fichero
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_cap_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".CAP");
            try
            {
                LayerList.Write(tmp, new[] { "EJE", "SUP-PRUEBA_PUNTOS" });
                Check(File.ReadAllText(tmp) == "EJE\r\nSUP-PRUEBA_PUNTOS\r\n" && LayerList.Read(tmp).SequenceEqual(new[] { "EJE", "SUP-PRUEBA_PUNTOS" }), "escribir y leer un .CAP");
                if (Pruebas25Dir != null && File.Exists(Util029("u029.CAP")))
                    Check(File.ReadAllBytes(tmp).SequenceEqual(File.ReadAllBytes(Util029("u029.CAP"))), "el .CAP escrito es idéntico byte a byte al de el programa de referencia");
                else Console.WriteLine("       (oráculo .CAP omitido: falta ITCP_PRUEBAS25\\utilidades029)");
            }
            finally { try { File.Delete(tmp); } catch { } }
            bool noFile = false; try { LayerList.Read(Path.Combine(Path.GetTempPath(), "no_existe_" + Guid.NewGuid().ToString("N") + ".CAP")); } catch (IOException) { noFile = true; }
            Check(noFile, "leer un fichero que no existe: error");
        }


        /// <summary>Spec 029b, RF-5 y D-D: rótulo de pendiente (texto legible a mitad del tramo y flecha hacia la cota menor).</summary>
        static void TestUtilSlopeMark()
        {
            var a = SlopeMark.Of(0, 0, 12, 20, 0, 10, 1.5);
            Check(a != null && Near(a.Percent, -10, 1e-12) && !a.Up && a.Text == "-10.0%", "tramo que baja un 10 %: texto «-10.0%» y capa FLECHAS-");
            Check(Near(a.Mx, 10, 1e-12) && Near(a.My, 0, 1e-12) && Near(a.TextAngle, 0, 1e-12), "texto a mitad del tramo y sin giro");
            Check(a.Arrow.Length == 3 && a.Arrow[0].X > a.Mx && a.Arrow[1].X < a.Mx && Near(a.Arrow[1].X, a.Arrow[2].X, 1e-12) && Near(a.Arrow[1].Y, -a.Arrow[2].Y, 1e-12), "flecha triangular centrada en el tramo y apuntando cuesta abajo (+x)");
            var b = SlopeMark.Of(20, 0, 10, 0, 0, 12, 1.5);
            Check(Near(b.Percent, 10, 1e-12) && b.Up && Near(b.TextAngle, 0, 1e-9) && b.Arrow[0].X > b.Mx, "el mismo tramo recorrido al revés: +10 %, texto legible (sin giro de 180°) y la flecha sigue hacia la cota menor");
            var c = SlopeMark.Of(0, 0, 0, 0, 10, 5, 1.5);
            Check(Near(c.Percent, 50, 1e-12) && Near(c.TextAngle, Math.PI / 2, 1e-9), "tramo vertical: 50 % y texto girado 90°");
            var d = SlopeMark.Of(0, 0, 0, 10, 10, 0, 1.5);
            Check(d.Up && d.Text == "0.0%" && Near(d.TextAngle, Math.PI / 4, 1e-9), "tramo llano: 0.0 % en FLECHAS+");
            var e = SlopeMark.Of(0, 0, 0, -10, 10, 0, 1.5);
            Check(Near(e.TextAngle, -Math.PI / 4, 1e-9), "dirección hacia la izquierda y arriba: el texto se gira −45° para que se lea");
            Check(SlopeMark.Of(1, 1, 5, 1, 1, 9, 1.5) == null, "puntos en el mismo punto en planta: sin rótulo");
            Check(Near(Math.Abs(a.Ty - a.My), 1.8, 1e-9) && Near(a.Tx, a.Mx, 1e-9), "el texto va a 1,2 veces su altura del tramo");
        }

        /// <summary>Spec 029b, RNF-2: 100 000 vértices sobre una superficie de unos 100 000 triángulos en ≤ 2 s.</summary>
        static void TestUtilPerformance()
        {
            var rnd = new Random(5);
            var pts = new List<XYZ>();
            for (int i = 0; i < 50000; i++) pts.Add(new XYZ(rnd.NextDouble() * 1000, rnd.NextDouble() * 1000, rnd.NextDouble() * 50));
            int dup;
            var tin = TinBuilder.Build(pts, new TinBuildOptions(), out dup);
            var v = new List<PolyVertex>();
            for (int i = 0; i < 100000; i++) v.Add(new PolyVertex(rnd.NextDouble() * 1000, rnd.NextDouble() * 1000, 0));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = Elevation.Polyline(tin, v, null, false, 0.05);
            sw.Stop();
            Check(r.Points.Count == 100000 && sw.ElapsedMilliseconds < 2000, "100 000 vértices sobre " + (tin.T.Length / 3) + " triángulos en " + sw.ElapsedMilliseconds + " ms (≤ 2000)");
        }
    }
}
