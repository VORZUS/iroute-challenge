# iRoute Demo Control

Aplicación WPF local para dejar iRoute preparada antes de una demostración. No añade endpoints, no forma parte del sitio web y conserva el CSV físico `input\transactions_31072026.csv`.

## Compilar y publicar

Desde la raíz del proyecto:

```powershell
dotnet publish .\tools\iRouteDemoControl\iRouteDemoControl.csproj -c Release -r win-x64 --self-contained false -o .\tools\iRouteDemoControl\publish
```

La carpeta `publish` es local e ignorada por Git.

## Abrir

Haz doble clic en `tools\Abrir-iRoute-Demo-Control.cmd`. El lanzador abre directamente la aplicación gráfica; no requiere escribir comandos durante el uso normal.

La ventana verifica el estado al abrir. Si detecta el procesamiento esperado, el botón **⚙ Preparar nueva demostración** abre una confirmación gráfica. La casilla de reconocimiento es obligatoria y la operación se cancela si existen datos inesperados.

## Acceso directo en el escritorio

1. Haz clic derecho en `tools\Abrir-iRoute-Demo-Control.cmd`.
2. Selecciona **Mostrar más opciones > Enviar a > Escritorio (crear acceso directo)**.
3. Renombra el acceso directo como **Preparar demo iRoute**.

Puedes cambiar manualmente el icono desde las propiedades del acceso directo. La aplicación no descarga ni incluye iconos externos.
