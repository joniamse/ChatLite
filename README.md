<p align="center">
  <img src="docs/img/icono.png" width="96" alt="ChatLite">
</p>

<h1 align="center">ChatLite</h1>

<p align="center">
  <b>Todas tus cuentas de WhatsApp en una sola ventana. Rápida, liviana y con sugerencias de respuesta con IA.</b>
</p>

<p align="center">
  <a href="https://github.com/joniamse/ChatLite/releases/latest"><b>⬇ Descargar para Windows</b></a>
  ·
  <a href="#preguntas-frecuentes">Preguntas frecuentes</a>
  ·
  <a href="docs/sugerencias-ia.md">Sugerencias con IA</a>
</p>

<p align="center">
  <img src="docs/img/captura-principal.png" alt="ChatLite con tres cuentas y el panel de sugerencias" width="900">
  <br><sub>Imagen ilustrativa con datos de ejemplo.</sub>
</p>

---

## ¿Por qué ChatLite?

¿Usás WhatsApp en la computadora y se pone lento, se traba o se come la memoria? ¿Tenés más de un número —el personal, el del negocio, el del trabajo— y vivís cerrando sesión y escaneando códigos QR?

**ChatLite resuelve eso.** Es una app para Windows que abre tus cuentas de WhatsApp juntas, una al lado de la otra, sin pesar como un navegador entero.

### ⚡ Rápida y liviana
- **No usa la placa de video**, que es lo que hace que otras apps se tilden.
- **Las cuentas que no estás mirando descansan**: siguen conectadas y te avisan de cada mensaje, pero casi no consumen.
- **Al minimizarla o cerrarla, todo se pone en modo ahorro** y queda tranquila en la bandeja del sistema.
- **Te muestra cuánto consume** (CPU y memoria), abajo a la izquierda. Sin trampas.

### 👥 Varias cuentas, una sola ventana
- **Agregá todas las cuentas que quieras** con el botón **+**. Cada una con su nombre y su color.
- **Pasá de una a otra con un clic**, sin cerrar sesión.
- **Un contador por cuenta** te muestra cuántos mensajes sin leer tenés en cada una.
- **Escaneás el QR una sola vez** por cuenta: la sesión queda guardada.

### 🔔 Nunca te perdés un mensaje
- **Notificaciones de Windows** que te dicen de qué cuenta es cada mensaje. Si tocás la notificación, se abre ese chat.
- **Botón para silenciar** todo, y ChatLite lo recuerda aunque cierres la app o reinicies la PC.
- **Opción de iniciar con Windows**, directo en la bandeja.

### ✨ Sugerencias de respuesta con IA *(opcional)*
¿No sabés cómo contestar o querés responder más rápido? Tocá el destello ✦ y ChatLite te propone **tres respuestas** pensadas para esa conversación.
- **Vos elegís**: tocás la que te gusta y queda escrita en el chat.
- **Nada se envía solo**: la revisás, la cambiás si querés, y la mandás vos.
- **Le podés explicar cómo responder en cada cuenta**: "somos una tienda de ropa, respondé formal, estos son los horarios…".
- **Cada chat guarda sus sugerencias** mientras la app está abierta.
- **Funciona con tu propia cuenta de Claude** (de Anthropic). Cuesta centavos de dólar por mes. [Cómo activarlas →](docs/sugerencias-ia.md)

### 🔗 Abre los links de WhatsApp
¿Tocás un link de "Escribinos por WhatsApp" en una página, o tu sistema te arma links para recordar turnos o enviar presupuestos? ChatLite abre ese chat directamente, **con el mensaje ya escrito**, en la cuenta que elijas. Vos lo revisás y lo enviás.

### 🌙 Se ve como tu WhatsApp
Modo oscuro o claro: ChatLite copia automáticamente el tema que uses en WhatsApp.

### 🔄 Se mantiene al día sola
ChatLite te avisa cuando hay una versión nueva y la instala con un clic, **sin perder tus cuentas**.

---

## Instalación

