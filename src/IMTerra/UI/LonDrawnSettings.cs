using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Opciones de las órdenes sobre el perfil longitudinal dibujado (spec 064b): Incorpora, Proyectar Puntos y Polilínea en Perfil, Proyectar Puntos y
    // Longitudinal en Planta, Rotular, Insertar Bloques e Insertar Textos. Se guardan en config.xml (AppSettings.Longitudinales) con los valores por defecto
    // de el programa de referencia (§85) y se muestran con vista previa (Previews.For → LonDrawnPreview). «Capa» vacía = la capa actual, como el programa de referencia (D-16).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum RepresentacionPuntos
    {
        [Description("Marcas: línea y texto con los datos")] Marcas,
        [Description("Bloques del dibujo y texto con los datos")] Bloques
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SeleccionPolilineas
    {
        [Description("Gráficamente: se designan las polilíneas 3D")] Graficamente,
        [Description("Por capas: todas las polilíneas 3D de las capas indicadas")] PorCapas
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum JustificacionTextoPerfil
    {
        [Description("Izquierda")] Izquierda,
        [Description("Centro")] Centro,
        [Description("Derecha")] Derecha
    }

    /// <summary>Incorpora Perfil al Dibujo (ITPERINCORPORA).</summary>
    public class LonIncorporaOptions
    {
        [Category("1. Terreno"), DisplayName("Capa"), Description("Capa del terreno incorporado (el programa de referencia propone PERLONG-TERRENO).")]
        public string Layer { get; set; } = "PERLONG-TERRENO";

        [Category("1. Terreno"), DisplayName("Color"), Description("Color del terreno incorporado (índice 1-255; 0 = por capa).")]
        [Limits(0, 255)]
        public int Color { get; set; } = 3;

        [Category("2. Guitarra"), DisplayName("Nombre de la fila"), Description("Título de la fila de cotas que se añade a la guitarra (el programa de referencia: Cota Terreno).")]
        public string RowName { get; set; } = "Cota Terreno";
    }

    /// <summary>Proyectar Puntos en Perfil (ITPERPROYPUN): cuadro «Proyectar Puntos sobre Longitudinal».</summary>
    public class LonProjectPointsOptions
    {
        [Category("1. Puntos"), DisplayName("Puntos"), Description("Todos los del dibujo, designados o de un fichero.")]
        public OrigenPuntos Source { get; set; } = OrigenPuntos.Dibujo;

        [Category("1. Puntos"), DisplayName("Fichero de puntos"), Description("Con «Un fichero de puntos».")]
        [Editor(typeof(PointFileOpenEditor), typeof(UITypeEditor)), EnabledIf(nameof(Source), OrigenPuntos.Fichero)]
        public string PointsFile { get; set; } = "";

        [Category("1. Puntos"), DisplayName("Ignorar puntos exteriores"), Description("No dibuja los puntos fuera del perfil en PK o por debajo del plano de comparación (como el programa de referencia).")]
        public bool IgnoreExterior { get; set; } = true;

        [Category("2. Representación"), DisplayName("Representación"), Description("Marca (línea y texto) o bloque del dibujo en cada punto.")]
        public RepresentacionPuntos Representation { get; set; } = RepresentacionPuntos.Marcas;

        [Category("2. Representación"), DisplayName("Bloque"), Description("Bloque del dibujo; si no existe, se dibuja una marca.")]
        [EnabledIf(nameof(Representation), RepresentacionPuntos.Bloques)]
        public string Block { get; set; } = "";

        [Category("3. Información a rotular"), DisplayName("Número"), Description("Número (nombre) del punto.")]
        public bool Number { get; set; } = true;

        [Category("3. Información a rotular"), DisplayName("Desplazamiento"), Description("Distancia al eje, «D:» con 3 decimales (negativa a la izquierda).")]
        public bool Offset { get; set; } = true;

        [Category("3. Información a rotular"), DisplayName("Cota"), Description("«Z:» con 3 decimales.")]
        public bool Elevation { get; set; } = true;

        [Category("3. Información a rotular"), DisplayName("Código"), Description("Código del punto.")]
        public bool Code { get; set; } = false;

        [Category("3. Información a rotular"), DisplayName("Altura de texto"), Description("el programa de referencia: 1,5.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("4. Capa"), DisplayName("Capa"), Description("Vacía: la capa actual, como el programa de referencia.")]
        public string Layer { get; set; } = "";
    }

    /// <summary>Proyectar Polilínea en Perfil (ITPERPROYPOL).</summary>
    public class LonProjectPolylineOptions
    {
        [Category("1. Polilíneas"), DisplayName("Selección"), Description("Gráficamente o por capas (en la capa solo deben estar las polilíneas a proyectar).")]
        public SeleccionPolilineas Mode { get; set; } = SeleccionPolilineas.Graficamente;

        [Category("1. Polilíneas"), DisplayName("Capas"), Description("Con «Por capas»: capas separadas por comas.")]
        [EnabledIf(nameof(Mode), SeleccionPolilineas.PorCapas)]
        public string Layers { get; set; } = "";

        [Category("2. Dibujo"), DisplayName("Sufijo de capa"), Description("La polilínea proyectada va a la capa de la original + este sufijo (el programa de referencia: _Alzado).")]
        public string Suffix { get; set; } = "_Alzado";
    }

    /// <summary>Proyectar Puntos en Planta (ITPERPLANTAPUN): cuadro «Insertar bloques en Planta».</summary>
    public class LonPlanPointsOptions
    {
        [Category("1. Planta"), DisplayName("Bloque"), Description("Bloque del dibujo que se inserta en planta; vacío o inexistente: un círculo.")]
        public string Block { get; set; } = "";

        [Category("1. Planta"), DisplayName("Escala"), Description("Escala del plano (1:E); el bloque se inserta a E/1000 (el programa de referencia: 100 → 0,1).")]
        [Limits(1, 100000)]
        public double Scale { get; set; } = 100;

        [Category("1. Planta"), DisplayName("Capa en planta"), Description("el programa de referencia: LONG_PTPROY_PLANTA.")]
        public string PlanLayer { get; set; } = "LONG_PTPROY_PLANTA";

        [Category("2. Perfil"), DisplayName("Capa en el perfil"), Description("Círculo en el punto designado (el programa de referencia: LONG_PTPROY_ALZADO).")]
        public string ProfileLayer { get; set; } = "LONG_PTPROY_ALZADO";

        [Category("2. Perfil"), DisplayName("Radio del círculo"), Description("el programa de referencia: 0,1.")]
        [Limits(0.001, 1000)]
        public double Radius { get; set; } = 0.1;
    }

    /// <summary>Proyectar Longitudinal en Planta (ITPERAPLANTA).</summary>
    public class LonToPlanOptions
    {
        [Category("1. Dibujo"), DisplayName("Capa"), Description("Capa de la polilínea 3D; vacía: la capa actual, como el programa de referencia.")]
        public string Layer { get; set; } = "";
    }

    /// <summary>Rotular P.K. y Cota en Perfil (ITPERROTULAR): cuadro «Rotular Puntos en Perfil».</summary>
    public class LonLabelOptions
    {
        [Category("1. Rótulo"), DisplayName("Vertical"), Description("Textos verticales (el programa de referencia: Horizontal por defecto).")]
        public bool Vertical { get; set; } = false;

        [Category("1. Rótulo"), DisplayName("Distancias (P.K.)"), Description("Rotular el PK.")]
        public bool Pk { get; set; } = true;

        [Category("1. Rótulo"), DisplayName("Cotas"), Description("Rotular la cota del punto designado.")]
        public bool Elevation { get; set; } = true;

        [Category("1. Rótulo"), DisplayName("Rotular prefijo"), Description("«PK » y «Cota » delante del valor.")]
        public bool Prefix { get; set; } = true;

        [Category("2. Texto"), DisplayName("Altura de texto"), Description("el programa de referencia: 1,5.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("2. Texto"), DisplayName("Decimales"), Description("Comunes a PK y cota (el programa de referencia: 2).")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 2;

        [Category("3. Capa"), DisplayName("Capa"), Description("Vacía: la capa actual, como el programa de referencia.")]
        public string Layer { get; set; } = "";
    }

    /// <summary>Insertar Bloques (ITPERBLOQUE): cuadro «Insertar bloques manualmente».</summary>
    public class LonBlockOptions
    {
        [Category("1. Bloque"), DisplayName("Bloque"), Description("Bloque del dibujo; si no existe, se dibuja un círculo.")]
        public string Block { get; set; } = "";

        [Category("1. Bloque"), DisplayName("Factor de anchura"), Description("Escala X del bloque (el programa de referencia: 1).")]
        [Limits(0.001, 1000)]
        public double WidthFactor { get; set; } = 1;

        [Category("1. Bloque"), DisplayName("Altura sobre el perfil"), Description("Se suma a la cota del terreno en el PK designado.")]
        public double Height { get; set; } = 0;

        [Category("2. Texto"), DisplayName("Altura de texto"), Description("el programa de referencia: 1,5.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("2. Texto"), DisplayName("Texto"), Description("Opcional: vertical, bajo el bloque.")]
        public string Text { get; set; } = "";

        [Category("3. Capa"), DisplayName("Capa"), Description("Vacía: la capa actual, como el programa de referencia.")]
        public string Layer { get; set; } = "";
    }

    /// <summary>Insertar Textos (ITPERTEXTO): cuadro «Insertar textos manualmente».</summary>
    public class LonTextOptions
    {
        [Category("1. Texto"), DisplayName("Estilo"), Description("Estilo de texto del dibujo (el programa de referencia: STANDARD).")]
        public string Style { get; set; } = "STANDARD";

        [Category("1. Texto"), DisplayName("Altura"), Description("el programa de referencia: 2.")]
        [Limits(0.01, 1000)]
        public double Height { get; set; } = 2;

        [Category("1. Texto"), DisplayName("Justificación"), Description("Respecto a los dos puntos designados.")]
        public JustificacionTextoPerfil Justification { get; set; } = JustificacionTextoPerfil.Centro;

        [Category("2. Líneas"), DisplayName("Línea 1"), Description("Hasta cuatro líneas; las vacías no se escriben.")]
        public string Line1 { get; set; } = "";

        [Category("2. Líneas"), DisplayName("Línea 2"), Description("")]
        public string Line2 { get; set; } = "";

        [Category("2. Líneas"), DisplayName("Línea 3"), Description("")]
        public string Line3 { get; set; } = "";

        [Category("2. Líneas"), DisplayName("Línea 4"), Description("")]
        public string Line4 { get; set; } = "";

        [Category("3. Capa"), DisplayName("Capa"), Description("Vacía: la capa actual, como el programa de referencia.")]
        public string Layer { get; set; } = "";
    }
    /// <summary>Líneas Eléctricas ▸ Definir Catenaria (ITPERCATENARIA, spec 064c): valores de un .CTN nuevo, capas y paso. Los del cuadro «Definición de
    /// Líneas Eléctricas» van en el propio .CTN.</summary>
    public class LonCatenaryOptions
    {
        [Category("1. Fichero nuevo"), DisplayName("Parámetro (K)"), Description("Parámetro de la catenaria z = K·cosh((PK − m)/K) + c (el programa de referencia: 2000).")]
        [Limits(0.001, 1e9)]
        public double K { get; set; } = 2000;

        [Category("1. Fichero nuevo"), DisplayName("Distancia mínima al terreno"), Description("Gálibo que comprueba Verificar (el programa de referencia: 5).")]
        [Limits(0, 1000)]
        public double MinClearance { get; set; } = 5;

        [Category("1. Fichero nuevo"), DisplayName("Longitud cadena aisladores"), Description("Solo se guarda y se lista, como en el programa de referencia (0,5).")]
        [Limits(0, 100)]
        public double Insulator { get; set; } = 0.5;

        [Category("1. Fichero nuevo"), DisplayName("Altura libre de un apoyo nuevo"), Description("Altura de la cabeza del apoyo sobre el terreno (el programa de referencia: 20).")]
        [Limits(0, 1000)]
        public double Height { get; set; } = 20;

        [Category("2. Dibujo"), DisplayName("Capa de la catenaria"), Description("el programa de referencia: CATENARIA.")]
        public string Layer { get; set; } = "CATENARIA";

        [Category("2. Dibujo"), DisplayName("Capa de los apoyos"), Description("el programa de referencia: CATENARIA_APOYO.")]
        public string SupportLayer { get; set; } = "CATENARIA_APOYO";

        [Category("2. Dibujo"), DisplayName("Color de los apoyos"), Description("Índice de color (el programa de referencia: 2, amarillo; 0 = por capa).")]
        [Limits(0, 255)]
        public int SupportColor { get; set; } = 2;

        [Category("2. Dibujo"), DisplayName("Paso (m de PK)"), Description("Separación de los vértices de la catenaria y de los puntos que comprueba Verificar (el programa de referencia: 0,5).")]
        [Limits(0.01, 100)]
        public double Step { get; set; } = 0.5;
    }

    /// <summary>Dibujo ▸ Dibujar Hojas de Cartografía (ITPERHOJAS, spec 064d): cuadro «Hojas de Cartografía» de el programa de referencia (§87).</summary>
    public class LonSheetsOptions
    {
        [Category("1. Formato"), DisplayName("Dimensiones del papel"), Description("Nombre del formato de HOJAS.DAT de el programa de referencia: DIN-A0, DIN-A1, DIN-A2, DIN-A3 o USER (si no está el programa de referencia, los mismos valores).")]
        public string Paper { get; set; } = "DIN-A0";

        [Category("1. Formato"), DisplayName("Escala horizontal (1:n)"), Description("el programa de referencia: 1000.")]
        [Limits(1, 1000000)]
        public double HorizontalScale { get; set; } = 1000;

        [Category("1. Formato"), DisplayName("Escala vertical (1:n)"), Description("el programa de referencia: 100. Se guarda con cada hoja.")]
        [Limits(1, 1000000)]
        public double VerticalScale { get; set; } = 100;

        [Category("1. Formato"), DisplayName("Longitud de perfil por hoja (m)"), Description("0 = la de el programa de referencia: (ancho del papel − márgenes − 100 mm de títulos de la guitarra) × escala; DIN-A3 a 1:500 da 110 m.")]
        [Limits(0, 1000000)]
        public double LengthPerSheet { get; set; } = 0;

        [Category("2. Solape"), DisplayName("Hoja anterior (m)"), Description("Lo que cada hoja empieza antes de su tramo (el programa de referencia: 5).")]
        [Limits(0, 10000)]
        public double Before { get; set; } = 5;

        [Category("2. Solape"), DisplayName("Hoja posterior (m)"), Description("Lo que cada hoja acaba después de su tramo (el programa de referencia: 5).")]
        [Limits(0, 10000)]
        public double After { get; set; } = 5;

        [Category("3. Altura"), DisplayName("Ocupación (mm)"), Description("Altura de la planta en la hoja; 0 = la mitad de la altura del papel, como el programa de referencia. No puede pasar de la altura de la hoja.")]
        [Limits(0, 10000)]
        public double Occupation { get; set; } = 0;

        [Category("4. Representación"), DisplayName("Capa"), Description("Capa de los marcos (el programa de referencia muestra HOJAS pero dibuja en la actual; aquí se usa esta, D-27). Vacía = la actual.")]
        public string Layer { get; set; } = "HOJAS";

        [Category("4. Representación"), DisplayName("Limpiar capa"), Description("Borra antes los marcos de hojas de cartografía que haya en esa capa.")]
        public bool CleanLayer { get; set; } = false;

        [Category("4. Representación"), DisplayName("Altura del número (mm)"), Description("Altura en el papel del número de hoja que se escribe en el centro del marco; 0 = sin número.")]
        [Limits(0, 1000)]
        public double NumberHeight { get; set; } = 5;
    }

    /// <summary>Dibujo ▸ Dibujar Sección en Perfil (ITPERSECCION, spec 064d): cuadro «Dibujar Sección en Perfil» de el programa de referencia (manual, cap. 9).</summary>
    public class LonSectionOptions
    {
        [Category("1. Dibujar"), DisplayName("Terreno"), Description("Dibuja el terreno de la sección (de las transversales del segmento).")]
        public bool Terrain { get; set; } = true;

        [Category("1. Dibujar"), DisplayName("Sección"), Description("Dibuja la sección terminada (plataforma, cunetas y taludes).")]
        public bool Section { get; set; } = true;

        [Category("2. Rotular"), DisplayName("Textos"), Description("«P.K.: … Sd: … St: …»: superficies de desmonte y terraplén, como el programa de referencia.")]
        public bool Texts { get; set; } = true;

        [Category("2. Rotular"), DisplayName("Marco"), Description("Rectángulo alrededor de la sección.")]
        public bool Frame { get; set; } = true;

        [Category("2. Rotular"), DisplayName("Altura de texto"), Description("En unidades del dibujo.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("3. Dibujo"), DisplayName("Representar como bloque"), Description("Cada sección en un bloque insertado en el punto designado, para poder moverla entera.")]
        public bool AsBlock { get; set; } = true;

        [Category("3. Dibujo"), DisplayName("Margen del marco (m)"), Description("Separación del marco a la sección y al terreno.")]
        [Limits(0, 1000)]
        public double Margin { get; set; } = 2;

        [Category("3. Dibujo"), DisplayName("Capa"), Description("Vacía: la capa actual, como el programa de referencia.")]
        public string Layer { get; set; } = "";
    }
}
