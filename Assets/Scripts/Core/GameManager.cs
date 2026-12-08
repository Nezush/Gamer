using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using PixelFarm.World;
using PixelFarm.Player;
using PixelFarm.Save;

namespace PixelFarm.Core
{
    public enum GameState { MainMenu, Loading, Playing, Paused, Dead }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Scene Names")]
        public string mainMenuScene = "MainMenu";
        public string gameScene = "Game";

        [Header("Prefabs")]
        public GameObject playerPrefab;
        public GameObject worldGeneratorPrefab;
        public GameObject chunkRendererPrefab;
        public GameObject uiManagerPrefab;
        public GameObject saveManagerPrefab;

        [Header("Loading")]
        public UI.LoadingScreen loadingScreen;

        public GameState State { get; private set; }
        public bool IsPaused => State == GameState.Paused;
        public int CurrentSaveSlot { get; private set; }

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else Destroy(gameObject);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.P) && State == GameState.Playing)
                TogglePause();
        }

        // ── Game Start ─────────────────────────────────────────────────────

        public void StartNewGame(int slot = 0)
        {
            CurrentSaveSlot = slot;
            StartCoroutine(LoadGameRoutine(newGame: true));
        }

        public void ContinueGame(int slot = 0)
        {
            CurrentSaveSlot = slot;
            StartCoroutine(LoadGameRoutine(newGame: false));
        }

        IEnumerator LoadGameRoutine(bool newGame)
        {
            State = GameState.Loading;
            loadingScreen?.Show("Generating world...");
            yield return null;

            // Load game scene
            var op = SceneManager.LoadSceneAsync(gameScene);
            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                loadingScreen?.SetProgress(op.progress);
                yield return null;
            }
            op.allowSceneActivation = true;
            yield return new WaitForEndOfFrame();

            loadingScreen?.SetProgress(0.5f, "Setting up world...");
            yield return null;

            // Ensure singletons exist
            EnsureComponent<WorldGenerator>(worldGeneratorPrefab);
            EnsureComponent<ChunkRenderer>(chunkRendererPrefab);
            EnsureComponent<SaveManager>(saveManagerPrefab);

            yield return null;

            if (newGame)
            {
                WorldGenerator.Instance.GenerateWorld();
            }
            else
            {
                bool loaded = SaveManager.Instance.LoadGame(CurrentSaveSlot);
                if (!loaded) WorldGenerator.Instance.GenerateWorld();
            }

            loadingScreen?.SetProgress(0.75f, "Spawning player...");
            yield return null;

            SpawnPlayer();
            EnsureComponent<UI.UIManager>(uiManagerPrefab);

            loadingScreen?.SetProgress(1f, "Done!");
            yield return new WaitForSeconds(0.3f);
            loadingScreen?.Hide();

            State = GameState.Playing;
            Time.timeScale = 1f;
        }

        void SpawnPlayer()
        {
            if (PlayerController.Instance != null) return;

            var wg = WorldGenerator.Instance;
            int sx = wg.worldWidth / 2;
            int sy = wg.GetSurfaceY(sx) + 2;
            Vector3 spawnPos = new Vector3(sx, sy, 0);

            Instantiate(playerPrefab, spawnPos, Quaternion.identity);
        }

        T EnsureComponent<T>(GameObject prefab) where T : Component
        {
            var existing = FindFirstObjectByType<T>();
            if (existing != null) return existing;
            if (prefab != null)
            {
                var go = Instantiate(prefab);
                return go.GetComponent<T>();
            }
            return null;
        }

        // ── Pause ──────────────────────────────────────────────────────────

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                State = GameState.Paused;
                Time.timeScale = 0f;
                UI.UIManager.Instance?.TogglePause();
            }
            else if (State == GameState.Paused)
            {
                State = GameState.Playing;
                Time.timeScale = 1f;
                UI.UIManager.Instance?.TogglePause();
            }
        }

        // ── Death ──────────────────────────────────────────────────────────

        public void OnPlayerDied()
        {
            State = GameState.Dead;
            UI.UIManager.Instance?.ShowDeathScreen();
        }

        public void Respawn()
        {
            PlayerController.Instance?.Respawn();
            UI.UIManager.Instance?.HideDeathScreen();
            State = GameState.Playing;
        }

        // ── Main Menu ──────────────────────────────────────────────────────

        public void ReturnToMainMenu()
        {
            SaveManager.Instance?.SaveGame(CurrentSaveSlot);
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuScene);
            State = GameState.MainMenu;
        }

        public void QuitGame()
        {
            SaveManager.Instance?.SaveGame(CurrentSaveSlot);
            Application.Quit();
        }
    }
}

namespace PixelFarm.UI
{
    public class LoadingScreen : MonoBehaviour
    {
        public UnityEngine.UI.Slider progressBar;
        public UnityEngine.UI.Text statusText;
        public CanvasGroup group;

        public void Show(string status = "Loading...")
        {
            if (group) { group.alpha = 1; group.gameObject.SetActive(true); }
            if (progressBar) progressBar.value = 0;
            if (statusText) statusText.text = status;
        }

        public void SetProgress(float t, string status = null)
        {
            if (progressBar) progressBar.value = t;
            if (status != null && statusText) statusText.text = status;
        }

        public void Hide()
        {
            if (group) group.gameObject.SetActive(false);
        }
    }
}
