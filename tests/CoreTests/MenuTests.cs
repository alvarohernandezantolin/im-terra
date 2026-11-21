using System;
using System.Linq;
using System.Text.RegularExpressions;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Spec 033, RF-2: la tabla única de la cinta y el menú (mismo orden y recuento que la cinta de la 015).</summary>
        static void TestCommandTable()
        {
            var p = CommandTable.Panels;
            string[] titles = { "Puntos", "Superficies", "Curvado", "Perfiles", "Volúmenes", "Viales", "Infraestructuras", "Imágenes", "Presentación", "Ayuda" };
            int[] counts = { 6, 9, 4, 2, 1, 3, 2, 6, 3, 2 };
            int[] large = { 3, 3, 4, 2, 1, 3, 2, 2, 2, 1 };
            Check(p.Count == titles.Length, "paneles: " + p.Count + " (esperados " + titles.Length + ")");
            for (int i = 0; i < Math.Min(p.Count, titles.Length); i++)
            {
                Check(p[i].Title == titles[i], "panel " + i + ": «" + p[i].Title + "» (esperado «" + titles[i] + "»)");
                Check(p[i].Buttons.Count == counts[i], "botones de " + titles[i] + ": " + p[i].Buttons.Count + " (esperados " + counts[i] + ")");
                Check(p[i].Large == large[i], "botones grandes de " + titles[i] + ": " + p[i].Large + " (esperados " + large[i] + ")");
                Check(p[i].Large >= 1 && p[i].Large <= p[i].Buttons.Count, "grandes dentro del rango en " + titles[i]);
            }
            var all = p.SelectMany(x => x.Buttons).ToList();
            Check(all.Count == 38, "total de botones: " + all.Count + " (esperados 38)");
            Check(all.Select(b => b.Cmd).Distinct(StringComparer.OrdinalIgnoreCase).Count() == all.Count, "comandos repetidos en la tabla");
            foreach (var b in all)
            {
                Check(b.Cmd != null && Regex.IsMatch(b.Cmd, "^IT[A-Z]+$"), "comando no válido: " + b.Cmd);
                Check(!string.IsNullOrWhiteSpace(b.Text), "texto vacío en " + b.Cmd);
                Check(!string.IsNullOrWhiteSpace(b.Tip), "ayuda vacía en " + b.Cmd);
                Check(b.Glyph > 0, "glifo sin definir en " + b.Cmd);
                Check(b.Text != null && b.Text.IndexOf('&') < 0, "el texto no puede llevar «&» (es tecla de acceso en el menú): " + b.Text);
            }
        }
    }
}
