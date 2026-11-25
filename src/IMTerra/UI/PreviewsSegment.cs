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
        // Vista previa de los comandos de segmentos (spec 032a): un segmento de muestra con una barra por componente y el rango de PK que cubre;
        // el eje (el rango de referencia) en gris y los componentes que no lo cubren completo en naranja.

        static readonly object[][] SegmentSample =
        {
            new object[] { "Eje", 0.0, 358.332, true },
            new object[] { "Longitudinal", 0.0, 358.332, true },
            new object[] { "Transversales", 0.0, 358.332, false },
            new object[] { "Rasante", 0.0, 358.333, false },
            new object[] { "Peraltes", 0.0, 353.253, false },
            new object[] { "Sobreanchos", 0.0, 330.0, false },
            new object[] { "Sección", 0.0, 358.332, false }
        };

        static void SegmentPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            double total = 358.332;
            float x0 = r.Left + 100, w = r.Width - 120, y = r.Top + 56, h = 18, gap = 8;
            using (var f = new Font("Segoe UI", 8f))
            using (var txt = new SolidBrush(Color.FromArgb(200, 210, 220)))
            {
                foreach (var c in SegmentSample)
                {
                    double p1 = (double)c[2];
                    bool ref0 = (bool)c[3];
                    var col = ref0 ? Color.FromArgb(120, 130, 140) : p1 < total - 0.01 ? Color.FromArgb(240, 150, 60) : Color.FromArgb(0, 190, 210);
                    g.DrawString((string)c[0], f, txt, r.Left + 8, y + 2);
                    using (var br = new SolidBrush(col)) g.FillRectangle(br, x0, y, (float)(w * p1 / total), h);
                    y += h + gap;
                }
            }
            string what = opt is SegmentDefineOptions ? "Cada barra es un fichero del segmento y el rango de PK que cubre."
                : opt is SegmentReportCadOptions ? "El informe da la posición, la cota, el peralte y el sobreancho de cada PK del rango."
                : "La verificación avisa de los componentes que faltan, no se leen o no cubren el eje (naranja).";
            Info(g, r, false, "Segmento de muestra: PK 0 a 358,332", "Naranja: el componente termina antes que el eje");
            Note(g, r, what);
        }
    }
}
