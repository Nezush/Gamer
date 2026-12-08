using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using PixelFarm.Items;

namespace PixelFarm.Items
{
    public class CraftingManager : MonoBehaviour
    {
        public static CraftingManager Instance { get; private set; }

        [Header("Recipes")]
        public CraftingRecipe[] allRecipes;

        private bool atCraftingTable;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        public void SetAtCraftingTable(bool val) => atCraftingTable = val;

        public List<CraftingRecipe> GetAvailableRecipes()
        {
            var list = new List<CraftingRecipe>();
            foreach (var r in allRecipes)
                if (!r.needsCraftingTable || atCraftingTable) list.Add(r);
            return list;
        }

        public void PopulateCraftingUI(Transform container, GameObject prefab)
        {
            if (container == null || prefab == null) return;
            foreach (Transform c in container) Destroy(c.gameObject);

            var inv = InventoryManager.Instance;
            var recipes = GetAvailableRecipes();

            foreach (var recipe in recipes)
            {
                var go = Instantiate(prefab, container);
                var label = go.GetComponentInChildren<Text>();
                if (label) label.text = recipe.displayName;

                var canCraft = inv.CanCraft(recipe);
                var btn = go.GetComponent<Button>();
                if (btn)
                {
                    btn.interactable = canCraft;
                    var r = recipe; // closure
                    btn.onClick.AddListener(() => OnCraftClicked(r));
                }

                // Ingredient display
                var reqText = go.transform.Find("Requirements")?.GetComponent<Text>();
                if (reqText)
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var req in recipe.requirements)
                    {
                        int has = inv.CountItem(req.itemId);
                        string color = has >= req.count ? "green" : "red";
                        sb.AppendLine($"<color={color}>{req.itemId}: {has}/{req.count}</color>");
                    }
                    reqText.text = sb.ToString();
                }
            }
        }

        void OnCraftClicked(CraftingRecipe recipe)
        {
            bool success = InventoryManager.Instance.TryCraft(recipe);
            if (success)
                UI.UIManager.Instance?.ShowToast($"Crafted: {recipe.displayName}");
            else
                UI.UIManager.Instance?.ShowToast("Not enough materials!");
        }
    }
}
