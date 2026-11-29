using System.Collections;
using Unity.VisualScripting;
using UnityEngine;

public class Mysterybox_script : MonoBehaviour
{


    [Header("Mystery Box Settings")]
    public int mysterybox_id; // Unique ID for each mystery box
    public bool isUsed; // Whether the mystery box is active or not
    [SerializeField] public float box_cooldown_time = 5f;
    [SerializeField] public float nextMysteryBoxTime = 0f;
    [SerializeField] private float roll_duration = 3.5f;
    [SerializeField] private float claim_window_time = 9f;
    //refer to box_Weapon_script
    box_weapon_script _box_weapon_script = new box_weapon_script();
    [SerializeField] private int mysterybox_cost;
    [SerializeField] private string weaponName;

    [Header("Weapon Stats")]
    [SerializeField] public int wpn_buy_id; // 0 is pistol, 1+ for wall weapons
    [SerializeField] public string wpn_name;
    [SerializeField] public int wpn_buy_mag_max;
    [SerializeField] public int wpn_buy_reserve_max;
    [SerializeField] public int wpn_buy_damage;
    [SerializeField] private float wpn_buy_reloadTime;
    [SerializeField] public float wpn_buy_fireRate;
    [SerializeField] public bool wpn_buy_automatic;   // hold to keep firing

    [Header("Bullet Feel")]
    [SerializeField] public float wpn_buy_bulletSpeed = 8f;   // units per second
    [SerializeField] public float wpn_buy_bulletSize = 1f;    // 1 = bullet prefab's normal size
    [SerializeField] public float wpn_buy_spread = 0f;        // total cone in degrees (0 = laser accurate)
    [SerializeField] public int wpn_buy_pellets = 1;          // bullets per shot (shotguns > 1)
    [SerializeField] public int wpn_buy_pierce = 0;           // extra enemies each bullet passes through
    [SerializeField] public bool wpn_buy_upgraded;

    private Spaceman activeBuyer;
    private float claimExpireTime;
    private Coroutine rollCoroutine;

