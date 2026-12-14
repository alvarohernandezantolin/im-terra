using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public static partial class VisibilityStudy
    {
        /// <summary>
        /// Las tres tablas del visor de el programa de referencia (RF-5): <i>General</i> (parámetros), <i>D.Parada</i> y <i>Visibilidad</i>, con sus columnas y decimales
        /// (§80.1). En una fila con D.Disponible vacía, Obstáculo y Despeje también van vacíos.
        /// </summary>
        public static List<ListingTable> ToTables(VisibilityReport rep)
        {
            var r = rep.Request ?? new VisibilityRequest();
            var gen = new ListingTable("General");
            gen.Columns.Add(new ListingColumn("Parámetro"));
            gen.Columns.Add(new ListingColumn("Valor"));
            gen.AddRow("Nombre Eje", string.IsNullOrEmpty(rep.AxisName) ? "" : rep.AxisName + ".EJE");
            gen.AddRow("Velocidad (Km/h)", r.Speed.ToString("0.###", Inv));
            gen.AddRow("PK Inicial", rep.PkStart.ToString("0.000", Inv));
            gen.AddRow("PK Final", rep.PkEnd.ToString("0.000", Inv));
            gen.AddRow("Intervalo", r.Interval.ToString("0.000", Inv));
            gen.AddRow("Desplazamiento", r.Offset.ToString("0.000", Inv));
            gen.AddRow("Altura Observador", r.EyeHeight.ToString("0.000", Inv));
            gen.AddRow("Altura Obstáculo", r.TargetHeight.ToString("0.000", Inv));
            gen.AddRow("Sentido", r.Reverse ? "Inverso" : "Directo");

            var stop = new ListingTable("D.Parada");
            stop.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            stop.Columns.Add(new ListingColumn("Radio", ListingAlign.Right, 3));
            stop.Columns.Add(new ListingColumn("Inclinación(%)", ListingAlign.Right, 6));
            stop.Columns.Add(new ListingColumn("Kv", ListingAlign.Right, 3));
            stop.Columns.Add(new ListingColumn("Fl", ListingAlign.Right, 3));
            stop.Columns.Add(new ListingColumn("Velocidad", ListingAlign.Right, 0));
            stop.Columns.Add(new ListingColumn("Dist.Parada", ListingAlign.Right, 3));
            foreach (var s in rep.Stop) stop.AddRow(s.Pk, s.Radius, s.SlopePercent, s.Kv, s.Fl, s.Speed, s.Distance);

            var vis = new ListingTable("Visibilidad");
            vis.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            vis.Columns.Add(new ListingColumn("D.Disponible", ListingAlign.Right, 3));
            vis.Columns.Add(new ListingColumn("D.Necesaria", ListingAlign.Right, 3));
            vis.Columns.Add(new ListingColumn("Obstáculo"));
            vis.Columns.Add(new ListingColumn("Despeje", ListingAlign.Right, 3));
            vis.Columns.Add(new ListingColumn("Velocidad", ListingAlign.Right, 3));
            foreach (var v in rep.Visibility) vis.AddRow(v.Pk, v.Available, v.Required, v.Obstacle, v.Clearance, v.Speed);
            return new List<ListingTable> { gen, stop, vis };
        }
    }
}
