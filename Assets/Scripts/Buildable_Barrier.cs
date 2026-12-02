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
    [Tooltip("Solid collider that blocks Spaceman while letting enemies pass through.")]
    [SerializeField] private Collider2D blockingCollider;
    [Tooltip("Tag used by enemy GameObjects.")]
    [SerializeField] private string enemyTag = "Enemy";
    [Tooltip("Optional: World-space UI Slider for the health bar.")]
    [SerializeField] private Slider healthSlider;
    [Tooltip("Optional: Child Sprite Transform scaled on X (1 = full, 0 = empty) if not using UI Slider.")]
    [SerializeField] private Transform healthBarFillTransform;
    [Tooltip("Optional: SpriteRenderer of the barrier itself.")]
    [SerializeField] private SpriteRenderer barrierSprite;

    private readonly HashSet<Collider2D> ignoredEnemyColliders = new HashSet<Collider2D>();

    public bool NeedsRepair => currentHealth < maxHealth;
    public bool IsIntact => currentHealth > 0;

    private void Start()
    {
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        RefreshBarrierState();
        IgnoreExistingEnemies();
    }

    private void IgnoreExistingEnemies()
    {
        if (blockingCollider == null) return;

        GameObject[] enemies = GameObject.FindGameObjectsWithTag(enemyTag);
        foreach (GameObject enemy in enemies)
        {
            IgnoreEnemy(enemy.transform);
        }
    }

    public void IgnoreEnemy(Transform enemyRoot)
    {
        if (blockingCollider == null || enemyRoot == null) return;

        Collider2D[] enemyColliders = enemyRoot.GetComponentsInChildren<Collider2D>();
        foreach (Collider2D enemyCol in enemyColliders)
        {
            if (enemyCol == null || ignoredEnemyColliders.Contains(enemyCol)) continue;

            Physics2D.IgnoreCollision(blockingCollider, enemyCol, true);
            ignoredEnemyColliders.Add(enemyCol);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            Spaceman spaceman = collision.GetComponent<Spaceman>();
            if (spaceman != null)
            {
                spaceman.RegisterBarrier(this);
                Debug.Log($"At barrier ({currentHealth}/{maxHealth} HP). Press Interact to repair for +{scrapPerRepair} Scrap.");
            }
            return;
        }

        if (collision.CompareTag(enemyTag) || collision.GetComponentInParent<RunnerChase>() != null)
        {
            IgnoreEnemy(collision.transform.root);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            Spaceman spaceman = collision.GetComponent<Spaceman>();
            if (spaceman != null)
            {
                spaceman.UnregisterBarrier(this);
            }
        }
    }

    // Called by enemies when attacking or breaching the barrier
    public bool TakeBarrierDamage(int damage)
    {
        if (currentHealth <= 0) return false;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        RefreshBarrierState();
        return true;
    }

    // Called by Spaceman when interacting with the barrier
    public bool TryRepairBarrier(Spaceman spaceman)
    {
        if (spaceman == null || !NeedsRepair) return false;
        if (Time.time < nextRepairTime) return false;

        nextRepairTime = Time.time + repairCooldown;
        currentHealth = Mathf.Min(maxHealth, currentHealth + repairAmountPerTick);

        spaceman.AddScrap(scrapPerRepair);
        RefreshBarrierState();

        Debug.Log($"Repaired barrier ({currentHealth}/{maxHealth} HP)! +{scrapPerRepair} Scrap.");
        return true;
    }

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
            barrierSprite.enabled = true;
        }

        if (blockingCollider != null)
        {
            blockingCollider.enabled = true;
        }
    }
}