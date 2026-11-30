# POS Gym — Backend (nombre provisional)

API de cobros, membresías y caja por turno para gimnasios y estudios. Multi-gimnasio desde el inicio.
El frontend está en el proyecto hermano [`../PosGym-Frontend`](../PosGym-Frontend). Clienta fundadora: TRX Laura Gonzales
(análisis y decisiones en la bóveda de Obsidian `../TRX-LauraGonzales/docs/00 Inicio.md`).

| Capa | Tecnología |
|---|---|
| API | C# · .NET 10 · ASP.NET Core (controllers) · EF Core 10 · Clean Architecture + SOLID |
| Base de datos | PostgreSQL 17 (base `posgym_dev`, esquema `posgym`, nombres en snake_case) |
| Auth | JWT (12 h) · BCrypt · roles por gimnasio con permisos fijos (se leen en cada pedido) |
| Excel | ExcelDataReader (lee .xlsx, .xls y .csv para importar alumnos) |

```
PosGym-Backend/
├── PosGym.slnx
├── src/
│   ├── PosGym.Domain          Entidades con sus reglas (Alumno, Membresia, Plan, Horario, Disciplina, Cobro, TurnoCaja,
│   │                          EgresoCaja, Rol…). Sin dependencias.
│   ├── PosGym.Application     Casos de uso + interfaces (IAppDbContext, ISesionActual, IFechaLocal, ILectorPlanillas…). DTOs.
│   ├── PosGym.Infrastructure  EF Core/Postgres, filtro por gimnasio, JWT, BCrypt, hora de Bolivia, lector de Excel, datos demo.
│   └── PosGym.Api             Controladores delgados, sesión y permisos desde el token, manejo de errores.
├── tests/PosGym.UnitTests     Pruebas del dominio (xUnit).
└── scripts/prueba_api.py      Prueba de punta a punta contra la API corriendo.
```

## Arrancar en desarrollo

```powershell
# 1. Postgres portable (no arranca solo con Windows)
C:\Users\Sebas\postgres\17\bin\pg_ctl.exe -D C:\Users\Sebas\postgres\data -l C:\Users\Sebas\postgres\server.log start

# 2. API → http://localhost:5180  (migra la base y carga los datos demo la primera vez; docs en /scalar/v1)
dotnet run --project src/PosGym.Api
```

Secretos de desarrollo (ya configurados en esta PC con `dotnet user-secrets`, nunca en appsettings):

```powershell
dotnet user-secrets set "ConnectionStrings:PosGymDb" "Host=localhost;Port=5432;Database=posgym_dev;Username=postgres;Password=..." --project src/PosGym.Api
dotnet user-secrets set "Jwt:SecretKey" "<mínimo 32 caracteres>" --project src/PosGym.Api
```

### Usuarios demo (solo desarrollo)

Contraseña de prueba: la de `DatosDemo:Contrasena` en `src/PosGym.Api/appsettings.Development.json`.

| Email | Rol | Ve |
|---|---|---|
| `laura@posgym.test` | Administración | Todo el gimnasio (incluye Catálogo, Ventas, Ajustes e importar) |
| `caja@posgym.test` | Caja | Inicio, Cobrar, Alumnos, Caja y egresos, solo en la sucursal **Principal** |
| `caja2@posgym.test` | Caja | Lo mismo, solo en la sucursal **Equipetrol** |
| `super@posgym.test` | Superadmin | Panel de gimnasios (alta, suspender) |

Con `DatosDemo:ConHistorial = true` (activo en desarrollo) una base nueva se carga con ~2 meses de historia: 45 alumnos,
disciplinas con los horarios y precios reales de los afiches de TRX Laura Gonzales, ~370 cobros en ~120 turnos cerrados,
gastos y retiros de caja, descuentos, facturas pendientes y stock bajo. Lo arma `GeneradorHistorial` con las reglas del
dominio y una semilla fija. La caja queda cerrada para mostrar el flujo "abrir caja → cobrar → cerrar".

### Volver a la base limpia (por ejemplo antes de una demo)

Detener la API y:

```powershell
$env:PGPASSWORD = (Get-Content C:\Users\Sebas\postgres\password.txt -Raw).Trim()
C:\Users\Sebas\postgres\17\bin\psql.exe -h localhost -U postgres -c "DROP DATABASE IF EXISTS posgym_dev WITH (FORCE);" -c "CREATE DATABASE posgym_dev;"
```

## Pruebas

```powershell
dotnet test tests/PosGym.UnitTests      # reglas del dominio
python -I scripts/prueba_api.py         # punta a punta (API corriendo; deja datos de prueba en la base)
```

## Decisiones de diseño

- **Multi-gimnasio:** toda entidad de negocio implementa `IPerteneceAGimnasio`. `AppDbContext` aplica un filtro global por el
  `GimnasioId` del token y lo completa solo al insertar. Lo único que cruza gimnasios es `IConsultasPlataforma` (superadmin).
- **Sucursales:** un gimnasio tiene una o varias (`Sucursal`). Son **de la sucursal** (`IPerteneceASucursal`): disciplinas,
  planes, productos con su stock, turnos de caja, cobros y egresos; las **alumnas son del gimnasio** y se comparten. El
  `AppDbContext` suma un segundo filtro global, con nombre (`FiltrosDeDatos.Sucursal`), por la sucursal de la sesión y
  completa `SucursalId` al insertar; los casos de uso que necesitan salir de una sola sucursal (ficha de la alumna, vigencia al
  anular un cobro, nombres de disciplinas) lo saltan a propósito con `IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales)`.
  La web manda la cabecera `X-Sucursal` (id, o `todas`); se valida contra las sucursales vigentes del usuario **en cada
  pedido** (rol Administración: todas; otros: las de `usuarios_sucursales`). `todas` es solo lectura: todo lo que escribe
  exige una sucursal (`ISesionActual.ExigirSucursal`). Una caja abierta por sucursal (índice único parcial) y talonario
  de tickets por sucursal (`sucursales.ultimo_numero_cobro`).
- **Roles y permisos:** cada gimnasio arma sus roles con permisos fijos (`Permisos.cs`); "Administración" tiene todo y no se
  edita. Los permisos se leen del rol en cada pedido (un cambio aplica al instante).
- **Disciplinas y horarios:** cada plan tiene sus horarios; dentro de una disciplina las clases no se cruzan (configurable).
  Una vigencia por disciplina (`Membresia`).
- **Reglas en el dominio:** vigencia (`Plan.CalcularFin`, `Alumno.AplicarMembresia`), totales y pagos (`Cobro.Crear`),
  cierre de caja con egresos (`TurnoCaja.Cerrar`), stock, anulaciones.
- **Concurrencia:** número de cobro con `UPDATE … RETURNING`; una sola caja abierta por gimnasio (índice único parcial);
  cobro, egreso y cierre bloquean la fila del turno (`FOR UPDATE`); `xmin` como token de concurrencia en productos.
- **Fechas:** "hoy" es el día en Bolivia (`America/La_Paz`), no el día UTC.
- **Facturación (fase 2):** el modelo ya guarda NIT/razón social; mientras tanto, Ventas → Facturas pendientes.

## Pendiente

- Refresh token y límite de intentos de login.
- Devoluciones de cobros de turnos ya cerrados.
- Facturación SIAT, recordatorios por WhatsApp (fase 2). Despliegue en la nube.
