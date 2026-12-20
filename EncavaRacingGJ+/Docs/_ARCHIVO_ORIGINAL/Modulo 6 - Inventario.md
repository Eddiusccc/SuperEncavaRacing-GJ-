## Módulo 6: Inventario

**Objetivo:** un inventario con **lógica pura primero** (sin UI), datos en ScriptableObjects, stackeo, uso de objetos y eventos. La UI viene después como una capa aparte.

### 6.1 Estructura

```
_Framework/Inventory/
  Framework.Inventory.asmdef   (refs: Core, Framework.UI, UnityEngine.UI, Unity.TextMeshPro; namespace: Framework.Inventory)
  ItemData.cs
  ConsumableItem.cs
  IUsable.cs
  ItemStack.cs
  Inventory.cs                 (clase C# pura, sin MonoBehaviour)
  InventoryEvents.cs
  InventoryHolder.cs           (el componente que vive en el jugador)
  ItemPickup.cs                (objeto del mundo que se recoge)
  UI/
    InventoryUI.cs
    InventorySlotView.cs
```

> **Compromiso práctico:** la UI del inventario vive en el mismo assembly para ir rápido. Si luego quieres separarla, crea un `.asmdef` aparte (`Framework.Inventory.UI`) que referencie `Framework.Inventory`.

### 6.2 Los datos: `ItemData`

**`Inventory/ItemData.cs`**

```csharp
using UnityEngine;

namespace Framework.Inventory
{
    [CreateAssetMenu(fileName = "NewItem", menuName = "Framework/Inventory/Item")]
    public class ItemData : ScriptableObject
    {
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField, TextArea] string description;
        [SerializeField] Sprite icon;
        [SerializeField, Min(1)] int maxStack = 1;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public int MaxStack => maxStack;

        // Si no pones id, usa el nombre del asset. El id debe ser único y NO cambiar
        // una vez que tengas partidas guardadas.
        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = name;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `[SerializeField, TextArea]` | Dos atributos juntos: campo privado visible, con caja de texto grande |
| `[Min(1)]` | El Inspector no deja poner menos de 1 |
| `public string Id => id;` | Propiedad de solo lectura que expone el campo privado. Los datos se ven pero no se modifican |
| `OnValidate()` | Unity la llama en el Editor cuando cambias algo en el Inspector. Útil para rellenar o validar valores |

**Por qué un `id` de texto:** cuando guardemos la partida no puedes guardar una referencia al asset; guardas su `id` y luego lo buscas.

### 6.3 Objetos usables

**`Inventory/IUsable.cs`**

```csharp
using UnityEngine;

namespace Framework.Inventory
{
    public interface IUsable
    {
        // Devuelve true si el objeto se gastó
        bool Use(GameObject user);
    }
}
```

**`Inventory/ConsumableItem.cs`**: una poción que cura.

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    [CreateAssetMenu(fileName = "NewConsumable", menuName = "Framework/Inventory/Consumable")]
    public class ConsumableItem : ItemData, IUsable
    {
        [SerializeField] int healAmount = 25;

        public bool Use(GameObject user)
        {
            if (user.TryGetComponent(out IHealable healable))
            {
                healable.Heal(healAmount);
                return true;
            }
            return false;
        }
    }
}
```

Fíjate: `ConsumableItem` cura usando la interfaz **`IHealable`** de Core. No conoce a `Health` ni al jugador. Funciona con cualquier cosa que se pueda curar.

### 6.4 El stack

**`Inventory/ItemStack.cs`**

```csharp
using System;

namespace Framework.Inventory
{
    [Serializable]
    public struct ItemStack
    {
        public ItemData Item;
        public int Amount;

        public bool IsEmpty => Item == null || Amount <= 0;
    }
}
```

### 6.5 La lógica pura: `Inventory`

**`Inventory/Inventory.cs`**

