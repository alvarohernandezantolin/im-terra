using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de los mapas del terreno (spec 023). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista
    // previa (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.TerrainMaps (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SalidaMapa { [Description("Caras 3D")] Caras3D, [Description("Imagen georreferenciada")] Imagen }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum DireccionPendiente
    {
        [Description("Pendiente máxima")] Maxima,
        [Description("Norte-Sur")] NorteSur, [Description("Sur-Norte")] SurNorte,
        [Description("Este-Oeste")] EsteOeste, [Description("Oeste-Este")] OesteEste,
        [Description("Designar (dos puntos)")] Designar
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenObservadores { [Description("Designar puntos")] Designar, [Description("Puntos de una capa")] Capa }

    /// <summary>Opciones comunes a los mapas que se dibujan por capa (alturas, pendientes y orientaciones).</summary>
    public class MapOptionsBase
    {
        [Category("1. Salida"), DisplayName("Salida"), Description("Caras 3D (una entidad por celda o triángulo, en una capa) o una imagen georreferenciada (TIFF con fichero de mundo, insertada con la función de imágenes).")]
        public SalidaMapa Output { get; set; } = SalidaMapa.Caras3D;

        [Category("1. Salida"), DisplayName("Capa"), Description("Capa de las caras 3D o de la imagen.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "MAPA";

        [Category("1. Salida"), DisplayName("Limpiar la capa antes"), Description("Borra lo que hubiera en la capa del mapa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = true;

        [Category("1. Salida"), DisplayName("Aislar la capa"), Description("Apaga el resto de capas para ver solo el mapa. Se recuperan con LAYON (o ITMAPTODO si existe en tu menú).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IsolateLayer { get; set; } = false;

        [Category("1. Salida"), DisplayName("Transparencia de la imagen (%)"), Description("Solo con la salida en imagen: 0 = opaca; se aplica al insertarla.")]
        [EnabledIf(nameof(Output), SalidaMapa.Imagen), Limits(0, 90)]
        public double Transparency { get; set; } = 0;

        [Category("1. Salida"), DisplayName("Tamaño de píxel de la imagen (m)"), Description("Tamaño del píxel al dibujar como imagen un mapa de triángulos (pendientes y orientaciones) o al convertir una triangulación en malla (alturas y rugosidad). Si salen más de 4 millones de píxeles se agranda y se avisa.")]
        [Limits(0.01, 10000)]
        public double PixelSize { get; set; } = 1;

        [Category("1. Salida"), DisplayName("Exageración de cota"), Description("Factor vertical con el que se dibujan las caras 3D (1 = real).")]
        [EnabledIf(nameof(Output), SalidaMapa.Caras3D), Limits(0.001, 1000)]
        public double ZExaggeration { get; set; } = 1;

        [Category("1. Salida"), DisplayName("Aviso a partir de (caras)"), Description("Si hay que dibujar más caras que estas, pregunta antes (el programa de referencia: «Esto puede ser demasiado para la plataforma de CAD»).")]
        [Limits(1000, 100000000)]
        public double MaxFaces { get; set; } = 200000;

        [Category("2. Leyenda"), DisplayName("Dibujar leyenda"), Description("Pide una posición y dibuja la leyenda de la paleta (cuadro de color y rango).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawLegend { get; set; } = true;

        [Category("2. Leyenda"), DisplayName("Altura del texto de la leyenda"), Description("Altura del texto en unidades del dibujo.")]
        [EnabledIf(nameof(DrawLegend), true), Limits(0.01, 100000)]
        public double LegendHeight { get; set; } = 25;
    }

    /// <summary>Alturas por celda (ITMAPALT).</summary>
    public class MapHeightOptions : MapOptionsBase
    {
        public MapHeightOptions() { Layer = "MAPA-ALTURAS"; }

        [Category("3. Paleta"), DisplayName("Paleta automática"), Description("Colores de la paleta automática: Espectro, Frío a calor, Gris o Relieve.")]
        public string PaletteName { get; set; } = "Espectro";

        [Category("3. Paleta"), DisplayName("Intervalos"), Description("Nº de intervalos iguales entre la cota mínima y la máxima de la malla (el programa de referencia usa 10).")]
        [Limits(1, 100)]
        public int Intervals { get; set; } = 10;

        [Category("3. Paleta"), DisplayName("Invertir colores"), Description("Invierte el orden de los colores de la paleta automática.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool InvertColors { get; set; } = false;

        [Category("3. Paleta"), DisplayName("Fichero de paleta (.plm)"), Description("Paleta guardada (formato de el programa de referencia). Si se indica, sustituye a la automática. Vacío = automática.")]
        [Editor(typeof(PaletteFileEditor), typeof(UITypeEditor))]
        public string PaletteFile { get; set; } = "";
    }

    /// <summary>Pendientes por triángulo (ITMAPPEND).</summary>
    public class MapSlopeOptions : MapOptionsBase
    {
        public MapSlopeOptions() { Layer = "MAPA-PENDIENTES"; }

        [Category("3. Pendiente"), DisplayName("Dirección"), Description("Pendiente máxima de cada triángulo o pendiente medida en una dirección: con signo, positiva si el terreno sube en esa dirección.")]
        public DireccionPendiente Direction { get; set; } = DireccionPendiente.Maxima;

        [Category("3. Pendiente"), DisplayName("Ignorar sentido"), Description("Solo cuenta la dirección, no el sentido (valor absoluto).")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(Direction), DireccionPendiente.NorteSur, DireccionPendiente.SurNorte, DireccionPendiente.EsteOeste, DireccionPendiente.OesteEste, DireccionPendiente.Designar)]
        public bool IgnoreSign { get; set; } = false;

        [Category("3. Pendiente"), DisplayName("Aplicar rango (%)"), Description("Deja sin color lo que quede fuera del rango de pendientes.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ApplyRange { get; set; } = false;

        [Category("3. Pendiente"), DisplayName("Pendiente mínima (%)"), Description("Límite inferior del rango (con signo).")]
        [EnabledIf(nameof(ApplyRange), true), Limits(-100000, 100000)]
        public double RangeMin { get; set; } = 0;

        [Category("3. Pendiente"), DisplayName("Pendiente máxima (%)"), Description("Límite superior del rango.")]
        [EnabledIf(nameof(ApplyRange), true), Limits(-100000, 100000)]
        public double RangeMax { get; set; } = 100;

        [Category("3. Pendiente"), DisplayName("Contornos de zonas"), Description("Dibuja una polilínea cerrada alrededor de cada agrupación de triángulos de la misma clase, en una capa por clase con el rango en el nombre (diseño de IM-Terra: no observado en el programa de referencia).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ZoneContours { get; set; } = false;

        [Category("4. Paleta"), DisplayName("Fichero de paleta de positivas (.plm)"), Description("Paleta de pendientes positivas (formato de el programa de referencia). Vacío = la de IM-Terra (< 2, 2-5, 5-10, 10-15 y 15-100 %).")]
        [Editor(typeof(PaletteFileEditor), typeof(UITypeEditor))]
        public string PositiveFile { get; set; } = "";

        [Category("4. Paleta"), DisplayName("Fichero de paleta de negativas (.plm)"), Description("Paleta de pendientes negativas. Vacío = la de IM-Terra (−10000 a 0 %).")]
        [Editor(typeof(PaletteFileEditor), typeof(UITypeEditor))]
        public string NegativeFile { get; set; } = "";
    }

    /// <summary>Orientaciones por triángulo (ITMAPDIR).</summary>
    public class MapAspectOptions : MapOptionsBase
    {
        public MapAspectOptions() { Layer = "MAPA-PENDIENTES-DIR"; }

        [Category("3. Paleta"), DisplayName("Fichero de paleta (.plm)"), Description("Paleta de los 8 sectores. Vacío = la de IM-Terra. Los intervalos son siempre de 50 gon (N, NE, E, SE, S, SW, W, NW).")]
        [Editor(typeof(PaletteFileEditor), typeof(UITypeEditor))]
        public string PaletteFile { get; set; } = "";
    }

    /// <summary>Flechas de pendiente (ITMAPFLE).</summary>
    public class MapArrowOptions
    {
        [Category("1. Flechas"), DisplayName("Capa"), Description("Capa de las flechas y de los rótulos.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "MAPA-FLECHAS";

        [Category("1. Flechas"), DisplayName("Limpiar la capa antes"), Description("Borra lo que hubiera en la capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = true;

        [Category("1. Flechas"), DisplayName("Factor de escala"), Description("Longitud de la flecha como fracción de la extensión del triángulo en la dirección del descenso (1 = toda). La posición y la escala son de diseño propio de IM-Terra.")]
        [Limits(0.01, 100)]
        public double ScaleFactor { get; set; } = 0.8;

        [Category("2. Rótulo"), DisplayName("Rotular pendiente"), Description("Escribe la pendiente máxima en % en el baricentro de cada triángulo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ShowText { get; set; } = true;

        [Category("2. Rótulo"), DisplayName("Altura del texto"), Description("Altura del rótulo en unidades del dibujo.")]
        [EnabledIf(nameof(ShowText), true), Limits(0.001, 100000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("2. Rótulo"), DisplayName("Decimales"), Description("Decimales del rótulo (el programa de referencia usa 3).")]
        [EnabledIf(nameof(ShowText), true), Limits(0, 8)]
        public int Decimals { get; set; } = 3;
    }

    /// <summary>Rugosidad (ITMAPRUG): máximo menos mínimo de la ventana 3×3.</summary>
    public class MapRoughnessOptions : MapOptionsBase
    {
        public MapRoughnessOptions() { Layer = "MAPA-RUGOSIDAD"; Output = SalidaMapa.Imagen; }

        [Category("3. Paleta"), DisplayName("Paleta automática"), Description("Colores de la paleta automática: Espectro, Frío a calor, Gris o Relieve.")]
        public string PaletteName { get; set; } = "Espectro";

        [Category("3. Paleta"), DisplayName("Intervalos"), Description("Nº de intervalos iguales entre la rugosidad mínima y la máxima.")]
        [Limits(1, 100)]
        public int Intervals { get; set; } = 10;

        [Category("3. Paleta"), DisplayName("Fichero de paleta (.plm)"), Description("Paleta guardada; sustituye a la automática. Vacío = automática.")]
        [Editor(typeof(PaletteFileEditor), typeof(UITypeEditor))]
        public string PaletteFile { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Guardar la malla de rugosidad (.MDE)"), Description("Escribe también la malla de rugosidad junto a la imagen (como el «…_roughness.MDE» de el programa de referencia).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SaveMde { get; set; } = false;
    }

    /// <summary>Visibilidad desde uno o varios puntos (ITMAPVIS).</summary>
    public class MapViewshedOptions
    {
        [Category("1. Observadores"), DisplayName("Puntos de observación"), Description("Designar puntos de REF en el dibujo o tomar todos los de una capa. Los puntos deben tener cota.")]
        public OrigenObservadores ObserverSource { get; set; } = OrigenObservadores.Designar;

        [Category("1. Observadores"), DisplayName("Capa de los puntos"), Description("Capa de los puntos de observación (solo con «Puntos de una capa»).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        [EnabledIf(nameof(ObserverSource), OrigenObservadores.Capa)]
        public string ObserverLayer { get; set; } = "PUNTOS";

        [Category("1. Observadores"), DisplayName("Altura del observador (m)"), Description("Altura del ojo sobre el terreno del punto de observación.")]
        [Limits(0, 100000)]
        public double ObserverHeight { get; set; } = 2;

        [Category("1. Observadores"), DisplayName("Distancia máxima (m)"), Description("Más allá de esta distancia (entre centros de píxel) todo queda oculto. 0 = sin límite.")]
        [Limits(0, 10000000)]
        public double MaxDistance { get; set; } = 500;

        [Category("1. Observadores"), DisplayName("Altura de lo observado (m)"), Description("Altura de los objetos que se miran sobre el terreno (el programa de referencia usa 0).")]
        [Limits(0, 100000)]
        public double TargetHeight { get; set; } = 0;

        [Category("2. Resultado"), DisplayName("Capa"), Description("Capa de la imagen.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "MAPA-VISIBILIDAD";

        [Category("2. Resultado"), DisplayName("Limpiar la capa antes"), Description("Borra lo que hubiera en la capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = true;

        [Category("2. Resultado"), DisplayName("Color de lo visible (índice 1-255)"), Description("Color AutoCAD (ACI) de lo visible en la imagen. 3 = verde.")]
        [Limits(1, 255)]
        public int VisibleColor { get; set; } = 3;

        [Category("2. Resultado"), DisplayName("Color de lo oculto (índice 1-255)"), Description("Color AutoCAD (ACI) de lo oculto. 1 = rojo.")]
        [Limits(1, 255)]
        public int HiddenColor { get; set; } = 1;

        [Category("2. Resultado"), DisplayName("Tamaño de píxel (m)"), Description("Solo con una triangulación: tamaño del píxel del ráster intermedio (1 m en el programa de referencia). Con una malla se usa la de la malla.")]
        [Limits(0.01, 10000)]
        public double PixelSize { get; set; } = 1;

        [Category("2. Resultado"), DisplayName("Transparencia de la imagen (%)"), Description("0 = opaca.")]
        [Limits(0, 90)]
        public double Transparency { get; set; } = 0;
    }

    /// <summary>Línea de visibilidad (ITLINVIS).</summary>
    public class MapSightLineOptions
    {
        [Category("1. Línea"), DisplayName("Altura del observador (m)"), Description("Altura del ojo en el primer punto.")]
        [Limits(0, 100000)]
        public double EyeHeight { get; set; } = 2;

        [Category("1. Línea"), DisplayName("Altura de lo observado (m)"), Description("Altura del objeto en el punto de destino.")]
        [Limits(0, 100000)]
        public double TargetHeight { get; set; } = 0;

        [Category("1. Línea"), DisplayName("Intervalo de discretización (m)"), Description("La línea se divide en segmentos de esta longitud y se analiza cada uno. Mínimo 0,1 m. Método de diseño propio de IM-Terra.")]
        [Limits(0.1, 100000)]
        public double Interval { get; set; } = 1;

        [Category("2. Dibujo"), DisplayName("Capa"), Description("Capa de las líneas.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "MAPA-LINEA-VISIBILIDAD";

        [Category("2. Dibujo"), DisplayName("Limpiar la capa antes"), Description("Borra las líneas anteriores de la capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = false;

        [Category("2. Dibujo"), DisplayName("Color de lo visible (índice 1-255)"), Description("Color AutoCAD (ACI). 3 = verde.")]
        [Limits(1, 255)]
        public int VisibleColor { get; set; } = 3;

        [Category("2. Dibujo"), DisplayName("Color de lo no visible (índice 1-255)"), Description("Color AutoCAD (ACI). 1 = rojo.")]
        [Limits(1, 255)]
        public int HiddenColor { get; set; } = 1;
    }

    /// <summary>Sombreado (ITMAPSOMB).</summary>
    public class MapHillshadeOptions
    {
        [Category("1. Luz"), DisplayName("Azimut del sol (°)"), Description("Dirección de la luz desde el norte, en sentido horario (180 = del sur).")]
        [Limits(0, 360)]
        public double Azimuth { get; set; } = 315;

        [Category("1. Luz"), DisplayName("Altitud del sol (°)"), Description("Ángulo de la luz sobre el horizonte (0-90).")]
        [Limits(0, 90)]
        public double Altitude { get; set; } = 45;

        [Category("1. Luz"), DisplayName("Factor vertical"), Description("Exagera el relieve (1 = real).")]
        [Limits(0.001, 1000)]
        public double ZFactor { get; set; } = 1;

        [Category("2. Resultado"), DisplayName("Capa"), Description("Capa de la imagen.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "MAPA-SOMBRAS";

        [Category("2. Resultado"), DisplayName("Limpiar la capa antes"), Description("Borra lo que hubiera en la capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = true;

        [Category("2. Resultado"), DisplayName("Tamaño de píxel (m)"), Description("Solo con una triangulación: tamaño del píxel de la malla intermedia.")]
        [Limits(0.01, 10000)]
        public double PixelSize { get; set; } = 1;

        [Category("2. Resultado"), DisplayName("Transparencia de la imagen (%)"), Description("0 = opaca.")]
        [Limits(0, 90)]
        public double Transparency { get; set; } = 0;
    }

    /// <summary>Sección <c>TerrainMaps</c> de la configuración (opcional: sin ella, valores por defecto).</summary>
    public class TerrainMapSettings
    {
        public MapHeightOptions Height { get; set; } = new MapHeightOptions();
        public MapSlopeOptions Slope { get; set; } = new MapSlopeOptions();
        public MapAspectOptions Aspect { get; set; } = new MapAspectOptions();
        public MapArrowOptions Arrows { get; set; } = new MapArrowOptions();
        public MapRoughnessOptions Roughness { get; set; } = new MapRoughnessOptions();
        public MapViewshedOptions Viewshed { get; set; } = new MapViewshedOptions();
        public MapSightLineOptions SightLine { get; set; } = new MapSightLineOptions();
        public MapHillshadeOptions Hillshade { get; set; } = new MapHillshadeOptions();
    }
}
