using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Secciones de proyecto en el dibujo (spec 007): lee el eje (ITEJE), la rasante (ITRASDEFINIR) y la superficie actual, calcula con <c>IMTerra.Core.Section</c>
    /// y dibuja la planta, las transversales y la superficie de proyecto, o exporta el .TRA modificado.
    /// </summary>
    public static class SectionService
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Todo lo necesario para calcular las secciones de un eje.</summary>
        public sealed class Input
        {
            public PlanAxis Axis;
            public GradeLine Grade;
            public ISurface Surface;
            public SectionParameters Parameters;
            public TypicalSection Section;
            public List<double> Pks;
            public readonly List<string> Warnings = new List<string>();
        }

        /// <summary>Carga el eje, la rasante y la superficie actual y construye la sección tipo y los parámetros de las opciones.</summary>
        public static Input Load(Transaction tr, Database db, ObjectId axisId, ObjectId gradeId, SectionBaseOptions o)
        {
            var inp = new Input();
            string aw, gw; ProfileFrame frame;
            inp.Axis = AxisService.Load(tr, axisId, out aw);
            inp.Grade = GradeService.Load(tr, gradeId, out frame, out gw);
            if (aw != null) inp.Warnings.Add(aw);
            if (gw != null) inp.Warnings.Add(gw);
            inp.Surface = Prompts.CurrentSurface(db);
            if (inp.Surface == null) throw new InvalidOperationException("No hay superficie actual: cargue o defina el terreno antes (ITSUP).");
            // Segmento (spec 032a, RF-12): sus componentes sustituyen a los datos de las opciones; lo que no tenga se toma de las opciones
            SegmentData seg = null;
            string segName = null;
            if (!string.IsNullOrWhiteSpace(o.SegmentFile))
            {
                string segFolder;
                var rs = IMTerra.Commands.SegmentCommands.LoadSegment(o.SegmentFile, out segFolder);
                seg = SegmentFiles.Load(rs, segFolder);
                segName = rs.Name;
                if (seg.Section == null && seg.Per == null && seg.Sob == null) inp.Warnings.Add("El segmento «" + rs.Name + "» no tiene sección, peralte ni sobreancho: se usan los datos de las opciones.");
            }
            inp.Section = seg != null && seg.Section != null ? seg.Section : o.BuildSection();
            inp.Parameters = new SectionParameters { Bombeo = o.Bombeo };
            if (seg != null && seg.Per != null) inp.Parameters.Per = seg.Per;
            else if (!string.IsNullOrWhiteSpace(o.PerFile)) inp.Parameters.Per = PerFile.Read(o.PerFile.Trim());
            if (seg != null && seg.Sob != null) inp.Parameters.Sob = seg.Sob;
            else if (!string.IsNullOrWhiteSpace(o.SobFile)) inp.Parameters.Sob = SobFile.Read(o.SobFile.Trim());
            if (!(o.Interval > 0)) throw new FormatException("El intervalo debe ser positivo.");
            double a = Math.Max(inp.Axis.StartPk, inp.Grade.StartPk), b = Math.Min(inp.Axis.EndPk, inp.Grade.EndPk);
            if (b <= a) throw new InvalidOperationException("El eje y la rasante no comparten ningún tramo de PK.");
            inp.Pks = SectionPks.Build(inp.Axis, o.Interval).Where(pk => pk >= a - 1e-6 && pk <= b + 1e-6).ToList();
            return inp;
        }

        public static List<ProjectSection> Compute(Input inp, bool subgrade)
        {
            return SectionProject.SolveAll(inp.Axis, inp.Grade, inp.Surface, inp.Parameters, inp.Section, inp.Pks, subgrade, inp.Warnings);
        }

        /// <summary>Texto con los avisos (los primeros y cuántos más).</summary>
        public static string WarningText(IList<string> warnings, int max = 6)
        {
            if (warnings.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            sb.Append("\n** ").Append(warnings.Count).Append(" avisos:");
            foreach (string w in warnings.Take(max)) sb.Append("\n  · ").Append(w);
            if (warnings.Count > max) sb.Append("\n  · … y ").Append(warnings.Count - max).Append(" más");
            return sb.ToString();
        }

        static string LayerName(string s) { return CadUtil.CleanSymbolName(s); }

        /// <summary>Polilíneas 3D por código y lado a lo largo del eje. Devuelve cuántas se dibujan.</summary>
        public static int DrawPlan(Transaction tr, Database db, PlanAxis axis, IList<ProjectSection> sections, string prefix)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            foreach (var line in SectionPlan.Lines(axis, sections))
            {
                if (line.Points.Count < 2) continue;
                string layer = LayerName(prefix + "-" + line.Code + "-" + line.Side);
                CadUtil.EnsureLayer(tr, db, layer, ColorOf(line.Code));
                var pts = new Point3dCollection();
                foreach (var p in line.Points) pts.Add(new Point3d(p.X, p.Y, p.Z));
                var pl = new Polyline3d(Poly3dType.SimplePoly, pts, false) { Layer = layer };
                CadUtil.Add(tr, ms, pl);
                n++;
            }
            return n;
        }

        static short ColorOf(string code)
        {
            switch (code)
            {
                case "0": return 1;
                case "30": return 7;
                case "45": return 4;
                case "48": return 6;
                case "80": return 2;
                case "139": return 3;
                case "119": return 5;
                default: return 8;
            }
        }

        /// <summary>Dibuja cada sección (terreno y proyecto) en una hoja de columnas desde <paramref name="origin"/>; las cotas se dibujan relativas a la rasante.</summary>
        public static int DrawSections(Transaction tr, Database db, Input inp, IList<ProjectSection> sections, Point3d origin, SectionDrawOptions o)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            string layer = LayerName(o.Layer), layerT = LayerName(o.Layer + "-TERRENO"), layerX = LayerName(o.Layer + "-TEXTO");
            CadUtil.EnsureLayer(tr, db, layer, 1);
            CadUtil.EnsureLayer(tr, db, layerT, 8);
            CadUtil.EnsureLayer(tr, db, layerX, 7);
            var style = CadUtil.EnsureTextStyle(tr, db, "");
            int n = 0;
            int cols = Math.Max(1, o.Columns);
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                double z0 = s.Points.Count == 0 ? 0 : s.Points.OrderBy(p => Math.Abs(p.Offset)).First().Elevation;
                double bx = origin.X + (i % cols) * o.Spacing, by = origin.Y - (i / cols) * o.Spacing;
                var p0 = AxisQuery.PointAt(inp.Axis, s.Pk);
                var terr = SectionTerrain.Transversal(inp.Surface, p0.X, p0.Y, p0.Azimuth, inp.Section.MaxDistance);
                if (terr.Count >= 2)
                    CadUtil.AddPolyline(tr, ms, layerT, terr.Select(t => new Point2d(bx + t.Offset, by + t.Elevation - z0)).ToList());
                if (s.Points.Count >= 2)
                    CadUtil.AddPolyline(tr, ms, layer, s.Points.Select(t => new Point2d(bx + t.Offset, by + t.Elevation - z0)).ToList());
                CadUtil.AddText(tr, db, ms, layerX, style, "PK " + GeomUtil.FormatPk(s.Pk), new Point3d(bx, by + o.TextHeight * 3, 0), o.TextHeight, 0, TextHorizontalMode.TextCenter, TextVerticalMode.TextBottom);
                n++;
            }
            return n;
        }

        /// <summary>Superficie de proyecto como caras 3D (una por triángulo). Devuelve cuántas.</summary>
        public static int DrawSurface(Transaction tr, Database db, PlanAxis axis, IList<ProjectSection> sections, string layerName)
        {
            var tin = SectionSurface.Build(axis, sections);
            string layer = LayerName(layerName);
            CadUtil.EnsureLayer(tr, db, layer, 3);
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            for (int t = 0; t < tin.T.Length; t += 3)
            {
                Point3d P(int k) { return new Point3d(tin.X[tin.T[t + k]], tin.Y[tin.T[t + k]], tin.Z[tin.T[t + k]]); }
                var f = new Face(P(0), P(1), P(2), P(2), true, true, true, true) { Layer = layer };
                CadUtil.Add(tr, ms, f);
                n++;
            }
            return n;
        }

        public static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }
    }
}
