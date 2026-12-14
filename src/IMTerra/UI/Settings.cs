using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;
using System.Xml.Serialization;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Las clases de opciones se muestran en el SettingsPanel (DisplayName/Category/Description en castellano;
    // EnabledIf y Limits para activar opciones y limitar valores)
    // y se guardan en %APPDATA%\IMTerra\config.xml

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum Marcador { Ninguno, Cruz, Punto, [Description("Círculo")] Circulo }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoEtiquetado { [Description("Automático por separación")] Automatico, Manual, [Description("Líneas de dirección")] LineasDeDireccion, [Description("Automático alineado")] AutomaticoAlineado }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum PosicionAutomatica { Extremos, [Description("Cada intervalo")] Intervalo }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum DibujoSuperficie { Nada, [Description("Triángulos (caras 3D)")] Triangulos, [Description("Líneas")] Lineas, Contorno }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum EntidadCurva { [Description("Polilínea")] Polilinea, [Description("Polilínea 3D")] Polilinea3D }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OperacionImportar { [Description("Añadir")] Anadir, [Description("Reemplazar puntos de la capa")] ReemplazarCapa, [Description("Mezclar (solo los puntos nuevos)")] Mezclar }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum BordesVial { Ambos, Izquierdo, Derecho, [Description("Más cercano")] MasCercano }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenTerreno { [Description("Superficie actual")] Superficie, [Description("Curvas de nivel del dibujo")] Curvas }

    /// <summary>Destino de un listado (spec 009).</summary>
    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ListingDestination
    {
        [Description("Ventana")] Ventana,
        [Description("Tabla en el dibujo")] Tabla,
        [Description("Fichero CSV (Excel)")] Csv,
        [Description("Listado de texto (.PRN)")] Texto
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SentidoPerfil
    {
        [Description("Como la polilínea (de su inicio a su final)")] Polilinea,
        [Description("Invertido (del final al inicio)")] Invertido,
        [Description("Extremo más cercano al clic al designar")] Designado,
        [Description("Elegir el origen después de designar")] Elegir,
        /// <summary>Ya no se ofrece; se conserva para leer configuraciones antiguas.</summary>
        [Description("De oeste a este (o de sur a norte)"), Browsable(false)] OesteEste
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum AcabadoVial { [Description("Sólo arcos tangentes (polilínea 2D suave)")] Arcos, [Description("Polilínea 3D con cota del terreno")] Polilinea3D, [Description("Polilínea 2D de rectas")] Polilinea2D }

    public class PointDrawOptions
    {
        [Category("1. Dibujo"), DisplayName("Capa de puntos"), Description("Capa donde se insertan los bloques de punto (ITCP_PUNTO).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "ITCP-PUNTOS";

        [Category("1. Dibujo"), DisplayName("Altura de texto"), Description("Altura de los atributos (también escala el símbolo del punto).")]
        public double TextHeight { get; set; } = 0.5;

        [Category("1. Dibujo"), DisplayName("Dibujar en 3D"), Description("Inserta el punto a su cota. Si no, en el plano Z=0 (la cota se guarda igualmente).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Draw3D { get; set; } = true;

        [Category("1. Dibujo"), DisplayName("Decimales de cota"), Description("Decimales con que se muestra la cota en el atributo; la cota exacta se guarda igualmente.")]
        public int DecimalsZ { get; set; } = 2;

        [Category("2. Atributos visibles"), DisplayName("Mostrar nombre"), Description("Muestra el número o nombre del punto encima del símbolo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ShowName { get; set; } = true;

        [Category("2. Atributos visibles"), DisplayName("Mostrar cota"), Description("Muestra la cota del punto junto al símbolo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ShowZ { get; set; } = true;

        [Category("2. Atributos visibles"), DisplayName("Mostrar código"), Description("Muestra el código del punto (p. ej. ARQ, TN, BORDE) debajo de la cota.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ShowCode { get; set; } = true;

        [Category("3. Importación"), DisplayName("Operación"), Description("Añadir a los puntos existentes o borrar antes los puntos de la capa.")]
        public OperacionImportar Operation { get; set; } = OperacionImportar.Anadir;

        [Category("3. Importación"), DisplayName("Prefijo de nombre"), Description("Prefijo para puntos sin nombre.")]
        public string NamePrefix { get; set; } = "";

        [Category("3. Importación"), DisplayName("Zoom a los puntos"), Description("Al terminar, encuadra la vista en los puntos importados.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ZoomAfter { get; set; } = true;

        [Category("3. Importación"), DisplayName("Cota desde superficie si falta"), Description("Si el punto no tiene Z se toma de la superficie actual.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ZFromSurface { get; set; } = true;
    }

    public class ExportOptions
    {
        public string Fields { get; set; } = "NXYZC";
        public FieldSeparator Separator { get; set; } = FieldSeparator.Espacios;
        [TypeConverter(typeof(SiNoConverter))]
        public bool DecimalComma { get; set; }
        public int DecimalsXY { get; set; } = 3;
        public int DecimalsZ { get; set; } = 3;
        [TypeConverter(typeof(SiNoConverter))]
        public bool Header { get; set; }
        public int StartNumber { get; set; } = 1;
        [TypeConverter(typeof(SiNoConverter))]
        public bool IncludeAllEntities { get; set; } = true;
        [TypeConverter(typeof(SiNoConverter))]
        public bool TextAsZ { get; set; }
        [TypeConverter(typeof(SiNoConverter))]
        public bool RemoveDuplicates { get; set; } = true;
        public string LastFile { get; set; } = "";
    }

    /// <summary>
    /// Listados de puntos y perfiles (spec 009): qué columnas, con qué formato y adónde van (ventana, tabla en el dibujo, CSV
    /// o texto). Los valores por defecto son los del listado de el programa de referencia (3 decimales con punto; tabla de 100 líneas).
    /// </summary>
    public class ListingOptions
    {
        [Category("1. Destino"), DisplayName("Destino del listado"), Description("Dónde se pone el listado: una ventana, una tabla en el dibujo, un fichero CSV para Excel o un listado de texto de ancho fijo como el de el programa de referencia.")]
        public ListingDestination Destination { get; set; } = ListingDestination.Ventana;

        [Category("2. Puntos"), DisplayName("Campos y orden"), Description("Letras de las columnas, en orden: N nombre, X, Y, Z coordenadas, C código. Por ejemplo NXYZC (como el programa de referencia) o NZC. Los puntos se ordenan por nombre.")]
        public string PointFields { get; set; } = "NXYZC";

        [Category("3. Perfiles"), DisplayName("Distancia acumulada"), Description("Añade al perfil longitudinal la columna Distancia (desde el primer punto). Por defecto sólo salen las columnas de el programa de referencia: P.K., Cota, Parcial, Pendiente y Código.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ProfileDistance { get; set; } = false;

        [Category("3. Perfiles"), DisplayName("Desnivel del tramo"), Description("Añade al perfil longitudinal la columna Desnivel (cota del punto siguiente menos la de la fila). Parcial, desnivel y pendiente son los del tramo que empieza en cada fila.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ProfileDrop { get; set; } = false;

        [Category("3. Perfiles"), DisplayName("Pendiente en %"), Description("Sí: porcentaje (4 decimales). No: tanto por uno con 6 decimales, como el programa de referencia.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SlopePercent { get; set; } = false;

        [Category("4. Formato"), DisplayName("Decimales de X, Y y distancias"), Description("Decimales de las coordenadas X e Y y de las distancias, cotas y desniveles de los perfiles.")]
        [Limits(0, 8)]
        public int DecimalsXY { get; set; } = 3;

        [Category("4. Formato"), DisplayName("Decimales de Z"), Description("Decimales de las cotas de los puntos.")]
        [Limits(0, 8)]
        public int DecimalsZ { get; set; } = 3;

        [Category("4. Formato"), DisplayName("Coma decimal"), Description("Sí: 257,836. No: 257.836. Vale para la ventana, la tabla, el CSV y el listado de texto, para que den las mismas cifras.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DecimalComma { get; set; } = false;

        [Category("5. Tabla en el dibujo"), DisplayName("Líneas por tabla"), Description("Si el listado tiene más filas, se reparte en varias tablas contiguas de este número de líneas (como «Líneas» de Rotular Puntos). 0 = una sola tabla.")]
        [Limits(0, 100000)]
        public int LinesPerTable { get; set; } = 100;

        [Category("5. Tabla en el dibujo"), DisplayName("Altura del texto (m)"), Description("Altura del texto de la tabla. Se aplica a las celdas de la tabla y a los textos del respaldo; con 0 manda el estilo de tabla.")]
        [Limits(0, 1000)]
        public double TextHeight { get; set; } = 2.5;

        [Category("5. Tabla en el dibujo"), DisplayName("Capa"), Description("Capa de la tabla (se crea si no existe).")]
        public string Layer { get; set; } = "ITCP-LISTADOS";

        [Category("5. Tabla en el dibujo"), DisplayName("Estilo de tabla"), Description("Nombre del estilo de tabla del dibujo; vacío = el estilo actual.")]
        public string TableStyle { get; set; } = "";

        [Category("6. Ficheros"), DisplayName("Separador del CSV"), Description("Separador de campos del CSV. Con coma decimal y separador «Coma» se usa punto y coma para no partir las cifras.")]
        public FieldSeparator CsvSeparator { get; set; } = FieldSeparator.PuntoYComa;

        [Category("6. Ficheros"), DisplayName("Cabecera en el CSV"), Description("Primera línea del CSV con el nombre de las columnas.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CsvHeader { get; set; } = true;

        [Browsable(false)]
        public string LastFolder { get; set; } = "";
    }

    /// <summary>
    /// Dibujo a partir de códigos de punto (spec 010): BDC, sufijos, prefijos, rango, escala de bloques y qué hacer al repetir. Los valores
    /// por defecto son los del diálogo «Dibujar a partir de Códigos» de el programa de referencia (sufijos y prefijos activados, borrar capas, escala 1000).
    /// </summary>
    public class CodeOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero BDC"), Description("Base de datos de códigos en el formato de el programa de referencia (.BDC). Vacío: se usa la de el programa de referencia (Config\\idioma\\Puntos\\REF.BDC) y, si no hay, una BDC de ejemplo de IM-Terra que se crea en la carpeta de datos y se puede editar a mano.")]
        public string BdcPath { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Carpeta de bloques"), Description("Carpeta con los dibujos .dwg de los bloques de la BDC (se buscan también en sus subcarpetas, p. ej. Planta\\Vegetacion). Vacío: la de el programa de referencia si está instalado.")]
        public string BlocksFolder { get; set; } = "";

        [Category("2. Puntos"), DisplayName("Punto inicial"), Description("Primer número de punto que se procesa; vacío = desde el primero. Solo dígitos.")]
        public string RangeFrom { get; set; } = "";

        [Category("2. Puntos"), DisplayName("Punto final"), Description("Último número de punto que se procesa; vacío = hasta el último. Solo dígitos.")]
        public string RangeTo { get; set; } = "";

        [Category("2. Puntos"), DisplayName("Conjuntos alfanuméricos"), Description("Sí: además de los puntos de nombre numérico se procesan, por separado, los de cada prefijo de letras (A1, A2…, B1…); una línea nunca pasa de un conjunto a otro. Sin rango, entran siempre.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AlphaSets { get; set; } = false;

        [Category("2. Puntos"), DisplayName("Solo el código"), Description("Código de una fila de la BDC (por ejemplo BT o BR*) para dibujar solo ese; vacío = todos los códigos.")]
        public string OnlyCode { get; set; } = "";

        [Category("3. Líneas"), DisplayName("Considerar sufijos"), Description("Sí: ' I' inicia una línea, ' F' la termina, ' C' la cierra y los de arco la curvan; un código sin inicio no abre línea. No: una línea por código con todos sus puntos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseSuffixes { get; set; } = true;

        [Category("3. Líneas"), DisplayName("Considerar prefijos"), Description("Sí: si el código empieza por un número y no está en la BDC (1CAMINO, 2CAMINO) se busca sin él y cada prefijo forma su propia línea.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UsePrefixes { get; set; } = true;

        [Category("3. Líneas"), DisplayName("Dibujar arcos"), Description("Sí: tres puntos seguidos con los sufijos de arco inicial, medio y final se dibujan como un arco (dos tramos con curvatura).")]
        [EnabledIf(nameof(UseSuffixes), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool BuildArcs { get; set; } = true;

        [Category("4. Sufijos"), DisplayName("Inicio de línea"), Description("Sufijo que abre una línea (por defecto I, como el programa de referencia). No distingue mayúsculas.")]
        public string SuffixStart { get; set; } = "I";

        [Category("4. Sufijos"), DisplayName("Final de línea"), Description("Sufijo que termina una línea (por defecto F).")]
        public string SuffixEnd { get; set; } = "F";

        [Category("4. Sufijos"), DisplayName("Cierre de línea"), Description("Sufijo que cierra una línea (por defecto C).")]
        public string SuffixClose { get; set; } = "C";

        [Category("4. Sufijos"), DisplayName("Arco: punto inicial"), Description("Sufijo del punto inicial de un arco (por defecto CI).")]
        public string SuffixArcStart { get; set; } = "CI";

        [Category("4. Sufijos"), DisplayName("Arco: punto medio"), Description("Sufijo del punto medio de un arco (por defecto CC).")]
        public string SuffixArcMid { get; set; } = "CC";

        [Category("4. Sufijos"), DisplayName("Arco: punto final"), Description("Sufijo del punto final de un arco (por defecto CF).")]
        public string SuffixArcEnd { get; set; } = "CF";

        [Category("4. Sufijos"), DisplayName("Arco: cierre"), Description("Sufijo que cierra la línea tras un arco repitiendo el primer vértice (por defecto CP).")]
        public string SuffixArcClose { get; set; } = "CP";

        [Category("5. Dibujo"), DisplayName("Escala de bloques"), Description("Escala del dibujo (1:1000 por defecto): los bloques se insertan con el factor de planta de la BDC × escala / 1000.")]
        [Limits(1, 1000000)]
        public double BlockScale { get; set; } = 1000;

        [Category("5. Dibujo"), DisplayName("Borrar capas"), Description("Sí: antes de dibujar se borran las polilíneas e inserciones de las capas de los códigos procesados (también las dibujadas a mano; no las líneas ni círculos). No: se acumulan.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool EraseLayers { get; set; } = true;

        [Category("5. Dibujo"), DisplayName("Dibujar al importar puntos"), Description("Sí: ITPUNIMP dibuja por códigos los puntos recién importados.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawAfterImport { get; set; } = false;

        [Browsable(false)]
        public string LastFolder { get; set; } = "";

        /// <summary>Sufijos con los valores de las opciones.</summary>
        public CodeSuffixes ToSuffixes() => new CodeSuffixes
        {
            Start = SuffixStart, End = SuffixEnd, Close = SuffixClose, ArcStart = SuffixArcStart, ArcMid = SuffixArcMid, ArcEnd = SuffixArcEnd, ArcClose = SuffixArcClose
        };

        /// <summary>Opciones del núcleo para preparar el dibujo.</summary>
        public CodePlanOptions ToPlanOptions() => new CodePlanOptions
        {
            UseSuffixes = UseSuffixes, UsePrefixes = UsePrefixes, AlphaSets = AlphaSets, Suffixes = ToSuffixes(),
            From = RangeFrom, To = RangeTo, OnlyCode = OnlyCode, BlockScale = BlockScale, BuildArcs = BuildArcs
        };
    }

    public class ImportFormatOptions
    {
        public string Fields { get; set; } = "NXYZC";
        public FieldSeparator Separator { get; set; } = FieldSeparator.Espacios;
        [TypeConverter(typeof(SiNoConverter))]
        public bool DecimalComma { get; set; }
        public int SkipLines { get; set; }
        public string LastFile { get; set; } = "";
    }

    public class SurfaceCreateOptions
    {
        [Category("1. Triangulación"), DisplayName("Longitud máxima de lado"), Description("0 = sin límite. Elimina triángulos con lados mayores (bordes y huecos).")]
        public double MaxEdgeLength { get; set; } = 50;

        [Category("1. Triangulación"), DisplayName("Eliminar triángulos planos"), Description("Útil al triangular curvas de nivel.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool RemoveFlat { get; set; } = false;

        [Category("1. Triangulación"), DisplayName("Longitud máxima solo en el borde"), Description("Sí: la longitud máxima solo descarta triángulos exteriores (los del borde y los que van quedando al descubierto), como el programa de referencia. No: descarta también los interiores.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool MaxEdgeExteriorOnly { get; set; } = true;

        [Category("1. Triangulación"), DisplayName("Longitud mínima entre puntos"), Description("0 = sin filtro. De dos puntos a menos de esta distancia (m) se descarta el posterior.")]
        public double MinEdgeLength { get; set; } = 0;

        [Category("1. Triangulación"), DisplayName("Tolerancia de duplicados"), Description("Puntos más próximos que esta distancia (m) se consideran el mismo; se conserva uno.")]
        public double DuplicateTolerance { get; set; } = 0.001;

        [Category("1. Triangulación"), DisplayName("Ignorar puntos de cota 0"), Description("Sí: se descartan los puntos con cota exactamente 0 (siempre se avisa de ellos).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IgnoreZeroPoints { get; set; } = false;

        [Category("1. Triangulación"), DisplayName("Limitar a una ventana"), Description("Sí: tras la selección se piden dos esquinas y solo se usan los puntos que quedan dentro.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseWindow { get; set; } = false;

        [Category("4. Roturas, contorno e islas"), DisplayName("Capas de líneas de rotura"), Description("Nombres de capa separados por «;». Las polilíneas (2D con su elevación, 3D), líneas y arcos de esas capas son líneas de rotura: cada tramo será una arista de la superficie. Los cruces entre roturas reciben un vértice y se avisan. Vacío = ninguna.")]
        public string BreakLayers { get; set; } = "";

        [Category("4. Roturas, contorno e islas"), DisplayName("Usar los vértices de las roturas"), Description("Sí: los vértices de las roturas pasan a ser vértices de la superficie. No: solo valen los tramos que se apoyan en puntos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IncludeBreakVertices { get; set; } = true;

        [Category("4. Roturas, contorno e islas"), DisplayName("Capa del contorno"), Description("Una sola polilínea cerrada: se descartan los triángulos que quedan fuera. Vacío = sin contorno.")]
        public string ContourLayer { get; set; } = "";

        [Category("4. Roturas, contorno e islas"), DisplayName("Capas de islas"), Description("Nombres de capa separados por «;» con polilíneas cerradas: se descartan los triángulos que quedan dentro (las que se tocan se tratan como una). Vacío = sin islas.")]
        public string IslandLayers { get; set; } = "";

        [Category("2. Polilíneas"), DisplayName("Densificar polilíneas cada (m)"), Description("Añade vértices intermedios a polilíneas y curvas de nivel. 0 = sólo vértices.")]
        public double Densify { get; set; } = 0;

        [Category("2. Polilíneas"), DisplayName("Discretizar arcos cada (m)"), Description("Los arcos y círculos se convierten en vértices cada esta distancia.")]
        public double ArcStep { get; set; } = 1;

        [Category("2. Polilíneas"), DisplayName("Distancia mínima entre vértices"), Description("Filtra vértices muy próximos de las curvas de nivel (0 = todos).")]
        public double MinVertexDistance { get; set; } = 0;

        [Category("3. Resultado"), DisplayName("Dibujar"), Description("Representación de la superficie creada.")]
        public DibujoSuperficie Draw { get; set; } = DibujoSuperficie.Nada;
    }

    public class SurfaceDrawOptions
    {
        [DisplayName("Representación"), Description("Cómo se dibuja la superficie: caras 3D, líneas de los triángulos o sólo el contorno.")]
        public DibujoSuperficie Mode { get; set; } = DibujoSuperficie.Triangulos;

        [DisplayName("Capa"), Description("Capa del dibujo donde se crean las entidades. Se puede escribir una nueva o designar un objeto.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "ITCP-SUPERFICIE";

        [DisplayName("Limpiar capa"), Description("Borra antes lo que haya en esa capa para no duplicar el dibujo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayer { get; set; } = true;

        [DisplayName("Paso de malla (celdas)"), Description("Para mallas: dibujar 1 de cada N celdas.")]
        public int GridStep { get; set; } = 1;

        [DisplayName("Máximo de caras"), Description("Si se supera, se pide confirmación.")]
        public int MaxFaces { get; set; } = 300000;
    }

    public class ContourOptions
    {
        [Category("1. Capas"), DisplayName("Capa normales"), Description("Capa de las curvas de nivel normales (no directoras).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string LayerNormal { get; set; } = "Cv_1m";

        [Category("1. Capas"), DisplayName("Color normales (ACI)"), Description("Color de la capa de curvas normales si hay que crearla.")]
        public short ColorNormal { get; set; } = 4;

        [Category("1. Capas"), DisplayName("Capa directoras"), Description("Capa de las curvas directoras (cada cierto número de normales).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string LayerMaster { get; set; } = "Cv_5m";

        [Category("1. Capas"), DisplayName("Color directoras (ACI)"), Description("Color de la capa de curvas directoras si hay que crearla.")]
        public short ColorMaster { get; set; } = 3;

        [Category("1. Capas"), DisplayName("Limpiar capas"), Description("Borra las curvas existentes en esas capas antes de curvar.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CleanLayers { get; set; } = false;

        [Category("2. Intervalos"), DisplayName("Equidistancia normales"), Description("Separación en cota entre curvas normales (m).")]
        public double Interval { get; set; } = 1;

        [Category("2. Intervalos"), DisplayName("Equidistancia directoras"), Description("Separación en cota entre curvas directoras (m); debe ser múltiplo de la de normales.")]
        public double MasterInterval { get; set; } = 5;

        [Category("3. Cotas"), DisplayName("Rango automático"), Description("Curva toda la superficie, de su cota mínima a la máxima. Desmárquelo para limitar el rango.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AutoRange { get; set; } = true;

        [Category("3. Cotas"), DisplayName("Cota mínima"), Description("Primera cota a curvar (sólo sin rango automático).")]
        [EnabledIf(nameof(AutoRange), false), Limits(-100000, 100000)]
        public double MinZ { get; set; }

        [Category("3. Cotas"), DisplayName("Cota máxima"), Description("Última cota a curvar (sólo sin rango automático).")]
        [EnabledIf(nameof(AutoRange), false), Limits(-100000, 100000)]
        public double MaxZ { get; set; }

        [Category("4. Dibujo"), DisplayName("Dibujar como"), Description("Polilínea a la cota de la curva (elevación) o polilínea 3D.")]
        public EntidadCurva Entity { get; set; } = EntidadCurva.Polilinea;

        [Category("4. Dibujo"), DisplayName("Longitud mínima de curva"), Description("Descarta curvas más cortas (m).")]
        public double MinLength { get; set; } = 0;
    }

    public class LabelOptions
    {
        [Category("1. Texto"), DisplayName("Decimales"), Description("Número de decimales del texto.")]
        public int Decimals { get; set; } = 0;

        [Category("1. Texto"), DisplayName("Altura de texto"), Description("Altura del texto en unidades del dibujo (m).")]
        public double TextHeight { get; set; } = 1.2;

        [Category("1. Texto"), DisplayName("Capa de etiquetas"), Description("Capa donde se crean las etiquetas; «Borrar etiquetas» trabaja sobre esta capa.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "CV-COTAS";

        [Category("1. Texto"), DisplayName("Estilo de texto"), Description("Estilo de texto del dibujo; si no existe se crea con Arial.")]
        public string TextStyle { get; set; } = "ARIAL";

        [Category("1. Texto"), DisplayName("Máscara de fondo"), Description("Oculta la curva bajo el texto sin partirla (MText con fondo).")]
        [TypeConverter(typeof(SiNoConverter))]
        [EnabledIf(nameof(BreakCurve), false)]
        public bool Mask { get; set; } = true;

        [Category("1. Texto"), DisplayName("Aire de la máscara (x altura)"), Description("Margen libre entre el texto y el borde del fondo que tapa la curva, en múltiplos de la altura de texto (0 = justo al texto).")]
        [EnabledIf(nameof(Mask), true), Limits(0, 2)]
        public double MaskGap { get; set; } = 0.05;

        [Category("1. Texto"), DisplayName("Partir curva"), Description("Corta la curva en el hueco de la etiqueta (como el programa de referencia con polilíneas).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool BreakCurve { get; set; } = false;

        [Category("1. Texto"), DisplayName("Margen del hueco (x altura)"), Description("Espacio libre a cada lado de la etiqueta al partir la curva, en múltiplos de la altura de texto.")]
        [EnabledIf(nameof(BreakCurve), true)]
        public double GapFactor { get; set; } = 0.3;

        [Category("1. Texto"), DisplayName("Separador decimal coma"), Description("Escribe 125,50 en lugar de 125.50.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DecimalComma { get; set; } = false;

        [Category("1. Texto"), DisplayName("Orientar hacia cota superior"), Description("La parte superior del texto mira pendiente arriba (requiere superficie actual). Si no, siempre legible.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Uphill { get; set; } = false;

        [Category("2. Curvas"), DisplayName("Capas de curvas"), Description("Capas cuyas curvas se etiquetan. Marque varias o designe curvas en el dibujo.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string CurveLayers { get; set; } = "Cv_5m";

        [Category("2. Curvas"), DisplayName("Sólo múltiplos de"), Description("Etiquetar sólo curvas cuya cota sea múltiplo de este valor (0 = todas).")]
        public double OnlyMultiplesOf { get; set; } = 0;

        [Category("0. Modo"), DisplayName("Modo"), Description("Automático por separación: etiquetas repartidas a lo largo de cada curva. Automático alineado: en columnas sobre líneas de dirección automáticas. Manual: designando la curva en cada punto. Líneas de dirección: donde las líneas que trace cortan las curvas.")]
        public ModoEtiquetado Mode { get; set; } = ModoEtiquetado.Automatico;

        [Category("0. Modo"), DisplayName("Automático: posición"), Description("Una etiqueta en cada extremo de la curva o repartidas a lo largo de ella cada cierto intervalo.")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.Automatico)]
        public PosicionAutomatica AutoPosition { get; set; } = PosicionAutomatica.Intervalo;

        [Category("0. Modo"), DisplayName("Automático: intervalo (m)"), Description("Distancia aproximada entre etiquetas a lo largo de la curva.")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.Automatico), EnabledIf(nameof(AutoPosition), PosicionAutomatica.Intervalo)]
        public double AutoInterval { get; set; } = 150;

        [Category("0. Modo"), DisplayName("Automático: longitud mínima"), Description("No se etiquetan curvas más cortas (m).")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.Automatico)]
        public double MinCurveLength { get; set; } = 20;

        [Category("0. Modo"), DisplayName("Alineado: separación entre columnas (m)"), Description("Automático alineado: distancia aproximada entre columnas de etiquetas. Cada columna sigue una línea de máxima pendiente y se corta al acercarse a otra a menos de la mitad de esta distancia.")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.AutomaticoAlineado)]
        public double AlignSpacing { get; set; } = 50;

        [Category("0. Modo"), DisplayName("Alineado: dirección de las líneas (grados)"), Description("0 = automática: las columnas siguen las líneas de máxima pendiente del terreno, del pie a la coronación (necesita superficie actual). Otro valor: rectas paralelas con ese ángulo, antihorario desde el este.")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.AutomaticoAlineado), Limits(-360, 360)]
        public double AlignAngle { get; set; } = 0;

        [Category("0. Modo"), DisplayName("Alineado: etiquetar también por los caminos"), Description("Además de las columnas, etiqueta las curvas donde cruzan el eje de cada camino o pista (en medio de sus dos bordes), para encontrar la cota siguiendo el camino.")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.AutomaticoAlineado)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LabelRoads { get; set; } = true;

        [Category("0. Modo"), DisplayName("Capas de bordes de caminos"), Description("Capas donde están dibujados los bordes de caminos y pistas. También se usan los bordes de viales delineados con ITCP.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor)), EnabledIf(nameof(Mode), ModoEtiquetado.AutomaticoAlineado), EnabledIf(nameof(LabelRoads), true)]
        public string RoadLayers { get; set; } = "caminos,CAMINOS ASFALTADOS";

        [Category("0. Modo"), DisplayName("Desplazamiento máximo para no solapar (m)"), Description("Si una etiqueta tapa otra (zonas muy verticales, curvas muy juntas), se desplaza a lo largo de su curva hasta esta distancia buscando sitio, hacia donde las curvas se separan; si no lo hay, se omite.")]
        [EnabledIf(nameof(AvoidOverlap), true)]
        public double MaxShift { get; set; } = 10;

        [Category("0. Modo"), DisplayName("No pisar cotas ni textos"), Description("Modos automáticos: si una etiqueta tapa una cota situada u otro texto, se desplaza a lo largo de la curva (en el alineado se omite, para no romper la columna).")]
        [EnabledIf(nameof(Mode), ModoEtiquetado.Automatico, ModoEtiquetado.AutomaticoAlineado)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AvoidOverlap { get; set; } = true;
    }

    public class SpotOptions
    {
        [Category("1. Cota"), DisplayName("Altura de texto"), Description("Altura del texto en unidades del dibujo (m).")]
        public double TextHeight { get; set; } = 1.2;

        [Category("1. Cota"), DisplayName("Decimales"), Description("Número de decimales del texto.")]
        public int Decimals { get; set; } = 2;

        [Category("1. Cota"), DisplayName("Capa"), Description("Capa del dibujo donde se crean las entidades. Se puede escribir una nueva o designar un objeto.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "CV-COTAS";

        [Category("1. Cota"), DisplayName("Estilo de texto"), Description("Estilo de texto del dibujo; si no existe se crea con Arial.")]
        public string TextStyle { get; set; } = "ARIAL";

        [Category("1. Cota"), DisplayName("Marcador"), Description("Símbolo en el punto acotado. Se borra junto con la cota.")]
        public Marcador Marker { get; set; } = Marcador.Cruz;

        [Category("1. Cota"), DisplayName("Tamaño de marcador"), Description("Tamaño de la cruz o diámetro del círculo (m).")]
        [EnabledIf(nameof(Marker), Marcador.Cruz, Marcador.Circulo)]
        public double MarkerSize { get; set; } = 0.6;

        [Category("1. Cota"), DisplayName("Desplazamiento X (x altura)"), Description("Separación horizontal del texto respecto al punto, en múltiplos de la altura de texto.")]
        [Limits(-100, 100)]
        public double OffsetX { get; set; } = 0.6;

        [Category("1. Cota"), DisplayName("Desplazamiento Y (x altura)"), Description("Separación vertical del texto respecto al punto, en múltiplos de la altura de texto.")]
        [Limits(-100, 100)]
        public double OffsetY { get; set; } = 0.3;

        [Category("1. Cota"), DisplayName("Ángulo (grados)"), Description("Giro del texto (y de su desplazamiento) en sentido antihorario.")]
        [Limits(-360, 360)]
        public double Angle { get; set; } = 0;

        [Category("1. Cota"), DisplayName("Máscara de fondo"), Description("Tapa con el color de fondo lo que queda debajo del texto, sin partir otras entidades.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Mask { get; set; } = false;

        [Category("1. Cota"), DisplayName("Aire de la máscara (x altura)"), Description("Margen libre entre el texto de la cota y el borde del fondo, en múltiplos de la altura de texto (0 = justo al texto).")]
        [EnabledIf(nameof(Mask), true), Limits(0, 2)]
        public double MaskGap { get; set; } = 0.15;

        [Category("1. Cota"), DisplayName("Separador decimal coma"), Description("Escribe 125,50 en lugar de 125.50.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DecimalComma { get; set; } = false;

        [Category("2. Rejilla"), DisplayName("Separación (m)"), Description("Opción Rejilla: una cota en cada nodo de la rejilla.")]
        public double GridSpacing { get; set; } = 25;

        [Category("2. Rejilla"), DisplayName("Variación aleatoria (m)"), Description("Desplaza cada nodo de la rejilla al azar hasta esta distancia para que las cotas no queden alineadas. 0 = rejilla exacta.")]
        public double GridJitter { get; set; } = 0;

        [Category("1. Cota"), DisplayName("Evitar cotas exactas"), Description("Rejilla, Zona, Auto y Pistas: si la cota sale redonda (928.00) se busca un punto cercano que no lo sea; las cotas redondas ya las dan las curvas de nivel.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AvoidExact { get; set; } = true;

        [Category("1. Cota"), DisplayName("No pisar textos"), Description("Rejilla, Zona, Auto y Pistas: la cota se mueve un poco si su texto o su marcador tapan una etiqueta de curva u otro texto; si no hay sitio, se omite.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AvoidOverlap { get; set; } = true;

        [Category("1. Cota"), DisplayName("Radio de ajuste (m)"), Description("Distancia máxima a la que se puede mover una cota para evitar una cota exacta o un solape.")]
        public double AdjustRadius { get; set; } = 2;

        [Category("3. Zona / Automático"), DisplayName("Pendiente máxima (%)"), Description("Opciones Zona y Auto: sólo se colocan cotas donde el terreno tiene menos pendiente que este valor.")]
        public double AutoMaxSlope { get; set; } = 5;

        [Category("3. Zona / Automático"), DisplayName("Separación mínima (m)"), Description("Distancia mínima entre cotas (también respecto a las cotas ya situadas).")]
        public double AutoSpacing { get; set; } = 30;

        [Category("3. Zona / Automático"), DisplayName("Radio llano (m)"), Description("El terreno debe ser llano en este radio alrededor de la cota (evita cotas en bordes de talud). 0 = automático (separación / 6).")]
        public double AutoFlatRadius { get; set; } = 0;

        [Category("3. Zona / Automático"), DisplayName("Máximo de cotas"), Description("Límite de cotas por ejecución, para no saturar el plano.")]
        public int AutoMaxCount { get; set; } = 300;

        [Category("3. Zona / Automático"), DisplayName("Respetar cotas existentes"), Description("No coloca cotas a menos de la separación de las ya situadas con ITCOTAS en la misma capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AutoAvoidExisting { get; set; } = true;

        [Category("4. Pistas y caminos"), DisplayName("Detectar pistas"), Description("Zona/Auto: añade cotas en pistas, caminos y bermas (franjas estrechas casi planas en terreno más inclinado).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AutoRoads { get; set; } = true;

        [Category("4. Pistas y caminos"), DisplayName("Pendiente máxima de pista (%)"), Description("Incluida la pendiente longitudinal (rampas).")]
        [EnabledIf(nameof(AutoRoads), true)]
        public double AutoRoadMaxSlope { get; set; } = 12;

        [Category("4. Pistas y caminos"), DisplayName("Ancho mínimo de pista (m)"), Description("Franjas llanas más estrechas no se consideran pista.")]
        [EnabledIf(nameof(AutoRoads), true)]
        public double AutoRoadWidth { get; set; } = 4;

        [Category("4. Pistas y caminos"), DisplayName("Contraste con la ladera (%)"), Description("El terreno alrededor debe ser al menos estos puntos más inclinado que la pista. Súbalo si aparecen cotas en laderas.")]
        [EnabledIf(nameof(AutoRoads), true)]
        public double AutoRoadContrast { get; set; } = 10;

        [Category("4. Pistas y caminos"), DisplayName("Separación en pistas (m)"), Description("Distancia entre cotas en pistas (detección automática y opción Pistas). 0 = la separación mínima general.")]
        [EnabledIf(nameof(AutoRoads), true)]
        public double AutoRoadSpacing { get; set; } = 0;
    }

    public class LongProfileOptions
    {
        [Category("0. Terreno"), DisplayName("Terreno"), Description("Superficie actual (REF) o, si no hay REF, las curvas de nivel dibujadas (antiguas o de otras empresas): el perfil pasa por todos los cruces del eje con las curvas y entre ellas se interpola.")]
        public OrigenTerreno Source { get; set; } = OrigenTerreno.Superficie;

        [Category("0. Terreno"), DisplayName("Capas de curvas de nivel"), Description("Capas con las curvas de nivel (con su cota como elevación o en 3D).")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor)), EnabledIf(nameof(Source), OrigenTerreno.Curvas)]
        public string ContourLayers { get; set; } = "Cv_1m,Cv_5m";

        [Category("0. Terreno"), DisplayName("Perfil longitudinal (.LON)"), Description("Si se indica, el perfil es el de este fichero, como Dibujar Perfil Simple de el programa de referencia (spec 064b): no se usa la superficie ni se designa eje, y el PK inicial es el del primer vértice. Vacío: el terreno elegido arriba.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string LonFile { get; set; } = "";

        [Category("1. Muestreo"), DisplayName("Sentido del perfil"), Description("Dónde está el origen (PK 0): en el primer vértice de la polilínea (el sentido en que se dibujó), en el último, en el extremo más cercano al punto donde se pincha la línea al designarla, o el extremo que se pinche después para cada línea.")]
        public SentidoPerfil Direction { get; set; } = SentidoPerfil.Polilinea;

        [Category("1. Muestreo"), DisplayName("Intervalo de muestreo (m)"), Description("0 = sólo vértices y cambios de pendiente.")]
        public double SampleInterval { get; set; } = 5;

        [Category("1. Muestreo"), DisplayName("Incluir cambios de pendiente"), Description("Añade un punto en cada arista de triángulo o celda cortada (perfil exacto).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IncludeBreaks { get; set; } = true;

        [Category("1. Muestreo"), DisplayName("PK inicial"), Description("Punto kilométrico del origen del eje.")]
        [Limits(-10000000, 10000000)]
        public double StartPk { get; set; } = 0;

        [Category("1. Muestreo"), DisplayName("Segunda superficie (opcional)"), Description("Fichero .sup/.xml/.mde/.tif/.asc a comparar (p. ej. terreno modificado).")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SecondSurface { get; set; } = "";

        [Category("2. Dibujo"), DisplayName("Exageración vertical"), Description("Escala vertical / escala horizontal (p. ej. 1:1000 / 1:100 = 10).")]
        public double Exaggeration { get; set; } = 10;

        [Category("2. Dibujo"), DisplayName("Plano de comparación automático"), Description("Elige la cota de la línea de referencia por debajo del punto más bajo del perfil.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AutoDatum { get; set; } = true;

        [Category("2. Dibujo"), DisplayName("Plano de comparación (cota)"), Description("Cota de la línea de referencia del perfil (sólo sin plano automático).")]
        [EnabledIf(nameof(AutoDatum), false), Limits(-100000, 100000)]
        public double Datum { get; set; } = 0;

        [Category("2. Dibujo"), DisplayName("Intervalo de cotas (escala)"), Description("Separación de las marcas de cota en la escala vertical (m).")]
        public double ZTick { get; set; } = 5;

        [Category("2. Dibujo"), DisplayName("Rejilla de cotas"), Description("Dibuja líneas horizontales a cada intervalo de cota.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawGrid { get; set; } = false;

        [Category("2. Dibujo"), DisplayName("Altura de texto"), Description("Altura del texto en unidades del dibujo (m).")]
        public double TextHeight { get; set; } = 2;

        [Category("2. Dibujo"), DisplayName("Estilo de texto"), Description("Estilo de texto del dibujo; si no existe se crea con Arial.")]
        public string TextStyle { get; set; } = "ARIAL";

        [Category("2. Dibujo"), DisplayName("Prefijo de capas"), Description("Las capas del perfil se nombran con este prefijo (p. ej. PERLONG-TERRENO).")]
        public string LayerPrefix { get; set; } = "PERLONG";

        [Category("2. Dibujo"), DisplayName("Separación entre perfiles"), Description("Al dibujar varios perfiles, separación vertical (m).")]
        public double Separation { get; set; } = 30;

        [Category("3. Guitarra"), DisplayName("Intervalo de rotulación (m)"), Description("Distancia entre rótulos de cota y distancia en la guitarra.")]
        public double LabelInterval { get; set; } = 20;

        [Category("3. Guitarra"), DisplayName("Rotular vértices del eje"), Description("Añade rótulos en los vértices del eje además de los del intervalo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LabelVertices { get; set; } = true;

        [Category("3. Guitarra"), DisplayName("Dibujar ordenadas"), Description("Líneas verticales desde el terreno hasta la guitarra en cada rótulo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawOrdinates { get; set; } = true;

        [Category("3. Guitarra"), DisplayName("Fila distancias parciales"), Description("Añade a la guitarra la distancia entre rótulos consecutivos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool PartialDistances { get; set; } = false;

        [Category("3. Guitarra"), DisplayName("Formato PK (0+000)"), Description("Escribe las distancias como PK (0+120) en vez de 120.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool PkFormat { get; set; } = false;

        [Category("3. Guitarra"), DisplayName("Guitarra definida"), Description("Vacío: la guitarra de siempre (cotas, distancias y parciales). Para usar otra, el nombre de una plantilla (simple, REF, Doster, Dosras, colombia, chile) o un fichero .ITGTR (o .GTR de el programa de referencia); se crea y edita con ITGUITARRA. Las filas que dependen de la rasante se rellenan al dibujarla con ITRASANTE.")]
        [Editor(typeof(GuitarOpenEditor), typeof(UITypeEditor))]
        public string GuitarSpec { get; set; } = "";

        [Category("4. Varios"), DisplayName("Prefijo de nombre"), Description("Nombre de cada perfil: prefijo + número.")]
        public string NamePrefix { get; set; } = "P-";

        [Category("4. Varios"), DisplayName("Exportar CSV"), Description("Guarda también los datos del perfil en un fichero CSV para Excel.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ExportCsv { get; set; } = false;

        [Category("4. Varios"), DisplayName("Listado"), Description("Al terminar, lista el perfil con las opciones de «Listado» (ITPUNLIST / ITPERLIST): ventana, tabla en el dibujo, CSV o texto. Con varias superficies se lista la primera.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Listing { get; set; } = false;

        [Category("5. Intersecciones"), DisplayName("Cruces con otros perfiles"), Description("Al designar varias líneas, cada perfil marca dónde lo cortan las demás, con su nombre.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool MarkOtherAxes { get; set; } = true;

        [Category("5. Intersecciones"), DisplayName("Capas a marcar"), Description("Líneas que se marcan donde cortan al eje: otros perfiles, límite de cantera, caminos, parcelas... Cada cruce es una línea vertical en el perfil, del color de la línea cortada (el de su capa si es PorCapa) y rotulada con el nombre de su capa.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string MarkLayers { get; set; } = "";

        [Category("5. Intersecciones"), DisplayName("Rotular PK y cota del cruce"), Description("Añade al rótulo de cada cruce su PK y la cota del terreno.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool MarkDetails { get; set; } = true;
    }

    public class CrossOptions
    {
        [Category("0. Terreno"), DisplayName("Terreno"), Description("Superficie actual (REF) o, si no hay REF, las curvas de nivel dibujadas: cada transversal pasa por sus cruces con las curvas y entre ellas se interpola.")]
        public OrigenTerreno Source { get; set; } = OrigenTerreno.Superficie;

        [Category("0. Terreno"), DisplayName("Capas de curvas de nivel"), Description("Capas con las curvas de nivel (con su cota como elevación o en 3D).")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor)), EnabledIf(nameof(Source), OrigenTerreno.Curvas)]
        public string ContourLayers { get; set; } = "Cv_1m,Cv_5m";

        [Category("1. Estaciones"), DisplayName("Sentido del eje"), Description("Dónde está el origen (PK 0) del eje: en su primer vértice, en el último, en el extremo más cercano al punto donde se pincha el eje al designarlo, o el extremo que se pinche después. Al invertirlo se cambian también la izquierda y la derecha.")]
        public SentidoPerfil Direction { get; set; } = SentidoPerfil.Polilinea;

        [Category("1. Estaciones"), DisplayName("Intervalo entre perfiles (m)"), Description("Distancia a lo largo del eje entre perfiles transversales.")]
        public double Interval { get; set; } = 20;

        [Category("1. Estaciones"), DisplayName("Incluir vértices del eje"), Description("Añade un perfil en cada vértice del eje.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IncludeVertices { get; set; } = false;

        [Category("1. Estaciones"), DisplayName("Incluir inicio y final"), Description("Añade perfiles en el primer y el último punto del eje.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IncludeEnds { get; set; } = true;

        [Category("1. Estaciones"), DisplayName("PK inicial"), Description("Punto kilométrico del origen del eje.")]
        [Limits(-10000000, 10000000)]
        public double StartPk { get; set; } = 0;

        [Category("1. Estaciones"), DisplayName("Ancho izquierda (m)"), Description("Longitud del perfil a la izquierda del eje.")]
        public double Left { get; set; } = 25;

        [Category("1. Estaciones"), DisplayName("Ancho derecha (m)"), Description("Longitud del perfil a la derecha del eje.")]
        public double Right { get; set; } = 25;

        [Category("1. Estaciones"), DisplayName("Muestreo (m)"), Description("Distancia entre puntos de cada perfil.")]
        public double SampleInterval { get; set; } = 1;

        [Category("1. Estaciones"), DisplayName("Incluir cambios de pendiente"), Description("Añade un punto en cada arista de triángulo o celda cortada (perfil exacto).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IncludeBreaks { get; set; } = true;

        [Category("1. Estaciones"), DisplayName("Segunda superficie (opcional)"), Description("Fichero .sup/.xml/.mde/.tif/.asc a comparar (p. ej. terreno modificado).")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SecondSurface { get; set; } = "";

        [Category("2. Dibujo"), DisplayName("Exageración vertical"), Description("Escala vertical / escala horizontal.")]
        public double Exaggeration { get; set; } = 1;

        [Category("2. Dibujo"), DisplayName("Altura de texto"), Description("Altura del texto en unidades del dibujo (m).")]
        public double TextHeight { get; set; } = 1;

        [Category("2. Dibujo"), DisplayName("Estilo de texto"), Description("Estilo de texto del dibujo; si no existe se crea con Arial.")]
        public string TextStyle { get; set; } = "ARIAL";

        [Category("2. Dibujo"), DisplayName("Columnas"), Description("Número de perfiles por fila en el cuadro de transversales.")]
        public int Columns { get; set; } = 4;

        [Category("2. Dibujo"), DisplayName("Rotular cada (m)"), Description("Intervalo de rotulación de distancias y cotas en la guitarra.")]
        public double GuitarInterval { get; set; } = 5;

        [Category("2. Dibujo"), DisplayName("Prefijo de capas"), Description("Las capas del perfil se nombran con este prefijo (p. ej. PERLONG-TERRENO).")]
        public string LayerPrefix { get; set; } = "PERTRANS";

        [Category("2. Dibujo"), DisplayName("Dibujar líneas en planta"), Description("Dibuja en planta la traza de cada perfil transversal.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawPlan { get; set; } = true;

        [Category("3. Varios"), DisplayName("Exportar CSV"), Description("Guarda también los datos del perfil en un fichero CSV para Excel.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ExportCsv { get; set; } = false;

        [Category("3. Varios"), DisplayName("Listado"), Description("Al terminar, lista los transversales con las opciones de «Listado» (ITPUNLIST / ITPERLIST): ventana, tabla en el dibujo, CSV o texto.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Listing { get; set; } = false;

        [Category("4. Intersecciones"), DisplayName("Capas a marcar"), Description("Líneas que se marcan donde cortan a cada transversal: perfiles longitudinales, límite de cantera, caminos... Cada cruce es una línea vertical del color de la línea cortada, rotulada con el nombre de su capa.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string MarkLayers { get; set; } = "";

        [Category("4. Intersecciones"), DisplayName("Rotular distancia y cota del cruce"), Description("Añade al rótulo de cada cruce su distancia al eje y la cota del terreno.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool MarkDetails { get; set; } = false;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SinGeorreferencia
    {
        [Description("Preguntar esquina y tamaño de píxel de cada una")] Preguntar,
        [Description("Apilarlas una debajo de otra desde un punto")] Apilar,
        [Description("No insertarlas")] Omitir
    }

    public class ImageOptions
    {
        [Category("1. Inserción"), DisplayName("Capa con el nombre del fichero"), Description("Como en los planos de INGEMISUR: cada ortofoto en su capa.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LayerFromFile { get; set; } = true;

        [Category("1. Inserción"), DisplayName("Capa (si no)"), Description("Capa de las imágenes cuando no se usa el nombre del fichero.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        [EnabledIf(nameof(LayerFromFile), false)]
        public string Layer { get; set; } = "ITCP-IMAGENES";

        [Category("1. Inserción"), DisplayName("Enviar al fondo"), Description("Coloca las imágenes detrás del resto del dibujo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SendToBack { get; set; } = true;

        [Category("1. Inserción"), DisplayName("Imágenes sin georreferencia"), Description("Qué hacer con las imágenes elegidas que no tienen fichero de mundo ni GeoTIFF (como IMAGESATTACH de GeoRefImg: una debajo de otra).")]
        public SinGeorreferencia WithoutWorld { get; set; } = SinGeorreferencia.Apilar;

        [Category("2. Fichero de mundo"), DisplayName("Tolerancia de las comprobaciones"), Description("Diferencia relativa admitida entre el tamaño de píxel en X e Y (0,03 = 3 %) antes de considerar sospechoso un fichero de mundo, como GeoRefImg.")]
        [Limits(0, 10)]
        public double CheckTolerance { get; set; } = 0.03;

        [Category("2. Fichero de mundo"), DisplayName("Ignorar avisos de ficheros sospechosos"), Description("Sitúa la imagen aunque el fichero de mundo tenga píxeles no cuadrados, giro o eje Y invertido, sin preguntar.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IgnoreChecks { get; set; } = false;

        [Category("2. Fichero de mundo"), DisplayName("Georreferencia automática"), Description("Las imágenes que se enlazan con los comandos de AutoCAD (ENLAZARIMAGEN, ENLAZAR...) se sitúan solas con su fichero de mundo al terminar el comando. Se activa y desactiva con ITIMGAUTO.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AutoGeoref { get; set; } = false;

        [Category("3. Georreferencia por puntos"), DisplayName("Capa de líneas de referencia"), Description("Capa de las líneas imagen → terreno usadas para georreferenciar.")]
        public string RefLayer { get; set; } = "IMG-REFERENCIA";
    }

    public class TrackSettings
    {
        [Category("1. Pista"), DisplayName("Pendiente máxima de pista (%)"), Description("Rampas incluidas. Por encima, el seguimiento evita el terreno y se avisa de tramos dudosos.")]
        public double MaxSlope { get; set; } = 12;

        [Category("1. Pista"), DisplayName("Ancho mínimo (m)"), Description("Pistas más estrechas no se detectan; también es el ancho mínimo de los bordes.")]
        public double MinWidth { get; set; } = 4;

        [Category("1. Pista"), DisplayName("Ancho máximo (m)"), Description("Los bordes se buscan hasta la mitad de este ancho a cada lado del eje.")]
        public double MaxWidth { get; set; } = 25;

        [Category("1. Pista"), DisplayName("Resolución del análisis (m)"), Description("Tamaño de celda con que se analiza el REF. Menor = más detalle y más lento.")]
        public double Resolution { get; set; } = 0.5;

        [Category("2. Bordes"), DisplayName("Pendiente de talud (%)"), Description("Pendiente transversal a partir de la cual empieza el talud o la cuneta.")]
        public double EdgeSlope { get; set; } = 30;

        [Category("2. Bordes"), DisplayName("Escalón (m)"), Description("Diferencia de cota respecto a la plataforma que marca el borde (bordillo, cordón, cuneta).")]
        public double EdgeHeight { get; set; } = 0.25;

        [Category("2. Bordes"), DisplayName("Usar la ortofoto"), Description("Si hay una imagen insertada bajo la pista, el cambio de color también marca el borde (imprescindible en zonas llanas y asfaltadas).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseImage { get; set; } = true;

        [Category("2. Bordes"), DisplayName("Diferencia de color"), Description("Distancia RGB (0-441) respecto al color del firme. Súbala si los bordes salen demasiado estrechos.")]
        [EnabledIf(nameof(UseImage), true)]
        public double ColorDistance { get; set; } = 55;

        [Category("2. Bordes"), DisplayName("Recentrar eje"), Description("Desplaza el eje al centro entre los bordes encontrados.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Recenter { get; set; } = true;

        [Category("2. Bordes"), DisplayName("Suavizado de anchos (m)"), Description("Longitud sobre la que se promedian los anchos medidos para que los bordes no zigzagueen.")]
        public double WidthSmoothing { get; set; } = 7;

        [Category("2. Bordes"), DisplayName("Separación de perfiles (m)"), Description("Distancia entre perfiles transversales al buscar los bordes.")]
        public double Step { get; set; } = 1;

        [Category("2. Bordes"), DisplayName("Ancho si no hay borde (m)"), Description("Ancho que se usa donde no se encuentra el borde (terreno llano sin ortofoto, curvas cerradas).")]
        public double DefaultWidth { get; set; } = 6;

        [Category("2. Bordes"), DisplayName("Sobreancho en curvas"), Description("Ensancha el lado interior de las curvas cerradas (sobreancho para el paso de camiones).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CurveWidening { get; set; } = true;

        [Category("2. Bordes"), DisplayName("Longitud del vehículo (m)"), Description("Distancia entre el eje delantero y el trasero del vehículo tipo; sobreancho = R - raíz(R² - L²).")]
        [EnabledIf(nameof(CurveWidening), true)]
        public double VehicleLength { get; set; } = 9;

        [Category("2. Bordes"), DisplayName("Radio de giro cerrado (m)"), Description("En curvas de radio menor (herraduras) los bordes no se miden: se interpolan para no solapar las geometrías.")]
        public double TightRadius { get; set; } = 12;

        [Category("2. Bordes"), DisplayName("Omitir tramos ya dibujados"), Description("Si el recorrido vuelve por la misma pista o pasa por un vial ya delineado, esos tramos no se duplican.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AvoidExisting { get; set; } = true;

        [Category("3. Detección automática"), DisplayName("Contraste con la ladera (%)"), Description("La ladera junto a la pista debe ser al menos estos puntos más inclinada que la pista.")]
        public double Contrast { get; set; } = 10;

        [Category("3. Detección automática"), DisplayName("Longitud mínima (m)"), Description("Pistas detectadas más cortas se descartan.")]
        public double MinLength { get; set; } = 40;

        [Category("4. Dibujo"), DisplayName("Capa de bordes"), Description("Capa de los bordes izquierdo y derecho.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string LayerEdges { get; set; } = "ITCP-VIAL-BORDE";

        [Category("4. Dibujo"), DisplayName("Color bordes (ACI)"), Description("Color de la capa de bordes si hay que crearla.")]
        public short ColorEdges { get; set; } = 2;

        [Category("4. Dibujo"), DisplayName("Dibujar eje"), Description("Dibuja también el eje de la pista.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawAxis { get; set; } = false;

        [Category("4. Dibujo"), DisplayName("Capa de eje"), Description("Capa del eje (sólo si se dibuja).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        [EnabledIf(nameof(DrawAxis), true)]
        public string LayerAxis { get; set; } = "ITCP-VIAL-EJE";

        [Category("4. Dibujo"), DisplayName("Separar asfalto y tierra"), Description("Con ortofoto, el color de la plataforma decide la capa: gris y no muy claro = asfalto u hormigón (capa de asfaltados); claro u ocre = tierra (capa de bordes).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ClassifySurface { get; set; } = true;

        [Category("4. Dibujo"), DisplayName("Capa de viales asfaltados")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(ClassifySurface), true)]
        public string LayerPaved { get; set; } = "ITCP-VIAL-ASFALTO";

        [Category("4. Dibujo"), DisplayName("Color asfaltados (ACI)"), EnabledIf(nameof(ClassifySurface), true)]
        public short ColorPaved { get; set; } = 8;

        [Category("4. Dibujo"), DisplayName("Unir en cruces (m)"), Description("Los extremos de los bordes que quedan a menos de esta distancia de otro borde ya dibujado se llevan hasta él (empalmes y cruces sin huecos). 0 = no unir.")]
        public double SnapDistance { get; set; } = 3;

        [Category("4. Dibujo"), DisplayName("Bordes a dibujar"), Description("Ambos bordes o sólo uno. Izquierdo y derecho según el sentido de avance (orden de los puntos o de la polilínea del eje). Más cercano: en Seguir pista, el borde que queda más cerca de los puntos marcados (marque cerca del borde que quiere).")]
        public BordesVial Sides { get; set; } = BordesVial.Ambos;

        [Category("4. Dibujo"), DisplayName("Acabado"), Description("Sólo arcos tangentes: como dibujar el camino con polilínea en modo arco, sin tramos rectos ni esquinas. Polilínea 3D: lleva la cota del terreno y sirve como línea de rotura (no admite arcos).")]
        public AcabadoVial Finish { get; set; } = AcabadoVial.Arcos;

        [Category("4. Dibujo"), DisplayName("Tolerancia del acabado (m)"), Description("Separación máxima entre el borde dibujado y el medido.")]
        public double Simplify { get; set; } = 0.15;

        public TrackOptions ToCore() => new TrackOptions
        {
            MaxSlope = MaxSlope, MinWidth = MinWidth, MaxWidth = MaxWidth, Resolution = Resolution,
            EdgeSlope = EdgeSlope, EdgeHeight = EdgeHeight, ColorDistance = UseImage ? ColorDistance : 0,
            WidthSmoothing = WidthSmoothing, Step = Step, DefaultWidth = DefaultWidth,
            Contrast = Contrast, MinLength = MinLength,
            CurveWidening = CurveWidening, VehicleLength = VehicleLength, TightRadius = TightRadius
        };
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SistemaUtm { [Description("ETRS89 UTM 29")] Utm29 = 25829, [Description("ETRS89 UTM 30")] Utm30 = 25830, [Description("ETRS89 UTM 31")] Utm31 = 25831 }

    public class OpenDataOptions
    {
        [Category("1. Qué importar"), DisplayName("Edificios del Catastro"), Description("Huellas en planta de las construcciones (polilíneas cerradas). Se guarda la referencia y el uso.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Buildings { get; set; } = true;

        [Category("1. Qué importar"), DisplayName("Parcelas del Catastro"), Description("Linderos de las parcelas catastrales (polilíneas cerradas).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Parcels { get; set; } = false;

        [Category("1. Qué importar"), DisplayName("Rotular referencia de parcela"), Description("Escribe la referencia catastral en el centro de cada parcela.")]
        [EnabledIf(nameof(Parcels), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LabelParcels { get; set; } = false;

        [Category("1. Qué importar"), DisplayName("Viales del IGN"), Description("Ejes de carreteras y caminos de la red de transporte del IGN. Están generalizados: sirven de punto de partida para «Bordes de eje».")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Roads { get; set; } = true;

        [Category("2. Capas"), DisplayName("Capa de edificios")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(Buildings), true)]
        public string LayerBuildings { get; set; } = "CATASTRO-EDIFICIOS";

        [Category("2. Capas"), DisplayName("Color edificios (ACI)"), EnabledIf(nameof(Buildings), true)]
        public short ColorBuildings { get; set; } = 30;

        [Category("2. Capas"), DisplayName("Capa de parcelas")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(Parcels), true)]
        public string LayerParcels { get; set; } = "CATASTRO-PARCELAS";

        [Category("2. Capas"), DisplayName("Color parcelas (ACI)"), EnabledIf(nameof(Parcels), true)]
        public short ColorParcels { get; set; } = 8;

        [Category("2. Capas"), DisplayName("Capa de ejes de viales")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(Roads), true)]
        public string LayerRoads { get; set; } = "IGN-VIALES-EJE";

        [Category("2. Capas"), DisplayName("Color ejes (ACI)"), EnabledIf(nameof(Roads), true)]
        public short ColorRoads { get; set; } = 6;

        [Category("3. Opciones"), DisplayName("Sistema de coordenadas"), Description("El del dibujo. Los planos de INGEMISUR en Almería están en ETRS89 UTM 30 (EPSG 25830).")]
        public SistemaUtm Epsg { get; set; } = SistemaUtm.Utm30;

        [Category("3. Opciones"), DisplayName("Omitir lo ya importado"), Description("No vuelve a dibujar los edificios, parcelas o ejes que ya están en el dibujo (se reconocen por su identificador).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SkipExisting { get; set; } = true;
    }

    public class VegetationOptions
    {
        [Category("1. Detección"), DisplayName("Altura mínima de árbol (m)"), Description("Altura de la copa sobre el terreno. Por debajo se considera matorral (cuenta para las zonas verdes, no como árbol).")]
        public double MinTreeHeight { get; set; } = 2;

        [Category("1. Detección"), DisplayName("Separación mínima entre árboles (m)"), Description("Dos copas más próximas se toman como un solo árbol. Súbala si salen árboles repetidos en copas grandes.")]
        public double MinTreeSpacing { get; set; } = 3;

        [Category("1. Detección"), DisplayName("Umbral de verde"), Description("Índice de exceso de verde (2G − R − B) / (R + G + B) a partir del cual un píxel es vegetación. 0 = automático (Otsu). Bájelo si se pierde vegetación seca; súbalo si entran tierras verdosas.")]
        [Limits(0, 1)]
        public double GreenThreshold { get; set; } = 0;

        [Category("1. Detección"), DisplayName("Superficie mínima de zona verde (m²)")]
        public double MinZoneArea { get; set; } = 100;

        [Category("1. Detección"), DisplayName("Resolución del análisis (m)"), Description("Tamaño de celda. 0,5 m va bien con MDS de dron; en zonas grandes se aumenta sola.")]
        public double Resolution { get; set; } = 0.5;

        [Category("2. Árboles"), DisplayName("Dibujar árboles")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawTrees { get; set; } = true;

        [Category("2. Árboles"), DisplayName("Bloque de árbol"), Description("Nombre del bloque. Vacío = el bloque más usado en la capa de árboles (el de sus planos) o, si no hay, uno sencillo ITCP_ARBOL.")]
        [EnabledIf(nameof(DrawTrees), true)]
        public string BlockName { get; set; } = "";

        [Category("2. Árboles"), DisplayName("Capa de árboles")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(DrawTrees), true)]
        public string LayerTrees { get; set; } = "C-VEGETACION";

        [Category("2. Árboles"), DisplayName("Color árboles (ACI)"), EnabledIf(nameof(DrawTrees), true)]
        public short ColorTrees { get; set; } = 3;

        [Category("2. Árboles"), DisplayName("Escalar al tamaño de la copa"), Description("El bloque se escala para que su radio sea el de la copa medida. Si no, se usa la escala fija.")]
        [EnabledIf(nameof(DrawTrees), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ScaleByCrown { get; set; } = true;

        [Category("2. Árboles"), DisplayName("Escala fija")]
        [EnabledIf(nameof(DrawTrees), true), EnabledIf(nameof(ScaleByCrown), false)]
        public double FixedScale { get; set; } = 1;

        [Category("2. Árboles"), DisplayName("Árboles a su cota"), Description("Inserta el bloque a la cota del terreno bajo el árbol. Si no, en Z = 0.")]
        [EnabledIf(nameof(DrawTrees), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Draw3D { get; set; } = false;

        [Category("2. Árboles"), DisplayName("Respetar árboles existentes"), Description("No coloca árboles donde ya hay un bloque en la capa de árboles (a menos de la separación mínima).")]
        [EnabledIf(nameof(DrawTrees), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AvoidExisting { get; set; } = true;

        [Category("3. Zonas verdes"), DisplayName("Dibujar zonas verdes")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawZones { get; set; } = true;

        [Category("3. Zonas verdes"), DisplayName("Capa de zonas verdes")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(DrawZones), true)]
        public string LayerZones { get; set; } = "VEGETACION-ZONAS";

        [Category("3. Zonas verdes"), DisplayName("Color zonas (ACI)"), EnabledIf(nameof(DrawZones), true)]
        public short ColorZones { get; set; } = 82;

        [Category("3. Zonas verdes"), DisplayName("Sombrear zonas"), Description("Sombreado GRASS dentro de cada zona verde.")]
        [EnabledIf(nameof(DrawZones), true)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool HatchZones { get; set; } = false;

        public VegetationParams ToCore() => new VegetationParams
        {
            Resolution = Resolution, MinTreeHeight = MinTreeHeight, MinTreeSpacing = MinTreeSpacing,
            GreenThreshold = GreenThreshold, MinZoneArea = MinZoneArea
        };
    }

    public class GridOptions
    {
        [Category("1. Retícula"), DisplayName("Capa"), Description("Capa de la retícula (líneas y textos en espacio papel). Se bloquea al terminar para no mover las cruces por error.")]
        public string Layer { get; set; } = "MARCO COORDENADAS";

        [Category("1. Retícula"), DisplayName("Bloquear la capa al terminar"), Description("Como RETICULA.lsp: la capa queda bloqueada; BORRARETICULA la desbloquea.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LockLayer { get; set; } = true;

        [Category("1. Retícula"), DisplayName("Sistema de coordenadas"), Description("Texto de las etiquetas de eje (se antepone X o Y según el giro de la vista).")]
        public string System { get; set; } = "ETRS89";

        [Category("1. Retícula"), DisplayName("Estilo de texto"), Description("Estilo de los textos; si no existe se crea con Arial.")]
        public string TextStyle { get; set; } = "ARIAL";

        [Category("2. Medidas en papel (mm)"), DisplayName("Altura de texto"), Description("Altura de coordenadas y etiquetas de eje.")]
        [Limits(0.1, 50)]
        public double TextHeight { get; set; } = 2;

        [Category("2. Medidas en papel (mm)"), DisplayName("Brazo de las cruces"), Description("Semilongitud de cada brazo de las cruces interiores (cruz total = doble).")]
        [Limits(0.1, 50)]
        public double CrossArm { get; set; } = 2;

        [Category("2. Medidas en papel (mm)"), DisplayName("Marca con texto: fuera / dentro"), Description("Longitud de las marcas de los bordes superior e izquierdo hacia fuera y hacia dentro, separadas por ';'.")]
        public string TickMain { get; set; } = "1;3";

        [Category("2. Medidas en papel (mm)"), DisplayName("Marca sin texto: fuera / dentro"), Description("Longitud de las marcas de los bordes inferior y derecho hacia fuera y hacia dentro, separadas por ';'.")]
        public string TickSmall { get; set; } = "0.2;0.4";

        [Category("3. Aviso"), DisplayName("Avisar a partir de N marcas"), Description("Si un eje tendría más marcas, se pregunta antes de dibujar (paso demasiado pequeño).")]
        [Limits(1, 100000)]
        public int WarnTicks { get; set; } = 80;

        public GridStyle ToStyle()
        {
            var st = new GridStyle { TextHeight = TextHeight, CrossArm = CrossArm, System = System };
            Pair(TickMain, ref st.TickOut, ref st.TickIn);
            Pair(TickSmall, ref st.TickSmallOut, ref st.TickSmallIn);
            return st;
        }

        static void Pair(string s, ref double a, ref double b)
        {
            var p = (s ?? "").Split(';');
            if (p.Length == 2 && GeomUtil.TryParseDouble(p[0].Trim(), false, out double x) && GeomUtil.TryParseDouble(p[1].Trim(), false, out double y)
                && x >= 0 && y >= 0) { a = x; b = y; }
        }
    }

    public class ScaleBarOptions
    {
        [Category("1. Cajetín"), DisplayName("Bloque de escala"), Description("Bloque con los atributos ESC_NUM y M1...M6. Nunca ESCALAS: ese nombre lo usa el programa de referencia para la escala de perfiles.")]
        public string BlockName { get; set; } = "AE_ESCALAS";

        [Category("1. Cajetín"), DisplayName("Capa"), Description("La inserción y sus atributos se pasan a esta capa en cada ejecución (se crea si no existe).")]
        public string Layer { get; set; } = "CAJETIN";

        [Category("2. Unidades"), DisplayName("mm de papel por unidad de modelo"), Description("Modelo en metros = 1000 (topografía); en centímetros = 10; en milímetros = 1. Se usa también para la escala que muestra la retícula.")]
        [Limits(0.001, 1000000)]
        public double Factor { get; set; } = 1000;
    }

    public class UpdateOptions
    {
        [Category("1. Actualizaciones"), DisplayName("Buscar al iniciar AutoCAD"), Description("Al cargar IM-Terra se comprueba en segundo plano si hay una versión nueva y, si la hay, se ofrece instalarla. Sin conexión al origen no pasa nada.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AutoCheck { get; set; } = true;

        [Category("1. Actualizaciones"), DisplayName("Origen de las versiones"), Description("Carpeta (por ejemplo de red) con latest.json y los paquetes IMTerra-x.y.z.zip, o github:propietario/repositorio para usar la última release. Vacío = el que lleva el propio paquete (Contents\actualizacion.json). En repositorios privados de GitHub hace falta la variable de entorno IMTERRA_GITHUB_TOKEN.")]
        public string Source { get; set; } = "";

        [Browsable(false)]
        public string SkippedVersion { get; set; } = "";
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoCubicacion { [Description("Mallas (como el programa de referencia)")] Mallas, [Description("Triangulación exacta")] Exacta }

    /// <summary>
    /// Opciones de la cubicación entre dos superficies (ITVOLUMEN). El cálculo está en <c>IMTerra.Core</c> (VolumeEngine);
    /// esta clase solo guarda lo elegido y se traduce a <c>VolumeOptions</c> en <c>VolumeService</c>.
    /// </summary>
    public class VolumeCadOptions
    {
        [Category("1. Método"), DisplayName("Método"), Description("Mallas: cuadrículas de nodos con la cota media de cada celda, como Diferencia de Superficies y de Mallas de el programa de referencia (admite contorno, filtro de cotas, tierra vegetal, capas y zonas). Triangulación exacta: integral exacta entre dos triangulaciones (.SUP, LandXML), sin esas opciones.")]
        public MetodoCubicacion Method { get; set; } = MetodoCubicacion.Mallas;

        [Category("1. Método"), DisplayName("Dimensión de celda (m)"), Description("Tamaño de las celdas cuando las superficies no son mallas con los mismos nodos (por ejemplo dos .SUP). 0 = la de las mallas si las dos coinciden; en otro caso hay que indicarla. Los nodos se sitúan en múltiplos de la celda.")]
        [EnabledIf(nameof(Method), MetodoCubicacion.Mallas), Limits(0, 10000)]
        public double CellSize { get; set; } = 1;

        [Category("1. Método"), DisplayName("Diferencia mínima de cotas (m)"), Description("Las celdas cuya diferencia de cotas (en valor absoluto) es menor cuentan como «sin volumen».")]
        [EnabledIf(nameof(Method), MetodoCubicacion.Mallas), Limits(0, 1000)]
        public double MinDifference { get; set; } = 0.01;

        [Category("1. Método"), DisplayName("Celdas parciales del borde"), Description("Entre dos triangulaciones, las celdas del borde con solo algunos nodos dentro de la zona común cuentan con su área recortada a ella (como «Usar celdas parciales en contorno» de el programa de referencia).")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(Method), MetodoCubicacion.Mallas)]
        public bool PartialBorderCells { get; set; } = true;

        [Category("2. Factores y volúmenes iniciales"), DisplayName("Factor de desmonte"), Description("Esponjamiento: el volumen de desmonte calculado se multiplica por este factor.")]
        [Limits(0, 100)]
        public double CutFactor { get; set; } = 1;

        [Category("2. Factores y volúmenes iniciales"), DisplayName("Factor de terraplén"), Description("Compactación: el volumen de terraplén calculado se multiplica por este factor.")]
        [Limits(0, 100)]
        public double FillFactor { get; set; } = 1;

        [Category("2. Factores y volúmenes iniciales"), DisplayName("Volumen inicial de desmonte (m³)"), Description("Se suma al volumen de desmonte después de aplicar el factor.")]
        [Limits(-1000000000, 1000000000)]
        public double InitialCut { get; set; } = 0;

        [Category("2. Factores y volúmenes iniciales"), DisplayName("Volumen inicial de terraplén (m³)"), Description("Se suma al volumen de terraplén después de aplicar el factor.")]
        [Limits(-1000000000, 1000000000)]
        public double InitialFill { get; set; } = 0;

        [Category("3. Limitar el cálculo"), DisplayName("Contorno"), Description("Calcular solo dentro de las polilíneas cerradas que se designen (las interiores son islas). Una celda cuenta si sus cuatro nodos quedan dentro.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(Method), MetodoCubicacion.Mallas)]
        public bool UseContour { get; set; } = false;

        [Category("3. Limitar el cálculo"), DisplayName("Espesor de tierra vegetal (m)"), Description("Con contorno: la diferencia de cada celda se calcula con la primera superficie bajada este espesor y se informa el volumen de tierra vegetal (espesor por el área evaluada).")]
        [EnabledIf(nameof(UseContour)), Limits(0, 1000)]
        public double TopsoilThickness { get; set; } = 0;

        [Category("3. Limitar el cálculo"), DisplayName("Filtro de cotas"), Description("Solo se evalúan las celdas cuyos cuatro nodos de la primera superficie están entre la cota mínima y la máxima (ambas incluidas).")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(Method), MetodoCubicacion.Mallas)]
        public bool UseZFilter { get; set; } = false;

        [Category("3. Limitar el cálculo"), DisplayName("Cota mínima (m)")]
        [EnabledIf(nameof(UseZFilter)), Limits(-100000, 100000)]
        public double ZMin { get; set; } = 0;

        [Category("3. Limitar el cálculo"), DisplayName("Cota máxima (m)")]
        [EnabledIf(nameof(UseZFilter)), Limits(-100000, 100000)]
        public double ZMax { get; set; } = 1000;

        [Category("4. Capas de volúmenes"), DisplayName("Capas del desmonte"), Description("Reparto del desmonte por profundidad bajo la primera superficie: nombre=profundidad acumulada, separadas por «;» (por ejemplo Vegetal=0.3;Roca=2). Lo que pasa de la última va a «Resto». Sin comprobar con el programa de referencia: su reparto solo sale por su listado externo.")]
        [EnabledIf(nameof(Method), MetodoCubicacion.Mallas)]
        public string CutLayers { get; set; } = "";

        [Category("4. Capas de volúmenes"), DisplayName("Capas del terraplén"), Description("Igual que las capas del desmonte, para el terraplén (profundidad bajo la segunda superficie).")]
        [EnabledIf(nameof(Method), MetodoCubicacion.Mallas)]
        public string FillLayers { get; set; } = "";

        [Category("5. Zonas"), DisplayName("Identificar zonas"), Description("Agrupa las celdas con volumen en regiones conexas, las numera (de mayor a menor área) y dibuja su contorno con una tabla de volúmenes.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(Method), MetodoCubicacion.Mallas)]
        public bool IdentifyZones { get; set; } = false;

        [Category("5. Zonas"), DisplayName("Capa de las zonas"), Description("Capa del dibujo donde se crean los contornos y las tablas de las zonas.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(IdentifyZones))]
        public string ZoneLayer { get; set; } = "VOLUMEN_ZONAS";

        [Category("5. Zonas"), DisplayName("Limpiar capa de zonas"), Description("Borra antes lo que haya en esa capa.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(IdentifyZones))]
        public bool CleanZones { get; set; } = true;

        [Category("5. Zonas"), DisplayName("Prefijo del identificador"), Description("Las zonas se llaman prefijo + número: Vol1, Vol2...")]
        [EnabledIf(nameof(IdentifyZones))]
        public string ZonePrefix { get; set; } = "Vol";

        [Category("5. Zonas"), DisplayName("Ignorar zonas pequeñas"), Description("No dibuja las zonas de área menor que la indicada.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(IdentifyZones))]
        public bool UseZoneMinArea { get; set; } = false;

        [Category("5. Zonas"), DisplayName("Área mínima de zona (m²)")]
        [EnabledIf(nameof(IdentifyZones)), EnabledIf(nameof(UseZoneMinArea)), Limits(0, 100000000)]
        public double ZoneMinArea { get; set; } = 5;

        [Category("5. Zonas"), DisplayName("Separar desmonte y terraplén"), Description("Una zona solo agrupa celdas del mismo tipo.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(IdentifyZones))]
        public bool ZoneSeparate { get; set; } = false;

        [Category("6. Salidas"), DisplayName("Dibujar el mapa de volúmenes"), Description("Una cara 3D por cada celda con volumen, en la capa del desmonte o del terraplén y con un color según la diferencia de cotas, más una leyenda.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawMap { get; set; } = true;

        [Category("6. Salidas"), DisplayName("Dibujar también las celdas sin volumen"), Description("Las celdas con diferencia menor que la mínima se dibujan en la capa del desmonte.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(DrawMap))]
        public bool DrawNoVolume { get; set; } = false;

        [Category("6. Salidas"), DisplayName("Capa del desmonte"), Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(DrawMap))]
        public string CutLayer { get; set; } = "VOLUMEN_DES";

        [Category("6. Salidas"), DisplayName("Capa del terraplén"), Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(DrawMap))]
        public string FillLayer { get; set; } = "VOLUMEN_TER";

        [Category("6. Salidas"), DisplayName("Capa de la leyenda"), Editor(typeof(LayerNameEditor), typeof(UITypeEditor)), EnabledIf(nameof(DrawMap))]
        public string LegendLayer { get; set; } = "VOLUMEN-GRAFICOS";

        [Category("6. Salidas"), DisplayName("Dibujar la leyenda"), Description("Marco con los rangos de diferencia de cotas de cada color; se pide la posición.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(DrawMap))]
        public bool DrawLegend { get; set; } = true;

        [Category("6. Salidas"), DisplayName("Altura de la leyenda"), Description("Alto total de la leyenda en unidades del dibujo (el texto mide 1/25 de ella).")]
        [EnabledIf(nameof(DrawMap)), EnabledIf(nameof(DrawLegend)), Limits(1, 100000)]
        public double LegendHeight { get; set; } = 25;

        [Category("6. Salidas"), DisplayName("Limpiar las capas del mapa"), Description("Borra antes lo que haya en las capas del desmonte y del terraplén.")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(DrawMap))]
        public bool CleanMap { get; set; } = true;

        [Category("6. Salidas"), DisplayName("Máximo de caras sin avisar"), Description("Si el mapa tiene más caras, se pide confirmación.")]
        [EnabledIf(nameof(DrawMap)), Limits(1000, 100000000)]
        public int MaxFaces { get; set; } = 300000;

        [Category("6. Salidas"), DisplayName("Guardar el informe"), Description("Al terminar pide dónde guardar el informe de texto y los resultados en CSV.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SaveReport { get; set; } = false;

        [Category("6. Salidas"), DisplayName("Guardar el detalle celda a celda (CSV)"), Description("Al terminar pide dónde guardar un CSV con una fila por cada celda con volumen.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool SaveDetail { get; set; } = false;

        [Category("6. Salidas"), DisplayName("Incluir las celdas sin volumen en el detalle")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf(nameof(SaveDetail))]
        public bool DetailAllCells { get; set; } = false;
    }

    public class AppSettings
    {
        public UpdateOptions Update { get; set; } = new UpdateOptions();
        /// <summary>Qué muestra IM-Terra: cinta, barra de menús, pestañas y paneles (spec 065, <c>ITMENU</c>); sección opcional de config.xml.</summary>
        public MenuOptions Menu { get; set; } = new MenuOptions();
        public GridOptions Grid { get; set; } = new GridOptions();
        public ScaleBarOptions ScaleBar { get; set; } = new ScaleBarOptions();
        public VegetationOptions Vegetation { get; set; } = new VegetationOptions();
        public OpenDataOptions OpenData { get; set; } = new OpenDataOptions();
        public TrackSettings Tracks { get; set; } = new TrackSettings();
        public PointDrawOptions Points { get; set; } = new PointDrawOptions();
        public ImportFormatOptions Import { get; set; } = new ImportFormatOptions();
        public ExportOptions Export { get; set; } = new ExportOptions();
        public ListingOptions Listing { get; set; } = new ListingOptions();
        public CodeOptions Codes { get; set; } = new CodeOptions();
        public PointEditOptions PointEdit { get; set; } = new PointEditOptions();
        public SurfaceCreateOptions SurfaceCreate { get; set; } = new SurfaceCreateOptions();
        public SurfaceDrawOptions SurfaceDraw { get; set; } = new SurfaceDrawOptions();
        public ContourOptions Contours { get; set; } = new ContourOptions();
        public LabelOptions Labels { get; set; } = new LabelOptions();
        public SpotOptions Spots { get; set; } = new SpotOptions();
        public LongProfileOptions LongProfile { get; set; } = new LongProfileOptions();
        public CrossOptions Cross { get; set; } = new CrossOptions();
        public ImageOptions Images { get; set; } = new ImageOptions();
        public VolumeCadOptions Volume { get; set; } = new VolumeCadOptions();
        public TerrainMapSettings TerrainMaps { get; set; } = new TerrainMapSettings();
        public GridSettings Grids { get; set; } = new GridSettings();
        public CurveSettings Curves { get; set; } = new CurveSettings();
        public TransformSettings Transforms { get; set; } = new TransformSettings();
        public AxisSettings Axis { get; set; } = new AxisSettings();
        public GradeSettings Grade { get; set; } = new GradeSettings();
        public RoadSectionSettings Sections { get; set; } = new RoadSectionSettings();
        public SuperSettings Peraltes { get; set; } = new SuperSettings();
        public SegmentSettings Segmentos { get; set; } = new SegmentSettings();
        /// <summary>Capas de firme (spec 032b1); sección opcional de config.xml.</summary>
        public PavementSettings Firmes { get; set; } = new PavementSettings();
        /// <summary>Unidades de obra (spec 032c); sección opcional de config.xml.</summary>
        public WorkUnitSettings UnidadesObra { get; set; } = new WorkUnitSettings();
        /// <summary>Intersecciones de viales en bocina (spec 032d); sección opcional de config.xml.</summary>
        public JunctionSettings Enlaces { get; set; } = new JunctionSettings();
        /// <summary>Mediciones de áreas (spec 038); sección opcional de config.xml.</summary>
        public AreasSettings Areas { get; set; } = new AreasSettings();
        /// <summary>Cubicación por segmento (spec 039); sección opcional de config.xml.</summary>
        public CubicationSettings Cubicacion { get; set; } = new CubicationSettings();
        /// <summary>Obra ejecutada (spec 040); sección opcional de config.xml.</summary>
        public ExecutedSettings ObraEjecutada { get; set; } = new ExecutedSettings();
        /// <summary>Certificación rápida (spec 041); sección opcional de config.xml.</summary>
        public CertificationSettings CertRapida { get; set; } = new CertificationSettings();
        /// <summary>Bases de replanteo y replanteo por eje, por PK y por puntos (spec 027a); sección opcional de config.xml.</summary>
        public StakeSettings Replanteo { get; set; } = new StakeSettings();
        /// <summary>Comparar superficies en perfiles (spec 042); sección opcional de config.xml.</summary>
        public CompareSettings Comparar { get; set; } = new CompareSettings();
        /// <summary>Movimientos de tierras, vaciado y fusión de superficies (spec 043); sección opcional de config.xml.</summary>
        public TierrasSettings Tierras { get; set; } = new TierrasSettings();
        /// <summary>Diagrama de masas (spec 044); sección opcional de config.xml.</summary>
        public MassSettings Masas { get; set; } = new MassSettings();
        /// <summary>A partir de malla, representar como y caída de gota (spec 046); sección opcional de config.xml.</summary>
        public SurfaceToolsSettings Superficies { get; set; } = new SurfaceToolsSettings();
        /// <summary>Prospecciones y superficie geotécnica (spec 048); sección opcional de config.xml.</summary>
        public GeotechSettings Geotecnia { get; set; } = new GeotechSettings();
        /// <summary>Cotas especiales, detectar errores, modificar y borrar curvado (spec 049); sección opcional de config.xml.</summary>
        public ContourEditSettings EdicionCurvado { get; set; } = new ContourEditSettings();
        public BreaklineSettings LineasRotura { get; set; } = new BreaklineSettings();
        public CrossSettings Transversales { get; set; } = new CrossSettings();
        /// <summary>Longitudinales ▸ ficheros .LON (spec 064a); sección opcional de config.xml.</summary>
        public LonToolsSettings Longitudinales { get; set; } = new LonToolsSettings();
        /// <summary>Ajustes del «Editor de transversales» (spec 037b); sección opcional de config.xml.</summary>
        public ProfileEditorSettings RevisorPerfiles { get; set; } = new ProfileEditorSettings();
        public SheetSettings Sheets { get; set; } = new SheetSettings();
        public UtilSettings Utils { get; set; } = new UtilSettings();

        static AppSettings _current;

        public static string FilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IMTerra", "config.xml");

        public static AppSettings Current
        {
            get
            {
                if (_current != null) return _current;
                try
                {
                    // Configuración guardada con los nombres anteriores (INGEMISUR Terra, INGEMISUR ref): se sigue leyendo
                    string path = FilePath;
                    string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    foreach (var old in new[] { "IngemisurTerra", "IngemisurTcp" })
                    {
                        if (File.Exists(path)) break;
                        string oldPath = Path.Combine(appData, old, "config.xml");
                        if (File.Exists(oldPath)) path = oldPath;
                    }
                    if (File.Exists(path))
                        using (var fs = File.OpenRead(path))
                            _current = (AppSettings)new XmlSerializer(typeof(AppSettings)).Deserialize(fs);
                }
                catch { _current = null; }
                return _current ?? (_current = new AppSettings());
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var fs = File.Create(FilePath))
                    new XmlSerializer(typeof(AppSettings)).Serialize(fs, Current);
            }
            catch { /* la configuración no es crítica */ }
        }

        /// <summary>Copia profunda (para poder cancelar un diálogo).</summary>
        public static T Clone<T>(T obj)
        {
            var ser = new XmlSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                ser.Serialize(ms, obj);
                ms.Position = 0;
                return (T)ser.Deserialize(ms);
            }
        }
    }
}
