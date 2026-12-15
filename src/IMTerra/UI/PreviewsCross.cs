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
        // Vista previa de los comandos de transversales (spec 034a): un corte de muestra (terreno con tres desniveles) dibujado con los vértices
        // y, según el comando, los extremos añadidos por Repetir/Interpolar, la prolongación o el filtro de vértices.

        static TraProfile CrossSampleProfile()
        {
            var p = new TraProfile { Pk = 100 };
            double[][] v = { new[] { -14.0, 101.2 }, new[] { -13.9, 101.25 }, new[] { -9.0, 100.4 }, new[] { -8.95, 100.38 }, new[] { -3.0, 99.6 }, new[] { 0.0, 99.5 }, new[] { 0.04, 99.51 }, new[] { 4.0, 99.9 }, new[] { 9.0, 100.7 }, new[] { 12.0, 101.5 } };
            foreach (var q in v) p.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1], Layer = RefProgram.Code });
            return p;
        }

        static void CrossPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var doc = new TraDocument(); doc.Profiles.Add(CrossSampleProfile());
            TraDocument shown = doc;
            string note = "Corte de muestra (PK 100) con sus vértices.";
            var info = new List<string>();
            var ob = opt as CrossBaseOptions;
            if (ob != null)
            {
                double dist = Math.Max(ob.Left, ob.Right);
                if (ob.Ends != ExtremosTransversal.Cortar)
                {
                    var tmp = CrossEdit.Extend(doc, Math.Min(dist, 20), true, true, ob.Ends == ExtremosTransversal.Interpolar, 0, 1000);
                    shown = tmp;
                    note = ob.Ends == ExtremosTransversal.Repetir ? "Repetir: un vértice a la distancia pedida con la cota del último vértice." : "Interpolar: un vértice a la distancia pedida con la pendiente de los dos últimos.";
                }
                info.Add("Longitud " + ob.Left.ToString("0.##", CultureInfo.InvariantCulture) + " + " + ob.Right.ToString("0.##", CultureInfo.InvariantCulture) + " m; intervalo " + ob.Interval.ToString("0.##", CultureInfo.InvariantCulture) + " m (curvas " + ob.CurveInterval.ToString("0.##", CultureInfo.InvariantCulture) + " m)");
            }
            var oe = opt as CrossEditOptions;
            if (oe != null)
            {
                switch (oe.Operation)
                {
                    case OperacionTra.Prolongar: shown = CrossEdit.Extend(doc, Math.Max(15, oe.Value), oe.Side != LadoTra.Derecha, oe.Side != LadoTra.Izquierda, oe.Slope, 0, 1000); note = "Prolongar: vértice nuevo a la distancia pedida."; break;
                    case OperacionTra.FiltrarDistancia: shown = CrossEdit.ThinByDistance(doc, Math.Max(0.1, oe.Value)); note = "Filtrar por distancia: se quitan los vértices a menos de la franja del anterior."; break;
                    case OperacionTra.FiltrarRegresion: shown = CrossEdit.ThinByRegression(doc, Math.Max(0.05, oe.Value)); note = "Filtrar por regresión: se simplifica el perfil con la franja vertical."; break;
                    case OperacionTra.Invertir: shown = CrossEdit.Invert(doc, false, oe.InvertDistances); note = oe.InvertDistances ? "Invertir distancias: lo de la izquierda pasa a la derecha." : "Sin cambio en este corte (el avance cambia el orden de los PK)."; break;
                    case OperacionTra.DesplazarEje: shown = CrossEdit.ShiftAxis(doc, oe.Value); note = "Desplazar eje: se suma a todas las distancias."; break;
                    case OperacionTra.DesplazarCotas: shown = CrossEdit.ShiftElevation(doc, oe.Value); note = "Desplazar cotas: se suma a todas las cotas."; break;
                    default: note = "Desplazar PK cambia el PK inicial; el perfil no cambia."; break;
                }
            }
            var oj = opt as CrossJoinOptions;
            if (oj != null)
            {
                var second = new TraDocument();
                var sp = new TraProfile { Pk = 100 };
                foreach (var q in new[] { new[] { -4.0, 98.9 }, new[] { 0.0, 98.8 }, new[] { 4.0, 98.9 } }) sp.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1], Layer = RefProgram.Code });
                second.Profiles.Add(sp);
                shown = CrossMerge.Join(doc, second, oj.VerticalSlopes);
                note = oj.VerticalSlopes ? "Unir con taludes verticales: vértices del primero a la distancia de cada extremo del segundo." : "Unir: el segundo sustituye al primero en su anchura y el primero completa los lados.";
            }
            var ol = opt as CrossLonOptions;
            if (ol != null)
            {
                shown = CrossEdit.ShiftElevation(doc, 1.0);
                note = ol.MoveWholeSection ? "Cotas de longitudinal (toda la sección): todos los vértices suben lo que sube el eje." : "Cotas de longitudinal (vértices de eje): solo cambia la cota del eje.";
                if (!ol.MoveWholeSection) { shown = CrossEdit.Clone(doc); var ax = shown.Profiles[0].Points.OrderBy(t => Math.Abs(t.Offset)).First(); ax.Elevation += 1.0; }
            }
            if (opt is CrossTrimOptions) note = "Recortar: el corte se limita a la polilínea más cercana a cada lado y se añade un vértice en el cruce.";
            if (opt is CrossInsertOptions) note = "Insertar polilíneas: vértice «POL» donde la polilínea 3D cruza cada corte, con su cota.";
            if (opt is CrossConcatOptions) note = "Concatenar: los perfiles de varios .TRA ordenados por PK; en un PK común se mezclan los vértices.";
            if (opt is CrossCompareOptions) note = "Comparar: Dif.Cota = Cota Tra.1 − Cota Tra.2 en cada vértice de los PK comunes.";
            var pts = shown.Profiles[0].Points;
            double x0 = pts.Min(t => t.Offset), x1 = pts.Max(t => t.Offset);
            double z0 = pts.Min(t => t.Elevation), z1 = pts.Max(t => t.Elevation);
            if (x1 - x0 < 1) x1 = x0 + 1; if (z1 - z0 < 0.5) z1 = z0 + 0.5;
            float w = r.Width - 40, h = r.Height - 160;
            Func<double, double, PointF> map = (x, z) => new PointF(r.Left + 20 + (float)((x - x0) / (x1 - x0) * w), r.Top + 70 + (float)(h - (z - z0) / (z1 - z0) * h));
            using (var axis = new Pen(Color.FromArgb(90, 100, 110), 1f))
            using (var line = new Pen(Color.FromArgb(0, 190, 210), 2f))
            using (var added = new SolidBrush(Color.FromArgb(240, 150, 60)))
            using (var dot = new SolidBrush(Color.FromArgb(220, 230, 240)))
            {
                g.DrawLine(axis, map(0, z0), map(0, z1));
                g.DrawLines(line, pts.Select(t => map(t.Offset, t.Elevation)).ToArray());
                foreach (var t in pts)
                {
                    var q = map(t.Offset, t.Elevation);
                    bool add = t.Layer != null && t.Layer != RefProgram.Code;
                    g.FillEllipse(add ? added : dot, q.X - 3, q.Y - 3, 6, 6);
                }
            }
            info.Insert(0, pts.Count + " vértices" + (pts.Any(t => t.Layer != null && t.Layer != RefProgram.Code) ? " (en naranja los añadidos)" : ""));
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
