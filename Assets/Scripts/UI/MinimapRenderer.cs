using UnityEngine;
using UnityEngine.UI;
using PixelFarm.World;
using PixelFarm.Player;

namespace PixelFarm.UI
{
    [RequireComponent(typeof(RawImage))]
    public class MinimapRenderer : MonoBehaviour
    {
        [Header("Minimap Settings")]
        public int mapWidth = 128;
        public int mapHeight = 64;
        public float updateInterval = 1f;
        public RectTransform playerDot;
        public RectTransform minimapFrame;

        private Texture2D mapTexture;
        private RawImage rawImage;
        private float updateTimer;
        private bool dirty = true;

        static readonly Color32 COL_AIR   = new Color32(100, 150, 220, 255);
        static readonly Color32 COL_GRASS  = new Color32(80, 160, 60, 255);
        static readonly Color32 COL_DIRT   = new Color32(140, 100, 60, 255);
        static readonly Color32 COL_STONE  = new Color32(130, 130, 130, 255);
        static readonly Color32 COL_WOOD   = new Color32(100, 70, 40, 255);
        static readonly Color32 COL_LEAVES = new Color32(50, 130, 50, 220);
        static readonly Color32 COL_WATER  = new Color32(60, 120, 200, 200);
        static readonly Color32 COL_SAND   = new Color32(220, 200, 130, 255);
        static readonly Color32 COL_ORE    = new Color32(180, 160, 60, 255);

        void Start()
        {
            rawImage = GetComponent<RawImage>();
            mapTexture = new Texture2D(mapWidth, mapHeight, TextureFormat.RGBA32, false);
            mapTexture.filterMode = FilterMode.Point;
            rawImage.texture = mapTexture;
            GenerateFullMap();
        }

        void Update()
        {
            updateTimer -= Time.deltaTime;
            if (updateTimer <= 0 || dirty)
            {
                updateTimer = updateInterval;
                dirty = false;
                UpdatePlayerDot();
            }
        }

        public void GenerateFullMap()
        {
            var wg = WorldGenerator.Instance;
            if (wg == null) return;

            float scaleX = (float)wg.worldWidth / mapWidth;
            float scaleY = (float)wg.worldHeight / mapHeight;
            var pixels = new Color32[mapWidth * mapHeight];

            for (int mx = 0; mx < mapWidth; mx++)
            {
                for (int my = 0; my < mapHeight; my++)
                {
                    int wx = (int)(mx * scaleX);
                    int wy = (int)(my * scaleY);

                    // Find topmost solid block
                    Color32 col = COL_AIR;
                    for (int sy = (int)((my + 1) * scaleY) - 1; sy >= wy; sy--)
                    {
                        int b = wg.GetBlock(wx, sy);
                        if (b > WorldGenerator.AIR)
                        {
                            col = BlockToColor(b);
                            break;
                        }
                    }
                    pixels[my * mapWidth + mx] = col;
                }
            }

            mapTexture.SetPixels32(pixels);
            mapTexture.Apply();
        }

        Color32 BlockToColor(int blockId)
        {
            switch (blockId)
            {
                case WorldGenerator.GRASS: return COL_GRASS;
                case WorldGenerator.DIRT: return COL_DIRT;
                case WorldGenerator.STONE: return COL_STONE;
                case WorldGenerator.WOOD: return COL_WOOD;
                case WorldGenerator.LEAVES: return COL_LEAVES;
                case WorldGenerator.WATER: return COL_WATER;
                case WorldGenerator.SAND: return COL_SAND;
                case WorldGenerator.ORE_IRON:
                case WorldGenerator.ORE_COAL: return COL_ORE;
                default: return COL_STONE;
            }
        }

        void UpdatePlayerDot()
        {
            if (playerDot == null || PlayerController.Instance == null) return;
            var wg = WorldGenerator.Instance;
            if (wg == null) return;

            Vector3 pos = PlayerController.Instance.GetPosition();
            float nx = pos.x / wg.worldWidth;
            float ny = pos.y / wg.worldHeight;

            var rect = minimapFrame.rect;
            playerDot.anchoredPosition = new Vector2(nx * rect.width, ny * rect.height);
        }

        public void MarkDirty() => dirty = true;
    }
}
