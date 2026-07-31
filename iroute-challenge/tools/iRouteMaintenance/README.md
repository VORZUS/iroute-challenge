# iRouteMaintenance

Herramienta local de consola para inspeccionar y reiniciar de manera controlada un único procesamiento del flujo oficial basado en `input`.

No expone endpoints, no aparece en Swagger y no elimina archivos CSV físicos. Lee la configuración local ignorada del backend sin imprimirla.

Ejecutar desde la raíz del proyecto:

```powershell
dotnet run --project tools/iRouteMaintenance -- list
dotnet run --project tools/iRouteMaintenance -- reset-file --file transactions_31072026.csv
dotnet run --project tools/iRouteMaintenance -- reset-file --file transactions_31072026.csv --execute
```

El segundo comando es una simulación: no modifica MySQL. La ejecución real solicita escribir exactamente `CONFIRMAR transactions_31072026.csv`, verifica el archivo físico dentro de `input`, usa una transacción y elimina solamente el procesamiento cuyo nombre coincida de forma exacta junto con sus transacciones relacionadas. No admite comodines, nombres parciales ni un reinicio global.
