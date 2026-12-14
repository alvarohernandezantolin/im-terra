using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Familia de una línea de la sección: eje, carril, arcén, berma, pie de firme, borde y fondo de cuneta y cabeza o pie de talud.</summary>
    public enum SectionLineKind { Axis, Lane, Shoulder, Verge, FirmEdge, DitchEdge, DitchBottom, SlopeToe }

    /// <summary>Un vértice con nombre del perfil de proyecto de un P.K. (spec 027b, RF-2).</summary>
    public sealed class SectionLinePoint
    {
        public SectionLineKind Kind;
        /// <summary>−1 izquierda, +1 derecha, 0 el eje.</summary>
        public int Side;
        /// <summary>Número desde el eje hacia fuera (carriles, arcenes, bermas y vértices del fondo de cuneta); 1 en las demás.</summary>
        public int Number = 1;
        /// <summary>Índice del vértice en el perfil.</summary>
        public int Vertex;
        public double Offset, Z;
        /// <summary>Pendiente en % del tramo hacia el eje, positiva si cae hacia fuera; 0 en el eje.</summary>
        public double Slope;

        /// <summary>Código de salida de Líneas, como el programa de referencia (D-3): «Eje», «Carril 1», «PF», «Cun», «CPT».</summary>
        public string Code
        {
            get
            {
                switch (Kind)
                {
                    case SectionLineKind.Axis: return "Eje";
                    case SectionLineKind.Lane: return "Carril " + Number;
                    case SectionLineKind.Shoulder: return "Arcén " + Number;
                    case SectionLineKind.Verge: return "Berma " + Number;
                    case SectionLineKind.FirmEdge: return "PF";
                    case SectionLineKind.DitchEdge: return "Cun";
                    case SectionLineKind.DitchBottom: return Number > 1 ? "Cun fondo " + Number : "Cun fondo";
                    default: return "CPT";
                }
            }
        }

        /// <summary>Nombre de la columna de la tabla de cotas: el código con su lado («Carril 1.I»); el eje va sin lado [APP §57].</summary>
        public string Name { get { return Side == 0 ? Code : Code + (Side < 0 ? ".I" : ".D"); } }
    }

    /// <summary>
    /// Nombra los vértices de un <see cref="ProjectProfile"/> a partir del <b>tipo de cada tramo</b> (spec 027b, RF-2 y RF-6; plan T-1 y T-2), así sirve igual para
    /// el segmento propio y para la geometría de el programa de referencia. Los vértices de muro no se nombran; la cabeza o el pie de talud solo se informa si el extremo toca el terreno.
    /// </summary>
    public static class SectionLines
    {
        public const double ToeTolerance = 0.01;

        /// <summary>Líneas del perfil, de izquierda a derecha.</summary>
        public static List<SectionLinePoint> Of(ProjectProfile p, List<string> warnings = null)
        {
            if (p == null || p.Vertices.Count < 2) throw new ArgumentException("El perfil no tiene sección.");
            int axis = -1;
            for (int i = 0; i < p.Vertices.Count; i++)
                if (Math.Abs(p.Vertices[i].X) < 1e-6) { axis = i; break; }
            if (axis < 0) throw new ArgumentException("El perfil no tiene un vértice en el eje (P.K. " + p.Pk.ToString("0.###") + ").");
            var res = new List<SectionLinePoint> { Point(p, SectionLineKind.Axis, 0, 1, axis, -1) };
            Walk(p, axis, -1, res, warnings);
            Walk(p, axis, 1, res, warnings);
            return res.OrderBy(x => x.Vertex).ToList();
        }

        static SectionLinePoint Point(ProjectProfile p, SectionLineKind kind, int side, int number, int vertex, int inner)
        {
            var v = p.Vertices[vertex];
            var r = new SectionLinePoint { Kind = kind, Side = side, Number = number, Vertex = vertex, Offset = v.X, Z = v.ZTop };
            if (inner >= 0)
            {
                double dx = Math.Abs(v.X - p.Vertices[inner].X);
                if (dx > 1e-9) r.Slope = (p.Vertices[inner].ZTop - v.ZTop) / dx * 100;
                if (Math.Abs(r.Slope) < 0.00005) r.Slope = 0;
            }
            return r;
        }

        static void Walk(ProjectProfile p, int axis, int side, List<SectionLinePoint> res, List<string> warnings)
        {
            var count = new Dictionary<SectionLineKind, int>();
            Func<SectionLineKind, int> next = k => { int n; count.TryGetValue(k, out n); count[k] = ++n; return n; };
            var ditch = new List<int>();          // vértices de la cuneta (los extremos exteriores de sus tramos)
            bool slope = false;
            int last = axis;
            for (int i = axis; i + side >= 0 && i + side < p.Vertices.Count; i += side)
            {
                int j = i + side;
                var kind = p.Kinds[Math.Min(i, j)];
                if (kind != StretchKind.Ditch && ditch.Count > 0) Flush(p, side, ditch, res);
                switch (kind)
                {
                    case StretchKind.Lane: res.Add(Point(p, SectionLineKind.Lane, side, next(SectionLineKind.Lane), j, i)); break;
                    case StretchKind.Shoulder: res.Add(Point(p, SectionLineKind.Shoulder, side, next(SectionLineKind.Shoulder), j, i)); break;
                    case StretchKind.Verge: res.Add(Point(p, SectionLineKind.Verge, side, next(SectionLineKind.Verge), j, i)); break;
                    case StretchKind.FirmFace: res.Add(Point(p, SectionLineKind.FirmEdge, side, 1, j, i)); break;
                    case StretchKind.Ditch: ditch.Add(j); break;
                    case StretchKind.CutSlope:
                    case StretchKind.FillSlope: slope = true; break;
                }
                if (kind != StretchKind.CutSlope && kind != StretchKind.FillSlope) slope = false;
                last = j;
            }
            if (ditch.Count > 0) Flush(p, side, ditch, res);
            if (!slope) return;
            // el extremo exterior del talud es la cabeza o el pie solo si llega al terreno
            double ground;
            if (!GroundAt(p, p.Vertices[last].X, out ground)) return;
            if (Math.Abs(p.Vertices[last].ZTop - ground) > ToeTolerance)
            {
                if (warnings != null) warnings.Add("P.K. " + p.Pk.ToString("0.###") + ": el talud " + (side < 0 ? "izquierdo" : "derecho") + " no llega al terreno.");
                return;
            }
            res.Add(Point(p, SectionLineKind.SlopeToe, side, 1, last, last - side));
        }

        /// <summary>De los vértices de la cuneta, el exterior es el borde y los de dentro son el fondo (con dos tramos, lo observado: 97 y 98).</summary>
        static void Flush(ProjectProfile p, int side, List<int> ditch, List<SectionLinePoint> res)
        {
            for (int k = 0; k < ditch.Count; k++)
            {
                bool edge = k == ditch.Count - 1;
                res.Add(Point(p, edge ? SectionLineKind.DitchEdge : SectionLineKind.DitchBottom, side, edge ? 1 : k + 1, ditch[k], ditch[k] - side));
            }
            ditch.Clear();
        }

        /// <summary>Cota del terreno en un desplazamiento; falso si el perfil no tiene terreno ahí.</summary>
        public static bool GroundAt(ProjectProfile p, double offset, out double z)
        {
            z = double.NaN;
            var t = p.TerrainLine();
            if (t.Count < 2 || offset < t[0][0] - 1e-6 || offset > t[t.Count - 1][0] + 1e-6) return false;
            for (int i = 0; i < t.Count - 1; i++)
            {
                if (offset > t[i + 1][0] + 1e-6) continue;
                double dx = t[i + 1][0] - t[i][0];
                double u = dx > 1e-12 ? Math.Max(0, Math.Min(1, (offset - t[i][0]) / dx)) : 0;
                z = t[i][1] + u * (t[i + 1][1] - t[i][1]);
                return true;
            }
            return false;
        }
    }
}
