using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Resumen en castellano de la creación de una superficie (contadores no nulos), como los mensajes de el programa de referencia.</summary>
    public static class SurfaceReport
    {
        /// <summary>Líneas de resumen: lo descartado en cada filtro, los tramos de rotura y el tamaño final de la malla.</summary>
        public static List<string> Lines(SurfaceBuildResult r)
        {
            var l = new List<string>();
            if (r == null) return l;
            Add(l, r.Duplicates, "punto(s) duplicado(s) descartado(s).");
            Add(l, r.OutsideWindow, "punto(s) fuera de la ventana descartado(s).");
            Add(l, r.RemovedMinLength, "punto(s) descartado(s) (Longitud Mínima).");
            Add(l, r.UnsupportedSegments, "segmento(s) de rotura sin apoyo en puntos descartado(s).");
            if (r.BreakSegments > 0)
                l.Add(r.BreakSegments.ToString(CultureInfo.InvariantCulture) + " tramo(s) de rotura, contorno o isla forzado(s) como aristas" +
                      (r.Crossings.Count > 0 ? " (" + r.Crossings.Count.ToString(CultureInfo.InvariantCulture) + " cruce(s) resuelto(s))." : "."));
            Add(l, r.RemovedOutsideContour, "triángulo(s) eliminado(s) (fuera del Contorno).");
            Add(l, r.RemovedInIslands, "triángulo(s) eliminado(s) (dentro de Islas).");
            Add(l, r.RemovedMaxEdge, "triángulo(s) eliminado(s) (Longitud Máxima).");
            Add(l, r.RemovedFlat, "triángulo(s) planos eliminado(s).");
            if (r.Mesh != null)
                l.Add(r.Mesh.TriangleCount.ToString(CultureInfo.InvariantCulture) + " triángulos y " + r.Mesh.VertexCount.ToString(CultureInfo.InvariantCulture) + " vértices en la superficie.");
            return l;
        }

        static void Add(List<string> l, int n, string text)
        {
            if (n > 0) l.Add(n.ToString(CultureInfo.InvariantCulture) + " " + text);
        }
    }
}
