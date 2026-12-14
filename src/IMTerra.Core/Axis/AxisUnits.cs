using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Tipo de unidad de curva de un eje (spec 061, RF-1): lo que el programa de referencia agrupa en un «vértice» al rotular las alineaciones.</summary>
    public enum AxisUnitKind
    {
        /// <summary>Arco suelto.</summary>
        Circular,
        /// <summary>Clotoide de entrada + arco.</summary>
        ClothoidCircular,
        /// <summary>Arco + clotoide de salida.</summary>
        CircularClothoid,
        /// <summary>Clotoide de entrada + arco + clotoide de salida.</summary>
        ClothoidCircularClothoid,
        /// <summary>Clotoide sola o clotoide entre dos radios.</summary>
        Other
    }

    /// <summary>Una unidad de curva del eje: sus elementos, su PI y sus longitudes (spec 061, RF-1; §77.3).</summary>
    public sealed class AxisUnit
    {
        public AxisUnitKind Kind;
        /// <summary>Índices (en <see cref="PlanAxis.Elements"/>) del primer y del último elemento de la unidad.</summary>
        public int First, Last;
        /// <summary>Elementos concretos: clotoide de entrada, arco y clotoide de salida (null si no existen).</summary>
        public AxisElement Entry, Arc, Exit;
        /// <summary>Número de vértice (V-n) en la lista de vértices del eje (el inicio es el 1).</summary>
        public int Vertex;
        public double StartPk, EndPk;
        public double StartX, StartY, StartAzimuth, EndX, EndY, EndAzimuth;
        /// <summary>Punto de intersección de las tangentes de entrada y salida (NaN si son paralelas).</summary>
        public double PiX = double.NaN, PiY = double.NaN;
        /// <summary>Radio con signo del arco (o del extremo curvo de la clotoide si no hay arco).</summary>
        public double Radius;
        public double Length { get { return EndPk - StartPk; } }
        /// <summary>Longitud del arco y de las clotoides (0 si no existen).</summary>
        public double ArcLength { get { return Arc == null ? 0 : Arc.Length; } }
        public double EntryLength { get { return Entry == null ? 0 : Entry.Length; } }
        public double ExitLength { get { return Exit == null ? 0 : Exit.Length; } }
        /// <summary>Punto medio del arco (o de la unidad si no hay arco), con su azimut: donde el programa de referencia cuelga el cuadro de la unidad.</summary>
        public double MidX, MidY, MidAzimuth;
        /// <summary>Signo de giro: +1 a derechas, −1 a izquierdas.</summary>
        public int Turn { get { return Radius < 0 ? -1 : 1; } }
        /// <summary>Tangente del arco R·tan(Δ/2) con Δ = L/R (siempre ≥ 0).</summary>
        public double ArcTangent { get { return Arc == null ? 0 : Math.Abs(Arc.Radius) * Math.Tan(Arc.Length / Math.Abs(Arc.Radius) / 2); } }
    }

    /// <summary>Un vértice del eje (spec 061, RF-1): el inicio, el PI de una unidad de curva o el final.</summary>
    public sealed class AxisVertex
    {
        /// <summary>Número V-n, desde 1.</summary>
        public int Number;
        public double X, Y, Pk, Azimuth;
        /// <summary>Unidad de curva a la que pertenece (null en el inicio y el final).</summary>
        public AxisUnit Unit;
    }

    /// <summary>Agrupa los elementos de un eje en unidades de curva y vértices como el programa de referencia (spec 061, RF-1; §77.3).</summary>
    public static class AxisUnits
    {
        public static List<AxisUnit> Of(PlanAxis axis)
        {
            var res = new List<AxisUnit>();
            var els = axis.Elements;
            int i = 0;
            while (i < els.Count)
            {
                if (els[i].Kind == AxisKind.Line) { i++; continue; }
                var u = new AxisUnit { First = i };
                int j = i;
                if (els[j].Kind == AxisKind.Clothoid && !els[j].IsBetweenRadii && els[j].Entering) { u.Entry = els[j]; j++; }
                if (j < els.Count && els[j].Kind == AxisKind.Arc) { u.Arc = els[j]; j++; }
                if (j < els.Count && els[j].Kind == AxisKind.Clothoid && !els[j].IsBetweenRadii && !els[j].Entering && (u.Arc != null || u.Entry != null)) { u.Exit = els[j]; j++; }
                if (j == i) { u.Entry = null; j = i + 1; u.Kind = AxisUnitKind.Other; }
                else if (u.Entry != null && u.Arc != null && u.Exit != null) u.Kind = AxisUnitKind.ClothoidCircularClothoid;
                else if (u.Entry != null && u.Arc != null) u.Kind = AxisUnitKind.ClothoidCircular;
                else if (u.Arc != null && u.Exit != null) u.Kind = AxisUnitKind.CircularClothoid;
                else if (u.Arc != null) u.Kind = AxisUnitKind.Circular;
                else u.Kind = AxisUnitKind.Other;
                u.Last = j - 1;
                var first = els[u.First]; var last = els[u.Last];
                u.StartPk = first.Pk; u.EndPk = last.EndPk;
                u.StartX = first.X; u.StartY = first.Y; u.StartAzimuth = first.Azimuth;
                last.EndPoint(out u.EndX, out u.EndY); u.EndAzimuth = last.EndAzimuth;
                u.Radius = u.Arc != null ? u.Arc.Radius : (u.Entry != null ? u.Entry.Radius : (u.Exit != null ? u.Exit.Radius : first.Radius));
                Intersect(u.StartX, u.StartY, u.StartAzimuth, u.EndX, u.EndY, u.EndAzimuth, out u.PiX, out u.PiY);
                // punto medio: el del arco si lo hay; si no, el de la unidad
                // ancla del cuadro (ajustada con los oráculos de §77.3): mitad del arco; con solo clotoide de salida, el final del arco; con solo de entrada (sin oráculo), su inicio
                double midPk = u.Arc == null ? (u.StartPk + u.EndPk) / 2
                    : u.Kind == AxisUnitKind.CircularClothoid ? u.Arc.EndPk
                    : u.Kind == AxisUnitKind.ClothoidCircular ? u.Arc.Pk
                    : u.Arc.Pk + u.Arc.Length / 2;
                var mp = AxisQuery.PointAt(axis, midPk);
                u.MidX = mp.X; u.MidY = mp.Y; u.MidAzimuth = mp.Azimuth;
                res.Add(u);
                i = j;
            }
            return res;
        }

        /// <summary>Los vértices del eje: inicio (V-1), el PI de cada unidad de curva y el final.</summary>
        public static List<AxisVertex> Vertices(PlanAxis axis)
        {
            var res = new List<AxisVertex>();
            var first = axis.Elements[0];
            res.Add(new AxisVertex { Number = 1, X = first.X, Y = first.Y, Pk = first.Pk, Azimuth = first.Azimuth });
            foreach (var u in Of(axis))
            {
                u.Vertex = res.Count + 1;
                res.Add(new AxisVertex { Number = res.Count + 1, X = double.IsNaN(u.PiX) ? u.MidX : u.PiX, Y = double.IsNaN(u.PiY) ? u.MidY : u.PiY, Pk = u.StartPk, Azimuth = u.StartAzimuth, Unit = u });
            }
            double ex, ey; var lastEl = axis.Elements[axis.Elements.Count - 1]; lastEl.EndPoint(out ex, out ey);
            res.Add(new AxisVertex { Number = res.Count + 1, X = ex, Y = ey, Pk = lastEl.EndPk, Azimuth = lastEl.EndAzimuth });
            return res;
        }

        /// <summary>Intersección de las rectas que salen de (x1,y1) con azimut a1 y de (x2,y2) con azimut a2 (gon); NaN si son paralelas.</summary>
        public static void Intersect(double x1, double y1, double a1, double x2, double y2, double a2, out double x, out double y)
        {
            double s1 = Math.Sin(AxisMath.GonToRad(a1)), c1 = Math.Cos(AxisMath.GonToRad(a1));
            double s2 = Math.Sin(AxisMath.GonToRad(a2)), c2 = Math.Cos(AxisMath.GonToRad(a2));
            double det = s1 * c2 - c1 * s2;
            if (Math.Abs(det) < 1e-12) { x = double.NaN; y = double.NaN; return; }
            double dx = x2 - x1, dy = y2 - y1;
            double t = (dx * c2 - dy * s2) / det;
            x = x1 + t * s1; y = y1 + t * c1;
        }
    }
}
