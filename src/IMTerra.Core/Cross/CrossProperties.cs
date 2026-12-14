using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Transversales ▸ <i>Propiedades</i> (spec 063b, RF-3; §83): de un <c>.TRA</c>, PK inicial y final, número de cortes, cotas mínima y máxima de todos los
    /// vértices y «cota media» = (mínima + máxima)/2, como el programa de referencia, y el eje y la superficie de su cabecera. el programa de referencia deja fuera el último perfil al buscar la
    /// mínima y la máxima (con Solera8.TRA da 1234,342 en lugar de 1234,372); aquí se usan todos (diferencia declarada).
    /// </summary>
    public sealed class CrossProperties
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string TraPath = "", EjePath = "", SurfacePath = "";
        public double PkStart = double.NaN, PkEnd = double.NaN, ZMin = double.NaN, ZMax = double.NaN, ZMean = double.NaN;
        public int Count, Points;

        public static CrossProperties Of(TraDocument doc)
        {
            var p = new CrossProperties { TraPath = doc.FileName ?? "", EjePath = doc.EjePath ?? "", SurfacePath = doc.SurfacePath ?? "", Count = doc.Profiles.Count };
            if (doc.Profiles.Count > 0) { p.PkStart = doc.Profiles.Min(x => x.Pk); p.PkEnd = doc.Profiles.Max(x => x.Pk); }
            var z = doc.Profiles.SelectMany(x => x.Points).Select(q => q.Elevation).ToList();
            p.Points = z.Count;
            if (z.Count > 0) { p.ZMin = z.Min(); p.ZMax = z.Max(); p.ZMean = (p.ZMin + p.ZMax) / 2; }
            return p;
        }

        static string F(double v) { return double.IsNaN(v) ? "-" : v.ToString("0.000", Inv); }

        /// <summary>Filas «dato; valor» del cuadro.</summary>
        public List<string[]> Rows()
        {
            return new List<string[]>
            {
                new[] { "Fichero de Transversal", TraPath }, new[] { "Fichero de Eje", EjePath.Length == 0 ? "-" : EjePath }, new[] { "Fichero de Superficie", SurfacePath.Length == 0 ? "-" : SurfacePath },
                new[] { "P.K. inicial", F(PkStart) }, new[] { "P.K. final", F(PkEnd) }, new[] { "Número de cortes", Count.ToString(Inv) },
                new[] { "Cota mínima", F(ZMin) }, new[] { "Cota máxima", F(ZMax) }, new[] { "Cota media", F(ZMean) }
            };
        }
    }
}
