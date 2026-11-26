using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de los comandos de dibujo de transversales (spec 034b). Cada comando tiene su clase de opciones (cuadro con vista previa, Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Transversales.

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrdenDibujoTra { [Description("El perfil 1 arriba a la izquierda, de arriba abajo")] Normal, [Description("El perfil 1 abajo de su columna, de abajo arriba")] Invertido }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MarcasGuitarraTra { [Description("Una marca por cada vértice del perfil (valor por defecto de el programa de referencia)")] PorVertice, [Description("Extremos, eje y múltiplos del intervalo")] PorIntervalo }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum RejillaTra { [Description("Sin rejilla")] Ninguna, [Description("Cuadrícula de cotas enteras y distancias")] Rejilla, [Description("Regla vertical con las cotas")] ReglaVertical }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TextosTra { [Description("Cada texto junto a su perfil")] Individuales, [Description("Los textos del perfil agrupados")] Agrupados }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum AnchuraPlantaTra { [Description("La anchura de cada corte del .TRA")] Automatica, [Description("La misma anchura a izquierda y derecha para todos")] Usuario }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum LadoPkTra { Izquierda, Derecha }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum RepresentacionPuntosTra { [Description("Una marca (círculo) en cada punto")] Marcas, [Description("Una inserción de un bloque en cada punto")] Bloques }

    /// <summary>Dibujar los transversales de un .TRA en una matriz de perfiles (ITTRADIBUJAR).</summary>
    public class CrossDrawCadOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .TRA o .TRE"), Description("Transversales que se dibujan; un .TRE (perfiles esviados) se dibuja con la disposición de el programa de referencia para esviados.")]
        [Editor(typeof(TraTreOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Fichero de eje (.EJE)"), Description("Eje con el que se obtuvieron; se guarda en el vínculo para proyectar después. Vacío: el que indique la cabecera del .TRA.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Segmento (.ITSEG) para las capas de firme"), Description("Opcional (spec 032b2). Segmento con eje, rasante y una sección tipo con capas de firme; se usa solo con «Dibujar capas de firme».")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Dibujar capas de firme"), Description("Añade a cada perfil las líneas de separación de las capas de firme del segmento, en la capa CAPASFIRME, partidas en el eje, en los bordes de cada vector y en la prolongación del talud (como «Dibujar Capas de Firme» de el programa de referencia).")]
        public bool DrawLayers { get; set; } = false;

        [Category("1. Fichero"), DisplayName("Título"), Description("Título de la matriz (arriba a la izquierda); sirve para buscarla y borrarla. Vacío: el nombre del fichero.")]
        public string Title { get; set; } = "";

        [Category("2. Rango y matriz"), DisplayName("PK inicial"), Description("Primer PK que se dibuja.")]
        public double PkStart { get; set; } = 0;

        [Category("2. Rango y matriz"), DisplayName("PK final (0 = hasta el último)"), Description("Último PK que se dibuja.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. Rango y matriz"), DisplayName("Filas (0 = automático)"), Description("Filas de la matriz. Con 0 se propone una matriz casi cuadrada (regla propia, no la de el programa de referencia).")]
        [Limits(0, 1000)]
        public int Rows { get; set; } = 0;

        [Category("2. Rango y matriz"), DisplayName("Columnas (0 = automático)"), Description("Columnas de la matriz; los perfiles se colocan por columnas, de arriba abajo.")]
        [Limits(0, 1000)]
        public int Columns { get; set; } = 0;

        [Category("2. Rango y matriz"), DisplayName("Longitud de la celda (0 = automática)"), Description("Anchura de la celda de cada perfil; con 0, la del perfil más ancho (mínimo 22).")]
        [Limits(0, 100000)]
        public double CellLength { get; set; } = 0;

        [Category("2. Rango y matriz"), DisplayName("Altura de la celda"), Description("Altura de la celda de cada perfil (70 por defecto).")]
        [Limits(1, 100000)]
        public double CellHeight { get; set; } = 70;

        [Category("2. Rango y matriz"), DisplayName("Sentido"), Description("Orden de los perfiles dentro de cada columna.")]
        public OrdenDibujoTra Order { get; set; } = OrdenDibujoTra.Normal;

        [Category("3. Formato"), DisplayName("Altura de texto"), Description("Altura de los textos (el P.K. y el título van al doble).")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("3. Formato"), DisplayName("Escala horizontal"), Description("1:n. Solo cambia el texto «ESCALA» y la exageración vertical.")]
        [Limits(1, 1000000)]
        public double HScale { get; set; } = 1000;

        [Category("3. Formato"), DisplayName("Escala vertical"), Description("1:n; si es distinta de la horizontal, el perfil se exagera en vertical.")]
        [Limits(1, 1000000)]
        public double VScale { get; set; } = 1000;

        [Category("3. Formato"), DisplayName("Prefijo de capa"), Description("Las capas son «<prefijo>-TERRENO», «-EJE», «-TEXTO», «-GUITARRA»… (PERTRAN como el programa de referencia). Cámbielo para no mezclar con ITPERTRANS.")]
        public string LayerPrefix { get; set; } = "PERTRAN";

        [Category("3. Formato"), DisplayName("Estilo de texto"), Description("Estilo de texto del dibujo.")]
        public string TextStyle { get; set; } = "STANDARD";

        [Category("4. Textos"), DisplayName("Rotular P.K."), Description("«P.K.=  0.000» sobre cada perfil.")]
        public bool ShowPk { get; set; } = true;

        [Category("4. Textos"), DisplayName("Rotular número de perfil"), Description("«Perfil nº 1» junto al P.K.")]
        public bool ShowProfileNumber { get; set; } = true;

        [Category("4. Textos"), DisplayName("Rotular cota del terreno (Zt=)"), Description("Cota del eje de cada perfil.")]
        public bool ShowTerrainElevation { get; set; } = true;

        [Category("4. Textos"), DisplayName("Rotular distancia parcial (DP=)"), Description("Distancia al perfil anterior (posición propia, el programa de referencia no se observó).")]
        public bool ShowPartialDistance { get; set; } = false;

        [Category("4. Textos"), DisplayName("Rotular el esviaje (Esv=) - solo .TRE"), Description("Con un fichero .TRE de perfiles esviados, rotula «Esv=» con el esviaje (gon) de cada corte, bajo la cota del terreno. Con un .TRA no hace nada.")]
        public bool ShowSkew { get; set; } = false;

        [Category("4. Textos"), DisplayName("Decimales de los textos"), Description("Decimales del P.K., las cotas y las distancias de los textos y de la guitarra.")]
        [Limits(0, 6)]
        public int TextDecimals { get; set; } = 3;

        [Category("5. Sobre el perfil"), DisplayName("Cotas en el perfil"), Description("La cota de cada vértice, junto a él.")]
        public bool ElevationsOnProfile { get; set; } = false;

        [Category("5. Sobre el perfil"), DisplayName("Distancias en el perfil"), Description("La distancia al eje de cada vértice (sin signo).")]
        public bool DistancesOnProfile { get; set; } = false;

        [Category("5. Sobre el perfil"), DisplayName("Pendientes en el perfil"), Description("La pendiente de cada tramo, hacia fuera del eje, sobre el tramo.")]
        public bool SlopesOnProfile { get; set; } = false;

        [Category("5. Sobre el perfil"), DisplayName("Marcas de vértice como círculos"), Description("Un círculo en cada vértice; desmarcado, solo una línea.")]
        public bool CircleMarks { get; set; } = false;

        [Category("5. Sobre el perfil"), DisplayName("Textos del perfil en vertical"), Description("Cotas y distancias del perfil giradas 90°.")]
        public bool VerticalProfileTexts { get; set; } = true;

        [Category("5. Sobre el perfil"), DisplayName("Decimales en el perfil"), Description("Decimales de los textos sobre el perfil.")]
        [Limits(0, 6)]
        public int ProfileDecimals { get; set; } = 2;

        [Category("6. Guitarra"), DisplayName("Dibujar guitarra"), Description("Filas de distancias, cotas de terreno y códigos bajo cada perfil.")]
        public bool Guitar { get; set; } = true;

        [Category("6. Guitarra"), DisplayName("Guitarra definida"), Description("Vacío: las filas fijas de más abajo (distancias, cotas de terreno y códigos). Para usar otra, el nombre de una plantilla (simple, REF, Doster, Dosras, colombia, chile) o un fichero .ITGTR (o .GTR de el programa de referencia); se dibujan sus elementos que valen en un corte (distancias, cotas de terreno, numeración, códigos y los de usuario) y las filas fijas de abajo se ignoran.")]
        [Editor(typeof(GuitarOpenEditor), typeof(UITypeEditor))]
        public string GuitarSpec { get; set; } = "";

        [Category("6. Guitarra"), DisplayName("Marcas"), Description("Una por vértice o a intervalo.")]
        public MarcasGuitarraTra Marks { get; set; } = MarcasGuitarraTra.PorVertice;

        [Category("6. Guitarra"), DisplayName("Intervalo de las marcas (m)"), Description("Con marcas a intervalo: múltiplos desde el eje, además de los extremos y el eje.")]
        [Limits(0.01, 100000)]
        public double MarkInterval { get; set; } = 20;

        [Category("6. Guitarra"), DisplayName("Distancias a eje"), Description("Fila de distancias.")]
        public bool GuitarDistances { get; set; } = true;

        [Category("6. Guitarra"), DisplayName("Cotas de terreno"), Description("Fila de cotas.")]
        public bool GuitarElevations { get; set; } = true;

        [Category("6. Guitarra"), DisplayName("Códigos"), Description("Fila de códigos de los vértices.")]
        public bool GuitarCodes { get; set; } = true;

        [Category("6. Guitarra"), DisplayName("Textos en vertical"), Description("Texto girado 90° en cada marca; desmarcado, horizontal.")]
        public bool GuitarVertical { get; set; } = true;

        [Category("6. Guitarra"), DisplayName("Intervalo entre filas"), Description("Intervalo entre elementos de la guitarra (8 por defecto; la fila ocupa +4).")]
        [Limits(1, 1000)]
        public double ElementInterval { get; set; } = 8;

        [Category("6. Guitarra"), DisplayName("Control de solapes"), Description("Distancia mínima entre marcas de la guitarra; 0 = sin control.")]
        [Limits(0, 1000)]
        public double OverlapControl { get; set; } = 0;

        [Category("6. Guitarra"), DisplayName("Líneas de referencia al perfil"), Description("Las marcas de los vértices llegan hasta el plano de comparación.")]
        public bool GuitarReferenceLines { get; set; } = false;

        [Category("7. Avanzadas"), DisplayName("Rejilla / regla"), Description("Rejilla con cotas enteras o regla vertical en cada perfil (geometría propia).")]
        public RejillaTra Grid { get; set; } = RejillaTra.Ninguna;

        [Category("7. Avanzadas"), DisplayName("Divisiones horizontales"), Description("Partes en que se divide la anchura de la rejilla.")]
        [Limits(1, 100)]
        public int GridDivisionsH { get; set; } = 5;

        [Category("7. Avanzadas"), DisplayName("Divisiones verticales"), Description("Metros de cota que abarca la rejilla.")]
        [Limits(1, 100)]
        public int GridDivisionsV { get; set; } = 5;

        [Category("7. Avanzadas"), DisplayName("Posición de los textos"), Description("Individuales o agrupados.")]
        public TextosTra TextPlacement { get; set; } = TextosTra.Individuales;

        [Category("8. Estilo"), DisplayName("Cargar estilo (.ITTDB)"), Description("Si se indica, todas las opciones de formato salen de este fichero de estilo (el título, el fichero y el rango siguen siendo los de este cuadro).")]
        [Editor(typeof(ItttdbOpenEditor), typeof(UITypeEditor))]
        public string LoadStyle { get; set; } = "";

        [Category("8. Estilo"), DisplayName("Grabar estilo en (.ITTDB)"), Description("Si se indica, guarda las opciones de formato de este cuadro en un fichero de estilo reutilizable.")]
        [Editor(typeof(ItttdbSaveEditor), typeof(UITypeEditor))]
        public string SaveStyle { get; set; } = "";

        /// <summary>Opciones del núcleo.</summary>
        public CrossDrawOptions ToCore()
        {
            return new CrossDrawOptions
            {
                PkStart = PkStart, PkEnd = PkEnd, Rows = Rows, Columns = Columns, CellLength = CellLength, CellHeight = CellHeight, TextHeight = TextHeight, HScale = HScale, VScale = VScale,
                Title = Title, Order = Order == OrdenDibujoTra.Invertido ? DrawOrder.Inverted : DrawOrder.Normal, LayerPrefix = LayerPrefix,
                ShowProfileNumber = ShowProfileNumber, ShowPk = ShowPk, ShowTerrainElevation = ShowTerrainElevation, ShowPartialDistance = ShowPartialDistance, TextDecimals = TextDecimals, ShowSkew = ShowSkew,
                ElevationsOnProfile = ElevationsOnProfile, DistancesOnProfile = DistancesOnProfile, SlopesOnProfile = SlopesOnProfile, ProfileDecimals = ProfileDecimals,
                VerticalProfileTexts = VerticalProfileTexts, CircleMarks = CircleMarks, Guitar = Guitar, GuitarDef = GuitarFile.Resolve(GuitarSpec),
                Marks = Marks == MarcasGuitarraTra.PorIntervalo ? GuitarMarks.Interval : GuitarMarks.PerVertex, MarkInterval = MarkInterval, ElementInterval = ElementInterval,
                OverlapControl = OverlapControl, GuitarDistances = GuitarDistances, GuitarElevations = GuitarElevations, GuitarCodes = GuitarCodes, GuitarVertical = GuitarVertical,
                GuitarReferenceLines = GuitarReferenceLines, Grid = Grid == RejillaTra.Rejilla ? DrawGrid.Grid : Grid == RejillaTra.ReglaVertical ? DrawGrid.Ruler : DrawGrid.None,
                GridDivisionsH = GridDivisionsH, GridDivisionsV = GridDivisionsV, TextPlacement = TextPlacement == TextosTra.Agrupados ? TextMode.Grouped : TextMode.Individual,
                TextStyle = TextStyle
            };
        }
    }

    /// <summary>Dibujar los cortes de un .TRA en planta (ITTRAPLANTA).</summary>
    public class CrossPlanCadOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero .TRA"), Description("Transversales cuyos cortes se dibujan.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero de eje (.EJE)"), Description("Eje sobre el que se dibujan. Vacío: se designa una polilínea de eje de IM-Terra.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("2. Anchura del corte"), DisplayName("Método"), Description("Automático: la anchura de cada corte del .TRA. Definido por usuario: la misma a izquierda y derecha.")]
        public AnchuraPlantaTra Width { get; set; } = AnchuraPlantaTra.Automatica;

        [Category("2. Anchura del corte"), DisplayName("Izquierda (m)"), Description("Anchura a la izquierda con el método definido por usuario.")]
        [Limits(0, 100000)]
        public double Left { get; set; } = 10;

        [Category("2. Anchura del corte"), DisplayName("Derecha (m)"), Description("Anchura a la derecha con el método definido por usuario.")]
        [Limits(0, 100000)]
        public double Right { get; set; } = 10;

        [Category("3. Rotular"), DisplayName("P.K."), Description("Texto «PK 0.000» a un lado del corte.")]
        public bool ShowPk { get; set; } = true;

        [Category("3. Rotular"), DisplayName("Numeración"), Description("Número del perfil al otro lado del corte.")]
        public bool ShowNumber { get; set; } = false;

        [Category("3. Rotular"), DisplayName("Pendientes"), Description("Pendiente de cada tramo (en %, «V.» si pasa del 100 %).")]
        public bool ShowSlopes { get; set; } = false;

        [Category("4. Opciones"), DisplayName("Altura de texto"), Description("Los textos de P.K. y numeración van al doble y los de pendiente al 40 %.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("4. Opciones"), DisplayName("Decimales del P.K."), Description("Decimales del texto del P.K.")]
        [Limits(0, 6)]
        public int PkDecimals { get; set; } = 3;

        [Category("4. Opciones"), DisplayName("Lado del P.K."), Description("Lado del corte en que va el P.K.")]
        public LadoPkTra PkSide { get; set; } = LadoPkTra.Izquierda;

        [Category("4. Opciones"), DisplayName("Capa"), Description("Capa de los cortes (PERTRAN-TRANS como el programa de referencia).")]
        public string Layer { get; set; } = "PERTRAN-TRANS";

        [Category("4. Opciones"), DisplayName("Limpiar la capa antes"), Description("Borra lo que hubiera en la capa antes de dibujar.")]
        public bool ClearLayer { get; set; } = false;

        [Category("4. Opciones"), DisplayName("Control de solape de pendientes (m)"), Description("Distancia mínima entre textos de pendiente a lo largo del corte; 0 = sin control.")]
        [Limits(0, 1000)]
        public double SlopeOverlap { get; set; } = 0;

        public CrossPlanOptions ToCore()
        {
            return new CrossPlanOptions
            {
                Width = Width == AnchuraPlantaTra.Usuario ? PlanWidthMode.UserDefined : PlanWidthMode.Automatic, Left = Left, Right = Right, ShowPk = ShowPk, ShowNumber = ShowNumber,
                ShowSlopes = ShowSlopes, TextHeight = TextHeight, PkDecimals = PkDecimals, PkSide = PkSide == LadoPkTra.Derecha ? PlanPkSide.Right : PlanPkSide.Left, Layer = Layer,
                SlopeOverlap = SlopeOverlap
            };
        }
    }

    /// <summary>Proyectar polilíneas 3D sobre una matriz dibujada (ITTRAPROYPOL).</summary>
    public class CrossProjPolOptions
    {
        [Category("1. Representación"), DisplayName("Bloque de alzado"), Description("Nombre del bloque que se inserta en cada cruce (por ejemplo Alz-Arbol1). Vacío: una marca (círculo) con la cota.")]
        public string Block { get; set; } = "";

        [Category("1. Representación"), DisplayName("Capa"), Description("Capa de las marcas. Vacío: la capa de cada polilínea.")]
        public string Layer { get; set; } = "";

        [Category("1. Representación"), DisplayName("Altura de texto"), Description("Altura de los rótulos de las marcas.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("1. Representación"), DisplayName("Rotular la cota"), Description("Escribe la cota de la polilínea junto a la marca.")]
        public bool LabelElevation { get; set; } = true;
    }

    /// <summary>Proyectar puntos sobre una matriz dibujada (ITTRAPROYPUN).</summary>
    public class CrossProjPunOptions
    {
        [Category("1. Parámetros"), DisplayName("Tolerancia de PK (m)"), Description("Un punto se proyecta en el perfil cuyo PK difiere del suyo en menos de esto.")]
        [Limits(0, 1000)]
        public double PkTolerance { get; set; } = 0.05;

        [Category("1. Parámetros"), DisplayName("Distancia máxima al eje (m)"), Description("Solo se proyectan los puntos a menos de esta distancia del eje.")]
        [Limits(0, 100000)]
        public double MaxDistance { get; set; } = 20;

        [Category("2. Representación"), DisplayName("Representación"), Description("Marca o bloque en cada punto.")]
        public RepresentacionPuntosTra Representation { get; set; } = RepresentacionPuntosTra.Marcas;

        [Category("2. Representación"), DisplayName("Bloque"), Description("Nombre del bloque con la representación en bloques.")]
        public string Block { get; set; } = "";

        [Category("2. Representación"), DisplayName("Capa"), Description("Capa de las marcas.")]
        public string Layer { get; set; } = "PERTRAN-PUNTOS";

        [Category("3. Rótulos"), DisplayName("Rotular puntos"), Description("Escribe los datos de cada punto junto a su marca.")]
        public bool Label { get; set; } = false;

        [Category("3. Rótulos"), DisplayName("Número"), Description("Número del punto.")]
        public bool ShowNumber { get; set; } = true;

        [Category("3. Rótulos"), DisplayName("Desplazamiento"), Description("Distancia al eje.")]
        public bool ShowOffset { get; set; } = true;

        [Category("3. Rótulos"), DisplayName("Cota"), Description("Cota del punto.")]
        public bool ShowElevation { get; set; } = true;

        [Category("3. Rótulos"), DisplayName("Código"), Description("Código del punto.")]
        public bool ShowCode { get; set; } = false;

        [Category("3. Rótulos"), DisplayName("Altura de texto"), Description("Altura de los rótulos.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;
    }

    /// <summary>Rotular distancia y cota en un perfil dibujado (ITTRAROTULAR).</summary>
    public class CrossAnnotateCadOptions
    {
        [Category("1. Rótulos"), DisplayName("Distancia"), Description("Rotula la distancia al eje del punto designado.")]
        public bool Distance { get; set; } = true;

        [Category("1. Rótulos"), DisplayName("Cota"), Description("Rotula la cota del punto designado.")]
        public bool Elevation { get; set; } = true;

        [Category("1. Rótulos"), DisplayName("Prefijo de la distancia"), Description("Texto delante de la distancia.")]
        public string DistancePrefix { get; set; } = "D:";

        [Category("1. Rótulos"), DisplayName("Prefijo de la cota"), Description("Texto delante de la cota.")]
        public string ElevationPrefix { get; set; } = "Cota:";

        [Category("2. Formato"), DisplayName("Vertical"), Description("Textos girados 90°.")]
        public bool Vertical { get; set; } = false;

        [Category("2. Formato"), DisplayName("Altura de texto"), Description("Altura de los rótulos.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("2. Formato"), DisplayName("Decimales"), Description("Decimales de la distancia y la cota.")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 3;
    }

    /// <summary>Buscar matrices de perfiles dibujadas (ITTRABUSCAR).</summary>
    public class CrossFindOptions
    {
        [Category("1. Búsqueda"), DisplayName("Título"), Description("Título de la matriz; vacío = todas las del dibujo.")]
        public string Title { get; set; } = "";

        [Category("1. Búsqueda"), DisplayName("Encuadrar la primera"), Description("Hace zoom a la primera matriz encontrada.")]
        public bool Zoom { get; set; } = true;
    }

    /// <summary>Borrar perfiles dibujados (ITTRABORRAR).</summary>
    public class CrossDeleteOptions
    {
        [Category("1. Qué se borra"), DisplayName("Título"), Description("Título de la matriz.")]
        public string Title { get; set; } = "";

        [Category("1. Qué se borra"), DisplayName("P.K. (vacío = toda la matriz)"), Description("P.K. de los perfiles que se borran, separados por «;». Vacío: toda la matriz.")]
        public string Pks { get; set; } = "";
    }

    /// <summary>Selector de un fichero de estilo .ITTDB existente.</summary>
    public class ItttdbOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "Estilo de transversales (*.ittdb)|*.ittdb|Todos los ficheros|*.*", Title = "Estilo de representación" })
                return dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero de estilo .ITTDB de salida.</summary>
    public class ItttdbSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new System.Windows.Forms.SaveFileDialog { Filter = "Estilo de transversales (*.ittdb)|*.ittdb", Title = "Grabar el estilo", DefaultExt = "ittdb", OverwritePrompt = false })
                return dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dlg.FileName : value;
        }
    }
}
