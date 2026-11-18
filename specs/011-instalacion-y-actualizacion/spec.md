# Spec 011 — Instalación y actualización (Fase G)

**Estado:** Hecha (retroactiva); 4 tareas abiertas · **Fase:** G · **Depende de:** — · **Estimación:** 2-3 días (abierto)

## Contexto y objetivo
Que los compañeros de gabinete instalen IM-Terra sin ayuda y reciban las versiones nuevas mientras se sigue desarrollando. Detalle operativo en `docs/DESPLIEGUE.md`.

## Usuarios / actores
Compañeros de gabinete (instalan y actualizan); desarrolladores (publican).

## Historias de usuario
- H1: Como compañero quiero instalar con doble clic, sin ser administrador.
- H2: Como compañero quiero que me avise de una versión nueva al abrir el CAD y poder instalarla.
- H3: Como desarrollador quiero publicar una versión con un comando.

## Requisitos funcionales
- RF-1: CUANDO se ejecute `Instalar IM-Terra.cmd`, EL SISTEMA copiará `IMTerra.bundle` al perfil del usuario, retirará los paquetes de nombres anteriores y conservará la configuración.
- RF-2: CUANDO se cargue el complemento, EL SISTEMA consultará en segundo plano el origen de versiones (carpeta o GitHub) con un máximo de 6 s de espera, sin retrasar el arranque.
- RF-3: SI hay una versión mayor que la instalada y no omitida, ENTONCES EL SISTEMA mostrará sus notas y ofrecerá Instalar ahora, Más tarde u Omitir esta versión.
- RF-4: CUANDO se acepte, EL SISTEMA descargará el paquete, verificará su huella SHA-256 si la hay, rechazará rutas fuera del paquete y sustituirá los ficheros, renombrando a `.old` los cargados por el CAD.
- RF-5: SI el origen no es accesible, ENTONCES EL SISTEMA no mostrará nada.
- RF-6: CUANDO se publique con `empaquetar.ps1 -Publicar`, EL SISTEMA copiará el zip y, el último, `latest.json`, y se negará a publicar sobre una versión mayor.
- RF-7: EL SISTEMA ofrecerá `ITACTUALIZAR` para comprobar y instalar a demanda y para editar las opciones.

## Requisitos no funcionales
Sin permisos de administrador; funciona con el CAD abierto (la versión nueva se carga al reiniciar).

## Casos límite
Paquete instalado para todos los usuarios (sin permiso de escritura); carga desde `bin\Release` (comprobación desactivada); dos CAD abiertos.

## Fuera de alcance
Instalación silenciosa para toda la empresa (GPO/Intune); firma de código.

## Criterios de finalización
`CoreTests` del actualizador en verde (versiones, índices, descarga, instalación con `.dll` cargado, zip con `../`); aviso visto en pantalla (spec 000, T4).

## Dudas abiertas
- [NECESITA ACLARACIÓN: ruta de la carpeta de red de versiones y/o organización y repositorio de GitHub.]
- [NECESITA ACLARACIÓN: ¿el origen de GitHub será público o privado (token por puesto)?]
