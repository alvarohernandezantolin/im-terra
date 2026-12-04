using System.ComponentModel;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Códigos y resto de Puntos (spec 055): opciones de ITPUNCLASIFICAR, ITPUNCODPOL, ITPUNROTULAR e ITPUNCOMPARAR. Se muestran en un diálogo con
    // vista previa (Previews.For) y se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.PointEdit (secciones opcionales).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum NivelSinCodigo
    {
        [Description("Dejarlos como están")] Dejar,
        [Description("Nivel 0 (por defecto)")] Nivel0,
        [Description("Nivel 1 (relleno, como el programa de referencia)")] Nivel1,
        [Description("Nivel 2 (rotura)")] Nivel2,
        [Description("Nivel 3 (información)")] Nivel3,
        [Description("Nivel 4 (replanteo)")] Nivel4,
    }

    /// <summary>Clasificar Puntos por Niveles (ITPUNCLASIFICAR).</summary>
    public class ClassifyOptions
    {
        [Category("1. Clasificar"), DisplayName("Puntos cuyo código no está en la BDC"), Description("Qué nivel se pone a los puntos sin código o con un código que no está en la base de datos de códigos. el programa de referencia les pone el 1 (relleno) aunque tuvieran otro; por defecto se dejan como están.")]
        public NivelSinCodigo Unmatched { get; set; } = NivelSinCodigo.Dejar;

        /// <summary>El nivel para <see cref="CodeLevels.Classify"/> (<c>null</c> = dejarlos).</summary>
        public int? UnmatchedLevel() { return Unmatched == NivelSinCodigo.Dejar ? (int?)null : (int)Unmatched - 1; }
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum AsignacionCodigo
    {
        [Description("Sustituir")] Sustituir,
        [Description("Añadir")] Anadir
    }

    /// <summary>Asignar Códigos a partir de Polilíneas (ITPUNCODPOL).</summary>
    public class CodePolyOptions
    {
        [Category("1. Asignación del código"), DisplayName("Asignación"), Description("Sustituir: el código del punto pasa a ser el nombre de la capa de la polilínea. Añadir: se añade al final con «, » si el punto no lo tiene ya.")]
        public AsignacionCodigo Mode { get; set; } = AsignacionCodigo.Sustituir;

        [Category("1. Asignación del código"), DisplayName("Tolerancia"), Description("Distancia en planta entre un vértice de la polilínea y el punto para darle el código (los tramos no cuentan, como en el programa de referencia). No puede ser 0.")]
        [Limits(0.000001, 1000), DecimalPlaces(3, 0.01)]
        public double Tolerance { get; set; } = 0.010;
    }

    /// <summary>Rotular Puntos (ITPUNROTULAR): el cuadro «Tabla de Puntos» de el programa de referencia.</summary>
    public class RotulateOptions
    {
        int _tables = 1, _lines = 0;

        /// <summary>Puntos elegidos (para recalcular tablas y líneas). Se serializa porque el cuadro trabaja con una copia por XML
        /// (<c>OptionsForm.Edit</c>); la orden lo vuelve a poner antes de abrirlo. Va antes que <see cref="Tables"/> para leerse primero.</summary>
        [Browsable(false)]
        public int RowCount { get; set; }

        [Category("1. Elementos"), DisplayName("Nombre")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Name { get; set; } = true;

        [Category("1. Elementos"), DisplayName("Códigos")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Code { get; set; } = true;

        [Category("1. Elementos"), DisplayName("Coordenadas X, Y")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool XY { get; set; } = true;

        [Category("1. Elementos"), DisplayName("Coordenada Z")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Z { get; set; } = true;

        [Category("2. Tablas"), DisplayName("Tablas"), Description("En cuántas tablas, una al lado de otra, se reparten los puntos. Al cambiarlo se recalculan las líneas.")]
        [Limits(1, 1000), DecimalPlaces(0, 1)]
        [RefreshProperties(RefreshProperties.All)]
        public int Tables
        {
            get { return _tables; }
            set { _tables = value < 1 ? 1 : value; if (RowCount > 0) _lines = ListingSplit.LinesFor(RowCount, _tables); }
        }

        [Category("2. Tablas"), DisplayName("Líneas"), Description("Filas de puntos de cada tabla. Al cambiarlo se recalcula el número de tablas.")]
        [Limits(0, 1000000), DecimalPlaces(0, 1)]
        [RefreshProperties(RefreshProperties.All)]
        public int Lines
        {
            get { return _lines; }
            set { _lines = value < 0 ? 0 : value; if (RowCount > 0 && _lines > 0) _tables = ListingSplit.TablesFor(RowCount, _lines); }
        }

        [Category("2. Tablas"), DisplayName("Usar tabla del CAD"), Description("Sí: una entidad tabla por cada tabla (su aspecto depende del estilo de tabla). No: textos y líneas con el mismo contenido.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool NativeTable { get; set; } = true;

        [Category("2. Tablas"), DisplayName("Altura del texto"), Description("Altura del texto de las tablas en unidades del dibujo.")]
        [Limits(0.01, 1000), DecimalPlaces(2, 0.25)]
        public double TextHeight { get; set; } = 1.5;

        [Category("3. Dibujo"), DisplayName("Capa"), Description("Capa de las tablas (TOPO-ROTULOS, como el programa de referencia); se crea si no existe.")]
        public string Layer { get; set; } = "TOPO-ROTULOS";

        public bool AnyElement() { return Name || Code || XY || Z; }

        /// <summary>Columnas en el orden de la tabla de el programa de referencia: Nombre, X, Y, Z, Código.</summary>
        public System.Collections.Generic.List<PointField> Fields()
        {
            var f = new System.Collections.Generic.List<PointField>();
            if (Name) f.Add(PointField.Nombre);
            if (XY) { f.Add(PointField.X); f.Add(PointField.Y); }
            if (Z) f.Add(PointField.Z);
            if (Code) f.Add(PointField.Codigo);
            return f;
        }
    }

    /// <summary>Comparación de puntos (ITPUNCOMPARAR): formato de los dos ficheros.</summary>
    public class CompareFilesOptions
    {
        [Category("1. Ficheros"), DisplayName("Formato"), Description("Orden de los campos de los dos ficheros (N nombre, C código). Los puntos se emparejan por nombre: el formato debe llevarlo.")]
        public FormatoEjes Format { get; set; } = FormatoEjes.NXYZ;

        [Category("1. Ficheros"), DisplayName("Separador")]
        public FieldSeparator Separator { get; set; } = FieldSeparator.Espacios;

        [Category("2. Resultado"), DisplayName("Decimales"), Description("Decimales de las diferencias y distancias en la ventana y al guardar.")]
        [Limits(0, 8), DecimalPlaces(0, 1)]
        public int Decimals { get; set; } = 3;

        public PointFormat ToFormat() { return AxisSwap.Format(Format.ToString(), Separator); }
    }
}
