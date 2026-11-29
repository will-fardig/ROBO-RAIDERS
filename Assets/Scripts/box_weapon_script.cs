using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public class box_weapon_script
{
    [SerializeField] public Dictionary<int, string> WPNS_LOCK_STATUS = new Dictionary<int, string>();
    [SerializeField] public Dictionary<int, string> WPNS_ID_NAME = new Dictionary<int, string>();
    [SerializeField] public Dictionary<int, int> wpn_mag_max_max_stats = new Dictionary<int, int>();
    [SerializeField] public Dictionary<int, int> wpn_reserve_max_stats = new Dictionary<int, int>();
    [SerializeField] public Dictionary<int,int> wpn_damage_stats = new Dictionary<int, int>();
    [SerializeField] public Dictionary<int, float> wpn_reloadTime_stats = new Dictionary<int, float>();
    [SerializeField] public Dictionary<int,float> wpn_fireRate_stats = new Dictionary<int, float>();
    [SerializeField] public Dictionary<int, bool> wpn_automatic_stats = new Dictionary<int, bool>();
    [SerializeField] public Dictionary<int,float> wpn_bullet_speed_stats = new Dictionary<int, float>();
    [SerializeField] public Dictionary<int, float> wpn_bullet_size_stats = new Dictionary<int, float>();
    [SerializeField] public Dictionary<int, float> wpn_spread_stats = new Dictionary<int, float>();
    [SerializeField] public Dictionary<int, int> wpn_pellets_stats = new Dictionary<int, int>();
    [SerializeField] public Dictionary<int, int> wpn_pierce_stats = new Dictionary<int, int>();
    public box_weapon_script()
    {
        AddWeaponsList();
    }

    public void AddWeaponsList()
    {
        WPNS_ID_NAME.Clear();
        WPNS_LOCK_STATUS.Clear();
        wpn_mag_max_max_stats.Clear();
        wpn_reserve_max_stats.Clear();
        wpn_damage_stats.Clear();
        wpn_reloadTime_stats.Clear();
        wpn_fireRate_stats.Clear();
        wpn_automatic_stats.Clear();
        wpn_bullet_speed_stats.Clear();
        wpn_bullet_size_stats.Clear();
        wpn_spread_stats.Clear();
        wpn_pellets_stats.Clear();
        wpn_pierce_stats.Clear();

        RegisterWeapon(
            id: 3,
            name: "SPAS-12",
            lockStatus: "Unlocked",
            magMax: 5,
            reserveMax: 40,
            damage: 15,
            reloadTime: 6f,
            fireRate: 0.5f,
            automatic: false,
            bulletSpeed: 20f,
            bulletSize: 1.2f,
            spread: 60f,
            pellets: 6,
            pierce: 2
        );

        RegisterWeapon(
            id: 4,
            name: "L-KAR98",
            lockStatus: "Unlocked",
            magMax: 40,
            reserveMax: 200,
            damage: 6,
            reloadTime: 2f,
            fireRate: 0.1f,
            automatic: true,
            bulletSpeed: 20f,
            bulletSize: 0.75f,
            spread: 1f,
            pellets: 1,
            pierce: 0
        );

        RegisterWeapon(
            id: 5,
            name: "P-30",
            lockStatus: "Unlocked",
            magMax: 50,
            reserveMax: 250,
            damage: 10,
            reloadTime: 2f,
            fireRate: 0.1f,
            automatic: true,
            bulletSpeed: 20f,
            bulletSize: 1f,
            spread: 1f,
            pellets: 1,
            pierce: 0
        );

        RegisterWeapon(
            id: 6,
            name: "ICR-30",
            lockStatus: "Unlocked",
            magMax: 40,
            reserveMax: 360,
            damage: 15,
            reloadTime: 4.0f,
            fireRate: 0.1f,
            automatic: true,
            bulletSpeed: 20f,
            bulletSize: 1f,
            spread: 1f,
            pellets: 1,
            pierce: 1
        );

        RegisterWeapon( //the wonderweapon
            id: 7,
            name: "CrossRay Mark I",
            lockStatus: "Unlocked",
            magMax: 20,
            reserveMax: 220,
            damage: 1000,
            reloadTime: 2f,
            fireRate: 0.1f,
            automatic: true,
            bulletSpeed: 20f,
            bulletSize: 1f,
            spread: 4f,
            pellets: 2,
            pierce: 5
        );
    }

    private void RegisterWeapon(int id,string name,string lockStatus,int magMax,int reserveMax,int damage,float reloadTime,float fireRate,bool automatic,float bulletSpeed,float bulletSize,float spread,int pellets,int pierce)
    {
        WPNS_ID_NAME[id] = name;
        WPNS_LOCK_STATUS[id] = lockStatus;
        wpn_mag_max_max_stats[id] = magMax;
        wpn_reserve_max_stats[id] = reserveMax;
        wpn_damage_stats[id] = damage;
        wpn_reloadTime_stats[id] = reloadTime;
        wpn_fireRate_stats[id] = fireRate;
        wpn_automatic_stats[id] = automatic;
        wpn_bullet_speed_stats[id] = bulletSpeed;
        wpn_bullet_size_stats[id] = bulletSize;
        wpn_spread_stats[id] = spread;
        wpn_pellets_stats[id] = pellets;
        wpn_pierce_stats[id] = pierce;
    }
}