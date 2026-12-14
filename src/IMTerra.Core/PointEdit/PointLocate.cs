using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Vista centrada en un punto: centro y altura de la ventana (spec 054, RF-1).</summary>
    public class PointView
    {
        public double CenterX, CenterY, Height;
    }

    /// <summary>
    /// <i>Buscar Punto</i> (spec 054, RF-1): los puntos que se llaman como se pide (sin espacios alrededor y sin distinguir mayúsculas) y la vista
    /// que pone el programa de referencia: centrada en el punto con una altura de 2 × margen [APP §70].
    /// </summary>
    public static class PointLocate
    {
        public const double DefaultMargin = 20.0;

        /// <summary>Todos los puntos con ese nombre, en el orden de la lista (vacía si no hay ninguno o el nombre está vacío).</summary>
        public static List<EditPoint> Find(IEnumerable<EditPoint> points, string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) return new List<EditPoint>();
            return points.Where(p => string.Equals((p.Name ?? "").Trim(), n, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>La vista centrada en el punto con altura 2 × margen; <c>null</c> si el margen no es un número positivo.</summary>
        public static PointView View(EditPoint p, double margin)
        {
            if (p == null || !(margin > 0) || double.IsInfinity(margin)) return null;
            return new PointView { CenterX = p.X, CenterY = p.Y, Height = 2 * margin };
        }
    }
}
