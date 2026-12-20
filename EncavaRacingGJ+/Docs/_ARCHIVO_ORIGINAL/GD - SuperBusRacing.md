---
alias:
tags:
  - gamedev
creado: 16/05/2026
modificado: 01/12/2026
estado: En progreso
tipo: Proyecto
base: "[[02-Proyectos]]"
fecha_inicio: 2026-11-05
fecha_fin_prevista: 2026-12-18
progreso: 40%
titulo: Super Bus Racing
version:
---
# Súper Bus Racing 
## Descripción
Objetivo y alcance de este proyecto.
### Justificación
Una justificación breve de cuales son las dificultades a experimentar y los motivos a realizar el proyecto.
## Objetivos
- [ ] Objetivo 25%
- [ ] Objetivo 50%
- [ ] Objetivo 75%
- [ ] Objetivo 100%

## Arquitectura actual
- Canvas + GraphicRaycaster + CanvasScaler (1920 x 1080, match 0.5)
- EventSystem con InputSystemUIInputModule
- ScreenManager (pila push/pop) + UIScreen (CanvasGroup)
- UIFlowController (reacciona a GameStateChanged)
- Pantallas registradas: HUD, MainMenuScreen, PauseScreen, GameOverScreen, Shop_Screen, PerkSelectionScreen
- Patrón EventWidget\<T> (UI desacoplada por EventBus)
## Sistemas 
### Sistemas Montados y funcionando
### Montados pero muertos o incompletos
- `HUD/ScoreLabel` + `ScoreWidget` | GameObject **inactivo**. Además `ScoreChanged` solo lo publica `UITestPublisher`, que no está en la escena → nunca habría datos. Texto hardcodeado `Puntos: 100`. 
- `InteractPromtWidget` (×2 copias) | Ambos GameObjects **inactivos**. El prompt de interacción nunca se ve.
- `Dialogue Panel` + `DialogueUI` | Panel **inactivo**. El `continueButton` apunta a un fileID que no resuelve a ningún GameObject vivo.
- `FondoTiempo` (duplicado, inactivo) | Contiene copias duplicadas de `TimerWidget` y `PassengersWidget` que no hacen nada.
- `CityStopsWidget` en la raíz del HUD | Referencias `pickupStopsLabel` / `dropoffStopsLabel` en **null**. Convive con la copia buena (`CityStops Widget`). 
- `WaypointArrow` | `labelDistance`, `labelStopName` y `arrowRenderer` en **null** → no muestra distancia, ni nombre de parada, ni color pickup/dropoff. Solo gira la flecha.
- `GameOverScreen.cs` | Clase **vacía** (3 líneas). Hay `RetryButton GameOver` cableado a `RequestStart`, pero cero resumen de run. 
- `PauseScreen.cs` | Clase **vacía** (3 líneas). Sin opciones, sin volumen, sin volver al menú desde código. 
- `UpgradeContainer` (tienda) | Muestra multiplicadores crudos (`11`) en vez de porcentajes legibles.
### Existe en código pero no está montado en ninguna escena
- ``HealthWidget`` script completo con 0 instancias en instancias en escena. Además ``HealthChanged`` no tiene ningún publisher -> no existe sistema de salud.
- `UITestPublisher` | Único que publica `ScoreChanged`; no está en escena. 
- `NpcDialogue` y `DialogueRunner` sí está montado, pero no hay ningún NPC con diálogo → el sistema de diálogo está muerto de punta a punta.
- `Interactor` está Montado en el bus, pero su `mask.m_Bits = 256` (layer 8 "Interact") y **hay 0 GameObjects en layer 8** en toda la escena → `InteractPromptChanged` nunca se dispara.
- `Inventory` (framework) | Carpeta vacía, sin UI ni lógica.
## Tareas
Falta en términos de detalles de juice:  
- [x] seguir corrigiendo bugs por ahi en ui, perks y upgrades.  [completion:: 2026-11-20]
	- se hicieron diversas correcciones pero pueden faltar bugs menores en perks y mejoras
