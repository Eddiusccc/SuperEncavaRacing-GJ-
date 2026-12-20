## Módulo 8: Guardado

**Objetivo:** guardar y cargar partidas en JSON, con slots, **sin que el `SaveManager` conozca a ningún módulo**. Cada sistema (inventario, posición, flags) se describe a sí mismo con la interfaz `ISaveable`.

**Por qué va al final:** necesitas saber qué cosas tiene tu juego para saber qué guardar.

### 8.1 Estructura

```
_Framework/Core/
  ISaveable.cs
  SaveRegistry.cs
  Flags/GameFlags.cs

_Framework/Save/
  Framework.Save.asmdef    (refs: Framework.Core; namespace: Framework.Save)
  SaveManager.cs
  TransformSaver.cs
  SceneSaveLoader.cs
  SaveSlotButtons.cs

_Framework/Inventory/
  ItemDatabase.cs          (nuevo)
  InventoryHolder.cs       (se modifica para implementar ISaveable)
```

### 8.2 El contrato (en Core)

**`Core/ISaveable.cs`**

```csharp
namespace Framework.Core
{
    public interface ISaveable
    {
        string SaveId { get; }          // identificador único: "player.inventory"
        string Capture();               // devuelve el estado como texto (JSON)
        void Restore(string json);      // recibe ese texto y se restaura
    }
}
```

**`Core/SaveRegistry.cs`**: la lista de todos los objetos guardables que existen ahora mismo. Cada `ISaveable` se registra solo; el `SaveManager` solo lee la lista.

```csharp
using System.Collections.Generic;

namespace Framework.Core
{
    public static class SaveRegistry
    {
        static readonly List<ISaveable> items = new();

        public static IReadOnlyList<ISaveable> Items => items;

        public static void Register(ISaveable saveable)
        {
            if (!items.Contains(saveable)) items.Add(saveable);
        }

        public static void Unregister(ISaveable saveable) => items.Remove(saveable);

        [UnityEngine.RuntimeInitializeOnLoadMethod(
            UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => items.Clear();
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `IReadOnlyList<T>` | Una lista que se puede leer pero no modificar desde fuera |
| `items.Contains(x)` | ¿Ya está `x` en la lista? Evita registrarlo dos veces |

### 8.3 Flags del juego (en Core)

Los **flags** son marcas del tipo "hablé con el guardia", "abrí la puerta roja". Los diálogos y puertas los usarán.

**`Core/Flags/GameFlags.cs`**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Core
{
    public class GameFlags : MonoBehaviour, ISaveable
    {
        [Serializable]
        class SaveData { public List<string> flags = new(); }

        public static GameFlags Instance { get; private set; }

        readonly HashSet<string> flags = new();

        public string SaveId => "game.flags";

        void Awake() => Instance = this;

        void OnEnable()  => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool Has(string flag) => flags.Contains(flag);
        public void Set(string flag) => flags.Add(flag);
        public void Unset(string flag) => flags.Remove(flag);

        public string Capture()
            => JsonUtility.ToJson(new SaveData { flags = new List<string>(flags) });

        public void Restore(string json)
        {
            flags.Clear();
            var data = JsonUtility.FromJson<SaveData>(json);
            foreach (var f in data.flags) flags.Add(f);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `HashSet<string>` | Un conjunto sin repetidos. `Contains` es muy rápido |
| `static ... Instance` | Acceso global a la única instancia (patrón *singleton*). Úsalo con moderación; aquí es práctico |
| `JsonUtility.ToJson(obj)` / `FromJson<T>(json)` | Convierten un objeto a texto JSON y viceversa. **Limitaciones:** no serializa diccionarios, ni listas en la raíz, y solo campos públicos o `[SerializeField]` |

Úsalo así desde cualquier lado: `GameFlags.Instance.Set("hablo_con_guardia");` y `GameFlags.Instance.Has("hablo_con_guardia")`.

### 8.4 El `SaveManager`

**`Save/SaveManager.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Framework.Core;
using UnityEngine;

namespace Framework.Save
{
    [Serializable]
    class SaveEntry
    {
        public string id;
        public string json;
    }

