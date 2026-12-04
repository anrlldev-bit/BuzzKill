using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BuzzKill
{
    // Loads the Blender FBX models from Resources/Models.
    public static class Models
    {
        public static GameObject Spawn(string name, Transform parent, Vector3 at, float yaw, bool solid, float scale = 1f)
        {
            var prefab = Resources.Load<GameObject>("Models/" + name);
            if (prefab == null)
            {
                Debug.LogError("Missing model: " + name);
                return new GameObject(name);
            }
            // A holder keeps the importer's own rotation and scale intact.
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = at;
            var model = Object.Instantiate(prefab, holder.transform, false);
            model.name = "mesh";
            holder.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            holder.transform.localScale = Vector3.one * scale;
            if (solid)
                foreach (var f in holder.GetComponentsInChildren<MeshFilter>())
                    f.gameObject.AddComponent<BoxCollider>();
            return holder;
        }

        public static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name == name || t.name.StartsWith(name + ".")) return t;
            return null;
        }
    }

    public class Spin : MonoBehaviour
    {
        public float speed = 260;
        void Update() => transform.Rotate(Vector3.up, speed * Time.deltaTime, Space.World);
    }

    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();
        public float reach = 2.4f, height = 1f;
        public Vector3 Focus => transform.position + Vector3.up * height;
        public abstract string Label { get; }
        public abstract void Use();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
    }

    public class ShopCounter : Interactable
    {
        public override string Label => "Open shop";
        public override void Use() => Game.I.OpenShop();
    }

    public class FishStall : Interactable
    {
        public override string Label => $"Sell larvae as fish food ({SaveSystem.Data.larvaeHeld} held)";
        public override void Use() => Progress.SellLarvae();
    }

    public class Door : Interactable
    {
        public int stageNeeded;     // zero-based stage that must be unlocked to pass
        public Vector3 hinge;
        bool open;
        float angle;
        bool Locked => stageNeeded >= SaveSystem.Data.unlocked;
        public override string Label => Locked ? $"Locked: reach stage {stageNeeded + 1} ({Balance.I.stages[stageNeeded].name})"
            : open ? "Close door" : "Open door";

        public override void Use()
        {
            if (Locked) { Sound.Play("deny"); return; }
            open = !open;
            Sound.Play("click");
        }

        void Update()
        {
            // The panel swings around its edge.
            float next = Mathf.MoveTowards(angle, open ? 100 : 0, 220 * Time.deltaTime);
            if (Mathf.Approximately(next, angle)) return;
            transform.RotateAround(hinge, Vector3.up, next - angle);
            angle = next;
        }
    }

    public class Nest : MonoBehaviour
    {
        public static readonly List<Nest> All = new List<Nest>();
        public float health = 120;
        float spawn = 7;
        public Vector3 Centre => transform.position + Vector3.up * 0.35f;
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (Game.State != GameState.Playing) return;
            spawn -= Time.deltaTime;
            if (spawn > 0) return;
            spawn = 9;
            if (Enemy.All.Count < 14) Enemy.Spawn(Random.value < 0.7f ? Bug.Common : Bug.Malaria, Centre + Vector3.up * 0.4f);
        }

        public void Hurt(float damage)
        {
            if (health <= 0) return;
            health -= damage;
            Fx.Burst(Centre, new Color(.6f, .45f, .15f), 10, 0.05f);
            Fx.Text(Centre + Vector3.up * 0.4f, health > 0 ? Mathf.CeilToInt(health) + " HP" : "NEST DESTROYED", new Color(1f, .8f, .3f), 1.2f);
            if (health > 0) return;
            Progress.EarnGold(25);
            Progress.EarnXp(30);
            Missions.Add(Goal.Nests);
            Sound.Play("squish");
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    // A finite pool of larvae. Scooped larvae are removed; only outdoor sources slowly refill.
    public class WaterSource : MonoBehaviour
    {
        public static readonly List<WaterSource> All = new List<WaterSource>();
        public readonly List<Transform> larvae = new List<Transform>();
        public bool respawns;
        public float radius = 0.35f, surface = 0.4f;
        int max;
        float timer;
        public Vector3 Centre => transform.position + Vector3.up * surface;
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Fill(int count)
        {
            max = count;
            for (int i = 0; i < count; i++) AddOne();
        }

        void AddOne()
        {
            var l = Models.Spawn("Larva", transform, Vector3.zero, Random.value * 360, false, 0.09f);
            larvae.Add(l.transform);
        }

        void Update()
        {
            for (int i = 0; i < larvae.Count; i++)
            {
                float a = Time.time * (0.6f + i * 0.07f) + i * 2.4f;
                float r = radius * (0.25f + (i % 4) * 0.2f);
                larvae[i].localPosition = new Vector3(Mathf.Cos(a) * r, surface + 0.012f + Mathf.Sin(a * 5) * 0.006f, Mathf.Sin(a) * r);
                larvae[i].localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90 + Mathf.Sin(a * 9) * 25, 0);
            }
            if (respawns && larvae.Count < max && Game.State == GameState.Playing && (timer += Time.deltaTime) > 45)
            {
                timer = 0;
                AddOne();
            }
        }

        public bool TryScoop(Ray aim, float range)
        {
            if (larvae.Count == 0) return false;
            float along = Vector3.Dot(Centre - aim.origin, aim.direction);
            if (along < 0 || Vector3.Distance(aim.origin, Centre) > range || Vector3.Distance(aim.GetPoint(along), Centre) > radius + 0.3f) return false;
            var d = SaveSystem.Data;
            int room = Balance.I.larvaeCapacity - d.larvaeHeld;
            if (room <= 0)
            {
                Game.Notify("Larvae jar is full. Sell them at the fish stall.", Color.white);
                Sound.Play("deny");
                return false;
            }
            int take = Mathf.Min(Mathf.Min(2, room), larvae.Count);
            for (int i = 0; i < take; i++)
            {
                var l = larvae[larvae.Count - 1];
                larvae.RemoveAt(larvae.Count - 1);
                l.gameObject.AddComponent<ScoopedLarva>();
            }
            d.larvaeHeld += take;
            d.stats.larvae += take;
            Missions.Add(Goal.Larvae, take);
            Missions.CheckAchievements();
            Sound.Play("splash");
            Fx.Burst(Centre, new Color(.4f, .7f, 1f), 12, 0.02f);
            Fx.Text(Centre + Vector3.up * 0.25f, $"+{take} larvae  ({d.larvaeHeld}/{Balance.I.larvaeCapacity})", new Color(.6f, .9f, 1f), 1f);
            return true;
        }
    }

    // Collection animation: the larva jumps towards the player and shrinks away.
    public class ScoopedLarva : MonoBehaviour
    {
        float t;
        Vector3 from, size;
        void Start()
        {
            from = transform.position;
            size = transform.localScale;
            transform.SetParent(null, true);
        }
        void Update()
        {
            t += Time.deltaTime * 2f;
            var to = Game.I.player.cam.transform.position + Vector3.down * 0.4f;
            transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.5f;
            transform.localScale = size * (1 - t * 0.7f);
            if (t >= 1) Destroy(gameObject);
        }
    }
}