```csharp
using System;
using UnityEngine;

namespace Framework.Inventory
{
    // Clase C# normal: no es un MonoBehaviour, no depende de la escena ni de la UI
    public class Inventory
    {
        readonly ItemStack[] slots;

        public event Action Changed;

        public int Capacity => slots.Length;

        public Inventory(int capacity) => slots = new ItemStack[capacity];

        public ItemStack Get(int index) => slots[index];

        // Devuelve la cantidad que NO cupo (0 = todo entró)
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return amount;

            // 1) Rellenar stacks existentes del mismo objeto
            for (int i = 0; i < slots.Length && amount > 0; i++)
            {
                if (slots[i].IsEmpty || slots[i].Item != item) continue;

                int space = item.MaxStack - slots[i].Amount;
                int moved = Mathf.Min(space, amount);
                slots[i].Amount += moved;
                amount -= moved;
            }

            // 2) Usar huecos vacíos
            for (int i = 0; i < slots.Length && amount > 0; i++)
            {
                if (!slots[i].IsEmpty) continue;

                int moved = Mathf.Min(item.MaxStack, amount);
                slots[i] = new ItemStack { Item = item, Amount = moved };
                amount -= moved;
            }

            Changed?.Invoke();
            return amount;
        }

        public int Count(ItemData item)
        {
            int total = 0;
            foreach (var s in slots)
                if (!s.IsEmpty && s.Item == item) total += s.Amount;
            return total;
        }

        public bool Has(ItemData item, int amount = 1) => Count(item) >= amount;

        // Quita la cantidad indicada; devuelve false (sin quitar nada) si no hay suficiente
        public bool Remove(ItemData item, int amount)
        {
            if (amount <= 0 || !Has(item, amount)) return false;

            for (int i = slots.Length - 1; i >= 0 && amount > 0; i--)
            {
                if (slots[i].IsEmpty || slots[i].Item != item) continue;

                int taken = Mathf.Min(slots[i].Amount, amount);
                slots[i].Amount -= taken;
                amount -= taken;
                if (slots[i].Amount <= 0) slots[i] = default;
            }

            Changed?.Invoke();
            return true;
        }

        // Usa el objeto del slot. Si es consumible y se gastó, resta 1
        public bool Use(int index, GameObject user)
        {
            var stack = slots[index];
            if (stack.IsEmpty) return false;

            if (stack.Item is IUsable usable && usable.Use(user))
            {
                slots[index].Amount--;
                if (slots[index].Amount <= 0) slots[index] = default;
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        // Para restaurar partidas guardadas
        public void Set(int index, ItemData item, int amount)
        {
            slots[index] = (item == null || amount <= 0)
                ? default
                : new ItemStack { Item = item, Amount = amount };
        }

        public void NotifyChanged() => Changed?.Invoke();
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `ItemStack[] slots` | Un array de tamaño fijo: cada posición es un hueco de la mochila |
| `slots[i].Amount += moved` | Modifica el struct **dentro del array** directamente (con arrays esto sí funciona) |
| `default` | El valor "vacío" de cualquier tipo. Para un struct: todos sus campos en `null`/`0` |
| `for (int i = 0; i < n && amount > 0; i++)` | Bucle con una segunda condición para cortar antes si ya no queda nada que meter |
| `stack.Item is IUsable usable` | "¿Este objeto implementa `IUsable`? Si sí, guárdalo en `usable`". Es la forma limpia de comprobar una interfaz |
| `Mathf.Min(a, b)` | El menor de los dos |

**Por qué lógica pura:** puedes probar el inventario sin UI ni escena, y mañana lo usas con un cofre, un enemigo o una tienda.

### 6.6 Eventos del inventario

**`Inventory/InventoryEvents.cs`**

```csharp
using Framework.Core;

namespace Framework.Inventory
{
    // Publicado cada vez que el inventario cambia. Lleva una referencia al inventario
    // para que la UI se dibuje completa a partir de él.
    public readonly struct InventoryChanged
    {
        public readonly Inventory Source;
        public InventoryChanged(Inventory source) => Source = source;
    }

    // La UI pide usar el objeto de un slot (por ejemplo, al hacer clic)
    public readonly struct UseItemRequested
    {
        public readonly int Slot;
        public UseItemRequested(int slot) => Slot = slot;
    }
}
```

(El `using Framework.Core;` no es necesario aquí; puedes quitarlo si el editor lo marca como no usado.)

### 6.7 El componente: `InventoryHolder`

**`Inventory/InventoryHolder.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    public class InventoryHolder : MonoBehaviour
    {
        [SerializeField, Min(1)] int capacity = 12;
        [SerializeField] bool listenToUIRequests = true;   // true solo en el inventario del jugador

        [Header("Pruebas")]
        [SerializeField] ItemData testItem;

        public Inventory Inventory { get; private set; }

        void Awake()
        {
            Inventory = new Inventory(capacity);
            Inventory.Changed += OnInventoryChanged;
        }

        void OnDestroy() => Inventory.Changed -= OnInventoryChanged;

        void OnEnable()
        {
            if (listenToUIRequests) EventBus.Subscribe<UseItemRequested>(OnUseRequested);
        }

        void OnDisable()
        {
            if (listenToUIRequests) EventBus.Unsubscribe<UseItemRequested>(OnUseRequested);
        }

        // Para que la UI reciba el estado inicial (la UI se suscribe en OnEnable)
        void Start() => Inventory.NotifyChanged();

        void OnInventoryChanged() => EventBus.Publish(new InventoryChanged(Inventory));

        void OnUseRequested(UseItemRequested e)
        {
            if (e.Slot >= 0 && e.Slot < Inventory.Capacity)
                Inventory.Use(e.Slot, gameObject);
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

### 6.8 Recoger objetos del mundo (usa `IInteractable`)

**`Inventory/ItemPickup.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] ItemData item;
        [SerializeField, Min(1)] int amount = 1;

        public string Prompt => $"Recoger {item.DisplayName}";

        public void Interact(GameObject who)
        {
            if (!who.TryGetComponent(out InventoryHolder holder)) return;

            int leftover = holder.Inventory.Add(item, amount);
            if (leftover == 0) Destroy(gameObject);
            else amount = leftover;   // lo que no cupo se queda en el suelo
        }
    }
}
```

El objeto necesita un **Collider** (puede ser *Is Trigger*) para que el `Interactor` del módulo 7 lo detecte.

### 6.9 La UI del inventario

**`Inventory/UI/InventorySlotView.cs`**

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Inventory
{
    public class InventorySlotView : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] TMP_Text count;
        [SerializeField] Button button;

        int index;

        public void Init(int slotIndex)
        {
            index = slotIndex;
            button.onClick.AddListener(OnClicked);
        }

        public void Set(ItemStack stack)
        {
            bool has = !stack.IsEmpty;
            icon.enabled = has;
            icon.sprite = has ? stack.Item.Icon : null;
            count.text = has && stack.Amount > 1 ? stack.Amount.ToString() : "";
        }

        void OnClicked() => EventBus.Publish(new UseItemRequested(index));
    }
}
```

**`Inventory/UI/InventoryUI.cs`**

```csharp
using System.Collections.Generic;
using Framework.UI;
using UnityEngine;

