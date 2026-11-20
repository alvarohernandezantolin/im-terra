using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static void TestSurfaceWarnings()
        {
            double ox = 330000, oy = 4080000;
            var pts = SurfPlane(300, 41, ox, oy).Select(p => new XYZ(p.X, p.Y, p.Z + 10)).ToList();
            double N = double.NaN;
            Func<double[], double[]> shift = p => p.Select((v, i) => v + (i % 2 == 0 ? ox : oy)).ToArray();
            var sq = shift(new double[] { 20, 20, 80, 20, 80, 80, 20, 80 });

            // Sin problemas: sin avisos
            var ok = SurfaceBuilder.Build(pts, null);
            Check(ok.Warnings.Count == 0, "una nube limpia no da avisos: " + string.Join(" | ", ok.Warnings));

            // Rotura fuera del contorno
            var outside = SurfLine(false, ox + 90, oy + 90, 5, ox + 95, oy + 95, 5);
            var inside = SurfLine(false, ox + 30, oy + 30, 5, ox + 40, oy + 40, 5);
            var r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Contours = new[] { SurfPoly(sq) }, Breaklines = new[] { inside, outside } });
            Check(r.Warnings.Any(w => w.Contains("n.º 2") && w.Contains("fuera del contorno")), "aviso de la rotura 2 fuera del contorno: " + string.Join(" | ", r.Warnings));
            Check(!r.Warnings.Any(w => w.Contains("n.º 1") && w.Contains("fuera del contorno")), "la rotura 1 está dentro: sin aviso de contorno");

            // Rotura sin apoyo en puntos: la 1 no coincide con ningún punto; la 2 sí en un vértice
            var p0 = pts[10];
            var supported = SurfLine(false, p0.X, p0.Y, p0.Z, p0.X + 3.3, p0.Y + 2.2, 7);
            var unsupported = SurfLine(false, ox + 11.123, oy + 12.456, 5, ox + 13.321, oy + 14.654, 5);
            r = SurfaceBuilder.Build(pts, SurfBreaks(unsupported, supported));
            Check(r.Warnings.Any(w => w.Contains("n.º 1") && w.Contains("no se apoya")), "aviso de la rotura 1 sin apoyo: " + string.Join(" | ", r.Warnings));
            Check(!r.Warnings.Any(w => w.Contains("n.º 2") && w.Contains("no se apoya")), "la rotura 2 se apoya en un punto: sin aviso");

            // Vértices de rotura sin cota
            var nz = SurfLine(false, ox + 11.123, oy + 12.456, N, ox + 13.321, oy + 14.654, N);
            r = SurfaceBuilder.Build(pts, SurfBreaks(nz));
            Check(r.Warnings.Any(w => w.Contains("sin cota")), "aviso de vértices sin cota");

            // Puntos de cota cero: aviso (conservados) y aviso con descarte
            var withZero = new List<XYZ>(pts) { new XYZ(ox + 50.5, oy + 50.5, 0) };
            r = SurfaceBuilder.Build(withZero, null);
            Check(r.Warnings.Any(w => w.Contains("cota 0") && w.Contains("revise")), "aviso de punto de cota cero: " + string.Join(" | ", r.Warnings));
            r = SurfaceBuilder.Build(withZero, new SurfaceBuildOptions { IgnoreZeroZPoints = true });
            Check(r.Warnings.Any(w => w.Contains("descartado")), "aviso con descarte");

            // Resumen
            var all = SurfaceBuilder.Build(pts.Concat(new[] { pts[0], new XYZ(ox + 500, oy + 500, 9) }).ToList(),
                new SurfaceBuildOptions { MaxEdgeLength = 150, Contours = null });
            var lines = SurfaceReport.Lines(all);
            Check(lines.Any(l => l.StartsWith("1 punto(s) duplicado(s)")), "resumen: duplicado: " + string.Join(" | ", lines));
            Check(lines.Any(l => l.Contains("(Longitud Máxima)")), "resumen: longitud máxima: " + string.Join(" | ", lines));
            Check(lines.Last().EndsWith("vértices en la superficie.") && lines.Last().StartsWith(all.Mesh.TriangleCount + " triángulos"), "resumen: tamaño final");
            Check(!lines.Any(l => l.Contains("Contorno") || l.Contains("Islas") || l.Contains("ventana")), "el resumen solo incluye contadores no nulos");
            Check(SurfaceReport.Lines(null).Count == 0, "resumen de null vacío");
        }
    }
}
