using System;
using System.Collections.Generic;
using System.ComponentModel;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de la edición de puntos (spec 021). Cada operación tiene su clase de opciones, que se muestra en un diálogo con
    // vista previa (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.PointEdit.

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoCotaPunto { Relativa, Absoluta }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OperacionCodigo { [Description("Añadir un código")] Anadir, [Description("Quitar un código")] Quitar, [Description("Sustituir el código")] Sustituir }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum NivelPunto { [Description("Por defecto")] PorDefecto, Relleno, Rotura, [Description("Información")] Informacion, Replanteo }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum AccionFiltro { Borrar, [Description("Cambiar de capa")] CambiarCapa }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoGiroPunto { [Description("Relativo (ángulo − referencia)")] Relativo, [Description("Absoluto (el ángulo)")] Absoluto }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoTraslado { [Description("Relativo (desplazamiento)")] Relativo, [Description("Absoluto (de un origen a un destino)")] Absoluto }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoInterpolar
    {
        [Description("Número de puntos")] Numero,
        [Description("Distancia desde el primer punto")] Distancia,
        [Description("Incremento de distancia")] IncrementoDistancia,
        [Description("Cota")] Cota,
        [Description("Incremento de cota")] IncrementoCota,
        [Description("Designar coordenadas")] Coordenadas
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TipoRejillaPunto { Rectangular, Triangular }

    /// <summary>Cambiar cota (RF-2).</summary>
    public class ElevationEditOptions
    {
        [Category("Cota"), DisplayName("Tipo"), Description("Relativa: se suma el valor a la cota de cada punto. Absoluta: todos los puntos pasan a ese valor.")]
        public ModoCotaPunto Mode { get; set; } = ModoCotaPunto.Relativa;

        [Category("Cota"), DisplayName("Valor"), Description("Metros que se suman (relativa) o cota que se asigna (absoluta). Con «Cota de la superficie» y relativa, es la diferencia sobre la superficie.")]
        public double Value { get; set; } = 0;

        [Category("Cota"), DisplayName("Cota de la superficie"), Description("Sí: cada punto toma la cota de la superficie actual en su X, Y (más el valor si es relativa). Los puntos fuera de la superficie no cambian.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool FromSurface { get; set; } = false;
    }

    /// <summary>Añadir, quitar o sustituir códigos (RF-3).</summary>
    public class CodeEditOptions
    {
        [Category("Código"), DisplayName("Operación"), Description("Añadir un código al primero o último lugar del código de cada punto, quitar una de sus partes o sustituir el código completo.")]
        public OperacionCodigo Operation { get; set; } = OperacionCodigo.Anadir;

        [Category("Código"), DisplayName("Código"), Description("El código que se añade, quita o pone en su lugar (por ejemplo PT).")]
        public string Code { get; set; } = "";

        [Category("Código"), DisplayName("Añadir al final"), Description("Sí: al último lugar (ALB → ALB,PT). No: al primero (ALB → PT,ALB).")]
        [EnabledIf(nameof(Operation), OperacionCodigo.Anadir)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool AtEnd { get; set; } = true;

        [Category("Separador"), DisplayName("Incluir separador"), Description("Sí: entre el código nuevo y el anterior se pone el separador. No: se concatenan tal cual.")]
        [EnabledIf(nameof(Operation), OperacionCodigo.Anadir)]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseSeparator { get; set; } = true;

        [Category("Separador"), DisplayName("Separador"), Description("Separa las partes de un código (por defecto una coma). Se usa también al quitar un código.")]
        [EnabledIf(nameof(Operation), OperacionCodigo.Anadir, OperacionCodigo.Quitar)]
        public string Separator { get; set; } = ",";
    }

    /// <summary>Cambiar capa (RF-4).</summary>
    public class LayerEditOptions
    {
        [Category("Capa"), DisplayName("Capa del código"), Description("Sí: cada punto pasa a la capa de su código (el primer componente antes de coma o espacio; sin código, la capa de puntos). Se crean las capas que falten.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ByCode { get; set; } = true;

        [Category("Capa"), DisplayName("Capa"), Description("Capa a la que pasan todos los puntos seleccionados.")]
        [Editor(typeof(LayerNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        [EnabledIf(nameof(ByCode), false)]
        public string Layer { get; set; } = "";
    }

    /// <summary>Cambiar nivel (RF-5).</summary>
    public class LevelEditOptions
    {
        [Category("Nivel"), DisplayName("Nivel"), Description("Nivel de el programa de referencia que se asigna a los puntos seleccionados.")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;
    }

    /// <summary>Renumerar (RF-7).</summary>
    public class RenumberEditOptions
    {
        [Category("Rango"), DisplayName("Punto inicial"), Description("Primer número del rango a renumerar; vacío = desde el menor. Solo dígitos.")]
        public string From { get; set; } = "";

        [Category("Rango"), DisplayName("Punto final"), Description("Último número del rango; vacío = hasta el mayor. Solo dígitos.")]
        public string To { get; set; } = "";

        [Category("Números nuevos"), DisplayName("Nuevo punto inicial"), Description("Número que recibe el primer punto del rango.")]
        [Limits(0, 999999999999)]
        public double NewStart { get; set; } = 1;

        [Category("Números nuevos"), DisplayName("Respetar saltos"), Description("Sí: nuevo = nuevo inicial + (viejo − inicial), así los saltos de la numeración se conservan. No: numeración correlativa con el incremento.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool KeepGaps { get; set; } = true;

        [Category("Números nuevos"), DisplayName("Incremento"), Description("Diferencia entre números consecutivos cuando no se respetan los saltos.")]
        [Limits(1, 1000000)]
        [EnabledIf(nameof(KeepGaps), false)]
        public double Increment { get; set; } = 1;

        [Category("Números nuevos"), DisplayName("Ignorar alfanuméricos"), Description("Los puntos con nombre no numérico no se renumeran (si se desmarca, se avisa de cuántos son).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool IgnoreAlphanumeric { get; set; } = true;
    }

    /// <summary>Filtrar puntos (RF-8).</summary>
    public class FilterEditOptions
    {
        [Category("Filtro"), DisplayName("Distancia mínima"), Description("Los puntos que están más cerca que esto de otro conservado (el de menor número) se eliminan.")]
        [Limits(0.0001, 1000000)]
        public double MinDistance { get; set; } = 0.5;

        [Category("Filtro"), DisplayName("Distancia 3D"), Description("Sí: la distancia incluye la cota. No: solo en planta.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Use3D { get; set; } = false;

        [Category("Resultado"), DisplayName("Los sobrantes se"), Description("Borrar los puntos eliminados o cambiarlos a una capa.")]
        public AccionFiltro Action { get; set; } = AccionFiltro.Borrar;

        [Category("Resultado"), DisplayName("Capa de los sobrantes"), Description("Capa a la que pasan los puntos eliminados (se crea si no existe).")]
        [Editor(typeof(LayerNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        [EnabledIf(nameof(Action), AccionFiltro.CambiarCapa)]
        public string Layer { get; set; } = "PUNTOS-FILTRADOS";
    }

    /// <summary>Girar puntos (RF-10).</summary>
    public class RotateEditOptions
    {
        [Category("Origen"), DisplayName("Origen X"), Description("Coordenada X del centro del giro (si no se usa un punto).")]
        public double OriginX { get; set; } = 0;

        [Category("Origen"), DisplayName("Origen Y"), Description("Coordenada Y del centro del giro (si no se usa un punto).")]
        public double OriginY { get; set; } = 0;

        [Category("Origen"), DisplayName("Punto origen"), Description("Nombre de un punto del dibujo que sirve de centro del giro (queda fijo). Vacío = usar las coordenadas.")]
        public string OriginPoint { get; set; } = "";

        [Category("Giro"), DisplayName("Tipo"), Description("Relativo: el giro es el ángulo menos el ángulo de referencia. Absoluto: el giro es el ángulo.")]
        public ModoGiroPunto Mode { get; set; } = ModoGiroPunto.Relativo;

        [Category("Giro"), DisplayName("Ángulo de referencia (gon)"), Description("Solo en el giro relativo: ángulo del que se parte.")]
        [EnabledIf(nameof(Mode), ModoGiroPunto.Relativo)]
        public double Reference { get; set; } = 0;

        [Category("Giro"), DisplayName("Ángulo (gon)"), Description("En gradianes (400 = una vuelta) y en sentido horario, como el programa de referencia.")]
        public double Angle { get; set; } = 0;
    }

    /// <summary>Trasladar puntos (RF-11).</summary>
    public class TranslateEditOptions
    {
        [Category("Traslado"), DisplayName("Tipo"), Description("Relativo: se da el desplazamiento. Absoluto: se dan un origen y un destino y el desplazamiento es destino − origen.")]
        public ModoTraslado Mode { get; set; } = ModoTraslado.Relativo;

        [Category("Traslado"), DisplayName("Solo planimétrico"), Description("Sí: solo cambian X e Y (la cota no).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool PlanimetricOnly { get; set; } = true;

        [Category("Desplazamiento (relativo)"), DisplayName("Desplazamiento X"), EnabledIf(nameof(Mode), ModoTraslado.Relativo)]
        public double DX { get; set; } = 0;

        [Category("Desplazamiento (relativo)"), DisplayName("Desplazamiento Y"), EnabledIf(nameof(Mode), ModoTraslado.Relativo)]
        public double DY { get; set; } = 0;

        [Category("Desplazamiento (relativo)"), DisplayName("Desplazamiento Z"), Description("Solo cuenta si «Solo planimétrico» está en No."), EnabledIf(nameof(Mode), ModoTraslado.Relativo)]
        public double DZ { get; set; } = 0;

        [Category("Origen y destino (absoluto)"), DisplayName("Origen X"), EnabledIf(nameof(Mode), ModoTraslado.Absoluto)]
        public double FromX { get; set; } = 0;

        [Category("Origen y destino (absoluto)"), DisplayName("Origen Y"), EnabledIf(nameof(Mode), ModoTraslado.Absoluto)]
        public double FromY { get; set; } = 0;

        [Category("Origen y destino (absoluto)"), DisplayName("Origen Z"), EnabledIf(nameof(Mode), ModoTraslado.Absoluto)]
        public double FromZ { get; set; } = 0;

        [Category("Origen y destino (absoluto)"), DisplayName("Destino X"), EnabledIf(nameof(Mode), ModoTraslado.Absoluto)]
        public double ToX { get; set; } = 0;

        [Category("Origen y destino (absoluto)"), DisplayName("Destino Y"), EnabledIf(nameof(Mode), ModoTraslado.Absoluto)]
        public double ToY { get; set; } = 0;

        [Category("Origen y destino (absoluto)"), DisplayName("Destino Z"), EnabledIf(nameof(Mode), ModoTraslado.Absoluto)]
        public double ToZ { get; set; } = 0;
    }

    /// <summary>Interpolar puntos (RF-12).</summary>
    public class InterpolateEditOptions
    {
        [Category("Interpolación"), DisplayName("Método"), Description("Cómo se reparten los puntos entre el primero y el segundo.")]
        public MetodoInterpolar Method { get; set; } = MetodoInterpolar.Numero;

        [Category("Interpolación"), DisplayName("Valor"), Description("Número de puntos, distancia, incremento de distancia, cota o incremento de cota (según el método).")]
        [EnabledIf(nameof(Method), MetodoInterpolar.Numero, MetodoInterpolar.Distancia, MetodoInterpolar.IncrementoDistancia, MetodoInterpolar.Cota, MetodoInterpolar.IncrementoCota)]
        public double Value { get; set; } = 3;

        [Category("Puntos nuevos"), DisplayName("Código"), Description("Código de los puntos creados (por defecto «Interpolado», como el programa de referencia).")]
        public string Code { get; set; } = "Interpolado";

        [Category("Puntos nuevos"), DisplayName("Nivel"), Description("Nivel de los puntos creados.")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;

        [Category("Puntos nuevos"), DisplayName("Primer nombre"), Description("Número del primer punto creado; vacío = el siguiente al mayor del dibujo.")]
        public string FirstName { get; set; } = "";
    }

    /// <summary>Puntos en rejilla (RF-13).</summary>
    public class GridEditOptions
    {
        [Category("Rejilla"), DisplayName("Tipo"), Description("Rectangular, o triangular (las filas impares desplazadas medio intervalo).")]
        public TipoRejillaPunto Kind { get; set; } = TipoRejillaPunto.Rectangular;

        [Category("Rejilla"), DisplayName("Intervalo X"), Limits(0.0001, 1000000)]
        public double StepX { get; set; } = 10;

        [Category("Rejilla"), DisplayName("Intervalo Y"), Limits(0.0001, 1000000)]
        public double StepY { get; set; } = 10;

        [Category("Rejilla"), DisplayName("Numerar en zigzag"), Description("Las filas impares se numeran de derecha a izquierda.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Zigzag { get; set; } = false;

        [Category("Puntos nuevos"), DisplayName("Primer nombre"), Description("Número del primer punto; vacío = el siguiente al mayor del dibujo.")]
        public string FirstName { get; set; } = "";

        [Category("Puntos nuevos"), DisplayName("Código")]
        public string Code { get; set; } = "";

        [Category("Puntos nuevos"), DisplayName("Nivel")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;

        [Category("Cota"), DisplayName("Cota de la superficie"), Description("Sí: la cota sale de la superficie actual (los puntos fuera de ella no se crean). No: cota constante.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool FromSurface { get; set; } = false;

        [Category("Cota"), DisplayName("Cota constante"), EnabledIf(nameof(FromSurface), false)]
        public double ConstantZ { get; set; } = 0;
    }

    /// <summary>Puntos en pendiente (RF-14).</summary>
    public class SlopeEditOptions
    {
        [Category("Pendiente"), DisplayName("Pendiente (%)"), Description("Con signo: positiva sube en la dirección que marque la primera coordenada.")]
        public double Percent { get; set; } = 5;

        [Category("Puntos nuevos"), DisplayName("Código"), Description("Código de los puntos creados (por defecto «Insertado», como el programa de referencia).")]
        public string Code { get; set; } = "Insertado";

        [Category("Puntos nuevos"), DisplayName("Nivel")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenSeleccion { [Description("Todos los puntos")] Todos, [Description("Designar en pantalla")] Pantalla }

    /// <summary>Selección común de puntos (RF-1): los criterios indicados se combinan con «y»; vacío = sin criterio. No se guarda en la configuración.</summary>
    public class PointSelectionOptions
    {
        [Category("Puntos"), DisplayName("Puntos"), Description("Todos los puntos del dibujo o los que se designen en pantalla (los criterios de abajo se aplican después).")]
        public OrigenSeleccion Source { get; set; } = OrigenSeleccion.Todos;

        [Category("Criterios"), DisplayName("Números"), Description("Lista y rangos de números de punto: 5-35, 40, A3. Los rangos dan los puntos que existen entre esos números.")]
        public string Numbers { get; set; } = "";

        [Category("Criterios"), DisplayName("Código"), Description("Códigos (con ? y *, varios separados por comas): BT, LEL, BR*. Casa también con una parte de un código compuesto (LEL,CAS). Vacío = sin criterio.")]
        public string Code { get; set; } = "";

        [Category("Criterios"), DisplayName("Niveles"), Description("Niveles (0-4 o su nombre) separados por comas: 1,3 o Relleno,Rotura.")]
        public string Levels { get; set; } = "";

        [Category("Criterios"), DisplayName("Capa"), Description("Capas (con ? y *, varias separadas por comas).")]
        public string Layer { get; set; } = "";

        [Category("Criterios"), DisplayName("Cota desde"), Description("Cota mínima (los puntos sin cota quedan fuera si se indica alguna). Vacío = sin límite.")]
        public string ZFrom { get; set; } = "";

        [Category("Criterios"), DisplayName("Cota hasta"), Description("Cota máxima. Vacío = sin límite.")]
        public string ZTo { get; set; } = "";

        [Category("Criterios"), DisplayName("Grupo"), Description("Nombre de un grupo de puntos (ITPUNGRUPO).")]
        public string Group { get; set; } = "";

        [Category("Criterios"), DisplayName("Invertir"), Description("Sí: se eligen los puntos que NO cumplen los criterios.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Invert { get; set; } = false;

        static bool TryNum(string t, out double v)
        {
            v = 0;
            return GeomUtil.TryParseDouble((t ?? "").Trim(), (t ?? "").Contains(",") && !(t ?? "").Contains("."), out v);
        }

        /// <summary>Convierte las opciones en una consulta del núcleo; los textos que no se entienden se avisan en <paramref name="warnings"/>.</summary>
        public PointQuery ToQuery(PointGroups groups, List<string> warnings)
        {
            var q = new PointQuery { Invert = Invert };
            if (!string.IsNullOrWhiteSpace(Numbers)) q.Numbers = Numbers;
            if (!string.IsNullOrWhiteSpace(Code)) q.Code = Code;
            if (!string.IsNullOrWhiteSpace(Layer)) q.Layer = Layer;
            if (!string.IsNullOrWhiteSpace(Levels))
            {
                q.Levels = new List<int>();
                foreach (string t in Levels.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int lv;
                    if (IMTerra.Core.Levels.TryParse(t, out lv)) q.Levels.Add(lv);
                    else if (warnings != null) warnings.Add("Nivel no válido: " + t.Trim());
                }
            }
            double z;
            if (!string.IsNullOrWhiteSpace(ZFrom)) { if (TryNum(ZFrom, out z)) q.ZFrom = z; else if (warnings != null) warnings.Add("Cota desde no válida: " + ZFrom); }
            if (!string.IsNullOrWhiteSpace(ZTo)) { if (TryNum(ZTo, out z)) q.ZTo = z; else if (warnings != null) warnings.Add("Cota hasta no válida: " + ZTo); }
            if (!string.IsNullOrWhiteSpace(Group))
            {
                q.GroupNames = groups == null ? null : groups.NamesOf(Group);
                if (q.GroupNames == null) { q.GroupNames = new HashSet<string>(); if (warnings != null) warnings.Add("No existe el grupo '" + Group.Trim() + "'."); }
            }
            return q;
        }
    }

    /// <summary>Contenedor de las opciones de edición de puntos en <c>config.xml</c>.</summary>
    public class PointEditOptions
    {
        public ElevationEditOptions Elevation { get; set; } = new ElevationEditOptions();
        public CodeEditOptions Code { get; set; } = new CodeEditOptions();
        public LayerEditOptions Layer { get; set; } = new LayerEditOptions();
        public LevelEditOptions Level { get; set; } = new LevelEditOptions();
        public RenumberEditOptions Renumber { get; set; } = new RenumberEditOptions();
        public FilterEditOptions Filter { get; set; } = new FilterEditOptions();
        public RotateEditOptions Rotate { get; set; } = new RotateEditOptions();
        public TranslateEditOptions Translate { get; set; } = new TranslateEditOptions();
        public InterpolateEditOptions Interpolate { get; set; } = new InterpolateEditOptions();
        public GridEditOptions Grid { get; set; } = new GridEditOptions();
        public SlopeEditOptions Slope { get; set; } = new SlopeEditOptions();
        /// <summary>Crear Puntos (spec 053).</summary>
        public CrossPointsSettings CrossPoints { get; set; } = new CrossPointsSettings();
        public ProfilePointsSettings ProfilePoints { get; set; } = new ProfilePointsSettings();
        public AttrTextSettings AttrText { get; set; } = new AttrTextSettings();
        /// <summary>Modificar y localizar (spec 054).</summary>
        public LocateOptions Locate { get; set; } = new LocateOptions();
        public ScaleEditOptions Scale { get; set; } = new ScaleEditOptions();
        public UncertaintyOptions Uncertainty { get; set; } = new UncertaintyOptions();
        public PointStyleSettings Format { get; set; } = new PointStyleSettings();
        public Rotate3DOptions Rotate3D { get; set; } = new Rotate3DOptions();
        public AxisSwapFileOptions AxisSwap { get; set; } = new AxisSwapFileOptions();
        /// <summary>Códigos y resto (spec 055).</summary>
        public ClassifyOptions Classify { get; set; } = new ClassifyOptions();
        public CodePolyOptions CodePoly { get; set; } = new CodePolyOptions();
        public RotulateOptions Rotulate { get; set; } = new RotulateOptions();
        public CompareFilesOptions CompareFiles { get; set; } = new CompareFilesOptions();
    }
}
