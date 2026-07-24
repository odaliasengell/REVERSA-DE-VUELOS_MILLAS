# Guía de sustentación y pruebas

## Preparación

1. Inicia Docker Desktop.
2. En la raíz del proyecto ejecuta `aspire run`.
3. Abre el enlace **Panel** mostrado en la terminal.
4. Comprueba que todos los recursos estén en estado `Running` o `Healthy`.
5. Desde el dashboard abre las URL de `portal-reservas` y `panel-millas`.

No uses un puerto copiado de otra ejecución: Aspire puede asignar uno diferente cada vez.

## 1. Funcionamiento normal

1. En el Portal de Reservas pulsa **Elegir** en cualquier vuelo.
2. Usa, por ejemplo:
   - Nombre: `Ana Torres`
   - Correo: `ana@example.com`
   - Documento: `1300000001`
   - Clase: `Business`
   - Asiento: déjalo vacío para asignación automática
3. Pulsa **Confirmar y pagar**.
4. Verifica que aparece el código de reserva, disminuye un asiento y el evento termina como **Enviado**.
5. En el Panel de Millas consulta `ana@example.com`.
6. Verifica saldo, movimiento, ruta, reserva, clase, multiplicador y nivel VIP.

Resultado esperado: la reserva se confirma inmediatamente y las millas aparecen pocos segundos después.

## 2. Caída y recuperación del broker

Esta es la prueba principal de resiliencia.

1. En el dashboard de Aspire busca `servicebus`.
2. Detén únicamente ese recurso con el botón **Stop**.
3. Regresa al Portal y crea otra reserva.
4. Comprueba que la reserva fue confirmada aunque el broker está apagado.
5. En **Garantía de entrega**, verifica un evento **Pendiente**, con intentos y último error.
6. Consulta el Panel de Millas: todavía no debe aparecer el nuevo movimiento.
7. En Aspire vuelve a iniciar `servicebus`.
8. Espera unos segundos. El Worker reintentará automáticamente, sin botones ni intervención manual.
9. Comprueba que el evento cambia a **Enviado** y que el nuevo movimiento aparece en el Panel de Millas.

Evidencia clave: la reserva existe durante la caída, el mensaje queda en PostgreSQL y viaja solo cuando vuelve el broker.

## 3. Dead Letter Queue

1. Con el broker activo, pulsa **Generar evento inválido para DLQ** en el Portal.
2. Espera unos segundos.
3. En el Panel de Millas revisa **Dead Letter Queue**.

Resultado esperado: aparece un evento con motivo `DATOS_INVALIDOS`; las reservas válidas siguen procesándose normalmente.

## 4. Validaciones que conviene mostrar

- Intenta reservar dos veces el mismo asiento: la segunda solicitud debe rechazarse.
- Escribe un correo inválido: la API responde con validación y no crea la reserva.
- Selecciona clases distintas y compara millas/precio.
- Revisa que el inventario de asientos disminuya tras cada reserva.
- Ejecuta `dotnet test VuelosMillasResilientes.slnx` y muestra las 14 pruebas aprobadas.

## Explicación corta de la arquitectura

> La API de Vuelos confirma la reserva y guarda el evento en una tabla Outbox dentro de la misma transacción. Un Background Service lee los pendientes por fecha y los envía al broker. Si Azure Service Bus está detenido, el negocio no falla porque el evento permanece guardado. Cuando el broker regresa, el Worker lo publica automáticamente. La API de Fidelización valida el evento, evita duplicados con el EventoId, calcula las millas y actualiza al cliente. Los mensajes corruptos o inválidos se desvían a la DLQ para no bloquear la cola principal.

## Preguntas probables

**¿Por qué no se publica directamente desde el endpoint?**  
Porque guardar la reserva y publicar son dos sistemas diferentes. Si uno funciona y el otro falla, se puede perder el evento. El Outbox elimina esa ventana de pérdida.

**¿Cómo se mantiene el orden?**  
El Worker lee por `CreadoEn` y luego por `Id`, envía secuencialmente y detiene el lote si falla el primer pendiente.

**¿Cómo evitan sumar millas dos veces?**  
La API de Fidelización registra cada `EventoId` en `EventosProcesados`, que tiene índice único, dentro de la misma transacción que acredita las millas.

**¿Qué pasa con un mensaje inválido?**  
Se envía a la DLQ con un motivo y una descripción. El mensaje se retira de la cola principal y el consumidor continúa con los siguientes.

**¿Qué transacciones se usan?**  
Las operaciones críticas de ambas APIs usan aislamiento `Serializable`: reserva + Outbox en API 1, y saldo + movimiento + control de idempotencia en API 2.

**¿Qué persiste si reiniciamos?**  
PostgreSQL usa un volumen de Docker, por lo que reservas, Outbox, cuentas y movimientos sobreviven al reinicio del AppHost.

## Checklist final

- [ ] Todos los recursos Aspire están sanos.
- [ ] Reserva normal confirmada.
- [ ] Millas acreditadas y nivel visible.
- [ ] Reserva confirmada con broker detenido.
- [ ] Outbox pendiente visible.
- [ ] Reenvío automático después de reiniciar el broker.
- [ ] Evento inválido visible en DLQ.
- [ ] Pruebas automáticas aprobadas.
