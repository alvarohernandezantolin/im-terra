using System.ComponentModel;

namespace IMTerra.UI
{
    /// <summary>
    /// Ajustes de las utilidades de ejes (spec 062, D-8): lo último elegido en «Distancias entre Ejes», en el dibujo de intersecciones y en «Convertir Eje a
    /// Polilínea». Se guardan en la sección <c>Axis/Util</c> de <c>config.xml</c>.
    /// </summary>
    public class AxisUtilSettings
    {
        [Category("1. Distancias entre ejes"), DisplayName("Distancia perpendicular al (0 principal, 1 secundario)"), Description("Eje al que es perpendicular la distancia.")]
        [Limits(0, 1)]
        public int DistMode { get; set; } = 0;
        [Category("1. Distancias entre ejes"), DisplayName("Intervalo (m)"), Description("Distancia entre PK del eje principal.")]
        [Limits(0, 100000)]
        public double DistInterval { get; set; } = 0;
        [Category("1. Distancias entre ejes"), DisplayName("Desplazamiento del principal"), Description("Positivo a la derecha del sentido del PK.")]
        public double DistMainOffset { get; set; } = 0;
        [Category("1. Distancias entre ejes"), DisplayName("Desplazamiento del secundario"), Description("Positivo a la derecha del sentido del PK.")]
        public double DistSecondaryOffset { get; set; } = 0;

        [Category("2. Dibujo de intersecciones"), DisplayName("Escala"), Description("Escala de los textos (1:escala).")]
        [Limits(1, 1000000)]
        public double DrawScale { get; set; } = 1000;
        [Category("2. Dibujo de intersecciones"), DisplayName("Altura de texto"), Description("Altura de los textos con la escala 1000.")]
        [Limits(0.001, 10000)]
        public double DrawTextHeight { get; set; } = 1.5;
        [Category("2. Dibujo de intersecciones"), DisplayName("Capa"), Description("Capa de los textos de las intersecciones.")]
        public string DrawLayer { get; set; } = "EJE-ACOTACION";
        [Category("2. Dibujo de intersecciones"), DisplayName("Borrar intersecciones anteriores"), Description("Borra los textos de intersecciones dibujados antes.")]
        public bool DrawEraseOld { get; set; } = true;
        [Category("2. Dibujo de intersecciones"), DisplayName("Incluir extremos de los ejes"), Description("Rotula también el inicio y el final de cada eje.")]
        public bool DrawIncludeEnds { get; set; } = true;

        [Category("3. Eje a polilínea"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de las clotoides.")]
        [Limits(0.001, 100000)]
        public double PolyInterval { get; set; } = 1;

        [Category("4. Comprobar normativa"), DisplayName("Velocidad de proyecto (km/h)"), Description("Velocidad de proyecto de la norma 3.1-IC (spec 062b).")]
        [Limits(1, 300)]
        public double NormSpeed { get; set; } = 80;
        [Category("4. Comprobar normativa"), DisplayName("Grupo de carreteras"), Description("1, 2 o 3 (tablas de radio mínimo de la 3.1-IC).")]
        [Limits(1, 3)]
        public int NormGroup { get; set; } = 1;
        [Category("4. Comprobar normativa"), DisplayName("Sentido de circulación único"), Description("Coordinación de radios para sentido único.")]
        public bool NormOneWay { get; set; } = false;
        [Category("4. Comprobar normativa"), DisplayName("Mostrar también lo que se cumple"), Description("Abre una segunda ventana con las comprobaciones que se cumplen.")]
        public bool NormShowPassed { get; set; } = false;

        [Category("5. Convertir ejes"), DisplayName("Formato de entrada"), Description("Último formato elegido para convertir a .EJE (0 LandXML … 5 Ferrovial; spec 062c).")]
        [Limits(0, 5)]
        public int ConvertInput { get; set; } = 0;
        [Category("5. Convertir ejes"), DisplayName("Formato de salida"), Description("Último formato elegido para convertir desde .EJE (0 LandXML … 5 Ferrovial; spec 062c).")]
        [Limits(0, 5)]
        public int ConvertOutput { get; set; } = 0;

        [Category("6. Listado de visibilidad"), DisplayName("Segmento"), Description("Último segmento (.ITSEG) estudiado (spec 062d).")]
        public string VisibSegment { get; set; } = "";
        [Category("6. Listado de visibilidad"), DisplayName("Intervalo (m)"), Description("Distancia entre las filas del listado.")]
        [Limits(0.001, 100000)]
        public double VisibInterval { get; set; } = 5;
        [Category("6. Listado de visibilidad"), DisplayName("Sentido inverso"), Description("Hacia los PK menores.")]
        public bool VisibReverse { get; set; } = false;
        [Category("6. Listado de visibilidad"), DisplayName("Velocidad de operación"), Description("Distancia de parada con la velocidad de operación (como el programa de referencia, da la de proyecto mientras el segmento no tenga velocidades de operación).")]
        public bool VisibOperating { get; set; } = false;
        [Category("6. Listado de visibilidad"), DisplayName("Altura de vista del conductor (m)"), Description("Sobre la rasante (norma 3.1-IC: 1,10).")]
        [Limits(0, 100)]
        public double VisibEyeHeight { get; set; } = 1.1;
        [Category("6. Listado de visibilidad"), DisplayName("Altura del obstáculo (m)"), Description("Sobre la rasante (norma 3.1-IC: 0,50).")]
        [Limits(0, 100)]
        public double VisibTargetHeight { get; set; } = 0.5;
        [Category("6. Listado de visibilidad"), DisplayName("Desplazamiento del conductor (m)"), Description("A la derecha del eje, en los dos sentidos; se usa como mínimo 0,5, como el programa de referencia.")]
        [Limits(0, 100)]
        public double VisibOffset { get; set; } = 1.5;
    }
}
