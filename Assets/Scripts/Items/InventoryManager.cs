using UnityEngine;
using System.Collections.Generic;
using PixelFarm.World;

namespace PixelFarm.Items
{
    [System.Serializable]
    public class ItemDefinition
    {
        public string id;
        public string displayName;
        public Sprite icon;
        public ItemType type;
        public int maxStack = 64;
        public int blockId = -1;          // If placeable
        public float hungerRestore = 0;   // If edible
        public float healthRestore = 0;
        public string[] craftRecipeIds;
    }

    public enum ItemType { Block, Tool, Food, Material, Weapon, Armor }

    [System.Serializable]
    public class InventorySlot
    {
        public string itemId;
        public int count;

        public bool IsEmpty => string.IsNullOrEmpty(itemId) || count <= 0;

        public void Clear() { itemId = null; count = 0; }

        public InventorySlot Clone() => new InventorySlot { itemId = itemId, count = count };
    }

    public class InventoryManager : MonoBehaviour
    {
        public static InventoryManager Instance { get; private set; }

        [Header("Inventory")]
        public int hotbarSize = 8;
        public int inventoryRows = 4;
        public int inventoryCols = 8;

        [Header("Item Definitions")]
        public ItemDefinition[] allItems;

        public InventorySlot[] Hotbar { get; private set; }
        public InventorySlot[,] Inventory { get; private set; }
        public int SelectedSlot { get; private set; }

        private Dictionary<string, ItemDefinition> itemLookup = new Dictionary<string, ItemDefinition>();

        // Events
        public event System.Action OnInventoryChanged;
        public event System.Action<int> OnSelectedSlotChanged;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else { Destroy(gameObject); return; }

            Hotbar = new InventorySlot[hotbarSize];
            for (int i = 0; i < hotbarSize; i++) Hotbar[i] = new InventorySlot();

            Inventory = new InventorySlot[inventoryRows, inventoryCols];
            for (int r = 0; r < inventoryRows; r++)
                for (int c = 0; c < inventoryCols; c++)
                    Inventory[r, c] = new InventorySlot();

            foreach (var item in allItems)
                if (item != null) itemLookup[item.id] = item;
        }

        // ── Item Adding ────────────────────────────────────────────────────

        public bool AddItem(string itemId, int count = 1)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return false;

            var def = GetItem(itemId);
            if (def == null) return false;

            int remaining = count;

            // Try to stack in hotbar
            remaining = StackInSlots(Hotbar, itemId, remaining, def.maxStack);
            if (remaining <= 0) { Notify(); return true; }

            // Try to stack in inventory
            for (int r = 0; r < inventoryRows && remaining > 0; r++)
            {
                var row = GetInventoryRow(r);
                remaining = StackInSlots(row, itemId, remaining, def.maxStack);
            }

            // Try empty slots
            if (remaining > 0)
            {
                remaining = FillEmptySlots(Hotbar, itemId, remaining, def.maxStack);
                for (int r = 0; r < inventoryRows && remaining > 0; r++)
                {
                    var row = GetInventoryRow(r);
                    remaining = FillEmptySlots(row, itemId, remaining, def.maxStack);
                }
            }

