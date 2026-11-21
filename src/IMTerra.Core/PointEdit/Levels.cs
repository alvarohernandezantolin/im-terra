using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Niveles de punto de el programa de referencia (spec 021, RF-5): se guardan como un entero 0-4.</summary>
    public static class Levels
    {
        public const int Default = 0;
        public const int Max = 4;

        /// <summary>Nombres observados en el cuadro «Introduzca nuevo Nivel» de el programa de referencia (Funciones_probadas §25.5).</summary>
        public static readonly string[] Names = { "Por_defecto", "Relleno", "Rotura", "Informacion", "Replanteo" };

        public static bool IsValid(int level) { return level >= 0 && level <= Max; }

        /// <summary>Nombre del nivel; los valores fuera de rango se muestran como «Nivel n».</summary>
        public static string Name(int level)
        {
            return IsValid(level) ? Names[level] : "Nivel " + level;
        }

        /// <summary>Valor guardado: lo que no es un nivel válido se trata como el nivel por defecto.</summary>
        public static int Normalize(int level) { return IsValid(level) ? level : Default; }

        /// <summary>Acepta el número (0-4) o el nombre (sin distinguir mayúsculas ni tildes).</summary>
        public static bool TryParse(string text, out int level)
        {
            level = Default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            int n;
            if (int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out n))
            {
                if (!IsValid(n)) return false;
                level = n;
                return true;
            }
            string t = Fold(text);
            for (int i = 0; i < Names.Length; i++)
                if (Fold(Names[i]) == t) { level = i; return true; }
            if (t == "informacion") { level = 3; return true; }
            return false;
        }

        static string Fold(string s)
        {
            string d = s.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (char c in d)
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString().Replace(' ', '_');
        }

        /// <summary>Cambia el nivel de los puntos (solo los que cambian entran en el resultado).</summary>
        public static EditResult SetLevel(IEnumerable<EditPoint> points, int level)
        {
            var r = new EditResult();
            if (!IsValid(level))
            {
                r.Warnings.Add("Nivel no válido: " + level + " (debe estar entre 0 y " + Max + ").");
                return r;
            }
            foreach (var p in points)
            {
                r.Selected++;
                if (p.Level == level) continue;
                var q = p.Clone();
                q.Level = level;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + " puntos cambiados al nivel " + level + " (" + Name(level) + ").");
            return r;
        }
    }
}
