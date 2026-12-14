namespace IMTerra.Core
{
    /// <summary>
    /// El menú «REF25» de la barra de BricsCAD (spec 045): mismos submenús, textos, orden y separadores que <c>Support\es\REFV250-BC.cui</c> de el programa de referencia, con la
    /// orden de IM-Terra que cubre cada entrada. Cada línea, sangrada dos espacios por nivel: <c>&gt;Submenú</c>, <c>~</c> (separador) o
    /// <c>Texto|asignación</c>, donde la asignación es <c>ITXXX</c> (cubierta), <c>~ITXXX</c> (en parte), <c>_ORDEN</c> (la hace el CAD),
    /// <c>!motivo</c> (no aplica) o nada (pendiente). Cuando una spec cubra una entrada, basta con cambiar su línea.
    /// </summary>
    internal static class BarMenuData
    {
        public const string Text = @"
>Proyecto
  Nuevo...
  ~
  Abrir...
  Datos del Proyecto...
  Datos del Dibujo...
  ~
  Enviar Archivos de Proyecto...
  Añadir Datos de ref Point Cloud Editor...
  ~
  Cerrar...
~
>Topografía
  Abrir...
  Importar...
  Grabar...
  Borrar...
  ~
  Propiedades...
  ~
  Cálculo de Estaciones...
  Posicionamientos...
  Lecturas de Estaciones...
  Coordenadas de Estaciones...
  Convertir Estaciones a Puntos...
  ~
  Lecturas de Puntos...
  Entrada de Coordenadas...
  Coordenadas de Puntos...
  Convertir Puntos a Estaciones...
  ~
  Poligonales...
  Redes...
  ~
  >Dibujo
    Dibujar Estaciones
    Dibujar Lecturas de Estaciones
    Dibujar Puntos...
    Información...
  ~
  >Utilidades
    Bisección Inversa...
    Intersección Directa...
    Intersección Inversa...
    Nivelación...
  ~
  Exportar...
>Sistemas de Coordenadas
  Geodesia...
  Calculadora Geodésica...
  Convertir Dibujo...
  Convertir Fichero...
  ~
  Sistemas Locales...|ITTRDEFINIR
  Transformar Puntos...|ITTRPUNTOS
  Transformar Dibujo...|ITTRDIBUJO
  Transformar Fichero...|ITTRFICHERO
  ~
  Planas a Proyectadas|ITPLANAPROY
  Proyectadas a Planas|ITPROYAPLANA
~
>Puntos
  Importar...|ITPUNIMP
  Insertar...|ITPUNINS
  Insertar Nube de Puntos...|ITPUNNUBE
  Convertir Entidades de Dibujo...|ITPUNCONV
  >Crear Puntos
    Convertir Vértices de Polilínea...|ITPUNCONV
    Convertir Atributos a Texto|ITPUNATRTXT
    Convertir Vértices de Superficie|ITPUNVERSUP
    Convertir Caras 3D|ITPUNCONV
    Convertir Eje y Perfiles Transversales|ITPUNEJETRA
    Convertir Eje y Perfil Longitudinal|ITPUNEJELON
    Convertir a Bloques con Atributos|!Los puntos de IM-Terra ya son bloques con atributos.
    ~
    Entrada de Puntos...|ITPUNENTRADA
    Interpolar...|ITPUNINTERP
    Insertar Puntos en Pendiente|ITPUNPEND
    Rejilla...|ITPUNREJILLA
  ~
  Buscar Punto|ITPUNBUSCAR
  Abrir Hipervínculo|ITPUNHIPER
  Editar...|_PROPERTIES
  Mover|_MOVE
  Borrar|_ERASE
  Cambiar Escala...|ITPUNESCALA
  >Modificar Puntos
    Cambiar Cotas...|ITPUNCOTA
    Cambiar Nivel...|ITPUNNIVEL
    Cambiar Codigos...|ITPUNCODIGO
    Cambiar Capa...|ITPUNCAPA
    Cambiar Formato...|ITPUNFORMATO
    Cambiar Incertidumbres...|ITPUNINC
    ~
    Girar Puntos...|ITPUNGIRAR
    Girar Puntos (3D)...|ITPUNGIRARTRESD
    Trasladar Puntos...|ITPUNTRASL
    Renumerar Puntos...|ITPUNRENUM
    Intercambio de Ejes|ITPUNEJES
    Filtrar Puntos...|ITPUNFILTRO
    ~
    Mover Atributos|!Los atributos de los puntos son parte de su bloque.
    Girar Atributos...|!Los atributos de los puntos son parte de su bloque.
    Restaurar Atributos|!Los atributos de los puntos son parte de su bloque.
    Borrar Atributos Adicionales|!Los atributos de los puntos son parte de su bloque.
  ~
  Listar Puntos...|ITPUNLIST
  Rotular Puntos...|ITPUNROTULAR
  Información...|ITPUNINFO
  >Códigos
    Dibujar a partir de Códigos|ITPUNCOD
    Clasificar Puntos por Niveles|ITPUNCLASIFICAR
    Asignar Códigos a partir de Polilíneas|ITPUNCODPOL
    ~
    Quitar Códigos...|ITPUNCODIGO
    Añadir Códigos...|ITPUNCODIGO
    ~
    Base de Datos de Códigos...|ITPUNCOD
    Listado de Códigos Diferentes...|ITPUNCODDIF
  ~
  >Utilidades
    Redibujar Puntos|ITPUNVIS
    Puntos Disponibles|!Lo hace el propio CAD.
    Zoom Nube de Puntos|!Lo hace el propio CAD.
    ~
    Grupos de puntos...|ITPUNGRUPO
    ~
    Comparación de puntos...|ITPUNCOMPARAR
  ~
  Exportar...|ITPUNEXP
>Líneas Rotura
  Importar...|ITROTIMPORTAR
  Punto más Cercano...|ITROTPUNTO
  >Crear Líneas de Rotura
    Números de Punto...|ITROTNUM
    Intervalo...|ITROTINT
    Código...|ITROTCOD
    ~
    Hallar Contorno|ITSUPCONTORNO
  Línea de Contorno...|ITROTCONTORNO
  Islas...|ITROTISLAS
  Desplazada Paralela...|ITROTPARALELA
  Calcular Talud...|ITROTTALUD
  ~
  >Editar Líneas de Rotura
    Modificar Líneas|ITROTMODIFICAR
    Convertir a 2D...|ITROTDOSD
    Convertir a 3D...|ITROTTRESD
    Asignar Cotas de Superficie|ITROTCOTAS
  ~
  Verificar Líneas...|ITROTVERIFICAR
  Siguiente Error|ITROTSIGUIENTE
  Borrar Errores|ITROTBORRARERR
  Margen de Localización|ITROTMARGEN
  ~
  Exportar...|ITROTEXPORTAR
>Superficies
  Importar Superficie...|ITSUPACT
  Crear Superficie...|ITSUPCREAR
  Establecer Superficie Actual...|ITSUPACT
  >Crear Superficie
    Leer Dibujo...|ITSUPCREAR
    Leer Caras 3D...|ITSUPCREAR
    A partir de Malla...|ITSUPDEMALLA
  ~
  Invertir Sentido|ITSUPEDITAR
  Insertar Linea|ITSUPEDITAR
  Borrar Lineas|ITSUPEDITAR
  >Modificar superficie
    Borrar Triángulo|ITSUPEDITAR
    Editar Vértice...|ITSUPEDITAR
    Borrar Vértice|ITSUPEDITAR
    ~
    Incorporar Puntos...|ITSUPEDITAR
    Incorporar Polilíneas...|ITSUPEDITAR
    ~
    Cambiar Cotas...|ITSUPEDITAR
  ~
  Dibujar...|ITSUPDIB
  Representar Como...|ITSUPCOMO
  Determinar Cotas|ITSUPZ
  Informacion...|ITSUPINFO
  ~
  Borrar Superficie...|ITSUPBORRAR
  ~
  Vaciado por Áreas...|ITSUPVACIAR
  Obtener Terreno Modificado...|~ITSECSUPERFICIE
  >Movimientos de Tierras
    por Cota de Terreno...|ITMOVTIERRAS
    por Cota de Explanada...|ITMOVTIERRAS
    ~
    por Pie de Terraplén...|ITMOVTIERRAS
    por Cabeza de Desmonte...|ITMOVTIERRAS
    por Cabeza de Terraplén...|ITMOVTIERRAS
    por Pie de Desmonte...|ITMOVTIERRAS
    ~
    por Talud entre Superficies...|ITTALUDSUP
    ~
    por Relleno a Cota...|ITRELLENOCOTA
  Fusión de Superficies...|ITSUPFUSIONAR
  Deshacer Operación...|_U
  ~
  >Geotecnia
    Crear Prospecciones...|ITPROSPCREAR
    Listar Prospecciones...|ITPROSPLISTAR
    Borrar Prospecciones...|ITPROSPBORRAR
    ~
    Crear Superficie Geotécnica...|ITSUPGEOTEC
  >Utilidades
    Rellenar Huecos|ITSUPHUECOS
    ~
    Caida de Gota...|ITSUPGOTA
  ~
  Grabar Superficie...|ITSUPGUARDAR
  Exportar Superficie...|ITSUPEXP
>Mallas
  Importar Malla...|~ITSUPACT
  ~
  Crear Malla a partir de Superficie...|ITMALCREAR
  Crear Malla a partir de Puntos...|ITMALCREAR
  Crear Malla a partir de Curvas de Nivel...|ITMALCREAR
  Leer Malla de Dibujo...|ITMALLEER
  ~
  Remuestrear Malla...|ITMALREMUESTREAR
  Filtrar Malla...|ITMALFILTRAR
  Suavizar Malla...|ITMALSUAVIZAR
  Eliminar Picos...|ITMALPICOS
  Rellenar huecos...|ITMALHUECOS
  Vaciado...|ITMALVACIAR
  Fusionar Mallas...|ITMALFUSIONAR
  Desplazar Mallas...|ITMALDESPLAZAR
  ~
  Dibujar Malla...|ITSUPDIB
  Información...|ITMALINFO
  ~
  Exportar Malla...|ITMALCREAR
>Curvado/Cartografía
  Curvar...|ITCURVAR
  Curvar Cotas Especiales...|ITCURVAESP
  ~
  Etiquetado...|ITETIQ
  Borrar Etiquetas...|ITBORRAETIQ
  Situar Cotas...|ITCOTAS
  ~
  Cambiar Cota|ITCVCOTA
  Modificar Curvas|ITCVMODIFICAR
  Añadir Vertices|ITCVVERTICE
  Borrar Curvado|ITCVBORRAR
  Detectar Errores|ITCVERRORES
  ~
  Generalización|ITCVGENERALIZAR
  Filtrado|ITCVFILTRAR
  Suavizado...|ITCVSUAVIZAR
  ~
  >Utilidades
    Interpolar Curvas|ITCVINTERPOLAR
    Partir Curvas|ITCVPARTIR
    Unión de Curvas...|ITCVUNIR
    Recortar Curvado|ITCVRECORTAR
    ~
    Separar Curvas de Nivel...|ITCVSEPARAR
    ~
    Discretizar Polilíneas...|ITCVDISCRETIZAR
    Convertir Splines a Polilínea|!Lo hace el propio CAD.
    Extraer vértices de Polilínea...|~ITPUNCONV
    ~
    Elevar Polilínea a Curvas de Nivel...|ITCVELEVAR
Perfil Rápido|~ITCOMPARAR
~
>Alineaciones
  Calcular Alineaciones...|ITALINCALCULAR
  ~
  >Rectas
    Recta Aislada...|ITALINRECTA
    ~
    Recta entre curvas|ITALINRECTACURVAS
  >Curvas
    Curva Aislada...|ITALINCURVA
    ~
    Curva por origen y centro|ITALINCURVACENTRO
    Curva por tres puntos|ITALINCURVATRESP
    ~
    Curva tangente a dos rectas o curvas|ITALINCURVATAN
  >Clotoides
    Clotoide Aislada...|ITALINCLOT
    ~
    Clotoide-Curva-Clotoide entre rectas|ITALINCLCURCL
    Clotoide-Clotoide entre rectas|ITALINCLCL
    ~
    Clotoide-Recta-Clotoide entre curvas|ITALINCLRECCL
    Clotoide-Clotoide entre curvas|ITALINCLCLCURVAS
    ~
    Clotoide entre dos curvas|ITALINCLCURVAS
    ~
    Tangente a Recta y Curva|ITALINCLTANCURVA
    Tangente a Recta y Punto Final|ITALINCLTANPUNTO
  Dibujar Alineaciones...|ITALINDIBUJAR
  ~
  Editar...|ITALINMODIFICAR
  Borrar|ITALINBORRAR
  Partir|ITALINPARTIR
  Unir|ITALINUNIR
  Copiar|ITALINCOPIAR
  Desplazar|ITALINDESPLAZAR
  Girar|ITALINGIRAR
  Sustituir|ITALINSUSTITUIR
  Adaptar a Rectas|ITALINADAPTAR
  ~
  Librería de Alineaciones...|ITALINLIBRERIA
  ~
  Conectar Elementos|ITALINCONECTAR
  Agrupar Elementos|ITALINAGRUPAR
  Desagrupar Elementos|ITALINDESAGRUPAR
  ~
  Convertir a Eje...|ITALINEJE
>Ejes
  Importar Eje...|ITEJEIMPORTAR
  Dibujar Eje|ITEJEDIBUJAR
  Convertir Polilínea a Eje|ITEJE
  >Crear eje
    Entrada de Eje...|ITEJEENTRADA
    Eje Circular|ITEJECIRCULAR
    Paralela a Eje|ITEJEPARALELA
    Dibujar como Eje Civil
  ~
  Buscar Eje...|ITEJEBUSCAR
  >Editar eje
    Adaptar a Recta|ITEJERECTA
    Adaptar a Curva|ITEJECURVA
    Adaptar a Clotoide|ITEJECLOTOIDE
    Editar Vértice...|ITEJEEDITAR
    ~
    Desplazar PK|ITEJEPK
    Recortar Eje...|ITEJERECORTAR
    Invertir Eje|ITEJEINVERTIR
  ~
  Listar Eje|ITEJELISTAR
  Revisar Eje...|ITEJEREVISAR
  Borrar Eje|_ERASE
  ~
  Acotar Eje|ITEJEACOTAR
  Borrar acotación|ITEJEDESACOTAR
  ~
  >Utilidades
    Convertir Ejes...|ITEJECONVERTIR
    ~
    Distancias entre Ejes|ITEJEDISTANCIAS
    Intersecciones entre Ejes...|ITEJEINTERSEC
    ~
    Dibujar Diagrama Curvatura|ITEJECURVATURA
    Rotular Alineaciones|ITEJEROTULAR
    Convertir Eje a Polilínea|ITEJEAPOLI
    ~
    Listado de Visibilidad...|ITEJEVISIBILIDAD
    Comprobar Normativa...|ITEJENORMATIVA
  Exportar Eje|ITEJEEXPORTAR
>Longitudinales
  Obtener Perfil|~ITPERLON
  Obtener Perfil por Regresión|ITPERREGRESION
  Obtener de Varios Ejes|~ITPERLON
  Obtener de Varias Superficies|~ITCOMPARAR
  >Crear Perfil
    Convertir de Polilínea 3D|~ITSEGDEPOLILINEA
    Convertir Perfil de Dibujo|ITPERDEDIBUJO
    ~
    Convertir de Transversales...|ITPERDETRA
    Convertir de Segmento...|~ITSEGPERFILES
    Convertir un PK de Transversales...|ITPERPKTRA
    ~
    Entrada de Perfil...|ITPERENTRADA
  ~
  >Editar
    Desplazar P.K....|ITPEREDITAR
    Desplazar Cotas...|ITPEREDITAR
    Invertir Perfil...|ITPEREDITAR
  Borrar Perfil...|ITPERBORRAR
  ~
  Listar Perfil|ITPERLIST
  Revisar Perfil...|ITPERREVISAR
  ~
  Dibujar Perfil Simple...|ITPERLON
  Dibujar Perfil Compuesto...|ITSEGPERFILES
  Dibujar Perfiles en Fases...|~ITCOMPARAR
  >Dibujo
    Definición de Guitarras...|ITGUITARRA
    ~
    Dibujar Hojas de Cartografía...|ITPERHOJAS
    ~
    Incorpora Perfil al Dibujo...|ITPERINCORPORA
    Proyectar Polilínea en Perfil...|ITPERPROYPOL
    Proyectar Puntos en Perfil|ITPERPROYPUN
    ~
    Proyectar Puntos en Planta|ITPERPLANTAPUN
    Proyectar Longitudinal en Planta...|ITPERAPLANTA
    ~
    Dibujar Sección en Perfil|ITPERSECCION
    Rotular P.K. y Cota en Perfil|ITPERROTULAR
    Insertar Bloques...|ITPERBLOQUE
    Insertar Textos...|ITPERTEXTO
  ~
  >Utilidades
    Mezclar Longitudinales...|ITPERMEZCLAR
    Mezclar con Transversales...|ITPERMEZCLATRA
    ~
    Comparación de Perfiles...|ITPERCOMPARAR
  >Líneas Eléctricas
    Definir Catenaria...|ITPERCATENARIA
    Borrar Catenaria...|ITPERCATBORRAR
    ~
    Listar Catenaria...|ITPERCATLISTAR
  ~
  Propiedades...|ITPERPROPIEDADES
>Rasantes
  Importar Rasante...|ITRASIMPORTAR
  Definir Rasante a partir de Polilínea...|ITRASDEFINIR
  Definir Rasante|ITRASDEFINIR
  Rasante Automática|ITRASAUTO
  Entrada de Rasante...|ITRASDEFINIR
  ~
  Dibujar Rasante...|~ITRASIMPORTAR
  Dibujar Rasante en Planta...|ITRASPLANTA
  Borrar Rasante|_ERASE
  ~
  Acuerdo Vertical|ITRASEDITAR
  Acuerdo por Punto de Paso|ITRASEDITAR
  Insertar Vértice|ITRASEDITAR
  Desplazar Vértice|ITRASEDITAR
  Borrar Vértice|ITRASEDITAR
  >Modificar
    Desplazar P.K...|ITRASEDITAR
    Desplazar Cotas...|ITRASEDITAR
    Adaptar a Longitudinal...|ITRASADAPTAR
    Invertir Rasante...|ITRASEDITAR
  ~
  Revisar Rasante|ITRASREVISAR
  Listar Rasante...|ITRASLISTAR
  Analizar Puntos en Perfil|ITRASANALIZAR
  ~
  Exportar Rasante...|ITRASEXPORTAR
  ~
  >Utilidades
    Copiar Terreno a Rasante|ITRASTERRENO
    Copiar Rasante a Terreno|ITRASALON
    ~
    Comparar Rasantes...|ITRASCOMPARAR
>Transversales
  Obtener Perfiles|ITTRAOBTENER
  Obtener Perfiles Esviados|ITTRAESVIADOS
  Obtener de Varios Ejes...|ITTRAVARIOSEJES
  Obtener de Varias Superficies...|ITTRAVARIASSUP
  >Crear Perfiles
    Convertir Puntos|ITTRACONVPUN
    Convertir Perfiles Dibujados...|ITTRACONVDIB
    Convertir Perfiles en Planta...|ITTRACONVPLANTA
    ~
    Convertir Longitudinal...|ITTRACONVLON
    Convertir Sección Sencilla...|ITTRACONVSEC
    ~
    Convertir Cortes|ITTRACONVCORTES
    Interpolar Cortes...|ITTRAINTERPOLAR
    Entrada Manual...|ITTRAMANUAL
  ~
  Buscar Perfiles|ITTRABUSCAR
  >Editar
    Desplazar P.K....|ITTRAEDITAR
    Desplazar Eje...|ITTRAEDITAR
    Desplazar Cotas...|ITTRAEDITAR
    ~
    Prolongar Cortes...|ITTRAEDITAR
    Invertir Perfiles...|ITTRAEDITAR
    Filtrar Perfiles...|ITTRAEDITAR
    Filtrar por Pks...|ITTRAEDITAR
  Borrar Perfiles...|ITTRABORRAR
  ~
  Dibujar Perfiles...|ITTRADIBUJAR
  Dibujar en Fases...|~ITCOMPARAR
  >Dibujo
    Añadir Perfiles al Dibujo...|ITTRAANADIR
    ~
    Dibujar en Planta...|ITTRAPLANTA
    Dibujar Perfiles Esviados...|~ITTRADIBUJAR
    Dibujar Cortes|ITTRACORTES
    ~
    Proyectar Polilíneas...|ITTRAPROYPOL
    Proyectar Puntos|ITTRAPROYPUN
    Proyectar Puntos en Planta|ITTRAPLANTAPUN
    Rotular Distancia y Cota en Perfil|ITTRAROTULAR
  ~
  Listar Perfiles...|ITTRALISTAR
  Revisar Perfiles...|ITTRAREVISAR
  ~
  >Utilidades
    Unir Perfiles...|ITTRAUNIR
    Concatenar Perfiles...|ITTRACONCATENAR
    Recortar Perfiles|ITTRARECORTAR
    ~
    Comparar Perfiles...|ITTRACOMPARAR
    Cotas de Longitudinal...|ITTRACOTASLON
    Insertar Polilíneas|ITTRAINSERTARPOL
    ~
    Eliminar Refuerzo del Segmento...|!El segmento de IM-Terra (.ITSEG) no guarda refuerzo: no hay marcas que eliminar.
  ~
  Propiedades...|ITTRAPROPIEDADES
~
>Secciones
  Definir - Editar...|~ITSEGDEFINIR
  ~
  Definir a partir de Polilíneas en Alzado...
  ~
  Definición de Bermas de Despeje...
  Definición de Cajeos...
  ~
  Convertir Plataformas partir de Dibujo...
  Asignar Propiedades a Vectores de Plataforma...
  ~
  Librería de Plataformas...
  Librería de Cunetas...
  Librería de Elementos...
  Librería de Taludes de Desmonte...
  Librería de Taludes de Terraplén...
  Librería de Materiales...
  ~
  Vista en Planta...|~ITSECPLANTA
~
>Viales/Segmentos
  Definir/Editar...|ITSEGDEFINIR
  ~
  >Intersección de Viales
    Crear Enlace...|ITENLACECREAR
    ~
    Calcular Rasante del Enlace...|ITENLACERASANTE
    Calcular Transversales del Enlace...|ITENLACETRANS
    Calcular Sección del Enlace...|ITENLACESECCION
    ~
    Dibuja Enlace...|ITENLACEDIBUJAR
  ~
  Revisar...|ITSEGREVISAR
  Dibujar Perfiles Transversales...|ITSEGPERFILES
  Dibujar Perfil Longitudinal...|ITSEGPERFILES
  ~
  Vista Rápida a partir del Perfil
  Vista Rápida a partir del Eje
  ~
  Generar Terreno Modificado...|~ITSECEXPORTAR
  Generar Terreno Modificado Múltiple...
  ~
  >Sobreanchos
    Generar Sobreanchos...|ITSOBGEN
    Tabla de Sobreanchos...
    ~
    Listado de Sobreanchos...|ITSOBLIST
    Dibujar Sobreanchos...
  >Peraltes
    Generar Peraltes a partir de Eje...|ITPERALGEN
    Generar Peraltes a partir de Transversales...
    Generar Peraltes a partir de Dibujo...
    ~
    Revisar Peraltes...
    Listado de Peraltes...|ITPERALLIST
    Tabla de Peraltes...
    ~
    Invertir Peralte|ITPERALINV
    Importar Peraltes...|ITPERALLIST
  >Marcas Viales
    Definición de Marcas Viales...
    Dibujar Marcas Viales...
  ~
  >Utilidades
    Convertir Polinea 3D a Segmento...|ITSEGDEPOLILINEA
    Convertir Segmento a Polilínea 3D...|ITSEGAPOLILINEA
    Segmento a partir de Eje y Puntos...|ITSEGDEPUNTOS
    ~
    Representar en 3D...|~ITSECSUPERFICIE
    ~
    Extraer Segmento...|ITSEGEXTRAER
    Exportar a Segmento REF V9 o Anterior...
    Exportar a Modelo 3D...
    ~
    Control Gálibo...
    ~
    Definición de Bloques...
>Redes
  Importar...
  ~
  >Nodos
    Dibujar Nodos...
    Crear Nodos a partir dibujo...
    ~
    Editar Nodos...
    Borrar Nodos...
    Mover Nodos...
    Buscar Nodo...
    Listar Nodos...
  ~
  >Tramos
    Dibujar Tramo...
    Crear Tramos a partir de Polilínea en Planta...
    Crear Tramos a partir de Polilínea en Alzado...
    ~
    Insertar Nodo en Tramo...
    ~
    Editar Tramo...
    Invertir Tramo...
    Borrar Tramo...
    ~
    Verificar Tramo...
    Listar Tramos...
    ~
    Dibujar Alzado del Tramo...
    Dibujar Tramos en Transversales...
    Dibujar Red en 3D...
  ~
  Informe de vértices de tramos...
  Informe de ángulos en planta...
  ~
  >Secciones en Alzado
    Definir Sección...
    Definir Rasante...
    Listado de Ventosas y Desagües...
    ~
    Dibujar Cortes...
    Listado de Superficies...
    Listado de Volúmenes...
  ~
  Leer Redes...
  Grabar Redes...
  Exportar...
~
>Bases
  Importar Bases...|ITBASEIMPORTAR
  Insertar Bases...|ITBASEINSERTAR
  >Crear
    Crear a partir de Puntos...|ITBASEPUNTOS
    Crear a partir de Eje|ITBASEEJE
    Crear Puntos a partir de Bases|ITBASEAPUNTOS
  ~
  Editar Base...|ITBASEEDITAR
  Mover Bases|~ITBASEEDITAR
  Cambiar Cotas...|ITBASECOTA
  Cambiar Escala...
  Borrar Bases...|ITBASEBORRAR
  Listar Bases...|ITBASELISTAR
  ~
  Exportar Bases...|ITBASEEXPORTAR
>Replanteo
  Replanteo de Puntos...|ITREPPUNTOS
  Replanteo de Vértices de polilínea
  ~
  Analizar Puntos
  Rotular Puntos sobre Eje...
  ~
  Análisis de Puntos con Respecto a Vial...
  Análisis de Puntos con Respecto a Superficie...|~ITPUNCOMP
  Análisis de Puntos Entre viales...
  ~
  Calcular Puntos por PK y Desplazamiento|ITREPPKDESP
  Calcular Vértices de Capas de Firmes
  ~
  Replanteo de Puntos del Eje|ITREPEJE
  Replanteo de Puntos con Respecto a Eje|ITREPPUNTOSEJE
  Replanteo de Polilíneas con Respecto a Eje
  ~
  Replanteo de Líneas...|ITREPSEGMENTO
  Replanteo de Transversales...|ITREPTRANSVERSALES
  ~
  Replanteo Sección Sencilla
  Replanteo de Capas...|ITREPSEGMENTO
  ~
  Listado de Cotas...|ITREPSEGMENTO
  Listado de Vértices de Plataformas...|ITREPSEGMENTO
  Listado de Vértices de Cunetas...|ITREPSEGMENTO
  Listado de Vértices de Taludes...|ITREPSEGMENTO
  Listado de Muros...
  ~
  Listado de Vértices de Cajeo...
~
>Mediciones
  >Volúmenes
    Diferencia de Mallas...|ITVOLUMEN
    Diferencia de Superficies...|ITVOLUMEN
    Diferencia de Perfiles...|ITTRAVOLUMEN
    Acopios...
    ~
    Ejecución de Obra por Transversales...
    ~
    Listado de Cubicación...|ITSEGCUBICAR
    Volumen por Sección Sencilla...
    Volumen por Parcelas...
    ~
    Certificación Rápida...|ITCERTRAPIDA
    Obra Ejecutada...|ITOBRAEJECUTADA
    Listado de Volúmenes...|ITSEGVOLUMENES
    ~
    Medición de Capas de Firme...|ITFIRMEMEDIR
  >Áreas
    Listado de Áreas...|ITAREAS
    ~
    Mediciones de Firmes...|ITFIRMEMEDICIONES
    ~
    Mediciones de Plataforma...|ITMEDPLATAFORMA
    Mediciones de Transversales...|ITMEDTRANSVERSALES
    Mediciones de Taludes...|ITMEDTALUDES
  ~
  >Unidades de Obra
    Asignación de Unidades de Obra a Entidades ...|ITUOASIGNAR
    ~
    Informe de Unidades de Obra ...|ITUOINFORME
    Informe de Consumo y Emisiones ...|ITUOCONSUMOS
    Presupuesto de Ejecución Material ...|ITUOPRESUPUESTO
  >Diagrama de Masas
    Cálculo...|ITMASAS
    Dibujo de Diagramas...|ITMASAS
    Movimientos de Tierras...|ITMASAS
    ~
    Listado de Vertederos...|ITMASAS
    Listado de Acopios...|ITMASAS
    ~
    Tabla de Costes de Material...|ITMASAS
~
>Mapas
  Recorrido por Terreno...
  Recorrido por Carretera...
  Generar Video...
  ~
  Dibujar Mapa de Alturas...|ITMAPALT
  Dibujar Mapa de Pendientes...|ITMAPPEND
  Dibujar Mapa de Direcciones de Pendientes...|ITMAPDIR
  Dibujar Mapa de Flechas de Pendientes...|ITMAPFLE
  Dibujar Mapa de Visibilidad...|ITMAPVIS
  Dibujar Mapa de Sombras...|ITMAPSOMB
  Dibujar Mapa de Rugosidad...|ITMAPRUG
  Dibujar Sólidos...
  ~
  Línea de Visibilidad...|ITLINVIS
  ~
  Asignar Materiales...
  Asignar Imagen como Textura...
  Insertar Objetos 3D...
>Parcelas
  Importar GML Catastro
  Importar
  ~
  Definir por Polilíneas
  Definir por Puntos
  Definir por Punto Interior
  Convertir Parcelas de Dibujo...
  ~
  Definir Islas
  ~
  Editar
  Borrar
  Rotular
  Acotar
  ~
  Listar...
  Localizar
  Informe de Parcelas
  Planos de Parcelas...
  ~
  >Otras Construcciones
    Definir Edificio
    Editar Edificio
    Copiar Edificio
    Borrar Edificio
    Listar Edificios...
    Acotar Edificio...
    ~
    Definir Isla de Edificio
    ~
    Definir Piscina
    Editar Piscina
    ~
    Generar Construcciones 3D...
  ~
  >Dividir
    Dividir por Paralela
    Dividir por Longitud de Fachada
    Dividir por Azimut
    ~
    Dividir por Polilínea
  Fusionar
  ~
  Proyectar Puntos Sobre Límites de Parcela
  Ocupación de Parcelas...
  ~
  Exportar
  Exportar GML Catastro
~
>Imágenes
  Insertar Imágenes...|ITIMGINS
  Insertar Fotografías con Posición...
  ~
  >Modo
    Escala de Grises|!Los ajustes de imagen los da el CAD.
    Resolución de Color...|!Los ajustes de imagen los da el CAD.
  ~
  >Girar
    Voltear Horizontal|!Los ajustes de imagen los da el CAD.
    Voltear Vertical|!Los ajustes de imagen los da el CAD.
    ~
    Rotar 90º Izq|!Los ajustes de imagen los da el CAD.
    Rotar 180|!Los ajustes de imagen los da el CAD.
    Rotar 270|!Los ajustes de imagen los da el CAD.
    Rotar Arbitrario|!Los ajustes de imagen los da el CAD.
  ~
  >Ajustar
    Ajustar Brillo...|!Los ajustes de imagen los da el CAD.
    Ajustar Contraste...|!Los ajustes de imagen los da el CAD.
    Ajustar Intensidad...|!Los ajustes de imagen los da el CAD.
    ~
    Ajustar Saturación...|!Los ajustes de imagen los da el CAD.
    Ajustar Gamma...|!Los ajustes de imagen los da el CAD.
    Balancear Colores...|!Los ajustes de imagen los da el CAD.
  ~
  Tamaño de la Imagen...
  Convertir Formato Imagen...
  Delimitar Imagen
  Cortar Imagen en Hojas
  Pegar Imágenes
  ~
  >Marcas
    Dividir en Dos Ventanas|!Lo hace el propio CAD.
    Restablecer Ventana Única|!Lo hace el propio CAD.
    ~
    Crear Líneas de Referencia|ITIMGLREF
    Crear Marcas
    Mover Marcas
    Borrar Marcas
    ~
    Enlazar Marcas a Puntos
    Editar Enlaces...
  ~
  Identificar Imagen...|!Lo hace el propio CAD.
  Georreferenciar Imagen...|ITIMGREF
  Reproyectar Imagen...
  Actualizar Georreferencia|ITIMGMUNDO
  Deformar Imagen...
  ~
  Ver Información EXIF...
>Utilidades
  Zoom a Escala...
  Elevación de Entidades...|~ITELEVSUP
  ~
  Dibujar Cruces...|~ITRETICULA
  Dibujar Peines...
  Rotular Marco...|~ITRETICULA
  Identificar Coordenadas...
  Numerar...
  Rotular Pendiente...|ITPENDIENTE
  Extraer Vertices de Polilinea...|~ITPUNCONV
  ~
  Acotar Polilíneas...
  Longitud Polilíneas...|ITLONGPOL
  Modificar Valores de Textos...
  >Hojas
    Dibujar Esquema...|ITHOJAS
    Dibujar Esquema a partir de Entidades...|~ITHOJAS
    Borrar Hojas...|ITHOJASBORRAR
    Numerar Esquema...|ITHOJASNUM
    ~
    Partir Dibujo|ITHOJASPARTIR
    Guardar Hojas|ITHOJASGUARDAR
    ~
    Crear Presentaciones en Espacio Papel|ITHOJASPRES
  ~
  Aislar Capas...|ITCAPASAISLAR
  Limpiar Capas...|ITCAPASLIMPIAR
  Renombrar Capas...|_RENAME
  ~
  Personalizar Menús...|!IM-Terra no usa los menús de el programa de referencia.
  Menú Tipo Cinta|!La cinta de IM-Terra está en su pestaña.
  Configuración...|!Los ajustes de IM-Terra están en el cuadro de cada orden.
  Transferir Licencia...|!IM-Terra no usa llave ni licencia.
  ~
  >Soporte
    Registro Usuario|!Es el soporte de el programa de referencia.
    Actualizaciones disponibles|ITACTUALIZAR
    ~
    Ayuda en Línea|!Es el soporte de el programa de referencia.
    Vídeos de Formación|!Es el soporte de el programa de referencia.
    Preguntas Frecuentes|!Es el soporte de el programa de referencia.
    ~
    Enviar Sugerencia|!Es el soporte de el programa de referencia.
    Informar de Error|!Es el soporte de el programa de referencia.
    Asistencia Remota...|!Es el soporte de el programa de referencia.
    ~
    Página Web|!Es el soporte de el programa de referencia.
>GIS
  Importar Datos GIS...
  ~
  Importar WMS/WMTS...
  Importar WFS...|~ITDATOSABIERTOS
  Importar WCS...
  ~
  Importar KML/KMZ...
  Importar GPX...
  Insertar GeoPDF...
  ~
  Centrar Google Earth...
  ~
  Exportar Datos GIS...
  Exportar a KML/KMZ...
  ~
  Google Street View...
>BIM
  Dibujar IFC ...
  ~
  Importar IFC ...
  Exportar IFC ...
  ~
  Definición de Conjuntos de Propiedades ...
  Asignación de Propiedades ...
  ~
  Clasificación de Objetos ...
  Base de Datos de Precios ...
  Base de Datos de ACV ...
  ~
  Crea Incidencia ...
  Gestión de Incidencias ...
  ~
  Importar de LandXML...
  Exportar a LandXML...
~
Visión...|~ITPUNVIS
~
Acerca de el programa de referencia...|ITAYUDA
";
    }
}
