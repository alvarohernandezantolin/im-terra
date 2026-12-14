using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Datos de la comprobación (spec 062b): intervalo de PK, velocidad de proyecto, grupo de carreteras (1-3) y sentido único.</summary>
    public sealed class NormRequest
    {
        public double StartPk, EndPk;
        public double Speed = 80;
        public int Group = 1;
        public bool OneWay;
    }

    /// <summary>
    /// Una fila del resultado (RF-4), con las columnas de el programa de referencia: alineación (−1 para el eje entero), PK, tipo, nivel, mensaje, apartado de la
    /// norma, valor y referencia ya formateados («100.000 m», «Omega gon»).
    /// </summary>
    public sealed class NormRow
    {
        public int Alignment;
        public double Pk;
        public bool Warning;
        /// <summary>1 Leve, 2 Intermedio, 3 Grave (<c>noncomplianceLevel</c>).</summary>
        public int Level;
        public string Message = "", Section = "", Value = "", Reference = "";

        public string Type { get { return Warning ? "Advertencia" : "Error"; } }
        public string LevelName { get { return Level <= 1 ? "Leve" : Level == 2 ? "Intermedio" : "Grave"; } }
        public override string ToString() { return Alignment + " ; " + Pk.ToString("0.000", CultureInfo.InvariantCulture) + " ; " + Type + " ; " + LevelName + " ; " + Message + " ; " + Section + " ; " + Value + " ; " + Reference; }
    }

    /// <summary>Resultado: incumplimientos y cumplimientos (D-4), cada uno en el orden de el programa de referencia.</summary>
    public sealed class NormReport
    {
        public readonly List<NormRow> Rows = new List<NormRow>();
        public readonly List<NormRow> Passed = new List<NormRow>();
    }

    /// <summary>
    /// Comprobación de un eje en planta con la norma 3.1-IC (spec 062b, RF-3): las comprobaciones en el orden de el programa de referencia con sus textos
    /// (corregidas las erratas, D-2 / P-2) y las reglas deducidas en Funciones_probadas.md §79. Sin peralte no se comprueban la velocidad
    /// específica ni los criterios I y II de clotoide.
    /// </summary>
    public static class NormCheck31IC
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F3(double x) { return x.ToString("0.000", Inv); }
        static string M(double x) { return F3(x) + " m"; }
        const double Tol = Norm31IC.TolParameter;

        public static NormReport Check(PlanAxis axis, NormRequest req)
        {
            if (axis == null) throw new ArgumentNullException("axis");
            if (req == null) throw new ArgumentNullException("req");
            if (!(req.EndPk > req.StartPk)) throw new ArgumentException("El P.K. final debe ser mayor que el inicial");
            if (req.Group < 1 || req.Group > 3) throw new ArgumentException("El grupo de carreteras debe ser 1, 2 o 3");
            if (!(req.Speed > 0)) throw new ArgumentException("La velocidad de proyecto debe ser positiva");

            // alineaciones que se solapan con el intervalo, enteras (P-5)
            var al = NormAlignments.Split(axis).Where(a => a.EndPk > req.StartPk + 1e-9 && a.StartPk < req.EndPk - 1e-9).ToList();
            var rep = new NormReport();
            if (al.Count == 0) return rep;
            double vp = req.Speed;

            StraightMax(al, vp, rep);
            StraightSC(al, vp, rep, true);
            StraightSC(al, vp, rep, false);
            MinRadius(al, req, rep);
            Development(al, rep);
            Symmetry(al, req.Group, rep);
            VertexArc(al, rep);
            Coordination(al, req, rep);
            Systematic(al, req, rep);
            Transitions(al, req.Group, rep);
            Clothoids(al, rep);
            ClothoidVertex(al, rep);
            return rep;
        }

        static void Add(List<NormRow> to, NormAlignment a, double pk, bool warning, int level, string msg, string section, string value, string reference)
        {
            to.Add(new NormRow { Alignment = a == null ? -1 : a.Index, Pk = pk, Warning = warning, Level = level, Message = msg, Section = section, Value = value ?? "", Reference = reference ?? "" });
        }

        static NormAlignment PrevCurve(List<NormAlignment> al, int i) { return i > 0 && al[i - 1].IsCurve ? al[i - 1] : null; }
        static NormAlignment NextCurve(List<NormAlignment> al, int i) { return i + 1 < al.Count && al[i + 1].IsCurve ? al[i + 1] : null; }

        // ---------------------------------------------------------------- 4.2.1 rectas

        static void StraightMax(List<NormAlignment> al, double vp, NormReport rep)
        {
            double lmax = Norm31IC.MaxStraight(vp);
            for (int i = 0; i < al.Count; i++)
            {
                var a = al[i]; if (a.IsCurve) continue;
                int n = rep.Rows.Count;
                if (a.Length > lmax) Add(rep.Rows, a, a.StartPk, false, 1, "Longitud de recta superior a la máxima.", "4.2.1", M(a.Length), M(lmax));
                if (i == 0) Add(rep.Rows, a, a.StartPk, true, 1, "Comprobar la coordinacion antes del inicio del tramo (Longitud de Recta).", "4.2.1", M(a.Length), M(lmax));
                if (i == al.Count - 1) Add(rep.Rows, a, a.StartPk, true, 1, "Comprobar la coordinacion despues del final del tramo (Longitud de Recta).", "4.2.1", M(a.Length), M(lmax));
                if (rep.Rows.Count == n) Add(rep.Passed, a, a.StartPk, false, 1, "Longitud máxima de recta", "4.2.1", M(a.Length), M(lmax));
            }
        }

        /// <summary>Recta entre curvas de sentido contrario (S, 1,39·Vp) o del mismo (C, 2,78·Vp).</summary>
        static void StraightSC(List<NormAlignment> al, double vp, NormReport rep, bool s)
        {
            double lmin = s ? Norm31IC.MinStraightS(vp) : Norm31IC.MinStraightC(vp);
            for (int i = 0; i < al.Count; i++)
            {
                var a = al[i]; if (a.IsCurve) continue;
                var p = PrevCurve(al, i); var n = NextCurve(al, i);
                if (p == null || n == null || Math.Sign(p.Radius) == 0 || Math.Sign(n.Radius) == 0) continue;
                bool isS = Math.Sign(p.Radius) != Math.Sign(n.Radius);
                if (isS != s || a.Length < 0.01) continue;
                if (a.Length < lmin) Add(rep.Rows, a, a.StartPk, false, 1, s ? "Longitud de recta en S inferior a la mínima." : "Longitud de recta en C inferior a la mínima.", "4.2.1", M(a.Length), M(lmin));
                else Add(rep.Passed, a, a.StartPk, false, 1, s ? "Longitud mínima de recta (trazado en S)" : "Longitud mínima de recta (trazado en C)", "4.2.1", M(a.Length), M(lmin));
            }
        }

        // ---------------------------------------------------------------- curvas

        static void MinRadius(List<NormAlignment> al, NormRequest req, NormReport rep)
        {
            double rmin = Norm31IC.MinRadius(req.Group, req.Speed);
            foreach (var a in al.Where(x => x.IsCurve && x.HasArc))
            {
                if (a.AbsRadius < rmin - Tol) Add(rep.Rows, a, a.ArcPk, false, 3, "Radio inferior al mínimo en función de la velocidad de proyecto.", "4.3.2", M(a.AbsRadius), M(rmin));
                else Add(rep.Passed, a, a.ArcPk, false, 3, "Radio mínimo en función de la velocidad de proyecto", "4.3.2", M(a.AbsRadius), M(rmin));
            }
        }

        static void Development(List<NormAlignment> al, NormReport rep)
        {
            const string sec = "4.4.5 y 4.4.8", msg = "Desarrollo de curva con ángulo de deflexión insuficiente.";
            foreach (var a in al.Where(x => x.IsCurve && x.HasArc))
            {
                double om = a.OmegaGon;
                if (om >= 20) continue; // control positivo: cumple, no se lista
                if (om >= 6) { Add(rep.Rows, a, a.ArcPk, true, 1, msg, sec, "Omega gon", "20 gon"); continue; }
                int n = rep.Rows.Count;
                if (a.Le > 0 && a.Ls > 0) Add(rep.Rows, a, a.ArcPk, false, 1, msg + " Es necesario aumentarlo o eliminar las clotoides de transicion", sec, "Omega gon", "6 gon");
                if (a.Le == 0 && a.Ls == 0)
                {
                    double dc = Math.PI / 200 * om * a.AbsRadius;
                    if (dc < 325 - 25 * om) Add(rep.Rows, a, a.ArcPk, false, 1, msg + " Es necesario aumentarlo", sec, "Omega gon", "6 gon");
                }
                if (rep.Rows.Count == n) Add(rep.Passed, a, a.ArcPk, false, 1, "Desarrollo mínimo de curva", sec, "Omega gon", "6 gon");
            }
        }

        static void Symmetry(List<NormAlignment> al, int group, NormReport rep)
        {
            double thr = group == 3 ? 2500 : 5000;
            foreach (var a in al.Where(x => x.IsCurve && x.HasArc))
            {
                int n = rep.Rows.Count;
                double r = a.AbsRadius;
                if (r < thr && a.Ae == 0 && a.As > 0) Add(rep.Rows, a, a.ArcPk, false, 2, "La curva no tiene clotoide de entrada.", "4.4.6", "", "");
                if (r < thr && a.Ae > 0 && a.As == 0) Add(rep.Rows, a, a.ArcPk, false, 2, "La curva no tiene clotoide de salida.", "4.4.6", "", "");
                // clotoides incompletas (p. ej. ovoides): controles positivos, se deja de comprobar
                if (a.Le < a.Ae * a.Ae / r - 0.01 || a.Ls < a.As * a.As / r - 0.01) continue;
                if (a.Ae > 0 && a.As > 0 && Math.Abs(a.Ae - a.As) > Tol) Add(rep.Rows, a, a.ArcPk, false, 2, "Las clotoides de entrada y salida no son simétricas.", "4.4.6", "", "");
                if (rep.Rows.Count == n) Add(rep.Passed, a, a.ArcPk, false, 2, "Simetría en curvas", "4.4.6", "", "");
            }
        }

        static void VertexArc(List<NormAlignment> al, NormReport rep)
        {
            foreach (var a in al.Where(x => x.IsCurve && x.HasArc))
            {
                if (a.ArcLength < 0.01) Add(rep.Rows, a, a.ArcPk, true, 2, "No se deberían usar clotoides de vértice. Es necesaria una justificación.", "4.4.7", M(a.ArcLength), "0.01 m");
                else Add(rep.Passed, a, a.ArcPk, false, 2, "Evitación de clotoides de vértice", "4.4.7", "", "");
            }
        }

        // ---------------------------------------------------------------- 4.5 coordinación de radios consecutivos

        static void Coordination(List<NormAlignment> al, NormRequest req, NormReport rep)
        {
            bool su = req.OneWay;
            string tag = su ? "(coordinación sentido único)" : "(coordinación doble sentido)";
            double ld = Norm31IC.DependentStraight(req.Speed), rind = Norm31IC.IndependentRadius(req.Group, req.Speed);
            var failing = new HashSet<NormAlignment>();
            for (int i = 0; i < al.Count; i++)
            {
                var a = al[i];
                if (!a.IsCurve)
                {
                    var p = PrevCurve(al, i); var n = NextCurve(al, i);
                    double L = a.Length;
                    if (L < ld)
                    {
                        if (p == null || n == null) continue;
                        double r1 = p.AbsRadius, r2 = n.AbsRadius;
                        string dep = "L=" + F3(L) + " < " + F3(ld);
                        if (r1 >= Norm31IC.CoordMinRadius)
                        {
                            double g = Norm31IC.CoordMax(r1), f = Norm31IC.CoordMin(r1);
                            if (r2 > g + Tol) { Add(rep.Rows, a, a.StartPk, false, 2, "El radio siguiente a la recta " + dep + " es excesivo " + tag + ".", "4.5", M(r2), M(g)); failing.Add(p); failing.Add(n); }
                            else if (r2 < f - Tol) { Add(rep.Rows, a, a.StartPk, false, 2, "El radio siguiente a la recta " + dep + " es insuficiente " + tag + ".", "4.5", M(r2), M(f)); failing.Add(p); failing.Add(n); }
                        }
                        if (!su && r2 >= Norm31IC.CoordMinRadius)
                        {
                            double g = Norm31IC.CoordMax(r2), f = Norm31IC.CoordMin(r2);
                            if (r1 > g + Tol) { Add(rep.Rows, a, a.StartPk, false, 2, "El radio anterior a la recta " + dep + " es excesivo " + tag + ".", "4.5", M(r1), M(g)); failing.Add(p); failing.Add(n); }
                            else if (r1 < f - Tol) { Add(rep.Rows, a, a.StartPk, false, 2, "El radio anterior a la recta " + dep + " es insuficiente " + tag + ".", "4.5", M(r1), M(f)); failing.Add(p); failing.Add(n); }
                        }
                    }
                    else if (rind > 0)
                    {
                        string ind = "L=" + F3(L) + " >= " + F3(ld);
                        if (n != null && n.AbsRadius < rind - Tol) { Add(rep.Rows, a, a.StartPk, false, 2, "El radio siguiente a la recta " + ind + " es insuficiente " + tag + ".", "4.5", M(n.AbsRadius), M(rind)); failing.Add(n); }
                        if (!su && p != null && p.AbsRadius < rind - Tol) { Add(rep.Rows, a, a.StartPk, false, 2, "El radio anterior a la recta " + ind + " es insuficiente " + tag + ".", "4.5", M(p.AbsRadius), M(rind)); failing.Add(p); }
                    }
                    continue;
                }
                // curva de radio < 50: fuera de la relación de radios; una fila con la curva anterior y otra con la siguiente (§78.4)
                if (a.AbsRadius < Norm31IC.CoordMinRadius)
                {
                    bool before = al.Take(i).Any(x => x.IsCurve), after = al.Skip(i + 1).Any(x => x.IsCurve);
                    if (before) { Add(rep.Rows, a, a.ArcPk, false, 2, "El radio de la curva es demasiado pequeño " + tag + ".", "4.5", M(a.AbsRadius), M(Norm31IC.CoordMinRadius)); failing.Add(a); }
                    if (after && !su) { Add(rep.Rows, a, a.ArcPk, false, 2, "El radio de la curva es demasiado pequeño " + tag + ".", "4.5", M(a.AbsRadius), M(Norm31IC.CoordMinRadius)); failing.Add(a); }
                }
            }
            string name = su ? "Coordinación de radios consecutivos – Sentido único" : "Coordinación de radios consecutivos - Doble sentido";
            foreach (var c in al.Where(x => x.IsCurve && !failing.Contains(x))) Add(rep.Passed, c, c.ArcPk, false, 2, name, "4.5", "", "");
        }

        // ---------------------------------------------------------------- 4.3.2 uso sistemático del radio mínimo

        static void Systematic(List<NormAlignment> al, NormRequest req, NormReport rep)
        {
            double rmin = Norm31IC.MinRadius(req.Group, req.Speed);
            var curves = al.Where(x => x.IsCurve && x.HasArc).ToList();
            if (rmin <= 0 || curves.Count == 0) return;
            var small = curves.Where(c => c.AbsRadius <= rmin + Tol).ToList();
            double lt = curves.Sum(c => c.ArcLength), ls = small.Sum(c => c.ArcLength);
            double pc = 100.0 * small.Count / curves.Count, pl = lt > 0 ? 100.0 * ls / lt : 0;
            bool byCount = pc > Norm31IC.SystematicPercent, byLength = pl > Norm31IC.SystematicPercent;
            if (!byCount && !byLength) return;
            double pk = req.EndPk;
            Add(rep.Rows, null, pk, true, 1, "Utilización sistemática de curvas de radio mínimo.", "4.3.2", "", "");
            if (byCount) Add(rep.Rows, null, pk, true, 1, "El porcentaje de curvas de radio mínimo supera el umbral establecido (" + small.Count + " / " + curves.Count + ").", "4.3.2", F3(pc), F3(Norm31IC.SystematicPercent));
            if (byLength) Add(rep.Rows, null, pk, true, 1, "El porcentaje de la longitud de las curvas de radio mínimo supera el umbral establecido (" + F3(ls) + " / " + F3(lt) + ").", "4.3.2", F3(pl), F3(Norm31IC.SystematicPercent));
        }

        // ---------------------------------------------------------------- clotoides

        /// <summary>4.4.1 existencia de curvas de transición; se evalúa en los tres grupos (D-2: el programa de referencia la omite en los grupos 1 y 2).</summary>
        static void Transitions(List<NormAlignment> al, int group, NormReport rep)
        {
            double thr = group == 3 ? 2500 : 5000;
            foreach (var a in al.Where(x => x.IsCurve && x.HasArc))
            {
                if (a.OmegaGon <= 6) continue;
                double r = a.AbsRadius;
                int n = rep.Rows.Count;
                if (r >= thr)
                {
                    string msg = "La curva no necesita clotoides (R >= " + (group == 3 ? "2500" : "5000") + " m)";
                    if (a.Ae != 0 && a.Le >= a.Ae * a.Ae / r - 0.01) Add(rep.Rows, a, a.ArcPk, true, 2, msg, "4.4.1", M(r), "");
                    if (a.As != 0 && a.Ls >= a.As * a.As / r - 0.01) Add(rep.Rows, a, a.ArcPk, true, 2, msg, "4.4.1", M(r), "");
                }
                else
                {
                    if (a.Ae != 0 && a.As != 0) continue; // control positivo
                    if (a.Ae == 0) Add(rep.Rows, a, a.ArcPk, false, 2, "No hay clotoide de entrada a la curva.", "4.4.1", "", "");
                    if (a.As == 0) Add(rep.Rows, a, a.ArcPk, false, 2, "No hay clotoide de salida a la curva.", "4.4.1", "", "");
                }
                if (rep.Rows.Count == n) Add(rep.Passed, a, a.ArcPk, false, 2, "Existencia de curvas de transición", "4.4.1", "", "");
            }
        }

        /// <summary>Clotoides de entrada y salida de las curvas (sin los ovoides, P-3): (radio de la curva, A, PK, curva).</summary>
        static IEnumerable<Tuple<double, double, double, NormAlignment>> ClothoidList(List<NormAlignment> al)
        {
            foreach (var a in al.Where(x => x.IsCurve))
            {
                if (a.Ae > 0 && !a.EntryOvoid) yield return Tuple.Create(a.AbsRadius, a.Ae, a.EntryPk, a);
                if (a.As > 0 && !a.ExitOvoid) yield return Tuple.Create(a.AbsRadius, a.As, a.ExitPk, a);
            }
        }

        /// <summary>Criterios III.1, III.2 y III.3 (4.4.3.3) y parámetro máximo (4.4.4), por este orden.</summary>
        static void Clothoids(List<NormAlignment> al, NormReport rep)
        {
            var list = ClothoidList(al).ToList();
            const string pv = "Clotoide no cumple la limitación por condición de percepción visual, ";
            foreach (var c in list)
            {
                double amin = Norm31IC.MinAIII1(c.Item1);
                if (c.Item2 < amin - Tol) Add(rep.Rows, c.Item4, c.Item3, false, 1, pv + "azimut >= 1/18 radianes.", "4.4.3.3 (CIII.1)", F3(c.Item2), F3(amin));
                else Add(rep.Passed, c.Item4, c.Item3, false, 1, "Criterio III.1 para parámetro mínimo de clotoide", "4.4.3.3 (CIII.1)", F3(c.Item2), F3(amin));
            }
            foreach (var c in list)
            {
                if (c.Item1 >= 972) continue;
                double amin = Norm31IC.MinAIII2(c.Item1);
                if (c.Item2 < amin - Tol) Add(rep.Rows, c.Item4, c.Item3, false, 1, pv + "retranqueo >= 0.5 m.", "4.4.3.3 (CIII.2)", F3(c.Item2), F3(amin));
                else Add(rep.Passed, c.Item4, c.Item3, false, 1, "Criterio III.2 para parámetro mínimo de clotoide", "4.4.3.3 (CIII.2)", F3(c.Item2), F3(amin));
            }
            foreach (var c in list)
            {
                double amin = Norm31IC.MinAIII3(c.Item1, c.Item4.OmegaGon);
                if (c.Item2 < amin - Tol) Add(rep.Rows, c.Item4, c.Item3, true, 1, pv + ">=1/5 Omega.", "4.4.3.3 (CIII.3)", F3(c.Item2), F3(amin));
                else Add(rep.Passed, c.Item4, c.Item3, false, 1, "Criterio III.3 para parámetro mínimo de clotoide", "4.4.3.3 (CIII.3)", F3(c.Item2), F3(amin));
            }
            foreach (var c in list)
            {
                double amax = Norm31IC.MaxClothoidA(c.Item1);
                if (c.Item2 > amax + Tol) Add(rep.Rows, c.Item4, c.Item3, false, 2, "Parámetro superior al máximo (1.5 veces la longitud mínima).", "4.4.4", M(c.Item2), M(amax));
                else Add(rep.Passed, c.Item4, c.Item3, false, 2, "Parámetro máximo de clotoide", "4.4.4", "", "");
            }
        }

        /// <summary>4.4.7 clotoide-clotoide sin arco (<c>CLOTVER2</c>).</summary>
        static void ClothoidVertex(List<NormAlignment> al, NormReport rep)
        {
            foreach (var a in al.Where(x => x.IsCurve && !x.HasArc))
                Add(rep.Rows, a, double.IsNaN(a.EntryPk) ? a.StartPk : a.EntryPk, false, 2, "No se deberían usar clotoides de vértice. Es necesaria una justificación.", "4.4.7", "", "");
        }

        // ---------------------------------------------------------------- listado

        /// <summary>La tabla de <c>ListingForm</c>: las 8 columnas de el programa de referencia, o 6 en la de cumplimientos.</summary>
        public static ListingTable ToTable(IList<NormRow> rows, bool passed)
        {
            var t = new ListingTable(passed ? "Cumplimiento de normativa" : "Comprobación de normativa");
            t.Columns.Add(new ListingColumn("Alin.", ListingAlign.Right));
            t.Columns.Add(new ListingColumn("P.K", ListingAlign.Right, 3));
            if (!passed) { t.Columns.Add(new ListingColumn("Tipo Aviso")); t.Columns.Add(new ListingColumn("Nivel")); }
            t.Columns.Add(new ListingColumn("Mensaje"));
            t.Columns.Add(new ListingColumn("Apartado"));
            t.Columns.Add(new ListingColumn("Valor", ListingAlign.Right));
            t.Columns.Add(new ListingColumn("ValorRef", ListingAlign.Right));
            foreach (var r in rows)
            {
                if (passed) t.AddRow(r.Alignment, r.Pk, r.Message, r.Section, r.Value, r.Reference);
                else t.AddRow(r.Alignment, r.Pk, r.Type, r.LevelName, r.Message, r.Section, r.Value, r.Reference);
            }
            return t;
        }
    }
}
