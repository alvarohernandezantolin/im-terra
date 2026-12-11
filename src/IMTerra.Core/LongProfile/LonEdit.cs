using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Longitudinales ▸ <i>Editar</i> y <i>Utilidades ▸ Mezclar</i> sobre un <c>.LON</c> (spec 064a, RF-1 a RF-3; §84). Las operaciones devuelven un documento nuevo
    /// con la cabecera <c>*</c> y los códigos enteros (D-5, D-6); el original no se toca.
    /// </summary>
    public static class LonEdit
    {
        /// <summary>Tolerancia de PK iguales (1 mm).</summary>
        public const double PkTolerance = 0.001;

        public static LonDocument Clone(LonDocument doc)
        {
            var res = new LonDocument { FileName = doc.FileName };
            res.HeaderLines.AddRange(doc.HeaderLines);
            foreach (var p in doc.Points) res.Points.Add(Copy(p));
            return res;
        }

        static LonPoint Copy(LonPoint p) { return new LonPoint { Pk = p.Pk, Elevation = p.Elevation, Comment = p.Comment }; }

        static void Require(LonDocument doc)
        {
            if (doc == null || doc.Points.Count == 0) throw new ArgumentException("El perfil no tiene vértices.");
        }

        /// <summary><i>Desplazar P.K.</i>: suma a todas las distancias lo necesario para que la primera sea <paramref name="newStartPk"/>.</summary>
        public static LonDocument ShiftPk(LonDocument doc, double newStartPk)
        {
            Require(doc);
            var res = Clone(doc);
            double d = newStartPk - doc.Points[0].Pk;
            foreach (var p in res.Points) p.Pk += d;
            return res;
        }

        /// <summary><i>Desplazar Cotas</i>: suma <paramref name="delta"/> a todas las cotas.</summary>
        public static LonDocument ShiftElevation(LonDocument doc, double delta)
        {
            Require(doc);
            var res = Clone(doc);
            foreach (var p in res.Points) p.Elevation += delta;
            return res;
        }

        /// <summary>
        /// <i>Invertir Perfil</i>: recorre el perfil al revés; la distancia nueva es primera + última − d (Lmax − d cuando empieza en 0, como el programa de referencia), en orden creciente.
        /// Sin los fallos de el programa de referencia: conserva el código entero y la cabecera no se convierte en vértices (D-6).
        /// </summary>
        public static LonDocument Invert(LonDocument doc)
        {
            Require(doc);
            var res = new LonDocument { FileName = doc.FileName };
            res.HeaderLines.AddRange(doc.HeaderLines);
            double a = doc.Points[0].Pk, b = doc.Points[doc.Points.Count - 1].Pk;
            for (int i = doc.Points.Count - 1; i >= 0; i--)
            {
                var p = Copy(doc.Points[i]);
                p.Pk = a + b - p.Pk;
                res.Points.Add(p);
            }
            return res;
        }

        /// <summary><i>Mezclar Longitudinales</i>: los vértices de los dos, ordenados por PK de forma estable (en un PK repetido, primero el del primer fichero), con la cabecera del primero.</summary>
        public static LonDocument Merge(LonDocument first, LonDocument second)
        {
            Require(first); Require(second);
            var res = new LonDocument { FileName = first.FileName };
            res.HeaderLines.AddRange(first.HeaderLines);
            res.Points.AddRange(first.Points.Select(Copy).Concat(second.Points.Select(Copy)).OrderBy(p => p.Pk).ToList());
            return res;
        }

        /// <summary>Ordena los vértices por PK (estable) si alguno decrece; devuelve si hubo que hacerlo.</summary>
        public static bool SortIfNeeded(LonDocument doc)
        {
            for (int i = 1; i < doc.Points.Count; i++)
                if (doc.Points[i].Pk < doc.Points[i - 1].Pk)
                {
                    var s = doc.Points.OrderBy(p => p.Pk).ToList();
                    doc.Points.Clear(); doc.Points.AddRange(s);
                    return true;
                }
            return false;
        }

        /// <summary>
        /// <i>Mezclar con Transversales</i>: en cada perfil del <c>.TRA</c>, la cota y el código de su vértice de eje (desplazamiento 0, o la cota interpolada en 0 sin
        /// código) sustituyen al vértice del <c>.LON</c> con el mismo PK o se insertan en su sitio, también fuera del tramo del <c>.LON</c> (P-1). El resto se queda.
        /// </summary>
        public static LonDocument MergeTra(LonDocument lon, TraDocument tra, List<string> warnings, out int replaced, out int added)
        {
            Require(lon);
            if (tra == null || tra.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
            replaced = 0; added = 0;
            var res = Clone(lon);
            foreach (var prof in tra.Profiles)
            {
                double z; string code;
                if (!AxisVertex(prof, out z, out code))
                {
                    if (warnings != null) warnings.Add("El perfil del PK " + prof.Pk.ToString("0.000", CultureInfo.InvariantCulture) + " no llega al eje; no se usa.");
                    continue;
                }
                int k = res.Points.FindIndex(p => Math.Abs(p.Pk - prof.Pk) <= PkTolerance);
                if (k >= 0) { res.Points[k].Elevation = z; res.Points[k].Comment = code; replaced++; continue; }
                int at = 0;
                while (at < res.Points.Count && res.Points[at].Pk < prof.Pk) at++;
                res.Points.Insert(at, new LonPoint { Pk = prof.Pk, Elevation = z, Comment = code });
                added++;
            }
            return res;
        }

        /// <summary>Cota y código del eje de un perfil transversal: el vértice de desplazamiento 0 (1 mm), o la cota interpolada en 0 sin código.</summary>
        public static bool AxisVertex(TraProfile prof, out double z, out string code)
        {
            z = double.NaN; code = null;
            foreach (var q in prof.Points)
                if (Math.Abs(q.Offset) <= PkTolerance) { z = q.Elevation; code = string.IsNullOrEmpty(q.Layer) ? null : q.Layer; return true; }
            z = SectionElevation(prof, 0);
            return !double.IsNaN(z);
        }

        /// <summary>Cota de un perfil transversal a un desplazamiento (lineal entre sus vértices); NaN fuera del perfil.</summary>
        public static double SectionElevation(TraProfile prof, double offset)
        {
            var pts = prof.Points;
            for (int i = 0; i < pts.Count; i++)
                if (Math.Abs(pts[i].Offset - offset) <= 1e-9) return pts[i].Elevation;
            for (int i = 1; i < pts.Count; i++)
            {
                double a = pts[i - 1].Offset, b = pts[i].Offset;
                if ((offset - a) * (offset - b) <= 0 && Math.Abs(b - a) > 1e-12)
                    return pts[i - 1].Elevation + (pts[i].Elevation - pts[i - 1].Elevation) * (offset - a) / (b - a);
            }
            return double.NaN;
        }

        /// <summary>
        /// Escribe el documento; si el fichero ya existe y <paramref name="backup"/> es verdadero deja antes una copia <c>.BAK</c> con el mismo nombre, como el programa de referencia.
        /// Devuelve la ruta de la copia o null.
        /// </summary>
        public static string Save(LonDocument doc, string path, bool backup)
        {
            string bak = null;
            if (backup && File.Exists(path))
            {
                bak = Path.ChangeExtension(path, ".BAK");
                File.Copy(path, bak, true);
            }
            LonFile.Write(doc, path, true);
            return bak;
        }
    }
}
