# Sugerencias de respuesta con IA

Con ChatLite podés pedirle a una inteligencia artificial que te proponga respuestas para cualquier chat. Te ahorra tiempo cuando tenés muchas consultas parecidas, cuando no sabés bien cómo responder algo o cuando querés contestar rápido y bien.

**Vos siempre tenés el control:** la IA propone, vos elegís, revisás y enviás. ChatLite nunca manda un mensaje por su cuenta.

---

## Cómo funciona

1. Abrís un chat en ChatLite.
2. Tocás el destello **✦** de la barra de la izquierda.
3. A la derecha aparecen **tres respuestas distintas**: una breve, una más completa y otra con otro enfoque.
4. Tocás la que más te guste y queda escrita en el chat.
5. La revisás, la cambiás si querés, y apretás **Enter** para enviarla.

¿Ninguna te convence? Tocá **"Otras sugerencias"**.

Cada chat guarda sus sugerencias mientras ChatLite esté abierto: si te vas a otro chat y volvés, siguen ahí, sin volver a pagarlas.

---

## Activarlas en 5 minutos

Las sugerencias usan **Claude**, la IA de Anthropic, con **tu propia cuenta**. Así nadie más ve tus chats y pagás solo lo que usás.

### 1. Creá tu cuenta en Anthropic
Entrá a **[console.anthropic.com](https://console.anthropic.com)** y registrate con tu correo.

> La suscripción Claude Pro **no sirve** para esto: es para usar Claude en su página. Para apps como ChatLite hace falta crédito de API, que se carga aparte.

### 2. Cargá crédito
En la consola, entrá a la sección de facturación (*Billing*) y cargá crédito. **Con 5 dólares alcanza para empezar** (mirá los costos más abajo).

### 3. Poné un límite de gasto *(muy recomendado)*
En la misma consola, configurá un **límite de gasto mensual**, por ejemplo de 5 dólares. Así nunca te pueden cobrar más de eso, pase lo que pase.

### 4. Creá una clave
En la sección de claves (*API Keys*), tocá **Create Key**, ponele un nombre (por ejemplo "ChatLite") y **copiala**. Es un texto largo que empieza con `sk-ant-`.

> Tratá esa clave como una contraseña: no la compartas ni la publiques.

### 5. Pegala en ChatLite
Clic derecho en el ícono de ChatLite en la bandeja del sistema → **Configurar IA…** → pegá la clave → **Probar y guardar**.

ChatLite verifica que la clave funcione (esa prueba no gasta crédito) y listo. 🎉

---

## Dale personalidad a cada cuenta

Para que las sugerencias suenen como vos, contale a la IA cómo responder en cada cuenta:

**Clic derecho sobre la cuenta → "Instrucciones para la IA…"**

Ejemplos:

> *Somos Tienda Aurora, vendemos ropa de mujer. Respondé con tono amable y cercano, tuteando. Horario: lunes a sábado de 10 a 19. Hacemos envíos a todo el país por correo (3 a 5 días hábiles). Aceptamos transferencia y tarjeta en 3 cuotas sin interés.*

> *Es mi WhatsApp personal. Respondé informal, corto y con buena onda.*

La IA **no inventa** precios, horarios ni datos que no estén en el chat o en tus instrucciones. Si le falta información, te va a sugerir preguntar o una respuesta que no comprometa nada.

---

## ¿Cuánto cuesta?

ChatLite usa **Claude Haiku**, el modelo más rápido y económico de Anthropic, ideal para mensajes cortos.

| Uso | Sugerencias por mes | Costo aproximado por mes |
|---|---|---|
| Liviano (20 por día) | ~600 | ~0,30 dólares |
| Normal (50 por día) | ~1.500 | ~0,75 dólares |
| Intenso (100 por día) | ~3.000 | ~1,50 dólares |

Son estimaciones: cada sugerencia cuesta aproximadamente **medio milésimo de dólar**. Si tus instrucciones son muy largas, puede costar un poco más. En la consola de Anthropic ves lo que gastaste día por día.

**Tu computadora no trabaja más por usar la IA:** las respuestas se generan en los servidores de Anthropic. ChatLite solo envía el pedido y muestra el resultado.

---

## Privacidad

- **Solo cuando vos lo pedís.** ChatLite no lee ni envía nada hasta que tocás el destello ✦ o "Sugerir para este chat".
- **Solo el chat abierto.** Se envían los últimos mensajes de texto de ese chat (hasta 25), su nombre y tus instrucciones para esa cuenta. Las fotos, audios y videos no se envían.
- **Directo a Anthropic.** No pasa por ningún servidor de ChatLite (no tenemos servidores). Anthropic no usa los datos de su API para entrenar sus modelos por defecto.
- **Tu clave queda protegida.** Se guarda cifrada en tu computadora y solo la puede leer tu usuario de Windows. Nunca viaja dentro del instalador, así que podés compartir ChatLite sin compartir tu clave.
- **Las sugerencias no se guardan en el disco.** Se borran al cerrar ChatLite.

Tené en cuenta que los mensajes de tus contactos también se envían a Anthropic cuando pedís una sugerencia en su chat.

---

## Si algo no anda

| Mensaje | Qué hacer |
|---|---|
| *La clave no es válida* | Copiala de nuevo desde la consola, completa, sin espacios. |
| *Tu cuenta de Anthropic no tiene crédito* | Cargá crédito en la consola. |
| *Demasiados pedidos seguidos* | Esperá unos segundos y probá de nuevo. |
| *Abrí un chat en WhatsApp…* | Seleccioná un chat antes de tocar el destello. |
| *No encontré mensajes de texto en este chat* | El chat solo tiene fotos, audios o stickers. |
| *No pude pegarla sola, pero quedó copiada* | Hacé clic en la caja de mensaje y pegá con **Ctrl+V**. |
| *Cambiaste de chat…* | Las sugerencias eran para otro chat: pedí nuevas para este. |

¿Sigue sin funcionar? [Abrí un issue](https://github.com/joniamse/ChatLite/issues) contándonos qué pasó (sin incluir tu clave ni tus mensajes).
