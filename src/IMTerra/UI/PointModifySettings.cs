using System;
using System.ComponentModel;
using System.Xml.Serialization;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Modificar y localizar puntos (spec 054): opciones de ITPUNBUSCAR, ITPUNESCALA, ITPUNINC, ITPUNFORMATO, ITPUNGIRARTRESD e ITPUNEJES. Se muestran en un
    // diálogo con vista previa (Previews.For) y se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.PointEdit (secciones opcionales).

    /// <summary>Buscar Punto (ITPUNBUSCAR): solo el margen, que se pide en la línea de comandos.</summary>
    public class LocateOptions
    {
        [Category("1. Buscar"), DisplayName("Margen"), Description("La vista queda centrada en el punto con una altura de 2 × margen (20 por defecto, como el programa de referencia).")]
        [Limits(0.001, 1000000), DecimalPlaces(3, 1)]
        public double Margin { get; set; } = PointLocate.DefaultMargin;
    }

    /// <summary>Cambiar Escala (ITPUNESCALA).</summary>
    public class ScaleEditOptions
    {
        double _scale = 1000;

        [Category("1. Textos"), DisplayName("Altura de texto"), Description("Altura de los textos del punto en unidades del dibujo (también escala el símbolo). Al cambiar la escala se recalcula × nueva / vieja, como el programa de referencia: el tamaño en el papel no cambia.")]
        [Limits(0.001, 100000), DecimalPlaces(3, 0.1)]
        public double Height { get; set; } = 0.5;

        [Category("1. Textos"), DisplayName("Escala 1:n"), Description("Denominador de la escala del plano (50 a 50 000). Al cambiarlo, la altura se recalcula.")]
        [Limits(1, 1000000), DecimalPlaces(0, 50)]
        [RefreshProperties(RefreshProperties.All), XmlIgnore]
        public double Scale
        {
            get { return _scale; }
            set
            {
                if (value > 0 && _scale > 0 && Math.Abs(value - _scale) > 1e-12) Height = Math.Round(PointScale.HeightForScale(Height, _scale, value), 6);
                if (value > 0) _scale = value;
            }
        }

        /// <summary>La escala tal como se guarda (sin recalcular la altura al leer la configuración).</summary>
        [Browsable(false)]
        public double ScaleValue { get { return _scale; } set { if (value > 0) _scale = value; } }

        [Category("2. Bloques"), DisplayName("Modificar bloques que coinciden con puntos"), Description("Escala también, con el mismo factor que su punto, los bloques insertados a ≤ 1 mm en planta de un punto (los símbolos de ITPUNCOD). Las bases nunca.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ModifyBlocks { get; set; } = true;

        [Category("2. Bloques"), DisplayName("No modificar bloques de dos y tres puntos"), Description("Deja como están los bloques girados o de escala distinta en X e Y (los que se dibujan con dos o tres puntos: su tamaño lo da la distancia entre ellos).")]
        [TypeConverter(typeof(SiNoConverter))]
        [EnabledIf("ModifyBlocks", true)]
        public bool SkipTwoThreePoint { get; set; } = true;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum AccionIncertidumbre
    {
        [Description("Asignar")] Asignar,
        [Description("Eliminar")] Eliminar
    }

    /// <summary>Cambiar Incertidumbres (ITPUNINC).</summary>
    public class UncertaintyOptions
    {
        [Category("1. Operación"), DisplayName("Operación"), Description("Asignar incertidumbres a los puntos elegidos o quitárselas.")]
        public AccionIncertidumbre Action { get; set; } = AccionIncertidumbre.Asignar;

        [Category("2. Incertidumbres (m)"), DisplayName("X"), Description("Incertidumbre en X (m).")]
        [Limits(0, 1000), DecimalPlaces(3, 0.005), EnabledIf("Action", AccionIncertidumbre.Asignar)]
        public double X { get; set; } = Uncertainty.DefaultValue;

        [Category("2. Incertidumbres (m)"), DisplayName("Y"), Description("Incertidumbre en Y (m).")]
        [Limits(0, 1000), DecimalPlaces(3, 0.005), EnabledIf("Action", AccionIncertidumbre.Asignar)]
        public double Y { get; set; } = Uncertainty.DefaultValue;

        [Category("2. Incertidumbres (m)"), DisplayName("Z"), Description("Incertidumbre en Z (m).")]
        [Limits(0, 1000), DecimalPlaces(3, 0.005), EnabledIf("Action", AccionIncertidumbre.Asignar)]
        public double Z { get; set; } = Uncertainty.DefaultValue;

        [Category("2. Incertidumbres (m)"), DisplayName("Sobrescribir existentes"), Description("Sí: también cambian los puntos que ya tienen incertidumbres. No: esos se quedan como están (como el programa de referencia).")]
        [TypeConverter(typeof(SiNoConverter)), EnabledIf("Action", AccionIncertidumbre.Asignar)]
        public bool Overwrite { get; set; } = false;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SimboloPunto
    {
        [Description("Punto")] Punto = 0,
        [Description("Nada")] Nada = 1,
        [Description("+")] Mas = 2,
        [Description("× (el de siempre)")] Aspa = 3,
        [Description("Raya")] Raya = 4,
        [Description("Punto con círculo")] PuntoCirculo = 32,
        [Description("Círculo")] Circulo = 33,
        [Description("+ con círculo")] MasCirculo = 34,
        [Description("× con círculo")] AspaCirculo = 35,
        [Description("Raya con círculo")] RayaCirculo = 36,
        [Description("Punto con cuadrado")] PuntoCuadrado = 64,
        [Description("Cuadrado")] Cuadrado = 65,
        [Description("+ con cuadrado")] MasCuadrado = 66,
        [Description("× con cuadrado")] AspaCuadrado = 67,
        [Description("Raya con cuadrado")] RayaCuadrado = 68,
        [Description("Punto con círculo y cuadrado")] PuntoAmbos = 96,
        [Description("Círculo y cuadrado")] Ambos = 97,
        [Description("+ con círculo y cuadrado")] MasAmbos = 98,
        [Description("× con círculo y cuadrado")] AspaAmbos = 99,
        [Description("Raya con círculo y cuadrado")] RayaAmbos = 100
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum JustificacionTexto
    {
        [Description("Izquierda")] Izquierda,
        [Description("Centro")] Centro,
        [Description("Derecha")] Derecha
    }

    /// <summary>Cambiar Formato (ITPUNFORMATO): el <see cref="PointStyle"/> del núcleo en un cuadro de propiedades.</summary>
    public class PointStyleSettings
    {
        [Category("1. Punto"), DisplayName("Dibujar en 3D"), Description("Sí: el punto a su cota. No: en el plano Z = 0 (la cota se guarda igual).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Draw3D { get; set; } = true;

        [Category("1. Punto"), DisplayName("Color"), Description("Color del punto: 256 = PorCapa, 0 = PorBloque, 1-255 = color de AutoCAD. Los textos con color 0 lo siguen.")]
        [Limits(0, 256), DecimalPlaces(0, 1)]
        public int Color { get; set; } = 256;

        [Category("1. Punto"), DisplayName("Decimales de la cota"), Description("Decimales con que se escribe la cota. Las órdenes de edición vuelven a escribirla con los de la configuración de puntos.")]
        [Limits(0, 8), DecimalPlaces(0, 1)]
        public int Decimals { get; set; } = 2;

        [Category("2. Símbolo (todo el dibujo)"), DisplayName("Símbolo"), Description("Los 20 símbolos de el programa de referencia. Cambia en TODOS los puntos del dibujo: el símbolo es parte del bloque ITCP_PUNTO.")]
        public SimboloPunto Symbol { get; set; } = SimboloPunto.Aspa;

        [Category("2. Símbolo (todo el dibujo)"), DisplayName("Tamaño del símbolo"), Description("Tamaño del símbolo en alturas de texto (0,6 = el de siempre). Cambia en todos los puntos del dibujo.")]
        [Limits(0.01, 100), DecimalPlaces(2, 0.1)]
        public double SymbolSize { get; set; } = PointSymbol.DefaultSize;

        // ----- textos: misma forma para los tres
        [Category("3. Nombre"), DisplayName("Visible")] [TypeConverter(typeof(SiNoConverter))] public bool NameVisible { get; set; } = true;
        [Category("3. Nombre"), DisplayName("Altura"), Description("En alturas de texto del punto (1 = la del punto).")] [Limits(0.01, 100), DecimalPlaces(2, 0.1)] public double NameHeight { get; set; } = 1;
        [Category("3. Nombre"), DisplayName("Anchura"), Description("Factor de anchura.")] [Limits(0.01, 100), DecimalPlaces(2, 0.1)] public double NameWidth { get; set; } = 1;
        [Category("3. Nombre"), DisplayName("Ángulo (gon)"), Description("Giro del texto en gradianes, antihorario desde la horizontal.")] [Limits(-400, 400), DecimalPlaces(4, 10)] public double NameAngle { get; set; }
        [Category("3. Nombre"), DisplayName("Posición X"), Description("Desplazamiento horizontal desde el punto, en alturas de texto (negativo a la izquierda).")] [Limits(-1000, 1000), DecimalPlaces(2, 0.1)] public double NameDX { get; set; } = PointStyle.DefaultDX;
        [Category("3. Nombre"), DisplayName("Posición Y"), Description("Desplazamiento vertical desde el punto, en alturas de texto (negativo abajo).")] [Limits(-1000, 1000), DecimalPlaces(2, 0.1)] public double NameDY { get; set; } = PointStyle.DefaultNameDY;
        [Category("3. Nombre"), DisplayName("Justificación")] public JustificacionTexto NameJustify { get; set; } = JustificacionTexto.Izquierda;
        [Category("3. Nombre"), DisplayName("Color"), Description("0 = PorBloque (el del punto), 256 = PorCapa.")] [Limits(0, 256), DecimalPlaces(0, 1)] public int NameColor { get; set; }
        [Category("3. Nombre"), DisplayName("Estilo de texto"), Description("Vacío = el del bloque. Si no existe en el dibujo, no cambia.")] public string NameStyle { get; set; } = "";

        [Category("4. Cota"), DisplayName("Visible")] [TypeConverter(typeof(SiNoConverter))] public bool ZVisible { get; set; } = true;
        [Category("4. Cota"), DisplayName("Altura"), Description("En alturas de texto del punto (1 = la del punto).")] [Limits(0.01, 100), DecimalPlaces(2, 0.1)] public double ZHeight { get; set; } = 1;
        [Category("4. Cota"), DisplayName("Anchura"), Description("Factor de anchura.")] [Limits(0.01, 100), DecimalPlaces(2, 0.1)] public double ZWidth { get; set; } = 1;
        [Category("4. Cota"), DisplayName("Ángulo (gon)"), Description("Giro del texto en gradianes, antihorario desde la horizontal.")] [Limits(-400, 400), DecimalPlaces(4, 10)] public double ZAngle { get; set; }
        [Category("4. Cota"), DisplayName("Posición X"), Description("Desplazamiento horizontal desde el punto, en alturas de texto.")] [Limits(-1000, 1000), DecimalPlaces(2, 0.1)] public double ZDX { get; set; } = PointStyle.DefaultDX;
        [Category("4. Cota"), DisplayName("Posición Y"), Description("Desplazamiento vertical desde el punto, en alturas de texto.")] [Limits(-1000, 1000), DecimalPlaces(2, 0.1)] public double ZDY { get; set; } = PointStyle.DefaultZDY;
        [Category("4. Cota"), DisplayName("Justificación")] public JustificacionTexto ZJustify { get; set; } = JustificacionTexto.Izquierda;
        [Category("4. Cota"), DisplayName("Color"), Description("0 = PorBloque (el del punto), 256 = PorCapa.")] [Limits(0, 256), DecimalPlaces(0, 1)] public int ZColor { get; set; }
        [Category("4. Cota"), DisplayName("Estilo de texto"), Description("Vacío = el del bloque.")] public string ZStyle { get; set; } = "";

        [Category("5. Código"), DisplayName("Visible")] [TypeConverter(typeof(SiNoConverter))] public bool CodeVisible { get; set; } = true;
        [Category("5. Código"), DisplayName("Altura"), Description("En alturas de texto del punto (1 = la del punto).")] [Limits(0.01, 100), DecimalPlaces(2, 0.1)] public double CodeHeight { get; set; } = 1;
        [Category("5. Código"), DisplayName("Anchura"), Description("Factor de anchura.")] [Limits(0.01, 100), DecimalPlaces(2, 0.1)] public double CodeWidth { get; set; } = 1;
        [Category("5. Código"), DisplayName("Ángulo (gon)"), Description("Giro del texto en gradianes, antihorario desde la horizontal.")] [Limits(-400, 400), DecimalPlaces(4, 10)] public double CodeAngle { get; set; }
        [Category("5. Código"), DisplayName("Posición X"), Description("Desplazamiento horizontal desde el punto, en alturas de texto.")] [Limits(-1000, 1000), DecimalPlaces(2, 0.1)] public double CodeDX { get; set; } = PointStyle.DefaultDX;
        [Category("5. Código"), DisplayName("Posición Y"), Description("Desplazamiento vertical desde el punto, en alturas de texto.")] [Limits(-1000, 1000), DecimalPlaces(2, 0.1)] public double CodeDY { get; set; } = PointStyle.DefaultCodeDY;
        [Category("5. Código"), DisplayName("Justificación")] public JustificacionTexto CodeJustify { get; set; } = JustificacionTexto.Izquierda;
        [Category("5. Código"), DisplayName("Color"), Description("0 = PorBloque (el del punto), 256 = PorCapa.")] [Limits(0, 256), DecimalPlaces(0, 1)] public int CodeColor { get; set; }
        [Category("5. Código"), DisplayName("Estilo de texto"), Description("Vacío = el del bloque.")] public string CodeStyle { get; set; } = "";

        public PointStyle ToStyle()
        {
            return new PointStyle
            {
                Draw3D = Draw3D, Color = Color, Decimals = Decimals, Symbol = (int)Symbol, SymbolSize = SymbolSize,
                Name = Attr(NameVisible, NameHeight, NameWidth, NameAngle, NameDX, NameDY, NameJustify, NameColor, NameStyle),
                Z = Attr(ZVisible, ZHeight, ZWidth, ZAngle, ZDX, ZDY, ZJustify, ZColor, ZStyle),
                Code = Attr(CodeVisible, CodeHeight, CodeWidth, CodeAngle, CodeDX, CodeDY, CodeJustify, CodeColor, CodeStyle),
            };
        }

        static AttrStyle Attr(bool v, double h, double w, double a, double dx, double dy, JustificacionTexto j, int c, string s)
        {
            return new AttrStyle { Visible = v, Height = h, Width = w, Angle = a, DX = dx, DY = dy, Justify = (AttrJustify)(int)j, Color = c, TextStyle = s ?? "" };
        }

        public static PointStyleSettings From(PointStyle st)
        {
            var o = new PointStyleSettings
            {
                Draw3D = st.Draw3D, Color = st.Color, Decimals = st.Decimals,
                Symbol = Enum.IsDefined(typeof(SimboloPunto), st.Symbol) ? (SimboloPunto)st.Symbol : SimboloPunto.Aspa, SymbolSize = st.SymbolSize,
            };
            o.NameVisible = st.Name.Visible; o.NameHeight = st.Name.Height; o.NameWidth = st.Name.Width; o.NameAngle = st.Name.Angle; o.NameDX = st.Name.DX; o.NameDY = st.Name.DY; o.NameJustify = (JustificacionTexto)(int)st.Name.Justify; o.NameColor = st.Name.Color; o.NameStyle = st.Name.TextStyle;
            o.ZVisible = st.Z.Visible; o.ZHeight = st.Z.Height; o.ZWidth = st.Z.Width; o.ZAngle = st.Z.Angle; o.ZDX = st.Z.DX; o.ZDY = st.Z.DY; o.ZJustify = (JustificacionTexto)(int)st.Z.Justify; o.ZColor = st.Z.Color; o.ZStyle = st.Z.TextStyle;
            o.CodeVisible = st.Code.Visible; o.CodeHeight = st.Code.Height; o.CodeWidth = st.Code.Width; o.CodeAngle = st.Code.Angle; o.CodeDX = st.Code.DX; o.CodeDY = st.Code.DY; o.CodeJustify = (JustificacionTexto)(int)st.Code.Justify; o.CodeColor = st.Code.Color; o.CodeStyle = st.Code.TextStyle;
            return o;
        }
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum EjeGiro
    {
        [Description("X")] X,
        [Description("Y")] Y,
        [Description("Z")] Z
    }

    /// <summary>Girar Puntos (3D) (ITPUNGIRARTRESD).</summary>
    public class Rotate3DOptions
    {
        [Category("1. Origen"), DisplayName("Punto origen"), Description("Nombre de un punto que hace de origen. Vacío: se usan X, Y, Z (o se designa en pantalla al aceptar).")]
        public string OriginPoint { get; set; } = "";

        [Category("1. Origen"), DisplayName("X"), Description("Coordenada X del origen.")]
        [Limits(-1e9, 1e9), DecimalPlaces(3, 1)]
        public double OriginX { get; set; }

        [Category("1. Origen"), DisplayName("Y"), Description("Coordenada Y del origen.")]
        [Limits(-1e9, 1e9), DecimalPlaces(3, 1)]
        public double OriginY { get; set; }

        [Category("1. Origen"), DisplayName("Z"), Description("Coordenada Z del origen.")]
        [Limits(-1e9, 1e9), DecimalPlaces(3, 1)]
        public double OriginZ { get; set; }

        [Category("2. Giro"), DisplayName("Eje de giro"), Description("Los puntos giran alrededor de la paralela a este eje que pasa por el origen.")]
        public EjeGiro Axis { get; set; } = EjeGiro.Z;

        [Category("2. Giro"), DisplayName("Ángulo (gon)"), Description("En gradianes, según la regla de la mano derecha: positivo antihorario visto desde la punta del eje. En Z es al revés que «Girar puntos» (ITPUNGIRAR, horario).")]
        [Limits(-400, 400), DecimalPlaces(4, 10)]
        public double Angle { get; set; }
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenCoordenada
    {
        [Description("X")] X,
        [Description("-X")] MenosX,
        [Description("Y")] Y,
        [Description("-Y")] MenosY,
        [Description("Z")] Z,
        [Description("-Z")] MenosZ
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum FormatoEjes
    {
        XYZ, YXZ, ZXY, ZYX, NXYZ, NYXZ, NZXY, NZYX, NXZY, XY, YX, NXY, NYX, NCXYZ
    }

    /// <summary>Intercambio de Ejes con polilíneas (ITPUNEJES): la operación.</summary>
    public class AxisSwapOptions
    {
        [Category("2. Operación"), DisplayName("X nueva"), Description("Coordenada (o su opuesta) que pasa a ser la X.")]
        public OrigenCoordenada NewX { get; set; } = OrigenCoordenada.X;

        [Category("2. Operación"), DisplayName("Y nueva"), Description("Coordenada (o su opuesta) que pasa a ser la Y.")]
        public OrigenCoordenada NewY { get; set; } = OrigenCoordenada.Y;

        [Category("2. Operación"), DisplayName("Z nueva"), Description("Coordenada (o su opuesta) que pasa a ser la Z.")]
        public OrigenCoordenada NewZ { get; set; } = OrigenCoordenada.Z;

        public AxisSwapOp ToOp() { return new AxisSwapOp((AxisSource)(int)NewX, (AxisSource)(int)NewY, (AxisSource)(int)NewZ); }

        public void CopyOpTo(AxisSwapOptions o) { o.NewX = NewX; o.NewY = NewY; o.NewZ = NewZ; }
    }

    /// <summary>Intercambio de Ejes con fichero (ITPUNEJES ▸ Fichero): formatos de entrada y salida y la operación.</summary>
    public class AxisSwapFileOptions : AxisSwapOptions
    {
        [Category("1. Entrada"), DisplayName("Formato"), Description("Orden de los campos del fichero de entrada (N nombre, C código). Lo que siga a las columnas se conserva como código.")]
        public FormatoEjes InputFormat { get; set; } = FormatoEjes.NXYZ;

        [Category("1. Entrada"), DisplayName("Separador")]
        public FieldSeparator InputSeparator { get; set; } = FieldSeparator.Espacios;

        [Category("3. Salida"), DisplayName("Formato"), Description("Orden de los campos del fichero de salida. Se escriben con su nombre, su código y los decimales indicados (el programa de referencia los pierde).")]
        public FormatoEjes OutputFormat { get; set; } = FormatoEjes.NXYZ;

        [Category("3. Salida"), DisplayName("Separador")]
        public FieldSeparator OutputSeparator { get; set; } = FieldSeparator.Espacios;

        [Category("3. Salida"), DisplayName("Decimales"), Description("Decimales de X, Y y Z en la salida.")]
        [Limits(0, 8), DecimalPlaces(0, 1)]
        public int Decimals { get; set; } = 3;
    }
}
