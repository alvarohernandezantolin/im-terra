using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Informe de una transformación por puntos, en texto y en HTML (spec 024, RF-5).</summary>
    public static class TransformReport
    {
        static string F(double v, int d = 4) { return double.IsNaN(v) ? "-" : v.ToString("0." + new string('0', d), CultureInfo.InvariantCulture); }

        sealed class Row { public string Label, Value, Dev; }

        static System.Collections.Generic.List<Row> ParameterRows(LocalTransform t)
        {
            var names = LocalTransform.ParameterNames(t.Method);
            var rows = new System.Collections.Generic.List<Row>();
            int free = LocalTransform.FreeCount(t.Method);
            for (int i = 0; i < names.Length; i++)
            {
                bool angle = names[i] == "Rotation" || names[i] == "RX" || names[i] == "RY" || names[i] == "RZ";
                string v = angle ? AngleFormat.ToDms(t.P[i]) : F(t.P[i], Math.Abs(t.P[i]) < 1e-3 && i >= 6 ? 10 : (names[i] == "Scale" ? 8 : 4));
                string d = i < free && t.Redundancy > 0 ? (angle ? AngleFormat.ToDms(t.StdDev[i], 2) : F(t.StdDev[i], 6)) : "";
                rows.Add(new Row { Label = names[i], Value = v, Dev = d });
            }
            return rows;
        }

        public static string ToText(LocalTransform t, string title = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("DATOS DE TRANSFORMACIÓN");
            if (!string.IsNullOrEmpty(title)) sb.AppendLine("Fichero: " + title);
            sb.AppendLine("Tipo: " + LocalTransform.DisplayName(t.Method));
            sb.AppendLine("Fecha: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
            sb.AppendLine();
            sb.AppendLine("PARÁMETROS");
            foreach (var r in ParameterRows(t)) sb.AppendLine("  " + r.Label.PadRight(10) + r.Value + (r.Dev.Length > 0 ? "  ± " + r.Dev : ""));
            if (t.Method == TransformMethod.Helmert3D)
            {
                var m = LocalTransform.RotationMatrix(t.P[3], t.P[4], t.P[5]);
                sb.AppendLine("  Matriz de rotación:");
                for (int i = 0; i < 3; i++) sb.AppendLine("    " + F(m[i, 0], 9) + "  " + F(m[i, 1], 9) + "  " + F(m[i, 2], 9));
            }
            sb.AppendLine();
            sb.AppendLine("ESTADÍSTICOS");
            sb.AppendLine("  Error cuadrático medio H: " + F(t.MseH) + (t.UsesZ ? "   V: " + F(t.MseV) + "   3D: " + F(t.Mse3D) : ""));
            sb.AppendLine("  Redundancia: " + t.Redundancy);
            sb.AppendLine("  Residuo máximo X: " + F(t.MaxResX) + " (punto " + t.MaxResXName + ")   Y: " + F(t.MaxResY) + " (punto " + t.MaxResYName + ")" + (t.UsesZ ? "   Z: " + F(t.MaxResZ) + " (punto " + t.MaxResZName + ")" : ""));
            sb.AppendLine();
            sb.AppendLine("PUNTOS DE CONTROL");
            sb.AppendLine("  Punto".PadRight(12) + "Usado  Ctrl   X origen       Y origen       Z origen     X destino      Y destino      Z destino    Res X      Res Y      Res Z");
            foreach (var p in t.Pairs)
                sb.AppendLine("  " + (p.Name ?? "").PadRight(10) + (p.Used ? "Sí     " : "No     ") + (p.Control == ControlUse.Full ? "3D    " : p.Control == ControlUse.Horizontal ? "H     " : "V     ")
                    + F(p.Source.X, 3).PadLeft(13) + " " + F(p.Source.Y, 3).PadLeft(13) + " " + F(p.Source.Z, 3).PadLeft(9) + " " + F(p.Target.X, 3).PadLeft(13) + " " + F(p.Target.Y, 3).PadLeft(13) + " " + F(p.Target.Z, 3).PadLeft(9)
                    + " " + F(p.ResX).PadLeft(9) + " " + F(p.ResY).PadLeft(9) + " " + F(p.ResZ).PadLeft(9));
            return sb.ToString();
        }

        static string E(string s) { return WebUtility.HtmlEncode(s ?? ""); }

        public static string ToHtml(LocalTransform t, string title = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>Datos de transformación</title>");
            sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:24px}table{border-collapse:collapse}td,th{border:1px solid #bbb;padding:3px 8px;text-align:right}th{background:#eee}td.l{text-align:left}</style></head><body>");
            sb.AppendLine("<h1>Datos de transformación</h1>");
            if (!string.IsNullOrEmpty(title)) sb.AppendLine("<p><b>Fichero:</b> " + E(title) + "</p>");
            sb.AppendLine("<p><b>Tipo:</b> " + E(LocalTransform.DisplayName(t.Method)) + " · <b>Fecha:</b> " + DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + "</p>");
            sb.AppendLine("<h2>Parámetros</h2><table><tr><th>Parámetro</th><th>Valor</th><th>± Desviación</th></tr>");
            foreach (var r in ParameterRows(t)) sb.AppendLine("<tr><td class=\"l\">" + E(r.Label) + "</td><td>" + E(r.Value) + "</td><td>" + E(r.Dev) + "</td></tr>");
            sb.AppendLine("</table>");
            if (t.Method == TransformMethod.Helmert3D)
            {
                var m = LocalTransform.RotationMatrix(t.P[3], t.P[4], t.P[5]);
                sb.AppendLine("<h3>Matriz de rotación</h3><table>");
                for (int i = 0; i < 3; i++) sb.AppendLine("<tr><td>" + F(m[i, 0], 9) + "</td><td>" + F(m[i, 1], 9) + "</td><td>" + F(m[i, 2], 9) + "</td></tr>");
                sb.AppendLine("</table>");
            }
            sb.AppendLine("<h2>Estadísticos</h2><ul>");
            sb.AppendLine("<li>Error cuadrático medio H: " + F(t.MseH) + (t.UsesZ ? " · V: " + F(t.MseV) + " · 3D: " + F(t.Mse3D) : "") + "</li>");
            sb.AppendLine("<li>Redundancia: " + t.Redundancy + "</li>");
            sb.AppendLine("<li>Residuo máximo X: " + F(t.MaxResX) + " (punto " + E(t.MaxResXName) + "), Y: " + F(t.MaxResY) + " (punto " + E(t.MaxResYName) + ")" + (t.UsesZ ? ", Z: " + F(t.MaxResZ) + " (punto " + E(t.MaxResZName) + ")" : "") + "</li></ul>");
            sb.AppendLine("<h2>Puntos de control</h2><table><tr><th>Punto</th><th>Usado</th><th>Control</th><th>X origen</th><th>Y origen</th><th>Z origen</th><th>X destino</th><th>Y destino</th><th>Z destino</th><th>Res X</th><th>Res Y</th><th>Res Z</th></tr>");
            foreach (var p in t.Pairs)
                sb.AppendLine("<tr><td class=\"l\">" + E(p.Name) + "</td><td>" + (p.Used ? "Sí" : "No") + "</td><td>" + (p.Control == ControlUse.Full ? "3D" : p.Control == ControlUse.Horizontal ? "H" : "V") + "</td><td>" + F(p.Source.X, 3) + "</td><td>" + F(p.Source.Y, 3) + "</td><td>" + F(p.Source.Z, 3) + "</td><td>" + F(p.Target.X, 3) + "</td><td>" + F(p.Target.Y, 3) + "</td><td>" + F(p.Target.Z, 3) + "</td><td>" + F(p.ResX) + "</td><td>" + F(p.ResY) + "</td><td>" + F(p.ResZ) + "</td></tr>");
            sb.AppendLine("</table></body></html>");
            return sb.ToString();
        }
    }
}
