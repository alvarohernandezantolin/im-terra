using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un corte de la línea de comprobación con una curva de cota constante.</summary>
    public sealed class ContourCrossing
    {
        /// <summary>Índice de la curva en la lista dada.</summary>
        public int Curve;
        /// <summary>Distancia en planta desde el punto inicial de la línea.</summary>
        public double Distance;
        public double Z;
        /// <summary>La diferencia con el corte anterior no es el intervalo en el sentido de la serie.</summary>
        public bool Wrong;
    }

    /// <summary>Resultado de «Detectar errores» (spec 049, RF-3 a RF-5).</summary>
    public sealed class ContourCheckResult
    {
        /// <summary>Cortes en orden desde el punto inicial.</summary>
        public List<ContourCrossing> Cuts = new List<ContourCrossing>();
        /// <summary>Índices de las curvas que se marcan, sin repetir y en el orden de la serie.</summary>
        public List<int> Marked = new List<int>();
        /// <summary>Curvas distintas cortadas con cota constante y curvas cortadas sin ella (no cuentan).</summary>
        public int CurvesCut, NotFlat;
        /// <summary>Sentido de la serie: 1 creciente, -1 decreciente.</summary>
        public int Sense = 1;
    }

    /// <summary>
    /// «Detectar errores» (spec 049): a lo largo de una línea, las cotas de las curvas deben cambiar justo en el intervalo. El sentido es el de la mayoría de
    /// los saltos (D-2); en empate, el del primero que no sea cero. La primera curva nunca se marca ([APP] §65).
    /// </summary>
    public static class ContourCheck
    {
        /// <summary>Margen en la diferencia de cota (m).</summary>
        public const double Tolerance = 0.0001;
        const double SamePlace = 1e-6;

        /// <summary>La cota común de todos los vértices; falso si no la hay.</summary>
        public static bool ConstantZ(CurveLine line, out double z)
        {
            z = 0;
            if (line == null || line.Count == 0) return false;
            z = line.Pts[0].Z;
            foreach (var p in line.Pts) if (Math.Abs(p.Z - z) > SamePlace) return false;
            return true;
        }

        public static ContourCheckResult Run(XYZ start, XYZ end, IList<CurveLine> curves, double interval)
        {
            if (!(interval > 0)) throw new ArgumentException("El intervalo de cota debe ser mayor que cero.");
            var res = new ContourCheckResult();
            double length = CurveGeom.Dist(start, end);
            for (int i = 0; i < curves.Count; i++)
            {
                var at = Crossings(start, end, curves[i]);
                if (at.Count == 0) continue;
                if (!ConstantZ(curves[i], out double z)) { res.NotFlat++; continue; }
                res.CurvesCut++;
                foreach (double t in at) res.Cuts.Add(new ContourCrossing { Curve = i, Distance = t * length, Z = z });
            }
            res.Cuts = res.Cuts.OrderBy(c => c.Distance).ThenBy(c => c.Curve).ToList();

            var steps = new List<double>();
            for (int i = 1; i < res.Cuts.Count; i++) steps.Add(res.Cuts[i].Z - res.Cuts[i - 1].Z);
            res.Sense = SenseOf(steps);
            var marked = new HashSet<int>();
            for (int i = 1; i < res.Cuts.Count; i++)
            {
                if (Math.Abs(steps[i - 1] - res.Sense * interval) <= Tolerance + 1e-9) continue;
                res.Cuts[i].Wrong = true;
                if (marked.Add(res.Cuts[i].Curve)) res.Marked.Add(res.Cuts[i].Curve);
            }
            return res;
        }

        static int SenseOf(IList<double> steps)
        {
            int up = steps.Count(s => s > Tolerance), down = steps.Count(s => s < -Tolerance);
            if (up != down) return up > down ? 1 : -1;
            foreach (double s in steps) if (Math.Abs(s) > Tolerance) return s > 0 ? 1 : -1;
            return 1;
        }

        /// <summary>Parámetros (0 a 1) de la línea donde corta la curva; un paso por un vértice cuenta una vez.</summary>
        static List<double> Crossings(XYZ a, XYZ b, CurveLine line)
        {
            var ts = new List<double>();
            var p = CurveGeom.Cycle(line);
            for (int i = 0; i + 1 < p.Count; i++)
                if (CurveGeom.Cross(a, b, p[i], p[i + 1], out double t, out double u)) ts.Add(t);
            ts.Sort();
            double eps = SamePlace / Math.Max(1.0, CurveGeom.Dist(a, b));
            for (int i = ts.Count - 1; i > 0; i--) if (ts[i] - ts[i - 1] <= eps) ts.RemoveAt(i);
            return ts;
        }
    }
}
