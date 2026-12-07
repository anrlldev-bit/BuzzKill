using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BuzzKill
{
    // All screens, laid out on a 1920x1080 reference canvas with the origin at the top left.
    public class Ui : MonoBehaviour
    {
        static readonly Color Ink = Hex(0x2B1A12), Card = Hex(0x4A3023), Accent = Hex(0xFFC531), Teal = Hex(0x6FE0A8),
            Dim = Hex(0xD9C3A5), Danger = Hex(0xE5483B);
        // Light "paper" screens use dark text.
        static readonly Color Paper = Hex(0xFFF3D9), Tile = Hex(0xF6DFB0), Muted = Hex(0x7A5A43), Leaf = Hex(0x1F7A52),
            Rust = Hex(0xC2491D), Plain = Hex(0xFFE7B8);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        Canvas canvas;
        RectTransform screen, hud;
        Font font;
        static readonly Color Outline = new Color(.17f, .1f, .07f, 1f);
        Sprite round, pill;
        GameState state;
        string page = "";
        string watchTab = "HOME";

        // HUD widgets
        Text promptText, noteText, weaponText, bossText, timerText, statusText;
        Image vignette, haze, flash, bossFill;
        GameObject crosshair, bossBar;
        readonly List<RectTransform> markers = new List<RectTransform>();

        void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Arial" }, 32);
            round = Rounded();
            pill = Rounded(132, 64);
            var go = new GameObject("Canvas");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
            BuildHud();
            screen = Full("Screen", canvas.transform);
        }

        // ------------------------------------------------------------ building blocks
        static Sprite Rounded(int size = 48, int r = 14)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(r - x, 0, x - (size - 1 - r)), dy = Mathf.Max(r - y, 0, y - (size - 1 - r));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, Vector4.one * (r + 2));
        }

        static RectTransform Full(string name, Transform parent)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        // x, y are measured from the anchor corner; anchor (0,1) is the top left.
        static RectTransform Place(RectTransform r, float x, float y, float w, float h, Vector2? anchor = null)
        {
            var a = anchor ?? new Vector2(0, 1);
            r.anchorMin = r.anchorMax = r.pivot = a;
            r.anchoredPosition = new Vector2(a.x > 0.9f ? -x : x, a.y > 0.9f ? -y : y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        Image Box(Transform parent, float x, float y, float w, float h, Color c, Vector2? anchor = null, bool rounded = true)
        {
            var img = new GameObject("Box", typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            Place(img.rectTransform, x, y, w, h, anchor);
            img.color = c;
            if (rounded) { img.sprite = round; img.type = Image.Type.Sliced; }
            return img;
        }

        Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color c,
            TextAnchor align = TextAnchor.UpperLeft, Vector2? anchor = null, bool bold = false)
        {
            var t = new GameObject("Text", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            Place(t.rectTransform, x, y, w, h, anchor);
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        Image Pill(Transform parent, float x, float y, float w, float h, Color c, Vector2? anchor = null)
        {
            var img = Box(parent, x, y, w, h, c, anchor);
            img.sprite = pill;
            img.pixelsPerUnitMultiplier = 128f / h; // corner radius = half the height
            return img;
        }

        static string IconFor(string text)
        {
            string t = text.ToLowerInvariant();
            if (t.StartsWith("buy") || t == "equipment" || t == "inventory") return "bag";
            if (t.StartsWith("main menu") || t == "home" || t.StartsWith("save and quit")) return "home";
            if (t == "back" || t.StartsWith("close") || t == "cancel") return "back";
            if (t == "settings") return "gear";
            if (t == "achievements" || t == "stats") return "trophy";
            if (t == "skills" || t == "upgrade") return "star";
            if (t == "quests" || t == "new game") return "pencil";
            if (t == "stage selection") return "flag";
            if (t == "exit game") return "door";
            if (t.StartsWith("restart") || t.StartsWith("refill") || t.StartsWith("reset")) return "restart";
            if (t.StartsWith("take")) return "plus";
            if (t == "owned" || t == "holding" || t.StartsWith("yes")) return "check";
            if (t == "play" || t == "continue" || t == "resume" || t == "start hunting" || t == "next stage") return "play";
            if (t == "smartwatch") return "star";
            return null;
        }

        // Glossy game-style pill with a big icon hanging over its left end.
        Button Btn(Transform parent, string text, float x, float y, float w, float h, Action click, Color? colour = null, bool enabled = true, int size = 28, Vector2? anchor = null)
        {
            var asked = colour ?? Plain;
            var c = !enabled ? Hex(0x9C948A) : asked == Accent ? Hex(0xF79A12) : asked == Danger ? Danger : asked == Teal ? Hex(0x35B56A) : Hex(0x1E92E8);
            var rim = Pill(parent, x, y, w, h, Outline, anchor);
            var lip = rim.gameObject.AddComponent<Shadow>();
            lip.effectColor = new Color(0, 0, 0, .4f);
            lip.effectDistance = new Vector2(0, -6);
            var fill = Pill(rim.transform, 5, 5, w - 10, h - 10, Color.white);
            fill.raycastTarget = false;
            var b = rim.gameObject.AddComponent<Button>();
            b.targetGraphic = fill;
            var colors = b.colors;
            colors.fadeDuration = 0f;
            colors.normalColor = colors.selectedColor = colors.disabledColor = c;
            colors.highlightedColor = Color.Lerp(c, Color.white, 0.3f);
            colors.pressedColor = Color.Lerp(c, Color.black, 0.2f);
            b.colors = colors;
            b.interactable = enabled;
            b.onClick.AddListener(() => { Sound.Play("click"); click(); });
            Pill(rim.transform, h * 0.3f, 9, w - h * 0.6f, h * 0.28f, new Color(1, 1, 1, .26f)).raycastTarget = false;

            string icon = IconFor(text);
            float side = h * 1.14f, left = icon == null ? 0 : side * 0.92f;
            var label = Label(rim.transform, text.ToUpperInvariant().Replace("  ", " ").Replace(' ', ' '), left, 0, w - left - (icon == null ? 0 : h * 0.3f), h, size, Color.white, TextAnchor.MiddleCenter, null, true);
            label.rectTransform.anchoredPosition = new Vector2(left, 2);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            Rim(label, 2, 3);
            if (icon == null) return b;
            var art = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(rim.transform, false);
            Place(art.rectTransform, -side * 0.08f, -(side - h) / 2, side, side);
            art.texture = Resources.Load<Texture2D>("Icons/Ui_" + icon);
            art.color = enabled ? Color.white : new Color(.8f, .8f, .8f, 1);
            art.raycastTarget = false;
            Rim(art, 3, 3);
            return b;
        }

        void Key(Transform parent, string key, string what, float x, float y, float keyWidth)
        {
            var cap = Box(parent, x, y, keyWidth, 44, Color.white);
            Rim(cap, 2, 5);
            Label(cap.transform, key, 0, 0, keyWidth, 40, 21, Ink, TextAnchor.MiddleCenter, null, true);
            Label(parent, what, x + keyWidth + 14, y + 7, 300, 34, 23, Ink);
        }

        void Icon(Transform parent, Weapon w, float x, float y, float size)
        {
            Rim(Box(parent, x, y, size, size, Card), 2, 0);
            var icon = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
            icon.transform.SetParent(parent, false);
            Place(icon.rectTransform, x + 4, y + 4, size - 8, size - 8);
            icon.texture = Resources.Load<Texture2D>("Icons/" + w);
            icon.raycastTarget = false;
        }

        static void Rim(Graphic g, float width, float drop)
        {
            var rim = g.gameObject.AddComponent<Outline>();
            rim.effectColor = Outline;
            rim.effectDistance = new Vector2(width, -width);
            if (drop <= 0) return;
            var shadow = g.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .45f);
            shadow.effectDistance = new Vector2(0, -drop);
        }

        void Bar(Transform parent, float x, float y, float w, float h, float fill, Color c)
        {
            Box(parent, x, y, w, h, new Color(0, 0, 0, .55f));
            if (fill > 0.01f) Box(parent, x, y, Mathf.Max(h, w * Mathf.Clamp01(fill)), h, c);
        }

        void Slide(Transform parent, string title, float y, float min, float max, float value, Action<float> change)
        {
            Label(parent, title, 40, y, 360, 40, 26, Ink, TextAnchor.UpperLeft, null, true);
            var track = Box(parent, 420, y + 10, 420, 14, Tile);
            Rim(track, 2, 0);
            var slider = track.gameObject.AddComponent<Slider>();
            var fill = Box(track.transform, 0, 0, 0, 0, Leaf).rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handle = Box(track.transform, 0, 0, 30, 18, Accent).rectTransform;
            Rim(handle.GetComponent<Image>(), 3, 0);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = new Vector2(0, 1);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(30, 20);
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            var number = Label(parent, value.ToString("0.00"), 870, y, 100, 40, 24, Muted);
            slider.onValueChanged.AddListener(v => { change(v); number.text = v.ToString("0.00"); });
        }

        void Clear()
        {
            foreach (Transform child in screen)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        // ------------------------------------------------------------ screens
        public void Show(GameState s)
        {
            state = s;
            page = "";
            Refresh();
        }

        public void HideAll(bool hide) => canvas.enabled = !hide;

        public void OpenPage(string name)
        {
            page = name;
            Refresh();
        }

        public void WatchTab(string tab)
        {
            watchTab = tab;
            Refresh();
        }

        void Refresh()
        {
            Clear();
            hud.gameObject.SetActive(state == GameState.Playing);
            switch (state)
            {
                case GameState.Menu:
                    if (page == "") MainMenu();
                    else if (page == "stages") StageSelect();
                    else if (page == "equipment") Shop(true);
                    else if (page == "achievements") AchievementList();
                    else if (page == "settings") SettingsPage();
                    else if (page == "confirm") Confirm("Start a new game?", "Your current progress will be erased.", Game.I.NewGame);
                    else if (page == "reset") Confirm("Reset all progress?", "Gold, levels, equipment and achievements will be erased. Settings stay.", () => { SaveSystem.Reset(); OpenPage(""); });
                    break;
                case GameState.Intro: Intro(); break;
                case GameState.Paused:
                    if (page == "settings") SettingsPage(); else PauseMenu();
                    break;
                case GameState.Watch: Watch(); break;
                case GameState.Shop: Shop(false); break;
                case GameState.GameOver: GameOver(); break;
                case GameState.StageClear: StageClear(); break;
                case GameState.Victory: Victory(); break;
            }
        }

        RectTransform Panel(float w, float h, string title)
        {
            Box(screen, 0, 0, 4000, 3000, new Color(.08f, .05f, .03f, .66f), new Vector2(.5f, .5f), false);
            var back = Box(screen, 0, 0, w, h, Paper, new Vector2(.5f, .5f));
            Rim(back, 7, 16);
            var p = back.rectTransform;
            Rim(Box(p, 14, 14, w - 28, 94, Leaf), 3, 0);
            for (float x = 30; x < w - 40; x += 34) Box(p, x, 96, 18, 5, new Color(1, 1, 1, .18f));
            var heading = Label(p, title, 40, 28, w - 80, 60, 46, Color.white, TextAnchor.UpperLeft, null, true);
            Rim(heading, 3, 4);
            return p;
        }

        void Back(RectTransform p)
        {
            Btn(p, "Back", 40, 31, 190, 60, () => OpenPage(""), Accent, true, 26, new Vector2(1, 1));
        }

        void MainMenu()
        {
            var d = SaveSystem.Data;
            var fade = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) fade.SetPixel(x, 0, new Color(.1f, .06f, .04f, .94f * (1 - Mathf.SmoothStep(0, 1, (x - 36) / 27f))));
            fade.Apply();
            var shade = Box(screen, 0, 0, 1100, 3000, Color.white, new Vector2(0, .5f), false);
            shade.sprite = Sprite.Create(fade, new Rect(0, 0, 64, 1), Vector2.one / 2);
            shade.raycastTarget = false;
            var logo = Label(screen, "BUZZ<color=#FF6B3D>KILL</color>", 86, 66, 760, 140, 116, Accent, TextAnchor.UpperLeft, null, true);
            logo.supportRichText = true;
            logo.horizontalOverflow = HorizontalWrapMode.Overflow;
            Rim(logo, 6, 12);
            var ribbon = Box(screen, 92, 216, 506, 46, Leaf);
            Rim(ribbon, 3, 5);
            Label(ribbon.transform, "THE ULTIMATE MOSQUITO HUNTER", 0, 0, 506, 42, 25, Color.white, TextAnchor.MiddleCenter, null, true);
            Label(screen, "Tepuk Nyamuk Simulator", 94, 274, 600, 36, 23, Dim);
            float y = 336;
            void Item(string text, Action a, bool on = true, Color? c = null)
            {
                Btn(screen, text, 100, y, 460, 68, a, c, on, 30);
                y += 90;
            }
            Item("New Game", () => { if (d.started) OpenPage("confirm"); else Game.I.NewGame(); }, true, Accent);
            Item("Continue", Game.I.Continue, d.started);
            Item("Stage Selection", () => OpenPage("stages"));
            Item("Equipment", () => OpenPage("equipment"));
            Item("Achievements", () => OpenPage("achievements"));
            Item("Settings", () => OpenPage("settings"));
            Item("Exit Game", () => { SaveSystem.Save(); Application.Quit(); });
            if (d.started)
                Label(screen, $"Level {d.level}    {d.gold} G    Stage {d.stage + 1}: {Balance.I.stages[d.stage].name}", 94, 40, 800, 40, 24, Dim, TextAnchor.LowerLeft, new Vector2(0, 0));
        }

        void Confirm(string title, string text, Action yes)
        {
            var p = Panel(760, 360, title);
            Label(p, text, 40, 130, 680, 80, 28, Muted);
            Btn(p, "Yes, do it", 40, 250, 320, 70, yes, Danger);
            Btn(p, "Cancel", 400, 250, 320, 70, () => OpenPage(""));
        }

        void StageSelect()
        {
            var p = Panel(1400, 840, "Stage Selection");
            Back(p);
            var stages = Balance.I.stages;
            for (int i = 0; i < stages.Count; i++)
            {
                int index = i;
                bool open = i < SaveSystem.Data.unlocked;
                float x = 40 + (i % 2) * 670, y = 130 + (i / 2) * 172;
                var card = Box(p, x, y, 650, 150, Tile).transform;
                Rim(card.GetComponent<Image>(), 3, 6);
                var tone = !open ? Hex(0xA8987C) : i < 2 ? Hex(0x2E9E63) : i < 4 ? Hex(0xE08A1E) : Hex(0xD2452F);
                var number = Box(card, 16, 16, 118, 118, tone);
                Rim(number, 3, 0);
                Rim(Label(number.transform, (i + 1).ToString(), 0, 0, 118, 112, 66, Color.white, TextAnchor.MiddleCenter, null, true), 3, 0);
                Label(card, stages[i].name, 156, 20, 300, 40, 31, open ? Ink : Muted, TextAnchor.UpperLeft, null, true);
                Label(card, stages[i].difficulty, 156, 66, 300, 34, 23, open ? Rust : Muted, TextAnchor.UpperLeft, null, true);
                Label(card, open ? $"{stages[i].missions.Count} missions" : "Clear the previous stage", 156, 102, 300, 34, 21, Muted);
                Btn(card, open ? "Play" : "Locked", 456, 40, 176, 68, () =>
                {
                    SaveSystem.Data.health = Progress.MaxHealth;
                    SaveSystem.Data.disease = 0;
                    Game.I.LoadStage(index);
                }, open ? Accent : Plain, open);
            }
        }

        void Shop(bool fromMenu)
        {
            var d = SaveSystem.Data;
            var p = Panel(1500, 868, fromMenu ? "Equipment" : "Shop");
            if (fromMenu) Back(p);
            else Btn(p, "Close  [Esc]", 40, 31, 260, 60, Game.I.Play, Card, true, 26, new Vector2(1, 1));
            Label(p, $"{d.gold} G", 340, 36, 300, 50, 36, Accent, TextAnchor.MiddleRight, new Vector2(1, 1), true);

            float y = 130;
            foreach (var w in Balance.I.weapons)
            {
                var def = w;
                bool owned = Progress.Owns(def.type);
                var row = Box(p, 40, y, 1420, 100, Tile).transform;
                Icon(row, def.type, 12, 10, 80);
                Label(row, def.name, 108, 14, 300, 40, 30, Ink, TextAnchor.UpperLeft, null, true);
                Label(row, $"Damage {def.damage}   Reach {def.range:0.0} m", 108, 58, 300, 30, 20, Leaf);
                string extra = def.capacity > 0 && owned ? $"  Charge {Progress.Charge(def.type)}/{def.capacity}." : "";
                Label(row, def.description + extra, 420, 22, 520, 70, 22, Muted);
                Btn(row, owned ? "Owned" : $"Buy  {def.price} G", 945, 20, 205, 60, () => { Progress.BuyWeapon(def.type); Refresh(); }, owned ? Card : Accent, !owned, 24);
                if (def.capacity > 0)
                    Btn(row, $"Refill  {def.refillCost} G", 1185, 20, 215, 60, () => { Progress.Refill(def.type); Refresh(); }, Card, owned && Progress.Charge(def.type) < def.capacity, 24);
                y += 110;
            }
            var med = Box(p, 40, y + 10, 700, 130, Tile).transform;
            Label(med, $"Medicine  (have {d.medicine})", 24, 20, 440, 40, 28, Ink, TextAnchor.UpperLeft, null, true);
            Label(med, "Lowers disease. Use with Q.", 24, 70, 440, 40, 22, Muted);
            Btn(med, $"Buy  {Balance.I.medicinePrice} G", 455, 35, 220, 60, () => { Progress.BuyMedicine(); Refresh(); }, Accent, true, 24);
            var vit = Box(p, 760, y + 10, 700, 130, Tile).transform;
            Label(vit, $"Vitamins  (have {d.vitamins})", 24, 20, 440, 40, 28, Ink, TextAnchor.UpperLeft, null, true);
            Label(vit, "Restores 40 health. Use with V.", 24, 70, 440, 40, 22, Muted);
            Btn(vit, $"Buy  {Balance.I.vitaminPrice} G", 455, 35, 220, 60, () => { Progress.BuyVitamin(); Refresh(); }, Accent, true, 24);
        }

        void AchievementList()
        {
            var p = Panel(1100, 880, "Achievements");
            Back(p);
            var a = Missions.Achievements;
            for (int i = 0; i < a.GetLength(0); i++)
            {
                bool got = SaveSystem.Data.achievements.Contains(a[i, 0]);
                var row = Box(p, 40, 130 + i * 104, 1020, 92, Tile).transform;
                Box(row, 20, 22, 48, 48, got ? Accent : new Color(.25f, .3f, .36f));
                Label(row, a[i, 1], 94, 12, 600, 40, 28, got ? Rust : Ink, TextAnchor.UpperLeft, null, true);
                Label(row, a[i, 2], 94, 52, 700, 34, 22, Muted);
                Label(row, got ? "UNLOCKED" : "locked", 800, 30, 190, 40, 22, got ? Leaf : Muted, TextAnchor.UpperRight);
            }
        }

        void SettingsPage()
        {
            var s = SaveSystem.Data.settings;
            var p = Panel(1040, 912, "Settings");
            Btn(p, "Back", 40, 31, 190, 60, () => { SaveSystem.Save(); OpenPage(""); }, Card, true, 26, new Vector2(1, 1));
            float y = 130;
            void Row(string n, float min, float max, float v, Action<float> set)
            {
                Slide(p, n, y, min, max, v, x => { set(x); Sound.Apply(); });
                y += 62;
            }
            Row("Master volume", 0, 1, s.master, v => s.master = v);
            Row("Music volume", 0, 1, s.music, v => s.music = v);
            Row("Sound effects", 0, 1, s.sfx, v => s.sfx = v);
            Row("Mouse sensitivity", 0.2f, 3, s.sensitivity, v => s.sensitivity = v);
            Row("Movement speed", 0.6f, 1.5f, s.speed, v => s.speed = v);
            Row("Disease visual effects", 0, 1, s.effects, v => s.effects = v);

            y += 12;
            void Toggle(string n, string value, Action click)
            {
                Label(p, n, 40, y + 12, 360, 40, 26, Ink);
                Btn(p, value, 420, y, 420, 58, () => { click(); Game.I.ApplySettings(); Refresh(); }, Card, true, 24);
                y += 72;
            }
            Toggle("Graphics quality", new[] { "Low (no shadows)", "Medium", "High (anti-aliasing)" }[s.quality], () => s.quality = (s.quality + 1) % 3);
            Toggle("Comfort vignette", s.vignette ? "On" : "Off", () => s.vignette = !s.vignette);
            Toggle("Head bob", s.headBob ? "On" : "Off", () => s.headBob = !s.headBob);
            Toggle("Fullscreen", s.fullscreen ? "On" : "Off", () => s.fullscreen = !s.fullscreen);
            if (state == GameState.Menu) Btn(p, "Reset progress", 420, y + 6, 420, 58, () => OpenPage("reset"), Danger, true, 24);
        }

        void Intro()
        {
            var def = Balance.I.stages[Game.I.stage];
            var p = Panel(1200, 884, $"Stage {Game.I.stage + 1}: {def.name}");
            Label(p, "Difficulty: " + def.difficulty, 40, 126, 600, 34, 26, Leaf);
            Label(p, def.intro, 40, 166, 1120, 80, 28, Ink);
            Label(p, "MISSIONS", 40, 258, 400, 34, 24, Rust, TextAnchor.UpperLeft, null, true);
            float y = 298;
            foreach (var m in def.missions)
            {
                Label(p, $"•  {m.title}: {m.description}", 40, y, 1120, 34, 25, Muted);
                y += 40;
            }
            Label(p, "CONTROLS", 40, 440, 400, 34, 24, Rust, TextAnchor.UpperLeft, null, true);
            string[,] keys =
            {
                { "WASD", "Move" }, { "Shift", "Sprint" }, { "Space", "Jump" },
                { "Click", "Slap or swing" }, { "F", "Clap (or both clicks)" }, { "Flick", "Critical hit" },
                { "1 - 5", "Pick a tool" }, { "G", "Put away" }, { "R", "Refill" },
                { "E", "Use" }, { "Q", "Medicine" }, { "V", "Vitamin" },
                { "Tab", "Smartwatch" }, { "Esc", "Pause" },
            };
            for (int i = 0; i < keys.GetLength(0); i++) Key(p, keys[i, 0], keys[i, 1], 40 + (i % 3) * 380, 482 + (i / 3) * 54, 100);
            Btn(p, "Start hunting", 40, 778, 420, 72, Game.I.Play, Accent);
            Btn(p, "Main menu", 500, 778, 300, 72, Game.I.ReturnToMenu);
        }

        void PauseMenu()
        {
            var p = Panel(620, 608, "Paused");
            Btn(p, "Resume", 52, 136, 516, 72, Game.I.Play, Accent);
            Btn(p, "Smartwatch", 52, 226, 516, 72, Game.I.OpenWatch);
            Btn(p, "Settings", 52, 316, 516, 72, () => OpenPage("settings"));
            Btn(p, "Restart stage", 52, 406, 516, 72, Game.I.Restart);
            Btn(p, "Save and quit to menu", 52, 496, 516, 72, Game.I.ReturnToMenu);
        }

        void Watch()
        {
            var d = SaveSystem.Data;
            Box(screen, 0, 0, 1140, 860, new Color(.02f, .03f, .05f, 1f), new Vector2(.5f, .5f));
            var p = Box(screen, 0, 0, 1100, 820, new Color(.04f, .1f, .13f, .98f), new Vector2(.5f, .5f)).rectTransform;
            string[] tabs = { "HOME", "SKILLS", "INVENTORY", "QUESTS", "STATS" };
            for (int i = 0; i < tabs.Length; i++)
            {
                string tab = tabs[i];
                Btn(p, tab, 34 + i * 214, 20, 188, 56, () => WatchTab(tab), tab == watchTab ? Teal : Card, true, 22);
            }
            Btn(p, "Close  [Tab]", 20, 20, 200, 52, Game.I.Play, Card, true, 22, new Vector2(1, 0));

            if (watchTab == "HOME")
            {
                Label(p, $"LEVEL {d.level}", 40, 110, 400, 60, 48, Color.white, TextAnchor.UpperLeft, null, true);
                Bar(p, 40, 180, 1020, 26, d.xp / (float)Progress.XpToNext, Teal);
                Label(p, $"XP {d.xp} / {Progress.XpToNext}      Skill points: {d.skillPoints}", 40, 216, 700, 34, 24, Dim);
                Label(p, $"{d.gold} GOLD", 600, 110, 460, 60, 48, Accent, TextAnchor.UpperRight, null, true);
                Label(p, $"HEALTH {Mathf.CeilToInt(d.health)} / {Progress.MaxHealth}", 40, 290, 600, 36, 28, Color.white, TextAnchor.UpperLeft, null, true);
                Bar(p, 40, 334, 1020, 26, d.health / Progress.MaxHealth, d.health < 30 ? Danger : new Color(.35f, .85f, .4f));
                Label(p, $"STATUS: {Health.LevelName}", 40, 390, 600, 36, 28, Health.Level == 0 ? Teal : Health.Level == 3 ? Danger : Accent, TextAnchor.UpperLeft, null, true);
                Bar(p, 40, 434, 1020, 18, d.disease / 100f, new Color(.75f, .35f, .9f));
                var m = Missions.Active.FirstOrDefault(x => !x.done);
                Label(p, "ACTIVE MISSION", 40, 500, 600, 34, 22, Dim);
                Label(p, m == null ? "All missions complete" : $"{m.def.title}\n{m.def.description}  ({(int)m.progress}/{m.def.target})", 40, 540, 1020, 90, 30, Color.white);
                Btn(p, $"Take medicine ({d.medicine})", 40, 660, 500, 66, () => { Health.TakeMedicine(); Refresh(); }, Card, d.medicine > 0, 26);
                Btn(p, $"Take vitamin ({d.vitamins})", 560, 660, 500, 66, () => { Health.TakeVitamin(); Refresh(); }, Card, d.vitamins > 0, 26);
            }
            else if (watchTab == "SKILLS")
            {
                Label(p, $"Skill points: {d.skillPoints}      (1 point per level)", 40, 96, 800, 34, 24, Accent);
                string[] groups = { "COMBAT", "SURVIVAL", "DETECTION", "ECONOMY" };
                int[] starts = { 0, 4, 8, 11, 14 };
                for (int g = 0; g < 4; g++)
                {
                    float x = 20 + g * 268;
                    Label(p, groups[g], x + 8, 140, 250, 30, 22, Teal, TextAnchor.UpperLeft, null, true);
                    for (int i = starts[g]; i < starts[g + 1]; i++)
                    {
                        var skill = (Skill)i;
                        int rank = Progress.Rank(skill);
                        var c = Box(p, x, 178 + (i - starts[g]) * 140, 256, 130, Card).transform;
                        Label(c, Progress.SkillNames[i], 14, 10, 236, 30, 21, Color.white, TextAnchor.UpperLeft, null, true);
                        for (int k = 0; k < Progress.SkillMax; k++) Box(c, 14 + k * 46, 46, 40, 12, k < rank ? Teal : new Color(0, 0, 0, .5f));
                        Btn(c, rank >= Progress.SkillMax ? "MAX" : "Upgrade", 14, 72, 228, 46, () => { Progress.Upgrade(skill); Refresh(); },
                            Accent, d.skillPoints > 0 && rank < Progress.SkillMax, 20);
                    }
                }
            }
            else if (watchTab == "INVENTORY")
            {
                float y = 110;
                foreach (var w in Balance.I.weapons)
                {
                    var def = w;
                    bool owned = Progress.Owns(def.type);
                    var row = Box(p, 40, y, 1020, 78, Card).transform;
                    Label(row, def.name, 20, 22, 380, 40, 28, owned ? Color.white : Dim);
                    string info = !owned ? $"Not owned ({def.price} G)" : def.capacity > 0 ? $"Charge {Progress.Charge(def.type)}/{def.capacity}" : "Ready";
                    Label(row, info, 420, 24, 330, 40, 24, Teal);
                    bool holding = Game.I.player.weapon == def.type;
                    Btn(row, holding ? "Holding" : "Hold", 780, 12, 220, 54, () => { Game.I.player.Equip(def.type); Refresh(); }, holding ? Teal : Card, owned && !holding, 22);
                    y += 88;
                }
                Label(p, $"Medicine: {d.medicine}      Vitamins: {d.vitamins}", 40, 570, 900, 40, 28, Color.white);
                Label(p, $"Larvae jar: {d.larvaeHeld} / {Balance.I.larvaeCapacity}", 40, 620, 900, 40, 28, Color.white);
                Bar(p, 40, 670, 1020, 22, d.larvaeHeld / (float)Balance.I.larvaeCapacity, new Color(.5f, .75f, 1f));
            }
            else if (watchTab == "QUESTS")
            {
                float y = 100;
                void Quest(string kind, MissionDef m, float progress, bool done)
                {
                    var row = Box(p, 40, y, 1020, 100, Card).transform;
                    Label(row, $"{kind}  {m.title}", 20, 10, 720, 36, 26, done ? Teal : Color.white, TextAnchor.UpperLeft, null, true);
                    Label(row, m.description, 20, 46, 720, 30, 21, Dim);
                    Label(row, $"Reward {m.gold} G, {m.xp} XP", 700, 12, 300, 30, 20, Accent, TextAnchor.UpperRight);
                    Label(row, done ? "COMPLETE" : $"{(int)progress} / {m.target}", 700, 46, 300, 30, 24, done ? Teal : Color.white, TextAnchor.UpperRight);
                    Bar(row, 20, 82, 980, 8, progress / m.target, Teal);
                    y += 112;
                }
                foreach (var m in Missions.Active) Quest(Missions.IsSide(m) ? "[SIDE]" : "[MAIN]", m.def, m.progress, m.done);
                Quest("[DAILY]", Missions.Daily, Mathf.Min(d.dailyProgress, Missions.Daily.target), d.dailyDone);
            }
            else
            {
                var s = d.stats;
                string[,] rows =
                {
                    { "Total kills", s.kills.ToString() }, { "Critical kills", s.critKills.ToString() }, { "Clap kills", s.clapKills.ToString() },
                    { "Gold earned", s.goldEarned.ToString() }, { "XP earned", s.xpEarned.ToString() }, { "Larvae collected", s.larvae.ToString() },
                    { "Damage taken", Mathf.RoundToInt(s.damageTaken).ToString() },
                    { "Survival time", $"{(int)s.survivalTime / 60} min {(int)s.survivalTime % 60} s" },
                };
                for (int i = 0; i < rows.GetLength(0); i++)
                {
                    var row = Box(p, 40, 110 + i * 78, 1020, 68, Card).transform;
                    Label(row, rows[i, 0], 20, 16, 500, 40, 28, Dim);
                    Label(row, rows[i, 1], 500, 16, 500, 40, 30, Color.white, TextAnchor.UpperRight, null, true);
                }
            }
        }

        void GameOver()
        {
            var p = Panel(800, 420, "Game Over");
            Label(p, "The swarm got you. Your gold, level and equipment are kept.", 40, 140, 720, 90, 30, Muted);
            Btn(p, "Restart stage", 40, 280, 340, 76, Game.I.Restart, Accent);
            Btn(p, "Main menu", 420, 280, 340, 76, Game.I.ReturnToMenu);
        }

        void StageClear()
        {
            var p = Panel(900, 640, "Stage Clear!");
            float y = 130;
            foreach (var m in Missions.Active)
            {
                Label(p, (m.done ? "DONE   " : "skipped   ") + m.def.title, 40, y, 820, 36, 28, m.done ? Leaf : Muted);
                y += 44;
            }
            Label(p, $"Unlocked: {Balance.I.stages[Game.I.stage + 1].name}", 40, y + 20, 820, 40, 32, Rust, TextAnchor.UpperLeft, null, true);
            Btn(p, "Next stage", 40, 520, 380, 76, () => Game.I.LoadStage(Game.I.stage + 1), Accent);
            Btn(p, "Main menu", 480, 520, 380, 76, Game.I.ReturnToMenu);
        }

        void Victory()
        {
            var d = SaveSystem.Data;
            var p = Panel(1000, 620, "VICTORY: Your home is mosquito-free!");
            Label(p, $"Level {d.level}\nTotal kills {d.stats.kills}\nCritical kills {d.stats.critKills}\nClap kills {d.stats.clapKills}\nGold earned {d.stats.goldEarned}\nLarvae collected {d.stats.larvae}",
                40, 140, 900, 300, 34, Ink);
            Btn(p, "Main menu", 40, 500, 420, 76, Game.I.ReturnToMenu, Accent);
        }

        // ------------------------------------------------------------ HUD
        Text levelText, hpText, xpText, goldText, missionText, comboText;
        RectTransform hpFill, xpFill, sickFill;
        GameObject promptBox;
        readonly Image[] slots = new Image[5];
        readonly Text[] slotInfo = new Text[5];
        readonly RawImage[] slotIcons = new RawImage[5];
        static readonly Color Glass = new Color(.2f, .12f, .08f, .86f);

        RectTransform Meter(Transform parent, float x, float y, float w, float h, Color c)
        {
            Rim(Box(parent, x, y, w, h, new Color(0, 0, 0, .6f)), 2, 0);
            return Box(parent, x, y, w, h, c).rectTransform;
        }

        Image Plate(float x, float y, float w, float h, Vector2 anchor)
        {
            var plate = Box(hud, x, y, w, h, Glass, anchor);
            Rim(plate, 3, 6);
            return plate;
        }

        Text Outlined(Text t)
        {
            Rim(t, 2, 0);
            return t;
        }

        void BuildHud()
        {
            hud = Full("Hud", canvas.transform);
            haze = Full("Haze", hud).gameObject.AddComponent<Image>();
            haze.raycastTarget = false;
            vignette = Full("Vignette", hud).gameObject.AddComponent<Image>();
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float d = new Vector2(x / 63.5f - 1, y / 63.5f - 1).magnitude;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (d - 0.65f) / 0.7f)));
                }
            tex.Apply();
            vignette.sprite = Sprite.Create(tex, new Rect(0, 0, 128, 128), Vector2.one / 2);
            vignette.raycastTarget = false;
            flash = Full("Flash", hud).gameObject.AddComponent<Image>();
            flash.sprite = vignette.sprite;
            flash.raycastTarget = false;

            // Crosshair.
            crosshair = Box(hud, 0, 0, 10, 10, Color.white, new Vector2(.5f, .5f)).gameObject;
            Rim(crosshair.GetComponent<Image>(), 2, 0);

            // Player card, top left.
            var card = Plate(28, 28, 470, 150, new Vector2(0, 1)).transform;
            var badge = Box(card, 16, 16, 92, 92, Accent);
            Rim(badge, 3, 0);
            Label(badge.transform, "LEVEL", 0, 8, 92, 24, 18, Outline, TextAnchor.UpperCenter, null, true);
            levelText = Label(badge.transform, "1", 0, 30, 92, 56, 48, Outline, TextAnchor.UpperCenter, null, true);
            hpFill = Meter(card, 126, 22, 326, 34, new Color(.3f, .82f, .38f));
            hpText = Outlined(Label(card, "", 126, 22, 326, 34, 22, Color.white, TextAnchor.MiddleCenter, null, true));
            xpFill = Meter(card, 126, 68, 326, 18, Teal);
            xpText = Outlined(Label(card, "", 126, 90, 326, 24, 17, Dim, TextAnchor.UpperRight));
            sickFill = Meter(card, 126, 120, 326, 10, new Color(.78f, .36f, .95f));
            goldText = Outlined(Label(card, "", 16, 112, 108, 30, 24, Accent, TextAnchor.MiddleCenter, null, true));

            // Mission tracker, top right.
            var missions = Plate(28, 28, 470, 210, new Vector2(1, 1)).transform;
            Box(missions, 16, 14, 8, 30, Accent);
            Label(missions, "MISSIONS", 34, 14, 300, 32, 26, Color.white, TextAnchor.UpperLeft, null, true);
            missionText = Label(missions, "", 20, 56, 434, 150, 23, Color.white);
            missionText.supportRichText = true;
            missionText.lineSpacing = 1.15f;

            // Hotbar, bottom centre.
            for (int i = 0; i < 5; i++)
            {
                var slot = Box(hud, 0, 0, 108, 108, Glass, new Vector2(.5f, 0));
                slot.rectTransform.anchoredPosition = new Vector2((i - 2) * 122, 26);
                Rim(slot, 3, 6);
                slots[i] = slot;
                var icon = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(slot.transform, false);
                Place(icon.rectTransform, 8, 8, 92, 92);
                icon.texture = Resources.Load<Texture2D>("Icons/" + (Weapon)i);
                icon.raycastTarget = false;
                slotIcons[i] = icon;
                Outlined(Label(slot.transform, (i + 1).ToString(), 9, 5, 30, 30, 24, Color.white, TextAnchor.UpperLeft, null, true));
                slotInfo[i] = Outlined(Label(slot.transform, "", 0, 78, 100, 26, 20, Color.white, TextAnchor.LowerRight, null, true));
            }
            weaponText = Outlined(Label(hud, "", 0, 0, 800, 36, 26, Color.white, TextAnchor.LowerCenter, new Vector2(.5f, 0), true));
            weaponText.rectTransform.anchoredPosition = new Vector2(0, 146);
            statusText = Outlined(Label(hud, "[Tab] Smartwatch    [Q] Medicine    [V] Vitamin", 28, 28, 520, 30, 20, Dim, TextAnchor.LowerLeft, new Vector2(0, 0)));
            comboText = Outlined(Label(hud, "", 0, 0, 400, 70, 52, Accent, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), true));
            comboText.rectTransform.anchoredPosition = new Vector2(330, 80);

            promptBox = Box(hud, 0, 0, 560, 58, Glass, new Vector2(.5f, .5f)).gameObject;
            ((RectTransform)promptBox.transform).anchoredPosition = new Vector2(0, -130);
            Rim(promptBox.GetComponent<Image>(), 3, 5);
            promptText = Label(promptBox.transform, "", 0, 0, 560, 58, 26, Accent, TextAnchor.MiddleCenter, null, true);

            noteText = Outlined(Label(hud, "", 0, 0, 860, 220, 30, Color.white, TextAnchor.UpperCenter, new Vector2(.5f, 1), true));
            noteText.rectTransform.anchoredPosition = new Vector2(0, -150);
            noteText.supportRichText = true;

            timerText = Outlined(Label(hud, "", 0, 0, 600, 60, 48, Danger, TextAnchor.UpperCenter, new Vector2(.5f, 1), true));
            timerText.rectTransform.anchoredPosition = new Vector2(0, -30);

            bossBar = Full("Boss", hud).gameObject;
            var back = Box(bossBar.transform, 0, 0, 760, 28, new Color(0, 0, 0, .65f), new Vector2(.5f, 1));
            back.rectTransform.anchoredPosition = new Vector2(0, -120);
            Rim(back, 3, 5);
            bossFill = Box(back.transform, 0, 0, 760, 28, Danger);
            bossText = Outlined(Label(bossBar.transform, "", 0, 0, 760, 34, 28, Color.white, TextAnchor.UpperCenter, new Vector2(.5f, 1), true));
            bossText.rectTransform.anchoredPosition = new Vector2(0, -84);
        }

        void Update()
        {
            if (state != GameState.Playing) return;
            var d = SaveSystem.Data;
            var s = d.settings;
            var player = Game.I.player;

            promptBox.SetActive(player.prompt != "");
            promptText.text = player.prompt;
            noteText.text = string.Join("\n", Game.Notes.Select(n => $"<color=#{ColorUtility.ToHtmlStringRGB(n.colour)}>{n.text}</color>"));

            levelText.text = d.level.ToString();
            float hp = Mathf.Clamp01(d.health / Progress.MaxHealth);
            hpFill.sizeDelta = new Vector2(Mathf.Max(20, 326 * hp), 34);
            hpFill.GetComponent<Image>().color = d.health < 30 ? Danger : new Color(.25f, .72f, .33f);
            hpText.text = $"HP {Mathf.CeilToInt(d.health)} / {Progress.MaxHealth}";
            xpFill.sizeDelta = new Vector2(Mathf.Max(14, 326 * d.xp / (float)Progress.XpToNext), 18);
            xpText.text = $"XP {d.xp} / {Progress.XpToNext}" + (Health.Level > 0 ? $"    {Health.LevelName}" : "");
            sickFill.gameObject.SetActive(d.disease > 0.5f);
            sickFill.sizeDelta = new Vector2(Mathf.Max(10, 326 * d.disease / 100f), 10);
            goldText.text = d.gold + " G";

            missionText.text = string.Join("\n", Missions.Active.Select(m => m.done
                ? $"<color=#5EE6C8>DONE  {m.def.title}</color>"
                : $"{(Missions.IsSide(m) ? "<color=#9AA8C0>" : "<color=#FFFFFF>")}{m.def.title}   {(int)m.progress}/{m.def.target}</color>"));

            for (int i = 0; i < 5; i++)
            {
                var w = (Weapon)i;
                bool owned = Progress.Owns(w), held = player.weapon == w;
                slots[i].color = held ? new Color(1f, .78f, .12f, .95f) : Glass;
                slotIcons[i].color = owned ? Color.white : new Color(.75f, .8f, .95f, .4f);
                var def = Balance.I.Gun(w);
                slotInfo[i].text = !owned ? def.price + " G" : def.capacity > 0 ? Progress.Charge(w).ToString()
                    : w == Weapon.Net ? $"{d.larvaeHeld}/{Balance.I.larvaeCapacity}" : "";
            }
            weaponText.text = Balance.I.Gun(player.weapon).name;
            comboText.text = Missions.Combo > 1 ? $"COMBO x{Missions.Combo}" : "";

            timerText.text = Game.I.spawner.Swarming ? $"SWARM  {Mathf.CeilToInt(Game.I.spawner.survivalLeft)} s" : "";

            var boss = Enemy.All.Find(e => e.Alive && e.Def.Boss);
            bossBar.SetActive(boss != null);
            if (boss != null)
            {
                bossText.text = boss.Def.name.ToUpper();
                bossFill.rectTransform.sizeDelta = new Vector2(760 * Mathf.Clamp01(boss.health / boss.Def.health), 28);
                bossBar.transform.SetAsLastSibling();
            }
            noteText.rectTransform.anchoredPosition = new Vector2(0, boss != null ? -170 : -110);

            // Disease and damage feedback, scaled by the comfort setting.
            float sick = new[] { 0f, .05f, .14f, .24f }[Health.Level] * s.effects;
            float pulse = 0.75f + Mathf.Sin(Time.time * 2.4f) * 0.25f;
            haze.color = new Color(.55f, .65f, .25f, sick * pulse * 0.7f);
            float edge = (s.vignette ? 0.3f : 0) + sick * 2.2f * pulse;
            vignette.color = Health.Level >= 3 ? new Color(.35f, 0, .15f, edge) : new Color(0, 0, 0, edge);
            float hurt = Mathf.Clamp01(1 - (Time.time - Health.LastHurt) * 2);
            float low = d.health < 25 ? 0.35f * pulse : 0;
            flash.color = new Color(.9f, .05f, .02f, Mathf.Max(hurt * 0.75f, low));

            Markers(player);
        }

        // Enemy and larvae detection skills show markers through walls.
        void Markers(Player player)
        {
            var targets = new List<(Vector3 pos, Color c)>();
            float bugs = Progress.Rank(Skill.Detection) * 2f, water = Progress.Rank(Skill.LarvaeSense) * 3f;
            var eye = player.cam.transform.position;
            foreach (var e in Enemy.All)
                if (e.Alive && Vector3.Distance(eye, e.transform.position) < bugs) targets.Add((e.transform.position, e.Def.Dangerous ? Danger : Accent));
            foreach (var w in WaterSource.All)
                if (w.larvae.Count > 0 && Vector3.Distance(eye, w.Centre) < water) targets.Add((w.Centre, Teal));

            int used = 0;
            foreach (var t in targets)
            {
                var v = player.cam.WorldToViewportPoint(t.pos);
                if (v.z <= 0 || used >= 24) continue;
                if (used >= markers.Count) markers.Add(Box(hud, 0, 0, 14, 14, Color.white, new Vector2(0, 0)).rectTransform);
                var m = markers[used++];
                m.gameObject.SetActive(true);
                var size = hud.rect.size;
                m.anchoredPosition = new Vector2(v.x * size.x - 7, v.y * size.y + 14);
                m.localRotation = Quaternion.Euler(0, 0, 45);
                m.GetComponent<Image>().color = t.c;
            }
            for (int i = used; i < markers.Count; i++) markers[i].gameObject.SetActive(false);
        }
    }
}
