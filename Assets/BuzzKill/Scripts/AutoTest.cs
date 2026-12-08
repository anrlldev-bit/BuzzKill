using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace BuzzKill
{
    // Run the build with: -bktest <shotFolder> -bksave <tempFolder>
    // Drives the real systems, writes HD screenshots and a PASS/FAIL report, then quits.
    public class AutoTest : MonoBehaviour
    {
        string folder;
        int failures, shot, errors;
        StreamWriter log;

        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            // Uncapped windowless frames are so short that movement checks break; run like a real display.
            if (Application.isBatchMode) Application.targetFrameRate = 60;
            int i = Array.IndexOf(args, "-bktest");
            folder = args[i + 1];
            if (Array.IndexOf(args, "-bksave") < 0)
            {
                Debug.LogError("Refusing to test against the real save. Pass -bksave.");
                Application.Quit(2);
                yield break;
            }
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "test-report.txt")) { AutoFlush = true };
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    errors++;
                    log.WriteLine("ERROR " + message + "\n" + stack);
                }
            };
            Application.runInBackground = true;
            yield return Wait(1.5f);
            SaveSystem.Reset();

            var game = Game.I;
            var player = game.player;
            game.ToMenu();
            yield return Shot("main-menu");
            foreach (var page in new[] { "stages", "equipment", "achievements", "settings" })
            {
                game.ui.OpenPage(page);
                yield return Shot("menu-" + page);
            }

            game.NewGame();
            yield return Shot("stage1-intro");
            Check("new game starts with 0 gold, level 1", SaveSystem.Data.gold == 0 && SaveSystem.Data.level == 1);
            game.Play();
            yield return Wait(0.5f);
            yield return Shot("stage1-bedroom");

            // Slap a mosquito placed in front of the camera.
            game.spawner.Clear();
            Missions.Begin(0);
            var e = InFront(Bug.Common, 0.8f);
            yield return Shot("stage1-mosquito");
            e.transform.position = Ahead(0.8f);
            Check("slap hits and kills a common mosquito", player.Swing(1) && !e.Alive);
            Check("kill pays gold and XP", SaveSystem.Data.gold > 0 && SaveSystem.Data.stats.xpEarned > 0);
            yield return Wait(0.15f);
            yield return Shot("stage1-hit-feedback");

            yield return Wait(1f);
            e = InFront(Bug.Common, 0.75f);
            yield return null;
            e.transform.position = Ahead(0.75f);
            int claps = SaveSystem.Data.stats.clapKills;
            Check("clap kills an insect in the clap zone", player.Clap() && SaveSystem.Data.stats.clapKills == claps + 1);
            Check("clap has a cooldown", !player.Clap());
            yield return Wait(0.1f);
            yield return Shot("stage1-clap");

            yield return Wait(1f);
            e = InFront(Bug.Fly, 0.8f);
            yield return null;
            e.transform.position = Ahead(0.8f) + player.cam.transform.right * 3f;
            Check("a swing does not hit an insect out of reach", !player.Swing(1) && e.Alive);

            // Every insect model has two wings that move.
            game.spawner.Clear();
            var still = new System.Collections.Generic.List<string>();
            foreach (Bug type in System.Enum.GetValues(typeof(Bug)))
            {
                var bug = Enemy.Spawn(type, Ahead(2.5f));
                var l = Models.Find(bug.transform, "WingL");
                var r = Models.Find(bug.transform, "WingR");
                bool moved = false;
                if (l && r && (l.GetComponent<Renderer>().bounds.center.y < bug.transform.position.y
                    || r.GetComponent<Renderer>().bounds.center.y < bug.transform.position.y)) still.Add(type + "-below");
                if (l && r)
                {
                    var start = Quaternion.Inverse(bug.transform.rotation) * l.rotation;
                    for (int f = 0; f < 8 && !moved; f++)
                    {
                        yield return null;
                        moved = Quaternion.Angle(start, Quaternion.Inverse(bug.transform.rotation) * l.rotation) > 5f;
                    }
                }
                if (!moved) still.Add(type.ToString());
                game.spawner.Clear();
            }
            Check($"every insect has flapping wings on top ({string.Join(" ", still)})", still.Count == 0);

            // Jump height.
            game.spawner.Clear();
            yield return Wait(0.3f);
            float ground = player.transform.position.y, peak = ground;
            for (int f = 0; f < 5; f++) { player.Step(); yield return null; }
            player.Jump();
            for (float time = 0; time < 1.2f; time += Time.deltaTime)
            {
                yield return null;
                peak = Mathf.Max(peak, player.transform.position.y);
            }
            Check($"jump rises over 1 metre ({peak - ground:0.00} m)", peak - ground > 1f);

            // Market is outside the house.
            var market = Interactable.All.FindAll(x => x is ShopCounter || x is FishStall);
            Check("shop and fish stall are outside the house", market.Count == 2 && market.TrueForAll(x => x.transform.position.z < -9.5f));
            Check("front doors are open from stage 1", Interactable.All.FindAll(x => x is Door door && door.stageNeeded == 0).Count == 2);
            var shopAt = market[0].transform.position;
            player.Teleport(new Vector3(0, 0.05f, shopAt.z + 3.6f));
            player.LookAt(new Vector3(0, 1.1f, shopAt.z));
            yield return Shot("market-outside");

            // Anomalies.
            player.Teleport(game.world.PlayerStart);
            player.LookAt(player.cam.transform.position + Vector3.forward);
            game.spawner.Clear();
            Missions.Begin(0);
            foreach (var type in new[] { Bug.Ghost, Bug.Golden, Bug.Bloated, Bug.Glitch })
            {
                game.spawner.Clear();
                Game.Notes.Clear();
                var anomaly = Spawner.SpawnAnomaly(type, Ahead(1.1f));
                yield return null;
                anomaly.transform.position = Ahead(1.1f);
                yield return Shot("anomaly-" + type.ToString().ToLower());
                if (type == Bug.Ghost)
                {
                    yield return Wait(2.8f);
                    Check("ghost mosquito turns invisible", anomaly.Hidden);
                    anomaly.Hurt(1, false, false, Weapon.Hands);
                    Check("a hit reveals the ghost", !anomaly.Hidden);
                }
                else if (type == Bug.Bloated)
                {
                    var near = Enemy.Spawn(Bug.Common, anomaly.transform.position + Vector3.right * 0.6f);
                    float before2 = SaveSystem.Data.health;
                    anomaly.Hurt(999, false, false, Weapon.Hands);
                    Check("bloated mosquito explodes, kills neighbours, hurts player", !near.Alive && SaveSystem.Data.health < before2);
                    yield return Shot("anomaly-explosion");
                }
                else if (type == Bug.Glitch)
                {
                    anomaly.Hurt(999, false, false, Weapon.Hands);
                    var copies = Enemy.All.FindAll(x => x.Alive && x.split);
                    Check("glitch mosquito splits into two", copies.Count == 2);
                    copies[0].Hurt(999, false, false, Weapon.Hands);
                    Check("glitch copies do not split again", Enemy.All.FindAll(x => x.Alive).Count == 1);
                }
                else
                {
                    int gold2 = SaveSystem.Data.gold;
                    anomaly.Hurt(999, false, false, Weapon.Hands);
                    Check("golden mosquito pays a big bounty", SaveSystem.Data.gold - gold2 >= 150);
                }
                SaveSystem.Data.health = Progress.MaxHealth;
                SaveSystem.Data.disease = 0;
            }
            game.spawner.Clear();

            // Economy and equipment.
            SaveSystem.Data.gold = 10;
            Check("purchase refused without funds", !Progress.BuyWeapon(Weapon.Swatter) && SaveSystem.Data.gold == 10);
            Progress.EarnGold(2000);
            Check("buy swatter, racket, spray", Progress.BuyWeapon(Weapon.Swatter) && Progress.BuyWeapon(Weapon.Racket) && Progress.BuyWeapon(Weapon.Spray));
            Check("cannot buy the same weapon twice", !Progress.BuyWeapon(Weapon.Swatter));
            game.OpenShop();
            yield return Shot("shop");
            game.Play();
            game.spawner.Clear();
            foreach (var w in new[] { Weapon.Swatter, Weapon.Racket, Weapon.Spray, Weapon.Net })
            {
                player.Equip(w);
                yield return Wait(0.8f);
                yield return Shot("weapon-" + w.ToString().ToLower());
            }
            player.Equip(Weapon.Racket);
            yield return Wait(0.8f);
            e = InFront(Bug.Malaria, 1.2f);
            yield return null;
            e.transform.position = Ahead(1.2f);
            int charge = SaveSystem.Data.racketCharge;
            Check("racket kills and uses battery", player.Swing(1) && !e.Alive && SaveSystem.Data.racketCharge == charge - 1);
            player.Equip(Weapon.Spray);
            yield return Wait(0.8f);
            var a = InFront(Bug.Common, 1.6f);
            var b = InFront(Bug.Common, 1.8f);
            yield return null;
            a.transform.position = Ahead(1.6f) + player.cam.transform.right * 0.25f;
            b.transform.position = Ahead(1.8f) - player.cam.transform.right * 0.25f;
            charge = SaveSystem.Data.sprayCharge;
            Check("spray hits several insects at once", player.Spray() >= 2 && SaveSystem.Data.sprayCharge == charge - 1);
            yield return Wait(0.15f);
            yield return Shot("spray-cone");

            // Health, disease, medicine.
            float hp = SaveSystem.Data.health;
            Health.Bite(10, 50);
            Check("bite damages and infects", SaveSystem.Data.health < hp && Health.Level >= 2);
            yield return Wait(0.4f);
            yield return Shot("disease-effects");
            Progress.BuyMedicine();
            float sick = SaveSystem.Data.disease;
            Check("medicine lowers disease", Health.TakeMedicine() && SaveSystem.Data.disease < sick);

            // Watch.
            Progress.EarnXp(500);
            Check("XP levels up and grants skill points", SaveSystem.Data.level > 1 && SaveSystem.Data.skillPoints > 0);
            Check("skill upgrade spends a point", Progress.Upgrade(Skill.Damage) && Progress.Rank(Skill.Damage) == 1);
            game.OpenWatch();
            foreach (var tab in new[] { "HOME", "SKILLS", "INVENTORY", "QUESTS", "STATS" })
            {
                game.ui.WatchTab(tab);
                yield return Shot("watch-" + tab.ToLower());
            }
            game.Play();
            game.Pause();
            yield return Shot("pause-menu");

            // Every stage builds, spawns and renders.
            SaveSystem.Data.unlocked = Balance.I.stages.Count;
            for (int s = 0; s < Balance.I.stages.Count; s++)
            {
                game.LoadStage(s);
                game.Play();
                SaveSystem.Data.health = Progress.MaxHealth;
                SaveSystem.Data.disease = 0;
                player.Equip(Weapon.Hands);
                yield return Wait(7f);
                Check($"stage {s + 1} spawns insects", Enemy.All.Count > 0);
                SaveSystem.Data.health = Progress.MaxHealth;
                SaveSystem.Data.disease = 0;
                Game.Notes.Clear();
                if (game.State() != GameState.Playing) game.Play();
                var look = Enemy.All.Find(x => x.Alive);
                player.LookAt(game.world.Centre + Vector3.up * 0.9f);
                if (look != null) look.transform.position = Ahead(1.1f);
                yield return Shot($"stage{s + 1}-overview");
                player.LookAt(player.cam.transform.position + new Vector3(0.9f, -0.25f, -0.5f));
                yield return Shot($"stage{s + 1}-side");
            }

            // The whole house from above, with and without its roof.
            game.LoadStage(2);
            game.Play();
            game.spawner.Clear();
            yield return Aerial("house-exterior", true, new Vector3(25, 17, -30));
            yield return Aerial("house-floorplan", false, new Vector3(0, 30, -15));

            // Larvae.
            game.LoadStage(3);
            game.Play();
            game.spawner.Clear();
            var water = WaterSource.All.Find(x => game.world.Contains(x.Centre));
            player.Teleport(new Vector3(water.Centre.x, 0.05f, water.Centre.z - 1.1f));
            player.Equip(Weapon.Net);
            yield return Wait(0.8f);
            player.LookAt(water.Centre);
            yield return Shot("larvae-water");
            int before = water.larvae.Count, held = SaveSystem.Data.larvaeHeld;
            Check("net collects larvae and removes them from the water",
                player.Swing(1) && water.larvae.Count < before && SaveSystem.Data.larvaeHeld > held);
            yield return Wait(0.2f);
            yield return Shot("larvae-collect");
            int gold = SaveSystem.Data.gold;
            Check("selling larvae pays gold", Progress.SellLarvae() > 0 && SaveSystem.Data.gold > gold && SaveSystem.Data.larvaeHeld == 0);

            // Nests, boss, stage clear.
            game.LoadStage(5);
            game.Play();
            game.spawner.Clear();
            game.spawner.Begin(5);
            foreach (var n in Nest.All.ToArray()) n.Hurt(9999);
            yield return Wait(0.5f);
            var boss = Enemy.All.Find(x => x.Def.type == Bug.Giant);
            Check("destroying all nests summons the Giant Mosquito", boss != null);
            if (boss != null)
            {
                player.LookAt(boss.transform.position);
                boss.transform.position = Ahead(2.2f);
                yield return Shot("boss-giant");
                boss.Hurt(99999, false, false, Weapon.Racket);
            }
            SaveSystem.Data.health = Progress.MaxHealth;
            yield return Wait(1f);
            Check("swarm starts after the boss", game.spawner.Swarming);
            game.spawner.survivalLeft = 0.5f;
            Missions.Add(Goal.Survive, 59);
            yield return Wait(3f);
            Check("clearing all missions shows Stage Clear", Game.State == GameState.StageClear);
            yield return Shot("stage-clear");

            // Final stage ends in victory.
            game.LoadStage(6);
            game.Play();
            Missions.Add(Goal.Survive, 120);
            Missions.Add(Goal.Boss, 2);
            yield return Wait(2.5f);
            Check("finishing the final stage shows Victory", Game.State == GameState.Victory && SaveSystem.Data.completed);
            yield return Shot("victory");

            game.LoadStage(0);
            game.Play();
            Health.Bite(9999, 0);
            Check("zero health is game over", Game.State == GameState.GameOver);
            yield return Shot("game-over");

            // Save round trip and corrupted file handling.
            SaveSystem.Data.gold = 777;
            SaveSystem.Save();
            SaveSystem.Save();
            SaveSystem.Load();
            Check("save and load round trip", SaveSystem.Data.gold == 777 && Progress.Owns(Weapon.Racket));
            File.WriteAllText(Path.Combine(SaveSystem.Folder, "save.json"), "{ not json");
            SaveSystem.Load();
            Check("corrupted save falls back to the backup", SaveSystem.Data.gold == 777);

            Check("no errors or exceptions logged", errors == 0);
            log.WriteLine($"RESULT failures={failures} screenshots={shot}");
            log.Close();
            Application.Quit(failures == 0 ? 0 : 1);
        }

        IEnumerator Aerial(string name, bool roof, Vector3 from)
        {
            var player = Game.I.player;
            var cam = player.cam.transform;
            var position = cam.position;
            var rotation = cam.rotation;
            player.enabled = false;
            player.ShowArms(false);
            Game.I.ui.HideAll(true);
            Game.I.world.ShowRoof(roof);
            cam.position = from;
            cam.LookAt(new Vector3(0, 0, 2));
            yield return Shot(name);
            cam.SetPositionAndRotation(position, rotation);
            Game.I.world.ShowRoof(true);
            player.enabled = true;
            player.ShowArms(true);
            Game.I.ui.HideAll(false);
        }

        Vector3 Ahead(float d) => Game.I.player.cam.transform.position + Game.I.player.cam.transform.forward * d;

        Enemy InFront(Bug type, float d) => Enemy.Spawn(type, Ahead(d));

        static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        IEnumerator Shot(string name)
        {
            if (Application.isBatchMode) { yield return null; yield break; } // no window, so nothing to capture
            yield return new WaitForEndOfFrame();
            yield return null;
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, $"{++shot:00}-{name}.png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        void Check(string what, bool ok)
        {
            if (!ok) failures++;
            log.WriteLine((ok ? "PASS " : "FAIL ") + what);
        }
    }

    static class TestExtensions
    {
        public static GameState State(this Game _) => Game.State;
    }
}
