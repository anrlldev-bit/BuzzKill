using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuzzKill
{
    public enum Skill { SwingSpeed, CritChance, Damage, ClapRadius, MaxHealth, BiteResist, DiseaseResist, Recovery, Hearing, Detection, LarvaeSense, GoldBonus, XpBonus, LarvaeSale }

    // Single owner of gold, XP, levels, skills and purchases.
    public static class Progress
    {
        public const int SkillCount = 14, SkillMax = 5;

        public static readonly string[] SkillNames = { "Swing Speed", "Critical Chance", "Damage", "Clap Radius", "Max Health", "Bite Resist", "Disease Resist", "Recovery Speed", "Hearing Range", "Enemy Detection", "Larvae Detection", "Gold Multiplier", "XP Bonus", "Larvae Sale" };

        static SaveData D => SaveSystem.Data;

        public static int Rank(Skill s) => D.skills[(int)s];
        public static float Bonus(Skill s, float perRank) => 1f + Rank(s) * perRank;
        public static float MaxHealth => Balance.I.playerHealth + Rank(Skill.MaxHealth) * 15;
        public static int XpToNext => Mathf.RoundToInt(Balance.I.xpBase * Mathf.Pow(Balance.I.xpGrowth, D.level - 1));

        public static void EarnGold(int amount)
        {
            if (amount <= 0) return;
            D.gold += amount;
            D.stats.goldEarned += amount;
        }

        public static void EarnXp(int amount)
        {
            if (amount <= 0) return;
            D.xp += amount;
            D.stats.xpEarned += amount;
            while (D.xp >= XpToNext)
            {
                D.xp -= XpToNext;
                D.level++;
                D.skillPoints++;
                Game.Notify($"LEVEL UP! Level {D.level}  (+1 skill point)", new Color(.4f, 1f, .9f));
                Sound.Play("level");
            }
        }

        public static bool Spend(int price)
        {
            if (price < 0 || D.gold < price)
            {
                Game.Notify($"Not enough gold: need {price} G, have {D.gold} G", new Color(1f, .5f, .45f));
                Sound.Play("deny");
                return false;
            }
            D.gold -= price;
            Sound.Play("buy");
            return true;
        }

        public static bool Owns(Weapon w) => D.weapons.Contains((int)w);

        public static bool BuyWeapon(Weapon w)
        {
            var def = Balance.I.Gun(w);
            if (Owns(w) || !Spend(def.price)) return false;
            D.weapons.Add((int)w);
            if (w == Weapon.Racket) D.racketCharge = def.capacity;
            if (w == Weapon.Spray) D.sprayCharge = def.capacity;
            Game.Notify($"Bought {def.name}. Press {(int)w + 1} to hold it.", Color.white);
            SaveSystem.Save();
            return true;
        }

        public static int Charge(Weapon w) => w == Weapon.Racket ? D.racketCharge : w == Weapon.Spray ? D.sprayCharge : 0;

        public static bool Refill(Weapon w)
        {
            var def = Balance.I.Gun(w);
            if (!Owns(w) || def.capacity == 0) return false;
            if (Charge(w) >= def.capacity) { Game.Notify(def.name + " is already full", Color.white); return false; }
            if (!Spend(def.refillCost)) return false;
            if (w == Weapon.Racket) D.racketCharge = def.capacity; else D.sprayCharge = def.capacity;
            Game.Notify(def.name + " refilled", Color.white);
            return true;
        }

        public static bool BuyMedicine()
        {
            if (D.medicine >= 99 || !Spend(Balance.I.medicinePrice)) return false;
            D.medicine++;
            return true;
        }

        public static bool BuyVitamin()
        {
            if (D.vitamins >= 99 || !Spend(Balance.I.vitaminPrice)) return false;
            D.vitamins++;
            return true;
        }

        public static bool Upgrade(Skill s)
        {
            if (D.skillPoints <= 0 || Rank(s) >= SkillMax) { Sound.Play("deny"); return false; }
            D.skillPoints--;
            D.skills[(int)s]++;
            if (s == Skill.MaxHealth) D.health = Mathf.Min(MaxHealth, D.health + 15);
            Sound.Play("level");
            SaveSystem.Save();
            return true;
        }

        public static int SellLarvae()
        {
            int n = D.larvaeHeld;
            if (n == 0) { Game.Notify("No larvae to sell. Scoop some from water with the net.", Color.white); return 0; }
            int pay = Mathf.RoundToInt(n * Balance.I.larvaePrice * Bonus(Skill.LarvaeSale, .12f));
            D.larvaeHeld = 0;
            EarnGold(pay);
            Sound.Play("buy");
            Game.Notify($"Sold {n} larvae as fish food: +{pay} G", new Color(1f, .85f, .3f));
            SaveSystem.Save();
            return pay;
        }

        public static void RewardKill(EnemyDef def, bool crit, out int gold, out int xp)
        {
            int mult = crit ? 2 : 1;
            gold = Mathf.RoundToInt(def.gold * mult * Bonus(Skill.GoldBonus, .1f));
            xp = Mathf.RoundToInt(def.xp * mult * Bonus(Skill.XpBonus, .1f));
            EarnGold(gold);
            EarnXp(xp);
        }
    }

    // Fictional game mechanic, not a medical simulation.
    public static class Health
    {
        public static float LastHurt = -99;
        public static int BitesThisSwarm;
        static float cough, dot;
        static SaveData D => SaveSystem.Data;

        // 0 healthy, 1 mild, 2 moderate, 3 critical
        public static int Level => D.disease >= 70 ? 3 : D.disease >= 35 ? 2 : D.disease > 0.5f ? 1 : 0;
        public static string LevelName => new[] { "HEALTHY", "MILD", "MODERATE", "CRITICAL" }[Level];
        public static float SpeedFactor => new[] { 1f, 1f, .8f, .65f }[Level];

        public static void Bite(float damage, float disease)
        {
            if (Game.State != GameState.Playing) return;
            damage *= 1f - Progress.Rank(Skill.BiteResist) * .08f;
            D.health -= damage;
            D.disease = Mathf.Clamp(D.disease + disease * (1f - Progress.Rank(Skill.DiseaseResist) * .12f), 0, 100);
            D.stats.damageTaken += damage;
            BitesThisSwarm++;
            LastHurt = Time.time;
            Sound.Play("hurt");
            CheckDeath();
        }

        public static bool TakeMedicine()
        {
            if (D.medicine <= 0) { Game.Notify("No medicine. Buy some at the shop.", Color.white); return false; }
            D.medicine--;
            D.disease = Mathf.Max(0, D.disease - 60);
            D.health = Mathf.Min(Progress.MaxHealth, D.health + 15);
            Sound.Play("buy");
            Game.Notify("Medicine taken: disease reduced", new Color(.5f, 1f, .6f));
            return true;
        }

        public static bool TakeVitamin()
        {
            if (D.vitamins <= 0) { Game.Notify("No vitamins. Buy some at the shop.", Color.white); return false; }
            D.vitamins--;
            D.health = Mathf.Min(Progress.MaxHealth, D.health + 40);
            Sound.Play("buy");
            Game.Notify("Vitamin taken: +40 health", new Color(.5f, 1f, .6f));
            return true;
        }

        static void CheckDeath()
        {
            if (D.health > 0) return;
            D.health = 0;
            Game.I.Die();
        }

        public static void Tick(float dt)
        {
            if (D.disease > 0)
            {
                D.disease = Mathf.Max(0, D.disease - dt * .15f * Progress.Bonus(Skill.Recovery, .5f));
                cough -= dt;
                if (cough <= 0)
                {
                    Sound.Play("cough", .6f);
                    cough = new[] { 12f, 12f, 8f, 4.5f }[Level];
                }
                if (Level == 3 && (dot -= dt) <= 0)
                {
                    dot = 3;
                    D.health -= 2;
                    CheckDeath();
                }
            }
            if (Time.time - LastHurt > 8 && Level < 2 && D.health > 0)
                D.health = Mathf.Min(Progress.MaxHealth, D.health + dt * .6f * Progress.Bonus(Skill.Recovery, .4f));
        }
    }

    public class Mission
    {
        public MissionDef def;
        public float progress;
        public bool done;
    }

    public static class Missions
    {
        public static readonly List<Mission> Active = new List<Mission>();
        public static int Combo;
        static float comboTime;
        static SaveData D => SaveSystem.Data;

        public static readonly string[,] Achievements =
        {
            { "first", "FIRST BLOOD", "Kill your first insect." },
            { "slap", "SLAP MASTER", "Kill 50 insects with bare hands." },
            { "clap", "CLAP OF DEATH", "Perform 25 clap kills." },
            { "pest", "PEST CONTROL", "Eliminate 100 insects." },
            { "larvae", "LARVAE FARMER", "Collect 100 larvae." },
            { "survivor", "SURVIVOR", "Survive a swarm without being bitten." },
            { "all", "EXTERMINATOR", "Complete all stages." },
        };

        static readonly MissionDef Side = new MissionDef("side-clap", "Applause", "Side mission: 2 clap kills.", Goal.ClapKill, 2, 30, 40);

        public static MissionDef Daily
        {
            get
            {
                int pick = DateTime.Now.DayOfYear % 3;
                if (pick == 0) return new MissionDef("daily", "Daily: Swat Team", "Kill 20 insects today.", Goal.Kill, 20, 100, 100);
                if (pick == 1) return new MissionDef("daily", "Daily: Precision", "Get 8 critical kills today.", Goal.CritKill, 8, 100, 100);
                return new MissionDef("daily", "Daily: Fish Supplier", "Collect 15 larvae today.", Goal.Larvae, 15, 100, 100);
            }
        }

        public static void Begin(int stage)
        {
            Active.Clear();
            foreach (var m in Balance.I.stages[stage].missions) Active.Add(new Mission { def = m });
            Active.Add(new Mission { def = Side });
            Combo = 0;
            comboTime = -99;
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            if (D.dailyDate != today)
            {
                D.dailyDate = today;
                D.dailyProgress = 0;
                D.dailyDone = false;
            }
        }

        public static bool IsSide(Mission m) => m.def.id.StartsWith("side");
        public static bool StageCleared => Active.Count > 0 && Active.TrueForAll(m => m.done || IsSide(m));
        public static Mission Find(Goal g) => Active.Find(m => m.def.goal == g && !m.done);

        public static void Add(Goal goal, float amount = 1)
        {
            foreach (var m in Active)
            {
                if (m.done || m.def.goal != goal) continue;
                m.progress = goal == Goal.Combo ? Mathf.Max(m.progress, amount) : m.progress + amount;
                if (m.progress >= m.def.target) Complete(m);
            }
            var daily = Daily;
            if (!D.dailyDone && daily.goal == goal)
            {
                D.dailyProgress += Mathf.RoundToInt(amount);
                if (D.dailyProgress >= daily.target)
                {
                    D.dailyDone = true;
                    Progress.EarnGold(daily.gold);
                    Progress.EarnXp(daily.xp);
                    Game.Notify($"{daily.title} complete! +{daily.gold} G", new Color(1f, .8f, .2f));
                }
            }
        }

        static void Complete(Mission m)
        {
            m.done = true;
            m.progress = m.def.target;
            Progress.EarnGold(m.def.gold);
            Progress.EarnXp(m.def.xp);
            if (!D.missions.Contains(m.def.id)) D.missions.Add(m.def.id);
            Game.Notify($"MISSION COMPLETE: {m.def.title}  +{m.def.gold} G  +{m.def.xp} XP", new Color(.55f, 1f, .4f));
            Sound.Play("achieve");
        }

        public static void OnKill(EnemyDef def, bool crit, bool clap, Weapon weapon)
        {
            Combo = Time.time - comboTime <= Balance.I.comboWindow ? Combo + 1 : 1;
            comboTime = Time.time;
            D.stats.kills++;
            if (crit) D.stats.critKills++;
            if (clap) D.stats.clapKills++;
            if (weapon == Weapon.Hands) D.stats.handKills++;
            Add(Goal.Kill);
            if (crit) Add(Goal.CritKill);
            if (clap) Add(Goal.ClapKill);
            if (weapon != Weapon.Hands && weapon != Weapon.Net) Add(Goal.UseWeaponKill);
            if (def.Dangerous) Add(Goal.DangerousKill);
            if (def.Boss) Add(Goal.Boss);
            Add(Goal.Combo, Combo);
            CheckAchievements();
        }

        public static void Tick()
        {
            foreach (var m in Active)
                if (!m.done && m.def.goal == Goal.HealthAbove
                    && Active.TrueForAll(o => o == m || o.done || IsSide(o))
                    && D.health >= Balance.I.healthThreshold)
                    Complete(m);
        }

        public static void CheckAchievements()
        {
            if (D.stats.kills >= 1) Unlock("first");
            if (D.stats.handKills >= 50) Unlock("slap");
            if (D.stats.clapKills >= 25) Unlock("clap");
            if (D.stats.kills >= 100) Unlock("pest");
            if (D.stats.larvae >= 100) Unlock("larvae");
            if (D.completed) Unlock("all");
        }

        public static void Unlock(string id)
        {
            if (D.achievements.Contains(id)) return;
            D.achievements.Add(id);
            for (int i = 0; i < Achievements.GetLength(0); i++)
                if (Achievements[i, 0] == id) Game.Notify("ACHIEVEMENT UNLOCKED: " + Achievements[i, 1], new Color(1f, .75f, .2f));
            Sound.Play("achieve");
            SaveSystem.Save();
        }
    }
}
