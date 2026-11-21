using System;
using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Opciones de la edición de mallas (spec 022a). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Grids (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenMalla { [Description("Superficie actual")] Superficie, [Description("Puntos de IM-Terra del dibujo")] Puntos, [Description("Curvas de nivel designadas")] Curvas }

    /// <summary>Opciones comunes de salida de las mallas.</summary>
    public class GridOutputOptions
    {
        [Category("Resultado"), DisplayName("Cargar como superficie actual"), Description("Tras guardar el .MDE lo carga como superficie actual del dibujo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LoadAsCurrent { get; set; } = false;
    }

    public class GridCreateOptions : GridOutputOptions
    {
        [Category("1. Origen"), DisplayName("Origen"), Description("De dónde sale la malla: la superficie actual, los puntos de IM-Terra o los vértices de curvas de nivel designadas. Con puntos y curvas se triangula y se muestrea en los nodos (diseño de IM-Terra: el algoritmo de el programa de referencia no está documentado).")]
        public OrigenMalla Source { get; set; } = OrigenMalla.Superficie;

        [Category("1. Origen"), DisplayName("Dimensión de celda (m)"), Description("Separación entre nodos. Los nodos se sitúan en múltiplos de la celda, como el programa de referencia. Menor = más nodos y más tamaño.")]
        [Limits(0.001, 100000)]
        public double CellSize { get; set; } = 5;

        [Category("1. Origen"), DisplayName("Capa de los puntos"), Description("Solo con puntos: capa de la que se toman (vacío = todos los del dibujo).")]
        [EnabledIf(nameof(Source), OrigenMalla.Puntos)]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string PointLayer { get; set; } = "";

        [Category("2. Límites"), DisplayName("Contorno"), Description("Malla solo dentro de las polilíneas cerradas designadas (las interiores son islas).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseContour { get; set; } = false;

        [Category("2. Límites"), DisplayName("Extrapolar celdas del perímetro"), Description("Añade los nodos vacíos junto al borde con la media de sus vecinos con dato (diseño de IM-Terra).")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(Source), OrigenMalla.Superficie)]
        public bool Extrapolate { get; set; } = false;

        [Category("2. Límites"), DisplayName("Límite de interpolación (m)"), Description("Solo con puntos y curvas: un nodo a más de esta distancia del dato más cercano queda sin dato. 0 = sin límite.")]
        [EnabledIf(nameof(Source), OrigenMalla.Puntos, OrigenMalla.Curvas), Limits(0, 1000000)]
        public double MaxDistance { get; set; } = 0;
    }

    public class GridSmoothOptions : GridOutputOptions
    {
        [Category("Suavizado"), DisplayName("Radio (m)"), Description("Cada nodo pasa a ser la media de los nodos de su ventana cuadrada de radio/celda a cada lado (con celda de 1 m, radio 1 m = ventana 3×3), como el programa de referencia.")]
        [Limits(0.001, 100000)]
        public double Radius { get; set; } = 1;

        [Category("Suavizado"), DisplayName("Iteraciones"), Description("Veces que se repite el filtro sobre el resultado anterior.")]
        [Limits(1, 1000)]
        public int Iterations { get; set; } = 2;

        [Category("Suavizado"), DisplayName("Contorno"), Description("Solo se suavizan los nodos dentro de las polilíneas cerradas designadas.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseContour { get; set; } = false;
    }

    public class GridDespikeOptions : GridOutputOptions
    {
        [Category("Picos"), DisplayName("Radio (celdas)"), Description("Tamaño del entorno en nodos: 1 corrige picos de un nodo, 2 también los de entorno mayor.")]
        [Limits(1, 100)]
        public int RadiusCells { get; set; } = 2;

        [Category("Picos"), DisplayName("Iteraciones"), Description("Veces que se repite sobre el resultado anterior.")]
        [Limits(1, 100)]
        public int Iterations { get; set; } = 1;

        [Category("Picos"), DisplayName("Tolerancia (m)"), Description("Diferencia mínima de cota con el entorno para considerar un pico. 0 = el 5 % del rango de cotas de la malla (el valor por defecto de el programa de referencia). Los valores por defecto de IM-Terra son propios: con los de el programa de referencia (radio 4, 4 iteraciones) esa aplicación no modificó nada.")]
        [Limits(0, 100000)]
        public double Tolerance { get; set; } = 0;
    }

    public class GridFilterOptions : GridOutputOptions
    {
        [Category("Filtrado"), DisplayName("Usar intervalo de cotas"), Description("Pasan a sin dato los nodos con cota fuera del intervalo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseRange { get; set; } = true;

        [Category("Filtrado"), DisplayName("Cota mínima"), Description("Cota mínima válida.")]
        [EnabledIf(nameof(UseRange), true), Limits(-100000, 100000)]
        public double ZMin { get; set; } = 0;

        [Category("Filtrado"), DisplayName("Cota máxima"), Description("Cota máxima válida.")]
        [EnabledIf(nameof(UseRange), true), Limits(-100000, 100000)]
        public double ZMax { get; set; } = 10000;

        [Category("Filtrado"), DisplayName("Diferencia máxima con las vecinas (m)"), Description("Pasan a sin dato los nodos que difieren de la mediana de las vecinas del radio en más de este valor. 0 = no se usa. (Diseño de IM-Terra: el manual de el programa de referencia y su cuadro se contradicen.)")]
        [Limits(0, 100000)]
        public double MaxDiff { get; set; } = 0;

        [Category("Filtrado"), DisplayName("Radio (celdas)"), Description("Radio de las vecinas para la diferencia máxima.")]
        [Limits(1, 100)]
        public int RadiusCells { get; set; } = 1;
    }

    public class GridResampleOptions : GridOutputOptions
    {
        [Category("Remuestreo"), DisplayName("Nueva dimensión de celda (m)"), Description("Separación entre los nodos de la malla nueva (interpolación bilineal). Es mejor crear la malla desde la superficie original que remuestrear.")]
        [Limits(0.001, 100000)]
        public double NewCell { get; set; } = 10;

        [Category("Remuestreo"), DisplayName("Usar ventana"), Description("Recorta a la ventana indicada; si no, toda la malla.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseWindow { get; set; } = false;

        [Category("Ventana"), DisplayName("X mínima")][EnabledIf(nameof(UseWindow), true), Limits(-1e12, 1e12)]
        public double XMin { get; set; }
        [Category("Ventana"), DisplayName("Y mínima")][EnabledIf(nameof(UseWindow), true), Limits(-1e12, 1e12)]
        public double YMin { get; set; }
        [Category("Ventana"), DisplayName("X máxima")][EnabledIf(nameof(UseWindow), true), Limits(-1e12, 1e12)]
        public double XMax { get; set; }
        [Category("Ventana"), DisplayName("Y máxima")][EnabledIf(nameof(UseWindow), true), Limits(-1e12, 1e12)]
        public double YMax { get; set; }
    }

    public class GridShiftOptions : GridOutputOptions
    {
        [Category("Desplazamiento"), DisplayName("Desplazamiento en X (m)"), Description("Se suma a la X de todos los nodos.")]
        [Limits(-1e12, 1e12)]
        public double DX { get; set; } = 0;

        [Category("Desplazamiento"), DisplayName("Desplazamiento en Y (m)"), Description("Se suma a la Y de todos los nodos.")]
        [Limits(-1e12, 1e12)]
        public double DY { get; set; } = 0;

        [Category("Desplazamiento"), DisplayName("Desplazamiento en Z (m)"), Description("Se suma a la cota de todos los nodos.")]
        [Limits(-1e12, 1e12)]
        public double DZ { get; set; } = 0;
    }

    public class GridMergeOptions : GridOutputOptions
    {
        [Category("Fusión"), DisplayName("Dimensión de celda (m)"), Description("Celda de la malla resultante. 0 = la de la primera malla. Si las mallas tienen celdas o alineaciones distintas se remuestrean a esta celda. En el solape prevalece la última malla de la lista.")]
        [Limits(0, 100000)]
        public double Cell { get; set; } = 0;
    }

    public class GridInfoOptions
    {
        [Category("Información"), DisplayName("Intervalos del histograma"), Description("Número de intervalos de cota del histograma.")]
        [Limits(1, 200)]
        public int Bins { get; set; } = 20;
    }

    /// <summary>Sección <c>Grids</c> de la configuración (opcional: sin ella, valores por defecto).</summary>
    public class GridSettings
    {
        public GridCreateOptions Create { get; set; } = new GridCreateOptions();
        public GridSmoothOptions Smooth { get; set; } = new GridSmoothOptions();
        public GridDespikeOptions Despike { get; set; } = new GridDespikeOptions();
        public GridFilterOptions Filter { get; set; } = new GridFilterOptions();
        public GridResampleOptions Resample { get; set; } = new GridResampleOptions();
        public GridShiftOptions Shift { get; set; } = new GridShiftOptions();
        public GridMergeOptions Merge { get; set; } = new GridMergeOptions();
        public GridInfoOptions Info { get; set; } = new GridInfoOptions();
        public GridOutputOptions Fill { get; set; } = new GridOutputOptions();
        public GridOutputOptions CutOut { get; set; } = new GridOutputOptions();
        public GridOutputOptions Read { get; set; } = new GridOutputOptions();
    }
}