            Notify();
            return remaining < count;
        }

        int StackInSlots(InventorySlot[] slots, string itemId, int count, int maxStack)
        {
            foreach (var slot in slots)
                if (slot.itemId == itemId && slot.count < maxStack)
                {
                    int add = Mathf.Min(count, maxStack - slot.count);
                    slot.count += add;
                    count -= add;
                    if (count <= 0) return 0;
                }
            return count;
        }

        int FillEmptySlots(InventorySlot[] slots, string itemId, int count, int maxStack)
        {
            foreach (var slot in slots)
                if (slot.IsEmpty)
                {
                    int add = Mathf.Min(count, maxStack);
                    slot.itemId = itemId;
                    slot.count = add;
                    count -= add;
                    if (count <= 0) return 0;
                }
            return count;
        }

        public bool ConsumeItem(string itemId, int count = 1)
        {
            int need = count;
            foreach (var slot in Hotbar)
            {
                if (slot.itemId != itemId) continue;
                int take = Mathf.Min(need, slot.count);
                slot.count -= take;
                if (slot.count <= 0) slot.Clear();
                need -= take;
                if (need <= 0) break;
            }
            if (need > 0)
                for (int r = 0; r < inventoryRows && need > 0; r++)
                    foreach (var slot in GetInventoryRow(r))
                    {
                        if (slot.itemId != itemId) continue;
                        int take = Mathf.Min(need, slot.count);
                        slot.count -= take;
                        if (slot.count <= 0) slot.Clear();
                        need -= take;
                        if (need <= 0) break;
                    }

            Notify();
            return need <= 0;
        }

        public void ConsumeSelectedItem(int count = 1)
        {
            var slot = Hotbar[SelectedSlot];
            if (slot.IsEmpty) return;
            slot.count -= count;
            if (slot.count <= 0) slot.Clear();
            Notify();
        }

        public int CountItem(string itemId)
        {
            int total = 0;
            foreach (var s in Hotbar) if (s.itemId == itemId) total += s.count;
            for (int r = 0; r < inventoryRows; r++)
                foreach (var s in GetInventoryRow(r)) if (s.itemId == itemId) total += s.count;
            return total;
        }

        public void SelectSlot(int idx)
        {
            SelectedSlot = Mathf.Clamp(idx, 0, hotbarSize - 1);
            OnSelectedSlotChanged?.Invoke(SelectedSlot);
        }

        public int GetSelectedBlockId()
        {
            var slot = Hotbar[SelectedSlot];
            if (slot.IsEmpty) return -1;
            var def = GetItem(slot.itemId);
            return def?.blockId ?? -1;
        }

        public InventorySlot GetSelectedSlot() => Hotbar[SelectedSlot];

        public ItemDefinition GetItem(string id) =>
            itemLookup.TryGetValue(id, out var def) ? def : null;

        // ── Crafting ───────────────────────────────────────────────────────

        public bool CanCraft(CraftingRecipe recipe)
        {
            foreach (var req in recipe.requirements)
                if (CountItem(req.itemId) < req.count) return false;
            return true;
        }

        public bool TryCraft(CraftingRecipe recipe)
        {
            if (!CanCraft(recipe)) return false;
            foreach (var req in recipe.requirements)
                ConsumeItem(req.itemId, req.count);
            AddItem(recipe.resultItemId, recipe.resultCount);
            return true;
        }

        // ── Serialisation ──────────────────────────────────────────────────

        public InventoryData Serialize()
        {
            var data = new InventoryData();
            data.hotbar = new SlotData[hotbarSize];
            for (int i = 0; i < hotbarSize; i++)
                data.hotbar[i] = new SlotData { itemId = Hotbar[i].itemId, count = Hotbar[i].count };

            data.inventory = new SlotData[inventoryRows * inventoryCols];
            for (int r = 0; r < inventoryRows; r++)
                for (int c = 0; c < inventoryCols; c++)
                    data.inventory[r * inventoryCols + c] = new SlotData { itemId = Inventory[r, c].itemId, count = Inventory[r, c].count };

            return data;
        }

        public void Deserialize(InventoryData data)
        {
            if (data.hotbar != null)
                for (int i = 0; i < Mathf.Min(hotbarSize, data.hotbar.Length); i++)
                {
                    Hotbar[i].itemId = data.hotbar[i].itemId;
                    Hotbar[i].count = data.hotbar[i].count;
                }

            if (data.inventory != null)
                for (int r = 0; r < inventoryRows; r++)
                    for (int c = 0; c < inventoryCols; c++)
                    {
                        int idx = r * inventoryCols + c;
                        if (idx >= data.inventory.Length) continue;
                        Inventory[r, c].itemId = data.inventory[idx].itemId;
                        Inventory[r, c].count = data.inventory[idx].count;
                    }

            Notify();
        }

        InventorySlot[] GetInventoryRow(int r)
        {
            var row = new InventorySlot[inventoryCols];
            for (int c = 0; c < inventoryCols; c++) row[c] = Inventory[r, c];
            return row;
        }

        void Notify() => OnInventoryChanged?.Invoke();
    }

    // ── Data classes ────────────────────────────────────────────────────────

    [System.Serializable]
    public class SlotData { public string itemId; public int count; }

    [System.Serializable]
    public class InventoryData { public SlotData[] hotbar; public SlotData[] inventory; }

    [System.Serializable]
    public class CraftingRecipe
    {
        public string id;
        public string displayName;
        public RecipeRequirement[] requirements;
        public string resultItemId;
        public int resultCount = 1;
        public bool needsCraftingTable;
    }

    [System.Serializable]
    public class RecipeRequirement { public string itemId; public int count; }
}
