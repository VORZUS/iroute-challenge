# Reiniciar demo iRoute

Este acceso local conserva `input\transactions_31072026.csv` y elimina únicamente su procesamiento registrado y sus transacciones asociadas, mediante `tools\iRouteMaintenance`. No agrega rutas, pantallas ni operaciones a la API.

## Requisitos

- Estar en la raíz del proyecto o ejecutar el script por ruta.
- Tener el backend disponible en `http://localhost:5000`; el script verifica `GET /files` y `GET /files/available` al final.
- Tener el CSV oficial en `input\transactions_31072026.csv`.
- No tener procesamientos de otros archivos: el script se detiene para protegerlos.

## Simulación segura

No elimina registros ni archivos:

```powershell
.\tools\reset-demo.ps1 -DryRunOnly
```

Comprueba que la herramienta encuentra un único procesamiento, que hay exactamente 9.960 transacciones relacionadas, que el CSV existe y que MySQL, Git y el hash del CSV no cambian durante la simulación.

## Reinicio real

```powershell
.\tools\reset-demo.ps1
```

El script exige escribir `CONFIRMAR transactions_31072026.csv` y, a continuación, la herramienta solicita la misma confirmación de forma independiente. La segunda barrera evita eliminaciones accidentales. El CSV físico nunca se elimina.

## Acceso directo de Windows

1. En el Explorador, abre la carpeta `tools` del proyecto.
2. Haz clic derecho en `Reiniciar-demo-iRoute.cmd` y selecciona **Mostrar más opciones > Enviar a > Escritorio (crear acceso directo)**.
3. Renombra el acceso directo como **Reiniciar demo iRoute**.
4. Si lo deseas, asigna manualmente un icono de engranaje o papelera desde las propiedades del acceso directo.

El lanzador abre PowerShell y conserva la ventana visible para revisar las comprobaciones y mensajes de seguridad.
