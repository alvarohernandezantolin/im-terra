using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Bordes del marco que se marcan (en papel: superior+inferior o izquierdo+derecho).</summary>
    public enum GridEdges { Ambos, Horizontal, Vertical }

    /// <summary>Medidas del marco de coordenadas, en unidades de papel (mm). Por defecto, las de RETICULA.lsp v6.</summary>
    public sealed class GridStyle
    {
        public double TextHeight = 2.0;
        /// <summary>Marca primaria (bordes superior e izquierdo, con texto): hacia fuera / hacia dentro.</summary>
        public double TickOut = 1.0, TickIn = 3.0;
        /// <summary>Marca secundaria (bordes inferior y derecho, sin texto).</summary>
        public double TickSmallOut = 0.2, TickSmallIn = 0.4;
        /// <summary>Anclaje del texto superior sobre el borde y del izquierdo a la izquierda del borde.</summary>
        public double TextTopOffset = 2.0, TextLeftOffset = 2.0;
        /// <summary>Semilongitud de cada brazo de cruz.</summary>
        public double CrossArm = 2.0;
        public string System = "ETRS89";
        /// <summary>Etiquetas de eje respecto al vértice: H &gt; 0 hacia la izquierda, V &gt; 0 hacia arriba.</summary>
        public double TopRightH = 0.0, TopRightV = 3.0, BottomLeftH = 2.0, BottomLeftV = 0.0;
        /// <summary>Holgura del anti-solape entre coordenadas y etiquetas de eje.</summary>
        public double Gap = 1.0;
    }

    /// <summary>Ventana gráfica: marco en papel, vista en modelo y giro θ (la vista es el modelo girado θ antihorario).</summary>
    public sealed class GridView
    {
        public readonly double PsCx, PsCy, PsW, PsH, MsCx, MsCy, MsH, Theta;
        public readonly double Ct, St, Sc, MsW, X1, X2, Y1, Y2, MxMin, MxMax, MyMin, MyMax;
        /// <summary>true: las líneas de X constante son las más verticales en papel (θ ≈ 0° o 180°).</summary>
        public readonly bool XVert;

        public GridView(double psCx, double psCy, double psW, double psH, double msCx, double msCy, double msH, double theta)
        {
            if (!(psW > 0) || !(psH > 0) || !(msH > 0)) throw new ArgumentException("La ventana no tiene tamaño o altura de vista válidos.");
            PsCx = psCx; PsCy = psCy; PsW = psW; PsH = psH; MsCx = msCx; MsCy = msCy; MsH = msH; Theta = theta;
            Ct = Math.Cos(theta); St = Math.Sin(theta);
            Sc = psH / msH;
            MsW = psW / Sc;
            X1 = psCx - psW / 2; X2 = psCx + psW / 2;
            Y1 = psCy - psH / 2; Y2 = psCy + psH / 2;
            double bx = MsW * 0.5 * Math.Abs(Ct) + MsH * 0.5 * Math.Abs(St);
            double by = MsW * 0.5 * Math.Abs(St) + MsH * 0.5 * Math.Abs(Ct);
            MxMin = msCx - bx; MxMax = msCx + bx;
            MyMin = msCy - by; MyMax = msCy + by;
            XVert = Math.Abs(Ct) >= Math.Abs(St);
        }

        /// <summary>
        /// Giro y centro de la vista a partir de tres esquinas del viewport pasadas a modelo (inferior izquierda,
        /// inferior derecha y superior izquierda): θ = atan2(−u_y, u_x), el criterio validado de RETICULA.lsp.
        /// </summary>
        public static void FromCorners(XYZ bl, XYZ br, XYZ tl, out double theta, out double cx, out double cy)
        {
            double ux = br.X - bl.X, uy = br.Y - bl.Y, vx = tl.X - bl.X, vy = tl.Y - bl.Y;
            theta = Math.Atan2(-uy, ux);
            cx = bl.X + 0.5 * ux + 0.5 * vx;
            cy = bl.Y + 0.5 * uy + 0.5 * vy;
        }

        public void ModelToPaper(double x, double y, out double px, out double py)
        {
            double dx = x - MsCx, dy = y - MsCy;
            px = PsCx + Sc * (dx * Ct - dy * St);
            py = PsCy + Sc * (dx * St + dy * Ct);
        }

        /// <summary>Corte de la línea de cuadrícula de valor a (X si XVert, si no Y) con un borde horizontal.</summary>
        public double XOnHorizontal(double a, double borderY) => XVert
            ? PsCx + Sc * (a - MsCx) / Ct - (borderY - PsCy) * St / Ct
            : PsCx + (borderY - PsCy) * Ct / St - Sc * (a - MsCy) / St;

        /// <summary>Corte de la línea de cuadrícula de valor b (Y si XVert, si no X) con un borde vertical.</summary>
        public double YOnVertical(double b, double borderX) => XVert
            ? PsCy + Sc * (b - MsCy) / Ct + (borderX - PsCx) * St / Ct
            : PsCy + Sc * (b - MsCx) / St + (PsCx - borderX) * Ct / St;

        /// <summary>Escala 1:N de la ventana: N = altura de la vista en modelo / altura en papel × factor (mm por unidad de modelo).</summary>
        public static long ScaleDenominator(double viewHeight, double paperHeight, double factor)
            => paperHeight > 0 ? (long)Math.Floor(viewHeight / paperHeight * factor + 0.5) : 0;
    }

    public sealed class GridLine
    {
        public double X1, Y1, X2, Y2;
    }

    public sealed class GridText
    {
        public double X, Y, Height;
        public string Text;
        /// <summary>Justificación como DXF 72 (0 izquierda, 1 centro, 2 derecha) y 73 (0 base, 1 inferior, 2 medio).</summary>
        public int Jh, Jv;
    }

    public sealed class GridResult
    {
        public readonly List<GridLine> Lines = new List<GridLine>();
        public readonly List<GridText> Texts = new List<GridText>();
        public int CountTop, CountLeft, Crosses;
        public readonly List<string> Omitted = new List<string>();
        public string TopRightLabel, BottomLeftLabel;
    }

    /// <summary>
    /// Marco de coordenadas de una ventana gráfica (port de RETICULA.lsp v6): marcas inclinadas con la cuadrícula en
    /// los cuatro bordes, coordenadas en los bordes superior e izquierdo, cruces en las intersecciones interiores y las
    /// etiquetas de eje X/Y en las esquinas superior derecha e inferior izquierda. Todo en coordenadas de papel.
    /// </summary>
    public static class CoordinateGrid
    {
        /// <summary>Mínimo múltiplo de s mayor o igual que v (RETICULA-ceil).</summary>
        public static double CeilMultiple(double v, double s)
        {
            double q = v / s, tq = Math.Truncate(q), fr = q - tq;
            if (Math.Abs(fr) < 1e-9) fr = 0;
            return s * (fr > 0 ? tq + 1 : tq);
        }

        /// <summary>Coordenada con punto de miles: 500000 → 500.000; con paso decimal, coma y hasta 3 decimales.</summary>
        public static string Format(double v)
        {
            double r = Math.Round(v, 6);
            bool neg = r < 0;
            r = Math.Abs(r);
            double ip = Math.Floor(r + 1e-9);
            string s = ((long)ip).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".");
            double fr = r - ip;
            if (fr > 1e-6)
            {
                string d = fr.ToString("0.###", CultureInfo.InvariantCulture);
                if (d.StartsWith("1")) s = ((long)ip + 1).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".");
                else if (d.Length > 1) s += "," + d.Substring(2);
            }
            return (neg && s != "0" ? "-" : "") + s;
        }

        /// <summary>Caja (x1, y1, x2, y2) de un texto según su justificación (RETICULA-box).</summary>
        public static double[] Box(double px, double py, double w, double h, int jh, int jv)
        {
            double x1, x2, y1, y2;
            if (jh == 0) { x1 = px; x2 = px + w; }
            else if (jh == 1) { x1 = px - 0.5 * w; x2 = px + 0.5 * w; }
            else { x1 = px - w; x2 = px; }
            if (jv == 2) { y1 = py - 0.5 * h; y2 = py + 0.5 * h; }
            else { y1 = py; y2 = py + h; }
            return new[] { x1, y1, x2, y2 };
        }

        public static bool Overlap(double[] a, double[] b, double g)
            => a[0] - g < b[2] && a[2] + g > b[0] && a[1] - g < b[3] && a[3] + g > b[1];

        /// <summary>Anchura estimada (la de respaldo del LISP); en AutoCAD se mide con la fuente real.</summary>
        public static double DefaultWidth(string s, double h) => s.Length * h * 0.62;

        /// <summary>Número aproximado de marcas por eje (para avisar si son demasiadas).</summary>
        public static void EstimateTicks(GridView v, double step, out int nx, out int ny)
        {
            nx = (int)((v.MxMax - v.MxMin) / step) + 1;
            ny = (int)((v.MyMax - v.MyMin) / step) + 1;
        }

        static void Mark(GridResult r, double cx, double cy, double dx, double dy, double nox, double noy, double lout, double lin)
        {
            double dot = dx * nox + dy * noy;
            if (dot < 0) { dx = -dx; dy = -dy; dot = -dot; }
            if (dot < 1e-6) { dx = nox; dy = noy; }
            r.Lines.Add(new GridLine { X1 = cx + lout * dx, Y1 = cy + lout * dy, X2 = cx - lin * dx, Y2 = cy - lin * dy });
        }

        public static GridResult Generate(GridView v, double step, GridEdges edges, GridStyle st = null, Func<string, double, double> width = null)
        {
            if (!(step > 0)) throw new ArgumentException("El paso debe ser positivo.");
            st = st ?? new GridStyle();
            width = width ?? DefaultWidth;
            var r = new GridResult();
            bool doA = edges != GridEdges.Vertical, doB = edges != GridEdges.Horizontal;
            double ct = v.Ct, sn = v.St, h = st.TextHeight;
            bool xv = v.XVert;
            const double tol = 1e-9;

            // Direcciones de las marcas: paralelas a la línea de cuadrícula que las genera
            double tAx = xv ? -sn : ct, tAy = xv ? ct : sn;     // bordes superior/inferior
            double tBx = xv ? ct : -sn, tBy = xv ? sn : ct;     // bordes izquierdo/derecho

            // Etiquetas de eje en posición fija, calculadas antes para el anti-solape
            string sys = string.IsNullOrWhiteSpace(st.System) ? "" : " " + st.System.Trim();
            r.TopRightLabel = (xv ? "X" : "Y") + sys;
            r.BottomLeftLabel = (xv ? "Y" : "X") + sys;
            double trX = v.X2 - st.TopRightH, trY = v.Y2 + st.TopRightV;
            double blX = v.X1 - st.BottomLeftH, blY = v.Y1 + st.BottomLeftV;
            var trBox = Box(trX, trY, width(r.TopRightLabel, h), h, 2, 2);
            var blBox = Box(blX, blY, width(r.BottomLeftLabel, h), h, 2, 1);

            if (doA)
            {
                double a0 = CeilMultiple(xv ? v.MxMin : v.MyMin, step), aMax = xv ? v.MxMax : v.MyMax;
                for (int k = 0; ; k++)
                {
                    double a = a0 + k * step;
                    if (a > aMax + 1e-6) break;
                    double px = v.XOnHorizontal(a, v.Y2);
                    if (px >= v.X1 - tol && px <= v.X2 + tol)
                    {
                        Mark(r, px, v.Y2, tAx, tAy, 0, 1, st.TickOut, st.TickIn);
                        string t = Format(a);
                        double w = width(t, h);
                        var tb = Box(px, v.Y2 + st.TextTopOffset, w, h, 1, 0);
                        if (px - 0.5 * w >= v.X1 && px + 0.5 * w <= v.X2 && !Overlap(tb, trBox, st.Gap))
                            r.Texts.Add(new GridText { X = px, Y = v.Y2 + st.TextTopOffset, Height = h, Text = t, Jh = 1, Jv = 0 });
                        else r.Omitted.Add("sup " + t);
                        r.CountTop++;
                    }
                    px = v.XOnHorizontal(a, v.Y1);
                    if (px >= v.X1 - tol && px <= v.X2 + tol) Mark(r, px, v.Y1, tAx, tAy, 0, -1, st.TickSmallOut, st.TickSmallIn);
                }
            }

            if (doB)
            {
                double b0 = CeilMultiple(xv ? v.MyMin : v.MxMin, step), bMax = xv ? v.MyMax : v.MxMax;
                for (int k = 0; ; k++)
                {
                    double b = b0 + k * step;
                    if (b > bMax + 1e-6) break;
                    double py = v.YOnVertical(b, v.X1);
                    if (py >= v.Y1 - tol && py <= v.Y2 + tol)
                    {
                        Mark(r, v.X1, py, tBx, tBy, -1, 0, st.TickOut, st.TickIn);
                        string t = Format(b);
                        double w = width(t, h);
                        var tb = Box(v.X1 - st.TextLeftOffset, py, w, h, 2, 2);
                        if (py - 0.5 * h >= v.Y1 && py + 0.5 * h <= v.Y2 && !Overlap(tb, blBox, st.Gap))
                            r.Texts.Add(new GridText { X = v.X1 - st.TextLeftOffset, Y = py, Height = h, Text = t, Jh = 2, Jv = 2 });
                        else r.Omitted.Add("izq " + t);
                        r.CountLeft++;
                    }
                    py = v.YOnVertical(b, v.X2);
                    if (py >= v.Y1 - tol && py <= v.Y2 + tol) Mark(r, v.X2, py, tBx, tBy, 1, 0, st.TickSmallOut, st.TickSmallIn);
                }
            }

            // Cruces: sólo si su caja cabe estrictamente dentro del marco
            double arm = st.CrossArm, mrg = arm * Math.Max(Math.Abs(ct), Math.Abs(sn));
            double y0 = CeilMultiple(v.MyMin, step), x0 = CeilMultiple(v.MxMin, step);
            for (int j = 0; ; j++)
            {
                double y = y0 + j * step;
                if (y > v.MyMax + 1e-6) break;
                for (int i = 0; ; i++)
                {
                    double x = x0 + i * step;
                    if (x > v.MxMax + 1e-6) break;
                    v.ModelToPaper(x, y, out double px, out double py);
                    if (px - mrg > v.X1 && px + mrg < v.X2 && py - mrg > v.Y1 && py + mrg < v.Y2)
                    {
                        r.Lines.Add(new GridLine { X1 = px - arm * ct, Y1 = py - arm * sn, X2 = px + arm * ct, Y2 = py + arm * sn });
                        r.Lines.Add(new GridLine { X1 = px + arm * sn, Y1 = py - arm * ct, X2 = px - arm * sn, Y2 = py + arm * ct });
                        r.Crosses++;
                    }
                }
            }

            r.Texts.Add(new GridText { X = trX, Y = trY, Height = h, Text = r.TopRightLabel, Jh = 2, Jv = 2 });
            r.Texts.Add(new GridText { X = blX, Y = blY, Height = h, Text = r.BottomLeftLabel, Jh = 2, Jv = 1 });
            return r;
        }
    }
}
