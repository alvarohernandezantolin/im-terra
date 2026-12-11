using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Sección de un PK para dibujarla en el perfil: el perfil de proyecto, las áreas de desmonte (Sd) y terraplén (St) y el texto.</summary>
    public sealed class ProfileSectionResult
    {
        /// <summary>PK pedido y PK con el que se ha calculado (el más cercano si el pedido no tiene sección).</summary>
        public double Pk, UsedPk;
        /// <summary>Cota de la rasante en el eje.</summary>
        public double ZAxis;
        public ProjectProfile Profile;
        public double Cut, Fill;
        public string Text = "";
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>Geometría de la sección en el dibujo: polilíneas de la sección y del terreno, marco (4 esquinas) y punto del texto.</summary>
    public sealed class ProfileSectionDrawing
    {
        public readonly List<double[]> Section = new List<double[]>();
        public readonly List<double[]> Terrain = new List<double[]>();
        public double[][] Frame = new double[4][];
        public double[] TextAt;
    }

    /// <summary>Dibujar Sección en Perfil (spec 064d, RF-4): la sección terminada de un segmento en un PK, con las mismas áreas que <c>ITAREAS</c>
    /// (<see cref="AreasSegment"/> y <see cref="AreaMeasure"/>), y el texto «P.K.: … Sd: … St: …» de el programa de referencia (long.msg 4,64).</summary>
    public static class ProfileSection
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F3(double v) { return v.ToString("0.000", Inv); }

        static ProfileSectionResult Try(SegmentData d, double pk, AreaOptions o)
        {
            var info = AreasSegment.At(d, new List<double> { pk }, true);
            var p = info.Profiles[0];
            var a = AreaMeasure.Measure(p, o ?? new AreaOptions(), d.Section.EarthThickness, d.Section.TransitThickness, d.Section.TopsoilThickness);
            var r = new ProfileSectionResult { Pk = pk, UsedPk = pk, ZAxis = GradeQuery.ElevationAt(d.Grade, pk), Profile = p, Cut = a.Cut, Fill = a.Fill };
            r.Warnings.AddRange(info.Warnings);
            return r;
        }

        /// <summary>La sección del PK; si no se puede calcular (fuera del segmento, sin rasante o sin terreno en ese PK), la del PK calculable más cercano
        /// (los del segmento cada 5 m y los puntos singulares), como el programa de referencia.</summary>
        public static ProfileSectionResult At(SegmentData d, double pk, AreaOptions o)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (d.Tra == null || d.Tra.Profiles.Count == 0) throw new InvalidOperationException(AreasSegment.NoTerrain);
            ProfileSectionResult r = null;
            Exception first = null;
            try { r = Try(d, pk, o); }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException) { first = ex; }
            if (r == null)
            {
                var candidates = PavementSegment.Pks(d, new PavementSegmentOptions { Interval = 5, Singular = true }).OrderBy(c => Math.Abs(c - pk)).ToList();
                foreach (double c in candidates)
                {
                    try { r = Try(d, c, o); r.Pk = pk; break; }
                    catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException) { }
                }
                if (r == null) throw new InvalidOperationException("No hay sección calculable cerca del P.K. " + F3(pk) + (first != null ? ": " + first.Message : "."));
            }
            r.Text = "P.K.:" + F3(r.UsedPk) + "  Sd:" + F3(r.Cut) + "  St:" + F3(r.Fill) + (Math.Abs(r.UsedPk - pk) > 1e-6 ? " (más cercano a " + F3(pk) + ")" : "");
            return r;
        }

        /// <summary>
        /// La sección en el dibujo (D-28): horizontal a escala 1:1 y vertical con la exageración del perfil; la rasante del eje cae en (x, y). El marco rodea la
        /// sección y el terreno con <paramref name="margin"/> m y el texto va debajo, a una altura de texto y media del marco.
        /// </summary>
        public static ProfileSectionDrawing Drawing(ProfileSectionResult r, double x, double y, double exaggeration, double margin, double textHeight = 1.5)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var g = new ProfileSectionDrawing();
            foreach (var v in r.Profile.Vertices) g.Section.Add(new[] { x + v.X, y + (v.ZTop - r.ZAxis) * exaggeration });
            foreach (var t in r.Profile.Terrain.OrderBy(t => t.Offset)) g.Terrain.Add(new[] { x + t.Offset, y + (t.Elevation - r.ZAxis) * exaggeration });
            var all = g.Section.Concat(g.Terrain).ToList();
            if (all.Count == 0) all.Add(new[] { x, y });
            double x0 = all.Min(q => q[0]) - margin, x1 = all.Max(q => q[0]) + margin, y0 = all.Min(q => q[1]) - margin, y1 = all.Max(q => q[1]) + margin;
            g.Frame = new[] { new[] { x0, y0 }, new[] { x1, y0 }, new[] { x1, y1 }, new[] { x0, y1 } };
            g.TextAt = new[] { (x0 + x1) / 2, y0 - 1.5 * textHeight };
            return g;
        }
    }
}
