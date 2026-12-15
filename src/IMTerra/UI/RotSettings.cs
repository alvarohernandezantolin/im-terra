using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Xml.Serialization;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Líneas de rotura (spec 051): opciones de ITROTVERIFICAR, ITROTEXPORTAR e ITROTIMPORTAR, que se muestran en cuadros con vista previa
    // (Previews.For). Se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.LineasRotura.Rot (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum FormatoRot
    {
        [Description("ref (.ROT, con números de punto)"), XmlEnum(RefProgram.RotFormat)] Numerado,
        [Description("ASCII (con coordenadas)")] Ascii
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoVerificarRot
    {
        [Description("Marcar errores")] Marcar,
        [Description("Crear puntos")] CrearPuntos
    }

    /// <summary>Verificar líneas de rotura (ITROTVERIFICAR).</summary>
    public class RotVerifySettings
    {
        [Category("1. Qué se comprueba"), DisplayName("Vértices sueltos"), Description("Vértices de las líneas que no coinciden en planta con ningún punto del dibujo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool LooseVertices { get; set; } = true;

        [Category("1. Qué se comprueba"), DisplayName("Puntos en línea"), Description("Puntos que caen sobre un tramo sin ser vértice de la línea (a la tolerancia de abajo o menos).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool PointsOnLine { get; set; } = true;

        [Category("1. Qué se comprueba"), DisplayName("Cruces"), Description("Cruces propios entre tramos, de la misma línea o de dos. Los extremos que se tocan no cuentan.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Crossings { get; set; } = true;

        [Category("1. Qué se comprueba"), DisplayName("Cotas de los vértices"), Description("Vértices de las líneas 3D que coinciden con un punto de otra cota. el programa de referencia no llegó a marcar nada con su «Comprobar polilíneas 3D».")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Elevations { get; set; } = false;

        [Category("1. Qué se comprueba"), DisplayName("Superficie"), Description("Tramos que no son arista de la superficie actual triangulada. Hace falta una superficie triangulada.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Segments { get; set; } = false;

        [Category("2. Capas"), DisplayName("Capas"), Description("Capas donde se miran las líneas. Vacío: las de roturas de la configuración que haya en el dibujo.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("3. Tolerancias (m)"), DisplayName("Distancia máxima vértice-punto"), Description("Un vértice y un punto coinciden si están a esta distancia en planta o menos.")]
        [Limits(0.00001, 100), DecimalPlaces(3, 0.001)]
        public double VertexTolerance { get; set; } = 0.001;

        [Category("3. Tolerancias (m)"), DisplayName("Tolerancia de puntos en línea"), Description("Un punto está en la línea si dista del tramo esta distancia en planta o menos.")]
        [EnabledIf("PointsOnLine")]
        [Limits(0.00001, 100), DecimalPlaces(3, 0.001)]
        public double LineTolerance { get; set; } = 0.001;

        [Category("3. Tolerancias (m)"), DisplayName("Tolerancia de cotas"), Description("Diferencia de cota entre vértice y punto a partir de la cual se marca.")]
        [EnabledIf("Elevations")]
        [Limits(0.00001, 100), DecimalPlaces(3, 0.001)]
        public double ElevationTolerance { get; set; } = 0.001;

        [Category("4. Resultado"), DisplayName("Modo"), Description("Marcar los errores con círculos en capas de error, o además crear un punto (código ERROR) en cada vértice suelto. Los demás errores siempre se marcan.")]
        public ModoVerificarRot Mode { get; set; } = ModoVerificarRot.Marcar;

        [Category("4. Resultado"), DisplayName("Radio de las marcas (m)"), Description("Radio de los círculos de error; el de los segmentos sin incluir es la mitad de su longitud.")]
        [Limits(0.001, 100000), DecimalPlaces(3, 0.5)]
        public double Radius { get; set; } = 1;

        [Category("4. Resultado"), DisplayName("Nivel de los puntos"), Description("Nivel de los puntos que se crean en el modo «Crear puntos».")]
        [EnabledIf("Mode", ModoVerificarRot.CrearPuntos)]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;

        [Category("4. Resultado"), DisplayName("Limpiar antes las capas de error"), Description("Borra los círculos que ya hubiera en las capas de error antes de marcar los nuevos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Clean { get; set; } = true;
    }

    /// <summary>Exportar líneas de rotura (ITROTEXPORTAR).</summary>
    public class RotExportSettings
    {
        [Category("1. Fichero"), DisplayName("Formato"), Description("ref: una línea de números de punto por polilínea, como el .ROT de el programa de referencia. ASCII: los vértices con sus coordenadas.")]
        public FormatoRot Format { get; set; } = FormatoRot.Numerado;

        [Category("2. Capas"), DisplayName("Capas"), Description("Se escriben todas las líneas y polilíneas de estas capas. Vacío: las de roturas de la configuración que haya en el dibujo.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("3. Puntos"), DisplayName("Distancia máxima vértice-punto (m)"), Description("En ref, un vértice toma el punto que coincide con él por X e Y a esta distancia o menos. La cota no cuenta.")]
        [EnabledIf("Format", FormatoRot.Numerado)]
        [Limits(0.00001, 100), DecimalPlaces(3, 0.001)]
        public double VertexTolerance { get; set; } = 0.001;
    }

    /// <summary>Importar líneas de rotura (ITROTIMPORTAR).</summary>
    public class RotImportSettings
    {
        [Category("1. Fichero"), DisplayName("Formato"), Description("ref: números de punto, que se buscan en los puntos del dibujo. ASCII: coordenadas.")]
        public FormatoRot Format { get; set; } = FormatoRot.Numerado;

        [Category("2. Capas"), DisplayName("Borrar capas antes"), Description("Borra las polilíneas y líneas que hubiera en las capas del fichero antes de dibujar, con confirmación. Las capas bloqueadas se saltan.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DeleteLayers { get; set; } = false;
    }

    /// <summary>Todo lo de verificar e intercambiar líneas de rotura que se recuerda entre sesiones.</summary>
    public class RotSettings
    {
        public RotVerifySettings Verify { get; set; } = new RotVerifySettings();
        public RotExportSettings Export { get; set; } = new RotExportSettings();
        public RotImportSettings Import { get; set; } = new RotImportSettings();
        /// <summary>Margen de localización de «Siguiente error»: la vista tiene el doble de altura (el programa de referencia: 20).</summary>
        public double Margin { get; set; } = 20;
        /// <summary>Última clase que se pidió a «Siguiente error».</summary>
        public string NextClass { get; set; } = "Todos";
        /// <summary>Carpeta del último fichero importado o exportado.</summary>
        public string LastFolder { get; set; } = "";
    }
}
