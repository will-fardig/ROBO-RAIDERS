using UnityEngine;
using UnityEngine.Tilemaps;

public class lava_hazards_script : MonoBehaviour
{

    private Tilemap hazardTilemap;
    [SerializeField] private Spaceman _spaceman;

    [Header("Damage Settings")]
    public int damageAmount = 1;
    public float damageCooldown = 1.0f;
    private float nextDamageTime = 0f;

    void Start()
    {
        // Automatically grab the Tilemap component attached to this GameObject
        hazardTilemap = GetComponent<Tilemap>();
        if (_spaceman == null) _spaceman = FindAnyObjectByType<Spaceman>();

        if (hazardTilemap == null)
        {
            Debug.LogError("TilemapHazard script requires a Tilemap component on the same GameObject!");
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (hazardTilemap == null || _spaceman == null) return;

        // Check if the colliding object is your player
        if (collision.CompareTag("Player") || collision.gameObject.name.Contains("Spaceman_1"))
        {
            // Check if they are standing on a hazard tile
            Vector3 contactPoint = collision.transform.position; // Approximate contact point
            Vector3Int cellPosition = hazardTilemap.WorldToCell(contactPoint);

            if (hazardTilemap.HasTile(cellPosition))
            {
                if (Time.time >= nextDamageTime)
                {
                    ApplyHazardDamage(contactPoint);
                    nextDamageTime = Time.time + damageCooldown;
                }
            }
        }
    }

    void ApplyHazardDamage(Vector3 contactPoint)
    {
        _spaceman.TakeDamage(damageAmount, contactPoint);
        GameLog.Log($"Player stepped on a hazard tile! Took {damageAmount} damage.");
    }
}
