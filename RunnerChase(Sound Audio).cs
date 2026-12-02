
using UnityEngine;

// Runner movement: charge at the player along the flow field.
// Health/hits/death live in EnemyHealth.
public class RunnerChase : MonoBehaviour, IWaveScalable
{
    [Header("Waves")]
    [SerializeField] private bool huntPlayer = false;
    [SerializeField] private float directChaseRange = 1.5f;
    [SerializeField] private string flowFieldId = "default";

    [Header("Chase Settings")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float acceleration = 20f;
    [SerializeField] private float detectionRange = 8f;
    [SerializeField] private float pauseAfterHit = 0.6f;

    [Header("Proximity Audio")]
    [SerializeField] private AudioClip proximityAudio;
    [SerializeField] private float audioProximityRange = 4f;
    [SerializeField] private float minAudioInterval = 3f;
    [SerializeField] private float maxAudioInterval = 8f;
    [SerializeField, Range(0f, 1f)] private float audioVolume = 1f;

    [Header("Sprite")]
    [SerializeField] private bool spriteFacesRight = true;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Collider2D col;
    private EnemyHealth health;
    private Transform player;
    private AudioSource audioSource;

    private float pauseTimer = 0f;
    private float audioTimer = 0f;
    private bool playerInAudioRange = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        health = GetComponent<EnemyHealth>();

        audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
    }

    private void Start()
    {
        Spaceman spaceman = FindFirstObjectByType<Spaceman>();

        if (spaceman != null)
            player = spaceman.transform;
    }

    public void ApplyWaveStats(EnemyWaveStats stats)
    {
        huntPlayer = stats.huntPlayer;
    }

    private void Update()
    {
        HandleProximityAudio();
    }

    private void HandleProximityAudio()
    {
        if (player == null || proximityAudio == null)
            return;

        float distance = Vector2.Distance(
            Center,
            player.position
        );

        bool currentlyInRange = distance <= audioProximityRange;

        // Player has entered audio range.
        if (currentlyInRange && !playerInAudioRange)
        {
            audioTimer = Random.Range(
                minAudioInterval,
                maxAudioInterval
            );
        }

        // Player has left audio range.
        if (!currentlyInRange)
        {
            playerInAudioRange = false;
            return;
        }

        playerInAudioRange = true;

        // Count down until the next sound.
        audioTimer -= Time.deltaTime;

        if (audioTimer <= 0f)
        {
            audioSource.PlayOneShot(proximityAudio, audioVolume);

            // Randomize the next playback time.
            audioTimer = Random.Range(
                minAudioInterval,
                maxAudioInterval
            );
        }
    }

    private void FixedUpdate()
    {
        if (health != null && health.IsStunned) return;
        if (player == null) return;

        Vector2 targetVelocity = Vector2.zero;

        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.fixedDeltaTime;
        }
        else
        {
            Vector2 toPlayer = (Vector2)player.position - Center;

            if (huntPlayer || toPlayer.magnitude < detectionRange)
                targetVelocity = GetChaseDirection(toPlayer) * moveSpeed;
        }

        rb.linearVelocity = Vector2.MoveTowards(
            rb.linearVelocity,
            targetVelocity,
            acceleration * Time.fixedDeltaTime
        );

        if (rb.linearVelocity.x > 0.1f)
            sr.flipX = !spriteFacesRight;
        else if (rb.linearVelocity.x < -0.1f)
            sr.flipX = spriteFacesRight;
    }

    private Vector2 Center =>
        col != null ? (Vector2)col.bounds.center : rb.position;

    private Vector2 GetChaseDirection(Vector2 toPlayer)
    {
        FlowField field = FlowField.Get(flowFieldId);

        if (toPlayer.magnitude < directChaseRange || field == null)
            return toPlayer.normalized;

        Vector2 dir = field.GetDirection(Center);

        return dir != Vector2.zero ? dir : toPlayer.normalized;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.GetComponent<Spaceman>() != null)
            pauseTimer = pauseAfterHit;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, audioProximityRange);
    }
}
