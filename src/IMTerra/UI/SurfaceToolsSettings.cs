using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Superficies (spec 046): opciones de ITSUPDEMALLA, ITSUPCOMO e ITSUPGOTA. Se muestran en diálogos con vista previa (Previews.For) y se
    // guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Superficies (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum FactorCelda
    {
        [Description("1 (la de la malla)")] Uno,
        [Description("1/64")] Entre64,
        [Description("1/32")] Entre32,
        [Description("1/16")] Entre16,
        [Description("1/8")] Entre8,
        [Description("1/4")] Entre4,
        [Description("1/2")] Entre2,
        [Description("× 2")] Por2,
        [Description("× 4")] Por4,
        [Description("× 8")] Por8,
        [Description("× 16")] Por16,
        [Description("× 32")] Por32,
        [Description("× 64")] Por64
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TriangulosPorCelda
    {
        [Description("2 por celda (diagonal SO-NE)")] Dos,
        [Description("4 por celda (con el centro)")] Cuatro
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum EntidadSuperficie
    {
        [Description("Caras 3D")] Caras3D,
        [Description("Sólidos 2D (a cota 0)")] Solidos2D,
        [Description("Polilíneas 3D cerradas")] Polilineas,
        [Description("Malla policara")] Policara
    }

    /// <summary>Crear superficie a partir de malla (ITSUPDEMALLA).</summary>
    public class GridSurfaceOptions
    {
        [Category("1. Celdas"), DisplayName("Factor de dimensión"), Description("Multiplica o divide la dimensión de celda de la malla. No se usa si se escribe una nueva dimensión.")]
        [EnabledIf(nameof(CellSize), 0.0)]
        public FactorCelda Factor { get; set; } = FactorCelda.Uno;

        [Category("1. Celdas"), DisplayName("Nueva dimensión (m)"), Description("0 = la que dé el factor. Con otra dimensión los nodos caen en múltiplos de ella y su cota se interpola (bilineal) en la malla.")]
        [Limits(0, 1000000)]
        public double CellSize { get; set; } = 0;

        [Category("2. Conversión"), DisplayName("Método"), Description("Triángulos por celda: 2, o 4 con un vértice en el centro a la media de las cuatro esquinas. Una celda con alguna esquina sin dato no se triangula.")]
        public TriangulosPorCelda Method { get; set; } = TriangulosPorCelda.Dos;

        [Category("3. Resultado"), DisplayName("Establecer como superficie actual"), Description("La superficie creada pasa a ser la actual del dibujo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SetCurrent { get; set; } = true;

        /// <summary>La dimensión pedida para una malla de celda <paramref name="source"/>; 0 = la suya (sin remuestrear).</summary>
        public double EffectiveCell(double source)
        {
            if (CellSize > 0) return CellSize;
            if (Factor == FactorCelda.Uno) return 0;
            int k = (int)Factor;
            return Factor <= FactorCelda.Entre2 ? source / (1 << (7 - k)) : source * (1 << (k - (int)FactorCelda.Entre2));
        }
    }

    /// <summary>Representar como (ITSUPCOMO): la superficie actual con otras entidades.</summary>
    public class SurfaceAsOptions
    {
        [Category("1. Entidades"), DisplayName("Entidades"), Description("Caras 3D y sólidos 2D salen en verde (color 3); polilíneas y malla policara, con el color de la capa.")]
        public EntidadSuperficie Entity { get; set; } = EntidadSuperficie.Caras3D;

        [Category("2. Capa"), DisplayName("Capa"), Description("Vacío = SUP-<nombre de la superficie>-3D, como el programa de referencia.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "";

        [Category("2. Capa"), DisplayName("Limpiar capa"), Description("Borra antes todo lo que haya en esa capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = true;

        [Category("2. Capa"), DisplayName("Aislar capa"), Description("Deja encendida solo esa capa (pasa a ser la actual).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Isolate { get; set; } = false;

        [Category("3. Vista"), DisplayName("Zoom a la superficie"), Description("Encuadra la superficie al terminar.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Zoom { get; set; } = false;
    }

    /// <summary>Caída de gota (ITSUPGOTA).</summary>
    public class DropOptions
    {
        [Category("1. Dibujo"), DisplayName("Capa"), Description("Capa del recorrido y del círculo; si no existe se crea en color 4.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "CAIDA_GOTA";

        [Category("1. Dibujo"), DisplayName("Dibujar polilínea 3D"), Description("Sí: el recorrido a la cota del terreno. No: polilínea plana a cota 0.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Polyline3D { get; set; } = true;

        [Category("2. Marca del inicio"), DisplayName("Dibujar círculo"), Description("Un círculo en el punto donde cae la gota.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Circle { get; set; } = true;

        [Category("2. Marca del inicio"), DisplayName("Radio"), Description("Radio del círculo (unidades de dibujo).")]
        [EnabledIf(nameof(Circle), true), Limits(0.001, 100000)]
        public double Radius { get; set; } = 1;

        [Category("2. Marca del inicio"), DisplayName("Agrupar entidades"), Description("La polilínea y el círculo forman un grupo: se seleccionan juntos.")]
        [EnabledIf(nameof(Circle), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Group { get; set; } = true;
    }

    /// <summary>Ajustes de las órdenes de la spec 046 (sección opcional de config.xml).</summary>
    public class SurfaceToolsSettings
    {
        public GridSurfaceOptions FromGrid { get; set; } = new GridSurfaceOptions();
        public SurfaceAsOptions DrawAs { get; set; } = new SurfaceAsOptions();
        public DropOptions Drop { get; set; } = new DropOptions();
    }
}
