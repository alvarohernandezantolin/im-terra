using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Familias de líneas que se replantean y el lado (spec 027b, RF-3).</summary>
    public sealed class SegmentLineSelection
    {
        public bool Axis = true, Lanes = true, Shoulders = true, Verges = true, FirmEdges = true, Ditches = true, Slopes = true;
        public StakeSide Side = StakeSide.Both;

        /// <summary>Verdadero si la línea es de una familia elegida y del lado pedido (el eje vale para cualquier lado). El fondo de cuneta solo sale en el listado de Cunetas.</summary>
        public bool Accepts(SectionLinePoint p)
        {
            if (p.Side != 0 && Side != StakeSide.Both && p.Side != (Side == StakeSide.Left ? -1 : 1)) return false;
            switch (p.Kind)
            {
                case SectionLineKind.Axis: return Axis;
                case SectionLineKind.Lane: return Lanes;
                case SectionLineKind.Shoulder: return Shoulders;
                case SectionLineKind.Verge: return Verges;
                case SectionLineKind.FirmEdge: return FirmEdges;
                case SectionLineKind.DitchEdge: return Ditches;
                case SectionLineKind.SlopeToe: return Slopes;
                default: return false;
            }
        }

        public static bool IsPlatform(SectionLineKind k)
        {
            return k == SectionLineKind.Axis || k == SectionLineKind.Lane || k == SectionLineKind.Shoulder || k == SectionLineKind.Verge;
        }
    }

    /// <summary>
    /// Listados de replanteo de un segmento a partir de sus perfiles de proyecto (spec 027b, RF-3 a RF-6): Líneas, Taludes, Cunetas, Plataformas y Cotas.
    /// Todos salen de <see cref="SectionLines"/>; las X e Y son las del eje en cada P.K.
    /// </summary>
    public static class SegmentListing
    {
        static void Check(PlanAxis axis, IList<ProjectProfile> profiles)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (profiles == null || profiles.Count == 0) throw new ArgumentException("No hay perfiles en el rango de P.K.");
        }

        /// <summary>Filas de un P.K. (los puntos ya filtrados, de izquierda a derecha) con sus coordenadas.</summary>
        static void Add(StakeTable t, PlanAxis axis, ProjectProfile pr, IList<SectionLinePoint> points, Func<SectionLinePoint, StakeRow> make)
        {
            if (points.Count == 0) return;
            var on = StakeAxis.PointsAtOffsets(axis, new[] { new StakePk { Pk = pr.Pk } }, points.Select(x => x.Offset).ToList());
            if (on.Count != points.Count) { t.Warnings.Add("El P.K. " + F(pr.Pk) + " queda fuera del eje: se omite."); return; }
            for (int i = 0; i < points.Count; i++)
            {
                var row = make(points[i]);
                row.Pk = pr.Pk; row.Offset = points[i].Offset; row.X = on[i].X; row.Y = on[i].Y;
                if (t.Frame != null) row.Reading = t.Frame.Read(row.X, row.Y);
                t.Rows.Add(row);
            }
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        /// <summary>Replanteo de líneas (RF-3): cota de rasante menos <paramref name="depth"/> (capa o espesor) en las líneas de la plataforma.</summary>
        public static StakeTable Lines(PlanAxis axis, IList<ProjectProfile> profiles, SegmentLineSelection sel, Func<SectionLinePoint, double> depth = null, StakeFrame frame = null)
        {
            Check(axis, profiles);
            sel = sel ?? new SegmentLineSelection();
            var t = new StakeTable { Kind = StakeTableKind.SegmentLines, Frame = frame };
            foreach (var pr in profiles)
                Add(t, axis, pr, SectionLines.Of(pr, t.Warnings).Where(sel.Accepts).ToList(),
                    p => new StakeRow { Z = p.Z - (depth != null && SegmentLineSelection.IsPlatform(p.Kind) ? depth(p) : 0), Code = p.Code });
            if (t.Rows.Count == 0) t.Warnings.Add("Ninguna de las líneas elegidas existe en esos P.K.");
            return t;
        }

        static bool OnSide(SectionLinePoint p, StakeSide side) { return p.Side == 0 || side == StakeSide.Both || p.Side == (side == StakeSide.Left ? -1 : 1); }

        static StakeTable Platformlike(PlanAxis axis, IList<ProjectProfile> profiles, StakeSide side, Func<SectionLinePoint, bool> take, Func<SectionLinePoint, string> code, string empty)
        {
            Check(axis, profiles);
            var t = new StakeTable { Kind = StakeTableKind.SegmentPlatform };
            int noGround = 0;
            foreach (var pr in profiles)
                Add(t, axis, pr, SectionLines.Of(pr, t.Warnings).Where(p => take(p) && OnSide(p, side)).ToList(), p =>
                {
                    double g;
                    if (!SectionLines.GroundAt(pr, p.Offset, out g)) noGround++;
                    return new StakeRow { Z = p.Z, GroundZ = g, Slope = p.Slope, Code = code(p) };
                });
            if (noGround > 0) t.Warnings.Add(noGround + " puntos sin terreno: van sin cota del terreno ni cota roja.");
            if (t.Rows.Count == 0) t.Warnings.Add(empty);
            return t;
        }

        /// <summary>Vértices de la plataforma (RF-5) con los códigos de el programa de referencia: 0 eje, 30 carril, 45 arcén, 48 berma y 80 pie de firme.</summary>
        public static StakeTable Platform(PlanAxis axis, IList<ProjectProfile> profiles, StakeSide side)
        {
            return Platformlike(axis, profiles, side, p => SegmentLineSelection.IsPlatform(p.Kind) || p.Kind == SectionLineKind.FirmEdge,
                p => p.Kind == SectionLineKind.Axis ? "0" : p.Kind == SectionLineKind.Lane ? "30" : p.Kind == SectionLineKind.Shoulder ? "45" : p.Kind == SectionLineKind.Verge ? "48" : "80",
                "No existen datos a listar.");
        }

        /// <summary>Vértices de las cunetas (RF-5): 98 el borde exterior y 97 el fondo.</summary>
        public static StakeTable Ditches(PlanAxis axis, IList<ProjectProfile> profiles, StakeSide side)
        {
            return Platformlike(axis, profiles, side, p => p.Kind == SectionLineKind.DitchEdge || p.Kind == SectionLineKind.DitchBottom,
                p => p.Kind == SectionLineKind.DitchEdge ? "98" : "97", "No existen datos a listar: la sección no tiene cunetas en esos P.K.");
        }

        /// <summary>Cabezas y pies de talud contra el terreno (RF-6), con el código 200.</summary>
        public static StakeTable Slopes(PlanAxis axis, IList<ProjectProfile> profiles, StakeSide side)
        {
            return Platformlike(axis, profiles, side, p => p.Kind == SectionLineKind.SlopeToe, p => "200", "No existen datos a listar: no hay taludes que lleguen al terreno.");
        }

        /// <summary>
        /// Tabla de cotas (RF-4): los P.K. en filas y una columna por línea elegida, de izquierda a derecha («…, Carril 1.I, Eje, Carril 1.D, …»), en blanco donde
        /// la línea no existe [APP §57].
        /// </summary>
        public static ListingTable Elevations(IList<ProjectProfile> profiles, SegmentLineSelection sel, List<string> warnings = null)
        {
            if (profiles == null || profiles.Count == 0) throw new ArgumentException("No hay perfiles en el rango de P.K.");
            sel = sel ?? new SegmentLineSelection();
            // la tabla de cotas incluye además el fondo de la cuneta (columna «97» de el programa de referencia)
            var rows = profiles.Select(pr => new { pr.Pk, Points = SectionLines.Of(pr, warnings).Where(p => sel.Accepts(p) || (p.Kind == SectionLineKind.DitchBottom && sel.Ditches && OnSide(p, sel.Side))).ToList() }).ToList();
            // columnas: de fuera adentro a la izquierda, el eje y de dentro afuera a la derecha; el orden dentro de cada lado es el de la sección más completa
            var left = Columns(rows.Select(r => r.Points.Where(p => p.Side < 0).Reverse().Select(p => p.Name).ToList()));
            left.Reverse();
            var right = Columns(rows.Select(r => r.Points.Where(p => p.Side > 0).Select(p => p.Name).ToList()));
            var names = new List<string>(left);
            if (sel.Axis) names.Add("Eje");
            names.AddRange(right);
            var t = new ListingTable("LISTADO DE COTAS");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            foreach (string n in names) t.Columns.Add(new ListingColumn(n, ListingAlign.Right, 3));
            foreach (var r in rows)
            {
                var v = new List<object> { r.Pk };
                foreach (string n in names)
                {
                    var p = r.Points.FirstOrDefault(x => x.Name == n);
                    v.Add(p == null ? (object)"" : p.Z);
                }
                t.AddRow(v.ToArray());
            }
            return t;
        }

        /// <summary>Une las listas de nombres de cada P.K. (del eje hacia fuera) conservando el orden: cada nombre nuevo entra detrás del que le precede en su P.K.</summary>
        static List<string> Columns(IEnumerable<List<string>> perPk)
        {
            var res = new List<string>();
            foreach (var names in perPk)
            {
                int at = 0;
                foreach (string n in names)
                {
                    int i = res.IndexOf(n);
                    if (i >= 0) { at = Math.Max(at, i + 1); continue; }
                    res.Insert(at, n);
                    at++;
                }
            }
            return res;
        }
    }
}
