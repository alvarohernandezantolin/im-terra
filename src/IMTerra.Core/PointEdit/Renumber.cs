using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    public class RenumberOptions
    {
        /// <summary>Punto inicial y final del rango a renumerar (vacío = sin límite). Solo cuentan los nombres numéricos.</summary>
        public string From = "", To = "";
        public long NewStart = 1;
        /// <summary>Conserva los saltos: <c>nuevo = NuevoInicial + (viejo − Inicial)</c>. Si no, numeración correlativa <c>NuevoInicial + i·Incremento</c>.</summary>
        public bool KeepGaps;
        public long Increment = 1;
        /// <summary>Los nombres no numéricos no se renumeran (siempre; con la casilla desmarcada solo se avisa).</summary>
        public bool IgnoreAlphanumeric = true;
    }

    /// <summary>Resultado de renumerar: además de los puntos modificados, la correspondencia de nombres (para actualizar los grupos).</summary>
    public class RenumberResult : EditResult
    {
        public Dictionary<string, string> NameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Renumerar puntos (spec 021, RF-7), con las reglas observadas en el programa de referencia (Funciones_probadas §25.6).</summary>
    public static class Renumber
    {
        static bool TryLong(string name, out long v)
        {
            v = 0;
            return PointNames.IsNumeric(name) && name.Length <= 18 && long.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out v);
        }

        /// <summary>
        /// Renumera los puntos numéricos del rango. Si el resultado repitiera un nombre (entre los renumerados o con un punto que
        /// no entra en la operación), <b>no cambia nada</b> y avisa de los choques.
        /// </summary>
        /// <param name="points">Todos los puntos del dibujo (los que no entran en el rango sirven para detectar choques).</param>
        public static RenumberResult Apply(IEnumerable<EditPoint> points, RenumberOptions o)
        {
            var r = new RenumberResult();
            var all = points.ToList();
            long from = 0, to = long.MaxValue;
            bool hasFrom = !string.IsNullOrWhiteSpace(o.From), hasTo = !string.IsNullOrWhiteSpace(o.To);
            if ((hasFrom && !TryLong(o.From.Trim(), out from)) || (hasTo && !TryLong(o.To.Trim(), out to)))
            {
                r.Warnings.Add("El punto inicial y el final deben ser números.");
                return r;
            }
            if (hasFrom && hasTo && from > to) { long s = from; from = to; to = s; }
            if (!o.KeepGaps && o.Increment <= 0) { r.Warnings.Add("El incremento debe ser mayor que 0."); return r; }

            // Puntos de la operación: numéricos dentro del rango, por valor (estable)
            var sel = new List<KeyValuePair<long, EditPoint>>();
            int alpha = 0;
            foreach (var p in all)
            {
                long n;
                if (!TryLong(p.Name, out n)) { alpha++; continue; }
                if (hasFrom && n < from) continue;
                if (hasTo && n > to) continue;
                sel.Add(new KeyValuePair<long, EditPoint>(n, p));
            }
            r.Selected = sel.Count;
            if (alpha > 0 && !o.IgnoreAlphanumeric) r.Warnings.Add(alpha + " puntos con nombre no numérico no se renumeran.");
            if (sel.Count == 0) { r.Info.Add("No hay puntos que renumerar."); return r; }
            sel = sel.Select((kv, i) => new { kv, i }).OrderBy(x => x.kv.Key).ThenBy(x => x.i).Select(x => x.kv).ToList();

            long origin = hasFrom ? from : sel[0].Key;
            var newNames = new List<long>();
            try
            {
                checked
                {
                    for (int i = 0; i < sel.Count; i++)
                        newNames.Add(o.KeepGaps ? o.NewStart + (sel[i].Key - origin) : o.NewStart + i * o.Increment);
                }
            }
            catch (OverflowException) { r.Warnings.Add("Los números nuevos son demasiado grandes."); return r; }
            if (newNames.Any(n => n < 0)) { r.Warnings.Add("La renumeración daría números negativos."); return r; }

            // Choques: repetidos entre los nuevos, o nombres de puntos fuera de la operación
            var inOp = new HashSet<EditPoint>(sel.Select(kv => kv.Value));
            var outside = new HashSet<string>(all.Where(p => !inOp.Contains(p)).Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            var clashes = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (long n in newNames)
            {
                string name = n.ToString(CultureInfo.InvariantCulture);
                if (!seen.Add(name) || outside.Contains(name)) clashes.Add(name);
            }
            if (clashes.Count > 0)
            {
                var d = clashes.Distinct().ToList();
                r.Warnings.Add("La renumeración repetiría " + d.Count + " nombres (" + string.Join(", ", d.Take(5)) + (d.Count > 5 ? "…" : "") + "): no se ha cambiado nada.");
                return r;
            }

            for (int i = 0; i < sel.Count; i++)
            {
                string name = newNames[i].ToString(CultureInfo.InvariantCulture);
                var p = sel[i].Value;
                if (p.Name == name) continue;
                var q = p.Clone();
                q.Name = name;
                r.Modified.Add(q);
                r.NameMap[p.Name] = name;
            }
            r.Info.Add(r.Modified.Count + " puntos renumerados.");
            return r;
        }
    }
}
