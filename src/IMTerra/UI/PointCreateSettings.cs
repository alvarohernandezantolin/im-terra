using System;
using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Crear Puntos (spec 053): opciones de ITPUNEJETRA, ITPUNEJELON e ITPUNATRTXT. Se muestran en un diálogo con vista previa (Previews.For)
    // y se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.PointEdit (secciones opcionales).

    /// <summary>Eje y perfiles transversales a puntos (ITPUNEJETRA).</summary>
    public class CrossPointsSettings
    {
        [Category("1. Perfiles"), DisplayName("PK inicial"), Description("Primer PK que se convierte (incluido). 0 = desde el principio del eje.")]
        [Limits(0, 10000000), DecimalPlaces(3, 1)]
        public double PkStart { get; set; } = 0;

        [Category("1. Perfiles"), DisplayName("PK final"), Description("Último PK que se convierte (incluido). 0 = hasta el final del eje (y 1 mm más, D-3).")]
        [Limits(0, 10000000), DecimalPlaces(3, 1)]
        public double PkEnd { get; set; } = 0;

        [Category("2. Puntos"), DisplayName("Nivel"), Description("Nivel de los puntos creados.")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;

        [Category("2. Puntos"), DisplayName("Asignar códigos a puntos"), Description("Sí: el código de cada vértice del perfil (p. ej. «REF»). No: «P.K.:» y el PK del perfil, como el programa de referencia.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AssignCodes { get; set; } = false;

        [Category("3. Dibujo"), DisplayName("Dibujar en planta"), Description("Una polilínea 3D por perfil (capa PERTRAN-TRANS).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawProfiles { get; set; } = false;

        [Category("3. Dibujo"), DisplayName("Dibujar contorno"), Description("Una polilínea 3D cerrada con el primer y el último perfil enteros y los extremos de los demás (capa ROT-CONTORNO).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawContour { get; set; } = false;
    }

    /// <summary>Eje y perfil longitudinal a puntos (ITPUNEJELON).</summary>
    public class ProfilePointsSettings
    {
        [Category("1. Perfil"), DisplayName("PK inicial"), Description("Primer PK que se convierte (incluido). 0 = desde el principio del eje.")]
        [Limits(0, 10000000), DecimalPlaces(3, 1)]
        public double PkStart { get; set; } = 0;

        [Category("1. Perfil"), DisplayName("PK final"), Description("Último PK que se convierte (incluido). 0 = hasta el final del eje. Los vértices a más de 1 mm fuera del eje no dan punto.")]
        [Limits(0, 10000000), DecimalPlaces(3, 1)]
        public double PkEnd { get; set; } = 0;

        [Category("2. Puntos"), DisplayName("Nivel"), Description("Nivel de los puntos creados. El código es el de cada vértice del perfil.")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;
    }

    /// <summary>Convertir atributos a texto (ITPUNATRTXT).</summary>
    public class AttrTextSettings
    {
        [Category("1. Capas"), DisplayName("Puntos"), Description("Capa de los puntos simples (se crea con color 2 si falta).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string PointLayer { get; set; } = "PUNTOS_1";

        [Category("1. Capas"), DisplayName("Nombre"), Description("Capa del texto del nombre (color 7 si falta).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string NameLayer { get; set; } = "PUNTOS-N_1";

        [Category("1. Capas"), DisplayName("Cota"), Description("Capa del texto de la cota (color 1 si falta).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string ZLayer { get; set; } = "PUNTOS-Z_1";

        [Category("1. Capas"), DisplayName("Código"), Description("Capa del texto del código (color 3 si falta).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string CodeLayer { get; set; } = "PUNTOS-CODIGOS_1";

        [Category("2. Puntos"), DisplayName("Borrar puntos"), Description("Borra los puntos de IM-Terra (bloques) después de crear los textos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ErasePoints { get; set; } = false;
    }
}
