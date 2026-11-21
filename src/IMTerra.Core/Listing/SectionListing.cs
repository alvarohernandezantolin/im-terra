using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Listado de perfiles transversales (spec 009, RF-4): por sección, superficie y punto, <b>PK, Superficie, Desplazamiento,
    /// X, Y y Z</b> (los campos del CSV que ya escribe <c>ITPERTRANS</c>; el listado de el programa de referencia no se ha observado).
    /// El PK se escribe como en ese CSV (<c>0+100.00</c>) y la cota fuera de superficie queda vacía.
    /// </summary>
    public static class SectionListing
    {
        public static ListingTable FromSections(IList<CrossSection> sections, IList<string> surfaceNames, double startPk)
        {
            var t = new ListingTable("LISTADO DE PERFILES TRANSVERSALES");
            t.Columns.Add(new ListingColumn("PK", ListingAlign.Right));
            t.Columns.Add(new ListingColumn("Superficie"));
            t.Columns.Add(new ListingColumn("Desplazamiento", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Y", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Z", ListingAlign.Right, 3));
            foreach (var cs in sections)
            {
                string pk = GeomUtil.FormatPk(startPk + cs.Station);
                for (int k = 0; k < cs.Terrains.Count; k++)
                    foreach (var p in cs.Terrains[k])
                        t.Rows.Add(new object[] { pk, k < surfaceNames.Count ? surfaceNames[k] : "", p.Dist, p.X, p.Y, p.Z });
            }
            return t;
        }
    }
}
