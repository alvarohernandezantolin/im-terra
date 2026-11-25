using System;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Listados de un <c>.TRA</c> (spec 034a, RF-7; [REF §3.32]): todos los cortes con <b>P.K., Cota Eje y Vértices</b> y los vértices de un PK con
    /// <b>P.K., Distancia, Cota y Código</b> (columnas de los diálogos <c>listatra</c> y <c>listtran</c>), con la tabla de la 009.
    /// </summary>
    public static class CrossListing
    {
        /// <summary>Un perfil por fila. La cota de eje es la del vértice a menos de 1 mm del eje; vacía si no hay.</summary>
        public static ListingTable ByPk(TraDocument doc)
        {
            if (doc == null) throw new ArgumentNullException("doc");
            var t = new ListingTable("LISTADO DE PERFILES TRANSVERSALES");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Eje", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Vértices", ListingAlign.Right, 0));
            foreach (var p in doc.Profiles)
            {
                var axis = p.Points.FirstOrDefault(v => Math.Abs(v.Offset) < CrossGenerate.AxisTolerance);
                t.AddRow(p.Pk, axis == null ? (object)null : axis.Elevation, p.Points.Count);
            }
            return t;
        }

        /// <summary>
        /// Un corte esviado por fila: <b>P.K. y Esviaje</b> (grados centesimales), tres decimales, como el «Listado de Transversales con Esviaje»
        /// de el programa de referencia (spec 037a, RF-6; §48.2).
        /// </summary>
        public static ListingTable Skews(TraDocument doc)
        {
            if (doc == null) throw new ArgumentNullException("doc");
            var t = new ListingTable("LISTADO DE TRANSVERSALES CON ESVIAJE");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Esviaje", ListingAlign.Right, 3));
            foreach (var p in doc.Profiles) t.AddRow(p.Pk, p.Skew);
            return t;
        }

        /// <summary>Los vértices del perfil de un PK (tolerancia 1 mm).</summary>
        /// <exception cref="InvalidOperationException">El PK no está definido en el fichero.</exception>
        public static ListingTable Vertices(TraDocument doc, double pk)
        {
            if (doc == null) throw new ArgumentNullException("doc");
            var p = doc.Profiles.FirstOrDefault(q => Math.Abs(q.Pk - pk) <= 1e-3);
            if (p == null) throw new InvalidOperationException("El PK " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " no está definido.");
            var t = new ListingTable("VÉRTICES DEL PERFIL P.K. " + p.Pk.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Distancia", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Código"));
            foreach (var v in p.Points) t.AddRow(p.Pk, v.Offset, v.Elevation, v.Layer ?? "");
            return t;
        }
    }
}
