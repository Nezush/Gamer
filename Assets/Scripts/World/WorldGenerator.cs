using UnityEngine;
using System.Collections.Generic;

namespace PixelFarm.World
{
    public enum BiomeType { Forest, Plains, Desert, Snow }

    [System.Serializable]
    public class BlockData
    {
        public int id;
        public string name;
        public bool isSolid;
        public bool isBreakable;
        public int hardness; // hits to break
        public string dropItemId;
        public Color32 minimapColor;
    }

    public class WorldGenerator : MonoBehaviour
    {
        public static WorldGenerator Instance { get; private set; }

        [Header("World Settings")]
        public int worldWidth = 256;
        public int worldHeight = 128;
        public int seed = 0;
        public float noiseScale = 0.05f;

        [Header("Generation Params")]
        public int surfaceLevel = 60;
        public int stoneLevel = 45;
        public int caveThreshold = 30;

        [Header("Block Definitions")]
        public BlockData[] blockDefinitions;

        // Block IDs
        public const int AIR = 0;
        public const int GRASS = 1;
        public const int DIRT = 2;
        public const int STONE = 3;
        public const int WOOD = 4;
        public const int LEAVES = 5;
        public const int SAND = 6;
        public const int WATER = 7;
        public const int ORE_IRON = 8;
        public const int ORE_COAL = 9;
        public const int PLANKS = 10;
        public const int CRAFTING_TABLE = 11;
        public const int FURNACE = 12;
        public const int CHEST = 13;
        public const int SNOW = 14;
        public const int ICE = 15;

        private int[,] worldData;
        private bool[,] liquidMap;
        private System.Random rng;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        public void GenerateWorld(int worldSeed = -1)
        {
            seed = worldSeed == -1 ? Random.Range(0, 99999) : worldSeed;
            rng = new System.Random(seed);
            worldData = new int[worldWidth, worldHeight];
            liquidMap = new bool[worldWidth, worldHeight];

            GenerateTerrain();
            GenerateCaves();
            GenerateOres();
            GenerateTrees();
            GenerateWater();
            GenerateStructures();
        }

        void GenerateTerrain()
        {
            float offsetX = (float)rng.NextDouble() * 10000f;

            for (int x = 0; x < worldWidth; x++)
            {
                float nx = x * noiseScale + offsetX;
                float heightNoise = Mathf.PerlinNoise(nx, 0f);
                float mountainNoise = Mathf.PerlinNoise(nx * 0.3f, 1000f);
                float height = surfaceLevel + (int)(heightNoise * 20f) + (int)(mountainNoise * 15f);
                height = Mathf.Clamp(height, 10, worldHeight - 10);

                for (int y = 0; y < worldHeight; y++)
                {
                    if (y > height) worldData[x, y] = AIR;
                    else if (y == (int)height) worldData[x, y] = GRASS;
                    else if (y > height - 5) worldData[x, y] = DIRT;
                    else if (y > stoneLevel) worldData[x, y] = DIRT;
                    else worldData[x, y] = STONE;
                }
            }
        }

        void GenerateCaves()
        {
            float caveOffsetX = (float)rng.NextDouble() * 10000f;
            float caveOffsetY = (float)rng.NextDouble() * 10000f;

            for (int x = 0; x < worldWidth; x++)
            {
                for (int y = 0; y < stoneLevel; y++)
                {
                    float caveNoise = Mathf.PerlinNoise(
                        x * 0.08f + caveOffsetX,
                        y * 0.08f + caveOffsetY);

                    if (caveNoise > 0.65f && worldData[x, y] != AIR)
                        worldData[x, y] = AIR;
                }
            }
        }

        void GenerateOres()
        {
            int ironVeins = worldWidth / 8;
            int coalVeins = worldWidth / 5;

            for (int i = 0; i < coalVeins; i++)
            {
                int vx = rng.Next(0, worldWidth);
                int vy = rng.Next(5, stoneLevel);
                PlaceOreVein(vx, vy, ORE_COAL, 4 + rng.Next(0, 4));
            }

            for (int i = 0; i < ironVeins; i++)
            {
                int vx = rng.Next(0, worldWidth);
                int vy = rng.Next(5, stoneLevel - 10);
                PlaceOreVein(vx, vy, ORE_IRON, 3 + rng.Next(0, 3));
            }
        }

        void PlaceOreVein(int cx, int cy, int oreId, int size)
        {
            for (int i = 0; i < size; i++)
            {
                int ox = cx + rng.Next(-2, 3);
                int oy = cy + rng.Next(-2, 3);
                if (IsInBounds(ox, oy) && worldData[ox, oy] == STONE)
                    worldData[ox, oy] = oreId;
            }
        }

        void GenerateTrees()
        {
            for (int x = 5; x < worldWidth - 5; x += rng.Next(3, 7))
            {
                int surfaceY = GetSurfaceY(x);
                if (surfaceY < 0 || worldData[x, surfaceY] != GRASS) continue;
                if (rng.NextDouble() > 0.6f) continue;

                int treeHeight = 4 + rng.Next(0, 4);
                PlaceTree(x, surfaceY + 1, treeHeight);
            }
        }

        void PlaceTree(int x, int baseY, int height)
        {
            for (int y = baseY; y < baseY + height && y < worldHeight; y++)
                worldData[x, y] = WOOD;

            int leafRadius = 2;
            int topY = baseY + height;
            for (int ly = topY - 2; ly <= topY + 1; ly++)
            {
                for (int lx = x - leafRadius; lx <= x + leafRadius; lx++)
                {
                    if (!IsInBounds(lx, ly)) continue;
                    float dist = Mathf.Sqrt((lx - x) * (lx - x) + (ly - topY) * (ly - topY));
                    if (dist <= leafRadius + 0.5f && worldData[lx, ly] == AIR)
                        worldData[lx, ly] = LEAVES;
                }
            }
        }

        void GenerateWater()
        {
            int waterLevel = surfaceLevel - 5;
            for (int x = 0; x < worldWidth; x++)
            {
                for (int y = waterLevel; y <= surfaceLevel; y++)
                {
                    if (IsInBounds(x, y) && worldData[x, y] == AIR && y <= waterLevel + 2)
                    {
                        worldData[x, y] = WATER;
                        liquidMap[x, y] = true;
                    }
                }
            }
        }

        void GenerateStructures()
        {
            // Spawn area clearing
            int spawnX = worldWidth / 2;
            int spawnY = GetSurfaceY(spawnX) + 1;

            for (int x = spawnX - 3; x <= spawnX + 3; x++)
                for (int y = spawnY; y <= spawnY + 4; y++)
                    if (IsInBounds(x, y)) worldData[x, y] = AIR;
        }

        public int GetSurfaceY(int x)
        {
            if (x < 0 || x >= worldWidth) return -1;
            for (int y = worldHeight - 1; y >= 0; y--)
                if (worldData[x, y] != AIR && worldData[x, y] != WATER) return y;
            return -1;
        }

        public int GetBlock(int x, int y)
        {
            if (!IsInBounds(x, y)) return -1;
            return worldData[x, y];
        }

        public bool SetBlock(int x, int y, int blockId)
        {
            if (!IsInBounds(x, y)) return false;
            worldData[x, y] = blockId;
            return true;
        }

        public bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < worldWidth && y >= 0 && y < worldHeight;
        }

        public bool IsSolid(int x, int y)
        {
            int b = GetBlock(x, y);
            if (b <= AIR) return false;
            if (b == WATER || b == LEAVES) return false;
            return true;
        }

        public int[,] GetWorldData() => worldData;
        public int GetSeed() => seed;
    }
}
