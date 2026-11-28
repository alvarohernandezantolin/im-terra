using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de los movimientos de tierras (spec 043): arriba la planta de una polilínea de muestra con sus lados numerados desde el primer vértice y la huella
        // de los taludes calculada con el mismo techo de taludes que el comando; debajo la sección tipo (terreno inclinado, explanada, talud de desmonte y de terraplén con
        // la relación horizontal/vertical) y la ficha con el valor de cada parámetro.

        static void EarthworksPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            var o = opt as EarthworksOptions;
            var clip = opt as SurfaceClipOptions;
            var merge = opt as SurfaceMergeOptions;
            double cut = o != null ? o.CutSlope : 0.667, fill = o != null ? o.FillSlope : 1.5;
            int h1 = Math.Max(80, (int)(r.Height * 0.40));
            var plan = new Rectangle(r.X + 10, r.Y + 8, (int)(r.Width * 0.46), h1);
            var sec = new Rectangle(plan.Right + 14, r.Y + 8, r.Right - plan.Right - 24, h1);
            using (var pen = new Pen(Color.Gray, 1f)) { g.DrawRectangle(pen, plan); g.DrawRectangle(pen, sec); }
            using (var f = new Font("Segoe UI", 7.5f))
            {
                // ---- planta: polilínea de muestra (rectángulo girado) con el techo de taludes hacia fuera
                var poly = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(60, -6, 0), new XYZ(66, 36, 0), new XYZ(4, 42, 0) };
                bool inward = o != null && (o.Mode == TierrasModo.PorCotaDeTerreno || o.Mode == TierrasModo.CabezaDeDesmonte || o.Mode == TierrasModo.PieDeTerraplen);
                List<SlopePair> per = null;
                try { per = Cad.EarthworksService.ParsePerSide(o != null ? o.PerSide : "", 4); } catch (Exception) { }
                var ep = EarthPolygon.Create(poly, 0, new SlopePair(cut, fill), per, inward);
                double depth = 4;                                       // desnivel de muestra (m) entre la explanada y el terreno
                Func<double, double, PointF> T = (x, y) =>
                    new PointF(plan.X + 8 + (float)((x + 30) / 150.0 * (plan.Width - 16)), plan.Bottom - 8 - (float)((y + 30) / 110.0 * (plan.Height - 16)));
                // huella del talud: cada vértice se mueve hasta cortar las rectas de sus dos lados desplazadas el desnivel por el talud (inglete)
                var off = new List<PointF>();
                for (int i = 0; i < ep.N; i++)
                {
                    int a = (i + ep.N - 1) % ep.N;
                    double dA = depth * ep.CutSlope[a], dI = depth * ep.CutSlope[i];
                    double nxA = ep.Nx[a], nyA = ep.Ny[a], nxI = ep.Nx[i], nyI = ep.Ny[i];
                    double den = nxA * nyI - nyA * nxI;
                    double px, py;
                    if (Math.Abs(den) < 1e-9) { px = ep.X[i] + nxI * dI; py = ep.Y[i] + nyI * dI; }
                    else
                    {
                        // (p − V_i)·n_a = dA ; (p − V_i)·n_i = dI
                        px = ep.X[i] + (dA * nyI - dI * nyA) / den; py = ep.Y[i] + (nxA * dI - nxI * dA) / den;
                    }
                    off.Add(T(px, py));
                }
                using (var fillBr = new SolidBrush(Color.FromArgb(70, inward ? Color.Orange : Color.SeaGreen))) g.FillPolygon(fillBr, off.ToArray());
                using (var pOff = new Pen(Color.DarkOrange, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) g.DrawPolygon(pOff, off.ToArray());
                var main = Enumerable.Range(0, ep.N).Select(i => T(ep.X[i], ep.Y[i])).ToArray();
                using (var pm = new Pen(Color.Firebrick, 2f)) g.DrawPolygon(pm, main);
                for (int i = 0; i < ep.N; i++)
                {
                    // número del lado, en el orden de la polilínea de entrada (primer vértice)
                    int j = (i + 1) % ep.N;
                    var mid = new PointF((main[i].X + main[j].X) / 2, (main[i].Y + main[j].Y) / 2);
                    string txt = (ep.InputEdge[i] + 1).ToString(inv);
                    if (per != null && per[ep.InputEdge[i]] != null) txt += " (" + per[ep.InputEdge[i]].Cut.ToString("0.###", inv) + "/" + per[ep.InputEdge[i]].Fill.ToString("0.###", inv) + ")";
                    g.DrawString(txt, f, Brushes.Navy, mid.X - 8 + (float)(ep.Nx[i] * (inward ? -10 : 10)), mid.Y - 6 - (float)(ep.Ny[i] * (inward ? -10 : 10)));
                }
                g.DrawString(inward ? "polilínea = contacto" : "polilínea = explanada", f, Brushes.Firebrick, plan.X + 4, plan.Y + 2);
                g.DrawString("huella del talud", f, Brushes.DarkOrange, plan.X + 4, plan.Y + 14);

                // ---- sección tipo: terreno inclinado, explanada y taludes de desmonte (arriba) y terraplén (abajo)
                double c = 0.0;                                           // cota de la explanada
                double ground = 0.3;                                      // pendiente del terreno (30 %)
                double xMin = -25, xMax = 30, zMin = -8, zMax = 6;
                Func<double, double, PointF> S = (x, z) =>
                    new PointF(sec.X + 6 + (float)((x - xMin) / (xMax - xMin) * (sec.Width - 12)), sec.Bottom - 6 - (float)((z - zMin) / (zMax - zMin) * (sec.Height - 12)));
                // explanada de 20 m (de −10 a 10), terreno z = −ground·x (alto a la izquierda): desmonte a la izquierda, terraplén a la derecha
                double xl = -10, xr = 10;
                double xCut = double.NaN, xFill = double.NaN;
                // talud de desmonte z = (xl − x)/cut hacia la izquierda y de terraplén z = −(x − xr)/fill hacia la derecha; cada uno corta el terreno z = −ground·x
                for (double x = xl; x > xMin; x -= 0.05) { if ((xl - x) / Math.Max(cut, 1e-3) >= -ground * x) { xCut = x; break; } }
                for (double x = xr; x < xMax; x += 0.05) { if (-(x - xr) / Math.Max(fill, 1e-3) <= -ground * x) { xFill = x; break; } }
                if (double.IsNaN(xCut)) xCut = xMin; if (double.IsNaN(xFill)) xFill = xMax;
                var terrain = new[] { S(xMin, -ground * xMin), S(xMax, -ground * xMax) };
                using (var pt = new Pen(Color.SaddleBrown, 2f)) g.DrawLine(pt, terrain[0], terrain[1]);
                var cutPoly = new[] { S(xCut, -ground * xCut), S(xl, c), S(xl, -ground * xl) };
                var fillPoly = new[] { S(xr, c), S(xFill, -ground * xFill), S(xr, -ground * xr) };
                using (var bc = new SolidBrush(Color.FromArgb(110, 220, 60, 60))) g.FillPolygon(bc, cutPoly);
                using (var bf = new SolidBrush(Color.FromArgb(110, 60, 190, 80))) g.FillPolygon(bf, fillPoly);
                using (var pe = new Pen(Color.Firebrick, 2.5f)) g.DrawLines(pe, new[] { S(xCut, -ground * xCut), S(xl, c), S(xr, c), S(xFill, -ground * xFill) });
                g.DrawString("explanada", f, Brushes.Firebrick, S(-6, c).X, S(0, c).Y - 14);
                g.DrawString("desmonte " + cut.ToString("0.###", inv), f, Brushes.Firebrick, sec.X + 6, sec.Y + 2);
                g.DrawString("terraplén " + fill.ToString("0.###", inv), f, Brushes.SeaGreen, sec.X + 6, sec.Y + 14);
                g.DrawString("h/v", f, Brushes.Gray, sec.Right - 26, sec.Y + 2);
            }
            var info = new List<string>();
            if (o != null)
            {
                info.Add("Modo: " + EnumDisplayConverterText(o.Mode) + "; cota " + o.Cota.ToString("0.###", inv) + " m" + (o.Target ? "; volumen objetivo (tolerancia " + o.Tolerance.ToString("0.###", inv) + " %)" : ""));
                info.Add("Taludes: desmonte " + cut.ToString("0.###", inv) + ", terraplén " + fill.ToString("0.###", inv) + (string.IsNullOrWhiteSpace(o.PerSide) ? "" : "; por lado " + o.PerSide) + "; cubicación " + (o.Method == MetodoCubicacion.Mallas ? "por mallas de " + o.CellSize.ToString("0.###", inv) + " m" : "por TIN exacto"));
            }
            else if (clip != null) info.Add("Se quita el " + (clip.Zone == VaciarZona.Interior ? "interior" : "exterior") + " de la polilínea cerrada" + (clip.BoundaryBreak ? "; el borde queda como rotura (ROT-VACIADO)" : ""));
            else if (merge != null) info.Add("Base: " + (string.IsNullOrWhiteSpace(merge.Base) ? "la superficie actual" : merge.Base) + "; se incluyen: " + (string.IsNullOrWhiteSpace(merge.Include) ? "(ninguna)" : merge.Include));
            var pl = new List<string>();
            foreach (var pi in opt.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var dn = pi.GetCustomAttribute<DisplayNameAttribute>();
                if (dn == null) continue;
                object v = pi.GetValue(opt, null);
                string s = v == null ? "" : v is double ? ((double)v).ToString("0.###", inv) : v is bool ? ((bool)v ? "sí" : "no") : v.ToString();
                if (s.Length > 18) s = "…" + s.Substring(s.Length - 17);
                pl.Add(dn.DisplayName + ": " + (s.Length == 0 ? "(vacío)" : s));
            }
            for (int i = 0; i < pl.Count; i += 2) info.Add(i + 1 < pl.Count ? pl[i] + "   ·   " + pl[i + 1] : pl[i]);
            Info(g, r, false, info.ToArray());
            Note(g, r, "El talud es la relación horizontal/vertical (0,667 = 0,667 m horizontales por metro de altura). Los lados se numeran desde el primer vértice de la polilínea.");
        }

        static string EnumDisplayConverterText(TierrasModo m)
        {
            switch (m)
            {
                case TierrasModo.PorCotaDeExplanada: return "por cota de explanada";
                case TierrasModo.PorCotaDeTerreno: return "por cota de terreno";
                case TierrasModo.PieDeDesmonte: return "pie de desmonte";
                case TierrasModo.CabezaDeTerraplen: return "cabeza de terraplén";
                case TierrasModo.CabezaDeDesmonte: return "cabeza de desmonte";
                default: return "pie de terraplén";
            }
        }
    }
}
