# 🎨 19 — Integración externa: URP (Universal Render Pipeline)

> Documentación de integración del framework externo **Universal Render Pipeline (URP)** en Super Bus Racing. No describe URP en sí, solo cómo se usa en el proyecto.

**Uso en SBR:** `Global Volume`, `Directional Light`, skybox en `DayNightCycle`

## 1. Cómo se usa en el proyecto

- El proyecto usa URP (Unity 6.3 LTS).
- La escena tiene un `Global Volume` como raíz para ajustes de post-proceso y entorno.
- `Directional Light` actúa como sol y es controlada por `DayNightCycle` (rotación, color, intensidad).
- `DayNightCycle` controla `controlAmbient` (luz ambiental) y `controlSkybox` (skybox) según el progreso del día.

## 2. Qué configurar

| Elemento | Qué asignar / configurar |
|----------|--------------------------|
| `Global Volume` | perfil de URP con ajustes de entorno, exposición, color grading, etc. |
| `Directional Light` | asignada a `DayNightCycle.sun` en el inspector |
| `DayNightCycle.profile` | `DayNightProfile.asset` (colores, curvas, intensidades) |
| `DayNightCycle` | `controlAmbient = 1`, `controlSkybox = 1` para que gestione ambiente y skybox |

## 3. Cómo se integra con el ciclo día/noche

- `DayNightCycle` lee el tiempo de `RunTimer` y avanza el sol desde `startHour` (5:00) a `endHour` (19.5) en `dayLengthSeconds` (90 s).
- Aplica curvas de `DayNightProfile` a la rotación del sol, su color/intensidad, la luz ambiental y el skybox de URP.
- Publica `DayTimeChanged` cada minuto para el `DayClockWidget`.

## 4. Problemas conocidos

- Ninguno crítico reportado con URP específico; el ciclo está ligado a `RunTimer` y no se reinicia al pausar (progreso monótono).

---

*Véase `JUEGO/14-DIA-NOCHE.md` (DayNightCycle y DayNightProfile), `JUEGO/11-GUIA-MONTAJE.md` (montaje de escena).*
