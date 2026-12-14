using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones comunes de las conversiones a puntos (spec 053).</summary>
    public class PointConvertOptions
    {
        /// <summary>Nivel de los puntos creados (0-4).</summary>
        public int Level;
        public string Layer = "PUNTOS";
        /// <summary>Distancia en planta a la que dos puntos son el mismo (D-2: 1 mm).</summary>
        public double Tolerance = 0.001;
    }

    /// <summary>Eje y perfiles transversales a puntos (RF-2).</summary>
    public class CrossPointOptions : PointConvertOptions
    {
        /// <summary>Rango de PK (extremos incluidos); 0 en el final = fin del eje. Si el inicial es mayor que el final se intercambian.</summary>
        public double PkStart, PkEnd;
        /// <summary>Código = el del vértice del perfil; si no, «P.K.:pk».</summary>
        public bool AssignCodes;
        /// <summary>Una polilínea 3D por perfil y el contorno de los perfiles.</summary>
        public bool DrawProfiles, DrawContour;
        /// <summary>Lo que se admite fuera de los extremos del eje (D-3: 1 mm).</summary>
        public double AxisTolerance = 0.001;
    }

    /// <summary>Eje y perfil longitudinal a puntos (RF-3).</summary>
    public class ProfilePointOptions : PointConvertOptions
    {
        public double PkStart, PkEnd;
        public double AxisTolerance = 0.001;
    }

    public class ConvertResult
    {
        /// <summary>Los puntos nuevos (en <see cref="EditResult.Added"/>), los avisos y el resumen.</summary>
        public EditResult Points = new EditResult();
        /// <summary>Perfiles en planta (con su cota), uno por perfil de 2 vértices o más, si se piden.</summary>
        public List<List<XYZ>> Profiles = new List<List<XYZ>>();
        /// <summary>Contorno cerrado de los perfiles (sin repetir el primero al final); null si no se pide o hay menos de dos perfiles.</summary>
        public List<XYZ> Contour;
        /// <summary>Puntos no creados por coincidir (≤ tolerancia) con otro, y vértices con el PK fuera del eje.</summary>
        public int Duplicates, OutOfAxis;
    }

    /// <summary>
    /// Puntos a partir de una superficie, de un eje con sus perfiles transversales o de un eje con su perfil longitudinal (spec 053, §69):
    /// el nombre es un contador que empieza en el mayor nombre numérico + 1 y avanza por cada candidato, también por los que no dan punto (D-1);
    /// un punto a ≤ 1 mm en planta de otro (del dibujo o del mismo cálculo) no se crea y se conserva el primero (D-2).
    /// </summary>
    public static class PointConvert
    {
        /// <summary>Mayor nombre numérico + 1 (1 si no hay ninguno), como <see cref="NameAllocator"/>.</summary>
        public static long FirstNumber(IEnumerable<EditPoint> existing)
        {
            long max = 0;
            foreach (var p in existing)
            {
                if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                long v;
                if (PointNames.IsNumeric(p.Name) && p.Name.Length <= 18 && long.TryParse(p.Name, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v > max) max = v;
            }
            return max + 1;
        }

        /// <summary>Código de los puntos de una superficie: «SUP-» y su nombre en mayúsculas (el programa de referencia: <c>SUP-SOLERA</c>).</summary>
        public static string SurfaceCode(string surfaceName)
        {
            return "SUP-" + (surfaceName ?? "").Trim().ToUpperInvariant();
        }

        /// <summary>Código de un punto de transversal sin «Asignar códigos»: «P.K.:» y el PK con 3 decimales.</summary>
        public static string PkCode(double pk) { return "P.K.:" + pk.ToString("0.000", CultureInfo.InvariantCulture); }

        static string Name(long n) { return n.ToString(CultureInfo.InvariantCulture); }

        static NearPointIndex Index(IEnumerable<EditPoint> existing, double tol)
        {
            var idx = new NearPointIndex(tol > 0 ? tol : 0.001);
            foreach (var p in existing) if (p != null && !double.IsNaN(p.X) && !double.IsNaN(p.Y)) idx.Add(p.X, p.Y);
            return idx;
        }

        static EditPoint New(string name, double x, double y, double z, string code, PointConvertOptions o)
        {
            return new EditPoint { Name = name, X = x, Y = y, Z = z, Code = code ?? "", Level = Levels.Normalize(o.Level), Layer = o.Layer ?? "" };
        }

        static void Summary(ConvertResult r, string what)
        {
            if (r.Duplicates > 0) r.Points.Warnings.Add(r.Duplicates + (r.Duplicates == 1 ? " punto coincide" : " puntos coinciden") + " (a 1 mm o menos) con otro y no se " + (r.Duplicates == 1 ? "ha" : "han") + " creado.");
            if (r.OutOfAxis > 0) r.Points.Warnings.Add(r.OutOfAxis + (r.OutOfAxis == 1 ? " vértice tiene" : " vértices tienen") + " el PK fuera del eje y no se " + (r.OutOfAxis == 1 ? "ha" : "han") + " convertido.");
            r.Points.Info.Add(r.Points.Added.Count + (r.Points.Added.Count == 1 ? " punto creado" : " puntos creados") + what + ".");
        }

        // ------------------------------------------------------------- Vértices de superficie

        /// <summary>Un punto por vértice de la superficie, en su orden (RF-1): código «SUP-nombre».</summary>
        public static ConvertResult FromSurface(Tin tin, string surfaceName, IEnumerable<EditPoint> existing, PointConvertOptions o)
        {
            if (tin == null) throw new ArgumentNullException("tin");
            o = o ?? new PointConvertOptions();
            var all = existing == null ? new List<EditPoint>() : existing.ToList();
            var r = new ConvertResult();
            var idx = Index(all, o.Tolerance);
            long next = FirstNumber(all);
            string code = SurfaceCode(surfaceName);
            for (int i = 0; i < tin.VertexCount; i++)
            {
                string name = Name(next++);
                double x = tin.X[i], y = tin.Y[i];
                if (!idx.TryAdd(x, y)) { r.Duplicates++; continue; }
                r.Points.Added.Add(New(name, x, y, tin.Z[i], code, o));
            }
            Summary(r, " de los vértices de la superficie");
            return r;
        }

        /// <summary>Una malla como superficie actual (P-1): un punto por nodo con cota, por filas de norte a sur y de oeste a este.</summary>
        public static ConvertResult FromGrid(GridDem grid, string surfaceName, IEnumerable<EditPoint> existing, PointConvertOptions o)
        {
            if (grid == null) throw new ArgumentNullException("grid");
            o = o ?? new PointConvertOptions();
            var all = existing == null ? new List<EditPoint>() : existing.ToList();
            var r = new ConvertResult();
            var idx = Index(all, o.Tolerance);
            long next = FirstNumber(all);
            string code = SurfaceCode(surfaceName);
            for (int row = 0; row < grid.Rows; row++)
                for (int c = 0; c < grid.Cols; c++)
                {
                    float z = grid.Get(c, row);
                    if (float.IsNaN(z)) continue;
                    string name = Name(next++);
                    double x = grid.CellX(c), y = grid.CellY(row);
                    if (!idx.TryAdd(x, y)) { r.Duplicates++; continue; }
                    r.Points.Added.Add(New(name, x, y, z, code, o));
                }
            Summary(r, " de los nodos de la malla");
            return r;
        }

        // ------------------------------------------------------------- Rango de PK

        static void Range(PlanAxis axis, double start, double end, out double a, out double b)
        {
            if (end > 0 && start > end) { double t = start; start = end; end = t; }
            // Desde el principio o hasta el final del eje = sin límite: lo que cae fuera del eje lo cuenta OnAxis (D-3).
            a = start > axis.StartPk ? start : double.NegativeInfinity;
            b = end > 0 && end < axis.EndPk ? end : double.PositiveInfinity;
        }

        static bool InRange(double pk, double a, double b) { return pk >= a - 1e-6 && pk <= b + 1e-6; }

        static bool OnAxis(PlanAxis axis, double pk, double tol) { return pk >= axis.StartPk - tol - 1e-9 && pk <= axis.EndPk + tol + 1e-9; }

        static void RequireAxis(PlanAxis axis)
        {
            if (axis == null) throw new ArgumentNullException("axis");
            if (axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
        }

        // ------------------------------------------------------------- Eje y transversales

        /// <summary>
        /// Un punto por vértice de cada perfil del <c>.TRA</c> con el PK en el rango (RF-2): en el PK del eje, a la distancia del vértice
        /// perpendicular al eje (positiva a la derecha), con la cota del perfil; y, si se piden, los perfiles en planta y su contorno.
        /// </summary>
        public static ConvertResult FromCross(PlanAxis axis, TraDocument tra, IEnumerable<EditPoint> existing, CrossPointOptions o)
        {
            RequireAxis(axis);
            if (tra == null) throw new ArgumentNullException("tra");
            o = o ?? new CrossPointOptions();
            var all = existing == null ? new List<EditPoint>() : existing.ToList();
            var r = new ConvertResult();
            var idx = Index(all, o.Tolerance);
            long next = FirstNumber(all);
            double a, b;
            Range(axis, o.PkStart, o.PkEnd, out a, out b);
            var plans = new List<List<XYZ>>();
            int inRange = 0; bool skew = false;
            foreach (var prof in tra.Profiles)
            {
                if (!InRange(prof.Pk, a, b)) continue;
                inRange++;
                if (!OnAxis(axis, prof.Pk, o.AxisTolerance)) { r.OutOfAxis += prof.Points.Count; next += prof.Points.Count; continue; }
                if (Math.Abs(prof.Skew) > 1e-9) skew = true;
                var ap = AxisQuery.PointAt(axis, prof.Pk);
                var plan = new List<XYZ>(prof.Points.Count);
                foreach (var v in prof.Points)
                {
                    var xy = CrossPlanDraw.At(ap, v.Offset);
                    plan.Add(new XYZ(xy.X, xy.Y, v.Elevation));
                    string name = Name(next++);
                    if (!idx.TryAdd(xy.X, xy.Y)) { r.Duplicates++; continue; }
                    r.Points.Added.Add(New(name, xy.X, xy.Y, v.Elevation, o.AssignCodes ? (v.Layer ?? "") : PkCode(prof.Pk), o));
                }
                if (plan.Count > 0) plans.Add(plan);
                if (o.DrawProfiles && plan.Count >= 2) r.Profiles.Add(plan);
            }
            if (inRange == 0) r.Points.Warnings.Add("En el rango de PK no hay ningún perfil.");
            if (skew) r.Points.Warnings.Add("Hay perfiles esviados: se han convertido con la perpendicular al eje.");
            if (o.DrawContour && plans.Count >= 2) r.Contour = Contour(plans);
            Summary(r, " de los perfiles transversales");
            return r;
        }

        /// <summary>
        /// Contorno de los perfiles en planta (§69): el primer perfil entero, el extremo derecho de cada perfil intermedio, el último entero al
        /// revés y el extremo izquierdo de cada intermedio de vuelta.
        /// </summary>
        public static List<XYZ> Contour(IList<List<XYZ>> plans)
        {
            var c = new List<XYZ>();
            c.AddRange(plans[0]);
            for (int i = 1; i < plans.Count - 1; i++) c.Add(plans[i][plans[i].Count - 1]);
            for (int k = plans[plans.Count - 1].Count - 1; k >= 0; k--) c.Add(plans[plans.Count - 1][k]);
            for (int i = plans.Count - 2; i >= 1; i--) c.Add(plans[i][0]);
            return c;
        }

        // ------------------------------------------------------------- Eje y longitudinal

        /// <summary>Un punto por vértice del perfil longitudinal con el PK en el rango, sobre el eje, con su cota y su código (RF-3).</summary>
        public static ConvertResult FromProfile(PlanAxis axis, LonDocument lon, IEnumerable<EditPoint> existing, ProfilePointOptions o)
        {
            RequireAxis(axis);
            if (lon == null) throw new ArgumentNullException("lon");
            o = o ?? new ProfilePointOptions();
            var all = existing == null ? new List<EditPoint>() : existing.ToList();
            var r = new ConvertResult();
            var idx = Index(all, o.Tolerance);
            long next = FirstNumber(all);
            double a, b;
            Range(axis, o.PkStart, o.PkEnd, out a, out b);
            int inRange = 0;
            foreach (var v in lon.Points)
            {
                if (!InRange(v.Pk, a, b)) continue;
                inRange++;
                string name = Name(next++);
                if (!OnAxis(axis, v.Pk, o.AxisTolerance)) { r.OutOfAxis++; continue; }
                var ap = AxisQuery.PointAt(axis, v.Pk);
                if (!idx.TryAdd(ap.X, ap.Y)) { r.Duplicates++; continue; }
                r.Points.Added.Add(New(name, ap.X, ap.Y, v.Elevation, v.Comment ?? "", o));
            }
            if (inRange == 0) r.Points.Warnings.Add("En el rango de PK no hay ningún vértice del perfil.");
            Summary(r, " del perfil longitudinal");
            return r;
        }
    }
}
