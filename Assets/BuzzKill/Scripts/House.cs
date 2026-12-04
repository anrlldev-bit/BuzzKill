using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BuzzKill
{
    // One big house with a backyard and a garden, assembled from the Blender models.
    //
    //            garden            z 23..43
    //            backyard          z  9..23
    //   bathroom        kitchen    z  0..9
    //   bedroom         living     z -9..0
    //   x -10..0        x 0..10
    public class World : MonoBehaviour
    {
        public Vector3 PlayerStart, BossPoint;
        public Vector3 min, max;          // area of the current stage: insects stay inside it
        public Vector3 Centre => new Vector3((min.x + max.x) / 2, 0, (min.z + max.z) / 2);
        Transform root, roof, menuBug;
        int stage;
        static Light sun;
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        const float H = 3.2f; // wall height

        public static void SetQuality(int quality)
        {
            if (sun != null) sun.shadows = quality == 0 ? LightShadows.None : LightShadows.Soft;
        }

        public static Material Mat(Color c, bool glow = false)
        {
            string key = (glow ? "g" : "s") + ColorUtility.ToHtmlStringRGBA(c);
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(Resources.Load<Material>(glow ? "Glow" : "Surface"));
            m.SetColor("_BaseColor", c);
            materials[key] = m;
            return m;
        }

        public bool Contains(Vector3 p) => p.x >= min.x && p.x <= max.x && p.z >= min.z && p.z <= max.z;

        public Vector3 RandomAirPoint()
            => new Vector3(Random.Range(min.x + 0.5f, max.x - 0.5f), Random.Range(0.8f, 2.3f), Random.Range(min.z + 0.5f, max.z - 0.5f));

        public Vector3 Clamp(Vector3 p)
            => new Vector3(Mathf.Clamp(p.x, min.x + 0.2f, max.x - 0.2f), Mathf.Clamp(p.y, 0.15f, max.y - 0.15f), Mathf.Clamp(p.z, min.z + 0.2f, max.z - 0.2f));

        public void ShowRoof(bool on) => roof.gameObject.SetActive(on);

        GameObject Block(Vector3 centre, Vector3 size, Color colour, bool solid = true, bool glow = false, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.SetParent(parent != null ? parent : root, false);
            g.transform.localPosition = centre;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = Mat(colour, glow);
            if (!solid) Destroy(g.GetComponent<Collider>());
            return g;
        }

        GameObject Prop(string name, float x, float z, float yaw = 0, float y = 0, bool solid = true, float scale = 1)
            => Models.Spawn(name, root, new Vector3(x, y, z), yaw, solid, scale);

        void Lamp(Vector3 at, Color colour, float intensity, float range)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = colour;
            l.intensity = intensity;
            l.range = range;
        }

        // A wall from a to b (axis aligned) with optional door openings given as distances from a.
        void Wall(Vector2 a, Vector2 b, Color colour, params float[] doors)
        {
            var dir = (b - a).normalized;
            float length = Vector2.Distance(a, b), from = 0;
            const float gap = 1.12f, thick = 0.2f;
            void Piece(float s, float e, float y0, float y1)
            {
                if (e - s < 0.01f) return;
                var mid = a + dir * ((s + e) / 2);
                var size = Mathf.Abs(dir.x) > 0.5f ? new Vector3(e - s, y1 - y0, thick) : new Vector3(thick, y1 - y0, e - s);
                Block(new Vector3(mid.x, (y0 + y1) / 2, mid.y), size, colour);
            }
            foreach (var d in doors)
            {
                Piece(from, d - gap / 2, 0, H);
                Piece(d - gap / 2, d + gap / 2, 2.12f, H);
                from = d + gap / 2;
            }
            Piece(from, length, 0, H);
        }

        void Doorway(float x, float z, bool alongX, int stageNeeded)
        {
            var g = Prop("Door", x, z, alongX ? 0 : 90);
            var d = g.AddComponent<Door>();
            d.stageNeeded = stageNeeded;
            d.hinge = new Vector3(x, 0, z) + (alongX ? new Vector3(-0.5f, 0, 0) : new Vector3(0, 0, -0.5f));
        }

        void Floor(float x0, float x1, float z0, float z1, Color colour, bool tiles)
        {
            float w = x1 - x0, d = z1 - z0, cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            Block(new Vector3(cx, -0.1f, cz), new Vector3(w, 0.2f, d), colour);
            for (float x = x0 + 0.6f; x < x1; x += 0.6f)
                Block(new Vector3(x, 0.002f, cz), new Vector3(0.014f, 0.002f, d), colour * 0.72f, false);
            if (tiles)
                for (float z = z0 + 0.6f; z < z1; z += 0.6f)
                    Block(new Vector3(cx, 0.003f, z), new Vector3(w, 0.002f, 0.014f), colour * 0.72f, false);
            Block(new Vector3(cx, H - 0.02f, cz), new Vector3(0.9f, 0.04f, 0.9f), new Color(1f, .95f, .8f), false, true);
        }

        void Window(float x, float z, float yaw) => Prop("Window", x, z, yaw, 1.6f, false);

        void Rug(float x, float z, float w, float d, Color c) => Block(new Vector3(x, 0.008f, z), new Vector3(w, 0.01f, d), c, false);

        void Fan(float x, float z)
        {
            var fan = Prop("Ceiling Fan", x, z, 0, H, false);
            var blades = Models.Find(fan.transform, "Spin");
            if (blades) blades.gameObject.AddComponent<Spin>();
        }

        void Picture(float x, float y, float z, bool alongX, Color c)
        {
            Block(new Vector3(x, y, z), alongX ? new Vector3(0.8f, 0.6f, 0.05f) : new Vector3(0.05f, 0.6f, 0.8f), new Color(.2f, .12f, .05f), false);
            Block(new Vector3(x, y, z), alongX ? new Vector3(0.66f, 0.46f, 0.07f) : new Vector3(0.07f, 0.46f, 0.66f), c, false);
        }

        void Counter<T>(string model, float x, float z, float yaw, string title) where T : Interactable
        {
            var g = Prop(model, x, z, yaw);
            g.AddComponent<T>().height = 1f;
            Fx.Sign(root, new Vector3(x, 2.4f, z), title);
        }

        void Water(float x, float z, float surface, float radius, int count, bool outdoor, string model = null)
        {
            var g = new GameObject("Water");
            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(x, 0, z);
            if (model != null) Models.Spawn(model, g.transform, Vector3.zero, 0, true);
            else if (surface < 0.1f)
            {
                var puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(puddle.GetComponent<Collider>());
                puddle.transform.SetParent(g.transform, false);
                puddle.transform.localPosition = new Vector3(0, surface - 0.008f, 0);
                puddle.transform.localScale = new Vector3(radius * 2.2f, 0.008f, radius * 2.2f);
                puddle.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.12f, .38f, .55f));
            }
            var w = g.AddComponent<WaterSource>();
            w.surface = surface;
            w.radius = radius;
            w.respawns = outdoor;
            w.Fill(count);
        }

        void NestAt(float x, float z) => Prop("Nest", x, z, Random.value * 360, 0, true, 1.1f).AddComponent<Nest>();

        public void BuildMenu()
        {
            Build(0);
            PlayerStart = new Vector3(-4.2f, 0.02f, -6.6f);
            var bug = new GameObject("Menu Mosquito");
            bug.transform.SetParent(root, false);
            Models.Spawn("Giant Mosquito", bug.transform, Vector3.zero, 0, false, 0.55f);
            menuBug = bug.transform;
        }

        public void Build(int index)
        {
            stage = index;
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
            root = new GameObject("House").transform;
            roof = new GameObject("Roof").transform;
            roof.SetParent(root, false);
            menuBug = null;

            Sky();
            Shell();
            Bedroom();
            LivingRoom();
            Kitchen();
            Bathroom();
            Backyard();
            Garden();
            FrontYard();

            // Where each stage is played.
            var areas = new[]
            {
                (x0: -10f, x1: 0f, z0: -9f, z1: 0f, start: new Vector3(-5, 0, -6.8f)),
                (x0: 0f, x1: 10f, z0: -9f, z1: 0f, start: new Vector3(3.6f, 0, -6.2f)),
                (x0: 0f, x1: 10f, z0: 0f, z1: 9f, start: new Vector3(3.4f, 0, 1.8f)),
                (x0: -10f, x1: 0f, z0: 0f, z1: 9f, start: new Vector3(-5, 0, 1.6f)),
                (x0: -10f, x1: 10f, z0: 9f, z1: 23f, start: new Vector3(-5, 0, 10.8f)),
                (x0: -12f, x1: 12f, z0: 23f, z1: 43f, start: new Vector3(0, 0, 25.5f)),
                (x0: -12f, x1: 12f, z0: 23f, z1: 43f, start: new Vector3(0, 0, 25.5f)),
            };
            var area = areas[stage];
            min = new Vector3(area.x0, 0, area.z0);
            max = new Vector3(area.x1, stage < 4 ? H : 3.6f, area.z1);
            PlayerStart = area.start + Vector3.up * 0.05f;
            BossPoint = new Vector3(Centre.x, 2f, Centre.z + (max.z - min.z) * 0.2f);
            Physics.SyncTransforms(); // sight checks must work before the first physics step
        }

        void Sky()
        {
            Color light, ambient, sky;
            float power;
            Vector3 angle;
            if (stage == 6) { light = new Color(1f, .35f, .3f); power = 0.8f; ambient = new Color(.42f, .27f, .3f); sky = new Color(.18f, .03f, .06f); angle = new Vector3(40, 25, 0); }
            else if (stage == 5 || stage == 0) { light = new Color(.6f, .7f, 1f); power = 0.65f; ambient = new Color(.38f, .4f, .52f); sky = new Color(.04f, .07f, .16f); angle = new Vector3(48, -30, 0); }
            else if (stage == 4) { light = new Color(1f, .62f, .35f); power = 1.2f; ambient = new Color(.46f, .38f, .44f); sky = new Color(.8f, .48f, .36f); angle = new Vector3(24, -55, 0); }
            else { light = new Color(1f, .95f, .86f); power = 1.15f; ambient = new Color(.52f, .5f, .48f); sky = new Color(.5f, .72f, .93f); angle = new Vector3(50, -35, 0); }

            sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = light;
            sun.intensity = power;
            sun.transform.rotation = Quaternion.Euler(angle);
            sun.shadowStrength = 0.65f;
            SetQuality(SaveSystem.Data.settings.quality);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            if (Game.I.player != null) Game.I.player.cam.backgroundColor = sky;
        }

        // Walls, doors, ceiling and pitched roof.
        void Shell()
        {
            var outer = new Color(.9f, .84f, .7f);
            Wall(new Vector2(-10, -9), new Vector2(10, -9), outer, 5f, 15f);    // front: bedroom side door and front door
            Wall(new Vector2(-10, 9), new Vector2(10, 9), outer, 5f);           // back door from the bathroom
            Wall(new Vector2(-10, -9), new Vector2(-10, 9), outer);
            Wall(new Vector2(10, -9), new Vector2(10, 9), outer);
            Wall(new Vector2(0, -9), new Vector2(0, 0), new Color(.55f, .68f, .8f), 4.5f);   // bedroom | living
            Wall(new Vector2(0, 0), new Vector2(10, 0), new Color(.88f, .76f, .55f), 5f);    // living | kitchen
            Wall(new Vector2(0, 0), new Vector2(0, 9), new Color(.82f, .9f, .9f), 4.5f);     // bathroom | kitchen
            Wall(new Vector2(-10, 0), new Vector2(0, 0), new Color(.7f, .8f, .85f));         // bedroom | bathroom

            Doorway(0, -4.5f, false, 1);
            Doorway(5, 0, true, 2);
            Doorway(0, 4.5f, false, 3);
            Doorway(-5, 9, true, 4);
            Doorway(5, -9, true, 0);
            Doorway(-5, -9, true, 0);

            Block(new Vector3(0, H + 0.06f, 0), new Vector3(20.4f, 0.12f, 18.4f), new Color(.85f, .84f, .8f), true, false, roof);
            var tile = new Color(.62f, .17f, .11f);
            for (int side = -1; side <= 1; side += 2)
            {
                var slope = Block(new Vector3(side * 5.2f, H + 1.9f, 0), new Vector3(11.4f, 0.22f, 19.4f), tile, false, false, roof);
                slope.transform.localRotation = Quaternion.Euler(0, 0, -side * 19);
            }
            for (int step = 0; step < 8; step++) // stepped gables
                foreach (var z in new[] { -9f, 9f })
                    Block(new Vector3(0, H + 0.12f + step * 0.43f + 0.2f, z), new Vector3(19.6f - step * 2.45f, 0.43f, 0.2f), outer, false, false, roof);
            Block(new Vector3(-6, H + 3f, 4), new Vector3(0.9f, 2f, 0.9f), new Color(.5f, .25f, .18f), false, false, roof);

            // Outside windows so the house reads as a house.
            foreach (var x in new[] { -8f, -2f, 2f, 8f }) Prop("Window", x, -9.14f, 0, 1.6f, false);
            foreach (var z in new[] { -4.5f, 4.5f })
            {
                Prop("Window", -10.14f, z, 90, 1.6f, false);
                Prop("Window", 10.14f, z, -90, 1.6f, false);
            }

            // Lawn and front path.
            Block(new Vector3(0, -0.14f, 8), new Vector3(60, 0.2f, 90), new Color(.22f, .42f, .15f));
            Block(new Vector3(5, -0.03f, -12), new Vector3(1.6f, 0.02f, 6), new Color(.6f, .56f, .5f), false);
            foreach (var x in new[] { -9f, -7.5f, -1f, 2.5f, 8f }) Prop("Bush", x, -10.2f, x * 33, 0, false);
        }

        // The market lives outside: front yard, plus a side path round to the backyard.
        void FrontYard()
        {
            var stone = new Color(.6f, .56f, .5f);
            Block(new Vector3(0, -0.035f, -12), new Vector3(20, 0.02f, 3.2f), stone, false);
            Block(new Vector3(-11.6f, -0.035f, -1), new Vector3(1.8f, 0.02f, 25), stone, false);
            Block(new Vector3(-5, -0.03f, -10), new Vector3(1.6f, 0.02f, 2), stone, false);
            Tufts(-13, 13, -17, -13.8f, new Color(.22f, .42f, .15f), 3);
            Fence(new Vector2(-13, -17), new Vector2(13, -17));
            Fence(new Vector2(13, -17), new Vector2(13, -9));
            Fence(new Vector2(10, -9), new Vector2(13, -9));
            Fence(new Vector2(-13, -17), new Vector2(-13, 12.5f));
            Fence(new Vector2(-13, 12.5f), new Vector2(-10, 12.5f));
            Counter<ShopCounter>("Shop", -1.6f, -13.6f, 0, "SHOP");
            Counter<FishStall>("Fish Stall", 1.8f, -13.6f, 0, "SELL LARVAE");
            foreach (var x in new[] { -4f, 4.2f }) GardenLamp(x, -13.8f);
            foreach (var x in new[] { -8f, 7.5f }) Prop("Bench", x, -13.8f, 0);
            foreach (var x in new[] { -11f, 11f }) Prop("Tree", x, -15.5f, x * 9);
        }

        // Furniture yaw: 180 backs onto the north wall, 0 onto the south, 90 onto the west, -90 onto the east.
        void Bedroom()
        {
            var warm = new Color(1f, .86f, .65f);
            Floor(-10, 0, -9, 0, new Color(.45f, .27f, .13f), false);
            Prop("Bed", -8.2f, -1.4f, 180);
            Prop("Bed", -5.6f, -1.4f, 180);
            Prop("Lamp", -6.9f, -0.5f);
            Prop("Wardrobe", -9.5f, -5.2f, 90);
            Prop("Wardrobe", -9.5f, -3.7f, 90);
            Prop("Desk", -2.3f, -0.55f, 180);
            Prop("Chair", -2.3f, -1.35f, 0);
            Prop("Shelf", -0.35f, -1.7f, -90);
            Prop("Shelf", -9.7f, -7.4f, 90);
            Prop("Plant", -0.6f, -8.4f, 0, 0, true, 1.2f);
            Prop("Trash Bin", -0.6f, -0.6f);
            Window(-3.9f, -0.12f, 180);
            Window(-9.88f, -2.1f, 90);
            Picture(-6.9f, 1.9f, -0.12f, true, new Color(.9f, .5f, .2f));
            Rug(-5, -4.2f, 4, 3, new Color(.6f, .15f, .15f));
            Fan(-5, -4.5f);
            Lamp(new Vector3(-5, 2.8f, -4.5f), warm, 2.6f, 10);
            Lamp(new Vector3(-6.9f, 1.55f, -0.7f), new Color(1f, .7f, .35f), 1.8f, 4);
        }

        void LivingRoom()
        {
            var warm = new Color(1f, .86f, .65f);
            Floor(0, 10, -9, 0, new Color(.55f, .38f, .2f), false);
            Prop("Television", 9.65f, -4.5f, -90);
            Prop("Sofa", 6.2f, -4.5f, 90);
            Prop("Sofa", 8.0f, -6.7f, 0);
            Prop("Sofa", 8.0f, -2.3f, 180);
            Prop("Coffee Table", 8.0f, -4.5f, 90);
            Prop("Dining Table", 2.3f, -1.7f, 0);
            Prop("Chair", 2.3f, -2.5f, 0);
            Prop("Chair", 1.9f, -0.9f, 180);
            Prop("Shelf", 7.6f, -0.35f, 180);
            Prop("Shelf", 8.7f, -0.35f, 180);
            Prop("Shelf", 0.35f, -7.4f, 90);
            foreach (var p in new[] { new Vector2(9.4f, -0.6f), new Vector2(9.4f, -8.4f), new Vector2(0.6f, -0.6f) }) Prop("Plant", p.x, p.y, 0, 0, true, 1.35f);
            Prop("Lamp", 6.1f, -2.5f);
            Window(2.5f, -8.88f, 0);
            Window(8.2f, -8.88f, 0);
            Window(9.88f, -1.8f, -90);
            Picture(3f, 2f, -0.12f, true, new Color(.2f, .55f, .5f));
            Picture(0.12f, 2f, -2.2f, false, new Color(.85f, .75f, .2f));
            Rug(8, -4.5f, 3.4f, 4.4f, new Color(.15f, .35f, .4f));
            Fan(5, -4.5f);
            Lamp(new Vector3(5, 2.8f, -4.5f), warm, 2.6f, 10);
            Lamp(new Vector3(9.2f, 1.2f, -4.5f), new Color(.4f, .6f, 1f), 1.4f, 3.5f);
        }

        void Kitchen()
        {
            Floor(0, 10, 0, 9, new Color(.76f, .74f, .68f), true);
            Prop("Fridge", 0.9f, 8.45f, 180);
            Prop("Cabinet", 2.45f, 8.55f, 180);
            Prop("Sink", 3.95f, 8.55f, 180);
            Prop("Cabinet", 5.5f, 8.55f, 180);
            Prop("Cabinet", 7.4f, 8.55f, 180);
            Prop("Fridge", 9.0f, 8.45f, 180);
            Prop("Cabinet", 9.55f, 6.2f, -90);
            Prop("Cabinet", 9.55f, 4.3f, -90);
            Prop("Cabinet", 5.0f, 5.6f, 0);
            Prop("Dining Table", 6.6f, 2.6f, 0);
            foreach (var x in new[] { 6.2f, 7.0f })
            {
                Prop("Chair", x, 1.9f, 0);
                Prop("Chair", x, 3.35f, 180);
            }
            Prop("Food Box", 2.0f, 8.5f, 180, 0.94f, false);
            Prop("Food Box", 7.6f, 8.5f, 160, 0.94f, false);
            Prop("Food Box", 9.5f, 6.4f, -90, 0.94f, false);
            Prop("Food Box", 4.6f, 5.6f, 10, 0.94f, false);
            Prop("Trash Bin", 9.4f, 0.7f);
            Prop("Trash Bin", 8.8f, 0.6f);
            Prop("Shelf", 0.35f, 7.0f, 90);
            Window(3.95f, 8.88f, 180);
            Window(9.88f, 2.4f, -90);
            Picture(1.8f, 1.9f, 0.12f, true, new Color(.85f, .3f, .2f));
            Fan(5, 3.6f);
            Lamp(new Vector3(3, 2.8f, 4.5f), Color.white, 2.2f, 9);
            Lamp(new Vector3(7.5f, 2.8f, 4.5f), Color.white, 1.8f, 8);
        }

        void Bathroom()
        {
            Floor(-10, 0, 0, 9, new Color(.4f, .6f, .65f), true);
            Prop("Bathtub", -8.5f, 8.4f, 180);
            Prop("Bathtub", -9.45f, 5.2f, 90);
            Prop("Sink", -2.9f, 8.55f, 180);
            Prop("Sink", -1.5f, 8.55f, 180);
            Block(new Vector3(-2.2f, 1.8f, 8.87f), new Vector3(2.2f, 0.8f, 0.04f), new Color(.55f, .75f, .85f), false);
            Prop("Toilet", -9.5f, 1.4f, 90);
            Block(new Vector3(-8.8f, 0.9f, 2.4f), new Vector3(2.2f, 1.8f, 0.12f), new Color(.75f, .88f, .9f));
            Prop("Shelf", -0.35f, 7.0f, -90);
            Prop("Trash Bin", -0.6f, 2.8f);
            Prop("Plant", -6.4f, 8.4f);
            Prop("Drain", -5, 4.5f, 0, 0, false);
            Window(-9.88f, 7.2f, 90);
            Water(-5, 4.5f, 0.03f, 0.18f, 3, false);
            Water(-3.0f, 5.8f, 0.012f, 0.42f, 6, false);
            Water(-6.8f, 2.6f, 0.012f, 0.36f, 5, false);
            Water(-8.5f, 8.4f, 0.4f, 0.28f, 5, false);
            Rug(-2.2f, 7.8f, 2, 0.7f, new Color(.9f, .8f, .3f));
            Lamp(new Vector3(-5, 2.8f, 4.5f), new Color(.9f, .97f, 1f), 2.6f, 10);
        }

        void Tufts(float x0, float x1, float z0, float z1, Color ground, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < (x1 - x0) * (z1 - z0) * 0.5f; i++)
            {
                var p = new Vector3(x0 + (float)rng.NextDouble() * (x1 - x0), 0.01f, z0 + (float)rng.NextDouble() * (z1 - z0));
                Block(p, new Vector3(0.05f, 0.09f + (i % 3) * 0.03f, 0.05f), ground * (i % 2 == 0 ? 1.3f : 0.82f), false);
            }
        }

        // Fence run with an invisible wall; gapAt leaves an opening for the gate.
        void Fence(Vector2 a, Vector2 b, float gapAt = -100)
        {
            var dir = (b - a).normalized;
            float length = Vector2.Distance(a, b);
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            for (float s = 0.95f; s < length + 0.9f; s += 1.9f)
            {
                float at = Mathf.Min(s, length - 0.9f);
                if (Mathf.Abs(at - gapAt) < 1.5f) continue;
                var p = a + dir * at;
                Prop("Fence", p.x, p.y, alongX ? 0 : 90, 0, false);
            }
            void Barrier(float s0, float s1)
            {
                var mid = a + dir * ((s0 + s1) / 2);
                var size = alongX ? new Vector3(s1 - s0, 3.6f, 0.16f) : new Vector3(0.16f, 3.6f, s1 - s0);
                Block(new Vector3(mid.x, 1.8f, mid.y), size, Color.black).GetComponent<Renderer>().enabled = false;
            }
            if (gapAt < 0)
            {
                Barrier(0, length);
                return;
            }
            Barrier(0, gapAt - 0.56f);
            Barrier(gapAt + 0.56f, length);
            foreach (var s in new[] { gapAt - 1.05f, gapAt + 1.05f })
            {
                var p = a + dir * s;
                Block(new Vector3(p.x, 0.65f, p.y), new Vector3(1f, 1.1f, 0.1f), new Color(.5f, .33f, .17f), false);
            }
        }

        void GardenLamp(float x, float z)
        {
            Prop("Lamp", x, z);
            Lamp(new Vector3(x, 1.9f, z), stage == 6 ? new Color(1f, .45f, .3f) : new Color(1f, .78f, .45f), stage >= 4 ? 2.6f : 0.8f, 7);
        }

        void Backyard()
        {
            Tufts(-10, 10, 9.3f, 23, new Color(.22f, .42f, .15f), 5);
            Block(new Vector3(-1, -0.03f, 13), new Vector3(11, 0.02f, 7), new Color(.56f, .51f, .46f), false);
            Fence(new Vector2(-10, 9), new Vector2(-10, 12.5f), 1.7f);
            Fence(new Vector2(-10, 12.5f), new Vector2(-10, 23));
            Fence(new Vector2(10, 9), new Vector2(10, 23));
            Fence(new Vector2(-12, 23), new Vector2(12, 23), 12f);
            Doorway(0, 23, true, 5);
            Prop("Bench", -4.4f, 13.5f, 90);
            Prop("Bench", 2.4f, 13.5f, -90);
            Prop("Dining Table", -1, 13.8f);
            Prop("Chair", -1.3f, 13f);
            Prop("Chair", -0.7f, 14.6f, 180);
            Prop("Shed", 7.6f, 20.2f, 180);
            foreach (var p in new[] { new Vector2(-9, 21.8f), new Vector2(9, 11), new Vector2(-9.1f, 15), new Vector2(4, 22), new Vector2(-4, 22.1f) }) Prop("Bush", p.x, p.y, p.x * 20);
            foreach (var p in new[] { new Vector2(-8, 9.8f), new Vector2(-2.5f, 9.8f), new Vector2(2, 9.8f), new Vector2(6, 9.8f) }) Prop("Plant", p.x, p.y, 0, 0, true, 1.3f);
            Prop("Tree", 5.8f, 14.5f);
            Water(-7.5f, 19, 0.376f, 0.24f, 5, true, "Flower Pot");
            Water(8.5f, 16.5f, 0.757f, 0.27f, 6, true, "Barrel");
            Water(1.8f, 18.5f, 0.012f, 0.6f, 6, true);
            Prop("Drain", -8.3f, 11, 0, 0, false);
            Water(-8.3f, 11, 0.03f, 0.18f, 4, true);
            if (stage == 4)
            {
                NestAt(-8.6f, 21);
                NestAt(5, 20.8f);
                NestAt(8.6f, 10.6f);
            }
            GardenLamp(-6, 16.5f);
            GardenLamp(3.8f, 11);
        }

        void Garden()
        {
            Tufts(-12, 12, 23.3f, 43, new Color(.16f, .36f, .15f), 8);
            Block(new Vector3(0, -0.03f, 31), new Vector3(2, 0.02f, 16), new Color(.56f, .51f, .46f), false);
            Fence(new Vector2(-12, 23), new Vector2(-12, 43));
            Fence(new Vector2(12, 23), new Vector2(12, 43));
            Fence(new Vector2(-12, 43), new Vector2(12, 43));
            Prop("Shed", -9, 40, 180);
            Prop("Shed", 9.8f, 29, -90);
            Prop("Bench", 4.5f, 33, -90);
            Prop("Bench", -4.5f, 28, 90);
            var rng = new System.Random(11);
            for (int i = 0; i < 26; i++)
            {
                float x = -11 + (float)rng.NextDouble() * 22, z = 25.5f + (float)rng.NextDouble() * 16;
                if (Mathf.Abs(x) < 3f) continue;
                Prop(i % 3 == 0 ? "Tree" : i % 3 == 1 ? "Bush" : "Plant", x, z, i * 71, 0, true, i % 3 == 0 ? 0.9f : 1.2f);
            }
            for (int i = 0; i < 16; i++) // trees beyond the fence
            {
                float z = 10 + i * 2.3f;
                Prop("Tree", i % 2 == 0 ? -14.5f : 14.5f, z, i * 47, 0, false, 1.1f + (i % 3) * 0.2f);
                Prop("Tree", -12 + i * 1.6f, 45 + (i % 3), i * 31, 0, false, 1.3f);
            }
            Water(-5, 33, 0.757f, 0.27f, 6, true, "Barrel");
            Water(4, 40, 0.376f, 0.24f, 5, true, "Flower Pot");
            Water(2.6f, 28, 0.012f, 0.6f, 7, true);
            Water(-8, 26, 0.012f, 0.5f, 6, true);
            if (stage == 5)
            {
                NestAt(-10.5f, 41.5f);
                NestAt(10.5f, 41);
                NestAt(10.8f, 25);
                NestAt(-10.8f, 31);
            }
            foreach (var p in new[] { new Vector2(-2.2f, 27), new Vector2(2.2f, 31), new Vector2(-2.2f, 35), new Vector2(2.2f, 39), new Vector2(-8, 31), new Vector2(7, 36) }) GardenLamp(p.x, p.y);
        }

        void Update()
        {
            if (menuBug == null) return;
            float t = Time.time * 0.8f;
            menuBug.position = PlayerStart + new Vector3(0.85f + Mathf.Sin(t) * 0.5f, 1.35f + Mathf.Sin(t * 2.3f) * 0.12f, 1.7f + Mathf.Cos(t) * 0.35f);
            menuBug.rotation = Quaternion.Euler(Mathf.Sin(t * 3) * 6, 200 + Mathf.Sin(t) * 35, Mathf.Sin(t * 2) * 8);
            foreach (var part in new[] { "WingL", "WingR" })
            {
                var w = Models.Find(menuBug, part);
                if (w) w.Rotate(menuBug.forward, Mathf.Cos(Time.time * 55) * (part == "WingL" ? -660 : 660) * Time.deltaTime, Space.World);
            }
        }
    }
}
