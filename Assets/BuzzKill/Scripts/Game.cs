using System.Collections.Generic;
using UnityEngine;

namespace BuzzKill
{
    public enum GameState { Menu, Intro, Playing, Paused, Watch, Shop, GameOver, StageClear, Victory }

    // Owns the flow between screens. Gameplay rules live in their own classes.
    public class Game : MonoBehaviour
    {
        public static Game I;
        public static GameState State = GameState.Menu;
        public static readonly List<(string text, Color colour, float until)> Notes = new List<(string, Color, float)>();

        public Player player;
        public World world;
        public Spawner spawner;
        public Ui ui;
        public int stage;
        float clearDelay;

        // The scene is empty on purpose: the game assembles itself from Blender models at runtime.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            new GameObject("BuzzKill").AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            SaveSystem.Load();
            Sound.Init(gameObject);
            player = Player.Create();
            world = new GameObject("World").AddComponent<World>();
            spawner = new GameObject("Spawner").AddComponent<Spawner>();
            ui = gameObject.AddComponent<Ui>();
            ApplySettings();
            ToMenu();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bktest") >= 0) gameObject.AddComponent<AutoTest>();
        }

        public static void Notify(string text, Color colour)
        {
            Notes.Add((text, colour, Time.unscaledTime + 3.5f));
            if (Notes.Count > 4) Notes.RemoveAt(0);
        }

        public void ApplySettings()
        {
            var s = SaveSystem.Data.settings;
            QualitySettings.shadows = s.quality == 0 ? ShadowQuality.Disable : ShadowQuality.All;
            QualitySettings.antiAliasing = s.quality == 2 ? 4 : 0;
            World.SetQuality(s.quality);
            if (!Application.isEditor && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bktest") < 0)
                Screen.fullScreenMode = s.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Sound.Apply();
        }

        void SetState(GameState s)
        {
            State = s;
            bool free = s != GameState.Playing;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
            Time.timeScale = s == GameState.Playing || s == GameState.Menu ? 1f : s == GameState.Watch ? 0.15f : 0f;
            ui.Show(s);
        }

        public void ToMenu()
        {
            spawner.Clear();
            world.BuildMenu();
            player.MenuView();
            SetState(GameState.Menu);
        }

        public void NewGame()
        {
            SaveSystem.Reset();
            SaveSystem.Data.started = true;
            SaveSystem.Save();
            LoadStage(0);
        }

        public void Continue() => LoadStage(SaveSystem.Data.stage);

        public void LoadStage(int index)
        {
            var d = SaveSystem.Data;
            stage = Mathf.Clamp(index, 0, d.unlocked - 1);
            d.stage = stage;
            d.started = true;
            if (d.health <= 0) { d.health = Progress.MaxHealth; d.disease = 0; }
            spawner.Clear();
            world.Build(stage);
            Missions.Begin(stage);
            player.Spawn(world.PlayerStart);
            spawner.Begin(stage);
            Health.LastHurt = -99;
            clearDelay = 0;
            Notes.Clear();
            SaveSystem.Save();
            SetState(GameState.Intro);
        }

        public void Play() => SetState(GameState.Playing);
        public void Pause() => SetState(GameState.Paused);

        public void OpenWatch()
        {
            Sound.Play("watch");
            SetState(GameState.Watch);
        }

        public void OpenShop() => SetState(GameState.Shop);

        public void Restart()
        {
            var d = SaveSystem.Data;
            d.health = Progress.MaxHealth;
            d.disease = 0;
            LoadStage(stage);
        }

        public void Die()
        {
            if (State == GameState.GameOver) return;
            Sound.Play("over");
            SaveSystem.Save();
            SetState(GameState.GameOver);
        }

        void StageDone()
        {
            var d = SaveSystem.Data;
            int count = Balance.I.stages.Count;
            if (stage + 1 < count)
            {
                d.unlocked = Mathf.Max(d.unlocked, stage + 2);
                d.stage = stage + 1;
                SaveSystem.Save();
                SetState(GameState.StageClear);
            }
            else
            {
                d.completed = true;
                Missions.CheckAchievements();
                SaveSystem.Save();
                SetState(GameState.Victory);
            }
        }

        public void ReturnToMenu()
        {
            var d = SaveSystem.Data;
            if (d.health <= 0) { d.health = Progress.MaxHealth; d.disease = 0; }
            SaveSystem.Save();
            ToMenu();
        }

        void Update()
        {
            Notes.RemoveAll(n => Time.unscaledTime > n.until);
            if (State == GameState.Playing)
            {
                SaveSystem.Data.stats.survivalTime += Time.deltaTime;
                Health.Tick(Time.deltaTime);
                Missions.Tick();
                if (State == GameState.Playing && Missions.StageCleared)
                {
                    clearDelay += Time.deltaTime;
                    if (clearDelay > 1.5f) StageDone();
                }
                if (Input.GetKeyDown(KeyCode.Escape)) Pause();
                else if (Input.GetKeyDown(KeyCode.Tab)) OpenWatch();
            }
            else if (State == GameState.Watch && (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape))) Play();
            else if ((State == GameState.Paused || State == GameState.Shop) && Input.GetKeyDown(KeyCode.Escape)) Play();
        }

        void OnApplicationQuit()
        {
            if (SaveSystem.Data.started) SaveSystem.Save();
        }
    }
}
