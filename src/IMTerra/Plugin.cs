using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;

[assembly: ExtensionApplication(typeof(IMTerra.Plugin))]
[assembly: CommandClass(typeof(IMTerra.GeneralCommands))]

namespace IMTerra
{
    public class Plugin : IExtensionApplication
    {
        public static string Version => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        public static bool IsCoreConsole =>
            Process.GetCurrentProcess().ProcessName.IndexOf("accoreconsole", StringComparison.OrdinalIgnoreCase) >= 0;

        public void Initialize()
        {
            CadUtil.Msg("IM-Terra " + Version + " cargado. Escriba ITAYUDA para ver los comandos.");
            if (IsCoreConsole) return;
            try { UpdateService.StartupCheck(); }
            catch (System.Exception ex) { CadUtil.Msg("Comprobación de actualizaciones no disponible: " + ex.Message); }
            try { if (UI.AppSettings.Current.Images.AutoGeoref) ImageAutoGeoref.Enable(true); }
            catch (System.Exception ex) { CadUtil.Msg("Georreferencia automática no disponible: " + ex.Message); }
            try { InitRibbon(); }
            catch (System.Exception ex) { CadUtil.Msg("No se pudo crear la cinta IM-Terra: " + ex.Message); }
            try { InitMenu(); }
            catch (System.Exception ex) { CadUtil.Msg("No se pudo crear el menú IM-Terra: " + ex.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InitRibbon() => UI.RibbonBuilder.Init();

        /// <summary>Menú de la barra (spec 033): solo BricsCAD lo crea; en AutoCAD no hace nada.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InitMenu() => UI.MenuHost.Init();

        public void Terminate() { }
    }

    public class GeneralCommands
    {
        internal static readonly string[][] Commands =
        {
            new[] { "PUNTOS", "" },
            new[] { "ITPUNIMP", "Importar puntos de fichero de texto/CSV (campos, separador y decimales configurables)" },
            new[] { "ITPUNEXP", "Exportar puntos, vértices, bloques... a fichero de texto/CSV" },
            new[] { "ITPUNINS", "Insertar puntos designando en pantalla" },
            new[] { "ITPUNCONV", "Convertir entidades de dibujo (bloques, polilíneas, textos...) en puntos" },
            new[] { "ITPUNVIS", "Visibilidad y altura de los atributos de los puntos" },
            new[] { "ITPUNINFO", "Información de la nube de puntos" },
            new[] { "ITPUNLIST", "Listado de puntos (nombre, X, Y, Z, código) en ventana, tabla del dibujo, CSV o listado de texto como el de el programa de referencia" },
            new[] { "ITPUNCOD", "Dibujar a partir de códigos: líneas (' I' inicio, ' F' fin, ' C' cierre), arcos (CI, CC, CF, CP) y bloques según la BDC de el programa de referencia" },
            new[] { "EDICIÓN DE PUNTOS", "" },
            new[] { "ITPUNCOTA", "Cambiar la cota de los puntos seleccionados: absoluta, relativa o la de la superficie actual" },
            new[] { "ITPUNCODIGO", "Añadir (al primero o último lugar, con separador), quitar o sustituir el código de los puntos" },
            new[] { "ITPUNCAPA", "Cambiar de capa los puntos: a la capa de su código (primer componente antes de coma o espacio) o a una elegida" },
            new[] { "ITPUNNIVEL", "Cambiar el nivel de los puntos (por defecto, relleno, rotura, información, replanteo)" },
            new[] { "ITPUNGRUPO", "Grupos de puntos: crear, editar (números y rangos), borrar y listar" },
            new[] { "ITPUNRENUM", "Renumerar un rango de puntos: respetando saltos o correlativo con incremento (no aplica si repitiera nombres)" },
            new[] { "ITPUNFILTRO", "Filtrar puntos: elimina o cambia de capa los más cercanos que una distancia mínima (2D o 3D), conservando el de menor número" },
            new[] { "ITPUNGIRAR", "Girar puntos en gradianes (sentido horario) alrededor de unas coordenadas o de un punto" },
            new[] { "ITPUNTRASL", "Trasladar puntos con un desplazamiento o de un origen a un destino (por defecto solo en planta)" },
            new[] { "ITPUNINTERP", "Interpolar puntos entre dos puntos: por número, distancia, cota o coordenadas" },
            new[] { "ITPUNREJILLA", "Crear puntos en rejilla rectangular o triangular entre dos esquinas" },
            new[] { "ITPUNPEND", "Crear puntos en pendiente a partir de un punto (la primera coordenada marca la dirección)" },
            new[] { "ITPUNCOMP", "Comparar las cotas de los puntos con la superficie actual (tabla Z − CS)" },
            new[] { "SUPERFICIES Y MALLAS", "" },
            new[] { "ITSUPACT", "Superficie actual desde fichero (.SUP de REF, LandXML, mallas .MDE, GeoTIFF, ASC) y, opcionalmente, dibujarla" },
            new[] { "ITSUPCREAR", "Crear superficie (triangulación) desde puntos, curvas de nivel y líneas; con líneas de rotura, contorno, islas y filtros; guarda .SUP o LandXML" },
            new[] { "ITSUPGUARDAR", "Guardar la superficie actual como .SUP de el programa de referencia" },
            new[] { "ITSUPCONTORNO", "Hallar el contorno de la superficie actual (polilínea 3D cerrada) y sus islas" },
            new[] { "ITSUPEDITAR", "Editar la superficie actual: invertir diagonal, insertar línea, borrar triángulo/líneas/vértice, editar vértice, incorporar puntos y roturas, cambiar cotas (con deshacer)" },
            new[] { "ITSUPDIB", "Dibujar la superficie actual" },
            new[] { "ITSUPDEMALLA", "Crear una superficie triangulada a partir de una malla (.MDE, .ASC, GeoTIFF): 2 o 4 triángulos por celda, otra dimensión de celda y contorno" },
            new[] { "ITSUPCOMO", "Representar la superficie actual como caras 3D, sólidos 2D, polilíneas 3D o malla policara" },
            new[] { "ITSUPHUECOS", "Rellenar los huecos interiores de la superficie actual (uno señalado, buscarlos o todos menos las islas), sin añadir vértices" },
            new[] { "ITSUPGOTA", "Caída de gota: recorrido del agua por la máxima pendiente desde cada punto, con sus distancias" },
            new[] { "ITSUPBORRAR", "Borrar la superficie actual del dibujo (y lo que IM-Terra dibujó de ella); el fichero no se toca" },
            new[] { "ITSUPINFO", "Información de la superficie actual" },
            new[] { "ITSUPZ", "Consultar la cota de la superficie en puntos" },
            new[] { "ITSUPEXP", "Exportar la superficie actual (LandXML / ASC)" },
            new[] { "CURVADO", "" },
            new[] { "ITCURVAR", "Generar curvas de nivel de la superficie actual" },
            new[] { "ITETIQ", "Etiquetar curvas de nivel (automático por separación o alineado por la máxima pendiente, manual, líneas de dirección)" },
            new[] { "ITBORRAETIQ", "Borrar etiquetas de curvas y/o cotas (aunque compartan capa)" },
            new[] { "ITCOTAS", "Situar cotas sobre el terreno (un clic, rejilla, zonas llanas, pistas)" },
            new[] { "PERFILES", "" },
            new[] { "ITPERLON", "Perfil longitudinal de un eje o de varias líneas" },
            new[] { "ITGUITARRA", "Definición de guitarras: elementos, orden y escalas; abre, importa el .GTR de el programa de referencia y guarda en .ITGTR" },
            new[] { "ITPERTRANS", "Perfiles transversales de un eje" },
            new[] { "ITPERLIST", "Listado de un perfil longitudinal .LON (P.K., cota, parcial, pendiente, código) en ventana, tabla del dibujo, CSV o listado de texto como el de el programa de referencia" },
            new[] { "VOLÚMENES", "" },
            new[] { "ITVOLUMEN", "Cubicación entre dos superficies (desmonte y terraplén): por mallas, como Diferencia de Superficies y de Mallas de el programa de referencia, o por triangulación exacta; con contorno, factores, filtro de cotas, tierra vegetal, capas de volúmenes, zonas, mapa de celdas coloreadas e informe (texto y CSV)" },
            new[] { "MAPAS DEL TERRENO", "" },
            new[] { "ITMAPALT", "Mapa de alturas: celdas de una malla coloreadas por la cota máxima de sus cuatro nodos (caras 3D o imagen)" },
            new[] { "ITMAPPEND", "Mapa de pendientes por triángulo: máxima o en una dirección (con signo), rango, paletas y contornos de zonas" },
            new[] { "ITMAPDIR", "Mapa de direcciones de pendientes: 8 sectores de 50 gon por el acimut del descenso" },
            new[] { "ITMAPFLE", "Flechas de pendiente: una por triángulo hacia el descenso máximo, con la pendiente en %" },
            new[] { "ITMAPRUG", "Mapa de rugosidad (máximo menos mínimo de la ventana 3×3) como imagen georreferenciada" },
            new[] { "ITMAPVIS", "Mapa de visibilidad desde uno o varios puntos (altura, distancia máxima), como imagen georreferenciada" },
            new[] { "ITLINVIS", "Línea de visibilidad entre un observador y destinos, en dos colores" },
            new[] { "ITMAPSOMB", "Mapa de sombras: sombreado con azimut y altitud solares, como imagen de 8 bits" },
            new[] { "MALLAS", "" },
            new[] { "ITMALCREAR", "Crear una malla regular desde la superficie actual, puntos o curvas (nodos en múltiplos de la celda)" },
            new[] { "ITMALSUAVIZAR", "Suavizar una malla: media de la ventana cuadrada del radio, con iteraciones" },
            new[] { "ITMALHUECOS", "Rellenar los huecos cerrados de una malla" },
            new[] { "ITMALPICOS", "Eliminar picos: nodos que sobresalen o se hunden solos" },
            new[] { "ITMALFILTRAR", "Filtrar una malla por cota o por diferencia con las vecinas" },
            new[] { "ITMALREMUESTREAR", "Remuestrear una malla a otra celda y/o ventana" },
            new[] { "ITMALVACIAR", "Vaciar una malla: eliminar las cotas del interior de polilíneas" },
            new[] { "ITMALFUSIONAR", "Fusionar dos o más mallas" },
            new[] { "ITMALDESPLAZAR", "Desplazar una malla en X, Y y Z" },
            new[] { "ITMALLEER", "Leer una malla de caras 3D del dibujo" },
            new[] { "ITMALINFO", "Información de una malla: límites, áreas, nodos e histograma" },
            new[] { "CURVAS", "" },
            new[] { "ITCVGENERALIZAR", "Generalizar curvas: Douglas-Peucker o Visvalingam con la tolerancia propuesta por la escala (0,0002 × escala)" },
            new[] { "ITCVFILTRAR", "Filtrar vértices de curvas: Túnel, Punto medio o Segmento interior" },
            new[] { "ITCVSUAVIZAR", "Suavizar curvas (Catmull-Rom por los vértices, factor 1 a 10)" },
            new[] { "ITCVDISCRETIZAR", "Discretizar curvas: vértices cada intervalo en rectas y arcos" },
            new[] { "ITCVUNIR", "Unir curvas por sus extremos (tolerancia, capa y cota; marca las de distinta cota)" },
            new[] { "ITCVPARTIR", "Partir curvas por los cruces con una polilínea de referencia" },
            new[] { "ITCVRECORTAR", "Recortar curvas por un borde, borrando el interior o el exterior" },
            new[] { "ITCVSEPARAR", "Separar curvas normales y directoras por capas según su cota" },
            new[] { "ITCVCOTA", "Cambiar la cota de una polilínea, de un vértice o interpolarla entre dos vértices" },
            new[] { "ITCVELEVAR", "Elevar polilíneas a las curvas de nivel que cruzan" },
            new[] { "ITCVINTERPOLAR", "Interpolar curvas intermedias entre dos curvas" },
            new[] { "TRANSFORMACIONES", "" },
            new[] { "ITTRDEFINIR", "Sistemas locales: calcular una transformación (traslación, Helmert, afín, proyectiva; 2D, 3D, 2D+1D) con pares de puntos o parámetros y guardar el .NTR" },
            new[] { "ITTRPUNTOS", "Aplicar un .NTR a los puntos de IM-Terra (en su sitio o creando puntos con prefijo)" },
            new[] { "ITTRDIBUJO", "Aplicar un .NTR a las entidades del dibujo (completo, capas o designadas)" },
            new[] { "ITTRFICHERO", "Aplicar un .NTR a un fichero de puntos" },
            new[] { "ITPLANAPROY", "Planas a proyectadas: escala desde un origen con el factor de la proyección" },
            new[] { "ITPROYAPLANA", "Proyectadas a planas: escala inversa desde un origen" },
            new[] { "EJES", "" },
            new[] { "ITEJE", "Convertir polilínea a eje: PK, azimut y radio de una polilínea de rectas y arcos; inserta curvas y exporta a .EJE" },
            new[] { "ITEJEINFO", "Información de eje: PK, desplazamiento, azimut y radio de un punto, o el punto de un PK" },
            new[] { "ITEJELISTAR", "Listar eje: elementos y puntos por intervalo de PK" },
            new[] { "ITEJEEXPORTAR", "Exportar un eje a un fichero .EJE de el programa de referencia" },
            new[] { "ITEJEIMPORTAR", "Importar un .EJE de el programa de referencia (rectas, arcos y clotoides) como eje" },
            new[] { "ITEJECLOTOIDE", "Adaptar a clotoide: clotoide de entrada, arco y clotoide de salida en un vértice entre dos rectas, con el radio y el parámetro A o la longitud" },
            new[] { "ITEJERECTA", "Adaptar a recta: sustituye una curva o clotoide por las rectas que se cortan en su vértice" },
            new[] { "ITALINCALCULAR", "Calcular alineaciones: recalcula un eje con alineaciones tipadas (fija 2P1R, giratoria y móvil), del dibujo o de un .EJE" },
            new[] { "ITALINLISTAR", "Listar alineaciones: tipo, radio, A1, A2, puntos y retranqueo, y los elementos que resultan" },
            new[] { "ITALINEDITAR", "Editar alineación: cambia un dato de una alineación (radio, A1, A2, punto o retranqueo) y recalcula el eje" },
            new[] { "ITALINIMPORTAR", "Importar un .EJE de el programa de referencia con su bloque de alineaciones" },
            new[] { "ITALINEXPORTAR", "Exportar un eje a .EJE con su bloque de alineaciones" },
            new[] { "ITRASDEFINIR", "Definir rasante sobre el perfil: vértices de una polilínea con acuerdos verticales (Kv o radio), PK y cotas reales; exporta a .RAS" },
            new[] { "ITRASEDITAR", "Editar rasante por PK: insertar, borrar, mover, acuerdo (Kv, radio, tangente, flecha), punto de paso, desplazar e invertir" },
            new[] { "ITRASLISTAR", "Listar rasante: vértices, tangentes e intervalo con cota y pendiente y, con el terreno del perfil, cota roja" },
            new[] { "ITRASIMPORTAR", "Importar un .RAS de el programa de referencia y dibujarlo sobre un perfil" },
            new[] { "ITRASEXPORTAR", "Exportar una rasante a un fichero .RAS de el programa de referencia" },
            new[] { "ITRASTERRENO", "Copiar terreno a rasante: un vértice por punto del terreno del perfil, con desplazamiento de cota" },
            new[] { "ITRASPLANTA", "Rasante en planta: rótulos de PK y cota a lo largo de un eje" },
            new[] { "SECCIONES", "" },
            new[] { "ITSECPLANTA", "Plataforma y taludes en planta: línea 3D por código (carril, arcén, berma, pie de firme, taludes) a lo largo del eje" },
            new[] { "ITSECDIBUJAR", "Secciones transversales: terreno y proyecto de cada PK en una hoja de columnas" },
            new[] { "ITSECSUPERFICIE", "Superficie de proyecto: caras 3D entre secciones consecutivas" },
            new[] { "ITSECEXPORTAR", "Exportar el terreno modificado a un .TRA de el programa de referencia" },
            new[] { "PERALTES", "" },
            new[] { "ITPERALGEN", "Generar peraltes: el .PER de un eje con una tabla de peraltes, la velocidad y el bombeo" },
            new[] { "ITSOBGEN", "Generar sobreanchos: el .SOB de un eje para un vehículo y una velocidad" },
            new[] { "ITPERALLIST", "Listar y editar un .PER: vértices o intervalo; insertar, borrar, modificar o desplazar" },
            new[] { "ITSOBLIST", "Listar y editar un .SOB: vértices o intervalo; insertar, borrar, modificar o desplazar" },
            new[] { "ITPERALINV", "Invertir el peralte de un .PER manteniendo el bombeo" },
            new[] { "SEGMENTOS", "" },
            new[] { "ITSEGDEFINIR", "Definir segmento: reúne eje, longitudinal, transversales, rasante, peraltes, sobreanchos y sección tipo en un .ITSEG con rutas relativas" },
            new[] { "ITSEGINFORME", "Informe del segmento por rango de PK (intervalo y puntos singulares): posición, cota, peralte y sobreancho" },
            new[] { "ITSEGVERIFICAR", "Verificar el segmento: componentes ausentes, ilegibles, obsoletos o que no cubren el eje" },
            new[] { "ITSEGEXTRAER", "Extraer del segmento el tramo entre dos PK conservando el PK original" },
            new[] { "ITSEGAPOLILINEA", "Dibujar el eje del segmento como polilínea 3D con la cota de la rasante" },
            new[] { "ITSEGDEPOLILINEA", "Crear un segmento (eje y longitudinal) desde una polilínea 3D" },
            new[] { "ITSEGDEPUNTOS", "Crear un segmento con la rasante de unos puntos proyectados sobre un eje" },
            new[] { "ITSEGPERFILES", "Dibujar la longitudinal y los transversales del segmento" },
            new[] { "ITSEGREVISAR", "Revisar el segmento en un PK: eje, rasante, peralte, sobreancho y transversal más próximo" },
            new[] { "ITFIRMECAPAS", "Capas de firme de la sección tipo (.ITSEC): nombre, material y espesor por vector, a mano o con el catálogo de firmes de REF" },
            new[] { "ITFIRMEMEDIR", "Medir las capas de firme de un segmento: superficie y volumen por PK, listado por PK o por material" },
            new[] { "ITFIRMEMEDICIONES", "Mediciones de Firmes de un segmento por tramos: bandas, superficies de calzada y arcén y volumen de firme, con acumulado y totales" },
            new[] { "ITAREAS", "Listado de áreas de un segmento por PK: tierra vegetal, terraplén, desmonte (tierra, tránsito y roca), ocupación y asiento de terraplén" },
            new[] { "ITMEDPLATAFORMA", "Mediciones de plataforma: superficie en planta o desarrollada de cada vector de la plataforma de un segmento por tramos" },
            new[] { "ITMEDTRANSVERSALES", "Mediciones de transversales: coronación en terraplén y desmonte, taludes, muros y cunetas de un segmento, en superficies o longitudes" },
            new[] { "ITMEDTALUDES", "Mediciones de taludes: taludes de terraplén y desmonte por lado y tramo, con el desmonte por tierra, tránsito y roca" },
            new[] { "ITSEGCUBICAR", "Listado de cubicación de un segmento por PK: superficies y volúmenes acumulados de desmonte, terraplén y tierra vegetal; áreas medias o prismatoides, acumulado, por lados" },
            new[] { "ITSEGVOLUMENES", "Listado de volúmenes de un segmento: volumen de cada tramo de terraplén, desmonte y tierra vegetal, con los totales" },
            new[] { "ITBASEINSERTAR", "Insertar bases de replanteo (bloque BASE de el programa de referencia) pidiendo nombre, posición, cota y código" },
            new[] { "ITBASEEJE", "Crear bases BR<n> sobre un eje a un desplazamiento, una por pareja de PK y cota, con el código PK<pk>,<desplazamiento>" },
            new[] { "ITBASEPUNTOS", "Crear bases P<n> a partir de puntos de IM-Terra" },
            new[] { "ITBASEAPUNTOS", "Crear puntos de IM-Terra a partir de las bases del dibujo" },
            new[] { "ITBASEIMPORTAR", "Importar bases de un fichero .BSE de el programa de referencia sin repetir las que ya existen" },
            new[] { "ITBASEEXPORTAR", "Exportar las bases del dibujo a un fichero .BSE de el programa de referencia" },
            new[] { "ITBASELISTAR", "Listar las bases del dibujo (nombre, coordenadas, escala y código) en ventana, tabla, CSV o texto" },
            new[] { "ITBASEEDITAR", "Editar una base: nombre, coordenadas, cota, anamorfosis y código" },
            new[] { "ITBASECOTA", "Cambiar la cota de unas bases: absoluta o relativa" },
            new[] { "ITBASEBORRAR", "Borrar bases del dibujo" },
            new[] { "ITREPEJE", "Replanteo de puntos de un eje por intervalo y puntos singulares, a un lado, al otro o a ambos, con azimut y distancia desde bases (polar, bisección o cero recíproco)" },
            new[] { "ITREPPKDESP", "Coordenadas, azimut de la perpendicular y radio de parejas de PK y desplazamiento (a mano o de un .PKD)" },
            new[] { "ITREPPUNTOS", "Replanteo de puntos del dibujo o de un fichero: coordenadas y, con bases, azimut y distancia" },
            new[] { "ITREPPUNTOSEJE", "PK y desplazamiento de unos puntos respecto a un eje, con azimut y distancia desde bases" },
            new[] { "ITREPSEGMENTO", "Listados de replanteo de un segmento: líneas de la sección, tabla de cotas, vértices de plataforma, cuneta y talud y cotas de las capas, por P.K. y con bases" },
            new[] { "ITREPTRANSVERSALES", "Coordenadas, PK, desplazamiento y cota de los vértices de un .TRA por códigos, sobre un eje y sin segmento, con azimut y distancia desde bases" },
            new[] { "ITMASAS", "Diagrama de masas por tramo de dos .TRA o de un segmento (curva por tramos o bloques D1, T1…), con vertederos, acopios, tabla de costes y movimientos de tierras con su distancia y coste; guarda un .DMS" },
            new[] { "ITSUPCONJUNTO", "Definir las superficies del trabajo (de ficheros o la actual), con su nombre, función y color, guardadas en el dibujo" },
            new[] { "ITCOMPARAR", "Varias superficies en un mismo perfil transversal o longitudinal, con relleno de desmonte y terraplén, áreas, volúmenes y un .TRA por superficie" },
            new[] { "ITMOVTIERRAS", "Explanada o plataforma con taludes contra el terreno a partir de una polilínea cerrada y una cota (por cota de explanada o de terreno, solo desmonte o terraplén, volumen objetivo): superficie nueva en un .SUP, volúmenes y conjunto de superficies" },
            new[] { "ITTALUDSUP", "Talud entre superficies: desde una polilínea cerrada en el terreno, taludes hasta otra superficie (hacia dentro o hacia fuera) y superficie nueva en un .SUP con sus volúmenes" },
            new[] { "ITRELLENOCOTA", "Relleno a cota: orilla, volumen, área y profundidad de lo que cabe en un hueco hasta una cota, y superficie nueva con el relleno plano" },
            new[] { "ITSUPVACIAR", "Quitar de una superficie lo que queda dentro o fuera de una polilínea cerrada y escribir un .SUP nuevo" },
            new[] { "ITSUPFUSIONAR", "Incluir una o varias superficies del conjunto en una base (vaciado de su contorno y copia de sus triángulos) y escribir un .SUP nuevo" },
            new[] { "ITCERTRAPIDA", "Certificación rápida: obra ejecutada de un segmento a partir de puntos medidos sobre el eje (cota teórica y medida por P.K., superficie o volumen ejecutado y por ejecutar, porcentaje y totales)" },
            new[] { "ITOBRAEJECUTADA", "Obra ejecutada: superficie o volumen de desmonte y terraplén ejecutado y por ejecutar de un segmento frente al terreno de un estado actual (.TRA), con porcentaje y totales" },
            new[] { "ITUOASIGNAR", "Asignar unidades de obra (de una base de precios BC3) a líneas, polilíneas y bloques: principal y complementarias, con medición, densidad y dotación" },
            new[] { "ITUOINFORME", "Informe de unidades de obra de las capas de firme de un segmento y de las entidades del dibujo: Total = medición × densidad × dotación" },
            new[] { "ITUOCONSUMOS", "Informe de consumos y emisiones (ACV) de las unidades de obra: CO2, combustible, agua, energía y residuos" },
            new[] { "ITUOPRESUPUESTO", "Presupuesto de ejecución material por unidad de obra y capítulo, exportable a BC3 (FIEBDC-3)" },
            new[] { "ITENLACECREAR", "Crear el eje de una bocina entre un vial principal y uno secundario (recta–curva–recta o clotoide–curva–clotoide, o un eje designado) y su segmento" },
            new[] { "ITENLACERASANTE", "Rasante del enlace de una bocina: cotas de los dos viales en los extremos y en los cruces, con vértice intermedio" },
            new[] { "ITENLACETRANS", "Transversales del enlace: perfiles normales al eje de la bocina del terreno actual, recortados por las líneas de frontera" },
            new[] { "ITENLACESECCION", "Sección del enlace: carril y arcén exterior de la bocina con taludes solo en el lado exterior y peralte por una polilínea 3D de referencia" },
            new[] { "ITENLACEDIBUJAR", "Dibujar enlace: terreno modificado de la bocina, su .TRA y la superficie de proyecto; une las dos bocinas de una intersección" },
            new[] { "TRANSVERSALES", "" },
            new[] { "ITTRAOBTENER", "Obtener transversales de un eje y una superficie a un .TRA de el programa de referencia (malla de PK, curvas, puntos singulares, extremos)" },
            new[] { "ITTRAESVIADOS", "Obtener perfiles esviados a un .TRE de el programa de referencia (grupos de PK con su esviaje; lista .TED)" },
            new[] { "ITTRAREVISAR", "Editor de transversales: recorrer los cortes de un .TRA por P.K. y editar los vértices (tabla y ratón)" },
            new[] { "ITTRAVARIASSUP", "Obtener un .TRA por superficie con el mismo eje, nombre superficie_eje.TRA" },
            new[] { "ITTRAVARIOSEJES", "Obtener un .TRA por eje sobre una superficie" },
            new[] { "ITTRALISTAR", "Listar los perfiles de un .TRA o los vértices de un PK" },
            new[] { "ITTRAEDITAR", "Desplazar PK, eje o cotas, prolongar, invertir y filtrar un .TRA (copia .BAK)" },
            new[] { "ITTRAUNIR", "Unir dos .TRA completando el primero con el segundo (taludes verticales opcionales)" },
            new[] { "ITTRACONCATENAR", "Concatenar varios .TRA ordenados por PK" },
            new[] { "ITTRARECORTAR", "Recortar los perfiles de un .TRA con polilíneas en planta" },
            new[] { "ITTRACOMPARAR", "Comparar dos .TRA en los PK comunes" },
            new[] { "ITTRACOTASLON", "Ajustar las cotas de un .TRA a un longitudinal" },
            new[] { "ITTRAINSERTARPOL", "Insertar en un .TRA vértices POL donde lo cruzan polilíneas 3D" },
            new[] { "ITTRADIBUJAR", "Dibujar los perfiles de un .TRA en una matriz con título, P.K., terreno, eje y guitarra; queda vinculada al fichero" },
            new[] { "ITTRAPLANTA", "Dibujar en planta los cortes de un .TRA con número, P.K. y pendientes" },
            new[] { "ITTRAPROYPOL", "Marcar en los perfiles dibujados el cruce de polilíneas 3D" },
            new[] { "ITTRAPROYPUN", "Proyectar puntos sobre los perfiles dibujados" },
            new[] { "ITTRAROTULAR", "Rotular distancia y cota de un punto de un perfil dibujado" },
            new[] { "ITTRABUSCAR", "Listar y encuadrar las matrices de perfiles dibujadas" },
            new[] { "ITTRABORRAR", "Borrar perfiles dibujados de una matriz" },
            new[] { "ITTRACONVLON", "Crear un .TRA desde un longitudinal (anchuras, pendientes e intervalos)" },
            new[] { "ITTRACONVPUN", "Crear un .TRA desde un eje y unos puntos (franja de cada corte)" },
            new[] { "ITTRACONVSEC", "Crear una sección sencilla (eje, peralte, plataforma y taludes) sobre un .TRA de terreno" },
            new[] { "ITTRAINTERPOLAR", "Interpolar cortes nuevos entre los de un .TRA" },
            new[] { "ITTRACONVPLANTA", "Crear un .TRA desde líneas dibujadas en planta y la superficie" },
            new[] { "ITTRACONVDIB", "Crear un .TRA desde perfiles dibujados (matriz de ITTRADIBUJAR o capas de otro software)" },
            new[] { "ITTRAMANUAL", "Entrada manual de vértices de perfiles en una tabla" },
            new[] { "ITTRAVOLUMEN", "Cubicación por perfiles: volumen entre dos .TRA con los mismos P.K." },
            new[] { "HOJAS", "" },
            new[] { "ITHOJAS", "Esquema de hojas: marcos y números de las hojas que contienen entidades, sobre una zona o sobre entidades" },
            new[] { "ITHOJASNUM", "Renumerar las hojas del esquema (tres sentidos, prefijo y altura de texto)" },
            new[] { "ITHOJASBORRAR", "Borrar hojas del esquema designando su marco o su número" },
            new[] { "ITHOJASPRES", "Presentaciones por hoja: papel, ventana encuadrada a la escala del esquema y cajetín opcional" },
            new[] { "ITHOJASPARTIR", "Partir líneas, polilíneas, arcos y círculos por los bordes de las hojas" },
            new[] { "ITHOJASGUARDAR", "Guardar cada hoja en un .dwg y quitarla del dibujo" },
            new[] { "UTILIDADES", "" },
            new[] { "ITELEVSUP", "Elevar a la superficie: asignar la cota de la superficie actual a líneas, polilíneas y arcos" },
            new[] { "ITPENDIENTE", "Rotular pendiente: texto en % y flecha hacia la cota menor, de una línea o polilínea con cota o de dos puntos" },
            new[] { "ITLONGPOL", "Longitud de polilíneas: longitud 2D y 3D, listado y rótulo en el primer vértice" },
            new[] { "ITCAPASAISLAR", "Aislar capas: deja visibles solo las elegidas; guarda y carga listas .CAP" },
            new[] { "ITCAPASLIMPIAR", "Limpiar capas: borra las entidades de las capas elegidas sin borrar las capas" },
            new[] { "VIALES", "" },
            new[] { "ITPISTA", "Seguir pista: marque puntos sobre ella; traza el recorrido y dibuja ambos bordes" },
            new[] { "ITPISTABORDES", "Bordes de viales a partir de ejes dibujados" },
            new[] { "ITPISTADETECTAR", "Detección automática de pistas en una zona" },
            new[] { "INFRAESTRUCTURAS", "" },
            new[] { "ITDATOSABIERTOS", "Edificios y parcelas del Catastro y ejes de viales del IGN (WFS INSPIRE) en una zona" },
            new[] { "ITVEGETACION", "Árboles y zonas verdes desde el MDS de dron y la ortofoto" },
            new[] { "IMÁGENES", "" },
            new[] { "ITIMGINS", "Insertar imágenes georreferenciadas (fichero de mundo / GeoTIFF); las que no lo tienen, una debajo de otra" },
            new[] { "ITIMGLREF", "Crear líneas de referencia imagen -> terreno" },
            new[] { "ITIMGREF", "Georreferenciar imagen (Helmert 2D / afín)" },
            new[] { "ITIMGGEO", "Situar imágenes ya enlazadas con su fichero de mundo (.tfw, .jgw, .pgw, .wld...), como GEOREFIMG" },
            new[] { "ITIMGMUNDO", "Guardar el fichero de mundo de imágenes ya situadas (como WORLDOUT)" },
            new[] { "ITIMGAUTO", "Activar/desactivar la georreferencia automática al enlazar imágenes (como AGRI)" },
            new[] { "PRESENTACIONES", "" },
            new[] { "ITRETICULA", "Retícula de coordenadas sobre una ventana gráfica (también RETICULA)" },
            new[] { "ITBORRARETICULA", "Borrar la retícula de una ventana o toda la capa (también BORRARETICULA)" },
            new[] { "ITAUTOESCALA", "Escala del cajetín AE_ESCALAS con un clic en la ventana o tecleándola (también AE, AUTOESCALA)" },
            new[] { "IM-TERRA", "" },
            new[] { "ITMENUPENDIENTE", "Qué funciones del menú de REF25 faltan en IM-Terra: resumen por submenú y lista en un fichero de texto" },
            new[] { "ITACTUALIZAR", "Buscar e instalar una nueva versión de IM-Terra (también se comprueba al iniciar AutoCAD)" },
            new[] { "ITDIAG", "Informe de diagnóstico de la plataforma (CAD, versión, .NET y pruebas de la API); no modifica el dibujo" },
        };

        [CommandMethod("ITCP", "ITAYUDA", CommandFlags.Modal)]
        public void Help()
        {
            CadUtil.Msg("IM-Terra " + Plugin.Version + " - comandos:");
            foreach (var c in Commands)
                CadUtil.Msg(c[1].Length == 0 ? "-- " + c[0] + " --" : "  " + c[0].PadRight(12) + c[1]);
            CadUtil.Msg("Configuración guardada en " + UI.AppSettings.FilePath);
        }
    }
}
