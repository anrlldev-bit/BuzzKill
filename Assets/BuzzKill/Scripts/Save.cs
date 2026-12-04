using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BuzzKill
{
    [Serializable]
    public class Settings
    {
        public float master = 0.8f, music = 0.5f, sfx = 0.9f;
        public float sensitivity = 1f, speed = 1f, effects = 1f;
        public bool vignette = true, headBob = true, fullscreen = true;
        public int quality = 2;
    }

    [Serializable]
    public class Stats
    {
        public int kills, critKills, clapKills, handKills, goldEarned, xpEarned, larvae;
        public float damageTaken, survivalTime;
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public bool started, completed;
        public int stage, unlocked = 1, level = 1, xp, gold, skillPoints;
        public float health = 100, disease;
        public List<int> weapons = new List<int>();
        public int[] skills = new int[Progress.SkillCount];
        public int racketCharge, sprayCharge, medicine, vitamins, larvaeHeld;
        public List<string> missions = new List<string>();
        public List<string> achievements = new List<string>();
        public string dailyDate = "";
        public int dailyProgress;
        public bool dailyDone;
        public Stats stats = new Stats();
        public Settings settings = new Settings();
    }

    public static class SaveSystem
    {
        // Automated tests pass -bksave <folder> so they never touch the real save.
        public static string Folder
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-bksave");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
            }
        }

        static string MainFile => Path.Combine(Folder, "save.json");
        static string BackupFile => Path.Combine(Folder, "save.bak");

        public static SaveData Data;

        public static SaveData New()
        {
            var d = new SaveData { gold = Balance.I.startGold, level = Balance.I.startLevel, health = Balance.I.playerHealth };
            d.weapons.Add((int)Weapon.Hands);
            d.weapons.Add((int)Weapon.Net);
            return d;
        }

        public static void Load() => Data = Read(MainFile) ?? Read(BackupFile) ?? New();

        static SaveData Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (d == null || d.version != 1) return null;
                Validate(d);
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save unreadable: " + e.Message);
                return null;
            }
        }

        public static void Validate(SaveData d)
        {
            d.unlocked = Mathf.Clamp(d.unlocked, 1, Balance.I.stages.Count);
            d.stage = Mathf.Clamp(d.stage, 0, d.unlocked - 1);
            d.level = Mathf.Clamp(d.level, 1, 99);
            d.xp = Mathf.Max(0, d.xp);
            d.gold = Mathf.Max(0, d.gold);
            d.skillPoints = Mathf.Clamp(d.skillPoints, 0, 99);
            d.disease = Mathf.Clamp(d.disease, 0, 100);
            if (d.skills == null) d.skills = new int[Progress.SkillCount];
            if (d.skills.Length != Progress.SkillCount) Array.Resize(ref d.skills, Progress.SkillCount);
            for (int i = 0; i < d.skills.Length; i++) d.skills[i] = Mathf.Clamp(d.skills[i], 0, Progress.SkillMax);
            d.weapons ??= new List<int>();
            d.weapons.RemoveAll(w => w < 0 || w > (int)Weapon.Net);
            if (!d.weapons.Contains((int)Weapon.Hands)) d.weapons.Add((int)Weapon.Hands);
            if (!d.weapons.Contains((int)Weapon.Net)) d.weapons.Add((int)Weapon.Net);
            d.medicine = Mathf.Clamp(d.medicine, 0, 99);
            d.vitamins = Mathf.Clamp(d.vitamins, 0, 99);
            d.larvaeHeld = Mathf.Clamp(d.larvaeHeld, 0, Balance.I.larvaeCapacity);
            d.racketCharge = Mathf.Clamp(d.racketCharge, 0, Balance.I.Gun(Weapon.Racket).capacity);
            d.sprayCharge = Mathf.Clamp(d.sprayCharge, 0, Balance.I.Gun(Weapon.Spray).capacity);
            d.missions ??= new List<string>();
            d.achievements ??= new List<string>();
            d.stats ??= new Stats();
            d.settings ??= new Settings();
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var tmp = MainFile + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(MainFile)) File.Copy(MainFile, BackupFile, true);
                File.Copy(tmp, MainFile, true);
                File.Delete(tmp);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save failed: " + e.Message);
            }
        }

        public static void Reset()
        {
            var keep = Data.settings;
            Data = New();
            Data.settings = keep;
            Save();
        }
    }
}
