using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Elementos aislados y curvas por puntos (spec 056, RF-3 y RF-4): recta, curva y clotoide por sus datos, curva por tres puntos y
    /// curva por origen, centro y final aproximado. Los errores llevan los mensajes de el programa de referencia.
    /// </summary>
    public static class TraceBuild
    {
        const double Eps = 1e-9;

        public static TraceElement Line(double x, double y, double azimuthGon, double length)
        {
            if (!(length > 0)) throw new TraceException("La longitud debe ser mayor que 0");
            return TraceElement.NewLine(x, y, azimuthGon, length);
        }

        public static TraceElement ArcByLength(double x, double y, double azimuthGon, double radius, double length)
        {
            if (radius == 0 || double.IsNaN(radius)) throw new TraceException("El radio debe ser distinto de 0");
            if (!(length > 0)) throw new TraceException("La longitud debe ser mayor que 0");
            if (length > 2 * Math.PI * Math.Abs(radius) + 1e-9) throw new TraceException("La longitud no puede superar la circunferencia completa");
            return TraceElement.NewArc(x, y, azimuthGon, radius, length);
        }

        /// <summary>Curva por el ángulo en el centro (*Arco*, gon).</summary>
        public static TraceElement ArcByAngle(double x, double y, double azimuthGon, double radius, double arcGon)
        {
            return ArcByLength(x, y, azimuthGon, radius, Math.Abs(radius) * AxisMath.GonToRad(arcGon));
        }

        /// <summary>Curva por el azimut de salida: el arco es el giro en el sentido del radio (0-400 gon).</summary>
        public static TraceElement ArcByExitAzimuth(double x, double y, double azimuthGon, double radius, double exitAzimuthGon)
        {
            double turn = AxisMath.NormGon(radius > 0 ? exitAzimuthGon - azimuthGon : azimuthGon - exitAzimuthGon);
            return ArcByAngle(x, y, azimuthGon, radius, turn);
        }

        /// <summary>Longitud de la curva al cambiar el radio manteniendo el arco (cuadro «Curva circular»).</summary>
        public static double ArcLengthKeepingAngle(double oldRadius, double oldLength, double newRadius)
        {
            return oldRadius == 0 ? oldLength : oldLength / Math.Abs(oldRadius) * Math.Abs(newRadius);
        }

        static void CheckClothoid(double re, double rs, double a)
        {
            if (re == 0 && rs == 0) throw new TraceException("Los dos radios no pueden ser nulos a la vez");
            if (re != 0 && rs != 0 && Math.Sign(re) != Math.Sign(rs)) throw new TraceException("Los radios deben tener el mismo signo");
            if (re == rs) throw new TraceException("Los radios deben ser distintos");
            if (!(a > 0)) throw new TraceException("El parámetro debe ser mayor que 0");
        }

        public static TraceElement Clothoid(double x, double y, double azimuthGon, double re, double rs, double a)
        {
            CheckClothoid(re, rs, a);
            var e = TraceElement.NewClothoid(x, y, azimuthGon, re, rs, a);
            double turn = Math.Abs(AxisMath.RadToGon(e.Length * (Inv(re) + Inv(rs)) / 2));
            if (turn > 200 + 1e-9) throw new TraceException("El desarrollo de la clotoide no puede superar 200 gon");
            return e;
        }

        static double Inv(double r) { return r == 0 ? 0 : 1 / r; }

        /// <summary>Parámetro para una longitud: A = √(L / |1/Rs − 1/Re|).</summary>
        public static double ClothoidParameter(double re, double rs, double length)
        {
            double dk = Math.Abs(Inv(rs) - Inv(re));
            if (!(dk > 0)) throw new TraceException("Los radios deben ser distintos");
            if (!(length > 0)) throw new TraceException("La longitud debe ser mayor que 0");
            return Math.Sqrt(length / dk);
        }

        public static TraceElement ClothoidByLength(double x, double y, double azimuthGon, double re, double rs, double length)
        {
            return Clothoid(x, y, azimuthGon, re, rs, ClothoidParameter(re, rs, length));
        }

        /// <summary>Clotoide por el azimut de salida: el giro es L·(1/Re + 1/Rs)/2.</summary>
        public static TraceElement ClothoidByExitAzimuth(double x, double y, double azimuthGon, double re, double rs, double exitAzimuthGon)
        {
            double sum = Inv(re) + Inv(rs);
            if (Math.Abs(sum) < 1e-15) throw new TraceException("Los dos radios no pueden ser nulos a la vez");
            double turn = AxisMath.GonToRad(AxisMath.NormGon(sum > 0 ? exitAzimuthGon - azimuthGon : azimuthGon - exitAzimuthGon));
            return ClothoidByLength(x, y, azimuthGon, re, rs, 2 * turn / Math.Abs(sum));
        }

        /// <summary>Curva por tres puntos, de p1 a p3 pasando por p2 (sentido horario: radio +).</summary>
        public static TraceElement ArcThreePoints(double x1, double y1, double x2, double y2, double x3, double y3)
        {
            double ax = x2 - x1, ay = y2 - y1, bx = x3 - x1, by = y3 - y1;
            double d = 2 * (ax * by - ay * bx);
            double scale = Math.Max(1, Math.Max(ax * ax + ay * ay, bx * bx + by * by));
            if (Math.Abs(d) < 1e-9 * scale) throw new TraceException("No se puede calcular curva (3 puntos)");
            double a2 = ax * ax + ay * ay, b2 = bx * bx + by * by;
            double cx = x1 + (by * a2 - ay * b2) / d, cy = y1 + (ax * b2 - bx * a2) / d;
            double r = Math.Sqrt((x1 - cx) * (x1 - cx) + (y1 - cy) * (y1 - cy));
            bool clockwise = d < 0; // giro a derechas
            double t1 = Math.Atan2(y1 - cy, x1 - cx), t3 = Math.Atan2(y3 - cy, x3 - cx);
            double span = clockwise ? Norm2Pi(t1 - t3) : Norm2Pi(t3 - t1);
            return FromCenter(x1, y1, cx, cy, r, clockwise, span);
        }

        /// <summary>
        /// Curva por origen, centro y final aproximado (RF-4, D-6): el final se proyecta sobre la circunferencia y el arco va desde el origen
        /// por el camino más corto; si el final está justo enfrente, en sentido horario.
        /// </summary>
        public static TraceElement ArcOriginCenter(double ox, double oy, double cx, double cy, double fx, double fy)
        {
            double r = Math.Sqrt((ox - cx) * (ox - cx) + (oy - cy) * (oy - cy));
            if (r < 1e-6) throw new TraceException("El origen y el centro no pueden coincidir");
            if (Math.Abs(fx - cx) < 1e-9 && Math.Abs(fy - cy) < 1e-9) throw new TraceException("El punto final no puede coincidir con el centro");
            double t0 = Math.Atan2(oy - cy, ox - cx), tf = Math.Atan2(fy - cy, fx - cx);
            double ccw = Norm2Pi(tf - t0);
            if (ccw < 1e-9) throw new TraceException("El punto final coincide con el origen");
            bool clockwise = ccw >= Math.PI - 1e-9;
            double span = clockwise ? 2 * Math.PI - ccw : ccw;
            return FromCenter(ox, oy, cx, cy, r, clockwise, span);
        }

        /// <summary>Curva desde (x, y) sobre la circunferencia de centro (cx, cy), con el sentido y el ángulo dados.</summary>
        public static TraceElement FromCenter(double x, double y, double cx, double cy, double r, bool clockwise, double spanRad)
        {
            // horario: el centro queda a la derecha (azimut del radio = azimut + 100)
            double azc = AxisMath.AzimuthGon(cx - x, cy - y);
            double az = clockwise ? azc - 100 : azc + 100;
            return TraceElement.NewArc(x, y, az, clockwise ? r : -r, r * spanRad);
        }

        internal static double Norm2Pi(double a)
        {
            double t = a % (2 * Math.PI);
            if (t < 0) t += 2 * Math.PI;
            return t;
        }
    }
}
