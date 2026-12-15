using System;
using System.Collections.Generic;
using System.Drawing;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        /// <summary>
        /// Listados (spec 009): muestra, con el mismo código que escribe el listado de texto, un listado de puntos con los campos
        /// y los decimales elegidos y otro de perfil con las columnas elegidas, y la ficha de la tabla en el dibujo.
        /// </summary>
        static void ListingPreview(Graphics g, Rectangle r, ListingOptions o)
        {
            Prepare(g, r);
            var pts = new List<PointRecord>
            {
                new PointRecord { Name = "2", X = 257.836, Y = 264.781, Z = 46.57, Code = "" },
                new PointRecord { Name = "3", X = 258.914, Y = 274.491, Z = 46.76, Code = "ALB" },
                new PointRecord { Name = "16", X = 287.658, Y = 346.885, Z = 51.14, Code = "ALB I" },
            };
            var fields = PointFormat.ParseFields(o.PointFields);
            if (fields.Count == 0) fields = PointFormat.ParseFields("NXYZC");
            var pl = PointListing.Build(pts, fields, Math.Max(0, Math.Min(8, o.DecimalsXY)), Math.Max(0, Math.Min(8, o.DecimalsZ)));

            var lon = new LonDocument();
            lon.Points.Add(new LonPoint { Pk = 0, Elevation = 45.432, Comment = "Punto Singular,REF" });
            lon.Points.Add(new LonPoint { Pk = 2.052, Elevation = 45.487, Comment = RefProgram.Code });
            lon.Points.Add(new LonPoint { Pk = 14.473, Elevation = 45.818, Comment = RefProgram.Code });
            var prof = ProfileListing.FromLon(lon, new ProfileListingOptions
            {
                Distance = o.ProfileDistance, Drop = o.ProfileDrop, SlopePercent = o.SlopePercent, Decimals = Math.Max(0, Math.Min(8, o.DecimalsXY))
            });

            float y = r.Top + 8;
            using (var f = new Font("Consolas", 8f))
            using (var b = new SolidBrush(Color.FromArgb(215, 222, 230)))
            using (var head = new Font("Segoe UI", 8f, FontStyle.Bold))
            using (var hb = new SolidBrush(Color.FromArgb(130, 190, 235)))
            {
                foreach (var t in new[] { pl, prof })
                {
                    g.DrawString(t == pl ? "Listado de puntos" : "Listado de perfil longitudinal", head, hb, r.Left + 8, y);
                    y += 16;
                    foreach (var line in ListingText.Render(t, o.DecimalComma).Split(new[] { "\r\n" }, StringSplitOptions.None))
                    {
                        if (line.Length == 0) continue;
                        g.DrawString(line, f, b, r.Left + 8, y);
                        y += 12;
                    }
                    y += 8;
                }
            }
            string dest = o.Destination == ListingDestination.Tabla
                ? string.Format("Tabla en el dibujo: capa {0}, texto {1} m, {2}.", o.Layer, o.TextHeight.ToString("0.##"), o.LinesPerTable > 0 ? "tablas de " + o.LinesPerTable + " líneas" : "una sola tabla")
                : o.Destination == ListingDestination.Csv
                    ? "CSV: separador " + o.CsvSeparator + (o.CsvHeader ? ", con cabecera" : ", sin cabecera") + ", UTF-8 con BOM."
                    : o.Destination == ListingDestination.Texto ? "Listado de texto como el de el programa de referencia (UTF-8, CRLF)." : "Ventana de listado (sólo lectura).";
            Note(g, r, dest);
        }
    }
}
