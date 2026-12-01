using UnityEngine;

public class PowerSwitch_Script : MonoBehaviour
{
    [SerializeField] public string PowerSwitchName = "Power Switch"; // Name of the perk
    [SerializeField] public int PowerSwitchId = 1; // Unique ID for the perk
    [SerializeField] public int Power_Switch_Pieces_Max; // Cost of the PowerPop perk
    [SerializeField] public int Power_Switch_Pieces_Collected; // Cost of the PowerPop perk
    [SerializeField] public bool PowerSwitchEnabled = false;
    [SerializeField] private GameObject tilemapToDestroy;

    private void Awake()
    {
        if (tilemapToDestroy == null)
        {
            tilemapToDestroy = gameObject; //get the whole tilemap, not just the script
        }
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            Spaceman spaceman = collision.GetComponent<Spaceman>();
            if (spaceman != null)
            {
                spaceman.RegisterPowerSwitch(this);
                Debug.Log("Press interact to turn on the power!");
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            Spaceman spaceman = collision.GetComponent<Spaceman>();
            if (spaceman != null)
            {
                spaceman.UnregisterPowerSwitch(this);
                Debug.Log("Left Power Switch range");
            }
        }
    }
    public void TurnOnPower()
    {
        if(Power_Switch_Pieces_Max== Power_Switch_Pieces_Collected)
        {
            PowerSwitchEnabled = true;
            Destroy(tilemapToDestroy);
            FlowField.RebuildAllNextFrame();
            Debug.Log("Power restored!");
        }


    }
}
