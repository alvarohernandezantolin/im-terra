using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static void TestSurfaceFilters()
        {
            // Ventana de actuación: rejilla de 10 x 10 puntos con paso 10; ventana 20-60 (límites incluidos) -> 5 x 5 puntos
            var grid = SurfGrid(10, 10, 10, 1000, 2000, (x, y) => x + y);
            var rw = SurfaceBuilder.Build(grid, new SurfaceBuildOptions { UseWindow = true, WindowMinX = 1020, WindowMaxX = 1060, WindowMinY = 2020, WindowMaxY = 2060 });
            Check(rw.Mesh.VertexCount == 25 && rw.OutsideWindow == 75, "ventana: 25 puntos dentro y 75 fuera (" + rw.Mesh.VertexCount + ", " + rw.OutsideWindow + ")");
            Check(Math.Abs(SurfArea(rw.Mesh) - 1600) < 1e-6 && rw.Mesh.Validate().Count == 0, "área de la ventana 40 x 40");

            // Longitud mínima: se descartan los puntos a menos de 1 m de uno anterior (a exactamente 1 m no)
            var close = new List<XYZ>
            {
                new XYZ(0, 0, 1), new XYZ(0.5, 0, 2), new XYZ(10, 0, 3), new XYZ(10, 10, 4), new XYZ(0, 10, 5),
                new XYZ(10.2, 10.1, 6), new XYZ(5, 5, 7), new XYZ(6, 5, 8),
            };
            var rm = SurfaceBuilder.Build(close, new SurfaceBuildOptions { MinEdgeLength = 1 });
            Check(rm.RemovedMinLength == 2 && rm.Mesh.VertexCount == 6, "longitud mínima: 2 puntos descartados (" + rm.RemovedMinLength + ") y 6 vértices (" + rm.Mesh.VertexCount + ")");
            Check(rm.Mesh.Z.Take(rm.Mesh.VertexCount).Contains(1) && !rm.Mesh.Z.Take(rm.Mesh.VertexCount).Contains(2), "se conserva el primero de cada pareja");
            var rm0 = SurfaceBuilder.Build(close, null);
            Check(rm0.RemovedMinLength == 0 && rm0.Mesh.VertexCount == 8, "sin longitud mínima se usan los 8");

            // Longitud máxima: solo exteriores. Rejilla de 7 x 7 sin el centro (3 x 3): quedan triángulos grandes en el hueco, que son interiores
            var ring = SurfGrid(7, 7, 10, 1000, 2000, (x, y) => (x + y) % 7).Where(p =>
            {
                int i = (int)Math.Round((p.X - 1000) / 10), j = (int)Math.Round((p.Y - 2000) / 10);
                return !(i >= 2 && i <= 4 && j >= 2 && j <= 4);
            }).ToList();
            var all = SurfaceBuilder.Build(ring, null);
            var ext = SurfaceBuilder.Build(ring, new SurfaceBuildOptions { MaxEdgeLength = 15 });
            Check(ext.RemovedMaxEdge == 0 && ext.Mesh.TriangleCount == all.Mesh.TriangleCount, "solo exteriores: los triángulos grandes del hueco interior se conservan (" + ext.RemovedMaxEdge + " quitados)");
            var every = SurfaceBuilder.Build(ring, new SurfaceBuildOptions { MaxEdgeLength = 15, MaxEdgeExteriorOnly = false });
            Check(every.RemovedMaxEdge > 0 && every.Mesh.TriangleCount == all.Mesh.TriangleCount - every.RemovedMaxEdge, "todos: se quitan los triángulos del hueco (" + every.RemovedMaxEdge + ")");
            Check(every.Mesh.Validate().Count == 0 && every.Mesh.CountBoundaryLoops() == 2, "con todos quitados queda un hueco: malla válida con dos contornos");

            // Descubrimiento en cadena: una cuña larga cuyos triángulos exteriores se van quitando uno tras otro
            var wedge = new List<XYZ> { new XYZ(0, 0, 1), new XYZ(10, 0, 2), new XYZ(5, 8, 3), new XYZ(60, 4, 4), new XYZ(120, 5, 5) };
            var rc = SurfaceBuilder.Build(wedge, new SurfaceBuildOptions { MaxEdgeLength = 30 });
            Check(rc.Mesh.TriangleCount == 1 && rc.RemovedMaxEdge >= 2 && rc.Mesh.VertexCount == 3, "los triángulos largos exteriores se quitan en cadena: queda 1 (" + rc.Mesh.TriangleCount + ")");

            // Triángulos planos y cota cero
            var withZero = new List<XYZ>(grid) { new XYZ(1005, 2005, 0), new XYZ(1015, 2015, 0) };
            var rz = SurfaceBuilder.Build(withZero, null);
            Check(rz.ZeroZPoints == 2 && rz.Mesh.VertexCount == 102, "puntos de cota cero contados (" + rz.ZeroZPoints + ") y conservados");
            var rzi = SurfaceBuilder.Build(withZero, new SurfaceBuildOptions { IgnoreZeroZPoints = true });
            Check(rzi.ZeroZPoints == 2 && rzi.Mesh.VertexCount == 100, "con IgnoreZeroZPoints se descartan (" + rzi.Mesh.VertexCount + " vértices)");
        }
    }
}
