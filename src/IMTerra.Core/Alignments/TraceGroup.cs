using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Una unión de un grupo que no es continua (spec 057, RF-1 y RF-10): entre el elemento <see cref="Index"/> − 1 y el <see cref="Index"/>.</summary>
    public sealed class TraceJoint
    {
        /// <summary>Índice (0…) del elemento que empieza en la unión.</summary>
        public int Index;
        public double Pk, X, Y;
        /// <summary>Azimut de llegada (final del anterior) y de salida (inicio del siguiente), en gon.</summary>
        public double AzIn, AzOut;
        /// <summary>Distancia entre el final del anterior y el inicio del siguiente (m).</summary>
        public double Gap;
        /// <summary>Radio (con signo, 0 = infinito) al final del anterior y al inicio del siguiente.</summary>
        public double RadiusIn, RadiusOut;
        public bool BadPoint, BadAzimuth, BadCurvature;
        public string Message;
        public override string ToString() { return Message; }
    }

    /// <summary>
    /// Grupo (agrupación) de elementos de trazado (spec 057, RF-1): la lista ordenada en el sentido de avance, con el PK de cada uno. En el
    /// dibujo es la cadena de manejadores anterior/siguiente de la 056 (D-1).
    /// </summary>
    public sealed class TraceGroup
    {
        public readonly List<TraceElement> Elements = new List<TraceElement>();

        public TraceGroup() { }
        public TraceGroup(IEnumerable<TraceElement> elements) { Elements.AddRange(elements); }

        public int Count { get { return Elements.Count; } }
        public double StartPk { get { return Elements.Count == 0 ? 0 : Elements[0].Pk; } }
        public double Length { get { double s = 0; foreach (var e in Elements) s += e.Length; return s; } }

        /// <summary>PK acumulado desde <paramref name="pk0"/>.</summary>
        public void Renumber(double pk0) { TraceFit.AssignPk(Elements, pk0); }

        /// <summary>Índice del elemento que contiene el PK (el último si el PK está al final); −1 si está fuera.</summary>
        public int IndexAtPk(double pk)
        {
            for (int i = 0; i < Elements.Count; i++)
                if (pk >= Elements[i].Pk - TraceFit.Tol && pk <= Elements[i].EndPk + TraceFit.Tol && (pk < Elements[i].EndPk - TraceFit.Tol || i == Elements.Count - 1)) return i;
            return -1;
        }

        public TraceGroup Clone()
        {
            var g = new TraceGroup();
            foreach (var e in Elements) g.Elements.Add(e.Clone());
            return g;
        }

        /// <summary>Inversión (RF-1): orden al revés, cada elemento invertido y el PK desde el inicial.</summary>
        public TraceGroup Reversed()
        {
            var g = new TraceGroup();
            for (int i = Elements.Count - 1; i >= 0; i--) g.Elements.Add(Elements[i].Reversed());
            g.Renumber(StartPk);
            return g;
        }

        /// <summary>true si las dos curvaturas son la misma (radios a 0,001 m o, en radios grandes, a una millonésima).</summary>
        public static bool SameCurvature(double k1, double k2)
        {
            bool z1 = Math.Abs(k1) < 1e-9, z2 = Math.Abs(k2) < 1e-9;
            if (z1 || z2) return z1 && z2;
            if (Math.Sign(k1) != Math.Sign(k2)) return false;
            double r1 = 1 / k1, r2 = 1 / k2;
            return Math.Abs(r1 - r2) <= Math.Max(TraceFit.Tol, 1e-6 * Math.Abs(r1));
        }

        /// <summary>La unión de <paramref name="a"/> con <paramref name="b"/> (b sigue a a), o null si es continua: punto, azimut y, si alguno es clotoide, curvatura.</summary>
        public static TraceJoint Joint(TraceElement a, TraceElement b, int index)
        {
            double x, y; a.EndPoint(out x, out y);
            double gap = Math.Sqrt((b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y));
            double azIn = a.EndAzimuth;
            double kIn = a.CurvatureAt(a.Length), kOut = b.CurvatureAt(0);
            var j = new TraceJoint
            {
                Index = index, Pk = b.Pk, X = b.X, Y = b.Y, AzIn = azIn, AzOut = b.Azimuth, Gap = gap,
                RadiusIn = Math.Abs(kIn) < 1e-15 ? 0 : 1 / kIn, RadiusOut = Math.Abs(kOut) < 1e-15 ? 0 : 1 / kOut,
                BadPoint = gap > TraceFit.Tol,
                BadAzimuth = Math.Abs(AxisMath.DiffGon(b.Azimuth, azIn)) > TraceFit.AngTol,
                BadCurvature = (a.Kind == TraceKind.Clothoid || b.Kind == TraceKind.Clothoid) && !SameCurvature(kIn, kOut),
            };
            if (!j.BadPoint && !j.BadAzimuth && !j.BadCurvature) return null;
            var ci = CultureInfo.InvariantCulture;
            j.Message = j.BadPoint ? string.Format(ci, "Los elementos de trazado {0} y {1} no son consecutivos: X {2:0.000}, Y {3:0.000}, distancia {4:0.000}", index, index + 1, x, y, gap)
                : j.BadAzimuth ? string.Format(ci, "Azimuts no tangentes entre los elementos de trazado {0} y {1}: PK {2:0.000}, entrada {3:0.0000}, salida {4:0.0000}, diferencia {5:0.0000}", index, index + 1, b.Pk, azIn, b.Azimuth, AxisMath.DiffGon(b.Azimuth, azIn))
                : string.Format(ci, "No hay continuidad en la curvatura entre los elementos de trazado {0} y {1}", index, index + 1);
            return j;
        }

        /// <summary>Uniones que no cumplen (RF-1): posición a 0,001 m, azimut a 0,0001 gon y curvatura en las uniones con clotoide.</summary>
        public static List<TraceJoint> Continuity(IList<TraceElement> elements)
        {
            var res = new List<TraceJoint>();
            for (int i = 1; i < elements.Count; i++)
            {
                var j = Joint(elements[i - 1], elements[i], i);
                if (j != null) res.Add(j);
            }
            return res;
        }
    }
}
