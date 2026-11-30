using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class soda_script : MonoBehaviour
{
    [SerializeField] public string perkName = "PowerPop"; // Name of the perk
    [SerializeField] public int perkID = 1; // Unique ID for the perk
    [SerializeField] public int sodaCost = 1500; // Cost of the PowerPop perk
    [SerializeField] public bool needsPower;
    Mod_Weapon_Script modWeaponScript = new Mod_Weapon_Script(); // Create an instance of Mod_Weapon_Script
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            Spaceman spaceman = collision.GetComponent<Spaceman>();
            if (spaceman != null)
            {
                spaceman.RegisterPerks(this);
                Debug.Log("In range of consumable. Press interact.");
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
                spaceman.UnregisterPerks(this);
                Debug.Log("Left Consumable range.");
            }
        }
    }

    // This gets called by the Spaceman script when OnInteract runs
    // The unique effect of this machine (Juggernog style max health upgrade)
    public void ApplyEffect(Spaceman spaceman)
    {
        if (perkID == 1) 
        {
            spaceman.maxLives = 25;
            spaceman.lives = spaceman.maxLives; // Fill health to the new max
            Debug.Log("Reach for PowerPop Tonight! Max lives increased.");
        }
        if (perkID==2)
        {
            spaceman.prime_fireRate = spaceman.prime_fireRate / 2;
            spaceman.wp1_fireRate = spaceman.wp1_fireRate / 2;
            spaceman.wp2_fireRate = spaceman.wp2_fireRate / 2;
            spaceman.wp3_fireRate = spaceman.wp3_fireRate / 2;
            spaceman.prime_pellets = spaceman.prime_pellets * 2;
            spaceman.wp1_pellets = spaceman.wp1_pellets * 2;
            spaceman.wp2_pellets = spaceman.wp2_pellets * 2;
            spaceman.wp3_pellets = spaceman.wp3_pellets * 2;
            Debug.Log("Double Trouble Tonic - enjoy the extra fire rate");
        }
        if (perkID == 3)
        {
            spaceman.prime_wpn_reloadTime = spaceman.prime_wpn_reloadTime / 2;
            spaceman.wp1_reloadTime = spaceman.wp1_reloadTime / 2;
            spaceman.wp2_reloadTime = spaceman.wp2_reloadTime / 2;
            spaceman.wp3_reloadTime = spaceman.wp3_reloadTime / 2;
            Debug.Log("Fizzy Fastness - reload faster!");
        }
        if (perkID == 4)
        {
            if (spaceman.comeback_cola_count < spaceman.comeback_cola_max_count)
            {
                spaceman.has_comeback_cola = true;
                spaceman.comeback_cola_count += 1;
                spaceman.regen_time_delay /= 2;
                Debug.Log("Enjoy you second chance at life with Comeback Cola!");
            }
            else
            {
                Debug.Log("Can only buy comeback cola 3 times");
                spaceman.scrap += 500;
            }
        }
        if (perkID == 5)
        {
            if (spaceman.prime_wpn_id != -1 && spaceman.wpn_prime_upgraded==false)
            {
                spaceman.scrap -= sodaCost; // Deduct the cost of the perk from the player's scrap
                modWeaponScript.ApplyWeaponMod(spaceman);
                Debug.Log($"Successfully purchased your weapon using {perkName}!");
            }
        }
    }
}