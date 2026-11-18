# Constitución — IM-Terra

Principios innegociables. Toda spec, plan y tarea debe cumplirlos.

1. **La spec manda**: ningún comportamiento se implementa si no está en la spec activa. Si falta una decisión, se detiene el trabajo y se pregunta.
2. **Núcleo sin CAD**: `Core` no referencia ninguna API de CAD. Todo lo que pueda calcularse sin CAD vive ahí y se prueba con `CoreTests`.
3. **Un código, varias plataformas**: una sola fuente para AutoCAD, ZWCAD y BricsCAD. Las diferencias de API viven únicamente en la capa de compatibilidad (`docs/plataformas.md`), nunca en la lógica.
4. **Tests como puerta**: una tarea no está hecha hasta que compila, `CoreTests` pasa y, si toca CAD, la prueba sin interfaz correspondiente pasa. Prohibido avanzar con tests en rojo.
5. **No romper dibujos existentes**: los identificadores heredados (`INGEMISUR_TCP`, `ITCP_*`, grupo `ITCP`) y la lectura de la configuración antigua se conservan.
6. **Baja fricción**: las funciones de uso diario se resuelven con un clic y sin diálogo en cada ejecución; las opciones se recuerdan. Mensajes en castellano.
7. **Datos y derechos**: no se suben dibujos reales, manuales ni material de terceros; ningún secreto en el repositorio.
8. **Publicar con garantías**: una versión sólo se publica con la constitución cumplida y `<Version>` subida; instalar en un equipo ajeno requiere permiso expreso.
