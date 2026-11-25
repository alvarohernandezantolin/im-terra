using System;
using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Opciones de la edición de curvas de nivel (spec 022b). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Curves (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoGeneralizar { [Description("Douglas-Peucker (distancia al segmento)")] DouglasPeucker, [Description("Visvalingam (área del triángulo)")] Visvalingam }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoFiltrarCurvas { [Description("Túnel (añadir y quitar vértices)")] Tunel, [Description("Punto medio")] PuntoMedio, [Description("Segmento interior")] SegmentoInterior }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoCotaCurva
    {
        [Description("Toda la polilínea")] Completa,
        [Description("Un vértice")] Vertice,
        [Description("Un vértice, interpolado entre sus vecinos")] Interpolado,
        [Description("Entre dos vértices, interpolada")] EntreVertices
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ZonaRecorte { [Description("Borrar lo que queda dentro del borde")] Interior, [Description("Borrar lo que queda fuera del borde")] Exterior }

    /// <summary>Opciones comunes: el resultado sustituye a las polilíneas originales (en su sitio si se puede) o se añade conservándolas.</summary>
    public class CurveOutputOptions
    {
        [Category("Resultado"), DisplayName("Conservar las originales"), Description("Sí: las polilíneas originales no se tocan y el resultado se dibuja aparte, con su capa y color. No: se modifican en su sitio (las que cambian de número se sustituyen conservando capa, color y tipo de línea).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool KeepOriginals { get; set; } = false;
    }

    public class CurveGeneralizeOptions : CurveOutputOptions
    {
        [Category("Generalización"), DisplayName("Método"), Description("Douglas-Peucker quita los vértices que se separan menos de la tolerancia del segmento que los sustituye; Visvalingam quita los de menor área efectiva (triángulo con sus vecinos). Son algoritmos clásicos: el resultado no coincide vértice a vértice con el de el programa de referencia.")]
        public MetodoGeneralizar Method { get; set; } = MetodoGeneralizar.DouglasPeucker;

        [Category("Generalización"), DisplayName("Escala del dibujo (1:)"), Description("Denominador de la escala. La tolerancia propuesta es 0,0002 × escala, como el programa de referencia (1:1000 → 0,2 m).")]
        [Limits(1, 10000000)]
        public double Scale { get; set; } = 1000;

        [Category("Generalización"), DisplayName("Tolerancia (m)"), Description("Separación máxima admitida entre la curva original y la generalizada. 0 = la propuesta por la escala. Con Visvalingam, el área mínima es la tolerancia al cuadrado.")]
        [Limits(0, 100000)]
        public double Tolerance { get; set; } = 0;
    }

    public class CurveFilterOptions : CurveOutputOptions
    {
        [Category("Filtrado"), DisplayName("Método"), Description("Túnel: añade vértices en los segmentos largos y quita los cercanos casi alineados. Punto medio: sustituye los segmentos cortos por su punto medio y subdivide los largos. Segmento interior: quita vértices hasta que ningún segmento interior sea menor que el tamaño.")]
        public MetodoFiltrarCurvas Method { get; set; } = MetodoFiltrarCurvas.Tunel;

        [Category("Túnel"), DisplayName("Añadir cada (m)"), Description("Los segmentos más largos reciben vértices intermedios a esta distancia. 0 = no añadir.")]
        [EnabledIf(nameof(Method), MetodoFiltrarCurvas.Tunel), Limits(0, 100000)]
        public double AddDistance { get; set; } = 0;

        [Category("Túnel"), DisplayName("Quitar a menos de (m)"), Description("Se quita un vértice cuando está a menos de esta distancia del anterior y la curva sigue casi recta. 0 = no quitar.")]
        [EnabledIf(nameof(Method), MetodoFiltrarCurvas.Tunel), Limits(0, 100000)]
        public double RemoveDistance { get; set; } = 1;

        [Category("Túnel"), DisplayName("Ángulo máximo (°)"), Description("Solo se quitan vértices donde la curva gira menos de este ángulo.")]
        [EnabledIf(nameof(Method), MetodoFiltrarCurvas.Tunel), Limits(0, 180)]
        public double AngleDegrees { get; set; } = 10;

        [Category("Punto medio"), DisplayName("Longitud mínima (m)"), Description("Los segmentos menores se sustituyen por su punto medio.")]
        [EnabledIf(nameof(Method), MetodoFiltrarCurvas.PuntoMedio), Limits(0, 100000)]
        public double MinLength { get; set; } = 1;

        [Category("Punto medio"), DisplayName("Longitud máxima (m)"), Description("Los segmentos mayores se subdividen. Debe ser mayor o igual que la mínima.")]
        [EnabledIf(nameof(Method), MetodoFiltrarCurvas.PuntoMedio), Limits(0, 100000)]
        public double MaxLength { get; set; } = 10;

        [Category("Segmento interior"), DisplayName("Tamaño (m)"), Description("Ningún segmento interior de la curva queda menor que este tamaño.")]
        [EnabledIf(nameof(Method), MetodoFiltrarCurvas.SegmentoInterior), Limits(0, 100000)]
        public double Size { get; set; } = 1;
    }

    public class CurveSmoothOptions : CurveOutputOptions
    {
        [Category("Suavizado"), DisplayName("Factor (1-10)"), Description("Puntos que se calculan en cada tramo con una curva Catmull-Rom (pasa por los vértices originales). 1 no cambia nada; 10 es el más fino.")]
        [Limits(1, 10)]
        public int Factor { get; set; } = 3;
    }

    public class CurveDiscretizeOptions : CurveOutputOptions
    {
        [Category("Discretización"), DisplayName("Intervalo (m)"), Description("Distancia entre vértices: rectas y arcos se sustituyen por vértices cada intervalo.")]
        [Limits(0.001, 100000)]
        public double Interval { get; set; } = 5;
    }

    public class CurveJoinSettings : CurveOutputOptions
    {
        [Category("Unión"), DisplayName("Tolerancia (m)"), Description("Distancia máxima entre dos extremos para unirlos. Se une cada extremo con el más cercano; una polilínea nunca se une consigo misma.")]
        [Limits(0, 100000)]
        public double Tolerance { get; set; } = 0.01;

        [Category("Unión"), DisplayName("Vértice intermedio"), Description("Sustituye los dos extremos por su punto medio.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool InsertMidVertex { get; set; } = false;

        [Category("Unión"), DisplayName("Eliminar vértices extremos"), Description("Quita los dos vértices que se unen y traza el segmento entre sus vecinos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool RemoveEndVertices { get; set; } = false;

        [Category("Condiciones"), DisplayName("Misma capa"), Description("Solo se unen polilíneas de la misma capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ConsiderLayer { get; set; } = true;

        [Category("Condiciones"), DisplayName("Misma cota"), Description("Solo se unen extremos con cota igual dentro de la tolerancia; los demás se marcan con un círculo en la capa CV-ERRORES.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ConsiderZ { get; set; } = true;

        [Category("Condiciones"), DisplayName("Tolerancia de cota (m)"), Description("Diferencia de cota admitida entre dos extremos.")]
        [EnabledIf(nameof(ConsiderZ), true), Limits(0, 100000)]
        public double ZTolerance { get; set; } = 0.01;
    }

    public class CurveClipOptions : CurveOutputOptions
    {
        [Category("Recorte"), DisplayName("Borrar"), Description("Qué parte de cada polilínea se borra respecto al borde designado. El corte se hace exactamente en el cruce con el borde; los bordes interiores cuentan como islas.")]
        public ZonaRecorte Zone { get; set; } = ZonaRecorte.Interior;
    }

    public class CurveSeparateOptions
    {
        [Category("Directoras"), DisplayName("Múltiplo (m)"), Description("Las curvas con cota múltiplo de este valor pasan a la capa de directoras; las demás, a la de normales.")]
        [Limits(0.001, 100000)]
        public double Multiple { get; set; } = 25;

        [Category("Directoras"), DisplayName("Tolerancia (m)"), Description("Diferencia admitida entre la cota y el múltiplo.")]
        [Limits(0, 1000)]
        public double Tolerance { get; set; } = 0.001;

        [Category("Capas"), DisplayName("Capa de normales"), Description("Capa de las curvas que no son directoras.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string NormalLayer { get; set; } = "CV-NORMALES";

        [Category("Capas"), DisplayName("Capa de directoras"), Description("Capa de las curvas directoras.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string MajorLayer { get; set; } = "CV-MAESTRAS";
    }

    public class CurveElevationOptions : CurveOutputOptions
    {
        [Category("Cota"), DisplayName("Modo"), Description("Cambiar la cota de toda la polilínea, de un vértice (dado o interpolado entre sus vecinos) o interpolar los vértices entre dos designados.")]
        public ModoCotaCurva Mode { get; set; } = ModoCotaCurva.Completa;

        [Category("Cota"), DisplayName("Cota (m)"), Description("Nueva cota. No se usa al interpolar.")]
        [EnabledIf(nameof(Mode), ModoCotaCurva.Completa, ModoCotaCurva.Vertice), Limits(-100000, 100000)]
        public double Z { get; set; } = 0;
    }

    public class CurveInterpolateOptions : CurveOutputOptions
    {
        [Category("Interpolación"), DisplayName("Número de curvas"), Description("Curvas intermedias equidistantes entre las dos designadas, con casado de vértices; la cota crece en el mismo incremento. Las dos curvas deben ser ambas abiertas o ambas cerradas y de distinta cota.")]
        [Limits(1, 1000)]
        public int Count { get; set; } = 3;
    }

    public class CurveSplitOptions : CurveOutputOptions { }

    public class CurveElevateOptions : CurveOutputOptions { }

    public class CurveSettings
    {
        public CurveGeneralizeOptions Generalize { get; set; } = new CurveGeneralizeOptions();
        public CurveFilterOptions Filter { get; set; } = new CurveFilterOptions();
        public CurveSmoothOptions Smooth { get; set; } = new CurveSmoothOptions();
        public CurveDiscretizeOptions Discretize { get; set; } = new CurveDiscretizeOptions();
        public CurveJoinSettings Join { get; set; } = new CurveJoinSettings();
        public CurveSplitOptions Split { get; set; } = new CurveSplitOptions();
        public CurveClipOptions Clip { get; set; } = new CurveClipOptions();
        public CurveSeparateOptions Separate { get; set; } = new CurveSeparateOptions();
        public CurveElevationOptions Elevation { get; set; } = new CurveElevationOptions();
        public CurveElevateOptions Elevate { get; set; } = new CurveElevateOptions();
        public CurveInterpolateOptions Interpolate { get; set; } = new CurveInterpolateOptions();
    }
}
