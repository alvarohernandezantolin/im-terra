using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Una alineación del eje para la comprobación de normativa (spec 062b, RF-1; §79.1): una recta, o una curva con sus clotoides contiguas
    /// (también clotoide-clotoide sin arco). Numeradas desde 1, como la columna «Alin.» de el programa de referencia.
    /// </summary>
    public sealed class NormAlignment
    {
        public int Index;
        public bool IsCurve;
        /// <summary>PK de inicio y final de toda la alineación (con las clotoides).</summary>
        public double StartPk, EndPk;
        public double Length { get { return EndPk - StartPk; } }

        /// <summary>Radio con signo de la curva (+ a derechas); 0 en las rectas.</summary>
        public double Radius;
        /// <summary>true si la curva tiene un arco (aunque sea muy corto); false en clotoide-clotoide.</summary>
        public bool HasArc;
        /// <summary>PK de inicio del arco (en clotoide-clotoide, el del vértice) y su longitud.</summary>
        public double ArcPk, ArcLength;
        /// <summary>Parámetro, longitud y PK de las clotoides de entrada y salida (0 y NaN si no hay).</summary>
        public double Ae, Le, As, Ls;
        public double EntryPk = double.NaN, ExitPk = double.NaN;
        /// <summary>La clotoide de entrada o de salida es un ovoide (clotoide entre dos radios) compartido con la curva vecina (P-3).</summary>
        public bool EntryOvoid, ExitOvoid;
        /// <summary>Deflexión total de la curva en gon, con las clotoides (§79.2).</summary>
        public double OmegaGon;

        public double AbsRadius { get { return Math.Abs(Radius); } }
    }

    /// <summary>División de un eje en alineaciones (spec 062b, RF-1).</summary>
    public static class NormAlignments
    {
        public static List<NormAlignment> Split(PlanAxis axis)
        {
            if (axis == null) throw new ArgumentNullException("axis");
            var res = new List<NormAlignment>();
            NormAlignment open = null;     // curva que aún admite arco o clotoide de salida
            bool openArcDone = false;      // la curva abierta ya tiene su arco
            double omegaRad = 0;
            NormAlignment pendingFromOvoid = null; // datos de entrada para la curva siguiente a un ovoide
            Action close = () => { if (open != null) { open.OmegaGon = AxisMath.RadToGon(omegaRad); open = null; } openArcDone = false; omegaRad = 0; };

            foreach (var e in axis.Elements)
            {
                if (e.Length <= 0) continue;
                if (e.Kind == AxisKind.Line)
                {
                    close();
                    var last = res.Count > 0 ? res[res.Count - 1] : null;
                    if (last != null && !last.IsCurve) { last.EndPk = e.EndPk; continue; } // dos rectas seguidas: una alineación (P-6)
                    res.Add(new NormAlignment { IsCurve = false, StartPk = e.Pk, EndPk = e.EndPk });
                    continue;
                }
                if (e.Kind == AxisKind.Arc)
                {
                    if (open == null || openArcDone)
                    {
                        close();
                        open = NewCurve(res, e.Pk);
                        if (pendingFromOvoid != null) { CopyEntry(pendingFromOvoid, open); omegaRad += pendingFromOvoid.OmegaGon; pendingFromOvoid = null; }
                    }
                    open.Radius = e.Radius; open.HasArc = true; open.ArcPk = e.Pk; open.ArcLength = e.Length; open.EndPk = e.EndPk;
                    omegaRad += e.Length / Math.Abs(e.Radius);
                    openArcDone = true;
                    continue;
                }
                // clotoides
                if (e.IsBetweenRadii)
                {
                    // ovoide: salida de la curva abierta y entrada de la siguiente; la mitad de su giro a cada una (P-3)
                    double turn = e.Length * (1 / Math.Abs(e.Radius) + 1 / Math.Abs(e.Radius2)) / 2;
                    if (open != null) { open.As = e.ClothoidA; open.Ls = e.Length; open.ExitPk = e.Pk; open.ExitOvoid = true; open.EndPk = e.EndPk; omegaRad += turn / 2; }
                    close();
                    pendingFromOvoid = new NormAlignment { Ae = e.ClothoidA, Le = e.Length, EntryPk = e.Pk, EntryOvoid = true, OmegaGon = turn / 2 }; // aquí OmegaGon guarda el giro en radianes que pasa a la curva siguiente
                    continue;
                }
                if (e.Entering)
                {
                    close();
                    open = NewCurve(res, e.Pk);
                    open.Radius = e.Radius; open.Ae = e.ClothoidA; open.Le = e.Length; open.EntryPk = e.Pk; open.EndPk = e.EndPk;
                    omegaRad += e.Length / (2 * Math.Abs(e.Radius));
                    continue;
                }
                // clotoide de salida
                if (open == null)
                {
                    open = NewCurve(res, e.Pk);
                    open.Radius = e.Radius;
                    if (pendingFromOvoid != null) { CopyEntry(pendingFromOvoid, open); omegaRad += pendingFromOvoid.OmegaGon; pendingFromOvoid = null; }
                }
                if (!open.HasArc) { open.ArcPk = e.Pk; open.ArcLength = 0; } // clotoide-clotoide: el vértice
                open.As = e.ClothoidA; open.Ls = e.Length; open.ExitPk = e.Pk; open.EndPk = e.EndPk;
                omegaRad += e.Length / (2 * Math.Abs(e.Radius));
                close();
            }
            close();
            for (int i = 0; i < res.Count; i++) res[i].Index = i + 1;
            return res;
        }

        static NormAlignment NewCurve(List<NormAlignment> res, double pk)
        {
            var c = new NormAlignment { IsCurve = true, StartPk = pk, EndPk = pk, ArcPk = pk };
            res.Add(c);
            return c;
        }

        static void CopyEntry(NormAlignment from, NormAlignment to)
        {
            to.Ae = from.Ae; to.Le = from.Le; to.EntryPk = from.EntryPk; to.EntryOvoid = true; to.StartPk = from.EntryPk;
        }
    }
}