    [Serializable]
    class SaveFile
    {
        public int version = 1;
        public string savedAtUtc;
        public List<SaveEntry> entries = new();
    }

    public static class SaveManager
    {
        static string PathFor(int slot)
            => Path.Combine(Application.persistentDataPath, $"slot_{slot}.json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot));

        public static void Save(int slot)
        {
            try
            {
                var file = new SaveFile { savedAtUtc = DateTime.UtcNow.ToString("o") };

                foreach (var saveable in SaveRegistry.Items)
                    file.entries.Add(new SaveEntry { id = saveable.SaveId, json = saveable.Capture() });

                string path = PathFor(slot);
                string temp = path + ".tmp";

                // Escribimos a un temporal y luego lo movemos: si el juego se cierra
                // a mitad de la escritura, el guardado anterior no se corrompe
                File.WriteAllText(temp, JsonUtility.ToJson(file, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);

                EventBus.Publish(new GameSaved(slot));
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveManager: error al guardar el slot {slot}: {e.Message}");
            }
        }

        public static bool Load(int slot)
        {
            if (!Exists(slot)) return false;

            try
            {
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(PathFor(slot)));
                var map = file.entries.ToDictionary(e => e.id, e => e.json);

                // ToArray: copiamos la lista porque restaurar podría modificar el registro
                foreach (var saveable in SaveRegistry.Items.ToArray())
                    if (map.TryGetValue(saveable.SaveId, out var json))
                        saveable.Restore(json);

                EventBus.Publish(new GameLoaded(slot));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveManager: error al cargar el slot {slot}: {e.Message}");
                return false;
            }
        }

        public static void Delete(int slot)
        {
            if (Exists(slot)) File.Delete(PathFor(slot));
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Application.persistentDataPath` | Carpeta donde Unity permite guardar datos del jugador, distinta en cada plataforma (en Windows: `AppData/LocalLow/<Empresa>/<Producto>`) |
| `Path.Combine(a, b)` | Une rutas con el separador correcto |
| `File.WriteAllText / ReadAllText / Exists / Delete / Move` | Operaciones básicas de archivos (`System.IO`) |
| `DateTime.UtcNow.ToString("o")` | Fecha y hora UTC en formato estándar ISO |
| `try { } catch (Exception e) { }` | Intenta ejecutar el bloque; si algo falla, en vez de romper el juego va al `catch` |
| `ToDictionary(e => e.id, e => e.json)` | Convierte la lista en un diccionario id → json (LINQ) |
| `version = 1` | Un número de versión del formato. Si cambias la estructura en el futuro, sabrás migrar |

**Cómo se conecta todo:** el `SaveManager` solo conoce `ISaveable`. No sabe que existe el inventario.

### 8.5 Guardar la posición del jugador

**`Save/TransformSaver.cs`**

```csharp
using System;
using Framework.Core;
using UnityEngine;

namespace Framework.Save
{
    public class TransformSaver : MonoBehaviour, ISaveable
    {
        [SerializeField] string saveId = "player.transform";

        [Serializable]
        struct SaveData
        {
            public Vector3 position;
            public float yaw;
        }

        public string SaveId => saveId;

        void OnEnable()  => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        public string Capture()
            => JsonUtility.ToJson(new SaveData
            {
                position = transform.position,
                yaw = transform.eulerAngles.y
            });

        public void Restore(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);

            // El CharacterController pisa los cambios de posición si está activo
            var controller = GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;

            transform.SetPositionAndRotation(data.position, Quaternion.Euler(0f, data.yaw, 0f));

            if (controller != null) controller.enabled = wasEnabled;

            if (TryGetComponent(out Rigidbody rb)) rb.linearVelocity = Vector3.zero;
            if (TryGetComponent(out Rigidbody2D rb2d)) rb2d.linearVelocity = Vector2.zero;
        }
    }
}
```

> **Trampa conocida:** con un `CharacterController` activo, asignar `transform.position` no funciona (el controlador lo revierte). Por eso lo desactivamos un instante.

Añade `TransformSaver` al Player.

### 8.6 Guardar el inventario

**`Inventory/ItemDatabase.cs`**: para pasar del `id` guardado al asset `ItemData`.

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Inventory
{
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "Framework/Inventory/Item Database")]
    public class ItemDatabase : ScriptableObject
    {
        [SerializeField] List<ItemData> items = new();

        Dictionary<string, ItemData> lookup;

        void OnEnable() => lookup = null;

        public ItemData Get(string id)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, ItemData>();
                foreach (var item in items)
                    if (item != null) lookup[item.Id] = item;
            }
            return lookup.TryGetValue(id, out var found) ? found : null;
        }
    }
}
```

Crea el asset (*Create → Framework → Inventory → Item Database*) y **arrastra todos tus `ItemData`** a su lista.

**Modifica `InventoryHolder.cs`**: añade `ISaveable`, el campo de la base de datos y estos métodos. Las partes nuevas están marcadas.

```csharp
using System;                       // NUEVO
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    public class InventoryHolder : MonoBehaviour, ISaveable    // NUEVO: ISaveable
    {
        [SerializeField, Min(1)] int capacity = 12;
        [SerializeField] bool listenToUIRequests = true;

        [Header("Guardado")]                                    // NUEVO
        [SerializeField] ItemDatabase database;
        [SerializeField] string saveId = "player.inventory";

        [Header("Pruebas")]
        [SerializeField] ItemData testItem;

        [Serializable]                                          // NUEVO
        class SaveData
        {
            public string[] ids;
            public int[] amounts;
        }

        public Inventory Inventory { get; private set; }
        public string SaveId => saveId;                         // NUEVO

        void Awake()
        {
            Inventory = new Inventory(capacity);
            Inventory.Changed += OnInventoryChanged;
        }

        void OnDestroy() => Inventory.Changed -= OnInventoryChanged;

        void OnEnable()
        {
            SaveRegistry.Register(this);                        // NUEVO
            if (listenToUIRequests) EventBus.Subscribe<UseItemRequested>(OnUseRequested);
        }

        void OnDisable()
        {
            SaveRegistry.Unregister(this);                      // NUEVO
            if (listenToUIRequests) EventBus.Unsubscribe<UseItemRequested>(OnUseRequested);
        }

        void Start() => Inventory.NotifyChanged();

        void OnInventoryChanged() => EventBus.Publish(new InventoryChanged(Inventory));

        void OnUseRequested(UseItemRequested e)
        {
            if (e.Slot >= 0 && e.Slot < Inventory.Capacity)
                Inventory.Use(e.Slot, gameObject);
        }

        // ----- NUEVO: ISaveable -----
        public string Capture()
        {
            var data = new SaveData
            {
                ids = new string[Inventory.Capacity],
                amounts = new int[Inventory.Capacity]
            };

            for (int i = 0; i < Inventory.Capacity; i++)
            {
                var stack = Inventory.Get(i);
                data.ids[i] = stack.IsEmpty ? "" : stack.Item.Id;
                data.amounts[i] = stack.IsEmpty ? 0 : stack.Amount;
            }
            return JsonUtility.ToJson(data);
        }

        public void Restore(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);

            for (int i = 0; i < Inventory.Capacity; i++)
            {
                ItemData item = null;
                if (i < data.ids.Length && !string.IsNullOrEmpty(data.ids[i]))
                    item = database.Get(data.ids[i]);

                Inventory.Set(i, item, item != null ? data.amounts[i] : 0);
            }
            Inventory.NotifyChanged();
        }

        [ContextMenu("Test: añadir 3 del objeto de prueba")]
        void TestAdd()
        {
            if (testItem == null) return;
            int leftover = Inventory.Add(testItem, 3);
            Debug.Log(leftover == 0 ? "Entró todo" : $"No cupieron {leftover}");
        }
    }
}
```

Arrastra el `ItemDatabase` al campo **Database** del `InventoryHolder`.

### 8.7 Cargar al cambiar de escena

Cuando "Continuar" carga una escena nueva, los `ISaveable` de esa escena aún no existen. Hay que cargar **después** de que la escena exista.

**`Save/SceneSaveLoader.cs`**

```csharp
using UnityEngine.SceneManagement;

namespace Framework.Save
{
    public static class SceneSaveLoader
    {
        public static void LoadSlotInScene(int slot, string sceneName)
        {
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= OnLoaded;
                SaveManager.Load(slot);
            }

            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(sceneName);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `SceneManager.LoadScene(nombre)` | Carga una escena (debe estar en *File → Build Profiles → Scene List*) |
| `SceneManager.sceneLoaded` | Evento que Unity dispara cuando termina de cargar una escena. Corre después de `Awake`/`OnEnable` y antes de `Start` |
| Función local `void OnLoaded(...)` | Una función declarada dentro de otra. Se desuscribe a sí misma para ejecutarse solo una vez |

### 8.8 Botones para probar y usar

**`Save/SaveSlotButtons.cs`**: métodos públicos para enlazar a botones en el Inspector.

```csharp
using UnityEngine;

namespace Framework.Save
{
    public class SaveSlotButtons : MonoBehaviour
    {
        public void SaveSlot(int slot)   => SaveManager.Save(slot);
        public void LoadSlot(int slot)   => SaveManager.Load(slot);
        public void DeleteSlot(int slot) => SaveManager.Delete(slot);

        [ContextMenu("Test: guardar slot 0")] void TestSave() => SaveManager.Save(0);
        [ContextMenu("Test: cargar slot 0")]  void TestLoad() => Debug.Log(SaveManager.Load(0) ? "Cargado" : "No existe");
        [ContextMenu("Test: borrar slot 0")]  void TestDelete() => SaveManager.Delete(0);
    }
}
```

En un botón de UI, el *On Click* admite **un parámetro**: arrastra el objeto, elige `SaveSlotButtons → SaveSlot (int)` y escribe el número de slot.

### 8.9 Prueba: `Save_Demo`

1. Escena con: Player (con `TransformSaver`, `InventoryHolder` con su `ItemDatabase`), `GameFlags` en un objeto, y un objeto con `SaveSlotButtons`.
2. Play. Muévete a un sitio reconocible, añade objetos al inventario (*Test: añadir 3*), y haz `GameFlags.Instance.Set("prueba")` desde un script o consola.
3. Clic derecho en `SaveSlotButtons` → **Test: guardar slot 0**.
4. Muévete a otro sitio y vacía/añade objetos.
5. **Test: cargar slot 0**: vuelves a la posición guardada y el inventario recupera su estado.
6. **Dónde está el archivo:** imprime `Application.persistentDataPath` con un `Debug.Log(Application.persistentDataPath)` o búscalo a mano (Windows: `%USERPROFILE%\AppData\LocalLow\<Empresa>\<Producto>`). Ábrelo con un editor de texto: verás el JSON.

### 8.10 Errores comunes

| Síntoma | Causa |
| --- | --- |
| Al cargar, el jugador no se mueve | Falta desactivar el `CharacterController` (ya lo hace el código), o se carga antes de que exista el Player |
| El inventario carga vacío o con ítems nulos | El `ItemDatabase` no tiene todos los `ItemData`, o cambiaste un `id` después de guardar |
| `Restore` no se llama | El `SaveId` cambió entre guardado y carga, o el objeto no estaba registrado (desactivado) |
| `JsonUtility` ignora un campo | El campo es privado sin `[SerializeField]`, es un `Dictionary`, o el tipo no tiene `[Serializable]` |
| Dos objetos con el mismo `SaveId` | Se pisan: usa ids únicos (`"enemy.guard1"`, `"door.red"`) |
| En **WebGL** (itch.io) no persiste | Los archivos del navegador son asíncronos; para jams en web usa `PlayerPrefs.SetString(key, json)` + `PlayerPrefs.Save()` dentro de `SaveManager` en vez de archivos |

### 8.11 Checkpoint

- [ ] Guardas y cargas posición, inventario y flags.
- [ ] El `SaveManager` no tiene ni un `using` de Inventory ni de Movement.
- [ ] Abres el JSON y entiendes qué contiene.

---
