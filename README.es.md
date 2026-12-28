# Valley Stream

*[Read in English](README.md)*

Mod de Stardew Valley (SMAPI) para que los viewers de Twitch participen en la partida del streamer de forma cozy, sin romperla nunca.

**Estado:** 0.10.0 beta. Los [cambios de cada versión](CHANGELOG.md) están en inglés. Se conecta a Twitch y lleva cartas, votaciones, nombres de animales, regalos del chat y visitas de Junimos a la partida.

## Requisitos

- Stardew Valley 1.6.9 o posterior y [SMAPI](https://smapi.io) 4.1 o posterior
- [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) (opcional)
- Para compilar: SDK de .NET 6 o posterior

## Instalar

1. Instalá SMAPI.
2. Descargá el mod de la [página de releases](https://github.com/GeekyBear/valley-stream/releases) y descomprimilo en `Stardew Valley/Mods`.
3. Abrí el juego con SMAPI.

## Compilar

Con el juego cerrado, desde la raíz del repo:

```
dotnet build
```

El build copia el mod a `Mods/ValleyStream` dentro de la carpeta del juego y deja un zip en `src/ValleyStream/bin/Debug/net6.0/`.

Si no encuentra el juego, indicale la ruta: `dotnet build -p:GamePath="D:\ruta\Stardew Valley"`.

## Probar

1. Abrí el juego con SMAPI y buscá `Valley Stream cargado` en la consola.
2. Cargá una partida.
3. Escribí `vs_hello` en la consola de SMAPI: aparece un mensaje en el juego.

## Comandos de consola

| Comando | Qué hace |
|---|---|
| `vs_login` | Conecta tu cuenta de Twitch. Muestra un código para confirmar en el navegador; no muestres esa ventana en el stream. |
| `vs_test_event <chat\|cheer\|redeem> <usuario> <texto>` | Simula un evento, sin necesidad de Twitch. |
| `vs_test_mail <usuario> <texto>` | Simula una carta de un viewer, sin necesidad de Twitch. |
| `vs_mail list` | Muestra las cartas que esperan tu aprobación. |
| `vs_mail approve <número\|all>` | Aprueba cartas. Llegan al día siguiente. |
| `vs_mail reject <número\|all>` | Rechaza cartas. |
| `vs_names list`, `approve` o `reject` | Lo mismo que `vs_mail`, para los nombres de animales. |
| `vs_poll <segundos> "<pregunta>" "<opción 1>" "<opción 2>"` | Inicia una votación, con 2 a 4 opciones. |
| `vs_poll stop` | Termina la votación y muestra el resultado. |
| `vs_test_vote <usuario> <número>` | Simula un voto. |
| `vs_test_name <usuario>` | Simula un pedido de nombre para un animal. |
| `vs_test_gift <usuario> [bits]` | Simula un regalo con puntos, o con bits si los indicás. |
| `vs_junimos list` | Muestra los Junimos de visita y los que esperan. |
| `vs_junimos home` | Manda a casa a los Junimos de visita ahora, con sus regalos. |
| `vs_junimos clear` | Saca a los Junimos que esperan su turno. |
| `vs_test_junimo <usuario> [sub\|resub\|gift\|anongift\|follow] [número] [tier]` | Simula una visita de un Junimo. El número son los meses de una renovación, o las subs regaladas. |
| `vs_hello` | Muestra un mensaje de prueba en el juego. |

Los puntos de canal y los bits requieren un canal afiliado o partner. El chat funciona en cualquier canal.

## Configuración

Con Generic Mod Config Menu instalado, todas las opciones se editan desde el juego y se aplican al guardar. Sin él, editá `Mods/ValleyStream/config.json`, que se crea al abrir el juego por primera vez, y reiniciá el juego.

## Modo chat

Para canales sin puntos de canal. Viene apagado; se activa con `ChatMode.Enabled`.

| Comando | Qué hace |
|---|---|
| `!carta <texto>` o `!letter` | Manda una carta. |
| `!nombre` o `!name` | El próximo animal lleva el nombre del viewer. |
| `!regalo` o `!gift` | Manda un regalo. |

Cada viewer puede usar un comando cada 10 minutos, y hay 30 segundos de espera entre comandos de cualquiera. Los tiempos y los nombres de los comandos son configurables.

## Cartas de viewers

1. En Twitch, creá una recompensa de puntos de canal llamada `Send a letter` y activá la opción que le pide un texto al viewer. El costo y el cooldown se configuran ahí.
2. Cada canje llega como carta al buzón a la mañana siguiente, firmada por el viewer y a veces con un regalo. Las cartas leídas quedan en la pestaña de Colecciones, con un sobre violeta y después de las cartas del juego.

| Opción | Qué hace |
|---|---|
| `ViewerMail.Enabled` | Activa o desactiva las cartas. |
| `ViewerMail.RewardName` | Nombre de la recompensa en Twitch. |
| `ViewerMail.RequireApproval` | Si es `true`, todas las cartas esperan tu aprobación. |
| `ViewerMail.GiftChance` | Porcentaje de cartas con regalo, de 0 a 100. |
| `ViewerMail.GiftItemIds` | IDs de los regalos posibles. |
| `BlockedWords` | Las cartas con estas palabras esperan tu aprobación. |

## Aprobaciones

Las cartas y los nombres esperan tu aprobación si tienen una palabra de `BlockedWords`, o si activás `RequireApproval`. Cuando algo espera, aparece un mensaje en el juego.

Apretá `F7` para revisarlo. El menú muestra de a una carta o un nombre, y te avisa si tiene palabras bloqueadas. El contenido está oculto hasta que hagas clic en `Mostrar`, porque tus viewers podrían ver esa pantalla. Para leerlo fuera del stream, usá `vs_mail list` o `vs_names list` en la ventana de SMAPI.

Rechazar pide dos clics, porque no se puede deshacer. Las cartas aprobadas llegan a la mañana siguiente. Opción: `Review.MenuKey` (la tecla).

## Votaciones

Apretá `F8` en el juego para escribir y lanzar una votación, o para terminar la que está abierta. Los viewers votan en el chat con `!1`, `!2`, etc. Cada uno tiene un voto y puede cambiarlo hasta que termine. Funciona en cualquier canal. Opciones: `ChatPolls.Enabled`, `MenuKey` (la tecla) y `ResultSeconds` (cuánto se muestra el resultado).

## Nombres de animales

Con la recompensa `Name an animal`, el próximo animal de granja que compres o nazca lleva el nombre del viewer. Los que ya tenés no cambian. Opciones: `AnimalNaming.Enabled`, `RewardName` y `RequireApproval`.

## Regalos del chat

Con la recompensa `Send a gift`, o con 100 bits o más en un solo mensaje, llega por correo un item al azar de tu lista. Opciones: `ChatGifts.Enabled`, `RewardName`, `MinBits` e `ItemIds`.

## Visitas de Junimos

Cuando un viewer se suscribe, renueva o regala suscripciones, aparece al lado tuyo un Junimo con su nombre. Pasea, salta y saluda durante un minuto, y deja un regalito cuando se va. Quien regala subs recibe un solo Junimo, con un cartel de cuántas regaló.

- Vienen hasta 3 Junimos a la vez, y los demás esperan su turno. Los que esperan se guardan aunque cierres el juego.
- Solo aparecen al aire libre, nunca en las minas ni durante menús, escenas o festivales. Si entrás a algún lugar, te esperan hasta que salgas.
- Nunca se guardan en la partida: se van antes de dormir, y vuelven al día siguiente si su visita quedó a medias. Sacar el mod no puede romper tu partida.
- El Junimo de cada viewer es siempre el mismo. Su color depende del tier de la suscripción, o el viewer lo elige en el chat con `!junimo azul` (o `verde`, `violeta`, `rosa`, `rojo`, `naranja`, `amarillo`, `turquesa`, `blanco`, `gris`).
- Los viewers con un Junimo de visita pueden hacerlo saludar con `!saludar` o bailar con `!bailar` (o `!wave` y `!dance`).
- Todos los Junimos que vinieron quedan en el álbum de Junimos, en una pestaña nueva del menú de Colecciones.
- Apretá `F9` para ocultar los nombres y sacar capturas limpias.

Las suscripciones requieren un canal afiliado o partner. Los canales que no son afiliados pueden activar los Junimos para el primer follow. Si conectaste Twitch antes de que existiera esta función, escribí `vs_login` de nuevo para aprobar los permisos nuevos.

Opciones, dentro de `JunimoVisits`: `Enabled`, `Subs`, `GiftedSubs`, `Follows` (apagado por defecto), `VisitSeconds`, `MaxVisible` (de 1 a 3), `LeaveGift`, `WrapGift` (el regalo viene en una caja), `GiftItemIds`, `HelpWithCrops` (si es `true`, cada Junimo riega hasta 3 cultivos secos cerca tuyo), `ChatColors`, `ChatReactions` y `NameTagKey`.

## Multijugador

El mod solo funciona para quien crea la partida. Si te unís a la de otra persona, se desactiva y te avisa. Los pedidos con puntos o bits que lleguen mientras tanto se guardan para tu propia partida.

Si el juego está completamente cerrado, Twitch no reenvía los canjes: conviene pausar las recompensas cuando no estés jugando.

## Privacidad

La sesión de Twitch se guarda en los datos globales de SMAPI (`%appdata%\StardewValley\.smapi\mod-data`), fuera de la carpeta del mod. No compartas ese archivo: da acceso de lectura a tu chat, canjes, bits, suscripciones y seguidores.

## Colaborar

Leé [CONTRIBUTING.md](CONTRIBUTING.md) (en inglés) antes de mandar un cambio.

## Licencia

[MIT](LICENSE)
