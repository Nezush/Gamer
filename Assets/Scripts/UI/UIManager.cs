using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using PixelFarm.Player;
using PixelFarm.Items;

namespace PixelFarm.UI
{
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("HUD")]
        public Slider healthBar;
        public Slider hungerBar;
        public Slider staminaBar;
        public Image healthFill;
        public Image hungerFill;
        public Text toastText;
        public CanvasGroup toastGroup;
        public GameObject breakProgressBar;
        public Slider breakSlider;

        [Header("Hotbar UI")]
        public GameObject hotbarRoot;
        public HotbarSlotUI[] hotbarSlotUIs;

        [Header("Panels")]
        public GameObject inventoryPanel;
        public GameObject craftingPanel;
        public GameObject mapPanel;
        public GameObject pausePanel;
        public GameObject deathPanel;
        public GameObject mainMenuPanel;

        [Header("Inventory Grid")]
        public Transform inventoryGrid;
        public GameObject inventorySlotPrefab;
        public Transform craftingList;
        public GameObject craftingRecipePrefab;

        [Header("Colors")]
        public Color healthColorHigh = Color.green;
        public Color healthColorLow = Color.red;
        public Color hungerColorFull = new Color(1f, 0.8f, 0.2f);
        public Color hungerColorLow = new Color(1f, 0.3f, 0.1f);

        private bool inventoryOpen;
        private bool craftOpen;
        private bool mapOpen;
        private Coroutine toastCoroutine;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else { Destroy(gameObject); return; }
        }

        void Start()
        {
            if (InventoryManager.Instance != null)
                InventoryManager.Instance.OnInventoryChanged += RefreshInventoryUI;

            SetPanelActive(inventoryPanel, false);
            SetPanelActive(craftingPanel, false);
            SetPanelActive(mapPanel, false);
            SetPanelActive(deathPanel, false);
            if (breakProgressBar) breakProgressBar.SetActive(false);
        }

        void Update()
        {
            UpdateHUD();

            // PC keyboard shortcuts (also works in editor)
            if (Input.GetKeyDown(KeyCode.E)) ToggleInventory();
            if (Input.GetKeyDown(KeyCode.C)) ToggleCraft();
            if (Input.GetKeyDown(KeyCode.M)) ToggleMap();
            if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
        }

        void UpdateHUD()
        {
            var player = PlayerController.Instance;
            if (player == null) return;

            float hp = player.Health / player.maxHealth;
            float hunger = player.Hunger / player.maxHunger;
            float stamina = player.Stamina / player.maxStamina;

            if (healthBar) healthBar.value = hp;
            if (hungerBar) hungerBar.value = hunger;
            if (staminaBar) staminaBar.value = stamina;

            if (healthFill) healthFill.color = Color.Lerp(healthColorLow, healthColorHigh, hp);
            if (hungerFill) hungerFill.color = Color.Lerp(hungerColorLow, hungerColorFull, hunger);
        }

        // ── Panels ─────────────────────────────────────────────────────────

        public void ToggleInventory()
        {
            inventoryOpen = !inventoryOpen;
            SetPanelActive(inventoryPanel, inventoryOpen);
            if (inventoryOpen) RefreshInventoryUI();
        }

        public void ToggleCraft()
        {
            craftOpen = !craftOpen;
            SetPanelActive(craftingPanel, craftOpen);
            if (craftOpen) RefreshCraftingUI();
        }

        public void ToggleMap() { mapOpen = !mapOpen; SetPanelActive(mapPanel, mapOpen); }

        public void TogglePause() { SetPanelActive(pausePanel, !pausePanel?.activeSelf ?? false); }

        public void ShowDeathScreen() { SetPanelActive(deathPanel, true); }

        public void HideDeathScreen() { SetPanelActive(deathPanel, false); }

        void SetPanelActive(GameObject panel, bool active)
        {
            if (panel) panel.SetActive(active);
        }

        // ── Inventory UI ───────────────────────────────────────────────────

        void RefreshInventoryUI()
        {
            RefreshHotbarUI();

            if (!inventoryOpen || inventoryGrid == null) return;

            foreach (Transform child in inventoryGrid)
                Destroy(child.gameObject);

            var inv = InventoryManager.Instance;
            if (inv == null) return;

            for (int r = 0; r < inv.inventoryRows; r++)
                for (int c = 0; c < inv.inventoryCols; c++)
                {
                    var slot = inv.Inventory[r, c];
                    var go = Instantiate(inventorySlotPrefab, inventoryGrid);
                    var ui = go.GetComponent<InventorySlotUI>();
                    if (ui) ui.SetSlot(slot, inv.GetItem(slot.itemId));
                }
        }

        void RefreshHotbarUI()
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return;
            for (int i = 0; i < hotbarSlotUIs.Length && i < inv.hotbarSize; i++)
            {
                var slot = inv.Hotbar[i];
                hotbarSlotUIs[i].SetSlot(slot, inv.GetItem(slot.itemId), i == inv.SelectedSlot);
            }
        }

        void RefreshCraftingUI()
        {
            // Populated from CraftingManager
            CraftingManager.Instance?.PopulateCraftingUI(craftingList, craftingRecipePrefab);
        }

        // ── Break Progress ─────────────────────────────────────────────────

        public void ShowBreakProgress(float t)
        {
            if (breakProgressBar) breakProgressBar.SetActive(true);
            if (breakSlider) breakSlider.value = t;
        }

        public void HideBreakProgress()
        {
            if (breakProgressBar) breakProgressBar.SetActive(false);
            if (breakSlider) breakSlider.value = 0;
        }

        // ── Toast ──────────────────────────────────────────────────────────

        public void ShowToast(string message, float duration = 2f)
        {
            if (toastCoroutine != null) StopCoroutine(toastCoroutine);
            toastCoroutine = StartCoroutine(ToastRoutine(message, duration));
        }

        IEnumerator ToastRoutine(string msg, float dur)
        {
            if (toastText) toastText.text = msg;
            if (toastGroup) { toastGroup.alpha = 1; toastGroup.gameObject.SetActive(true); }
            yield return new WaitForSeconds(dur);
            float t = 0;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                if (toastGroup) toastGroup.alpha = 1 - t * 2;
                yield return null;
            }
            if (toastGroup) toastGroup.gameObject.SetActive(false);
        }
    }

    // ── Slot UI helper ──────────────────────────────────────────────────────

    public class HotbarSlotUI : MonoBehaviour
    {
        public Image background;
        public Image icon;
        public Text countLabel;
        public GameObject selectedHighlight;

        public void SetSlot(InventorySlot slot, ItemDefinition def, bool selected = false)
        {
            if (icon) icon.gameObject.SetActive(!slot.IsEmpty);
            if (!slot.IsEmpty && def?.icon != null) icon.sprite = def.icon;
            if (countLabel)
            {
                countLabel.gameObject.SetActive(!slot.IsEmpty && slot.count > 1);
                countLabel.text = slot.count.ToString();
            }
            if (selectedHighlight) selectedHighlight.SetActive(selected);
        }
    }

    public class InventorySlotUI : MonoBehaviour
    {
        public Image icon;
        public Text countLabel;

        public void SetSlot(InventorySlot slot, ItemDefinition def)
        {
            if (icon) { icon.gameObject.SetActive(!slot.IsEmpty); if (def?.icon != null) icon.sprite = def.icon; }
            if (countLabel) { countLabel.gameObject.SetActive(!slot.IsEmpty && slot.count > 1); countLabel.text = slot.count.ToString(); }
        }
    }
}
