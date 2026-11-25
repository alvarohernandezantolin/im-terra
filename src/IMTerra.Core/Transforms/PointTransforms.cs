using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Aplicar una transformación a los puntos de IM-Terra (spec 024, RF-9): en su sitio o creando puntos nuevos con prefijo, nivel y código.</summary>
    public static class PointTransforms
    {
        /// <param name="keepOriginals">Sí: los originales no cambian y se añaden los transformados con el prefijo; no: se mueven los existentes.</param>
        /// <param name="code">Código de los puntos nuevos (vacío = el del original).</param>
        public static EditResult Apply(IEnumerable<EditPoint> points, LocalTransform t, bool keepOriginals, string prefix = "T.", int level = 0, string code = "")
        {
            var r = new EditResult();
            foreach (var p in points)
            {
                r.Selected++;
                if (t.UsesZ && !p.HasZ) { r.Warnings.Add("El punto " + p.Name + " no tiene cota y la transformación la necesita: no se transforma."); continue; }
                var q = t.Apply(new XYZ(p.X, p.Y, p.HasZ ? p.Z : double.NaN));
                if (double.IsNaN(q.X) || double.IsInfinity(q.X) || double.IsNaN(q.Y) || double.IsInfinity(q.Y)) { r.Warnings.Add("El punto " + p.Name + " no se puede transformar."); continue; }
                var n = p.Clone();
                n.X = q.X; n.Y = q.Y; n.Z = p.HasZ ? q.Z : double.NaN;
                if (keepOriginals)
                {
                    n.Tag = null; n.Name = (prefix ?? "") + p.Name; n.Level = level;
                    if (!string.IsNullOrEmpty(code)) n.Code = code;
                    r.Added.Add(n);
                }
                else r.Modified.Add(n);
            }
            r.Info.Add((keepOriginals ? r.Added.Count + " puntos creados" : r.Modified.Count + " puntos transformados") + ".");
            return r;
        }
    }
}
