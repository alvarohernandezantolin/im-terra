using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Longitudinales ▸ Crear Perfil ▸ <i>Convertir de Transversales</i> y <i>Convertir un PK de Transversales</i> (spec 064a, RF-5 y RF-6; §84).
    /// Los dos copian la cabecera del <c>.TRA</c> (D-5).
    /// </summary>
    public static class LonFromTra
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static void Require(TraDocument tra)
        {
            if (tra == null || tra.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
        }

        /// <summary>
        /// Un vértice por perfil con la cota a la distancia a eje dada, interpolada entre los vértices del corte; sin código. Los PK en que la distancia cae
        /// fuera del corte se omiten con aviso (P-2).
        /// </summary>
        public static LonDocument AtOffset(TraDocument tra, double offset, List<string> warnings)
        {
            Require(tra);
            var res = new LonDocument();
            res.HeaderLines.AddRange(tra.HeaderLines);
            foreach (var prof in tra.Profiles.OrderBy(p => p.Pk))
            {
                double z = LonEdit.SectionElevation(prof, offset);
                if (double.IsNaN(z))
                {
                    if (warnings != null) warnings.Add("PK " + prof.Pk.ToString("0.000", Inv) + ": la distancia " + offset.ToString("0.000", Inv) + " cae fuera del corte; se omite.");
                    continue;
                }
                res.Points.Add(new LonPoint { Pk = prof.Pk, Elevation = z });
            }
            return res;
        }

        /// <summary>El corte del PK dado como perfil: distancia = desplazamiento − primer desplazamiento, con las cotas y códigos del corte.</summary>
        /// <exception cref="ArgumentException">El PK no está en el fichero (el mensaje lleva los que hay).</exception>
        public static LonDocument FromSection(TraDocument tra, double pk)
        {
            Require(tra);
            var prof = tra.Profiles.FirstOrDefault(p => Math.Abs(p.Pk - pk) <= LonEdit.PkTolerance);
            if (prof == null)
                throw new ArgumentException("No hay ningún perfil en el PK " + pk.ToString("0.000", Inv) + ". PK disponibles: "
                    + string.Join(", ", tra.Profiles.Select(p => p.Pk.ToString("0.000", Inv))) + ".");
            if (prof.Points.Count == 0) throw new ArgumentException("El perfil del PK " + pk.ToString("0.000", Inv) + " no tiene vértices.");
            var res = new LonDocument();
            res.HeaderLines.AddRange(tra.HeaderLines);
            double d0 = prof.Points[0].Offset;
            foreach (var q in prof.Points)
                res.Points.Add(new LonPoint { Pk = q.Offset - d0, Elevation = q.Elevation, Comment = string.IsNullOrEmpty(q.Layer) ? null : q.Layer });
            LonEdit.SortIfNeeded(res);
            return res;
        }
    }
}
