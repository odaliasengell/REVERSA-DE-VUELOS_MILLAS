# AeroAndes — Reservas de vuelos y programa de millas

Aplicación distribuida del **Escenario C**. Una reserva confirmada genera millas de viajero frecuente sin acoplar la disponibilidad del portal al sistema de fidelización.

## Arquitectura

```mermaid
flowchart LR
    C1[Portal de Reservas] --> A1[API Gestión de Vuelos]
    A1 -->|misma transacción| DB1[(vuelosdb)]
    DB1 --> O[Outbox / Mensajes Pendientes]
    O --> W[Worker de reintentos]
    W --> SB[Azure Service Bus]
    SB --> A2[API Fidelización]
    A2 --> DB2[(fidelizaciondb)]
    DB2 --> C2[Panel de Usuario Frecuente]
    A2 -->|evento inválido| DLQ[Dead Letter Queue]
```

La reserva y su evento se guardan juntos en PostgreSQL con aislamiento `Serializable`. El Worker publica los eventos pendientes en orden cronológico. Si el broker está caído, la reserva sigue confirmada y el mensaje permanece en Outbox. El consumidor valida, procesa de forma idempotente y envía eventos defectuosos a la DLQ.

## Componentes

| Recurso Aspire | Responsabilidad |
|---|---|
| `portal-reservas` | Buscar vuelos, reservar, consultar reservas y observar el Outbox |
| `api-vuelos` | Inventario de asientos, reservas y evento `ReservaConfirmada` |
| `panel-millas` | Consultar saldo, nivel VIP, movimientos y DLQ |
| `api-fidelizacion` | Calcular y persistir millas; validar e ignorar duplicados |
| `servicebus` | Cola `reservas-confirmadas` y su DLQ |
| `postgres` | Bases `vuelosdb` y `fidelizaciondb` |
| `pgadmin` | Inspección opcional de las bases de datos |

## Ejecución

Requisitos: Docker Desktop activo, .NET SDK 10 y Aspire CLI.

```powershell
aspire run
```

Abre el enlace **Panel** que imprime la terminal. Desde `Resources`, abre `portal-reservas` y `panel-millas` mediante sus URL. Los puertos se asignan dinámicamente.

## Pruebas automáticas

```powershell
dotnet build VuelosMillasResilientes.slnx
dotnet test VuelosMillasResilientes.slnx --no-build
```

Las pruebas cubren cálculo de millas por clase, niveles VIP, validación de eventos y asignación/validación de asientos.


## Reglas principales

- Economy: distancia × 1,00.
- Business: distancia × 1,50.
- First: distancia × 2,00.
- Bronze: 0; Silver: 5.000; Gold: 15.000; Platinum: 30.000 millas históricas.
- Un asiento no puede reservarse dos veces en el mismo vuelo.
- Cada `EventoId` se procesa una sola vez.
- JSON corrupto usa motivo DLQ `JSON_CORRUPTO`.
- Datos de negocio inválidos usan motivo DLQ `DATOS_INVALIDOS`.

## Estructura

```text
apphost.cs
src/
  ApiVuelos/
  ApiFidelizacion/
  PortalReservas/
  PanelMillas/
  VuelosMillasResilientes.Contracts/
  VuelosMillasResilientes.ServiceDefaults/
tests/VuelosMillasResilientes.Tests/
docs/GUIA-SUSTENTACION.md
```
