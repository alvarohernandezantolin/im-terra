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
        // Vista previa de los comandos de intersecciones (spec 032d): un vial principal vertical y uno secundario horizontal de muestra y la bocina que calcula el mismo código
        // que el comando (recta–curva–recta o clotoide–curva–clotoide según el tipo) entre los enganches, con los puntos de enganche y el PI.

        static void JunctionPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as JunctionCreateOptions ?? new JunctionCreateOptions();
            var main = new JunctionRoad { Name = "Principal", Axis = AxisBuilder.FromVertices(new[] { 0.0, 0 }, new[] { 0.0, 100 }, null, 0, false) };
            var sec = new JunctionRoad { Name = "Secundario", Axis = AxisBuilder.FromVertices(new[] { 100.0, 0 }, new[] { 50.0, 50 }, null, 0, false) };
            double off = o.Side == LadoEnlace.Izquierda ? -4 : 4;
            var hm = new JunctionHook(25, off); var hs = new JunctionHook(60, o.Side == LadoEnlace.Izquierda ? 4 : -4);
            JunctionGeometry geo = null; string err = null;
            try
            {
                geo = JunctionAxis.Build(main, hm, sec, hs, new JunctionOptions
                {
                    Type = o.Type == TipoEnlace.ClotoideCurvaClotoide ? JunctionType.ClothoidCurveClothoid : JunctionType.LineCurveLine,
                    Radius = Math.Min(Math.Max(o.Radius, 0.1), 1000), A1 = Math.Max(o.A1, 0.1), A2 = Math.Max(o.A2, 0.1)
                });
            }
            catch (ArgumentException ex) { err = ex.Message; }
            float pad = 30, w = r.Width - 2 * pad, h = r.Height - 190;
            float sc = Math.Min(w / 105f, h / 105f);
            Func<double, double, PointF> pt = (x, y) => new PointF(r.Left + pad + (float)x * sc, r.Top + 62 + h - (float)y * sc);
            using (var road = new Pen(Color.FromArgb(110, 120, 130), 3f))
            using (var bo = new Pen(Color.FromArgb(240, 150, 60), 2.2f))
            using (var dot = new SolidBrush(Color.FromArgb(0, 190, 210)))
            using (var txt = new SolidBrush(Color.FromArgb(200, 210, 220)))
            using (var f = new Font("Segoe UI", 8f))
            {
                g.DrawLine(road, pt(0, 0), pt(0, 100)); g.DrawLine(road, pt(100, 0), pt(100, 100));
                g.DrawLine(road, pt(100, 50), pt(0, 50));
                if (geo != null)
                {
                    var pts = new List<PointF>();
                    for (double s = geo.Axis.StartPk; s < geo.Axis.EndPk + 1e-9; s += 0.5) { var p = AxisQuery.PointAt(geo.Axis, Math.Min(s, geo.Axis.EndPk)); pts.Add(pt(p.X + 0, p.Y)); }
                    if (pts.Count > 1) g.DrawLines(bo, pts.ToArray());
                    foreach (var p in new[] { pt(geo.X0, geo.Y0), pt(geo.X1, geo.Y1) }) g.FillEllipse(dot, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                    var pi = pt(geo.Xi, geo.Yi); g.DrawEllipse(Pens.White, pi.X - 3, pi.Y - 3, 6, 6);
                    g.DrawString("PI", f, txt, pi.X + 4, pi.Y - 12);
                }
            }
            var info = new List<string>();
            if (geo != null)
            {
                info.Add((o.Type == TipoEnlace.ClotoideCurvaClotoide ? "Clotoide – Curva – Clotoide" : "Recta – Curva – Recta") + ", R = " + o.Radius.ToString("0.##", CultureInfo.InvariantCulture) + " m");
                info.Add("Longitud " + geo.Axis.Length.ToString("0.###", CultureInfo.InvariantCulture) + " m; giro " + Math.Abs(geo.DeltaGon).ToString("0.###", CultureInfo.InvariantCulture) + " gon");
                info.Add("Tangentes al PI: " + geo.T1.ToString("0.##", CultureInfo.InvariantCulture) + " y " + geo.T2.ToString("0.##", CultureInfo.InvariantCulture) + " m");
            }
            else info.Add(err ?? "No se puede calcular con estos valores");
            Info(g, r, false, info.ToArray());
            string note = opt is JunctionTransCadOptions ? "Los transversales son normales al eje de la bocina y acaban en las líneas de frontera." : opt is JunctionSectionCadOptions ? "Sección: un carril peraltable y un arcén exterior; el peralte sale del plano entre el eje y la polilínea 3D de referencia." : opt is JunctionDrawCadOptions ? "Terreno modificado: plataforma y taludes solo en el lado exterior de la bocina, hasta el terreno." : "Muestra con el mismo código del comando: la bocina nace tangente al vial principal y acaba tangente al secundario.";
            Note(g, r, note);
        }
    }
}
