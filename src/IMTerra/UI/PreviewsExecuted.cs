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
        // Vista previa de la obra ejecutada (spec 040): la sección de muestra de la 038 con el terreno original y un estado actual a medio camino entre el terreno y el proyecto,
        // con las superficies total, ejecutada y por ejecutar que calcula el mismo código que el comando con los factores, la superficie mínima y la capa elegidos.

        static void ExecutedPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as ExecutedCadOptions ?? new ExecutedCadOptions();
            var p = CubicationSampleProfile(0);
            DrawAreasProfile(g, r, p, -13, 13);
            bool top = o.Layer == CapaMedicion.Rasante;
            // estado actual de muestra: a medio camino entre el terreno y la capa elegida (donde el proyecto existe)
            var line = p.Polyline(top);
            var actual = p.TerrainLine().Select(t => new TraPoint { Offset = t[0], Elevation = (t[1] + ProjectZ(line, t[0], t[1])) / 2 }).ToList();
            var res = ExecutedWork.Build(new List<double> { 0 }, new List<ProjectProfile> { p }, pk => actual, new ExecutedOptions { Area = new AreaOptions(o.CutFactor, o.FillFactor) { MinArea = o.MinArea }, Subgrade = !top });
            var a = res.Rows[0].Areas;
            var inv = CultureInfo.InvariantCulture;
            var info = new List<string>
            {
                "Desmonte: total " + a.CutTotal.ToString("0.00", inv) + " m², ejecutado " + a.CutDone.ToString("0.00", inv) + " m², falta " + a.CutMissing.ToString("0.00", inv) + " m²",
                "Terraplén: total " + a.FillTotal.ToString("0.00", inv) + " m², ejecutado " + a.FillDone.ToString("0.00", inv) + " m², falta " + a.FillMissing.ToString("0.00", inv) + " m²",
                "Porcentaje del P.K.: " + a.Percent.ToString("0.00", inv) + " % (estado de muestra a medio camino)"
            };
            Info(g, r, false, info.ToArray());
            Note(g, r, o.Kind == TipoListadoObra.Volumenes ? "El volumen de cada tramo es la media de las superficies de sus dos P.K. por la distancia." : "Ejecutada: lo que el estado actual ha excavado o rellenado del terreno sin pasar del proyecto.");
        }

        /// <summary>Cota de la polilínea de proyecto en x; fuera de ella devuelve la del terreno para que el estado de muestra no cuente como ejecutado.</summary>
        static double ProjectZ(List<double[]> poly, double x, double terrainZ)
        {
            if (x < poly[0][0] || x > poly[poly.Count - 1][0]) return terrainZ;
            for (int i = 0; i < poly.Count - 1; i++)
                if (x >= poly[i][0] && x <= poly[i + 1][0])
                {
                    double u = poly[i + 1][0] - poly[i][0];
                    return u < 1e-12 ? poly[i + 1][1] : poly[i][1] + (poly[i + 1][1] - poly[i][1]) * (x - poly[i][0]) / u;
                }
            return terrainZ;
        }
    }
}
