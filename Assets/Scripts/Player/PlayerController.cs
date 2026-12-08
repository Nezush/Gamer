using UnityEngine;
using System.Collections;
using PixelFarm.World;
using PixelFarm.Items;
using PixelFarm.UI;

namespace PixelFarm.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Movement")]
        public float moveSpeed = 4f;
        public float jumpForce = 9f;
        public float sprintMultiplier = 1.6f;
        public LayerMask groundLayer;

        [Header("Interaction")]
        public float reachDistance = 4f;
        public float breakTime = 0.8f;
        public GameObject breakEffectPrefab;
        public GameObject placeEffectPrefab;

        [Header("Stats")]
        public float maxHealth = 100f;
        public float maxHunger = 100f;
        public float maxStamina = 100f;
        public float hungerDecayRate = 0.5f;
        public float staminaRegenRate = 10f;

        [Header("Audio")]
        public AudioClip[] footstepSounds;
        public AudioClip[] breakSounds;
        public AudioClip jumpSound;
        public AudioClip landSound;

        // Public state
        public float Health { get; private set; }
        public float Hunger { get; private set; }
        public float Stamina { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsSprinting { get; private set; }
        public Vector2 FacingDirection { get; private set; } = Vector2.right;

        // Components
        private Rigidbody2D rb;
        private BoxCollider2D col;
        private SpriteRenderer sr;
        private Animator anim;
        private AudioSource audioSrc;

        // Input state
        private Vector2 moveInput;
        private bool jumpPressed;
        private bool sprintHeld;
        private bool isBreaking;
        private Vector2Int breakTarget;
        private float breakProgress;
        private int breakTargetHardness;
        private Coroutine breakCoroutine;

        // Ground check
        private float groundCheckDist = 0.05f;
        private float footstepTimer;
        private bool wasGrounded;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else { Destroy(gameObject); return; }

            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<BoxCollider2D>();
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<Animator>();
            audioSrc = GetComponent<AudioSource>();

            Health = maxHealth;
            Hunger = maxHunger;
            Stamina = maxStamina;
        }

        void Update()
        {
            UpdateGrounded();
            UpdateMovement();
            UpdateJump();
            UpdateStats();
            UpdateAnimation();
            UpdateFootsteps();
        }

        void FixedUpdate()
        {
            ApplyMovement();
        }

        void UpdateGrounded()
        {
            var bounds = col.bounds;
            Vector2 origin = new Vector2(bounds.center.x, bounds.min.y);

            RaycastHit2D hit = Physics2D.BoxCast(
                origin, new Vector2(bounds.size.x * 0.9f, 0.1f),
                0f, Vector2.down, groundCheckDist, groundLayer);

            wasGrounded = IsGrounded;
            IsGrounded = hit.collider != null;

            if (!wasGrounded && IsGrounded)
                PlaySound(landSound);
        }

        public void SetMoveInput(Vector2 input) => moveInput = input;
        public void SetJumpPressed(bool v) => jumpPressed = v;
        public void SetSprintHeld(bool v) => sprintHeld = v;

        void UpdateMovement()
        {
            IsSprinting = sprintHeld && moveInput.x != 0 && IsGrounded && Stamina > 0;
            if (moveInput.x != 0)
                FacingDirection = new Vector2(Mathf.Sign(moveInput.x), 0);
        }

        void ApplyMovement()
        {
            float speed = moveSpeed * (IsSprinting ? sprintMultiplier : 1f);
            rb.linearVelocity = new Vector2(moveInput.x * speed, rb.linearVelocity.y);

            // 2.5D depth movement (slight Z tilt on Y input)
            if (moveInput.y != 0 && IsGrounded)
            {
                Vector3 pos = transform.position;
                pos.y += moveInput.y * moveSpeed * 0.3f * Time.fixedDeltaTime;
                transform.position = pos;
            }
        }

        void UpdateJump()
        {
            if (jumpPressed && IsGrounded)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
                PlaySound(jumpSound);
                if (anim) anim.SetTrigger("Jump");
                jumpPressed = false;
            }
        }

        void UpdateStats()
        {
            // Hunger
            Hunger -= hungerDecayRate * Time.deltaTime;
            Hunger = Mathf.Clamp(Hunger, 0, maxHunger);
            if (Hunger <= 0) TakeDamage(0.5f * Time.deltaTime);

            // Stamina
            if (IsSprinting)
                Stamina -= 20f * Time.deltaTime;
            else
                Stamina += staminaRegenRate * Time.deltaTime;
            Stamina = Mathf.Clamp(Stamina, 0, maxStamina);
        }

        void UpdateAnimation()
        {
            if (anim == null) return;
            anim.SetBool("IsMoving", Mathf.Abs(moveInput.x) > 0.1f || Mathf.Abs(moveInput.y) > 0.1f);
            anim.SetBool("IsGrounded", IsGrounded);
            anim.SetBool("IsSprinting", IsSprinting);
            anim.SetFloat("VelocityY", rb.linearVelocity.y);

            if (sr) sr.flipX = FacingDirection.x < 0;
        }

        void UpdateFootsteps()
        {
            if (!IsGrounded || Mathf.Abs(moveInput.x) < 0.1f) return;
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0)
            {
                footstepTimer = IsSprinting ? 0.3f : 0.45f;
                if (footstepSounds.Length > 0)
                    PlaySound(footstepSounds[Random.Range(0, footstepSounds.Length)]);
            }
        }

        // ── Breaking & Placing ──────────────────────────────────────────────

        public void TryBreakBlock(Vector2 worldPos)
        {
            Vector2Int blockPos = new Vector2Int(
                Mathf.FloorToInt(worldPos.x + 0.5f),
                Mathf.FloorToInt(worldPos.y + 0.5f));

            if (Vector2.Distance(transform.position, (Vector2)blockPos) > reachDistance) return;

            int blockId = WorldGenerator.Instance.GetBlock(blockPos.x, blockPos.y);
            if (blockId <= WorldGenerator.AIR) return;

            if (breakTarget != blockPos || breakCoroutine == null)
            {
                StopBreaking();
                breakTarget = blockPos;
                breakCoroutine = StartCoroutine(BreakRoutine(blockPos, blockId));
            }
        }

        public void StopBreaking()
        {
            if (breakCoroutine != null)
            {
                StopCoroutine(breakCoroutine);
                breakCoroutine = null;
            }
            breakProgress = 0;
            UIManager.Instance?.HideBreakProgress();
        }

        IEnumerator BreakRoutine(Vector2Int pos, int blockId)
        {
            int hardness = GetHardness(blockId);
            float elapsed = 0;
            float totalTime = breakTime * hardness;

            // Show break overlay
            var effect = breakEffectPrefab ?
                Instantiate(breakEffectPrefab, new Vector3(pos.x, pos.y, -0.5f), Quaternion.identity) : null;

            while (elapsed < totalTime)
            {
                elapsed += Time.deltaTime;
                breakProgress = elapsed / totalTime;
                UIManager.Instance?.ShowBreakProgress(breakProgress);
                if (effect) effect.transform.localScale = Vector3.one * (1f + breakProgress * 0.2f);
                yield return null;
            }

            if (effect) Destroy(effect);
            BreakBlock(pos, blockId);
            breakCoroutine = null;
        }

        void BreakBlock(Vector2Int pos, int blockId)
        {
            WorldGenerator.Instance.SetBlock(pos.x, pos.y, WorldGenerator.AIR);
            ChunkRenderer.Instance?.RefreshBlock(pos.x, pos.y);

            string dropId = GetDropItem(blockId);
            if (!string.IsNullOrEmpty(dropId))
                InventoryManager.Instance?.AddItem(dropId, 1);

            if (breakSounds.Length > 0)
                PlaySound(breakSounds[Random.Range(0, breakSounds.Length)]);

            Save.SaveManager.Instance?.MarkDirty(pos.x, pos.y, WorldGenerator.AIR);
            UIManager.Instance?.HideBreakProgress();
        }

        public void TryPlaceBlock(Vector2 worldPos)
        {
            Vector2Int blockPos = new Vector2Int(
                Mathf.FloorToInt(worldPos.x + 0.5f),
                Mathf.FloorToInt(worldPos.y + 0.5f));

            if (Vector2.Distance(transform.position, (Vector2)blockPos) > reachDistance) return;
            if (WorldGenerator.Instance.GetBlock(blockPos.x, blockPos.y) != WorldGenerator.AIR) return;

            // Don't place inside player
            Vector2 playerCell = new Vector2(
                Mathf.FloorToInt(transform.position.x + 0.5f),
                Mathf.FloorToInt(transform.position.y + 0.5f));
            if ((Vector2)blockPos == playerCell) return;

            int itemBlock = InventoryManager.Instance?.GetSelectedBlockId() ?? -1;
            if (itemBlock < 0) return;

            WorldGenerator.Instance.SetBlock(blockPos.x, blockPos.y, itemBlock);
            ChunkRenderer.Instance?.RefreshBlock(blockPos.x, blockPos.y);
            InventoryManager.Instance?.ConsumeSelectedItem(1);

            if (placeEffectPrefab)
                Instantiate(placeEffectPrefab, new Vector3(blockPos.x, blockPos.y, -0.5f), Quaternion.identity);

            Save.SaveManager.Instance?.MarkDirty(blockPos.x, blockPos.y, itemBlock);
        }

        // ── Damage / Healing ───────────────────────────────────────────────

        public void TakeDamage(float amount)
        {
            Health = Mathf.Clamp(Health - amount, 0, maxHealth);
            if (anim) anim.SetTrigger("Hurt");
            if (Health <= 0) Die();
        }

        public void Heal(float amount) =>
            Health = Mathf.Clamp(Health + amount, 0, maxHealth);

        public void EatFood(float hungerRestore, float healthRestore = 0)
        {
            Hunger = Mathf.Clamp(Hunger + hungerRestore, 0, maxHunger);
            if (healthRestore > 0) Heal(healthRestore);
        }

        void Die()
        {
            if (anim) anim.SetTrigger("Die");
            UIManager.Instance?.ShowDeathScreen();
        }

        public void Respawn()
        {
            Health = maxHealth * 0.5f;
            Hunger = maxHunger * 0.7f;
            int sx = WorldGenerator.Instance.worldWidth / 2;
            int sy = WorldGenerator.Instance.GetSurfaceY(sx) + 2;
            transform.position = new Vector3(sx, sy, 0);
        }

        // ── Helpers ────────────────────────────────────────────────────────

        int GetHardness(int blockId)
        {
            switch (blockId)
            {
                case WorldGenerator.GRASS: return 1;
                case WorldGenerator.DIRT: return 1;
                case WorldGenerator.SAND: return 1;
                case WorldGenerator.WOOD: return 2;
                case WorldGenerator.LEAVES: return 1;
                case WorldGenerator.STONE: return 4;
                case WorldGenerator.ORE_IRON: return 5;
                case WorldGenerator.ORE_COAL: return 4;
                case WorldGenerator.PLANKS: return 2;
                default: return 2;
            }
        }

        string GetDropItem(int blockId)
        {
            switch (blockId)
            {
                case WorldGenerator.GRASS: return "dirt";
                case WorldGenerator.DIRT: return "dirt";
                case WorldGenerator.STONE: return "stone";
                case WorldGenerator.WOOD: return "wood";
                case WorldGenerator.LEAVES: return Random.value > 0.8f ? "apple" : null;
                case WorldGenerator.ORE_IRON: return "iron_ore";
                case WorldGenerator.ORE_COAL: return "coal";
                case WorldGenerator.PLANKS: return "planks";
                case WorldGenerator.CRAFTING_TABLE: return "crafting_table";
                default: return null;
            }
        }

        void PlaySound(AudioClip clip)
        {
            if (clip && audioSrc) audioSrc.PlayOneShot(clip);
        }

        public Vector3 GetPosition() => transform.position;
    }
}
