using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    public enum RotateMode { Absolute, Relative }

    /// <summary>Eje de un giro 3D.</summary>
    public enum Axis3 { X, Y, Z }

    /// <summary>Girar y trasladar puntos (spec 021, RF-10 y RF-11), con las reglas observadas en el programa de referencia (Funciones_probadas §25.7 y §25.13).</summary>
    public static class Transform
    {
        /// <summary>Gradianes → radianes.</summary>
        public static double GonToRad(double gon) { return gon * Math.PI / 200.0; }

        /// <summary>
        /// Gira los puntos alrededor de (<paramref name="ox"/>, <paramref name="oy"/>) en <b>gradianes y sentido horario</b>.
        /// En modo <b>Absoluto</b> el giro es <paramref name="angleGon"/> (el ángulo de referencia no se usa); en modo <b>Relativo</b>
        /// el giro es <c>Ángulo − Ángulo de referencia</c>. La Z y el resto de datos no cambian.
        /// </summary>
        public static EditResult Rotate(IEnumerable<EditPoint> points, double ox, double oy, double angleGon, RotateMode mode = RotateMode.Relative, double referenceGon = 0)
        {
            var r = new EditResult();
            double turn = mode == RotateMode.Absolute ? angleGon : angleGon - referenceGon;
            if (double.IsNaN(turn) || double.IsInfinity(turn) || double.IsNaN(ox) || double.IsNaN(oy)) { r.Warnings.Add("El ángulo y el origen deben ser números."); return r; }
            double t = GonToRad(turn), c = Math.Cos(t), s = Math.Sin(t);
            foreach (var p in points)
            {
                r.Selected++;
                double dx = p.X - ox, dy = p.Y - oy;
                double x = ox + dx * c + dy * s, y = oy - dx * s + dy * c;
                if (x == p.X && y == p.Y) continue;
                var q = p.Clone();
                q.X = x; q.Y = y;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + " puntos girados " + turn.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " gon.");
            return r;
        }

        /// <summary>
        /// Giro 3D (spec 054, RF-4, D-6): gira los puntos <paramref name="angleGon"/> gradianes alrededor de la paralela al eje
        /// <paramref name="axis"/> que pasa por (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>), por la <b>regla de la mano
        /// derecha</b> (positivo antihorario visto desde la punta del eje; en Z, al revés que <see cref="Rotate"/>) [APP §70]. Los puntos sin cota se
        /// giran en Z (siguen sin cota) y se omiten, con aviso, en X e Y.
        /// </summary>
        public static EditResult Rotate3D(IEnumerable<EditPoint> points, double ox, double oy, double oz, Axis3 axis, double angleGon)
        {
            var r = new EditResult();
            if (double.IsNaN(angleGon) || double.IsInfinity(angleGon) || double.IsNaN(ox) || double.IsNaN(oy) || double.IsNaN(oz))
            { r.Warnings.Add("El ángulo y el origen deben ser números."); return r; }
            double t = GonToRad(angleGon), c = Math.Cos(t), s = Math.Sin(t);
            int noZ = 0;
            foreach (var p in points)
            {
                r.Selected++;
                double x = p.X, y = p.Y, z = p.Z;
                if (axis == Axis3.Z)
                {
                    double dx = p.X - ox, dy = p.Y - oy;
                    x = ox + dx * c - dy * s; y = oy + dx * s + dy * c;
                }
                else
                {
                    if (!p.HasZ) { noZ++; continue; }
                    if (axis == Axis3.X)
                    {
                        double dy = p.Y - oy, dz = p.Z - oz;
                        y = oy + dy * c - dz * s; z = oz + dy * s + dz * c;
                    }
                    else
                    {
                        double dz = p.Z - oz, dx = p.X - ox;
                        z = oz + dz * c - dx * s; x = ox + dz * s + dx * c;
                    }
                }
                if (x == p.X && y == p.Y && (z == p.Z || (double.IsNaN(z) && double.IsNaN(p.Z)))) continue;
                var q = p.Clone();
                q.X = x; q.Y = y; q.Z = z;
                r.Modified.Add(q);
            }
            if (noZ > 0) r.Warnings.Add(noZ + " puntos sin cota no se giran alrededor del eje " + axis + ".");
            r.Info.Add(r.Modified.Count + " puntos girados " + angleGon.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " gon alrededor del eje " + axis + ".");
            return r;
        }

        /// <summary>Busca por nombre el punto que sirve de origen del giro (sin distinguir mayúsculas); <c>null</c> si no existe.</summary>
        public static EditPoint FindOrigin(IEnumerable<EditPoint> points, string name)
        {
            return points.FirstOrDefault(p => string.Equals(p.Name, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Traslada con un desplazamiento relativo. La Z solo cambia si <paramref name="planimetricOnly"/> es falso (y el punto tiene cota).</summary>
        public static EditResult Translate(IEnumerable<EditPoint> points, double dx, double dy, double dz = 0, bool planimetricOnly = true)
        {
            var r = new EditResult();
            if (double.IsNaN(dx) || double.IsNaN(dy) || double.IsNaN(dz) || double.IsInfinity(dx) || double.IsInfinity(dy) || double.IsInfinity(dz))
            { r.Warnings.Add("El desplazamiento debe estar formado por números."); return r; }
            double sz = planimetricOnly ? 0 : dz;
            foreach (var p in points)
            {
                r.Selected++;
                if (dx == 0 && dy == 0 && sz == 0) continue;
                var q = p.Clone();
                q.X += dx; q.Y += dy;
                if (p.HasZ) q.Z += sz;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + " puntos trasladados.");
            return r;
        }

        /// <summary>Traslado «absoluto»: el desplazamiento es <c>destino − origen</c> (con Z solo si no es planimétrico).</summary>
        public static EditResult TranslateAbsolute(IEnumerable<EditPoint> points, double fromX, double fromY, double fromZ, double toX, double toY, double toZ, bool planimetricOnly = true)
        {
            return Translate(points, toX - fromX, toY - fromY, toZ - fromZ, planimetricOnly);
        }
    }
}
