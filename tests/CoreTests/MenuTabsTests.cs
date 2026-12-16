using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>
        /// Spec 065, RF-1 y RF-10: los paneles de la tabla única repartidos en siete pestañas por tema (D-1, corregido por D-5). Cada panel en una sola
        /// pestaña, ninguno fuera, sin <c>Id</c> ni títulos repetidos y, dentro de cada pestaña, en el orden de la tabla.
        /// </summary>
        static void TestCommandTabs()
        {
            var tabs = CommandTable.Tabs;
            var panels = CommandTable.Panels;

            // El reparto de D-1 corregido por D-5 (spec 065): Id, título y paneles de cada pestaña, en este orden
            var expected = new[]
            {
                Tuple.Create("ITCP_TAB", "IM-Terra", new[] { "Puntos", "Edición de puntos", "Transformaciones", "Bases", "Replanteo", "Imágenes", "Ayuda" }),
                Tuple.Create("ITCP_TAB_SUP", "IM-Terra Superficies", new[] { "Superficies", "Líneas de rotura", "Curvado", "Superficies del trabajo", "Mapas", "Mallas", "Curvas" }),
                Tuple.Create("ITCP_TAB_ALIN", "IM-Terra Alineaciones y rasantes", new[] { "Alineaciones", "Dibujar alineaciones", "Editar alineaciones", "Rasantes", "Peraltes" }),
                Tuple.Create("ITCP_TAB_EJES", "IM-Terra Ejes", new[] { "Ejes", "Crear y editar ejes", "Acotar y rotular ejes", "Utilidades de ejes" }),
                Tuple.Create("ITCP_TAB_SEC", "IM-Terra Secciones", new[] { "Secciones", "Segmentos", "Transversales", "Viales", "Infraestructuras" }),
                Tuple.Create("ITCP_TAB_VOL", "IM-Terra Perfiles y volúmenes", new[] { "Perfiles", "Volúmenes", "Diagrama de masas", "Movimientos de tierras" }),
                Tuple.Create("ITCP_TAB_HOJAS", "IM-Terra Hojas", new[] { "Hojas", "Utilidades", "Presentación" }),
            };

            Check(tabs.Count == expected.Length, "pestañas: " + tabs.Count + " (esperadas " + expected.Length + ")");
            for (int i = 0; i < Math.Min(tabs.Count, expected.Length); i++)
            {
                var t = tabs[i];
                Check(t.Id == expected[i].Item1, "pestaña " + i + ": Id «" + t.Id + "» (esperado «" + expected[i].Item1 + "»)");
                Check(t.Title == expected[i].Item2, "pestaña " + i + ": título «" + t.Title + "» (esperado «" + expected[i].Item2 + "»)");
                var got = (t.Panels ?? new CommandPanel[0]).Select(p => p.Title).ToArray();
                Check(got.SequenceEqual(expected[i].Item3), "paneles de «" + t.Title + "»: " + string.Join(", ", got) + " (esperados " + string.Join(", ", expected[i].Item3) + ")");
            }

            // Ids y títulos únicos, con el prefijo heredado
            Check(tabs.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == tabs.Count, "Id de pestaña repetidos");
            Check(tabs.Select(t => t.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count() == tabs.Count, "títulos de pestaña repetidos");
            foreach (var t in tabs)
            {
                Check(t.Id != null && t.Id.StartsWith("ITCP_TAB", StringComparison.Ordinal), "Id sin el prefijo ITCP_TAB: " + t.Id);
                Check(t.Panels != null && t.Panels.Count > 0, "pestaña sin paneles: " + t.Title);
            }

            // Cada panel de la tabla en una y solo una pestaña (los mismos objetos, no copias); ninguno fuera
            var seen = new Dictionary<CommandPanel, string>();
            foreach (var t in tabs)
                foreach (var p in t.Panels ?? new CommandPanel[0])
                {
                    Check(panels.Contains(p), "«" + p.Title + "» de la pestaña «" + t.Title + "» no es un panel de la tabla");
                    if (seen.ContainsKey(p)) Check(false, "«" + p.Title + "» está en dos pestañas: «" + seen[p] + "» y «" + t.Title + "»");
                    else seen[p] = t.Title;
                }
            foreach (var p in panels)
                Check(seen.ContainsKey(p), "el panel «" + p.Title + "» no está en ninguna pestaña");

            // Dentro de cada pestaña, el orden de la tabla
            foreach (var t in tabs)
            {
                var idx = (t.Panels ?? new CommandPanel[0]).Select(p => IndexOf(panels, p)).ToList();
                for (int k = 1; k < idx.Count; k++)
                    Check(idx[k] > idx[k - 1], "en «" + t.Title + "» los paneles no siguen el orden de la tabla");
            }

            // La tabla no cambia (RF-10): sigue habiendo 35 paneles y 348 botones (347 + ITMENU, T5.3)
            Check(panels.Count == 35, "paneles de la tabla: " + panels.Count + " (esperados 35)");
            Check(panels.Sum(p => p.Buttons.Count) == 348, "botones de la tabla: " + panels.Sum(p => p.Buttons.Count) + " (esperados 348)");
        }

        static int IndexOf(IReadOnlyList<CommandPanel> list, CommandPanel p)
        {
            for (int i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], p)) return i;
            return -1;
        }
    }
}
