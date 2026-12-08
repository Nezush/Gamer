using UnityEngine;
using System.Collections.Generic;
using PixelFarm.World;

namespace PixelFarm.World
{
    public class ChunkRenderer : MonoBehaviour
    {
        public static ChunkRenderer Instance { get; private set; }

        [Header("Chunk Settings")]
        public int chunkSize = 16;
        public int renderDistance = 5;
        public GameObject blockPrefab;
        public Sprite[] blockSprites; // indexed by block ID
        public Material blockMaterial;

        [Header("Block Colors (Fallback)")]
        public Color[] blockColors;

        private Dictionary<Vector2Int, Chunk> activeChunks = new Dictionary<Vector2Int, Chunk>();
        private Queue<Vector2Int> chunksToLoad = new Queue<Vector2Int>();
        private Queue<Vector2Int> chunksToUnload = new Queue<Vector2Int>();
        private Transform playerTransform;
        private Vector2Int lastPlayerChunk;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        void Start()
        {
            playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;
        }

        void Update()
        {
            if (playerTransform == null) return;
            UpdateChunks();
            ProcessChunkQueue();
        }

        void UpdateChunks()
        {
            Vector2Int playerChunk = WorldToChunk(playerTransform.position);
            if (playerChunk == lastPlayerChunk) return;
            lastPlayerChunk = playerChunk;

            var needed = new HashSet<Vector2Int>();
            for (int dx = -renderDistance; dx <= renderDistance; dx++)
                for (int dy = -renderDistance; dy <= renderDistance; dy++)
                    needed.Add(new Vector2Int(playerChunk.x + dx, playerChunk.y + dy));

            foreach (var c in needed)
                if (!activeChunks.ContainsKey(c)) chunksToLoad.Enqueue(c);

            var toRemove = new List<Vector2Int>();
            foreach (var kv in activeChunks)
                if (!needed.Contains(kv.Key)) toRemove.Add(kv.Key);
            foreach (var c in toRemove) chunksToUnload.Enqueue(c);
        }

        void ProcessChunkQueue()
        {
            int loadPerFrame = 2;
            while (chunksToLoad.Count > 0 && loadPerFrame-- > 0)
            {
                Vector2Int coord = chunksToLoad.Dequeue();
                if (!activeChunks.ContainsKey(coord)) LoadChunk(coord);
            }
            if (chunksToUnload.Count > 0)
            {
                Vector2Int coord = chunksToUnload.Dequeue();
                if (activeChunks.ContainsKey(coord)) UnloadChunk(coord);
            }
        }

        void LoadChunk(Vector2Int coord)
        {
            var chunk = new Chunk(coord, chunkSize, this.transform);
            chunk.Build(blockSprites, blockColors);
            activeChunks[coord] = chunk;
        }

        void UnloadChunk(Vector2Int coord)
        {
            if (activeChunks.TryGetValue(coord, out var chunk))
            {
                chunk.Destroy();
                activeChunks.Remove(coord);
            }
        }

        public void RefreshBlock(int worldX, int worldY)
        {
            Vector2Int chunkCoord = WorldToChunk(new Vector2(worldX, worldY));
            if (activeChunks.TryGetValue(chunkCoord, out var chunk))
                chunk.RefreshBlock(worldX, worldY, blockSprites, blockColors);
        }

        public void ForceRefreshChunk(Vector2Int coord)
        {
            if (activeChunks.TryGetValue(coord, out var chunk))
                chunk.Build(blockSprites, blockColors);
        }

        public Vector2Int WorldToChunk(Vector2 worldPos)
        {
            return new Vector2Int(
                Mathf.FloorToInt(worldPos.x / chunkSize),
                Mathf.FloorToInt(worldPos.y / chunkSize));
        }
    }

    public class Chunk
    {
        Vector2Int coord;
        int size;
        Transform parent;
        GameObject chunkRoot;
        Dictionary<Vector2Int, GameObject> blockObjects = new Dictionary<Vector2Int, GameObject>();

        public Chunk(Vector2Int coord, int size, Transform parent)
        {
            this.coord = coord;
            this.size = size;
            this.parent = parent;
        }

