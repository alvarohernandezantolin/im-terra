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
    }
}
