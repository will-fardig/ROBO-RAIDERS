using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Buildable_Barrier : MonoBehaviour
{
    [Header("Barrier Health")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int currentHealth = 100;

    [Header("Repair & Scrap Rewards")]
    [SerializeField] private int repairAmountPerTick = 20;
    [SerializeField] private int scrapPerRepair = 10;
    [SerializeField] private float repairCooldown = 0.35f;
    private float nextRepairTime = 0f;

    [Header("Blocking & Visuals")]
    [Tooltip("Solid (non-trigger) collider. Left empty = found automatically.")]
    [SerializeField] private Collider2D blockingCollider;
    [Tooltip("Tag used by enemy GameObjects.")]
    [SerializeField] private string enemyTag = "Enemy";
    [Tooltip("Optional: World-space UI Slider for the health bar.")]
    [SerializeField] private Slider healthSlider;
    [Tooltip("Optional: Child Sprite Transform scaled on X (1 = full, 0 = empty) if not using UI Slider.")]
    [SerializeField] private Transform healthBarFillTransform;
    [Tooltip("Optional: SpriteRenderer of the barrier itself. Left empty = found automatically.")]
    [SerializeField] private SpriteRenderer barrierSprite;
    [Tooltip("How see-through the barrier gets when broken (1 = no change).")]
    [Range(0f, 1f)][SerializeField] private float brokenAlpha = 0.3f;
    [Tooltip("At full health the sprite is normal; it fades toward this tint as it's damaged.")]
    [SerializeField] private Color damagedTint = new Color(1f, 0.55f, 0.55f);

    // enemy colliders we've told to pass through while broken (undone on repair)
    private readonly HashSet<Collider2D> passingEnemies = new HashSet<Collider2D>();
    private Color baseColor = Color.white;

    public bool NeedsRepair => currentHealth < maxHealth;
    public bool IsIntact => currentHealth > 0;

    private void Awake()
    {
        if (blockingCollider == null)
        {
            foreach (Collider2D c in GetComponents<Collider2D>())
                if (!c.isTrigger) { blockingCollider = c; break; }
        }
        if (blockingCollider == null) Debug.LogError("Barrier has no solid (non-trigger) collider!", this);

        if (barrierSprite == null) barrierSprite = GetComponent<SpriteRenderer>();
        if (barrierSprite != null) baseColor = barrierSprite.color;
    }

    private void Start()
    {
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        RefreshBarrierState();
    }

    private bool IsEnemy(Collider2D col)
    {
        return col.CompareTag(enemyTag) || col.GetComponentInParent<EnemyHealth>() != null;
    }

    // ---------- enemies ----------

    // Broken barrier: an enemy that bumps into it is let through.
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!IsIntact && IsEnemy(collision.collider)) LetThrough(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!IsIntact && IsEnemy(collision.collider)) LetThrough(collision.collider);
    }

    private void LetThrough(Collider2D enemyCol)
    {
        if (blockingCollider == null || enemyCol == null) return;
        if (passingEnemies.Add(enemyCol))
            Physics2D.IgnoreCollision(blockingCollider, enemyCol, true);
    }

    private void BlockEnemiesAgain()
    {
        foreach (Collider2D enemyCol in passingEnemies)
            if (enemyCol != null && blockingCollider != null)
                Physics2D.IgnoreCollision(blockingCollider, enemyCol, false);
        passingEnemies.Clear();
    }

    // Called by enemies pressed against the barrier
    public bool TakeBarrierDamage(int damage)
    {
        if (currentHealth <= 0) return false;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (currentHealth == 0) GameLog.Log("Barrier broken!");
        RefreshBarrierState();
        return true;
    }

    // ---------- player ----------

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;
        Spaceman spaceman = collision.GetComponent<Spaceman>();
        if (spaceman != null) spaceman.RegisterBarrier(this);
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;
        Spaceman spaceman = collision.GetComponent<Spaceman>();
        if (spaceman != null) spaceman.UnregisterBarrier(this);
    }

    // Called by Spaceman when interacting with the barrier
    public bool TryRepairBarrier(Spaceman spaceman)
    {
        if (spaceman == null || !NeedsRepair) return false;
        if (Time.time < nextRepairTime) return false;

        bool wasBroken = !IsIntact;
        nextRepairTime = Time.time + repairCooldown;
        currentHealth = Mathf.Min(maxHealth, currentHealth + repairAmountPerTick);
        if (wasBroken) BlockEnemiesAgain();

        spaceman.AddScrap(scrapPerRepair);
        RefreshBarrierState();
        return true;
    }

    // ---------- visuals ----------

    private void RefreshBarrierState()
    {
        float ratio = maxHealth > 0 ? (float)currentHealth / maxHealth : 0f;

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = currentHealth;
            healthSlider.gameObject.SetActive(NeedsRepair);
        }

        if (healthBarFillTransform != null)
        {
            Vector3 scale = healthBarFillTransform.localScale;
            scale.x = ratio;
            healthBarFillTransform.localScale = scale;
        }

        if (barrierSprite != null)
        {
            // reddens as it takes damage, goes see-through when broken
            Color c = Color.Lerp(baseColor * damagedTint, baseColor, ratio);
            c.a = IsIntact ? baseColor.a : baseColor.a * brokenAlpha;
            barrierSprite.color = c;
        }

        // the solid collider stays on: it always blocks the player
        if (blockingCollider != null) blockingCollider.enabled = true;
    }
}