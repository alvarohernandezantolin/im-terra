using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de las mediciones de áreas (spec 038): una sección de muestra (dos carriles con arcén, cuneta a la izquierda y terreno inclinado) con el perfil de
        // proyecto calculado por el mismo código que los comandos, coloreado por tipo de tramo, y las medidas del comando elegido.

        static readonly CultureInfo InvA = CultureInfo.InvariantCulture;

        /// <summary>Sección de muestra: carriles y arcenes de 3,5 y 1 m, cuneta a la izquierda y terreno que baja a la derecha (desmonte a la izquierda y terraplén a la derecha).</summary>
        internal static ProjectProfile AreasSampleProfile()
        {
            var s = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1.5 };
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2 });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 1.0, SlopePercent = -4 });
            }
            s.DitchLeft.Add(new DitchPoint(0.8, -0.5)); s.DitchLeft.Add(new DitchPoint(1.8, 0.1));
            var terrain = new List<TraPoint>();
            for (int x = -30; x <= 30; x += 6) terrain.Add(new TraPoint { Offset = x, Elevation = 100.2 - 0.10 * x });
            return ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, terrain);
        }

        static Color KindColor(StretchKind k)
        {
            switch (k)
            {
                case StretchKind.Lane: return Color.FromArgb(110, 120, 130);
                case StretchKind.Shoulder: return Color.FromArgb(150, 160, 170);
                case StretchKind.Verge: return Color.FromArgb(180, 170, 120);
                case StretchKind.FirmFace: return Color.FromArgb(200, 150, 60);
                case StretchKind.Ditch: return Color.FromArgb(0, 190, 210);
                case StretchKind.CutSlope: return Color.FromArgb(220, 90, 90);
                case StretchKind.FillSlope: return Color.FromArgb(120, 200, 120);
                default: return Color.White;
            }
        }

        /// <summary>Dibuja un perfil de proyecto sobre su terreno (compartido con la vista previa de la cubicación, spec 039).</summary>
        internal static void DrawAreasProfile(Graphics g, Rectangle r, ProjectProfile p, double xMin, double xMax)
        {
            var ter = p.TerrainLine();
            double zMin = p.Vertices.Min(v => Math.Min(v.ZTop, v.ZBottom)) - 1, zMax = Math.Max(p.Vertices.Max(v => v.ZTop), 100.2 + 2) + 0.5;
            float pad = 30, top = r.Top + 62, w = r.Width - 2 * pad, h = r.Height - 200;
            float sc = (float)Math.Min(w / (xMax - xMin), h / (zMax - zMin));
            Func<double, double, PointF> pt = (x, z) => new PointF(r.Left + pad + (float)((x - xMin) * sc), top + (float)((zMax - z) * sc));
            using (var terrainPen = new Pen(Color.FromArgb(200, 170, 110), 2f))
            using (var txt = new SolidBrush(Color.FromArgb(200, 210, 220)))
            using (var f = new Font("Segoe UI", 8f))
            {
                var tl = ter.Where(t => t[0] >= xMin && t[0] <= xMax).Select(t => pt(t[0], t[1])).ToArray();
                if (tl.Length > 1) g.DrawLines(terrainPen, tl);
                for (int i = 0; i < p.StretchCount; i++)
                    using (var pen = new Pen(KindColor(p.Kinds[i]), 3f))
                    {
                        g.DrawLine(pen, pt(p.Vertices[i].X, p.Vertices[i].ZTop), pt(p.Vertices[i + 1].X, p.Vertices[i + 1].ZTop));
                        if (Math.Abs(p.Vertices[i].ZTop - p.Vertices[i].ZBottom) > 1e-6 && Math.Abs(p.Vertices[i + 1].ZTop - p.Vertices[i + 1].ZBottom) > 1e-6)
                            g.DrawLine(pen, pt(p.Vertices[i].X, p.Vertices[i].ZBottom), pt(p.Vertices[i + 1].X, p.Vertices[i + 1].ZBottom));
                    }
                g.DrawString("terreno", f, txt, pt(xMin + 0.5, 100.2 + 0.10 * (-xMin)).X, pt(xMin, 100.2 + 0.10 * (-xMin)).Y - 14);
            }
        }

        static void AreasPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var p = AreasSampleProfile();
            DrawAreasProfile(g, r, p, -13, 13);
            var info = new List<string>();
            if (opt is AreasCadOptions)
            {
                var o = (AreasCadOptions)opt;
                var a = AreaMeasure.Measure(p, new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea });
                info.Add("Desmonte " + a.Cut.ToString("0.00", InvA) + " m²   Terraplén " + a.Fill.ToString("0.00", InvA) + " m²");
                info.Add("Anchura en planta " + a.PlanWidth.ToString("0.00", InvA) + " m; base del terraplén " + a.FillBaseWidth.ToString("0.00", InvA) + " m");
                info.Add("Ocupación y asiento de un tramo de 5 m: " + (a.PlanWidth * 5).ToString("0.0", InvA) + " y " + (a.FillBaseWidth * 5).ToString("0.0", InvA) + " m²");
            }
            else if (opt is PlatformCadOptions)
            {
                var o = (PlatformCadOptions)opt;
                foreach (var wdt in PlatformMeasure.Widths(p)) info.Add(wdt.Name + ": " + (o.Calc == PlantaAlzado.Alzado ? wdt.Developed : wdt.Plan).ToString("0.000", InvA) + " m");
            }
            else if (opt is TransversalsCadOptions)
            {
                var o = (TransversalsCadOptions)opt;
                var v = CoronationMeasure.Transversals(p, o.Layer == CapaMedicion.Rasante, o.Calc == TipoMedicion.SuperficiesDesarrolladas);
                info.Add("Coronación: terraplén " + v.CoronationFill.ToString("0.00", InvA) + " m, desmonte " + v.CoronationCut.ToString("0.00", InvA) + " m");
                info.Add("Taludes: terraplén " + v.SlopeFill.ToString("0.00", InvA) + " m, desmonte " + v.SlopeCut.ToString("0.00", InvA) + " m; cuneta izq. " + v.DitchLeft.ToString("0.00", InvA) + " m");
                info.Add(o.Calc == TipoMedicion.Longitudes ? "Por P.K.: la longitud tal cual" : "Por tramo: × la distancia al P.K. siguiente");
            }
            else if (opt is SlopesCadOptions)
            {
                var o = (SlopesCadOptions)opt;
                var v = CoronationMeasure.Slopes(p, o.Calc == TipoMedicion.SuperficiesDesarrolladas, 0, 0);
                info.Add("Desmonte izq. " + v.CutLeft.ToString("0.00", InvA) + " m, der. " + v.CutRight.ToString("0.00", InvA) + " m");
                info.Add("Terraplén izq. " + v.FillLeft.ToString("0.00", InvA) + " m, der. " + v.FillRight.ToString("0.00", InvA) + " m");
                info.Add("Sin geología todo el desmonte es roca");
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, "Rojo: talud de desmonte; verde: de terraplén; azul: cuneta; naranja: cara del firme; gris: plataforma.");
        }
    }
}
