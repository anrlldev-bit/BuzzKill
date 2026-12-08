using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuzzKill
{
    public enum Bug { Common, Fly, Malaria, Dengue, Giant, Queen, Commander, Ghost, Golden, Bloated, Glitch }
    public enum Weapon { Hands, Swatter, Racket, Spray, Net }
    public enum Goal { Kill, CritKill, ClapKill, Combo, UseWeaponKill, HealthAbove, DangerousKill, Larvae, Nests, Survive, Boss }

    [Serializable]
    public class EnemyDef
    {
        public Bug type;
        public string name;
        public float health, speed, damage, attackRange, attackCooldown, size, evade, disease;
        public int gold, xp;
        public bool Boss => type >= Bug.Giant && type <= Bug.Commander;
        public bool Anomaly => type >= Bug.Ghost;
        public bool Dangerous => type == Bug.Malaria || type == Bug.Dengue;

        public EnemyDef(Bug type, string name, float health, float speed, float damage, float cooldown, float size, float evade, float disease, int gold, int xp)
        {
            this.type = type; this.name = name; this.health = health; this.speed = speed; this.damage = damage;
            attackCooldown = cooldown; this.size = size; this.evade = evade; this.disease = disease;
            this.gold = gold; this.xp = xp;
            attackRange = 0.45f + size * 0.5f;
        }
    }

    [Serializable]
    public class WeaponDef
    {
        public Weapon type;
        public string name, description;
        public int price;
        public float damage, range, radius, cooldown;
        public int capacity, refillCost;

        public WeaponDef(Weapon type, string name, string description, int price, float damage, float range, float radius, float cooldown, int capacity, int refillCost)
        {
            this.type = type; this.name = name; this.description = description; this.price = price; this.damage = damage;
            this.range = range; this.radius = radius; this.cooldown = cooldown; this.capacity = capacity; this.refillCost = refillCost;
        }
    }

    [Serializable]
    public class MissionDef
    {
        public string id, title, description;
        public Goal goal;
        public int target, gold, xp;

        public MissionDef(string id, string title, string description, Goal goal, int target, int gold, int xp)
        {
            this.id = id; this.title = title; this.description = description; this.goal = goal;
            this.target = target; this.gold = gold; this.xp = xp;
        }
    }

    [Serializable]
    public class SpawnWeight
    {
        public Bug type;
        public int weight;
    }

    [Serializable]
    public class StageDef
    {
        public string name, difficulty, intro;
        public int maxAlive;
        public float spawnDelay;
        public List<SpawnWeight> spawns = new List<SpawnWeight>();
        public List<MissionDef> missions = new List<MissionDef>();
    }
}
