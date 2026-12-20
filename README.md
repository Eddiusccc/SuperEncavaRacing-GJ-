# 🚌 Super Bus Racing

**Estudio:** Hi5+3  
**Motor:** Unity (URP)  
**Género:** Simulador de Conducción Arcade con mecánicas roguelite  
**Plataforma:** Windows (PC)  
**Idioma:** Español (con proyección de localización)

---

## 📖 ¿Qué es Super Bus Racing?

**Super Bus Racing** es un juego de conducción arcade de ritmo rápido donde asumes el papel de un conductor de bus en ciudades icónicas de América Latina. Tu objetivo es recoger pasajeros, llevarlos a su destino en el menor tiempo posible y ganar puntos para mejorar tu bus en el taller entre partidas.

Cada run es una oportunidad para explorar la ciudad, establecer récords y desbloquear mejoras que te ayuden a ir más lejos en la siguiente partida.

> *"Recoge pasajeros, gana puntos, mejora tu bus, supera tu récord."*

---

## ✨ Características principales

| Característica | Descripción |
|----------------|-------------|
| 🚍 **Conducción arcade** | Manejo accesible y divertido, con respuesta de dirección, pendientes y alineación al terreno. |
| 👥 **Sistema de pasajeros** | Recoge y deja pasajeros bajo presión de tiempo para sumar puntos. |
| 🎯 **Mecánicas roguelite** | Partidas cortas y rejugables con progresión persistente entre runs. |
| ⚡ **Perks temporales** | Ventajas o penalizaciones que aparecen durante el viaje y afectan la partida en curso. |
| 🛠️ **Garaje/Taller** | Gasta puntos para mejorar velocidad, capacidad de pasajeros y control de manejo. |
| 🗺️ **Mapas icónicos** | Ciudades latinoamericanas con puntos de referencia, rutas alternativas y bloqueos dinámicos. |
| 🏆 **Leaderboard** | Tabla de récords con top 3 y aviso de "¡NUEVO RÉCORD!". |
| 🎵 **Audio latinoamericano** | Música y efectos de sonido inspirados en la región, con mixer y menú de opciones. |
| 🌅 **Ciclo día/noche** | Perfil de iluminación dinámico que cambia la atmósfera de la ciudad. |

---

## 🎮 El bucle de juego

1. **Conduce por la ciudad** – Navega por entornos urbanos y montañosos.
2. **Recoge y deja pasajeros** – Cada entrega exitosa suma puntos según objetivos y dificultad.
3. **Gana puntos** – Cuanto más rápido y eficiente seas, mayor puntuación.
4. **Mejora tu bus** – Gasta puntos en el garaje para mejorar estadísticas entre partidas.
5. **Establece récords** – Cada run busca superar la puntuación máxima anterior.
6. **Usa perks** – Encuentra ventajas temporales que influyen positiva o negativamente en el viaje.

---

## 🕹️ Controles (GameInput)

El juego utiliza el sistema de input de Unity con acciones configurables:

- **Acelerar / Frenar:** Control del motor del bus
- **Dirección:** Giro a izquierda y derecha
- **Pause:** Abre el menú de pausa (con acceso a Ranking, Configuración y Salir)
- **Esc:** Cierra paneles de configuración sin salir de la pausa

*(Consulta la documentación en `EncavaRacingGJ+/Docs/` para detalles del mapeo de input y gamepad)*

---

## 💻 Cómo instalar y jugar

### Opción 1: Ejecutar el build publicado
1. Descarga `SuperBusRacing_v1.3_WIN.rar` desde el repositorio.
2. Extrae el archivo `.rar`.
3. Ejecuta `SuperBusRacing.exe`.

### Opción 2: Compilar desde Unity
1. Clona este repositorio.
2. Abre la carpeta `EncavaRacingGJ+/` con **Unity Hub** (versión recomendada: la indicada en `ProjectSettings/ProjectVersion.txt`).
3. Asegúrate de tener instalado el módulo **Universal Render Pipeline (URP)**.
4. Abre la escena principal (consulta `EncavaRacingGJ+/Docs/Escena Basica.md`).
5. Ve a **File > Build Settings** y selecciona **PC, Mac & Linux Standalone**.
6. Haz clic en **Build**.

