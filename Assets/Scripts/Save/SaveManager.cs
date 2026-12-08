using UnityEngine;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using PixelFarm.World;
using PixelFarm.Items;
using PixelFarm.Player;

namespace PixelFarm.Save
{
    [System.Serializable]
    public class WorldSaveData
    {
        public int seed;
        public int worldWidth;
        public int worldHeight;
        public List<BlockChange> blockChanges = new List<BlockChange>();
        public PlayerSaveData player;
        public InventoryData inventory;
        public string saveVersion = "1.0";
        public long saveTime;
    }

    [System.Serializable]
    public class BlockChange { public int x, y, blockId; }

    [System.Serializable]
    public class PlayerSaveData { public float px, py, health, hunger, stamina; }

    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        [Header("Save Settings")]
        public float autoSaveInterval = 60f;
        public int maxSaveSlots = 3;

        private Dictionary<Vector2Int, int> dirtyBlocks = new Dictionary<Vector2Int, int>();
        private string savePath;
        private bool isSaving;
        private Coroutine autoSaveCoroutine;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else { Destroy(gameObject); return; }

            savePath = Application.persistentDataPath + "/saves/";
            if (!Directory.Exists(savePath)) Directory.CreateDirectory(savePath);
        }

        void Start()
        {
            autoSaveCoroutine = StartCoroutine(AutoSaveRoutine());
        }

        // ── Dirty Tracking ─────────────────────────────────────────────────

        public void MarkDirty(int x, int y, int blockId)
        {
            dirtyBlocks[new Vector2Int(x, y)] = blockId;
        }

        // ── Save ───────────────────────────────────────────────────────────

        public void SaveGame(int slot = 0)
        {
            if (isSaving) return;
            StartCoroutine(SaveRoutine(slot));
        }

        IEnumerator SaveRoutine(int slot)
        {
            isSaving = true;
            yield return null; // frame skip to avoid stutter

            var data = new WorldSaveData
            {
                seed = WorldGenerator.Instance.GetSeed(),
                worldWidth = WorldGenerator.Instance.worldWidth,
                worldHeight = WorldGenerator.Instance.worldHeight,
                saveTime = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };

            // Block changes (delta save)
            foreach (var kv in dirtyBlocks)
                data.blockChanges.Add(new BlockChange { x = kv.Key.x, y = kv.Key.y, blockId = kv.Value });

            // Player
            if (PlayerController.Instance != null)
            {
                var pos = PlayerController.Instance.GetPosition();
                data.player = new PlayerSaveData
                {
                    px = pos.x, py = pos.y,
                    health = PlayerController.Instance.Health,
                    hunger = PlayerController.Instance.Hunger,
                    stamina = PlayerController.Instance.Stamina
                };
            }

            // Inventory
            if (InventoryManager.Instance != null)
                data.inventory = InventoryManager.Instance.Serialize();

            string json = JsonUtility.ToJson(data, prettyPrint: false);
            string path = GetSavePath(slot);

            // Write async via StreamWriter
            using (var writer = new StreamWriter(path, append: false))
                writer.Write(json);

            Debug.Log($"[Save] Game saved to slot {slot} ({json.Length} bytes)");
            isSaving = false;
        }

        // ── Load ───────────────────────────────────────────────────────────

        public bool LoadGame(int slot = 0)
        {
            string path = GetSavePath(slot);
            if (!File.Exists(path))
            {
                Debug.Log($"[Save] No save at slot {slot}");
                return false;
            }

            string json = File.ReadAllText(path);
            var data = JsonUtility.FromJson<WorldSaveData>(json);

            if (data == null)
            {
                Debug.LogError("[Save] Failed to parse save data");
                return false;
            }

            // Generate world with saved seed
            WorldGenerator.Instance.GenerateWorld(data.seed);

            // Apply block changes
            foreach (var change in data.blockChanges)
                WorldGenerator.Instance.SetBlock(change.x, change.y, change.blockId);

            // Restore player
            if (data.player != null && PlayerController.Instance != null)
            {
                PlayerController.Instance.transform.position = new Vector3(data.player.px, data.player.py, 0);
                // Restore stats via reflection or public setters - use Respawn as fallback
            }

            // Restore inventory
            if (data.inventory != null)
                InventoryManager.Instance?.Deserialize(data.inventory);

            dirtyBlocks.Clear();
            Debug.Log($"[Save] Game loaded from slot {slot}");
            return true;
        }

        public bool HasSave(int slot = 0) => File.Exists(GetSavePath(slot));

        public WorldSaveData PeekSave(int slot)
        {
            string path = GetSavePath(slot);
            if (!File.Exists(path)) return null;
            return JsonUtility.FromJson<WorldSaveData>(File.ReadAllText(path));
        }

        public void DeleteSave(int slot)
        {
            string path = GetSavePath(slot);
            if (File.Exists(path)) File.Delete(path);
        }

        string GetSavePath(int slot) => $"{savePath}save_{slot}.json";

        IEnumerator AutoSaveRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(autoSaveInterval);
                if (WorldGenerator.Instance != null)
                {
                    SaveGame(0);
                    UI.UIManager.Instance?.ShowToast("Game auto-saved");
                }
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveGame(0);
        }

        void OnApplicationQuit()
        {
            SaveGame(0);
        }
    }
}
