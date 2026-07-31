# iRoute Challenge

Aplicación full stack para procesar un CSV de transacciones, revisar el historial de carga, explorar el detalle por archivo y reprocesar transacciones rechazadas corrigiendo el monto desde el frontend.

## Arquitectura

- `backend/iRouteApi`: API ASP.NET Core con MySQL, EF Core y Swagger.
- `frontend/iroute-web`: frontend Next.js 16 con App Router, TypeScript y Tailwind CSS.
- `input/`: carpeta con el CSV de entrada que el backend procesa.
- `database/`: archivos de soporte de base de datos y migración inicial.

El frontend consume directamente el backend mediante `http://localhost:5000`.

## Tecnologías

- ASP.NET Core 8
- Entity Framework Core
- MySQL
- Next.js 16
- React 19
- TypeScript
- Tailwind CSS
- xUnit para pruebas

## Requisitos

- .NET SDK 8
- Node.js 20 o superior
- MySQL 8
- Acceso al archivo CSV de entrada incluido en `input/`

## Instalación

1. Clona o abre el proyecto.
2. Verifica que MySQL esté corriendo.
3. Configura la conexión del backend copiando `backend/iRouteApi/appsettings.example.json` a `backend/iRouteApi/appsettings.json` si necesitas un archivo local limpio.
4. Configura el frontend copiando `frontend/iroute-web/.env.local.example` a `frontend/iroute-web/.env.local` si no existe ya.

## Configuración de MySQL

El backend espera una base llamada `iRouteDb`.

La cadena de conexión vive en `backend/iRouteApi/appsettings.json` o en el ejemplo `backend/iRouteApi/appsettings.example.json`:

```json
"DefaultConnection": "Server=localhost;Database=iRouteDb;User=root;Password=REPLACE_WITH_MYSQL_PASSWORD;"
```

Si usas otro usuario, servidor o puerto, ajusta esa cadena antes de iniciar el backend.

## Migraciones

Desde `backend/iRouteApi`:

```bash
dotnet ef database update
```

Si la base está vacía, este comando crea el esquema necesario.

## Ejecución del backend

Desde `backend/iRouteApi`:

```bash
dotnet run --urls "http://localhost:5000"
```

## Ejecución del frontend

Desde `frontend/iroute-web`:

```bash
npm run dev
```

El frontend queda disponible en `http://localhost:3000`.

## Endpoints

Backend:

- `GET /files/available`
- `POST /files/process`
- `GET /files`
- `GET /files/{id}`
- `POST /transactions/{id}`

Frontend:

- `/` Archivos disponibles
- `/historial` Historial
- `/files/[id]` Detalle del archivo

## Validaciones

El backend valida:

- nombre de archivo válido
- existencia del CSV
- extensiones `.csv`
- monto no negativo al reprocesar
- cuenta de 10 dígitos
- monto numérico
- fecha con formato `dd/MM/yyyy`
- duplicados

El frontend muestra:

- tablas y tarjetas en español
- filtros por estado
- búsqueda por cuenta
- paginación
- modal de corrección de monto
- contadores actualizados tras reproceso

## Pruebas

Backend:

- 26 pruebas automatizadas

Frontend:

- `npm run build`

## Flujo de demostración

1. Inicia el backend en `http://localhost:5000`.
2. Inicia el frontend en `http://localhost:3000`.
3. Abre `/` y verifica los archivos disponibles.
4. Procesa el CSV desde la pantalla principal.
5. Entra a `/historial` y confirma que el archivo quedó registrado.
6. Abre `/files/1` para revisar totales, tabla y filtros.
7. Filtra por `REJECTED`.
8. Usa `Corregir monto` sobre una transacción rechazada y guarda un nuevo valor.
9. Confirma que la fila se actualiza y que cambian los contadores del archivo.

## Cómo dejar la base limpia para repetir la demo

No se automatiza aquí para evitar borrar datos sin decisión explícita. Para repetir la demostración con una base limpia:

1. Detén backend y frontend.
2. Vacía o recrea la base `iRouteDb` en MySQL.
3. Vuelve a aplicar migraciones con `dotnet ef database update` desde `backend/iRouteApi`.
4. Verifica que `input/` siga conteniendo el CSV de demostración.
5. Arranca backend y frontend de nuevo.
6. Procesa el CSV desde `/`.

Si prefieres no recrear la base, también puedes limpiar solo las tablas de dominio y volver a correr las migraciones o el flujo de carga, pero eso depende de tu entorno de MySQL y de cómo administres las credenciales.