> 📄 El proyecto incluye documentación técnica en `EncavaRacingGJ+/Docs/` (guías de Unity Game Jam, diseño de niveles, sistema de audio, splines, leaderboard, etc.).

---

## 🗂️ Estructura del proyecto

```
SuperEncavaRacing-GJ-/
├── README.md                      # Este archivo
├── EncavaRacingGJ+/               # Proyecto de Unity
│   ├── Assets/                    # Recursos del juego (escenas, prefabs, scripts, audio, arte)
│   │   ├── Art/Fondos/            # Imágenes de fondo y UI
│   │   └── ...
│   ├── ProjectSettings/           # Configuración de Unity
│   └── ...
├── Docs/                          # Documentación del proyecto
│   ├── Pitch SuperBusRacing.md    # Pitch y guion de presentación
│   ├── GD - SuperBusRacing.md     # Documento de diseño del juego
│   ├── GD - SBR Leaderboard.md    # Diseño del leaderboard
│   ├── Guía Unity Game Jam - Parte 1/2.md
│   ├── Modulo 0 - Fundamentos.md  # ... hasta Modulo 9
│   ├── Sistema de audio.md
│   ├── Sistema de día y noche.md
│   ├── Super Bus Racing - Pendientes, bugs y mejoras.md
│   └── ...
└── SuperBusRacing_v1.3_WIN.rar    # Build publicado (Windows)
```

---

## 🛠️ Stack tecnológico

- **Unity** con **Universal Render Pipeline (URP)**
- **Unity Splines** para carreteras y vías del bus
- **TextMeshPro** para UI y textos
- **PlayerPrefs** para persistencia de datos (líderboard, configuración, guardado)
- **AudioMixer** con grupos Master, Music, SFX, Ambient y UI
- **C#** para toda la lógica de juego

---

## 🗺️ Roadmap (6 meses, 4 etapas)

| Etapa | Objetivo | Estado |
|-------|----------|--------|
| **1. Desarrollo Temprano** | Prototipo, manejo arcade, optimización de assets, rutas alternativas | ✅ Completada |
| **2. Expandir el juego** | Personalización de buses, más mapas, habilidades, desafíos, devlogs | 🚧 En curso |
| **3. Lanzamiento** | Steam, merchandising, artistas regionales para música | 📅 Planificada |
| **4. Post-Lanzamiento** | Localización, actualizaciones, comunidad activa | 📅 Planificada |

---

## 👥 Equipo Hi5+3

| Miembro | Rol |
|---------|-----|
| Gabriel Apitz | Artista 2D |
| Daniel Morales | Artista 2D |
| Valentina Rojas | Artista 2D |
| Alfonso Zamora | Artista 2D |
| Juan Pérez | Artista 2D |
| Verónica Sarmiento | Artista 2D |
| Jesús Hernández | Artista 2D |
| Edgar Sakellariou | Programador |

---

## 📄 Documentación adicional

Todos los documentos se encuentran en `EncavaRacingGJ+/Docs/`:

- **Pitch SuperBusRacing.md** – Presentación del juego, presupuesto, proyección de ingresos y guion de exposición.
- **GD - SuperBusRacing.md** – Game Design Document completo.
- **GD - SBR Leaderboard.md** – Diseño del sistema de leaderboard.
- **Modulo 0 – 9** – Guías de la Unity Game Jam (fundamentos, input, estados, movimiento, UI, inventario, guardado, niveles).
- **Sistema de audio.md** – Arquitectura de audio y mixer.
- **Sistema de día y noche.md** – Configuración del perfil de iluminación.
- **Super Bus Racing - Pendientes, bugs y mejoras.md** – Backlog y issues conocidos.

---

## 📞 Contacto y agradecimientos

Gracias a **Game Jam Plus** por la oportunidad de presentar este juego.

Para consultas sobre el proyecto, contacta al estudio **Hi5+3**.

---

> 💡 *Super Bus Racing está en desarrollo activo. Algunos sistemas (como la integración completa de audio en el mapa y el panel de settings) están en fase de refinamiento. Consulta `Docs/Super Bus Racing - Pendientes, bugs y mejoras.md` para el estado actual.*
