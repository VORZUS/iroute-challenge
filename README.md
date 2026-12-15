<div align="center">

# iRoute Challenge
**De un CSV a un historial de transacciones que se puede revisar y corregir.**

Proyecto de Johnny Navarrete · Hackathon de Desarrollo UPS 2026 · Guayaquil, Ecuador

`ASP.NET Core 8` · `Next.js 16` · `TypeScript` · `MySQL`

</div>

## El reto

Procesar por lotes transacciones bancarias desde CSV, mostrar cuáles se aceptaron o rechazaron y permitir corregir el monto de una transacción rechazada sin volver a importar todo el archivo.

Este repositorio conserva mi trabajo del [Hackathon de Desarrollo UPS 2026](https://www.ups.edu.ec/es/noticias?articleId=3826349&byid=), cuyo desafío fue presentado por iRoute Solutions. Es una copia de portafolio, no el repositorio oficial del evento ni un sistema bancario en producción. Incluye mejoras posteriores para la demostración local.

## Qué puedes ver

1. **Importación:** selecciona un CSV local y procesa el lote.
2. **Historial:** consulta cada carga y sus totales.
3. **Revisión:** filtra los registros por estado o cuenta y consulta el motivo de rechazo.
4. **Reproceso:** corrige el monto y comprueba cómo cambia el resultado del lote.

```text
CSV local → API .NET (validación y reproceso) → MySQL
                    ↕
            Next.js (historial y detalle)
```

## Capturas de la demo

Interfaz del repositorio compilada con `npm run build` y ejecutada localmente. Las dos pantallas muestran datos ficticios servidos por una API simulada; estas capturas no prueban el procesamiento del CSV ni la persistencia en MySQL.

![Bandeja de archivos con un CSV ficticio disponible](./docs/capturas/iroute-inicio.png)

![Historial con el resumen de un lote ficticio](./docs/capturas/iroute-historial.png)

## Probarlo localmente

Necesitas .NET SDK 8, Node.js 20+ y MySQL 8. La [guía técnica](./iroute-challenge/README.md) explica la configuración y las migraciones. Para reproducir la demo, coloca **un CSV ficticio propio** en `iroute-challenge/input/`. No se incluyen archivos del torneo ni registros bancarios.

| Carpeta | Contenido |
| --- | --- |
| [backend](./iroute-challenge/backend/) | API, reglas de validación, migraciones y pruebas xUnit |
| [frontend](./iroute-challenge/frontend/iroute-web/) | Importación, historial y corrección de transacciones |
| [database](./iroute-challenge/database/) | Esquema inicial de MySQL |
| [tools](./iroute-challenge/tools/) | Herramientas de reinicio para demos locales |

**Estado:** prototipo de hackathon, pensado para demostraciones locales. No conecta con bancos ni procesa dinero real.
