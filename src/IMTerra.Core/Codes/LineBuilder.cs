using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public class LineBuildOptions
    {
        /// <summary>Con sufijos (por defecto): <c>I</c> abre, <c>F</c> termina…; sin ellos, una línea por código con todos sus puntos.</summary>
        public bool UseSuffixes = true;
        /// <summary>Con sufijos, convierte las ternas <c>CI</c>, <c>CC</c>, <c>CF</c> en arcos (curvatura de los tramos).</summary>
        public bool BuildArcs = true;
        /// <summary>Código de una fila de la BDC: solo se construyen las líneas de esa fila (vacío = todas).</summary>
        public string OnlyCode;
    }

    /// <summary>
    /// Une en líneas los puntos de un mismo conjunto, ya en orden, según su código y la BDC (spec 010, RF-6 y RF-8). Sin referencias de CAD.
    /// Con sufijos: un punto con inicio abre una línea del grupo (código real y prefijo) que recoge los siguientes puntos de ese grupo,
    /// consecutivos o no, hasta su final o el siguiente inicio (el cierre añade el punto y cierra la línea si tiene 3 o más vértices); un grupo sin línea abierta ignora los puntos sin inicio; las líneas de un
    /// solo vértice se descartan. Las líneas salen por orden de apertura.
    /// </summary>
    public static class LineBuilder
    {
        public static List<CodeLine> Build(IList<PointRecord> orderedPoints, CodeResolver resolver, LineBuildOptions options)
            => Build(orderedPoints, resolver, options, out int _);

        /// <param name="discarded">Líneas de un solo vértice que se descartaron.</param>
        public static List<CodeLine> Build(IList<PointRecord> orderedPoints, CodeResolver resolver, LineBuildOptions options, out int discarded)
        {
            discarded = 0;
            var result = new List<CodeLine>();
            if (orderedPoints == null || resolver == null) return result;
            var o = options ?? new LineBuildOptions();
            bool suffixes = o.UseSuffixes, build = o.BuildArcs;
            string only = string.IsNullOrWhiteSpace(o.OnlyCode) ? null : o.OnlyCode.Trim();
            var open = new Dictionary<string, CodeLine>(StringComparer.Ordinal);

            for (int i = 0; i < orderedPoints.Count; i++)
            {
                var p = orderedPoints[i];
                if (p == null) continue;
                foreach (var part in resolver.Resolve(p.Code))
                {
                    if (part.Entry == null || part.Entry.Kind != CodeKind.Line) continue;
                    if (only != null && !string.Equals(part.Entry.Code, only, StringComparison.OrdinalIgnoreCase)) continue;
                    string key = part.Key;
                    open.TryGetValue(key, out CodeLine cur);
                    if (!suffixes)
                    {
                        if (cur == null) { cur = NewLine(part); open[key] = cur; result.Add(cur); }
                        cur.Vertices.Add(Vertex(p, SuffixKind.None));
                        continue;
                    }
                    switch (part.Suffix)
                    {
                        case SuffixKind.Start:
                            cur = NewLine(part); open[key] = cur; result.Add(cur);
                            cur.Vertices.Add(Vertex(p, part.Suffix));
                            break;
                        case SuffixKind.End:
                            if (cur != null) { cur.Vertices.Add(Vertex(p, part.Suffix)); open.Remove(key); }
                            break;
                        case SuffixKind.Close: // añade el punto y cierra (sin repetir el primer vértice); con menos de 3 vértices queda abierta
                            if (cur != null) { cur.Vertices.Add(Vertex(p, part.Suffix)); cur.Closed = true; open.Remove(key); }
                            break;
                        case SuffixKind.ArcClose: // añade el punto y cierra repitiendo el primer vértice (el programa de referencia); con menos de 3 vértices no se cierra
                            if (cur != null)
                            {
                                cur.Vertices.Add(Vertex(p, part.Suffix));
                                if (cur.Vertices.Count >= 3)
                                {
                                    var f = cur.Vertices[0];
                                    cur.Vertices.Add(new CodeVertex { X = f.X, Y = f.Y, Z = f.Z, PointName = f.PointName });
                                    cur.Closed = true;
                                }
                                open.Remove(key);
                            }
                            break;
                        default: // sin sufijo y marcas de arco: se añade a la línea abierta, si la hay
                            if (cur != null) cur.Vertices.Add(Vertex(p, part.Suffix));
                            break;
                    }
                }
            }

            discarded = result.RemoveAll(l => l.Vertices.Count < 2);
            foreach (var l in result)
            {
                if (l.Closed && l.Vertices.Count < 3) l.Closed = false;
                if (suffixes && build) ArcBuilder.Apply(l);
                l.UpdateConstantZ();
            }
            return result;
        }

        static CodeLine NewLine(PointCodePart part) => new CodeLine { Entry = part.Entry, Code = part.Code, Prefix = part.Prefix };

        static CodeVertex Vertex(PointRecord p, SuffixKind mark)
            => new CodeVertex { X = p.X, Y = p.Y, Z = double.IsNaN(p.Z) ? 0 : p.Z, Mark = mark, PointName = p.Name ?? "" };
    }
}
