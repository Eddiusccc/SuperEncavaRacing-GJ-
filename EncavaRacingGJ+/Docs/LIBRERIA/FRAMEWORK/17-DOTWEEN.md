# 🎞️ 17 — Integración externa: DOTween

> Documentación de integración del framework externo **DOTween** en Super Bus Racing. No describe DOTween en sí, solo cómo se usa en el proyecto.

**Uso en SBR:** `Scale_animation`, crossfade de música en `AudioManager`

**Archivos:** `_GameEncava/Audio/Scale_animation.cs`, `_GameEncava/Audio/AudioManager.cs`

## 1. Cómo se usa en el proyecto

- **`Scale_animation`:** en `Start`, aplica `rectTransform.DOScale(scaleTarget, duration).SetLoops(-1, LoopType.Yoyo)` a un `RectTransform`. Expone `PlayScale()` y `StopScale()` (que completa y mata el tween).
- **`AudioManager`:** usa dos fuentes de música con crossfade mediante DOTween para transiciones suaves entre canciones.

## 2. Qué configurar

| Componente | Campo | Qué asignar |
|------------|-------|-------------|
| `Scale_animation` | `scaleTarget` | Escala objetivo del yoyo |
| `Scale_animation` | `duration` | Duración de cada mitad del bucle |
| `AudioManager` | fuentes de música | para crossfade DOTween entre pistas |

## 3. Cómo añadir un nuevo tween

1. Asegurar que el paquete DOTween esté instalado en el proyecto.
2. Usar `DG.Tweening` en el script.
3. Ejemplo de patrón usado: `transform.DOScale(target, duration).SetLoops(-1, LoopType.Yoyo)`.

## 4. Problemas conocidos

- `Scale_animation` guarda el tween en un campo `t` privado; si se llama `StopScale()` varias veces, completa y mata el tween existente.

---

*Véase `JUEGO/07-MODULO-AUDIO.md` (crossfade de música), `JUEGO/08-MODULO-UI.md` (animaciones de UI).*
