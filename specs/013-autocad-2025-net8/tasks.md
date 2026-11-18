# Tareas — Spec 013 (esbozo; se afina tras aprobar spec y plan)

- [ ] T1. Objetivo `net8.0-windows` con las DLL de AutoCAD 2025. (RF-1) Hecho cuando: compila.
  - [ ] T1.1 Referencias (ObjectARX 2025 o paquete NuGet) y `Directory.Build.props`.
  - [ ] T1.2 Resolver diferencias de API según la guía de migración del SDK.
- [ ] T2. Dependencias de .NET Framework. (RF-2) Hecho cuando: el actualizador y la lectura de configuración funcionan en .NET 8.
  - [ ] T2.1 JSON (`System.Text.Json` o implementación propia).
  - [ ] T2.2 Compresión y `LibTiff.NET` (comprobar compatibilidad).
- [ ] T3. Paquete y carga. (RF-3, RF-4) Hecho cuando: `PackageContents.xml` con series de 2025 en adelante.
- [ ] T4. Pruebas con `accoreconsole` 2025. (RF-5) Hecho cuando: `ITPRUEBA` en verde.
- [ ] T5. Verificación en pantalla (cinta y diálogos). (RF-6) Hecho cuando: registro en `specs/000`.
