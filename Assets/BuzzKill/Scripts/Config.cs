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

    // All tunable numbers. The editor setup writes Resources/Balance.asset so they can be edited in the Inspector.
    public class Balance : ScriptableObject
    {
        public int startGold = 0, startLevel = 1;
        public float xpBase = 60, xpGrowth = 1.35f;
        public float playerHealth = 100, walkSpeed = 3.2f, sprintMultiplier = 1.6f;
        public float critSwingSpeed = 900f; // mouse pixels per second
        public float critBaseChance = 0.05f, comboWindow = 4f;
        public int larvaeCapacity = 20, larvaePrice = 8;
        public int medicinePrice = 40, vitaminPrice = 30;
        public float healthThreshold = 60;
        public float jumpSpeed = 5.6f, gravity = 12f;
        public float anomalyChance = 0.12f;
        public List<EnemyDef> enemies = new List<EnemyDef>();
        public List<WeaponDef> weapons = new List<WeaponDef>();
        public List<StageDef> stages = new List<StageDef>();

        static Balance current;
        public static Balance I
        {
            get
            {
                if (current == null) current = Resources.Load<Balance>("Balance");
                if (current == null) { current = CreateInstance<Balance>(); current.FillDefaults(); }
                return current;
            }
        }

        public EnemyDef Enemy(Bug b) => enemies.Find(e => e.type == b);
        public WeaponDef Gun(Weapon w) => weapons.Find(e => e.type == w);

        public void FillDefaults()
        {
            enemies = new List<EnemyDef>
            {
                //          type           name                health speed damage cooldown size evade disease gold xp
                new EnemyDef(Bug.Common,   "Common Mosquito",   10, 0.9f,  3, 2.4f, 0.16f, 0.10f,  0,   5,   8),
                new EnemyDef(Bug.Fly,      "House Fly",         18, 1.7f,  2, 2.6f, 0.16f, 0.35f,  0,   8,  12),
                new EnemyDef(Bug.Malaria,  "Malaria Mosquito",  30, 1.5f,  6, 1.6f, 0.19f, 0.25f, 14,  15,  22),
                new EnemyDef(Bug.Dengue,   "Dengue Mosquito",   34, 1.7f,  7, 1.5f, 0.19f, 0.30f, 20,  18,  28),
                new EnemyDef(Bug.Giant,    "Giant Mosquito",   600, 1.5f, 16, 2.2f, 0.95f, 0f,    18, 250, 300),
                new EnemyDef(Bug.Queen,    "Mosquito Queen",   500, 1.1f, 12, 2.5f, 0.8f,  0f,    14, 220, 280),
                new EnemyDef(Bug.Commander,"Swarm Commander",  450, 2.0f, 10, 1.8f, 0.65f, 0.1f,  12, 220, 280),
                new EnemyDef(Bug.Ghost,    "Ghost Mosquito",    30, 1.3f,  6, 2.0f, 0.2f,  0.2f,   8,  40,  55),
                new EnemyDef(Bug.Golden,   "Golden Mosquito",   34, 2.6f,  0, 9.0f, 0.18f, 0.6f,   0, 150,  90),
                new EnemyDef(Bug.Bloated,  "Bloated Mosquito",  44, 0.7f,  5, 2.4f, 0.26f, 0f,     6,  30,  45),
                new EnemyDef(Bug.Glitch,   "Glitch Mosquito",   30, 2.1f,  4, 1.8f, 0.2f,  0.3f,   4,  25,  40),
            };
            weapons = new List<WeaponDef>
            {
                //            type            name               description                                                     price dmg range radius cd capacity refill
                new WeaponDef(Weapon.Hands,   "Bare Hands",      "Free. Left or right click to slap, both buttons to clap.",          0, 12, 1.5f, 0.22f, 0.4f,    0,  0),
                new WeaponDef(Weapon.Swatter, "Plastic Swatter", "Wider head, longer reach, moderate damage.",                      120, 22, 2.1f, 0.34f, 0.5f,    0,  0),
                new WeaponDef(Weapon.Racket,  "Electric Racket", "Huge zapping mesh. Every swing uses one battery charge.",         380, 45, 2.2f, 0.46f, 0.6f,   40, 25),
                new WeaponDef(Weapon.Spray,   "Mosquito Spray",  "Hold click for a cone of mist that hits many insects.",           260,  6, 3.2f, 0.9f,  0.12f, 100, 30),
                new WeaponDef(Weapon.Net,     "Larvae Net",      "Scoops larvae out of water. Weak against flying insects.",          0,  4, 2.4f, 0.3f,  0.6f,    0,  0),
            };

            stages = new List<StageDef>();
            var s = Stage("Bedroom", "Easy", "Something is buzzing next to your ear. Slap it. Flick the mouse fast while clicking for a CRITICAL hit.", 4, 2f, "Common:1");
            Add(s, "Night Shift", Goal.Kill, 5, "Eliminate 5 mosquitoes.", 40, 50);
            Add(s, "Hard Slap", Goal.CritKill, 3, "Finish 3 mosquitoes with critical hits.", 40, 50);
            s = Stage("Living Room", "Easy - Medium", "Flies joined in. The SHOP is outside: leave by the front door, press E at the blue counter, get a real tool.", 5, 1.8f, "Common:3 Fly:2");
            Add(s, "Pest Patrol", Goal.Kill, 10, "Eliminate 10 insects.", 60, 80);
            Add(s, "Chain Slapper", Goal.Combo, 3, "Get a 3-kill combo.", 50, 60);
            Add(s, "Tool Time", Goal.UseWeaponKill, 1, "Kill an insect with a bought weapon (swatter: 120 G).", 40, 60);
            s = Stage("Kitchen", "Medium", "Food attracts everything. A striped malaria mosquito was spotted.", 6, 1.7f, "Common:3 Fly:3 Malaria:1");
            Add(s, "Clean Kitchen", Goal.Kill, 15, "Eliminate 15 insects.", 90, 120);
            Add(s, "Gear Up", Goal.UseWeaponKill, 5, "Kill 5 insects with bought equipment.", 60, 80);
            Add(s, "Stay Healthy", Goal.HealthAbove, 1, "Finish the other missions with health above 60.", 70, 90);
            s = Stage("Bathroom", "Medium - Hard", "Standing water everywhere, full of larvae. Take the net (key 5).", 6, 1.5f, "Common:3 Malaria:2 Dengue:1");
            Add(s, "Danger Zone", Goal.DangerousKill, 6, "Eliminate 6 dangerous mosquitoes.", 120, 160);
            Add(s, "Clear the Infestation", Goal.Kill, 18, "Eliminate 18 insects.", 100, 120);
            Add(s, "Fish Food", Goal.Larvae, 6, "Collect 6 larvae from water with the net.", 80, 100);
            s = Stage("Backyard", "Hard", "Nests are hanging around the patio. Destroy them, then survive what comes out.", 7, 1.4f, "Common:3 Fly:2 Malaria:2 Dengue:1");
            Add(s, "Larvae Farmer", Goal.Larvae, 10, "Collect 10 larvae.", 100, 120);
            Add(s, "Nest Breaker", Goal.Nests, 3, "Destroy 3 mosquito nests.", 150, 180);
            Add(s, "Hold the Patio", Goal.Survive, 90, "Survive the swarm for 90 seconds.", 200, 250);
            s = Stage("Garden", "Very Hard", "The source of it all. Destroy the nests, face the Giant Mosquito, survive the last wave.", 8, 1.3f, "Common:3 Fly:2 Malaria:2 Dengue:2");
            Add(s, "Cut the Source", Goal.Nests, 4, "Destroy 4 infestation sources.", 200, 220);
            Add(s, "Giant Problem", Goal.Boss, 1, "Defeat the Giant Mosquito.", 300, 400);
            Add(s, "Big Swarm", Goal.Survive, 60, "Survive the final swarm for 60 seconds.", 200, 250);
            s = Stage("Final Challenge", "Extreme", "The Queen and the Swarm Commander want revenge. Survive and end it.", 9, 1.2f, "Common:2 Fly:2 Malaria:2 Dengue:2");
            Add(s, "Last Stand", Goal.Survive, 120, "Survive 120 seconds.", 300, 400);
            Add(s, "Royal Execution", Goal.Boss, 2, "Defeat the Mosquito Queen and the Swarm Commander.", 500, 600);
        }

        StageDef Stage(string name, string difficulty, string intro, int max, float delay, string spawns)
        {
            var s = new StageDef { name = name, difficulty = difficulty, intro = intro, maxAlive = max, spawnDelay = delay };
            foreach (var part in spawns.Split(' '))
            {
                var kv = part.Split(':');
                s.spawns.Add(new SpawnWeight { type = (Bug)Enum.Parse(typeof(Bug), kv[0]), weight = int.Parse(kv[1]) });
            }
            stages.Add(s);
            return s;
        }

        void Add(StageDef s, string title, Goal goal, int target, string description, int gold, int xp)
            => s.missions.Add(new MissionDef(stages.IndexOf(s) + "-" + s.missions.Count, title, description, goal, target, gold, xp));
    }
}
