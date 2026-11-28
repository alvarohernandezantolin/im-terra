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
        // Vista previa de la certificación rápida (spec 041): la sección de muestra de la 038 con una cota medida 0,5 m por debajo de la teórica y las superficies total, ejecutada y por
        // ejecutar que calcula el mismo código que el comando con los factores, la superficie mínima y la capa elegidos.

        static void CertificationPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as CertificationCadOptions ?? new CertificationCadOptions();
            var p = CubicationSampleProfile(0);
            DrawAreasProfile(g, r, p, -13, 13);
            bool top = o.Layer == CapaMedicion.Rasante;
            double zTheo = EstimatedState.TheoreticalZ(p.Polyline(top));
            var axis = IMTerra.Core.AxisBuilder.FromVertices(new[] { 0.0, 20 }, new[] { 0.0, 0 }, null, 0, false);
            var levels = MeasuredLevels.FromPoints(axis, new[] { new PointRecord { X = 0, Y = 0, Z = zTheo - 0.5 }, new PointRecord { X = 10, Y = 0, Z = zTheo - 0.5 } }, 5);
            var res = CertificationWork.Build(new List<double> { 0 }, new List<ProjectProfile> { p }, levels, new CertificationOptions { Area = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea }, Subgrade = !top });
            var inv = CultureInfo.InvariantCulture;
            var info = new List<string>();
            if (res.Rows.Count > 0)
            {
                var a = res.Rows[0].Areas;
                info.Add("Cota teórica " + zTheo.ToString("0.000", inv) + " m, cota medida " + (zTheo - 0.5).ToString("0.000", inv) + " m");
                info.Add("Desmonte: total " + a.CutTotal.ToString("0.00", inv) + " m², ejecutado " + a.CutDone.ToString("0.00", inv) + " m², falta " + a.CutMissing.ToString("0.00", inv) + " m²");
                info.Add("Terraplén: total " + a.FillTotal.ToString("0.00", inv) + " m², ejecutado " + a.FillDone.ToString("0.00", inv) + " m² (sin factor), falta " + a.FillMissing.ToString("0.00", inv) + " m²");
                info.Add("Porcentaje del P.K.: " + a.Percent.ToString("0.00", inv) + " %");
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, "La plataforma se baja de la cota teórica a la medida; lo ejecutado es lo que ese estado ha excavado o rellenado del terreno sin pasar del proyecto.");
        }
    }
}
