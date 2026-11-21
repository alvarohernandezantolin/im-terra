using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Cambiar códigos y capas de puntos (spec 021, RF-3 y RF-4). Operaciones puras: devuelven un <see cref="EditResult"/>.</summary>
    public static class CodeOps
    {
        public const string DefaultSeparator = ",";

        /// <summary>
        /// Añade <paramref name="code"/> al <b>primer</b> o <b>último</b> lugar del código de cada punto. Un código vacío queda solo
        /// con el nuevo; sin separador se concatena tal cual (<c>useSeparator = false</c>). Observado en el programa de referencia (§25.4).
        /// </summary>
        public static EditResult AddCode(IEnumerable<EditPoint> points, string code, bool first, bool useSeparator = true, string separator = DefaultSeparator)
        {
            var r = new EditResult();
            if (string.IsNullOrEmpty(code)) { r.Warnings.Add("No se ha indicado el código a añadir."); return r; }
            string sep = useSeparator ? (separator ?? "") : "";
            foreach (var p in points)
            {
                r.Selected++;
                string old = p.Code ?? "";
                string nw = old.Length == 0 ? code : (first ? code + sep + old : old + sep + code);
                if (nw == old) continue;
                var q = p.Clone();
                q.Code = nw;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + " códigos modificados.");
            return r;
        }

        /// <summary>
        /// Quita la parte <paramref name="code"/> (exacta, sin distinguir mayúsculas) de los códigos separados por <paramref name="separator"/>;
        /// el resto se recompone con el mismo separador. Deshace <see cref="AddCode"/> cuando se usó el separador.
        /// </summary>
        public static EditResult RemoveCode(IEnumerable<EditPoint> points, string code, string separator = DefaultSeparator)
        {
            var r = new EditResult();
            if (string.IsNullOrWhiteSpace(code)) { r.Warnings.Add("No se ha indicado el código a quitar."); return r; }
            string sep = string.IsNullOrEmpty(separator) ? DefaultSeparator : separator;
            string target = code.Trim();
            foreach (var p in points)
            {
                r.Selected++;
                string old = p.Code ?? "";
                if (old.Length == 0) continue;
                var parts = old.Split(new[] { sep }, StringSplitOptions.None);
                var keep = parts.Where(x => !string.Equals(x.Trim(), target, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (keep.Length == parts.Length) continue;
                var q = p.Clone();
                q.Code = string.Join(sep, keep);
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + " códigos modificados.");
            return r;
        }

        /// <summary>Sustituye el código completo de todos los puntos por <paramref name="code"/> (sin mezclar con el anterior, §25.13).</summary>
        public static EditResult ReplaceCode(IEnumerable<EditPoint> points, string code)
        {
            var r = new EditResult();
            code = code ?? "";
            foreach (var p in points)
            {
                r.Selected++;
                if ((p.Code ?? "") == code) continue;
                var q = p.Clone();
                q.Code = code;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + " códigos modificados.");
            return r;
        }

        /// <summary>Capa de un código: su <b>primer componente antes de coma o espacio</b> (<c>PTE,LTE I</c> → <c>PTE</c>); sin código, la capa por defecto.</summary>
        public static string LayerOf(string code, string defaultLayer)
        {
            string c = (code ?? "").Trim();
            if (c.Length == 0) return defaultLayer;
            int cut = c.IndexOfAny(new[] { ',', ' ' });
            string first = (cut < 0 ? c : c.Substring(0, cut)).Trim();
            return first.Length == 0 ? defaultLayer : first;
        }

        /// <summary>
        /// Lleva cada punto a la capa de su código (§25.5). <paramref name="clean"/> adapta el nombre a uno válido para el CAD;
        /// una capa que no sea válida (vacía tras limpiar) se informa y deja el punto como está.
        /// </summary>
        public static EditResult LayerByCode(IEnumerable<EditPoint> points, string defaultLayer, Func<string, string> clean = null)
        {
            var r = new EditResult();
            int invalid = 0;
            foreach (var p in points)
            {
                r.Selected++;
                string layer = LayerOf(p.Code, defaultLayer);
                if (clean != null) layer = clean(layer);
                if (string.IsNullOrEmpty(layer)) { invalid++; continue; }
                if (string.Equals(p.Layer, layer, StringComparison.Ordinal)) continue;
                var q = p.Clone();
                q.Layer = layer;
                r.Modified.Add(q);
                r.AddLayer(layer);
            }
            if (invalid > 0) r.Warnings.Add(invalid + " puntos con un código que no da un nombre de capa válido no se han cambiado.");
            r.Info.Add(r.Modified.Count + " puntos cambiados de capa.");
            return r;
        }

        /// <summary>Lleva todos los puntos a una capa elegida.</summary>
        public static EditResult SetLayer(IEnumerable<EditPoint> points, string layer)
        {
            var r = new EditResult();
            if (string.IsNullOrWhiteSpace(layer)) { r.Warnings.Add("No se ha indicado la capa."); return r; }
            foreach (var p in points)
            {
                r.Selected++;
                if (string.Equals(p.Layer, layer, StringComparison.Ordinal)) continue;
                var q = p.Clone();
                q.Layer = layer;
                r.Modified.Add(q);
            }
            if (r.Modified.Count > 0) r.AddLayer(layer);
            r.Info.Add(r.Modified.Count + " puntos cambiados de capa.");
            return r;
        }
    }
}
