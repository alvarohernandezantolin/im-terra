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
        // Vista previa de las bases y los replanteos (spec 027a): un eje de muestra con una estación, una referencia y un punto, con el azimut y la distancia que calcula el mismo código que los
        // comandos con el método y la unidad elegidos, y la ficha con el valor de cada parámetro.

        static void StakePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            // plano de muestra: el eje (recta, esquina suave), la estación E, la referencia R y un punto P del PK 40 a 6 m a la derecha
            var axis = AxisBuilder.FromVertices(new[] { 0.0, 60, 100 }, new[] { 0.0, 0, 30 }, null, 0, false);
            var e = new StakeBase { Name = "E", X = 25, Y = -22 };
            var rf = new StakeBase { Name = "R", X = 80, Y = -30 };
            var pts = StakeAxis.PointsAt(axis, new[] { new StakePkOffset { Pk = 40, Offset = 6 } }, null);
            var p = pts[0];

            var plot = new Rectangle(r.X + 8, r.Y + 6, r.Width - 16, Math.Max(60, (int)(r.Height * 0.40)));
            double minX = -8, maxX = 108, minY = -38, maxY = 38;
            float sc = (float)Math.Min(plot.Width / (maxX - minX), plot.Height / (maxY - minY));
            Func<double, double, PointF> T = (x, y) => new PointF(plot.X + (float)((x - minX) * sc), plot.Bottom - (float)((y - minY) * sc));
            using (var axisPen = new Pen(Color.SteelBlue, 2f))
            using (var thin = new Pen(Color.Gray, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            using (var font = new Font("Segoe UI", 7.5f))
            {
                g.DrawLine(axisPen, T(0, 0), T(60, 0)); g.DrawLine(axisPen, T(60, 0), T(100, 30));
                Action<StakeBase, Color> mark = (b, c) =>
                {
                    var q = T(b.X, b.Y);
                    using (var br = new SolidBrush(c)) g.FillPolygon(br, new[] { new PointF(q.X, q.Y - 6), new PointF(q.X - 5, q.Y + 4), new PointF(q.X + 5, q.Y + 4) });
                    g.DrawString(b.Name, font, Brushes.Black, q.X + 6, q.Y - 5);
                };
                string method = "polar", unit = "g";
                var bo = opt as StakeBasesOptions;
                bool showBases = !(opt is StakePkDespCadOptions) && !(opt is BaseAxisCadOptions) && !(opt is BaseFileCadOptions) && !(opt is BaseCotaCadOptions) && !(opt is BaseEditCadOptions) && !(opt is StakeDrawOptions);
                var lines = new List<string>();
                if (showBases)
                {
                    var m = bo == null ? MetodoReplanteo.Polar : bo.Method;
                    var unitE = bo == null || bo.Unit == UnidadAzimut.Gon ? AngleUnit.Gon : AngleUnit.Degrees;
                    unit = Staking.UnitSymbol(unitE);
                    var frame = StakeFrame.Create(e, m == MetodoReplanteo.Polar ? null : rf, (StakeMethod)(int)m);
                    var rd = frame.Read(p.X, p.Y);
                    g.DrawLine(thin, T(e.X, e.Y), T(p.X, p.Y));
                    if (m != MetodoReplanteo.Polar) g.DrawLine(thin, T(rf.X, rf.Y), T(p.X, p.Y));
                    mark(e, Color.Firebrick);
                    if (m != MetodoReplanteo.Polar) mark(rf, Color.DarkOrange);
                    method = m == MetodoReplanteo.Polar ? "polar" : m == MetodoReplanteo.Biseccion ? "bisección según coordenadas" : "bisección por cero recíproco";
                    lines.Add("Método: " + method + ". Punto del eje, PK 40 y 6 m a la derecha:");
                    lines.Add("  desde E: azimut " + Staking.Convert(rd.Az1, unitE).ToString("0.0000", inv) + " " + unit + ", distancia " + rd.Dist1.ToString("0.000", inv) + " m");
                    if (frame.HasSecond) lines.Add("  desde R: azimut " + Staking.Convert(rd.Az2, unitE).ToString("0.0000", inv) + " " + unit + ", distancia " + rd.Dist2.ToString("0.000", inv) + " m");
                    if (m == MetodoReplanteo.CeroReciproco) lines.Add("  C.H de la estación (norte con la referencia a cero): " + Staking.Convert(frame.ZeroReading, unitE).ToString("0.0000", inv) + " " + unit);
                }
                else if (opt is StakePkDespCadOptions)
                {
                    var pk = opt as StakePkDespCadOptions;
                    var unitE = pk.Unit == UnidadAzimut.Gon ? AngleUnit.Gon : AngleUnit.Degrees;
                    lines.Add("Punto del PK 40 a 6 m a la derecha: X " + p.X.ToString("0.000", inv) + ", Y " + p.Y.ToString("0.000", inv));
                    lines.Add("  azimut de la perpendicular al eje " + Staking.Convert(p.Azimuth, unitE).ToString("0.000", inv) + " " + Staking.UnitSymbol(unitE) + ", radio " + p.Radius.ToString("0.000", inv));
                    lines.Add("  código " + p.Code);
                }
                else if (opt is BaseAxisCadOptions)
                {
                    var ba = opt as BaseAxisCadOptions;
                    var b1 = StakeOut.BasesFromAxis(axis, Math.Max(0, ba.FirstNumber), new[] { new StakeBaseRequest { Pk = 40, Offset = ba.Offset, Z = 0 } }, null);
                    lines.Add("Base de muestra en el PK 40 con desplazamiento " + ba.Offset.ToString("0.###", inv) + ": " + (b1.Count > 0 ? b1[0].Name + ", código " + b1[0].Code : ""));
                    if (b1.Count > 0) mark(b1[0], Color.Firebrick);
                }
                else
                {
                    lines.Add("Bloque BASE de el programa de referencia: nombre, cota, anamorfosis y código como atributos.");
                    mark(new StakeBase { Name = "BR1", X = 40, Y = 0 }, Color.Firebrick);
                }
                if (showBases || opt is StakePkDespCadOptions)
                {
                    var q = T(p.X, p.Y);
                    g.FillEllipse(Brushes.Black, q.X - 3, q.Y - 3, 6, 6);
                    g.DrawString("P", font, Brushes.Black, q.X + 4, q.Y - 12);
                }
                g.DrawString("eje", font, Brushes.SteelBlue, T(8, 0).X, T(8, 0).Y + 2);
                // ficha: el valor de cada parámetro
                var info = new List<string>(lines);
                var pl = new List<string>();
                foreach (var pi in opt.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    var dn = pi.GetCustomAttribute<DisplayNameAttribute>();
                    if (dn == null) continue;
                    object v = pi.GetValue(opt, null);
                    string s = v == null ? "" : v is double ? ((double)v).ToString("0.###", inv) : v is bool ? ((bool)v ? "sí" : "no") : v.ToString();
                    if (s.Length > 22) s = "…" + s.Substring(s.Length - 21);
                    pl.Add(dn.DisplayName + ": " + (s.Length == 0 ? "(vacío)" : s));
                }
                // dos parámetros por línea para que quepan todos
                for (int i = 0; i < pl.Count; i += 2) info.Add(i + 1 < pl.Count ? pl[i] + "   ·   " + pl[i + 1] : pl[i]);
                Info(g, r, false, info.ToArray());
            }
            Note(g, r, "Azimut en el sentido del reloj desde el norte; el desplazamiento es negativo a la izquierda del eje y positivo a la derecha.");
        }
    }
}
