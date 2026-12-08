using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ajustes de la acotación de ejes (spec 061, RF-5, D-3): lo último elegido en «Acotar Eje», con los valores por defecto de el programa de referencia. Se guardan en la
    /// sección <c>Axis/Dimension</c> de <c>config.xml</c> (el programa de referencia los guarda en cada eje).
    /// </summary>
    public class AxisDimSettings
    {
        [Category("1. Marcas cortas"), DisplayName("Intervalo (m)"), Description("Distancia entre marcas cortas (0 = no se dibujan).")]
        [Limits(0, 100000)]
        public double ShortInterval { get; set; } = 10;
        [Category("1. Marcas cortas"), DisplayName("Longitud de la marca"), Description("Longitud de la marca corta (mm de papel: se multiplica por escala/1000).")]
        [Limits(0, 1000)]
        public double ShortLength { get; set; } = 3;
        [Category("1. Marcas cortas"), DisplayName("Longitud de la prolongación"), Description("Prolongación de la marca hacia el texto.")]
        [Limits(0, 1000)]
        public double ShortProlongation { get; set; } = 0;
        [Category("1. Marcas cortas"), DisplayName("Textos (0 sin, 1 izquierda, 2 centro, 3 derecha)"), Description("Lado del texto de las marcas cortas.")]
        [Limits(0, 3)]
        public int ShortText { get; set; } = 0;

        [Category("2. Marcas largas"), DisplayName("Intervalo (m)"), Description("Distancia entre marcas largas (0 = no se dibujan).")]
        [Limits(0, 100000)]
        public double LongInterval { get; set; } = 100;
        [Category("2. Marcas largas"), DisplayName("Longitud de la marca"), Description("Longitud de la marca larga.")]
        [Limits(0, 1000)]
        public double LongLength { get; set; } = 7;
        [Category("2. Marcas largas"), DisplayName("Longitud de la prolongación"), Description("Prolongación de la marca hacia el texto.")]
        [Limits(0, 1000)]
        public double LongProlongation { get; set; } = 15;
        [Category("2. Marcas largas"), DisplayName("Textos (0 sin, 1 izquierda, 2 centro, 3 derecha)"), Description("Lado del texto de las marcas largas.")]
        [Limits(0, 3)]
        public int LongText { get; set; } = 1;

        [Category("3. Puntos singulares"), DisplayName("Marcar los puntos singulares"), Description("Marca los nodos del eje con su PK y los elementos que unen.")]
        public bool SingularOn { get; set; } = true;
        [Category("3. Puntos singulares"), DisplayName("Longitud de la marca"), Description("Longitud de la marca de los puntos singulares.")]
        [Limits(0, 1000)]
        public double SingularLength { get; set; } = 7;
        [Category("3. Puntos singulares"), DisplayName("Longitud de la prolongación"), Description("Prolongación de la marca hacia el texto.")]
        [Limits(0, 1000)]
        public double SingularProlongation { get; set; } = 30;
        [Category("3. Puntos singulares"), DisplayName("Textos (0 sin, 1 izquierda, 2 centro, 3 derecha)"), Description("Lado del texto en las rectas.")]
        [Limits(0, 3)]
        public int SingularText { get; set; } = 3;
        [Category("3. Puntos singulares"), DisplayName("Textos en curvas (0 interior, 1 exterior, 2 ignorar)"), Description("Lado de los textos de las curvas y clotoides.")]
        [Limits(0, 2)]
        public int CurveSide { get; set; } = 0;

        [Category("4. General"), DisplayName("Puntos de intersección"), Description("Dibuja las tangentes de cada curva hasta su PI.")]
        public bool Intersections { get; set; } = false;
        [Category("4. General"), DisplayName("Invertir verticalmente"), Description("Gira 180° el sentido de rotulación de los textos.")]
        public bool InvertVertically { get; set; } = false;
        [Category("4. General"), DisplayName("Escala"), Description("Escala de las marcas y los textos (1:escala).")]
        [Limits(1, 1000000)]
        public double Scale { get; set; } = 1000;
        [Category("4. General"), DisplayName("Altura de texto"), Description("Altura de los textos (en unidades de dibujo).")]
        [Limits(0.001, 10000)]
        public double TextHeight { get; set; } = 1.5;
        [Category("4. General"), DisplayName("Capa"), Description("Capa de las marcas y los textos.")]
        public string Layer { get; set; } = "EJE-ACOTACION";
        [Category("4. General"), DisplayName("Estilo de texto"), Description("Estilo de los textos.")]
        public string Style { get; set; } = "STANDARD";
        [Category("4. General"), DisplayName("Rotular el nombre del eje"), Description("Escribe el nombre del eje en la capa EJE_PK.")]
        public bool AxisName { get; set; } = false;

        [Category("5. PKs específicos"), DisplayName("PKs específicos"), Description("Acota también los PK de la lista.")]
        public bool UseSpecific { get; set; } = false;
        [Category("5. PKs específicos"), DisplayName("Lista de PK (separados por «;»)"), Description("PK adicionales que se acotan con marca larga.")]
        public string SpecificPks { get; set; } = "";

        [Category("6. Diagrama de curvatura"), DisplayName("Factor de curvatura (K/R)"), Description("Factor de exageración del diagrama de curvatura (ordenada = factor / R).")]
        public double CurvatureFactor { get; set; } = 1000;
        [Category("7. Al crear un eje"), DisplayName("Acotar al convertir a eje"), Description("Valor de la casilla «Acotar Eje» de «Convertir a Eje».")]
        public bool OnConvert { get; set; } = false;
        [Category("7. Al crear un eje"), DisplayName("Acotar al dibujar un eje"), Description("Valor de la casilla «Acotar Eje» de «Dibujar Eje».")]
        public bool OnDraw { get; set; } = true;
        [Category("7. Al crear un eje"), DisplayName("Acotar un eje circular"), Description("Valor de la casilla «Acotar Eje» de «Eje Circular».")]
        public bool OnCircular { get; set; } = false;
        [Category("7. Al crear un eje"), DisplayName("Acotar al calcular alineaciones"), Description("Valor de la casilla «Acotar Eje» de «Calcular Alineaciones».")]
        public bool OnCalc { get; set; } = true;

        [Category("6. Diagrama de curvatura"), DisplayName("Altura de los textos"), Description("Altura de los textos del diagrama de curvatura.")]
        [Limits(0.001, 10000)]
        public double CurvatureTextHeight { get; set; } = 3;

        /// <summary>Opciones del núcleo con lo guardado (valores fuera de rango, a los de el programa de referencia).</summary>
        public AxisDimOptions ToOptions()
        {
            var o = new AxisDimOptions();
            o.Short = new DimMarkOptions(Math.Max(0, ShortInterval), Math.Max(0, ShortLength), Math.Max(0, ShortProlongation), Mode(ShortText));
            o.Long = new DimMarkOptions(Math.Max(0, LongInterval), Math.Max(0, LongLength), Math.Max(0, LongProlongation), Mode(LongText));
            o.Singular = new DimMarkOptions(0, Math.Max(0, SingularLength), Math.Max(0, SingularProlongation), Mode(SingularText));
            o.SingularOn = SingularOn;
            o.CurveSide = CurveSide == 1 ? DimCurveSide.Exterior : CurveSide == 2 ? DimCurveSide.Ignore : DimCurveSide.Interior;
            o.Intersections = Intersections; o.InvertVertically = InvertVertically;
            o.Scale = Scale > 0 ? Scale : 1000; o.TextHeight = TextHeight > 0 ? TextHeight : 1.5;
            o.Layer = string.IsNullOrWhiteSpace(Layer) ? "EJE-ACOTACION" : Layer.Trim();
            o.Style = string.IsNullOrWhiteSpace(Style) ? "STANDARD" : Style.Trim();
            o.AxisName = AxisName; o.UseSpecific = UseSpecific;
            o.SpecificPks.AddRange(ParsePks(SpecificPks));
            return o;
        }

        /// <summary>Guarda en los ajustes lo elegido en el cuadro.</summary>
        public void Set(AxisDimOptions o)
        {
            ShortInterval = o.Short.Interval; ShortLength = o.Short.Length; ShortProlongation = o.Short.Prolongation; ShortText = (int)o.Short.Text;
            LongInterval = o.Long.Interval; LongLength = o.Long.Length; LongProlongation = o.Long.Prolongation; LongText = (int)o.Long.Text;
            SingularOn = o.SingularOn; SingularLength = o.Singular.Length; SingularProlongation = o.Singular.Prolongation; SingularText = (int)o.Singular.Text;
            CurveSide = o.CurveSide == DimCurveSide.Exterior ? 1 : o.CurveSide == DimCurveSide.Ignore ? 2 : 0;
            Intersections = o.Intersections; InvertVertically = o.InvertVertically; Scale = o.Scale; TextHeight = o.TextHeight;
            Layer = o.Layer; Style = o.Style; AxisName = o.AxisName; UseSpecific = o.UseSpecific;
            SpecificPks = string.Join(";", o.SpecificPks.Select(p => p.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        static DimTextMode Mode(int v) { return v == 1 ? DimTextMode.Left : v == 2 ? DimTextMode.Center : v == 3 ? DimTextMode.Right : DimTextMode.None; }

        public static System.Collections.Generic.List<double> ParsePks(string s)
        {
            var res = new System.Collections.Generic.List<double>();
            if (string.IsNullOrWhiteSpace(s)) return res;
            foreach (var t in s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double v;
                if (double.TryParse(t.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) res.Add(v);
            }
            return res;
        }
    }
}