- [ ] Añadir efectos de sonido  
- [ ] refactorizar audiomanager para permitir audiomixer, sfx y mfx con cambio de volumen separados, audio envolvente, audio de personas y ambiental.  
- [x] Sistema daytime para que se sincronice el tiempo del juego con un cambio de horas del día y del sol con un skybox  [completion:: 2026-11-20]
	- Ya está montado el sistema pero puede que falte ajustes o mejorar funcionalidades in-game
- [ ] añadir generación de passengers en gameplay  
- [ ] añadir menu de opciones, créditos y otro tipo de contenido.  
- [ ] Añadir partículas para el motor, nitro, llegada a parada, soltada, etc.  
- [ ] mas música  
- [ ] assets de edificios, personas, etc.  
- [ ] luces en edificios, caminos, semáforos, etc.  
	- primeras luces en paradas
Gameplay:  
- [ ] Nuevo sistema de rutas  
- [ ] Rediseño del mapa  
- [ ] Selección de niveles  
- [ ] Seleccionador de música por radio o entre una lista
- [ ] Leaderboard o resumen de cosas que se hicieron durante la partida
- [ ] Ranking y puntajes
- [ ] 
### Sistemas de UI que faltan por implementar
#### P0 — Bloquean el loop de juego  
| Sistema                                | Qué falta                                                                                        |     |
| -------------------------------------- | ------------------------------------------------------------------------------------------------ | --- |
| **Feedback de interacción** (opcional) | Activar prompt + poner paradas/NPCs en layer `Interact` (o cambiar la máscara).                  |     |
| **Resumen de fin de partida**          | `GameOverScreen` vacío: sin dinero ganado, pasajeros, paradas, récord.                           |     |
| **Navegación de menú**                 | Faltan botones **Opciones / Créditos / Salir** en `MainMenuScreen` (solo existen Play y borrar). |     |
| **Salir del juego**                    | No hay `Application.Quit()` ni botón "Menú" en Pausa/GameOver.                                   |     |
| **Aviso de tiempo bajo**               | Sin feedback cuando el timer llega a 0 (solo cambia el texto).                                   |     |
#### P1 — Profundidad de gameplay  
| Sistema                              | Qué falta                                                                   |     |
| ------------------------------------ | --------------------------------------------------------------------------- | --- |
| **Salud / daño** (opcional)          | `HealthWidget` sin montar y sin sistema que publique `HealthChanged`.       |     |
| **Reputación**                       | `ReputationService` publica `StopReputationChanged` y **nadie lo escucha**. |     |
| **Paciencia de pasajeros**           | Sin barra/indicador por parada ni aviso de pasajeros enojados.              |     |
| **Boost / nitro**                    | Sin indicador de estado ni cooldown.                                        |     |
| **Score real**                       | Sin score de servicio (hoy es un texto fijo de 100).                        |     |
| **Feedback de compra**               | La tienda no confirma compra/fallo ni muestra saldo insuficiente.           |     |
| **Botón "volver al menú" en tienda** | `ShopScreen` no tiene salida.                                               |     |
  
#### P2 — Pulido  
| Sistema                             | Qué falta                                    |     |
| ----------------------------------- | -------------------------------------------- | --- |
| **Minimapa / planificador de ruta** | No hay mapa ni selección de destino.         |     |
| **Tutorial / onboarding**           | Sin primera misión guiada.                   |     |
| **Transiciones / fade / loading**   | Cambios de pantalla instantáneos.            |     |
| **SFX de UI**                       | Sin sonidos de click/hover/compra.           |     |
| **Inventario** (no se sabe)         | Framework vacío.                             |     |
| **Récords / leaderboard**           | Sin persistencia de mejor run.               |     |
| **Guardado: feedback**              | Sin toast de "guardado" / "partida borrada". |     |
  
#### P3 — Jam-opcional  
Localización (todo el texto está hardcodeado en español), accesibilidad (tamaño de fuente, daltonismo, remapeo), opciones de audio/vídeo.
## Notas y Recursos
- [[Nota relacionada 1]]
- [[Recurso útil 1]]
- [[GD - SBR Leaderboard]]

## Próximos Pasos
- 