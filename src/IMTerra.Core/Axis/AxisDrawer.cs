using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Datos de un tramo dibujado, los del cuadro «Dibujar Eje» de el programa de referencia (§76.2).</summary>
    public sealed class DrawnPart
    {
        public double Azimuth, Radius, Parameter, Length;
    }

    /// <summary>
    /// «Dibujar Eje» punto a punto de el programa de referencia (spec 060, RF-4; §76.2): el eje crece tramo a tramo desde un origen y un azimut. Cada tramo
    /// siguiente parte del azimut final del anterior y se da por su punto final: la recta, por la proyección sobre el azimut; la curva, el arco
    /// tangente que pasa por el punto; la clotoide de entrada, la que sale de la recta y pasa por el punto. <i>Borrar</i> quita el último tramo.
    /// </summary>
    public sealed class AxisDrawer
    {
        readonly List<AxisElement> _els = new List<AxisElement>();
        double _x, _y, _az, _pk;
        bool _started;

        /// <summary>Número de tramos dibujados.</summary>
        public int Count { get { return _els.Count; } }

        /// <summary>Origen y azimut sin dibujar nada todavía (el primer tramo es una curva o una clotoide).</summary>
        public void Start(double x, double y, double azimuthPointX, double azimuthPointY, double startPk = 0)
        {
            double dx = azimuthPointX - x, dy = azimuthPointY - y;
            if (Math.Abs(dx) + Math.Abs(dy) < 1e-9) throw new ArgumentException("el punto del azimut coincide con el origen");
            _els.Clear(); _x = x; _y = y; _az = AxisMath.AzimuthGon(dx, dy); _pk = startPk; _started = true;
        }

        /// <summary>Origen y recta hasta el punto del azimut (su distancia es la longitud).</summary>
        public DrawnPart StartLine(double x, double y, double azimuthPointX, double azimuthPointY, double startPk = 0)
        {
            Start(x, y, azimuthPointX, azimuthPointY, startPk);
            return Add(AxisElement.NewLine(_pk, _x, _y, _az, Math.Sqrt((azimuthPointX - x) * (azimuthPointX - x) + (azimuthPointY - y) * (azimuthPointY - y))));
        }

        void Require() { if (!_started) throw new InvalidOperationException("falta el origen del eje"); }

        DrawnPart Add(AxisElement e)
        {
            if (!(e.Length > 1e-9)) throw new ArgumentException("el tramo no tiene longitud");
            _els.Add(e);
            double x, y; e.EndPoint(out x, out y);
            _x = x; _y = y; _az = e.EndAzimuth; _pk = e.EndPk;
            return new DrawnPart { Azimuth = e.Azimuth, Radius = e.Kind == AxisKind.Line ? 0 : e.Radius, Parameter = e.Kind == AxisKind.Clothoid ? e.ClothoidA : 0, Length = e.Length };
        }

        /// <summary>Coordenadas del punto en el sistema del extremo actual: adelante (sobre el azimut) y a la derecha.</summary>
        void Local(double px, double py, out double fwd, out double right)
        {
            double a = AxisMath.GonToRad(_az), dx = px - _x, dy = py - _y;
            fwd = dx * Math.Sin(a) + dy * Math.Cos(a);
            right = dx * Math.Cos(a) - dy * Math.Sin(a);
        }

        /// <summary>Recta cuya longitud es la proyección del punto sobre el azimut actual.</summary>
        public DrawnPart AddLineToPoint(double x, double y)
        {
            Require();
            double fwd, right; Local(x, y, out fwd, out right);
            if (fwd <= 1e-9) throw new ArgumentException("el punto queda detrás del extremo del eje");
            return Add(AxisElement.NewLine(_pk, _x, _y, _az, fwd));
        }

        /// <summary>Curva: el arco tangente al azimut actual que pasa por el punto (radio positivo si gira a la derecha).</summary>
        public DrawnPart AddArcToPoint(double x, double y)
        {
            Require();
            double fwd, right; Local(x, y, out fwd, out right);
            double chord = Math.Sqrt(fwd * fwd + right * right);
            if (chord < 1e-9) throw new ArgumentException("el punto coincide con el extremo del eje");
            if (Math.Abs(right) < 1e-9 * chord) throw new ArgumentException("el punto está sobre la tangente: no hay curva");
            double phi = Math.Atan2(Math.Abs(right), fwd);          // ángulo entre la tangente y la cuerda, en (0, π)
            double r = chord / (2 * Math.Sin(phi));
            double sr = right > 0 ? r : -r;
            return Add(AxisElement.NewArc(_pk, _x, _y, _az, 2 * phi * r, sr));
        }

        /// <summary>Clotoide de entrada (de la recta a la curva) que pasa por el punto: se calculan el parámetro A y el radio final.</summary>
        public DrawnPart AddClothoidEntryToPoint(double x, double y)
        {
            Require();
            double fwd, right; Local(x, y, out fwd, out right);
            if (fwd <= 1e-9 || Math.Abs(right) < 1e-9) throw new ArgumentException("el punto no admite una clotoide de entrada");
            double target = Math.Abs(right) / fwd;
            double lo = 1e-9, hi = Math.Sqrt(Math.PI);            // s = L/A; el giro τ = s²/2 llega a π/2 en s = √π
            double ux, uy; ClothoidMath.Local(1, hi, out ux, out uy);
            if (uy / ux < target) throw new ArgumentException("No existe una clotoide de entrada que pase por ese punto");
            for (int i = 0; i < 100; i++)
            {
                double mid = (lo + hi) / 2; ClothoidMath.Local(1, mid, out ux, out uy);
                if (uy / ux < target) lo = mid; else hi = mid;
            }
            double s = (lo + hi) / 2; ClothoidMath.Local(1, s, out ux, out uy);
            double a = Math.Sqrt(fwd * fwd + right * right) / Math.Sqrt(ux * ux + uy * uy);
            double len = s * a, radius = a / s;
            return Add(AxisElement.NewClothoid(_pk, _x, _y, _az, len, a, right > 0 ? radius : -radius, true));
        }

        /// <summary>
        /// Clotoide de salida (de la curva a la recta) tras un arco: mantiene el radio del arco y calcula el parámetro para que la cuerda de la clotoide
        /// vaya hacia el punto (sin oráculo de el programa de referencia: solo se sabe que conserva el radio inicial y calcula el parámetro).
        /// </summary>
        public DrawnPart AddClothoidExitToPoint(double x, double y)
        {
            Require();
            if (_els.Count == 0) throw new ArgumentException("la clotoide de salida necesita una curva anterior");
            var last = _els[_els.Count - 1];
            double r0 = last.RadiusAt(last.Length);
            if (r0 == 0) throw new ArgumentException("la clotoide de salida necesita una curva anterior");
            double target = Math.Atan2(x - _x, y - _y);           // azimut (rad) hacia el punto
            Func<double, double> f = len =>
            {
                var c = AxisElement.NewClothoid(_pk, _x, _y, _az, len, Math.Sqrt(len * Math.Abs(r0)), r0, false);
                double ex, ey; c.EndPoint(out ex, out ey);
                double d = Math.Atan2(ex - _x, ey - _y) - target;
                while (d > Math.PI) d -= 2 * Math.PI; while (d < -Math.PI) d += 2 * Math.PI;
                return d;
            };
            double maxLen = Math.Abs(r0) * Math.PI, prevL = 1e-3, prevF = f(prevL);
            for (int i = 1; i <= 400; i++)
            {
                double l = maxLen * i / 400, fl = f(l);
                if (prevF * fl <= 0)
                {
                    double lo = prevL, hi = l, flo = prevF;
                    for (int k = 0; k < 80; k++) { double mid = (lo + hi) / 2, fm = f(mid); if (flo * fm <= 0) hi = mid; else { lo = mid; flo = fm; } }
                    double len = (lo + hi) / 2;
                    return Add(AxisElement.NewClothoid(_pk, _x, _y, _az, len, Math.Sqrt(len * Math.Abs(r0)), r0, false));
                }
                prevL = l; prevF = fl;
            }
            throw new ArgumentException("No existe una clotoide de salida hacia ese punto");
        }

        /// <summary>*Borrar*: quita el último tramo.</summary>
        public void Undo()
        {
            if (_els.Count == 0) return;
            var e = _els[_els.Count - 1]; _els.RemoveAt(_els.Count - 1);
            _x = e.X; _y = e.Y; _az = e.Azimuth; _pk = e.Pk;
        }

        /// <summary>El eje dibujado hasta ahora.</summary>
        public PlanAxis Build(string name, double speed = 80, string category = "Generica")
        {
            if (_els.Count == 0) throw new ArgumentException("el eje no tiene tramos");
            var axis = new PlanAxis { Name = name, Speed = speed, Category = category };
            foreach (var e in _els) axis.Elements.Add(e.Clone());
            return axis;
        }
    }
}
