using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Botón de la cinta y entrada del menú: texto, comando, glifo de Font-GIS y ayuda.</summary>
    public sealed class CommandButton
    {
        public string Text, Cmd, Tip;
        public int Glyph;
    }

    /// <summary>Panel de la cinta (y submenú del menú): título, cuántos botones se dibujan grandes y los botones.</summary>
    public sealed class CommandPanel
    {
        public string Title;
        public int Large;
        public IReadOnlyList<CommandButton> Buttons;
    }

    /// <summary>
    /// Tabla única de comandos de IM-Terra que leen la cinta (<c>RibbonBuilder</c>) y el menú de la barra de BricsCAD
    /// (<c>MenuCui</c>), spec 033. El orden es el de la cinta: primero los botones grandes de cada panel.
    /// </summary>
    public static class CommandTable
    {
        public static readonly IReadOnlyList<CommandPanel> Panels = new List<CommandPanel>
        {
            P("Puntos", 3,
                B("Importar", "ITPUNIMP", 0xEB37, "Importar puntos de fichero de texto/CSV"),
                B("Exportar", "ITPUNEXP", 0xEA98, "Exportar puntos o vértices a fichero"),
                B("Insertar", "ITPUNINS", 0xEA1B, "Insertar puntos en pantalla"),
                B("Convertir", "ITPUNCONV", 0xEA02, "Convertir entidades en puntos"),
                B("Visibilidad", "ITPUNVIS", 0xEAC3, "Atributos visibles y altura"),
                B("Información", "ITPUNINFO", 0xEB1C, "Información de puntos"),
                B("Listar", "ITPUNLIST", 0xEA85, "Listado de puntos en ventana, tabla del dibujo, CSV o texto"),
                B("Códigos", "ITPUNCOD", 0xEA01, "Dibujar líneas, cierres, arcos y bloques a partir de los códigos de los puntos (BDC de el programa de referencia)")),

            P("Edición de puntos", 4,
                B("Cota", "ITPUNCOTA", 0xEA83, "Cambiar la cota de los puntos: absoluta, relativa o la de la superficie actual"),
                B("Código", "ITPUNCODIGO", 0xEA01, "Añadir, quitar o sustituir el código de los puntos"),
                B("Capa", "ITPUNCAPA", 0xEAC3, "Cambiar de capa los puntos: a la de su código o a una elegida"),
                B("Renumerar", "ITPUNRENUM", 0xEA85, "Renumerar los puntos de un rango, respetando saltos o con incremento"),
                B("Nivel", "ITPUNNIVEL", 0xEB13, "Cambiar el nivel de los puntos (por defecto, relleno, rotura, información, replanteo)"),
                B("Grupos", "ITPUNGRUPO", 0xEA5A, "Crear, editar, borrar y listar grupos de puntos"),
                B("Filtrar", "ITPUNFILTRO", 0xEA66, "Eliminar o cambiar de capa los puntos más cercanos que una distancia mínima"),
                B("Girar", "ITPUNGIRAR", 0xEA97, "Girar puntos en gradianes alrededor de un origen"),
                B("Trasladar", "ITPUNTRASL", 0xEA1B, "Trasladar puntos con un desplazamiento relativo o de un origen a un destino"),
                B("Interpolar", "ITPUNINTERP", 0xEA7B, "Crear puntos interpolados entre dos puntos"),
                B("Rejilla", "ITPUNREJILLA", 0xEB25, "Crear puntos en una rejilla rectangular o triangular"),
                B("En pendiente", "ITPUNPEND", 0xEB20, "Crear puntos a partir de un punto con una pendiente dada"),
                B("Comparar cotas", "ITPUNCOMP", 0xEB12, "Comparar las cotas de los puntos con la superficie actual")),

            P("Superficies", 3,
                B("Superficie actual", "ITSUPACT", 0xEB41, "Cargar .SUP, LandXML o malla (MDE, GeoTIFF, ASC) como superficie actual y, si se quiere, dibujarla"),
                B("Crear superficie", "ITSUPCREAR", 0xEAB8, "Triangular puntos y curvas de nivel"),
                B("Guardar .SUP", "ITSUPGUARDAR", 0xEAE1, "Guardar la superficie actual como .SUP de el programa de referencia"),
                B("Hallar contorno", "ITSUPCONTORNO", 0xEB41, "Dibujar el contorno (polilínea 3D) y las islas de la superficie actual"),
                B("Editar superficie", "ITSUPEDITAR", 0xEA6A, "Editar la superficie: invertir diagonal, insertar línea, borrar triángulos, líneas y vértices, incorporar puntos y roturas, cambiar cotas"),
                B("Dibujar superficie", "ITSUPDIB", 0xEB20, "Dibujar superficie actual"),
                B("Consultar cota", "ITSUPZ", 0xEB12, "Consultar cota"),
                B("Información", "ITSUPINFO", 0xEB13, "Información de la superficie"),
                B("Exportar", "ITSUPEXP", 0xEAE1, "Exportar LandXML / ASC"),
                B("De malla", "ITSUPDEMALLA", 0xEAB8, "Crear una superficie triangulada a partir de una malla, con 2 o 4 triángulos por celda"),
                B("Representar como", "ITSUPCOMO", 0xEB20, "Dibujar la superficie como caras 3D, sólidos 2D, polilíneas o malla policara"),
                B("Rellenar huecos", "ITSUPHUECOS", 0xEA6A, "Triangular los huecos interiores de la superficie sin añadir vértices"),
                B("Caída de gota", "ITSUPGOTA", 0xEA7B, "Dibujar por dónde correría el agua desde un punto, por la máxima pendiente"),
                B("Borrar superficie", "ITSUPBORRAR", 0xEAC2, "Quitar la superficie actual y lo que IM-Terra dibujó de ella; el fichero no se borra"),
                B("Crear prospecciones", "ITPROSPCREAR", 0xEA6A, "Guardar en los puntos la profundidad a la que aparece una capa de geotecnia"),
                B("Listar prospecciones", "ITPROSPLISTAR", 0xEB13, "Tabla de los puntos con sus profundidades, una columna por capa"),
                B("Borrar prospecciones", "ITPROSPBORRAR", 0xEAC2, "Quitar capas de geotecnia de los puntos, sin borrar los puntos"),
                B("Superficie geotécnica", "ITSUPGEOTEC", 0xEAB8, "Malla del techo de una capa: la superficie de referencia menos la profundidad interpolada entre los sondeos")),

            P("Curvado", 4,
                B("Curvar", "ITCURVAR", 0xEA5C, "Curvas de nivel"),
                B("Etiquetar curvas", "ITETIQ", 0xEAC1, "Etiquetar curvas de nivel"),
                B("Borrar etiquetas", "ITBORRAETIQ", 0xEAC2, "Borrar etiquetas"),
                B("Situar cotas", "ITCOTAS", 0xEA83, "Cotas de terreno: puntos, rejilla, zonas llanas y pistas"),
                B("Cotas especiales", "ITCURVAESP", 0xEA5C, "Dibujar las curvas de una cota concreta de la superficie actual, una cota cada vez"),
                B("Borrar curvado", "ITCVBORRAR", 0xEAC2, "Borrar de una vez las curvas de las capas del curvado y sus rótulos, con confirmación")),

            P("Perfiles", 2,
                B("Longitudinal", "ITPERLON", 0xEB51, "Perfil longitudinal"),
                B("Transversales", "ITPERTRANS", 0xEB52, "Perfiles transversales"),
                B("Listar", "ITPERLIST", 0xEA86, "Listado de un perfil longitudinal .LON en ventana, tabla del dibujo, CSV o texto"),
                B("Guitarras", "ITGUITARRA", 0xEB53, "Definir guitarras: elementos, orden, escalas; abrir, importar el .GTR de el programa de referencia y guardar")),

            P("Volúmenes", 1,
                B("Cubicación", "ITVOLUMEN", 0xEB41, "Desmonte y terraplén entre dos superficies: mallas (como el programa de referencia) o triangulación exacta, con mapa, zonas e informe")),

            P("Diagrama de masas", 1,
                B("Diagrama de masas", "ITMASAS", 0xEB13, "Diagrama de masas por tramo de dos .TRA o de un segmento (curva o bloques D1, T1…), con vertederos, acopios, tabla de costes y movimientos de tierras con su distancia y coste; guarda un .DMS")),

            P("Superficies del trabajo", 2,
                B("Conjunto de superficies", "ITSUPCONJUNTO", 0xEB41, "Definir las superficies del trabajo (de ficheros o la actual), con su nombre, función y color, guardadas en el dibujo"),
                B("Comparar superficies", "ITCOMPARAR", 0xEB6F, "Varias superficies en un mismo perfil transversal o longitudinal, con relleno de desmonte y terraplén, áreas, volúmenes y un .TRA por superficie")),

            P("Movimientos de tierras", 3,
                B("Movimientos de tierras", "ITMOVTIERRAS", 0xEB41, "Explanada o plataforma con taludes contra el terreno a partir de una polilínea cerrada y una cota: ocho modos, volumen objetivo, superficie nueva en un .SUP y volúmenes"),
                B("Talud entre superficies", "ITTALUDSUP", 0xEB41, "Taludes desde una polilínea en el terreno hasta otra superficie, hacia dentro o hacia fuera: superficie nueva en un .SUP y volúmenes"),
                B("Relleno a cota", "ITRELLENOCOTA", 0xEB41, "Llenar un hueco hasta una cota: orilla, volumen que cabe y superficie nueva con el relleno plano"),
                B("Vaciar superficie", "ITSUPVACIAR", 0xEB41, "Quitar de una superficie lo que queda dentro o fuera de una polilínea cerrada y escribir un .SUP nuevo"),
                B("Fusionar superficies", "ITSUPFUSIONAR", 0xEB6F, "Incluir una o varias superficies del conjunto en una base y escribir un .SUP nuevo")),

            P("Mapas", 3,
                B("Alturas", "ITMAPALT", 0xEB20, "Mapa de alturas: celdas de una malla coloreadas por la cota máxima de sus cuatro nodos, en caras 3D o imagen"),
                B("Pendientes", "ITMAPPEND", 0xEB13, "Mapa de pendientes por triángulo: máxima o en una dirección, con rango, paletas y contornos de zonas"),
                B("Visibilidad", "ITMAPVIS", 0xEA66, "Zonas visibles desde uno o varios puntos (algoritmo de GDAL, como el programa de referencia), como imagen georreferenciada"),
                B("Direcciones", "ITMAPDIR", 0xEA7B, "Mapa de direcciones de pendientes: 8 sectores de 50 gon por el acimut del descenso"),
                B("Flechas", "ITMAPFLE", 0xEA5C, "Una flecha por triángulo hacia el descenso máximo, con la pendiente"),
                B("Rugosidad", "ITMAPRUG", 0xEB25, "Rugosidad (máximo menos mínimo de la ventana 3×3) como imagen georreferenciada"),
                B("Sombras", "ITMAPSOMB", 0xEAB8, "Sombreado del relieve con azimut y altitud solares, como imagen de 8 bits"),
                B("Línea de visibilidad", "ITLINVIS", 0xEB12, "Línea entre un observador y un destino, coloreada en los tramos visibles y no visibles")),

            P("Mallas", 3,
                B("Crear malla", "ITMALCREAR", 0xEB41, "Crear una malla regular desde la superficie actual, puntos o curvas, con los nodos en múltiplos de la celda"),
                B("Suavizar", "ITMALSUAVIZAR", 0xEA5C, "Suavizar una malla: media de la ventana cuadrada del radio, con iteraciones, como el programa de referencia"),
                B("Rellenar huecos", "ITMALHUECOS", 0xEA66, "Rellenar los huecos cerrados de una malla"),
                B("Eliminar picos", "ITMALPICOS", 0xEA7B, "Corregir nodos que sobresalen o se hunden solos"),
                B("Filtrar", "ITMALFILTRAR", 0xEB12, "Quitar nodos por cota o por diferencia con sus vecinas"),
                B("Remuestrear", "ITMALREMUESTREAR", 0xEB25, "Cambiar la dimensión de celda y recortar una malla"),
                B("Vaciar", "ITMALVACIAR", 0xEA83, "Eliminar las cotas del interior de una polilínea"),
                B("Fusionar", "ITMALFUSIONAR", 0xEAB8, "Unir dos o más mallas en un fichero"),
                B("Desplazar", "ITMALDESPLAZAR", 0xEB13, "Trasladar una malla en X, Y y Z"),
                B("Leer del dibujo", "ITMALLEER", 0xEB20, "Crear una malla desde caras 3D regulares dibujadas"),
                B("Información", "ITMALINFO", 0xEA86, "Límites, áreas, nodos e histograma de una malla")),

            P("Curvas", 3,
                B("Generalizar", "ITCVGENERALIZAR", 0xEA5C, "Reducir los vértices de las curvas (Douglas-Peucker o Visvalingam) con la tolerancia propuesta por la escala"),
                B("Filtrar", "ITCVFILTRAR", 0xEB12, "Filtrar vértices: Túnel, Punto medio o Segmento interior"),
                B("Suavizar", "ITCVSUAVIZAR", 0xEA7B, "Suavizar curvas con una Catmull-Rom que pasa por los vértices"),
                B("Discretizar", "ITCVDISCRETIZAR", 0xEB25, "Vértices cada intervalo en rectas y arcos"),
                B("Unir", "ITCVUNIR", 0xEB41, "Unir curvas por sus extremos con tolerancia, capa y cota"),
                B("Partir", "ITCVPARTIR", 0xEA66, "Partir curvas por los cruces con una polilínea de referencia"),
                B("Recortar", "ITCVRECORTAR", 0xEA83, "Recortar curvas por un borde y borrar el interior o el exterior"),
                B("Normales y directoras", "ITCVSEPARAR", 0xEB20, "Pasar las curvas a la capa de directoras o de normales según su cota"),
                B("Cambiar cota", "ITCVCOTA", 0xEB13, "Cambiar la cota de una polilínea, de un vértice o interpolarla entre dos vértices"),
                B("Elevar a las curvas", "ITCVELEVAR", 0xEB51, "Dar a una polilínea la cota de las curvas de nivel que cruza"),
                B("Interpolar", "ITCVINTERPOLAR", 0xEAB8, "Crear curvas intermedias entre dos curvas por casado de vértices"),
                B("Modificar curvas", "ITCVMODIFICAR", 0xEA5C, "Corregir el trazado de una curva: quitar los vértices entre dos puntos o sustituir un trozo por una polilínea de referencia"),
                B("Añadir vértice", "ITCVVERTICE", 0xEA6A, "Insertar un vértice en el tramo señalado de una curva"),
                B("Detectar errores", "ITCVERRORES", 0xEB12, "Marcar en rojo las curvas que, a lo largo de una línea, no cambian de cota en el intervalo indicado")),

            P("Transformaciones", 3,
                B("Sistemas locales", "ITTRDEFINIR", 0xEB1A, "Calcular una transformación (traslación, Helmert, afín, proyectiva; 2D, 3D, 2D+1D) con pares de puntos o parámetros y guardar el .NTR"),
                B("Transformar puntos", "ITTRPUNTOS", 0xEA5A, "Aplicar un .NTR a los puntos de IM-Terra, en su sitio o creando puntos nuevos con prefijo"),
                B("Transformar dibujo", "ITTRDIBUJO", 0xEB13, "Aplicar un .NTR a las entidades del dibujo, capas o entidades designadas"),
                B("Transformar fichero", "ITTRFICHERO", 0xEB30, "Aplicar un .NTR a un fichero de puntos y escribir otro .TXT o .PUN"),
                B("Planas a proyectadas", "ITPLANAPROY", 0xEB25, "Escalar un levantamiento con el factor de escala de la proyección desde un origen"),
                B("Proyectadas a planas", "ITPROYAPLANA", 0xEB41, "Operación inversa: aplica el factor inverso desde un origen")),

            P("Bases", 3,
                B("Insertar base", "ITBASEINSERTAR", 0xEA1B, "Insertar bases de replanteo (bloque BASE de el programa de referencia) pidiendo nombre, posición, cota y código"),
                B("Bases desde eje", "ITBASEEJE", 0xEB6F, "Crear bases BR<n> sobre un eje a un desplazamiento, una por pareja de PK y cota, con el código PK<pk>,<desplazamiento>"),
                B("Bases desde puntos", "ITBASEPUNTOS", 0xEA5A, "Crear bases P<n> a partir de puntos de IM-Terra"),
                B("Puntos desde bases", "ITBASEAPUNTOS", 0xEA66, "Crear puntos de IM-Terra a partir de las bases del dibujo"),
                B("Importar bases", "ITBASEIMPORTAR", 0xEB37, "Importar bases de un fichero .BSE de el programa de referencia sin repetir las que ya existen"),
                B("Exportar bases", "ITBASEEXPORTAR", 0xEA98, "Exportar las bases del dibujo a un fichero .BSE de el programa de referencia"),
                B("Listar bases", "ITBASELISTAR", 0xEA85, "Listar las bases del dibujo en ventana, tabla, CSV o texto"),
                B("Editar base", "ITBASEEDITAR", 0xEA6A, "Editar una base: nombre, coordenadas, cota, anamorfosis y código"),
                B("Cotas de bases", "ITBASECOTA", 0xEA83, "Cambiar la cota de unas bases: absoluta o relativa"),
                B("Borrar bases", "ITBASEBORRAR", 0xEAC3, "Borrar bases del dibujo")),

            P("Replanteo", 2,
                B("Puntos del eje", "ITREPEJE", 0xEB6F, "Replanteo de puntos de un eje por intervalo y puntos singulares, a un lado, al otro o a ambos, con azimut y distancia desde bases (polar, bisección o cero recíproco)"),
                B("Por PK y desplazamiento", "ITREPPKDESP", 0xEA76, "Coordenadas, azimut de la perpendicular y radio de parejas de PK y desplazamiento (a mano o de un .PKD)"),
                B("Puntos", "ITREPPUNTOS", 0xEA5A, "Replanteo de puntos del dibujo o de un fichero: coordenadas y, con bases, azimut y distancia"),
                B("Puntos respecto a eje", "ITREPPUNTOSEJE", 0xEB12, "PK y desplazamiento de unos puntos respecto a un eje, con azimut y distancia desde bases"),
                B("Segmento", "ITREPSEGMENTO", 0xEA59, "Listados de replanteo de un segmento: líneas de la sección, tabla de cotas, vértices de plataforma, cuneta y talud y cotas de las capas, por P.K. y con bases"),
                B("Transversales", "ITREPTRANSVERSALES", 0xEB52, "Coordenadas, PK, desplazamiento y cota de los vértices de un .TRA por códigos, sobre un eje y sin segmento, con azimut y distancia desde bases")),

            P("Ejes", 3,
                B("Convertir polilínea a eje", "ITEJE", 0xEB6F, "Convertir una polilínea de rectas y arcos en un eje con PK, azimut y radio; opcionalmente inserta curvas y exporta a .EJE"),
                B("Información de eje", "ITEJEINFO", 0xEA76, "PK, desplazamiento, azimut y radio de un punto respecto del eje, o el punto de un PK"),
                B("Listar eje", "ITEJELISTAR", 0xEA59, "Elementos del eje y puntos por intervalo de PK"),
                B("Exportar a .EJE", "ITEJEEXPORTAR", 0xEB30, "Escribir el eje en un fichero .EJE de el programa de referencia"),
                B("Importar .EJE", "ITEJEIMPORTAR", 0xEB13, "Dibujar como eje un .EJE de el programa de referencia de rectas, arcos y clotoides"),
                B("Adaptar a clotoide", "ITEJECLOTOIDE", 0xEA76, "Encajar clotoide de entrada, arco y clotoide de salida en un vértice entre dos rectas del eje"),
                B("Adaptar a recta", "ITEJERECTA", 0xEA59, "Sustituir una curva o clotoide por las dos rectas que se cortan en su vértice")),

            P("Alineaciones", 3,
                B("Calcular alineaciones", "ITALINCALCULAR", 0xEB6F, "Recalcular un eje con alineaciones tipadas (fija 2P1R, giratoria y móvil), del dibujo o de un .EJE"),
                B("Listar alineaciones", "ITALINLISTAR", 0xEA59, "Alineaciones del eje (tipo, radio, A1, A2, puntos) y elementos que resultan"),
                B("Editar alineación", "ITALINEDITAR", 0xEA76, "Cambiar el radio, A1, A2, un punto o el retranqueo de una alineación y recalcular"),
                B("Importar alineaciones", "ITALINIMPORTAR", 0xEB13, "Dibujar un .EJE de el programa de referencia con su bloque de alineaciones"),
                B("Exportar alineaciones", "ITALINEXPORTAR", 0xEB30, "Escribir el eje en un .EJE con su bloque de alineaciones")),

            P("Rasantes", 3,
                B("Definir rasante", "ITRASDEFINIR", 0xEB6F, "Convertir una polilínea dibujada sobre un perfil en una rasante con acuerdos verticales; la guarda en el dibujo y, si se pide, en un .RAS"),
                B("Editar rasante", "ITRASEDITAR", 0xEA76, "Insertar, borrar o mover vértices, cambiar el acuerdo (Kv, radio, tangente, flecha), punto de paso, desplazar o invertir"),
                B("Listar rasante", "ITRASLISTAR", 0xEA59, "Vértices, tangentes e intervalo con cota y pendiente; con el terreno del perfil, cota roja"),
                B("Importar .RAS", "ITRASIMPORTAR", 0xEB13, "Dibujar sobre un perfil la rasante de un .RAS de el programa de referencia"),
                B("Exportar a .RAS", "ITRASEXPORTAR", 0xEB30, "Escribir la rasante en un fichero .RAS de el programa de referencia"),
                B("Copiar terreno a rasante", "ITRASTERRENO", 0xEA5A, "Crear una rasante con un vértice por punto del terreno del perfil, con desplazamiento de cota"),
                B("Rasante en planta", "ITRASPLANTA", 0xEA66, "Rotular en planta, a lo largo de un eje, la cota de la rasante por PK")),

            P("Secciones", 3,
                B("Plataforma y taludes en planta", "ITSECPLANTA", 0xEA66, "Calcular la sección de proyecto de cada PK (plataforma, firme y taludes hasta el terreno) y dibujar una línea 3D por código a lo largo del eje"),
                B("Secciones transversales", "ITSECDIBUJAR", 0xEB6F, "Dibujar el terreno y la sección de proyecto de cada PK en una hoja de columnas"),
                B("Superficie de proyecto", "ITSECSUPERFICIE", 0xEA5A, "Unir las secciones consecutivas con caras 3D: plataforma, firme y taludes"),
                B("Exportar terreno modificado", "ITSECEXPORTAR", 0xEB30, "Escribir un .TRA de el programa de referencia con las secciones de proyecto (PK, desplazamiento, cota y código)")),

            P("Peraltes", 3,
                B("Generar peraltes", "ITPERALGEN", 0xEB6F, "Generar el .PER de un eje con una tabla de peraltes, la velocidad y el bombeo"),
                B("Generar sobreanchos", "ITSOBGEN", 0xEA66, "Generar el .SOB de un eje para un vehículo y una velocidad"),
                B("Listar y editar peralte", "ITPERALLIST", 0xEA59, "Listar un .PER (vértices o intervalo) e insertar, borrar, modificar o desplazar vértices"),
                B("Listar y editar sobreancho", "ITSOBLIST", 0xEA76, "Listar un .SOB (vértices o intervalo) e insertar, borrar, modificar o desplazar vértices"),
                B("Invertir peralte", "ITPERALINV", 0xEA5A, "Intercambiar el peralte izquierdo y derecho de un .PER manteniendo el bombeo")),

            P("Segmentos", 3,
                B("Definir segmento", "ITSEGDEFINIR", 0xEB6F, "Reunir el eje, la longitudinal, las transversales, la rasante, los peraltes, los sobreanchos y la sección tipo de un vial en un fichero .ITSEG con rutas relativas"),
                B("Informe del segmento", "ITSEGINFORME", 0xEA59, "Posición, cota, peralte y sobreancho de cada PK de un rango, por intervalo o en los puntos singulares"),
                B("Verificar segmento", "ITSEGVERIFICAR", 0xEB41, "Comprobar que los componentes existen, se leen, no están obsoletos y cubren el eje"),
                B("Extraer tramo", "ITSEGEXTRAER", 0xEB30, "Extraer del segmento el tramo entre dos PK, conservando el PK original, como un segmento nuevo"),
                B("Segmento a polilínea 3D", "ITSEGAPOLILINEA", 0xEA66, "Dibujar el eje del segmento como una polilínea 3D con la cota de la rasante"),
                B("Polilínea 3D a segmento", "ITSEGDEPOLILINEA", 0xEB13, "Crear un segmento (eje y longitudinal) desde una polilínea 3D"),
                B("Segmento desde puntos", "ITSEGDEPUNTOS", 0xEA5A, "Crear un segmento con la rasante de unos puntos proyectados sobre un eje"),
                B("Perfiles del segmento", "ITSEGPERFILES", 0xEA76, "Dibujar la longitudinal (terreno y rasante) y los transversales del segmento"),
                B("Revisar segmento", "ITSEGREVISAR", 0xEB25, "Ver en un PK la posición, la cota, el peralte, el sobreancho y el transversal más próximo"),
                B("Capas de firme", "ITFIRMECAPAS", 0xEA5A, "Definir las capas del firme (nombre, material y espesor) de cada vector de la sección tipo, a mano o con el catálogo de firmes de REF"),
                B("Medir capas de firme", "ITFIRMEMEDIR", 0xEA59, "Superficie y volumen de cada capa de firme de un segmento por PK, con listado por PK o por material"),
                B("Mediciones de firmes", "ITFIRMEMEDICIONES", 0xEB41, "Listado de mediciones de un segmento por tramos: bandas, superficies de calzada y arcén y volumen de firme"),
                B("Listado de áreas", "ITAREAS", 0xEB6F, "Áreas de un segmento por PK: tierra vegetal, terraplén, desmonte por tipo de terreno, ocupación y asiento de terraplén"),
                B("Medir plataforma", "ITMEDPLATAFORMA", 0xEA59, "Superficie en planta o desarrollada de cada vector de la plataforma de un segmento por tramos"),
                B("Medir transversales", "ITMEDTRANSVERSALES", 0xEB41, "Coronación en terraplén y desmonte, taludes, muros y cunetas de un segmento por tramos, en superficies o longitudes"),
                B("Medir taludes", "ITMEDTALUDES", 0xEA66, "Taludes de terraplén y desmonte de un segmento por lado y tramo, con el desmonte por tipo de terreno"),
                B("Cubicar segmento", "ITSEGCUBICAR", 0xEB41, "Listado de cubicación de un segmento por PK: superficies y volúmenes acumulados de desmonte, terraplén y tierra vegetal, por áreas medias o prismatoides"),
                B("Volúmenes del segmento", "ITSEGVOLUMENES", 0xEB6F, "Volumen de cada tramo de un segmento entre PK consecutivos: terraplén, desmonte y tierra vegetal, con los totales"),
                B("Certificación rápida", "ITCERTRAPIDA", 0xEA66, "Obra ejecutada de un segmento a partir de un fichero de puntos medidos sobre el eje: cota teórica y medida por PK, superficie o volumen ejecutado y por ejecutar, porcentaje y totales"),
                B("Obra ejecutada", "ITOBRAEJECUTADA", 0xEB6F, "Superficie o volumen de desmonte y terraplén ejecutado y por ejecutar de un segmento frente al terreno de un estado actual (.TRA), con el porcentaje por PK y los totales"),
                B("Asignar unidades de obra", "ITUOASIGNAR", 0xEB13, "Asignar a líneas, polilíneas y bloques una unidad de obra principal y complementarias de una base de precios BC3"),
                B("Informe de unidades de obra", "ITUOINFORME", 0xEA59, "Una fila por unidad de obra de las capas de firme de un segmento y de las entidades del dibujo, con la medición, la densidad y la dotación"),
                B("Consumos y emisiones", "ITUOCONSUMOS", 0xEA66, "Emisiones de CO2, consumos de combustible, agua y energía y residuos (ACV) de las unidades de obra"),
                B("Presupuesto de ejecución", "ITUOPRESUPUESTO", 0xEB6F, "Presupuesto de ejecución material por unidad de obra y capítulo, con exportación a BC3"),
                B("Crear enlace de intersección", "ITENLACECREAR", 0xEB13, "Crear el eje de una bocina entre un vial principal y uno secundario (recta–curva–recta o clotoide–curva–clotoide) y su segmento"),
                B("Rasante del enlace", "ITENLACERASANTE", 0xEA5A, "Crear la rasante de la bocina con las cotas de los dos viales en los extremos, en los cruces y en el punto intermedio"),
                B("Transversales del enlace", "ITENLACETRANS", 0xEA76, "Perfiles transversales de la bocina del terreno actual, normales al eje y recortados por las líneas de frontera"),
                B("Sección del enlace", "ITENLACESECCION", 0xEB41, "Sección tipo de la bocina (carril y arcén exterior) y su peralte a partir de la polilínea 3D de referencia"),
                B("Dibujar enlace", "ITENLACEDIBUJAR", 0xEA66, "Terreno modificado de la bocina con taludes en el lado exterior y superficie de proyecto, con unión de las dos bocinas")),

            P("Transversales", 3,
                B("Obtener transversales", "ITTRAOBTENER", 0xEA76, "Cortar la superficie con perpendiculares al eje (malla de PK, curvas y puntos singulares) y guardar los perfiles en un .TRA de el programa de referencia"),
                B("Varias superficies", "ITTRAVARIASSUP", 0xEB6F, "Obtener un .TRA por superficie con el mismo eje y muestreo, con el nombre superficie_eje.TRA"),
                B("Varios ejes", "ITTRAVARIOSEJES", 0xEB30, "Obtener un .TRA por eje con los mismos parámetros sobre una superficie"),
                B("Obtener esviados", "ITTRAESVIADOS", 0xEA76, "Obtener perfiles esviados (no normales al eje) de una superficie a un .TRE: grupos de PK con su esviaje, lista .TED y longitud sobre la recta esviada"),
                B("Listar transversales", "ITTRALISTAR", 0xEA59, "Listar los perfiles de un .TRA o los vértices de un PK, en pantalla, texto o CSV"),
                B("Revisar transversales", "ITTRAREVISAR", 0xEB41, "Abrir el editor de transversales: recorrer los cortes por P.K. con los vecinos en colores, editar vértices en la tabla o con el ratón y guardar con copia .BAK"),
                B("Editar transversales", "ITTRAEDITAR", 0xEB41, "Desplazar PK, eje o cotas, prolongar, invertir y filtrar vértices o PK de un .TRA, con copia .BAK"),
                B("Unir transversales", "ITTRAUNIR", 0xEA66, "Completar los perfiles de un .TRA con los de otro, con taludes verticales opcionales"),
                B("Concatenar transversales", "ITTRACONCATENAR", 0xEB13, "Reunir varios .TRA en uno ordenado por PK, mezclando los vértices de los PK comunes"),
                B("Recortar transversales", "ITTRARECORTAR", 0xEB25, "Limitar cada perfil a la polilínea más cercana a cada lado del eje, añadiendo vértices en el cruce"),
                B("Comparar transversales", "ITTRACOMPARAR", 0xEA5A, "Comparar dos .TRA en los PK comunes: cota de cada uno y diferencia"),
                B("Cotas de longitudinal", "ITTRACOTASLON", 0xEB30, "Llevar la cota del eje de cada perfil a la de un longitudinal, moviendo o no toda la sección"),
                B("Insertar polilíneas", "ITTRAINSERTARPOL", 0xEA76, "Añadir a cada perfil un vértice POL donde lo cruza una polilínea 3D, con su cota"),
                B("Dibujar transversales", "ITTRADIBUJAR", 0xEA76, "Dibujar los perfiles de un .TRA en una matriz con título, P.K., terreno, eje y guitarra de distancias, cotas y códigos, vinculada a su fichero"),
                B("Cortes en planta", "ITTRAPLANTA", 0xEB6F, "Dibujar en planta, sobre el eje, los cortes de un .TRA con su número, P.K. y pendientes"),
                B("Proyectar polilíneas", "ITTRAPROYPOL", 0xEB30, "Marcar en los perfiles dibujados el cruce de polilíneas 3D (marca con cota o bloque de alzado)"),
                B("Proyectar puntos", "ITTRAPROYPUN", 0xEA59, "Proyectar puntos sobre los perfiles dibujados según su P.K. y su distancia al eje, con rótulos opcionales"),
                B("Rotular distancia y cota", "ITTRAROTULAR", 0xEB41, "Escribir la distancia al eje y la cota de un punto designado de un perfil dibujado"),
                B("Buscar perfiles", "ITTRABUSCAR", 0xEA66, "Listar y encuadrar las matrices de perfiles dibujadas, por su título"),
                B("Borrar perfiles", "ITTRABORRAR", 0xEB13, "Borrar los perfiles dibujados de una matriz (todos o los P.K. indicados) con todas sus entidades"),
                B("Longitudinal a transversales", "ITTRACONVLON", 0xEA59, "Crear un .TRA desde un longitudinal: un corte por P.K. del intervalo y por vértice, con anchuras y pendientes transversales"),
                B("Puntos a transversales", "ITTRACONVPUN", 0xEA5A, "Crear un .TRA desde un eje y unos puntos: un vértice por cada punto que cae en la franja de cada corte"),
                B("Sección sencilla", "ITTRACONVSEC", 0xEB30, "Crear sobre el terreno natural de un .TRA una sección con cota del eje, peralte, plataforma y taludes de desmonte y terraplén"),
                B("Interpolar cortes", "ITTRAINTERPOLAR", 0xEB25, "Añadir a un .TRA cortes interpolados entre los vecinos, con la cota ponderada por el P.K."),
                B("Planta a transversales", "ITTRACONVPLANTA", 0xEB6F, "Crear un .TRA desde líneas dibujadas en planta: un corte por línea con los vértices de la superficie"),
                B("Perfiles dibujados a transversales", "ITTRACONVDIB", 0xEB13, "Crear un .TRA desde los perfiles de una matriz de ITTRADIBUJAR (aunque esté retocada) o de otro software por capas"),
                B("Entrada manual", "ITTRAMANUAL", 0xEA66, "Teclear vértices de perfiles transversales (P.K., distancia, cota y código) en una tabla y guardarlos en un .TRA"),
                B("Cubicar por perfiles", "ITTRAVOLUMEN", 0xEA6D, "Volumen entre dos .TRA con los mismos P.K.: superficies de desmonte y terraplén por P.K., áreas medias o prismatoides, tierra vegetal, factores, taludes, fronteras y curvatura")),

            P("Hojas", 3,
                B("Esquema de hojas", "ITHOJAS", 0xEA66, "Dibujar una matriz de hojas (marco y número) sobre una zona o sobre entidades; solo las hojas con entidades"),
                B("Renumerar hojas", "ITHOJASNUM", 0xEA76, "Renumerar las hojas del esquema en uno de los tres sentidos, con prefijo y altura de texto"),
                B("Borrar hojas", "ITHOJASBORRAR", 0xEA5A, "Borrar hojas del esquema designando su marco o su número"),
                B("Presentaciones por hoja", "ITHOJASPRES", 0xEB6F, "Crear una presentación por hoja con su papel, una ventana encuadrada a la escala del esquema y cajetín opcional"),
                B("Partir dibujo", "ITHOJASPARTIR", 0xEA59, "Partir líneas, polilíneas, arcos y círculos por los bordes de las hojas"),
                B("Guardar hojas", "ITHOJASGUARDAR", 0xEB30, "Guardar cada hoja en un .dwg (nombre elegido + texto de la hoja) y quitarla del dibujo")),

            P("Utilidades", 3,
                B("Elevar a la superficie", "ITELEVSUP", 0xEA5A, "Asignar a líneas, polilíneas y arcos la cota de la superficie actual (las 2D pasan a polilínea 3D)"),
                B("Rotular pendiente", "ITPENDIENTE", 0xEA66, "Rotular la pendiente en % de una línea o polilínea con cota o de dos puntos, con flecha hacia la cota menor"),
                B("Longitud de polilíneas", "ITLONGPOL", 0xEA59, "Longitud 2D y 3D de polilíneas: listado y rótulo en el primer vértice"),
                B("Aislar capas", "ITCAPASAISLAR", 0xEB6F, "Dejar visibles solo las capas elegidas (congela las demás); guardar y cargar listas .CAP"),
                B("Limpiar capas", "ITCAPASLIMPIAR", 0xEA76, "Borrar las entidades de las capas elegidas sin borrar las capas")),

            P("Viales", 3,
                B("Seguir pista", "ITPISTA", 0xEA7B, "Marque puntos sobre la pista: traza el recorrido y dibuja ambos bordes"),
                B("Bordes de eje", "ITPISTABORDES", 0xEB6F, "Bordes a partir de ejes dibujados"),
                B("Detectar pistas", "ITPISTADETECTAR", 0xEA66, "Detección automática de pistas en una zona")),

            P("Infraestructuras", 2,
                B("Datos abiertos", "ITDATOSABIERTOS", 0xEA59, "Edificios y parcelas del Catastro y ejes de viales del IGN en una zona"),
                B("Árboles y zonas verdes", "ITVEGETACION", 0xEA5A, "Árboles (bloque en cada copa) y manchas de vegetación a partir del MDS de dron y la ortofoto")),

            P("Imágenes", 2,
                B("Insertar imagen", "ITIMGINS", 0xEB6C, "Insertar imágenes con fichero de mundo / GeoTIFF; las que no lo tienen, una debajo de otra"),
                B("Situar por fichero de mundo", "ITIMGGEO", 0xEA68, "Situar imágenes ya enlazadas con su fichero de mundo (.tfw, .jgw, .pgw, .wld...), como GEOREFIMG"),
                B("Georreferenciar por puntos", "ITIMGREF", 0xEB1A, "Helmert 2D / afín con pares de puntos o líneas de referencia"),
                B("Líneas de referencia", "ITIMGLREF", 0xEA76, "Líneas imagen -> terreno"),
                B("Guardar fichero de mundo", "ITIMGMUNDO", 0xEB30, "Escribir el fichero de mundo de imágenes ya situadas (como WORLDOUT)"),
                B("Georreferencia automática", "ITIMGAUTO", 0xEB31, "Activar/desactivar: las imágenes enlazadas con los comandos de AutoCAD se sitúan solas con su fichero de mundo")),

            P("Presentación", 2,
                B("Retícula", "ITRETICULA", 0xEB25, "Retícula de coordenadas sobre una ventana: clic dentro, paso y bordes (RETICULA)"),
                B("Escala cajetín", "ITAUTOESCALA", 0xEB01, "Escala del bloque AE_ESCALAS: clic dentro de la ventana o teclear la escala (AE)"),
                B("Borrar retícula", "ITBORRARETICULA", 0xEAEA, "Borrar la retícula de una ventana o toda la capa MARCO COORDENADAS (BORRARETICULA)")),

            P("Ayuda", 1,
                B("Comandos", "ITAYUDA", 0xEAB5, "Lista de comandos"),
                B("Actualizar", "ITACTUALIZAR", 0xEA97, "Buscar e instalar una nueva versión de IM-Terra")),
        };

        static CommandPanel P(string title, int large, params CommandButton[] buttons)
            => new CommandPanel { Title = title, Large = large, Buttons = buttons };

        static CommandButton B(string text, string cmd, int glyph, string tip)
            => new CommandButton { Text = text, Cmd = cmd, Glyph = glyph, Tip = tip };
    }
}
