using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones del listado de un perfil longitudinal.</summary>
    public sealed class ProfileListingOptions
    {
        /// <summary>Añade la distancia acumulada desde el primer punto.</summary>
        public bool Distance;
        /// <summary>Añade el desnivel del tramo que empieza en cada fila.</summary>
        public bool Drop;
        /// <summary>Pendiente en porcentaje (si no, en tanto por uno, como el programa de referencia).</summary>
        public bool SlopePercent;
        /// <summary>Decimales de P.K., cota, parcial, distancia y desnivel.</summary>
        public int Decimals = 3;
        /// <summary>Decimales de la pendiente (por defecto 6 en tanto por uno y 4 en porcentaje).</summary>
        public int SlopeDecimals = -1;
    }

    /// <summary>
    /// Listado de un perfil longitudinal (spec 009, RF-2 y RF-3), con las columnas del listado de el programa de referencia (P.K., Cota, Parcial,
    /// Pendiente y Código, todas a la derecha) y, si se piden, Distancia y Desnivel. El <b>parcial</b>, el <b>desnivel</b> y la
    /// <b>pendiente</b> de cada fila son los del tramo que <b>empieza</b> en ella (observado en el programa de referencia) y quedan vacíos en la
    /// última fila; la pendiente va en tanto por uno con 6 decimales (o en porcentaje). Una cota fuera de superficie (NaN) deja
    /// vacía su celda y las del tramo que depende de ella.
    /// </summary>
    public static class ProfileListing
    {
        const string Title = "LISTADO DE PERFILES LONGITUDINALES";

        public static ListingTable FromLon(LonDocument doc, ProfileListingOptions o = null)
        {
            var pk = new List<double>(); var z = new List<double>(); var code = new List<string>();
            foreach (var p in doc.Points) { pk.Add(p.Pk); z.Add(p.Elevation); code.Add(p.Comment ?? ""); }
            return Build(pk, z, code, o ?? new ProfileListingOptions());
        }

        /// <summary>Perfil calculado por IM-Terra: <see cref="ProfilePoint.Dist"/> es la distancia al origen del eje y <paramref name="startPk"/> el P.K. inicial.</summary>
        public static ListingTable FromProfile(IList<ProfilePoint> points, double startPk, ProfileListingOptions o = null)
        {
            var pk = new List<double>(); var z = new List<double>(); var code = new List<string>();
            foreach (var p in points) { pk.Add(startPk + p.Dist); z.Add(p.Z); code.Add(""); }
            return Build(pk, z, code, o ?? new ProfileListingOptions());
        }

        static ListingTable Build(IList<double> pk, IList<double> z, IList<string> code, ProfileListingOptions o)
        {
            int d = o.Decimals;
            int sd = o.SlopeDecimals >= 0 ? o.SlopeDecimals : (o.SlopePercent ? 4 : 6);
            var t = new ListingTable(Title);
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, d));
            if (o.Distance) t.Columns.Add(new ListingColumn("Distancia", ListingAlign.Right, d));
            t.Columns.Add(new ListingColumn("Cota", ListingAlign.Right, d));
            t.Columns.Add(new ListingColumn("Parcial", ListingAlign.Right, d));
            if (o.Drop) t.Columns.Add(new ListingColumn("Desnivel", ListingAlign.Right, d));
            t.Columns.Add(new ListingColumn("Pendiente", ListingAlign.Right, sd));
            t.Columns.Add(new ListingColumn("Código", ListingAlign.Right));

            for (int i = 0; i < pk.Count; i++)
            {
                object parcial = null, drop = null, slope = null;
                if (i + 1 < pk.Count)
                {
                    double dp = pk[i + 1] - pk[i];
                    parcial = dp;
                    double dz = z[i + 1] - z[i];
                    if (!double.IsNaN(dz) && !double.IsInfinity(dz))
                    {
                        drop = dz;
                        if (Math.Abs(dp) > 1e-12) slope = (o.SlopePercent ? 100.0 : 1.0) * dz / dp;
                        else if (Math.Abs(dz) < 1e-12) slope = 0.0;
                    }
                }
                var row = new List<object> { pk[i] };
                if (o.Distance) row.Add(pk[i] - pk[0]);
                row.Add(z[i]);
                row.Add(parcial);
                if (o.Drop) row.Add(drop);
                row.Add(slope);
                row.Add(code[i]);
                t.Rows.Add(row.ToArray());
            }
            return t;
        }
    }
}