1. **Descargá** el archivo `ChatLite-Setup-x.x.x.exe` desde la [página de descargas](https://github.com/joniamse/ChatLite/releases/latest).
2. **Abrilo** y seguí los pasos. No hace falta ser administrador.
3. **Escaneá el código QR** con tu teléfono: en WhatsApp, entrá a *Dispositivos vinculados* → *Vincular un dispositivo*.
4. ¿Tenés otra cuenta? Tocá **+**, ponele un nombre y escaneá su QR.

> **¿Windows te muestra un aviso azul que dice "Windows protegió su PC"?**
> Es normal en programas nuevos que todavía no tienen firma digital paga. Tocá **"Más información"** y después **"Ejecutar de todas formas"**. ChatLite es de código abierto: todo lo que hace está a la vista en este repositorio.

**Requisitos:** Windows 10 (versión 1809 o posterior) u 11, de 64 bits. Nada más: el instalador trae todo lo necesario.

---

## Cómo se usa

| Para… | Hacé esto |
|---|---|
| Agregar una cuenta | Tocá **+** en la barra de la izquierda |
| Cambiar de cuenta | Tocá su círculo |
| Renombrar, cambiar el color o quitar una cuenta | Clic derecho sobre su círculo |
| Pedir sugerencias de respuesta | Abrí un chat y tocá el destello **✦** |
| Explicarle a la IA cómo responder en una cuenta | Clic derecho sobre la cuenta → **Instrucciones para la IA…** |
| Silenciar o activar el sonido | Tocá el parlante 🔊 |
| Elegir con qué cuenta se abren los links de WhatsApp | Clic derecho en el ícono de la bandeja → **Cuenta para links de WhatsApp…** |
| Iniciar con Windows, configurar la IA o buscar actualizaciones | Clic derecho en el ícono de ChatLite, en la bandeja del sistema (al lado del reloj) |
| Salir del todo | Clic derecho en el ícono de la bandeja → **Salir** |

Al cerrar la ventana con la **X**, ChatLite sigue funcionando en la bandeja para que te lleguen los mensajes.

---

## Preguntas frecuentes

**¿Es seguro? ¿Me pueden bloquear la cuenta de WhatsApp?**
ChatLite muestra **WhatsApp Web, el oficial**, el mismo que abrís en el navegador. No usa ningún sistema "pirata" ni envía mensajes automáticos. Para WhatsApp, es como si tuvieras abierto WhatsApp Web.

**¿Las sugerencias de IA pueden hacer que me bloqueen?**
No envían nada por su cuenta: la respuesta queda escrita y la mandás vos, como si la hubieras escrito a mano.

**¿Mis mensajes pasan por algún servidor de ChatLite?**
No. ChatLite no tiene servidores. Tus chats van directo entre tu computadora y WhatsApp. Solo si pedís una sugerencia, los últimos mensajes **de ese chat** se envían a Claude (Anthropic) para generar las respuestas. [Más detalles](docs/sugerencias-ia.md#privacidad).

**¿Las sugerencias con IA son gratis?**
ChatLite es gratis. Las sugerencias usan tu propia cuenta de Anthropic, que se paga por uso: **cada sugerencia cuesta aproximadamente medio milésimo de dólar**. Con 5 dólares de crédito, alguien que pide unas 50 sugerencias por día tiene para varios meses. Si no las activás, no pagás nada.

**¿Puedo usar mi suscripción de Claude Pro?**
No. La suscripción Pro es para usar Claude en claude.ai; las apps como ChatLite necesitan una clave de API, que se paga aparte (y es muy barata para este uso).

**¿Puedo hacer llamadas o videollamadas?**
No. ChatLite usa WhatsApp Web, que no permite llamadas.

**Toco un link de WhatsApp en el navegador y no se abre ChatLite.**
La primera vez, el navegador te pregunta si querés abrir el link con ChatLite: tocá **Abrir** (y, si querés, tildá "permitir siempre"). Si tenés instalado WhatsApp Desktop, puede que Windows siga usándolo: entrá a *Configuración* → *Aplicaciones* → *Aplicaciones predeterminadas*, buscá **WHATSAPP** y elegí ChatLite.

**¿Cuántas cuentas puedo tener?**
Las que quieras. Cada cuenta abierta usa algo de memoria, pero las que no estás mirando descansan.

**¿Qué pasa con mis cuentas si actualizo?**
Se conservan. El actualizador reemplaza solo el programa.

**¿Y si desinstalo?**
Windows → *Configuración* → *Aplicaciones* → ChatLite → *Desinstalar*. Te va a preguntar si querés borrar también las cuentas vinculadas; si decís que no, quedan guardadas por si volvés a instalar.

**Antes se llamaba WhatsLite, ¿tengo que hacer algo?**
No. Instalá la versión nueva encima: reemplaza WhatsLite y conserva tus cuentas, tu clave de IA y tus preferencias.

**Encontré un problema o tengo una idea.**
¡Contanos! Abrí un [issue](https://github.com/joniamse/ChatLite/issues) con lo que pasó o lo que te gustaría.

---

## Para desarrolladores

ChatLite está hecho en C# (.NET 10, Windows Forms) con WebView2. Las instrucciones para compilarlo y cómo está organizado el código están en [docs/compilar.md](docs/compilar.md). Los cambios de cada versión, en el [CHANGELOG](CHANGELOG.md).

## Licencia y aviso legal

ChatLite es software libre con [licencia MIT](LICENSE): podés usarlo, modificarlo y compartirlo.

**ChatLite no está afiliado, asociado ni respaldado por WhatsApp ni por Meta Platforms, Inc.** WhatsApp es una marca registrada de sus respectivos dueños. ChatLite se limita a mostrar WhatsApp Web, el servicio oficial, dentro de una ventana propia. Claude es un producto de Anthropic.
