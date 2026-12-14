using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;

namespace IMTerra.UI
{
    /// <summary>
    /// Ajustes del «Editor de transversales» (spec 037b, RF-16; <c>Funciones_probadas.md</c> §48.3: pestañas CAD y Editor de Ajustes del Cross Sections Editor).
    /// Se muestran con vista previa y se guardan en la sección <c>RevisorPerfiles</c> de <c>%APPDATA%\IMTerra\config.xml</c>.
    /// </summary>
    public class ProfileEditorSettings
    {
        [Category("1. Editor"), DisplayName("Zoom automático"), Description("Al cambiar de P.K. ajusta el zoom a los vértices del corte.")]
        public bool AutoZoom { get; set; } = true;

        [Category("1. Editor"), DisplayName("Solo PKs comunes"), Description("Previsualizar solo los cortes cuyo P.K. está en todos los ficheros cargados (con un solo fichero no tiene efecto).")]
        public bool OnlyCommonPks { get; set; } = true;

        [Category("1. Editor"), DisplayName("Dibujo único"), Description("Dibujar solo el corte actual, sin los cortes anteriores y posteriores.")]
        public bool SingleDrawing { get; set; } = false;

        [Category("2. Cortes previsualizados"), DisplayName("Cortes anteriores (0 a 3)"), Description("Cortes anteriores que se dibujan junto al actual: 1, 2 y 3 atrás en rojo, amarillo y verde.")]
        [Limits(0, 3)]
        public int PreviousCuts { get; set; } = 0;

        [Category("2. Cortes previsualizados"), DisplayName("Cortes posteriores (0 a 3)"), Description("Cortes posteriores que se dibujan junto al actual: 1, 2 y 3 adelante en azul, magenta y blanco.")]
        [Limits(0, 3)]
        public int NextCuts { get; set; } = 0;

        [Category("3. Colores y marcas"), DisplayName("Color del cursor (RRGGBB)"), Description("Color en hexadecimal de la cruz del cursor.")]
        public string CursorColor { get; set; } = "00FF00";

        [Category("3. Colores y marcas"), DisplayName("Color de los puntos calientes (RRGGBB)"), Description("Color en hexadecimal de los vértices.")]
        public string HotPointColor { get; set; } = "00FFFF";

        [Category("3. Colores y marcas"), DisplayName("Color de la referencia a entidades (RRGGBB)"), Description("Color en hexadecimal de la marca del imán (vértice o punto medio).")]
        public string SnapColor { get; set; } = "00FF00";

        [Category("3. Colores y marcas"), DisplayName("Color de la selección (RRGGBB)"), Description("Color en hexadecimal de los vértices y la ventana seleccionados.")]
        public string SelectionColor { get; set; } = "FFFF00";

        [Category("3. Colores y marcas"), DisplayName("Escala de las marcas"), Description("Tamaño de los vértices, del cursor y del imán (1,00 = normal).")]
        [Limits(0.2, 5)]
        public double MarkScale { get; set; } = 1.0;

        /// <summary>Color a partir de «RRGGBB» (con o sin «#»); si no es válido, el color de reserva.</summary>
        public static Color ToColor(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            string h = hex.Trim().TrimStart('#');
            int v;
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return fallback;
            return Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255);
        }

        public Color Cursor { get { return ToColor(CursorColor, Color.Lime); } }
        public Color HotPoint { get { return ToColor(HotPointColor, Color.Cyan); } }
        public Color Snap { get { return ToColor(SnapColor, Color.Lime); } }
        public Color Selection { get { return ToColor(SelectionColor, Color.Yellow); } }
    }
}
