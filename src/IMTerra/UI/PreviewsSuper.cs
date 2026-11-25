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
        // Vista previa de los comandos de peraltes y sobreanchos (spec 028): el diagrama de un eje de muestra (recta, curva a derechas, recta corta, curva a izquierdas
        // y recta) calculado con el mismo núcleo que los comandos (PeralGenerator, SobGenerator, PerEdit): peralte izquierdo y derecho, o el sobreancho.

        static readonly double[][] SuperSample = { new[] { 120.0, 0 }, new[] { 70.0, 300 }, new[] { 24.0, 0 }, new[] { 70.0, -300 }, new[] { 120.0, 0 } };

        static PlanAxis SuperSampleAxis()
        {
            var ax = new PlanAxis { Name = "muestra" };
            double pk = 0;
            foreach (var e in SuperSample)
            {
                ax.Elements.Add(new AxisElement { Kind = e[1] == 0 ? AxisKind.Line : AxisKind.Arc, Pk = pk, Length = e[0], Radius = e[1] });
                pk += e[0];
            }
            return ax;
        }

        static void SuperPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            bool sob = opt is SobGenOptions || opt is SobEditOptions;
            var ax = SuperSampleAxis();
            var rows = new List<double[]>(); // pk, izquierda, derecha
            string note;
            var info = new List<string>();
            if (sob)
            {
                var tab = SobTable.Parse("*muestra\n80\t25\t0.46\n80\t80\t0.14\n80\t90\t0.13\n80\t200\t0.06\n", "muestra");
                foreach (var x in SobGenerator.Generate(ax, tab, 80, null).Rows) rows.Add(new[] { x.Pk, x.Left, x.Right });
                note = "Sobreancho de una tabla de muestra a 80 km/h: rampas de 30 m, valor pleno por radio.";
                info.Add("Sobreancho máximo " + rows.Max(x => x[1]).ToString("0.000", CultureInfo.InvariantCulture) + " m en " + rows.Count + " vértices");
            }
            else
            {
                var tab = PeralTable.Parse("*muestra\n80\t100\t7\n80\t300\t7\n80\t3000\t2\n", "muestra");
                var doc = PeralGenerator.Generate(ax, tab, 80, null, null);
                if (opt is PeralInvertOptions) PerEdit.Invert(doc);
                foreach (var x in doc.Rows) rows.Add(new[] { x.Pk, x.Left, x.Right });
                note = opt is PeralInvertOptions ? "Peralte de muestra con los lados intercambiados (el bombeo se conserva)." : "Peralte de muestra (80 km/h, bombeo 2 %): transición de 4·P m centrada en el inicio de la curva.";
                info.Add("Peralte pleno ±" + rows.Max(x => Math.Abs(x[1])).ToString("0.##", CultureInfo.InvariantCulture) + " % en " + rows.Count + " vértices");
            }
            double pk0 = rows[0][0], pk1 = rows[rows.Count - 1][0];
            double vmax = sob ? Math.Max(0.2, rows.Max(x => Math.Max(x[1], x[2]))) : Math.Max(8, rows.Max(x => Math.Max(Math.Abs(x[1]), Math.Abs(x[2]))));
            float w = r.Width - 40, h = r.Height - 150;
            Func<double, double, PointF> map = (pk, v) => new PointF(r.Left + 20 + (float)((pk - pk0) / (pk1 - pk0) * w), r.Top + 70 + (float)(sob ? h - v / vmax * h : h / 2 - v / vmax * h / 2));
            using (var pen = new Pen(Color.FromArgb(90, 100, 110), 1f))
            {
                g.DrawLine(pen, map(pk0, 0), map(pk1, 0));
                // la planta de muestra en gris: curvas sombreadas
                double pk = 0;
                foreach (var e in SuperSample)
                {
                    if (e[1] != 0)
                    {
                        var a = map(pk, sob ? vmax : vmax); var b = map(pk + e[0], sob ? vmax : vmax);
                        using (var br = new SolidBrush(Color.FromArgb(28, 120, 160, 200))) g.FillRectangle(br, a.X, r.Top + 70, b.X - a.X, h);
                    }
                    pk += e[0];
                }
            }
            using (var penL = new Pen(Color.FromArgb(0, 190, 210), 2f))
            using (var penR = new Pen(Color.FromArgb(240, 150, 60), 2f))
            {
                if (rows.Count > 1)
                {
                    g.DrawLines(penL, rows.Select(x => map(x[0], x[1])).ToArray());
                    g.DrawLines(penR, rows.Select(x => map(x[0], x[2])).ToArray());
                }
            }
            info.Add(sob ? "Izquierda y derecha iguales en la muestra" : "Izquierda en azul, derecha en naranja; positivo = el lado sube al alejarse del eje");
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
