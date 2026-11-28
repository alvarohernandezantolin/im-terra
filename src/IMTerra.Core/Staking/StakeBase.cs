using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// Base de replanteo (spec 027a, RF-1): estación o referencia desde la que se calculan azimut y distancia a los puntos que se replantean.
    /// Nombre de hasta 8 caracteres alfanuméricos y código de hasta 14 [REF Manual de Referencia cap. 15 p. 486].
    /// </summary>
    public sealed class StakeBase
    {
        public const int MaxName = 8, MaxCode = 14;

        public string Name;
        public double X, Y, Z;
        /// <summary>Anamorfosis (escala de representación); 1 por defecto [APP §57].</summary>
        public double Scale = 1;
        public string Code = "";

        public static bool ValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaxName) return false;
            foreach (char c in name) if (!char.IsLetterOrDigit(c)) return false;
            return true;
        }

        public static bool ValidCode(string code) { return code == null || code.Length <= MaxCode; }

        /// <summary>Mensaje del primer defecto de la base o null si es válida.</summary>
        public string Validate()
        {
            if (!ValidName(Name)) return "Nombre inválido: hasta " + MaxName + " letras o números, sin espacios ni signos.";
            if (double.IsNaN(X) || double.IsNaN(Y) || double.IsInfinity(X) || double.IsInfinity(Y)) return "Las coordenadas de la base «" + Name + "» no son válidas.";
            if (double.IsNaN(Z) || double.IsInfinity(Z)) return "La cota de la base «" + Name + "» no es válida.";
            if (double.IsNaN(Scale) || Scale <= 0) return "La anamorfosis de la base «" + Name + "» debe ser mayor que 0.";
            if (!ValidCode(Code)) return "El código de la base «" + Name + "» tiene más de " + MaxCode + " caracteres.";
            return null;
        }

        public StakeBase Clone() { return (StakeBase)MemberwiseClone(); }

        /// <summary>Primera base de <paramref name="list"/> con el mismo nombre (sin distinguir mayúsculas) o las mismas X, Y (0,5 mm); null si no hay [REF cap. 15 p. 486].</summary>
        public static StakeBase FindDuplicate(IEnumerable<StakeBase> list, StakeBase b, double tol = 0.0005)
        {
            foreach (var o in list)
            {
                if (ReferenceEquals(o, b)) continue;
                if (string.Equals(o.Name, b.Name, StringComparison.OrdinalIgnoreCase)) return o;
                if (Math.Abs(o.X - b.X) <= tol && Math.Abs(o.Y - b.Y) <= tol) return o;
            }
            return null;
        }
    }

    /// <summary>Código que el programa de referencia da a las bases y a los puntos calculados por PK: <c>PK&lt;pk&gt;,&lt;desplazamiento&gt;</c> [APP §57].</summary>
    public static class StakeCode
    {
        /// <summary>Redondeo de <c>%.0f</c> (medio entero al par: 110,5 → 110; −2,5 → −2); el −0 se escribe 0. Máximo 14 caracteres.</summary>
        public static string Format(double pk, double offset)
        {
            string s = "PK" + R(pk) + "," + R(offset);
            return s.Length > StakeBase.MaxCode ? s.Substring(0, StakeBase.MaxCode) : s;
        }

        static string R(double v)
        {
            double r = Math.Round(v, MidpointRounding.ToEven);
            if (r == 0) r = 0;
            return r.ToString("0", CultureInfo.InvariantCulture);
        }
    }
}
