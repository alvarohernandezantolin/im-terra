using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de las órdenes de transversales de la spec 063b (Añadir Perfiles, Proyectar Puntos en Planta, Dibujar Cortes); se guardan en config.xml
    // dentro de AppSettings.Transversales y se muestran con vista previa (Previews.For).

    /// <summary>Añadir Perfiles al Dibujo (ITTRAANADIR): cuadro «Adicionar perfiles transversales» con los valores por defecto de el programa de referencia.</summary>
    public class CrossAddOptions
    {
        [Category("1. Dibujo"), DisplayName("Capa"), Description("Capa de los perfiles añadidos (el programa de referencia: PERTRAN-TRANS).")]
        public string Layer { get; set; } = "PERTRAN-TRANS";

        [Category("1. Dibujo"), DisplayName("Color"), Description("Color (índice 1-255; el programa de referencia: 3, verde).")]
        [Limits(1, 255)]
        public int Color { get; set; } = 3;

        [Category("1. Dibujo"), DisplayName("Tipo de línea"), Description("Tipo de línea cargado en el dibujo (el programa de referencia: CONTINUOUS).")]
        public string Linetype { get; set; } = "CONTINUOUS";
    }

    /// <summary>Proyectar Puntos en Planta (ITTRAPLANTAPUN).</summary>
    public class CrossPlanPointsOptions
    {
        [Category("1. Planta"), DisplayName("Bloque"), Description("Bloque del dibujo que se inserta en planta; vacío o inexistente: un círculo.")]
        public string Block { get; set; } = "";

        [Category("1. Planta"), DisplayName("Capa en planta"), Description("Capa de los bloques en planta (el programa de referencia: TRANSVER_PTPROY_PLANTA).")]
        public string PlanLayer { get; set; } = "TRANSVER_PTPROY_PLANTA";

        [Category("2. Alzado"), DisplayName("Capa en alzado"), Description("Capa de los círculos sobre el perfil (el programa de referencia: TRANSVER_PTPROY_ALZADO).")]
        public string ProfileLayer { get; set; } = "TRANSVER_PTPROY_ALZADO";

        [Category("2. Alzado"), DisplayName("Radio del círculo (m)"), Description("el programa de referencia: 0,1.")]
        [Limits(0.001, 1000)]
        public double Radius { get; set; } = 0.1;
    }

    /// <summary>Dibujar Cortes (ITTRACORTES).</summary>
    public class CrossCutsOptions
    {
        [Category("1. PK"), DisplayName("P.K. inicial"), Description("PK del primer corte.")]
        public double StartPk { get; set; } = 0;

        [Category("1. PK"), DisplayName("Intervalo (m)"), Description("Se propone el PK del corte siguiente sumando el intervalo; 0 = proponer el mismo.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 20;

        [Category("2. Dibujo"), DisplayName("Capa"), Description("Capa de las polilíneas 3D de los cortes (el programa de referencia: PERTRAN-TRANS).")]
        public string Layer { get; set; } = "PERTRAN-TRANS";

        [Category("2. Dibujo"), DisplayName("Radio de búsqueda (m)"), Description("Se toma el punto de IM-Terra (o POINT) más cercano al clic dentro de este radio.")]
        [Limits(0.01, 1000)]
        public double SnapRadius { get; set; } = 1;
    }

    public static partial class Previews
    {
        // Vista previa de las órdenes de la 063b: un perfil transversal de muestra con lo que añade cada una.
        static readonly double[] CtOff = { -8, -5, -3, -1.5, 0, 1.5, 3, 5, 8 }, CtZ = { 101.2, 100.6, 100.1, 100, 100.05, 100, 99.9, 100.3, 100.9 };

        static PointF CtMap(Rectangle r, double off, double z)
        {
            float w = r.Width - 60, h = r.Height - 150;
            return new PointF(r.Left + 30 + (float)((off + 9) / 18 * w), r.Top + 60 + (float)((102 - z) / 3.5 * h));
        }

        static void CrossToolsPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var pts = CtOff.Select((o, i) => CtMap(r, o, CtZ[i])).ToArray();
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1.5f)) g.DrawLines(pen, pts);
            using (var axis = new Pen(Color.Gold, 1)) g.DrawLine(axis, CtMap(r, 0, 99.2), CtMap(r, 0, 101.8));
            var info = new List<string>(); string note = "";
            if (opt is CrossAddOptions a)
            {
                var c = Color.FromArgb(80, 220, 100);
                using (var pen = new Pen(c, 2f)) g.DrawLines(pen, CtOff.Select((o, i) => CtMap(r, o, CtZ[i] - 0.5)).ToArray());
                info.Add("Capa " + a.Layer + ", color " + a.Color + ", " + a.Linetype);
                note = "El perfil del otro .TRA (verde) se dibuja sobre el de la matriz con su mismo marco y escalas.";
            }
            else if (opt is CrossPlanPointsOptions p)
            {
                using (var pen = new Pen(Color.White, 1.5f))
                    foreach (double o in new[] { -3.0, 5.0 }) { var q = CtMap(r, o, CtZ[Array.IndexOf(CtOff, o)]); float rr = Math.Max(3f, (float)(p.Radius * 30)); g.DrawEllipse(pen, q.X - rr, q.Y - rr, 2 * rr, 2 * rr); }
                info.Add("Alzado: círculos en " + p.ProfileLayer + "; planta: " + (string.IsNullOrWhiteSpace(p.Block) ? "círculos" : "bloque " + p.Block) + " en " + p.PlanLayer);
                note = "Cada punto designado sobre el perfil va a planta con el eje: X, Y en el PK del perfil y Z = cota.";
            }
            else if (opt is CrossCutsOptions cc)
            {
                using (var pen = new Pen(Color.FromArgb(240, 120, 60), 2f)) g.DrawLines(pen, pts);
                using (var br = new SolidBrush(Color.FromArgb(240, 120, 60))) foreach (var q in pts) g.FillEllipse(br, q.X - 3, q.Y - 3, 6, 6);
                info.Add("Primer corte en el PK " + cc.StartPk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "; intervalo " + cc.Interval.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                note = "Se unen puntos de izquierda a derecha y se marca el del eje; Convertir Cortes los pasa a .TRA.";
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
