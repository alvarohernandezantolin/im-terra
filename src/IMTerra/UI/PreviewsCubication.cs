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
        // Vista previa de la cubicación por segmento (spec 039): la sección de muestra de la 038 en dos P.K. de 5 m (el segundo con el terreno medio metro más alto) con las
        // superficies de cada uno y el volumen del tramo que calcula el mismo código que el comando, con el método, los factores y el reparto por lados elegidos.

        static ProjectProfile CubicationSampleProfile(double raise)
        {
            var s = new TypicalSection { FirmThickness = 0.5, FirmRatio = 1.5 };
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2 });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 1.0, SlopePercent = -4 });
            }
            var terrain = new List<TraPoint>();
            for (int x = -30; x <= 30; x += 6) terrain.Add(new TraPoint { Offset = x, Elevation = 100.2 + raise - 0.10 * x });
            return ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, terrain);
        }

        static void CubicationPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as CubicationBaseOptions ?? new CubicationBaseOptions();
            var p1 = CubicationSampleProfile(0);
            DrawAreasProfile(g, r, p1, -13, 13);
            var ao = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea };
            var cub = new CubicationOptions { Method = o.Method == MetodoVolumenSegmento.Prismatoides ? SegmentVolumeMethod.Prismatoid : SegmentVolumeMethod.AverageAreas, Area = ao };
            var res = CubicationCalc.Build(new List<double> { 0, 5 }, new List<ProjectProfile> { p1, CubicationSampleProfile(0.5) }, cub, 0, 0, 0);
            var a = res.Rows[0]; var b = res.Rows[1];
            var inv = CultureInfo.InvariantCulture;
            var info = new List<string>
            {
                "P.K. 0: desmonte " + a.SupCut.Total.ToString("0.00", inv) + " m², terraplén " + a.SupFill.Total.ToString("0.00", inv) + " m²",
                "P.K. 5 (terreno 0,5 m más alto): desmonte " + b.SupCut.Total.ToString("0.00", inv) + " m², terraplén " + b.SupFill.Total.ToString("0.00", inv) + " m²",
                "Volumen del tramo de 5 m: desmonte " + b.VolCut.Total.ToString("0.0", inv) + " m³, terraplén " + b.VolFill.Total.ToString("0.0", inv) + " m³"
            };
            if (opt is CubicationCadOptions && ((CubicationCadOptions)opt).Layout == TipoListadoCubicacion.PorLados)
                info.Add("Por lados: desmonte izq. " + b.VolCut.Left.ToString("0.0", inv) + " m³ y der. " + b.VolCut.Right.ToString("0.0", inv) + " m³");
            Info(g, r, false, info.ToArray());
            Note(g, r, "Volúmenes acumulados desde el primer P.K.; las superficies son las del Listado de Áreas con los factores y la superficie mínima.");
        }
    }
}