namespace Framework.Inventory
{
    public class InventoryUI : EventWidget<InventoryChanged>
    {
        [SerializeField] InventorySlotView slotPrefab;
        [SerializeField] Transform container;   // padre con un Grid Layout Group

        readonly List<InventorySlotView> views = new();

        protected override void OnEvent(InventoryChanged e)
        {
            Inventory inv = e.Source;

            // Crear los slots que falten
            while (views.Count < inv.Capacity)
            {
                var view = Instantiate(slotPrefab, container);
                view.Init(views.Count);
                views.Add(view);
            }

            for (int i = 0; i < views.Count; i++)
                views[i].Set(inv.Get(i));
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Instantiate(prefab, padre)` | Crea una copia del prefab como hijo de `padre` |
| `button.onClick.AddListener(fn)` | Registra por código una función para el clic del botón |
| `stack.Amount.ToString()` | Convierte el número a texto |
| `while (cond) { ... }` | Repite mientras la condición sea verdadera |
| `Grid Layout Group` | Componente de UI que ordena a sus hijos en cuadrícula automáticamente |

**Montar la UI:**

1. Un panel `InventoryPanel` (con `CanvasGroup` y script `UIScreen` si quieres abrirlo con el `ScreenManager`; o déjalo siempre visible mientras practicas).
2. Dentro, un objeto `Slots` con **Grid Layout Group** (Cell Size 80x80, Spacing 8).
3. Prefab `SlotView`: un `Button` con un hijo `Icon` (Image) y un hijo `Count` (TMP). Añade `InventorySlotView` y arrastra Icon, Count y Button.
4. Añade `InventoryUI` al panel: arrastra el prefab y el contenedor `Slots`.

> **Regla de oro de la UI:** el panel debe estar **activo** para recibir eventos. Si necesitas abrir y cerrar, usa `CanvasGroup` (como `UIScreen`), no `SetActive(false)`.

### 6.10 Prueba: `Inventory_Demo`

1. Crea 3 `ItemData` (*Create → Framework → Inventory → Item*): `Llave` (maxStack 1), `Moneda` (maxStack 99), y un `ConsumableItem` `Pocion` (maxStack 5, healAmount 25). Dales un sprite.
2. En el Player: `InventoryHolder` con **Test Item = Moneda**, y `Health`.
3. Monta la UI como arriba.
4. Play → clic derecho en `InventoryHolder` → **Test: añadir 3**: aparecen 3 monedas en un slot.
5. Repítelo varias veces: el stack se llena hasta 99 y luego abre otro slot.
6. Cambia el Test Item a `Pocion`, añádela, resta vida con `Health → Test: recibir 10 de daño` y **haz clic en la poción**: la vida sube y la cantidad baja.

### 6.11 Errores comunes

| Síntoma | Causa |
| --- | --- |
| La UI no muestra nada al empezar | El panel estaba desactivado cuando se publicó el evento inicial, o falta `InventoryHolder` en la escena |
| Un clic en la poción no hace nada | `listenToUIRequests` desactivado, o el Player no tiene `Health` (no es `IHealable`) |
| Todos los inventarios reaccionan al clic | Solo uno (el del jugador) debe tener `listenToUIRequests` activo |
| `NullReferenceException` en `Add` | `Inventory` se crea en `Awake`; no lo uses antes (por ejemplo desde otro `Awake`) |
| El ítem no aparece con icono | El `ItemData` no tiene sprite asignado |

### 6.12 Checkpoint

- [ ] El inventario funciona por completo sin UI (pruébalo con logs).
- [ ] Stackeo, rellenado de huecos y objetos sobrantes funcionan.
- [ ] La poción cura al Player a través de `IHealable`, sin que el inventario conozca a `Health`.

---
