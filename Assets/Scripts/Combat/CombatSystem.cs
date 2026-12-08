using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using PixelFarm.Player;

namespace PixelFarm.Combat
{
    public interface IDamageable
    {
        void TakeDamage(float amount, Vector2 knockback);
        bool IsAlive { get; }
    }

    public class CombatSystem : MonoBehaviour
    {
        public static CombatSystem Instance { get; private set; }

        [Header("Attack Settings")]
        public float attackCooldown = 0.5f;
        public float attackRadius = 1.5f;
        public float attackDamage = 10f;
        public LayerMask enemyLayer;

        [Header("Effects")]
        public GameObject hitEffectPrefab;
        public GameObject attackSwingPrefab;
        public AudioClip[] hitSounds;

        private float lastAttackTime;
        private AudioSource audioSrc;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
            audioSrc = GetComponent<AudioSource>();
        }

        public bool TryAttack(Vector2 origin, Vector2 direction, float damage = -1)
        {
            if (Time.time - lastAttackTime < attackCooldown) return false;
            lastAttackTime = Time.time;

            float dmg = damage > 0 ? damage : attackDamage;

            // Swing visual
            if (attackSwingPrefab)
            {
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                Instantiate(attackSwingPrefab, origin, Quaternion.Euler(0, 0, angle));
            }

            // Hit detection
            var hits = Physics2D.OverlapCircleAll(origin + direction * attackRadius * 0.5f, attackRadius, enemyLayer);
            bool hitSomething = false;

            foreach (var hit in hits)
            {
                var damageable = hit.GetComponent<IDamageable>();
                if (damageable == null) continue;

                Vector2 kb = (hit.transform.position - (Vector3)(Vector2)origin).normalized * 3f;
                damageable.TakeDamage(dmg, kb);

                if (hitEffectPrefab)
                    Instantiate(hitEffectPrefab, hit.transform.position, Quaternion.identity);

                if (hitSounds.Length > 0 && audioSrc)
                    audioSrc.PlayOneShot(hitSounds[Random.Range(0, hitSounds.Length)]);

                hitSomething = true;
            }

            return hitSomething;
        }
    }

    // ── Base Enemy ──────────────────────────────────────────────────────────

    public class Enemy : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        public float maxHealth = 30f;
        public float moveSpeed = 2f;
        public float attackDamage = 8f;
        public float attackRange = 1.2f;
        public float attackCooldown = 1.5f;
        public float detectionRange = 8f;
        public float knockbackResist = 0.5f;

        [Header("Drops")]
        public string[] dropItemIds;
        public int[] dropCounts;

        public bool IsAlive => health > 0;
        protected float health;
        protected Rigidbody2D rb;
        protected SpriteRenderer sr;
        protected Animator anim;
        private float lastAttackTime;
        private float flashTimer;

        protected virtual void Awake()
        {
            health = maxHealth;
            rb = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<Animator>();
        }

        protected virtual void Update()
        {
            if (!IsAlive) return;
            AIUpdate();
            FlashUpdate();
        }

        protected virtual void AIUpdate()
        {
            var player = PlayerController.Instance;
            if (player == null) return;

            float dist = Vector2.Distance(transform.position, player.transform.position);
            if (dist > detectionRange) return;

            Vector2 dir = (player.transform.position - transform.position).normalized;

            if (dist > attackRange)
            {
                rb.linearVelocity = dir * moveSpeed;
                if (anim) anim.SetBool("IsMoving", true);
                if (sr) sr.flipX = dir.x < 0;
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
                if (anim) anim.SetBool("IsMoving", false);
                TryAttackPlayer(player);
            }
        }

        void TryAttackPlayer(PlayerController player)
        {
            if (Time.time - lastAttackTime < attackCooldown) return;
            lastAttackTime = Time.time;
            player.TakeDamage(attackDamage);
            if (anim) anim.SetTrigger("Attack");
        }

        public virtual void TakeDamage(float amount, Vector2 knockback)
        {
            if (!IsAlive) return;
            health -= amount;
            rb.AddForce(knockback * (1f - knockbackResist), ForceMode2D.Impulse);
            flashTimer = 0.1f;

            if (anim) anim.SetTrigger("Hurt");

            if (health <= 0) Die();
        }

        protected virtual void Die()
        {
            if (anim) anim.SetTrigger("Die");

            // Drop items
            var inv = Items.InventoryManager.Instance;
            for (int i = 0; i < dropItemIds.Length; i++)
            {
                int count = i < dropCounts.Length ? dropCounts[i] : 1;
                if (Random.value > 0.5f) inv?.AddItem(dropItemIds[i], count);
            }

            Destroy(gameObject, 0.8f);
        }

        void FlashUpdate()
        {
            if (flashTimer > 0)
            {
                flashTimer -= Time.deltaTime;
                if (sr) sr.color = flashTimer > 0 ? Color.red : Color.white;
            }
        }
    }

    // ── Slime ───────────────────────────────────────────────────────────────

    public class SlimeEnemy : Enemy
    {
        public float bounceForce = 4f;
        private float bounceTimer;

        protected override void AIUpdate()
        {
            var player = PlayerController.Instance;
            if (player == null) return;

            float dist = Vector2.Distance(transform.position, player.transform.position);
            if (dist > detectionRange) return;

            bounceTimer -= Time.deltaTime;
            if (bounceTimer <= 0)
            {
                bounceTimer = 0.8f;
                Vector2 dir = (player.transform.position - transform.position).normalized;
                rb.AddForce((dir + Vector2.up * 0.5f) * bounceForce, ForceMode2D.Impulse);
            }
        }
    }
}
