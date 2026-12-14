using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Superficies de un PK frente al estado actual de la obra (spec 040, RF-1 y RF-2): total, ejecutada y por ejecutar de desmonte y de terraplén, con los factores aplicados (m²).</summary>
    public sealed class ExecutedAreas
    {
        public double CutTotal, CutDone, FillTotal, FillDone;
        /// <summary>Obra ejecutada de más (el estado actual por debajo del proyecto en desmonte o por encima en terraplén); no suma a lo ejecutado (m², con factores).</summary>
        public double Excess;
        public double CutMissing { get { return CutTotal - CutDone; } }
        public double FillMissing { get { return FillTotal - FillDone; } }
        /// <summary>(desmonte + terraplén ejecutados) / (desmonte + terraplén totales) en %; 0 si no hay total.</summary>
        public double Percent
        {
            get { double t = CutTotal + FillTotal; return t <= 0 ? 0 : (CutDone + FillDone) / t * 100; }
        }
    }

    /// <summary>
    /// Medición de la obra ejecutada de un perfil (spec 040, RF-1 y RF-2). Regla deducida de los listados de el programa de referencia (§55):
    /// el perfil se parte en piezas elementales por los vértices del terreno, del proyecto y del estado actual y por sus cruces.
    /// <b>Total</b>: área entre el terreno original y el proyecto, solo dentro de la anchura del proyecto y descartando las piezas menores que la superficie mínima.
    /// <b>Ejecutada</b>: de desmonte, lo que el estado actual ha bajado del terreno sin pasar del proyecto, ∫ max(0, min(zt − za, zt − zp)); de terraplén,
    /// lo que ha subido sin pasar del proyecto, ∫ max(0, min(za − zt, zp − zt)); cuenta <b>toda</b> la anchura común del terreno y del estado actual
    /// (también fuera del proyecto) y descarta igualmente las piezas menores que la superficie mínima.
    /// </summary>
    public static class ExecutedMeasure
    {
        /// <param name="terrain">Terreno original (desplazamiento, cota), ordenado.</param>
        /// <param name="project">Polilínea de proyecto de la capa elegida (desplazamiento, cota), de izquierda a derecha.</param>
        /// <param name="actual">Terreno del estado actual (desplazamiento, cota), ordenado.</param>
        public static ExecutedAreas Measure(IList<double[]> terrain, IList<double[]> project, IList<double[]> actual, AreaOptions factors)
        {
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (project == null) throw new ArgumentNullException("project");
            if (actual == null) throw new ArgumentNullException("actual");
            factors = factors ?? new AreaOptions();
            var res = new ExecutedAreas();
            if (terrain.Count == 0 || project.Count < 2 || actual.Count == 0) return res;
            double x0 = project[0][0], x1 = project[project.Count - 1][0];
            double lo = Math.Max(terrain[0][0], actual[0][0]), hi = Math.Min(terrain[terrain.Count - 1][0], actual[actual.Count - 1][0]);
            var xs = new SortedSet<double> { lo, hi, x0, x1 };
            foreach (var l in new[] { terrain, project, actual }) foreach (var p in l) if (p[0] >= Math.Min(lo, x0) && p[0] <= Math.Max(hi, x1)) xs.Add(p[0]);
            double min = factors.MinArea, cutT = 0, fillT = 0, cutD = 0, fillD = 0, exCut = 0, exFill = 0;
            var ter = terrain as List<double[]> ?? terrain.ToList();
            var act = actual as List<double[]> ?? actual.ToList();
            // total: piezas por los vértices del terreno y del proyecto (como las áreas de la 038), así no depende del estado actual
            var xt = new SortedSet<double> { x0, x1 };
            foreach (var l in new[] { terrain, project }) foreach (var p in l) if (p[0] > x0 && p[0] < x1) xt.Add(p[0]);
            var lt = xt.ToList();
            for (int i = 0; i + 1 < lt.Count; i++)
            {
                double a = lt[i], b = lt[i + 1];
                if (b - a < 1e-12) continue;
                double d0 = AreaMeasure.ZAt(ter, a) - Poly(project, a, b), d1 = AreaMeasure.ZAt(ter, b) - Poly(project, b, a);
                var cs = new SortedSet<double> { 0, 1 };
                if (d0 * d1 < 0) cs.Add(d0 / (d0 - d1));
                var cl = cs.ToList();
                for (int k = 0; k + 1 < cl.Count; k++)
                {
                    double t0 = cl[k], t1 = cl[k + 1], w = (b - a) * (t1 - t0);
                    double e0 = d0 + (d1 - d0) * t0, e1 = d0 + (d1 - d0) * t1, ar = (Math.Abs(e0) + Math.Abs(e1)) / 2 * w;
                    if (e0 + e1 > 0) { if (ar >= min) cutT += ar; } else if (ar >= min) fillT += ar;
                }
            }
            // ejecutada: piezas por los vértices de los tres perfiles en toda la anchura común del terreno y del estado actual
            var list = xs.ToList();
            for (int i = 0; i + 1 < list.Count; i++)
            {
                double a = list[i], b = list[i + 1];
                if (b - a < 1e-12) continue;
                double[] h2 = { AreaMeasure.ZAt(ter, a) - Poly(project, a, b), AreaMeasure.ZAt(ter, b) - Poly(project, b, a) }; // terreno − proyecto (desmonte teórico)
                double[] h1 = { AreaMeasure.ZAt(ter, a) - AreaMeasure.ZAt(act, a), AreaMeasure.ZAt(ter, b) - AreaMeasure.ZAt(act, b) }; // terreno − actual (desmonte hecho)
                double[] d12 = { h1[0] - h2[0], h1[1] - h2[1] };
                var cuts = new SortedSet<double> { 0, 1 };
                foreach (var h in new[] { h2, h1, d12 }) if (h[0] * h[1] < 0) cuts.Add(h[0] / (h[0] - h[1]));
                var tl = cuts.ToList();
                for (int k = 0; k + 1 < tl.Count; k++)
                {
                    double t0 = tl[k], t1 = tl[k + 1], w = (b - a) * (t1 - t0), tm = (t0 + t1) / 2;
                    double m2 = At(h2, tm), m1 = At(h1, tm);
                    if (m2 > 0)
                    {
                        double ad = (Math.Max(0, Math.Min(At(h1, t0), At(h2, t0))) + Math.Max(0, Math.Min(At(h1, t1), At(h2, t1)))) / 2 * w;
                        if (m1 > 0 && ad >= min) cutD += ad;
                        exCut += (Math.Max(0, At(h1, t0) - At(h2, t0)) + Math.Max(0, At(h1, t1) - At(h2, t1))) / 2 * w;
                    }
                    else if (m2 < 0)
                    {
                        double ad = (Math.Max(0, Math.Min(-At(h1, t0), -At(h2, t0))) + Math.Max(0, Math.Min(-At(h1, t1), -At(h2, t1)))) / 2 * w;
                        if (m1 < 0 && ad >= min) fillD += ad;
                        exFill += (Math.Max(0, At(h2, t0) - At(h1, t0)) + Math.Max(0, At(h2, t1) - At(h1, t1))) / 2 * w;
                    }
                }
            }
            res.CutTotal = cutT * factors.Cut; res.CutDone = cutD * factors.Cut;
            res.FillTotal = fillT * factors.Fill; res.FillDone = fillD * factors.Fill;
            res.Excess = exCut * factors.Cut + exFill * factors.Fill;
            return res;
        }

        static double At(double[] h, double t) { return h[0] + (h[1] - h[0]) * t; }

        /// <summary>Cota de la polilínea en x, tomando el tramo que contiene el punto medio con <paramref name="other"/> (los tramos verticales dan cotas distintas según el lado).</summary>
        static double Poly(IList<double[]> poly, double x, double other)
        {
            double mid = (x + other) / 2;
            if (mid <= poly[0][0]) return poly[0][1];
            for (int i = 0; i < poly.Count - 1; i++)
                if (mid >= poly[i][0] - 1e-12 && mid <= poly[i + 1][0] + 1e-12)
                {
                    double u1 = poly[i][0], u2 = poly[i + 1][0];
                    return u2 - u1 < 1e-12 ? poly[i + 1][1] : poly[i][1] + (poly[i + 1][1] - poly[i][1]) * (x - u1) / (u2 - u1);
                }
            return poly[poly.Count - 1][1];
        }
    }
}
