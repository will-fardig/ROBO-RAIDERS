using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;

// Shows the name of the gun in your hand. Built to sit on a copy of AmmoCounterPanel.
public class WeaponNameUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Spaceman player;
    [SerializeField] private TMP_Text weaponNameText;

    [Header("Text")]
    [Tooltip("ID 0 isn't in any weapon list, so name the starting gun here.")]
    [SerializeField] private string startingWeaponName = "Pistol";
    [Tooltip("Added after the name once the gun has been through the Modding Machine.")]
    [SerializeField] private string upgradedSuffix = "+";
    [SerializeField] private bool allCaps = true;   // matches AMMO / SCRAP / HEALTH

    private readonly Dictionary<int, string> names = new Dictionary<int, string>();
    private int previousId = int.MinValue;
    private bool previousUpgraded;

    private void Start()
    {
        if (player == null) player = FindAnyObjectByType<Spaceman>();
        BuildNameList();
        UpdateDisplay();
    }

    private void Update()
    {
        if (player == null || weaponNameText == null) return;

        // Update the HUD only when the gun changes
        if (player.prime_wpn_id != previousId || player.wpn_prime_upgraded != previousUpgraded)
            UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        if (player == null || weaponNameText == null) return;

        int id = player.prime_wpn_id;
        string gun = names.TryGetValue(id, out string n) ? n : $"Weapon {id}";
        if (player.wpn_prime_upgraded) gun += upgradedSuffix;
        weaponNameText.text = allCaps ? gun.ToUpperInvariant() : gun;

        previousId = id;
        previousUpgraded = player.wpn_prime_upgraded;
    }

    // Names come from two places: the Mystery Box's weapon list (IDs 3-7)
    // and the wall buys placed in the scene (DMR-141, RK9...). The starting pistol is in neither.
    private void BuildNameList()
    {
        names.Clear();
        names[0] = startingWeaponName;

        foreach (var pair in new box_weapon_script().WPNS_ID_NAME)
            names[pair.Key] = pair.Value;

        FieldInfo nameField = typeof(wallbuy_script).GetField("weaponName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        foreach (wallbuy_script wb in FindObjectsByType<wallbuy_script>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string wbName = nameField?.GetValue(wb) as string;
            if (!string.IsNullOrEmpty(wbName) && !names.ContainsKey(wb.wpn_buy_id))
                names[wb.wpn_buy_id] = wbName;
        }
    }
}
