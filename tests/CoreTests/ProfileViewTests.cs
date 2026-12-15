using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del visor del editor de perfiles: ventana, zoom, rejilla, imán, medidas y colores de los cortes vecinos (spec 037b, RF-13 y RF-14).</summary>
    static partial class Program
    {
        static bool NearD(double a, double b, double tol = 1e-9) { return Math.Abs(a - b) <= tol; }

        static List<TraPoint> ViewPts()
        {
            return new[] { new[] { -6.0, 100 }, new[] { -2.0, 101 }, new[] { 0.0, 100.5 }, new[] { 3.0, 102 }, new[] { 6.0, 101.5 } }
                .Select(q => new TraPoint { Offset = q[0], Elevation = q[1], Layer = RefProgram.Code }).ToList();
        }

        /// <summary>T10.1 (RF-13): conversión mundo↔pantalla, factor vertical, zoom y desplazamiento.</summary>
        static void TestProfileViewMath()
        {
            var v = new ProfileView(800, 400) { CenterX = 0, CenterZ = 100, Scale = 50 };
            double px, py, x, z;
            v.ToScreen(0, 100, out px, out py);
            Check(NearD(px, 400) && NearD(py, 200), "el centro cae en el centro de la ventana");
            v.ToScreen(1, 101, out px, out py);
            Check(NearD(px, 450) && NearD(py, 150), "1 m a la derecha y 1 m arriba: 50 px");
            v.FromScreen(px, py, out x, out z);
            Check(NearD(x, 1) && NearD(z, 101), "ida y vuelta");
            v.VerticalFactor = 2;
            v.ToScreen(0, 101, out px, out py);
            Check(NearD(py, 100) && NearD(px, 400), "factor vertical 2: 100 px por metro de cota");
            v.FromScreen(px, py, out x, out z);
            Check(NearD(z, 101), "ida y vuelta con factor vertical");
            double x0, x1, z0, z1; v.VerticalFactor = 1; v.Bounds(out x0, out x1, out z0, out z1);
            Check(NearD(x0, -8) && NearD(x1, 8) && NearD(z0, 96) && NearD(z1, 104), "bordes de la ventana: " + x0 + " " + x1 + " " + z0 + " " + z1);

            // Zoom alrededor del centro
            v.Zoom(2);
            Check(NearD(v.Scale, 100), "zoom más");
            v.Zoom(0.5); v.Zoom(0.5);
            Check(NearD(v.Scale, 25), "zoom menos");
            v.Zoom(0); v.Zoom(-1); v.Zoom(double.NaN);
            Check(NearD(v.Scale, 25), "factores no válidos ignorados");
            v.Scale = 50;

            // Zoom sobre un punto: el punto bajo el cursor no se mueve
            double ax, az; v.FromScreen(600, 100, out ax, out az);
            v.ZoomAt(600, 100, 2);
            double bx, bz; v.FromScreen(600, 100, out bx, out bz);
            Check(NearD(ax, bx, 1e-9) && NearD(az, bz, 1e-9) && NearD(v.Scale, 100), "zoom sobre un punto lo mantiene fijo");

            // Desplazamiento
            v = new ProfileView(800, 400) { CenterX = 0, CenterZ = 100, Scale = 50 };
            v.Pan(10, 0);
            Check(NearD(v.CenterX, -0.2), "arrastrar 10 px a la derecha mueve el centro 0,2 m a la izquierda");
            v.Pan(0, 25);
            Check(NearD(v.CenterZ, 100.5), "arrastrar hacia abajo sube el centro");

            // Zoom ventana
            v = new ProfileView(800, 400);
            v.ZoomWindow(-2, 100.5, 2, 101.5);
            v.Bounds(out x0, out x1, out z0, out z1);
            Check(NearD(v.CenterX, 0) && NearD(v.CenterZ, 101) && x0 <= -2 + 1e-9 && x1 >= 2 - 1e-9 && z0 <= 100.5 + 1e-9 && z1 >= 101.5 - 1e-9, "zoom ventana: contiene el rectángulo");
            Check(NearD(x1 - x0, 4, 1e-6) || NearD(z1 - z0, 1, 1e-6), "zoom ventana: ajusta por el lado que manda");

            // Extensión
            v = new ProfileView(800, 400);
            v.ZoomExtents(ViewPts(), 0.1);
            v.Bounds(out x0, out x1, out z0, out z1);
            Check(x0 < -6 && x1 > 6 && z0 < 100 && z1 > 102 && NearD(v.CenterX, 0) && NearD(v.CenterZ, 101), "extensión: todos los vértices caben con margen");
            var one = new ProfileView(800, 400); one.ZoomExtents(new[] { new TraPoint { Offset = 3, Elevation = 5 } });
            Check(!double.IsNaN(one.Scale) && !double.IsInfinity(one.Scale) && one.Scale > 0 && NearD(one.CenterX, 3) && NearD(one.CenterZ, 5), "extensión con un solo vértice");
            var flat = new ProfileView(800, 400); flat.ZoomExtents(new[] { new TraPoint { Offset = -4, Elevation = 7 }, new TraPoint { Offset = 4, Elevation = 7 } });
            Check(!double.IsNaN(flat.Scale) && flat.Scale > 0 && NearD(flat.CenterZ, 7), "extensión con cota constante");
            var keep = new ProfileView(800, 400) { CenterX = 9, Scale = 77 }; keep.ZoomExtents(new List<TraPoint>());
            Check(keep.CenterX == 9 && keep.Scale == 77, "extensión sin vértices no cambia nada");
            var vf = new ProfileView(800, 400) { VerticalFactor = 4 }; vf.ZoomExtents(ViewPts());
            vf.Bounds(out x0, out x1, out z0, out z1);
            Check(z0 < 100 && z1 > 102 && x0 < -6 && x1 > 6, "extensión con factor vertical");
            v.Resize(0, -5);
            Check(v.Width == 1 && v.Height == 1, "tamaño mínimo");
        }

        /// <summary>T10.1 (RF-13): pasos de la rejilla y de las marcas.</summary>
        static void TestProfileViewGrid()
        {
            Check(NearD(ProfileView.NiceStep(50), 1) && NearD(ProfileView.NiceStep(10), 5) && NearD(ProfileView.NiceStep(1000), 0.05) && NearD(ProfileView.NiceStep(400), 0.1), "paso bonito: 50→1, 10→5, 1000→0,05, 400→0,1");
            Check(NearD(ProfileView.NiceStep(20), 2) && NearD(ProfileView.NiceStep(0.5), 100) && NearD(ProfileView.NiceStep(0), 1), "paso bonito: 20→2, 0,5→100, 0→1");
            foreach (double s in new[] { 0.01, 0.3, 1, 7, 50, 333, 12345 })
                Check(ProfileView.NiceStep(s) * s >= 40 - 1e-6 && ProfileView.NiceStep(s) * s < 40 * 2.5 + 1e-6, "separación en pantalla razonable con " + s + " px/m");
            var v = new ProfileView(800, 400) { Scale = 50, VerticalFactor = 10 };
            Check(NearD(v.GridStep(true), 1) && NearD(v.GridStep(false), 0.1), "pasos con factor vertical 10: 1 m y 0,1 m");
            Check(ProfileView.GridLines(-2.5, 5, 2.5).SequenceEqual(new[] { -2.5, 0, 2.5, 5 }), "líneas de -2,5 a 5 cada 2,5");
            Check(ProfileView.GridLines(0.05, 0.95, 0.1).Count == 9 && ProfileView.GridLines(1, 0, 1).Count == 0 && ProfileView.GridLines(0, 1, 0).Count == 0, "casos límite");
            Check(ProfileView.GridLines(0, 1e9, 1).Count == 0, "demasiadas líneas: ninguna");
        }

        /// <summary>T10.3 (RF-13): cortes vecinos y sus colores.</summary>
        static void TestProfileNeighbors()
        {
            var n = ProfileView.Neighbors(10, 5, 3, 3);
            Check(n.Count == 6 && n.Select(t => t.Index).SequenceEqual(new[] { 4, 3, 2, 6, 7, 8 }) && n.Select(t => t.Step).SequenceEqual(new[] { -1, -2, -3, 1, 2, 3 }), "tres atrás y tres adelante");
            Check(n[0].Color.Equals(new Rgb(255, 0, 0)) && n[1].Color.Equals(new Rgb(255, 255, 0)) && n[2].Color.Equals(new Rgb(0, 255, 0)), "atrás: rojo, amarillo y verde");
            Check(n[4].Color.Equals(new Rgb(255, 0, 255)) && n[5].Color.Equals(new Rgb(255, 255, 255)) && n[3].Color.B == 255, "adelante: azul, magenta y blanco");
            Check(ProfileView.CurrentColor.Equals(new Rgb(0, 255, 255)), "el corte actual en cian");
            n = ProfileView.Neighbors(10, 1, 3, 0);
            Check(n.Count == 1 && n[0].Index == 0, "al principio solo hay uno atrás");
            n = ProfileView.Neighbors(10, 9, 0, 5);
            Check(n.Count == 0, "al final no hay posteriores");
            n = ProfileView.Neighbors(10, 4, 9, -2);
            Check(n.Count == 3 && n.All(t => t.Step < 0), "máximo 3 por lado y negativos a 0");
            Check(ProfileView.Neighbors(0, 0, 3, 3).Count == 0, "sin cortes");
            Check(ProfileView.Neighbors(3, 1, 1, 1).Select(t => t.Index).SequenceEqual(new[] { 0, 2 }), "uno a cada lado");
        }

        /// <summary>T10.1 (RF-14): imán de vértices y puntos medios, y medidas.</summary>
        static void TestProfileSnapMeasure()
        {
            var v = new ProfileView(800, 400) { CenterX = 0, CenterZ = 101, Scale = 50 };
            var pts = ViewPts();
            double px, py;
            v.ToScreen(-2, 101, out px, out py);
            var r = ProfileSnap.Find(v, pts, px + 3, py - 2, 8);
            Check(r.Kind == SnapKind.Vertex && r.Index == 1 && r.Offset == -2 && r.Elevation == 101, "imán a un vértice");
            v.ToScreen(1.5, 101.25, out px, out py);
            r = ProfileSnap.Find(v, pts, px + 1, py + 1, 8);
            Check(r.Kind == SnapKind.Midpoint && r.Index == 2 && NearD(r.Offset, 1.5) && NearD(r.Elevation, 101.25), "imán al punto medio de una arista");
            r = ProfileSnap.Find(v, pts, 5, 5, 8);
            Check(r.Kind == SnapKind.None && r.Index == -1, "lejos de todo no hay imán");
            v.ToScreen(-2, 101, out px, out py);
            Check(ProfileSnap.Find(v, pts, px + 3, py, 0).Kind == SnapKind.None && ProfileSnap.Find(null, pts, 0, 0, 5).Kind == SnapKind.None && ProfileSnap.Find(v, null, 0, 0, 5).Kind == SnapKind.None, "tolerancia 0 y entradas nulas");
            Check(ProfileSnap.Find(v, pts, px, py, 8, false, true).Kind != SnapKind.Vertex && ProfileSnap.Find(v, pts, px, py, 8, true, false).Kind == SnapKind.Vertex, "solo vértices o solo puntos medios");
            // a igual distancia gana el vértice: un punto medio que coincide con un vértice
            var two = new List<TraPoint> { new TraPoint { Offset = 0, Elevation = 0 }, new TraPoint { Offset = 0, Elevation = 0 } };
            v = new ProfileView(100, 100) { Scale = 10 };
            double sx, sy; v.ToScreen(0, 0, out sx, out sy);
            Check(ProfileSnap.Find(v, two, sx, sy, 5).Kind == SnapKind.Vertex, "a igual distancia gana el vértice");

            var m = ProfileMeasure.Between(0, 100, 3, 104);
            Check(NearD(m.Distance, 5) && NearD(m.Dx, 3) && NearD(m.Dz, 4) && NearD(m.SlopePercent, 133.3333333, 1e-6) && !m.Vertical, "medida: distancia 5, pendiente 133,33 %");
            var vert = ProfileMeasure.Between(2, 100, 2, 103);
            Check(vert.Vertical && double.IsNaN(vert.SlopePercent) && NearD(vert.Distance, 3), "medida vertical");
            Check(m.Text(true) == "ΔX = 3.000  ΔZ = 4.000" && m.Text(false) == "Distancia = 5.000  Pendiente = 133.33 %" && vert.Text(false).EndsWith("vertical"), "texto de las medidas: " + m.Text(false));
            Check(ProfileMeasure.Between(1, 1, 0, 1).SlopePercent == 0 && NearD(ProfileMeasure.Between(1, 1, 0, 1).Dx, -1), "medida horizontal hacia la izquierda");
        }
    }
}
