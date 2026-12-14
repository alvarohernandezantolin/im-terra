using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Incertidumbres de un punto en X, Y y Z (en metros).</summary>
    public class PointUncertainty
    {
        public double X, Y, Z;

        public PointUncertainty() { }
        public PointUncertainty(double x, double y, double z) { X = x; Y = y; Z = z; }

        public PointUncertainty Clone() { return (PointUncertainty)MemberwiseClone(); }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.000} {1:0.000} {2:0.000}", X, Y, Z);
        }
    }

    /// <summary>
    /// <i>Cambiar Incertidumbres</i> (spec 054, RF-3): asignar con o sin sobrescribir (sin sobrescribir, el punto que ya tiene no cambia) y
    /// eliminar; los valores deben ser números ≥ 0 [APP §70].
    /// </summary>
    public static class Uncertainty
    {
        public const double DefaultValue = 0.010;

        /// <summary>Error de validación de unas incertidumbres o <c>null</c> si son válidas.</summary>
        public static string Validate(PointUncertainty u)
        {
            if (u == null) return "Faltan las incertidumbres.";
            foreach (var v in new[] { u.X, u.Y, u.Z })
                if (double.IsNaN(v) || double.IsInfinity(v) || v < 0) return "Las incertidumbres deben ser números mayores o iguales que 0.";
            return null;
        }

        /// <summary>
        /// Valor final de un punto al asignar: <paramref name="value"/> si el punto no tiene o si se sobrescribe; <c>null</c> si no cambia
        /// (ya tenía y no se sobrescribe, o tenía exactamente lo mismo).
        /// </summary>
        public static PointUncertainty Assign(PointUncertainty current, PointUncertainty value, bool overwrite)
        {
            if (current != null && !overwrite) return null;
            if (current != null && current.X == value.X && current.Y == value.Y && current.Z == value.Z) return null;
            return value.Clone();
        }

        /// <summary>Cuántos de la lista tienen incertidumbres.</summary>
        public static int CountWith(IEnumerable<PointUncertainty> values)
        {
            return values.Count(v => v != null);
        }
    }
}
