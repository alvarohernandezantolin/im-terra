using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Nivel de un punto según su código y la BDC (spec 055, RF-1; *Clasificar Puntos por Niveles* de el programa de referencia, Funciones_probadas §71).
    /// Sin referencias de CAD.
    /// </summary>
    public static class CodeLevels
    {
        /// <summary>
        /// Nivel de la fila del <b>primer componente</b> del código (separados por comas) que está en la BDC: cada componente sin espacios
        /// alrededor y cortado en su primer espacio (sufijos ` I`, ` F`…), sin distinguir mayúsculas y con comodines
        /// (<see cref="CodeMatcher.Find"/>), sin quitar dígitos iniciales. <c>null</c> si ninguno está.
        /// </summary>
        public static int? LevelFor(string code, IList<CodeEntry> table)
        {
            if (string.IsNullOrWhiteSpace(code) || table == null) return null;
            foreach (string raw in code.Split(','))
            {
                string c = BaseCode(raw);
                if (c.Length == 0) continue;
                var e = CodeMatcher.Find(table, c);
                if (e != null) return e.Level;
            }
            return null;
        }

        /// <summary>Un componente sin espacios alrededor y cortado en su primer espacio o tabulador.</summary>
        public static string BaseCode(string component)
        {
            string c = (component ?? "").Trim();
            int sp = c.IndexOfAny(new[] { ' ', '\t' });
            return sp > 0 ? c.Substring(0, sp) : c;
        }

        /// <summary>
        /// Pone a cada punto el nivel de su código; los que no tienen fila toman <paramref name="unmatchedLevel"/> o, si es
        /// <c>null</c>, se quedan como están (spec 055, D-1). Solo entran en el resultado los que cambian.
        /// </summary>
        public static EditResult Classify(IEnumerable<EditPoint> points, IList<CodeEntry> table, int? unmatchedLevel)
        {
            var r = new EditResult();
            if (unmatchedLevel.HasValue && !Levels.IsValid(unmatchedLevel.Value))
            {
                r.Warnings.Add("Nivel no válido: " + unmatchedLevel.Value + " (debe estar entre 0 y " + Levels.Max + ").");
                return r;
            }
            int noRow = 0;
            foreach (var p in points)
            {
                r.Selected++;
                int? lv = LevelFor(p.Code, table);
                if (!lv.HasValue) { noRow++; lv = unmatchedLevel; }
                if (!lv.HasValue || !Levels.IsValid(lv.Value) || p.Level == lv.Value) continue;
                var q = p.Clone();
                q.Level = lv.Value;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + (r.Modified.Count == 1 ? " punto clasificado." : " puntos clasificados."));
            if (noRow > 0)
                r.Info.Add(noRow + (noRow == 1 ? " punto con un código que no está" : " puntos con códigos que no están") + " en la BDC" +
                    (unmatchedLevel.HasValue ? " (nivel " + unmatchedLevel.Value + ")." : " (sin cambiar)."));
            return r;
        }
    }
}
