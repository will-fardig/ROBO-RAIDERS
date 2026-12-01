using UnityEngine;

public class Door_Purchase_Script : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private int scrapCost = 500;
    [SerializeField] private GameObject tilemapToDestroy;

    private Spaceman player;
    private bool activated = false;
    private void Awake()
    {
        //Hopefully door finds itself
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            player = collision.GetComponent<Spaceman>();

            if (player != null)
            {
                player.RegisterDoor(this);
                Debug.Log($"Press interact to clear area for {scrapCost} Scrap.");
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (player != null)
            {
                player.UnregisterDoor(this);
                player = null;
            }
        }
    }

    public void Interact()
    {
        if (activated || player == null)
            return;

        if (player.scrap < scrapCost)
        {
            Debug.Log("Not enough Scrap!");
            return;
        }

        activated = true;
        // Update scrap UI
        player.scrap -= scrapCost;

        // Destroy associated tilemap
        if (tilemapToDestroy != null)
            Destroy(tilemapToDestroy);

        // Unregister this door
        player.UnregisterDoor(this);

        Debug.Log("Area unlocked!");

        FlowField.RebuildAllNextFrame();   // let enemies path (and spawn) through here now

        // Destroy this door prefab
        Destroy(gameObject);
    }
}
