# Sistema de audio

## Configuración en Unity

1. Deja un solo `AudioManager` persistente activo durante la partida. Si hay managers duplicados en escenas que se cargan juntas, el primero conserva su playlist y sus sonidos; los siguientes se destruyen.
2. En su componente `AudioManager`, asigna el `AudioMixer` y los grupos `Music` y `SFX`.
3. Añade canciones al array **Playlist** con un nombre único, su `AudioClip`, volumen, loop y grupo `Music`. La playlist no necesita una fuente por canción: el manager reutiliza dos fuentes para el crossfade.
4. Crea un asset por efecto desde **Assets > Create > Audio > SFX Cue**. Asigna el clip, volumen, pitch y el grupo del mixer (`SFX` o `UI`); no hace falta darle un nombre clave.
5. Para clips largos de música, configura el `AudioClip` como **Streaming** o comprimido en memoria. Para efectos cortos, usa **Decompress On Load** o **Compressed In Memory** según el tamaño y la frecuencia de uso. Evita importar clips grandes sin compresión si no es necesario.

El pool `SFX Pool Size` tiene un límite fijo (16 por defecto). Si todas las fuentes están ocupadas, reutiliza una para evitar que el número de `AudioSource` crezca sin límite. Para sonidos 3D, ajusta `SFX 3D Min Distance` y `SFX 3D Max Distance`.
Para evitar retardo en el primer disparo, los `AudioSource` del pool permanecen habilitados y los clips SFX del proyecto precargan sus datos. Los clips cortos deben usar `Decompress On Load` y `Preload Audio Data`; elimina el silencio inicial del archivo. El tamaño DSP se dejó en 256 muestras para priorizar baja latencia. Si aparecen chasquidos en equipos lentos, aumenta a 512.

## Efectos ya conectados al gameplay

Asigna cada asset `AudioCue` una sola vez en el componente `AudioManager` de la escena:

| Componente/campo | Cuándo suena |
| --- | --- |
| `busEngineCue` | Motor en loop mientras se juega; el pitch sube con la velocidad |
| `gameOverCue` / `newRecordCue` | Fin de partida / nuevo récord personal |
| `upgradeBoughtCue` / `passengerRewardCue` | Compra exitosa / recompensa al entregar pasajeros |
| `crashCue` / `nitroCue` | Choque fuerte / activación del nitro |
| `stopArrivalCue` | Llegada a una parada |
| `passengersBoardingCue` / `passengersDropoffCue` | Subida / bajada de pasajeros |
| `perkSelectionCue` | Selección de una opción de perk |
| `navigationCue` / `confirmCue` | Cambio de selección / clic de botón |

Los efectos del mundo usan `PlaySFXAtPoint`, por lo que su volumen depende de la distancia a la cámara/audio listener. Los efectos de interfaz usan `PlaySFX` y el grupo `UI`. El sonido de llegada y los de pasajeros pueden ocurrir juntos; ajusta sus volúmenes para que no se tapen.
El motor es una fuente 3D separada del pool de efectos. Usa un clip continuo sin silencios largos; el manager lo activa durante `Playing` y lo detiene al pausar o salir. Ajusta `Engine Pitch At Idle` y `Engine Pitch At Max Speed`.

## Ambiente recomendado

- **Ambiente urbano:** un loop suave de tráfico lejano y ciudad como base. Déjalo bajo para no competir con la música, el motor ni los efectos de gameplay.
- **Derrape/neumáticos:** es un efecto puntual, no un loop ambiental. Reprodúcelo solo cuando haya derrape real y deténlo al recuperar agarre; evita dispararlo continuamente cada frame.
- **Viento:** útil como capa muy sutil que aumente con la velocidad. Si el autobús se siente aislado del exterior, puede sonar desde el vehículo con volumen bajo.
- **Lluvia:** añádela solo si hay clima/lluvia visible. Conviene acompañarla con gotas en el vehículo y neumáticos sobre suelo mojado; un loop de lluvia sin cambios visuales puede confundir.
- **Detalles opcionales:** bocinas lejanas ocasionales, pájaros en zonas verdes y sonidos propios en paradas. Úsalos con moderación y en 3D para que no parezcan venir de todas partes.

Empieza con un solo loop urbano y el motor. Agrega capas condicionales (viento, lluvia, derrape) después; demasiados loops simultáneos pueden ensuciar la mezcla y gastar voces de audio.

## Añadir sonidos a otros objetos del mundo

Para cambiar un sonido de una acción existente, edita o reemplaza su `AudioCue` en el Inspector del `AudioManager`; no hay IDs de texto ni que asignar el mismo clip en cada objeto. Para una acción completamente nueva, conserva una referencia al asset y llama al manager cuando ocurra el evento:

```csharp
[SerializeField] AudioCue myCue;

AudioManager.Instance?.PlaySFX(myCue); // 2D
AudioManager.Instance?.PlaySFXAtPoint(myCue, transform.position); // 3D
```

Para detener un loop, conserva la referencia al mismo asset y llama `AudioManager.Instance?.StopSFX(myCue)`.