        public void Build(Sprite[] sprites, Color[] colors)
        {
            if (chunkRoot == null)
            {
                chunkRoot = new GameObject($"Chunk_{coord.x}_{coord.y}");
                chunkRoot.transform.parent = parent;
            }

            var wg = WorldGenerator.Instance;
            int startX = coord.x * size;
            int startY = coord.y * size;

            // Clear old blocks
            foreach (var go in blockObjects.Values)
                if (go) Object.Destroy(go);
            blockObjects.Clear();

            for (int dx = 0; dx < size; dx++)
            {
                for (int dy = 0; dy < size; dy++)
                {
                    int wx = startX + dx;
                    int wy = startY + dy;
                    int blockId = wg.GetBlock(wx, wy);
                    if (blockId <= WorldGenerator.AIR) continue;

                    // Face culling: skip fully surrounded blocks
                    if (IsSurrounded(wx, wy)) continue;

                    var localPos = new Vector2Int(dx, dy);
                    CreateBlockObject(wx, wy, blockId, sprites, colors, localPos);
                }
            }
        }

        bool IsSurrounded(int x, int y)
        {
            var wg = WorldGenerator.Instance;
            return wg.IsSolid(x + 1, y) && wg.IsSolid(x - 1, y) &&
                   wg.IsSolid(x, y + 1) && wg.IsSolid(x, y - 1);
        }

        void CreateBlockObject(int wx, int wy, int blockId, Sprite[] sprites, Color[] colors, Vector2Int local)
        {
            var go = new GameObject($"Block_{wx}_{wy}");
            go.transform.parent = chunkRoot.transform;
            go.transform.position = new Vector3(wx, wy, GetZOffset(blockId));

            var sr = go.AddComponent<SpriteRenderer>();
            if (sprites != null && blockId < sprites.Length && sprites[blockId] != null)
                sr.sprite = sprites[blockId];
            else
            {
                sr.sprite = CreatePixelSprite(blockId, colors);
            }

            sr.sortingOrder = wy * -1;
            sr.material = new Material(Shader.Find("Sprites/Default"));

            // Shadow for 2.5D depth effect
            if (blockId != WorldGenerator.WATER)
            {
                var shadow = new GameObject("Shadow");
                shadow.transform.parent = go.transform;
                shadow.transform.localPosition = new Vector3(0.05f, -0.05f, 0.01f);
                var shadowSr = shadow.AddComponent<SpriteRenderer>();
                shadowSr.sprite = sr.sprite;
                shadowSr.color = new Color(0, 0, 0, 0.25f);
                shadowSr.sortingOrder = sr.sortingOrder - 1;
            }

            blockObjects[local] = go;
        }

        float GetZOffset(int blockId)
        {
            switch (blockId)
            {
                case WorldGenerator.WATER: return 0.5f;
                case WorldGenerator.LEAVES: return -0.1f;
                default: return 0f;
            }
        }

        Sprite CreatePixelSprite(int blockId, Color[] colors)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color c = (colors != null && blockId < colors.Length) ? colors[blockId] : Color.magenta;
            var pixels = new Color[256];
            for (int i = 0; i < 256; i++) pixels[i] = c;

            // Simple pixel border
            for (int x = 0; x < 16; x++)
            {
                pixels[x] = Color.Lerp(c, Color.black, 0.3f);
                pixels[x + 15 * 16] = Color.Lerp(c, Color.black, 0.3f);
            }
            for (int y = 0; y < 16; y++)
            {
                pixels[y * 16] = Color.Lerp(c, Color.black, 0.3f);
                pixels[y * 16 + 15] = Color.Lerp(c, Color.black, 0.3f);
            }

            // Top face lighter (2.5D effect)
            for (int x = 1; x < 15; x++)
                pixels[15 * 16 + x] = Color.Lerp(c, Color.white, 0.3f);

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        }

        public void RefreshBlock(int wx, int wy, Sprite[] sprites, Color[] colors)
        {
            int dx = wx - coord.x * size;
            int dy = wy - coord.y * size;
            var local = new Vector2Int(dx, dy);

            if (blockObjects.TryGetValue(local, out var old))
            {
                Object.Destroy(old);
                blockObjects.Remove(local);
            }

            int blockId = WorldGenerator.Instance.GetBlock(wx, wy);
            if (blockId > WorldGenerator.AIR)
                CreateBlockObject(wx, wy, blockId, sprites, colors, local);
        }

        public void Destroy()
        {
            if (chunkRoot) Object.Destroy(chunkRoot);
        }
    }
}
