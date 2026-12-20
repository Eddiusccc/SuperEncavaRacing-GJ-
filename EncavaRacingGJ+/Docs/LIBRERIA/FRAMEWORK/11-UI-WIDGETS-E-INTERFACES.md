# 🧩 FRAMEWORK / 11 — Widgets, interfaces e inventario

**Carpeta:** `_Frameworks/UI/Widget/` (+ `EventWidget.cs`)  
**Interfaces:** `_Frameworks/Core/IInteractable.cs`, `IDamageable.cs`, `IHealable.cs`  
**Asmdef:** `Framework.Inventory` (vacío)

## `EventWidget<T>`

Clase base genérica para widgets de HUD que reaccionan a un evento del `EventBus`. Cada widget se suscribe a un tipo de evento concreto y actualiza su UI en `OnEvent(T evt)`.

## Widgets reales

| Widget | Archivo | Evento que consume | Qué muestra |
|--------|---------|--------------------|-------------|
| `ScoreWidget` | `_Frameworks/UI/Widget/ScoreWidget.cs` | `ScoreChanged` | Puntuación actual |
| `HealthWidget` | `_Frameworks/UI/Widget/HealthWidget.cs` | `HealthChanged` | Slider `current / max` |
| `InteractPromtWidget` | `_Frameworks/UI/Widget/InteractPromptWidget.cs` | `InteractPromptChanged` | `[E] {prompt}` (label + fondo) |

> Nota: la clase se llama `InteractPromtWidget` (typo, falta la 'p' en Prompt) aunque el archivo es `InteractPromptWidget.cs` (bug B-24). Está en namespace `Framework.UI`.

## Interfaces de gameplay

| Interfaz | Archivo | Namespace | Miembros |
|----------|---------|-----------|----------|
| `IInteractable` | `_Frameworks/Core/IInteractable.cs` | `Framework.Core` | `string Prompt { get; }`, `void Interact(GameObject who)` |
| `IDamageable` | `_Frameworks/Core/IDamageable.cs` | `Framework.Core` | `void TakeDamage(int amout)` (typo en el parámetro: `amout`) |
| `IHealable` | `_Frameworks/Core/IHealable.cs` | `Framework.Core` | `void Heal(int amount)` |

## Inventario

El asmdef `Framework.Inventory` existe pero **no contiene scripts**. No hay sistema de inventario implementado en el framework.

## Problemas conocidos

- `IDamageable.TakeDamage(int amout)` tiene el parámetro mal escrito (`amout` en lugar de `amount`).
- `InteractPromtWidget` con typo en el nombre de la clase.
- Ningún widget del juego (`DayClockWidget`, `CityStopsWidget`, `TimerWidget`, etc.) hereda de `EventWidget<T>` del framework: son propios de `_GameEncava/UI/`.

---

*Véase `FRAMEWORK/03-UI-ScreenManager.md` y `04-UI-UIScreen.md` para la base de pantallas; `JUEGO/08-MODULO-UI.md` para los widgets reales de Super Bus Racing.*