    private void Awake()
    {

        if (_box_weapon_script.WPNS_ID_NAME.Count == 0)
        {
            Debug.LogError("Weapon dictionary is empty!");
            return;
        }
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            Spaceman spaceman = collision.GetComponent<Spaceman>();
            if (spaceman != null)
            {
                spaceman.RegisterMysteryBox(this);

                if (isUsed && claimExpireTime > 0f)
                {
                    Debug.Log($"Press interact to take {wpn_name}!");
                }
                else if (!isUsed && nextMysteryBoxTime > Time.time)
                {
                    Debug.Log("Mystery Box is cooling down!");
                }
                else
                {
                    Debug.Log($"In range of Mystery Box! Press interact to buy for {mysterybox_cost} Scrap.");
                }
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
                spaceman.UnregisterMysteryBox(this);
                Debug.Log($"Left {weaponName} range.");
            }
        }
    }
    public void Interact()
    {
        Spaceman spaceman = FindAnyObjectByType<Spaceman>();
        if (spaceman == null) return;

        if (!isUsed && Time.time >= nextMysteryBoxTime)
        {
            spaceman.TryBuyMysteryBox(this, mysterybox_cost, wpn_buy_id);
        }
        else if (isUsed && claimExpireTime > 0f && Time.time < claimExpireTime)
        {
            if (activeBuyer == null || spaceman == activeBuyer)
            {
                ApplyWeapon(spaceman);

                isUsed = false;
                activeBuyer = null;
                claimExpireTime = 0f;
                nextMysteryBoxTime = Time.time + box_cooldown_time;
            }
        }
    }

    public void UseMysteryBox(Spaceman spaceman)
    {
        if (_box_weapon_script == null)
        {
            Debug.LogError("Missing _box_weapon_script on Mysterybox_script!");
            return;
        }

        if (isUsed) return;

        int maxWeapons = spaceman.GetMaxWeapons();
        isUsed = true;
        activeBuyer = spaceman;

        // 1. Check if player already owns this weapon.
        int existingSlot = -1;

        for (int i = 0; i < maxWeapons; i++)
        {
            if (i < spaceman.weapon_ids.Count &&
                (int)spaceman.weapon_ids[i] == wpn_buy_id)
            {
                existingSlot = i;
                break;
            }
        }

        if (rollCoroutine != null)
        {
            StopCoroutine(rollCoroutine);
        }

        rollCoroutine = StartCoroutine(RollMysteryBoxRoutine(spaceman));
    }

    private IEnumerator RollMysteryBoxRoutine(Spaceman spaceman)
    {
        float elapsed = 0f;
        float cycleDelay = 0.08f;

        while (elapsed < roll_duration)
        {
            int previewId = Random.Range(3, 8);
            if (_box_weapon_script.WPNS_ID_NAME.TryGetValue(previewId, out string previewName))
            {
                Debug.Log($"Mystery Box cycling: {previewName}...");
            }

            yield return new WaitForSeconds(cycleDelay);
            elapsed += cycleDelay;

            if (elapsed > roll_duration * 0.65f)
            {
                cycleDelay = Mathf.Min(cycleDelay + 0.03f, 0.3f);
            }
        }

        int maxAttempts = 20;
        int rolledId = -1;
        bool foundUnlocked = false;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int candidateId = Random.Range(3, 8); // Randomly select a weapon from 3-7
            bool isLocked = IsWeaponLocked(spaceman, candidateId);
            _box_weapon_script.WPNS_LOCK_STATUS[candidateId] = isLocked ? "Locked" : "Unlocked";

            if (!isLocked)
            {
                rolledId = candidateId;
                foundUnlocked = true;
                break;
            }

            Debug.Log($"{_box_weapon_script.WPNS_ID_NAME[candidateId]} is locked, rerolling...");
        }

        if (!foundUnlocked)
        {
            Debug.Log("No unlocked weapons available after reroll attempts!");
            isUsed = false;
            nextMysteryBoxTime = Time.time + box_cooldown_time;
            activeBuyer = null;
            yield break;
        }

        wpn_buy_id = rolledId;
        wpn_name = _box_weapon_script.WPNS_ID_NAME[wpn_buy_id];
        weaponName = wpn_name;
        wpn_buy_mag_max = _box_weapon_script.wpn_mag_max_max_stats[wpn_buy_id];
        wpn_buy_reserve_max = _box_weapon_script.wpn_reserve_max_stats[wpn_buy_id];
        wpn_buy_damage = _box_weapon_script.wpn_damage_stats[wpn_buy_id];
        wpn_buy_reloadTime = _box_weapon_script.wpn_reloadTime_stats[wpn_buy_id];
        wpn_buy_fireRate = _box_weapon_script.wpn_fireRate_stats[wpn_buy_id];
        wpn_buy_automatic = _box_weapon_script.wpn_automatic_stats[wpn_buy_id];
        wpn_buy_bulletSpeed = _box_weapon_script.wpn_bullet_speed_stats[wpn_buy_id];
        wpn_buy_bulletSize = _box_weapon_script.wpn_bullet_size_stats[wpn_buy_id];
        wpn_buy_spread = _box_weapon_script.wpn_spread_stats[wpn_buy_id];
        wpn_buy_pellets = _box_weapon_script.wpn_pellets_stats[wpn_buy_id];
        wpn_buy_pierce = _box_weapon_script.wpn_pierce_stats[wpn_buy_id];

        claimExpireTime = Time.time + claim_window_time;
        Debug.Log($"Mystery Box ready: {wpn_name}! Press interact within {claim_window_time}s to claim.");
    }

    private bool IsWeaponLocked(Spaceman spaceman, int weaponId)
    {
        if (spaceman == null || spaceman.weapon_ids == null) return false;

        for (int i = 0; i < spaceman.weapon_ids.Count; i++)
        {
            if ((int)spaceman.weapon_ids[i] == weaponId)
            {
                return true;
            }
        }

        return false;
    }

    // Applied to the player when the purchase/claim succeeds
    public void ApplyWeapon(Spaceman spaceman)
    {
        int maxWeapons = spaceman.GetMaxWeapons();
        //fill in the empty slots
        while (spaceman.weapon_ids.Count < maxWeapons)
        {
            spaceman.weapon_ids.Add(-1);
        }

        int targetSlot = -1;

        for (int i = 0; i < maxWeapons; i++)
        {
            if ((int)spaceman.weapon_ids[i] == -1)
            {
                targetSlot = i;
                break;
            }
        }

        if (targetSlot == -1)
        {
            for (int i = 0; i < maxWeapons; i++)
            {
                if ((int)spaceman.weapon_ids[i] == spaceman.prime_wpn_id)
                {
                    targetSlot = i;
                    break;
                }
            }
        }

        if (targetSlot == -1)
        {
            Debug.LogWarning("Could not find a weapon slot to replace!");
            return;
        }

        spaceman.weapon_ids[targetSlot] = wpn_buy_id;

        if (targetSlot == 0) {
            spaceman.wpn1_id = wpn_buy_id;
            spaceman.wpn1_mag_max = wpn_buy_mag_max;
            spaceman.wpn1_mag = wpn_buy_mag_max;
            spaceman.wpn1_reserve_max = wpn_buy_reserve_max;
            spaceman.wpn1_reserve = wpn_buy_reserve_max;
            spaceman.wpn1_damage = wpn_buy_damage;
            spaceman.wp1_reloadTime = wpn_buy_reloadTime;
            spaceman.wp1_fireRate = wpn_buy_fireRate;
            spaceman.wp1_upgraded = wpn_buy_upgraded;
            spaceman.wp1_automatic = wpn_buy_automatic;
            spaceman.wp1_bulletSpeed = wpn_buy_bulletSpeed;
            spaceman.wp1_bulletSize = wpn_buy_bulletSize;
            spaceman.wp1_spread = wpn_buy_spread;
            spaceman.wp1_pellets = wpn_buy_pellets;
            spaceman.wp1_pierce = wpn_buy_pierce;
            if (spaceman.PERKS_ORDER.ContainsValue("Double Trouble Tonic"))
            {
                spaceman.wp1_fireRate = spaceman.wp1_fireRate / 2;
                spaceman.wp1_pellets *= 2;
            }
            if (spaceman.PERKS_ORDER.ContainsValue("Fizzy Fastness"))
            {
                spaceman.wp1_reloadTime = spaceman.wp1_reloadTime / 2;
            }
        }
        if (targetSlot == 1) {
            spaceman.wpn2_id = wpn_buy_id;
            spaceman.wpn2_mag_max = wpn_buy_mag_max;
            spaceman.wpn2_mag = wpn_buy_mag_max;
            spaceman.wpn2_reserve_max = wpn_buy_reserve_max;
            spaceman.wpn2_reserve = wpn_buy_reserve_max;
            spaceman.wpn2_damage = wpn_buy_damage;
            spaceman.wp2_reloadTime = wpn_buy_reloadTime;
            spaceman.wp2_fireRate = wpn_buy_fireRate;
            spaceman.wp2_upgraded = wpn_buy_upgraded;
            spaceman.wp2_automatic = wpn_buy_automatic;
            spaceman.wp2_bulletSpeed = wpn_buy_bulletSpeed;
            spaceman.wp2_bulletSize = wpn_buy_bulletSize;
            spaceman.wp2_spread = wpn_buy_spread;
            spaceman.wp2_pellets = wpn_buy_pellets;
            spaceman.wp2_pierce = wpn_buy_pierce;
            if (spaceman.PERKS_ORDER.ContainsValue("Double Trouble Tonic"))
            {
                spaceman.wp2_fireRate = spaceman.wp2_fireRate / 2;
                spaceman.wp2_pellets *= 2;
            }
            if (spaceman.PERKS_ORDER.ContainsValue("Fizzy Fastness"))
            {
                spaceman.wp2_reloadTime = spaceman.wp2_reloadTime / 2;
            }
        }
        if (targetSlot == 2)
        {
            spaceman.wpn3_id = wpn_buy_id;
            spaceman.wpn3_mag_max = wpn_buy_mag_max;
            spaceman.wpn3_mag = wpn_buy_mag_max;
            spaceman.wpn3_reserve_max = wpn_buy_reserve_max;
            spaceman.wpn3_reserve = wpn_buy_reserve_max;
            spaceman.wpn3_damage = wpn_buy_damage;
            spaceman.wp3_reloadTime = wpn_buy_reloadTime;
            spaceman.wp3_fireRate = wpn_buy_fireRate;
            spaceman.wp3_upgraded = wpn_buy_upgraded;
            spaceman.wp3_automatic = wpn_buy_automatic;
            spaceman.wp3_bulletSpeed = wpn_buy_bulletSpeed;
            spaceman.wp3_bulletSize = wpn_buy_bulletSize;
            spaceman.wp3_spread = wpn_buy_spread;
            spaceman.wp3_pellets = wpn_buy_pellets;
            spaceman.wp3_pierce = wpn_buy_pierce;
            if (spaceman.PERKS_ORDER.ContainsValue("Double Trouble Tonic"))
            {
                spaceman.wp3_fireRate = spaceman.wp3_fireRate / 2;
                spaceman.wp3_pellets *= 2;
            }
            if (spaceman.PERKS_ORDER.ContainsValue("Fizzy Fastness"))
            {
                spaceman.wp3_reloadTime = spaceman.wp3_reloadTime / 2;
            }
        }

        Debug.Log($"Purchased {weaponName} in slot {targetSlot + 1}!");
        Debug.Log($"Inventory: {string.Join(", ", spaceman.weapon_ids.ToArray())}");
        Debug.Log($"Active weapon: {spaceman.prime_wpn_id}");

        spaceman.EquipWeapon(wpn_buy_id);
    }
}