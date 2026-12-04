using System.Collections.Generic;
using UnityEngine;

namespace BuzzKill
{
    public enum EnemyState { Idle, Investigate, Chase, Attack, Evade, Land, TakeDamage, Dead }

    // Steering-based flight driven by a state machine.
    public class Enemy : MonoBehaviour
    {
        public static readonly List<Enemy> All = new List<Enemy>();

        public EnemyDef Def;
        public float health;
        public EnemyState state = EnemyState.Idle;
        public bool swarming;

        Vector3 velocity, goal, normal;
        float timer, attackCooldown, special, wing, charge;
        Transform wingL, wingR;
        Quaternion wingBaseL, wingBaseR;
        AudioSource buzz;
        Renderer[] renderers;
        float life, ghostClock;
        public bool split;                // a Glitch copy cannot split again
        public bool Hidden { get; private set; }

        static Transform Target => Game.I.player.cam.transform;

        public static Enemy Spawn(Bug type, Vector3 at, bool swarming = false)
        {
            var def = Balance.I.Enemy(type);
            var go = new GameObject(def.name);
            go.transform.position = at;
            var model = Models.Spawn(def.name, go.transform, Vector3.zero, 0, false);
            model.transform.localScale *= def.size;

            var e = go.AddComponent<Enemy>();
            e.Def = def;
            e.health = def.health;
            e.swarming = swarming;
            e.wingL = Models.Find(model.transform, "WingL");
            e.wingR = Models.Find(model.transform, "WingR");
            if (e.wingL) e.wingBaseL = e.wingL.localRotation;
            if (e.wingR) e.wingBaseR = e.wingR.localRotation;
            e.renderers = go.GetComponentsInChildren<Renderer>();

            e.buzz = go.AddComponent<AudioSource>();
            e.buzz.clip = Sound.Clip(def.Boss ? "buzz_boss" : type == Bug.Fly ? "buzz_fly" : "buzz_mosquito");
            e.buzz.loop = true;
            e.buzz.spatialBlend = 1;
            e.buzz.rolloffMode = AudioRolloffMode.Linear;
            e.buzz.minDistance = 0.2f;
            e.buzz.maxDistance = (def.Boss ? 14f : 5f) * Progress.Bonus(Skill.Hearing, .18f);
            e.buzz.pitch = Random.Range(0.9f, 1.12f);
            e.buzz.time = Random.value * 0.9f;
            e.buzz.Play();

            e.special = Random.Range(4f, 7f);
            e.attackCooldown = 2f;
            e.goal = Game.I.world.RandomAirPoint();
            All.Add(e);
            return e;
        }

        void OnDestroy() => All.Remove(this);

        void Update()
        {
            if (Game.State == GameState.Menu) return;
            float dt = Time.deltaTime;
            if (dt <= 0) { buzz.volume = 0; return; }

            if (state == EnemyState.Dead) { Fall(dt); return; }

            // Only the four closest insects are loud, so a swarm does not turn into a wall of noise.
            int closer = 0;
            float mine = (transform.position - Target.position).sqrMagnitude;
            foreach (var o in All)
                if (o != this && (o.transform.position - Target.position).sqrMagnitude < mine) closer++;
            buzz.volume = (closer < 4 ? 0.35f : 0.05f) * Sound.SfxVolume * (state == EnemyState.Land ? 0f : Hidden ? 0.4f : 1f);
            if (Def.Anomaly && Anomaly(dt)) return;

            timer -= dt;
            attackCooldown -= dt;
            float distance = Vector3.Distance(transform.position, Target.position);
            Think(distance, dt);
            if (Def.Boss) BossSpecial(dt);
            if (state != EnemyState.Land) Fly(dt);
            Flap(dt);
        }

        void Think(float distance, float dt)
        {
            float notice = Def.type == Bug.Golden ? 0f : swarming || Def.Boss ? 99f : Def.Dangerous || Def.Anomaly ? 4.5f : 2.6f;
            switch (state)
            {
                case EnemyState.Idle:
                    if (Vector3.Distance(transform.position, goal) < 0.3f || timer <= 0) Wander();
                    if (distance < notice) Enter(EnemyState.Chase, 8);
                    else if (Time.time - Game.I.player.lastHitTime < 0.2f && distance < 5) Enter(EnemyState.Investigate, 3);
                    else if (Def.type == Bug.Fly && Random.value < dt * 0.25f) TryLand();
                    else if (!Def.Boss && Random.value < dt * 0.04f) Enter(EnemyState.Investigate, 3);
                    break;

                case EnemyState.Investigate:
                    goal = Target.position + Quaternion.Euler(0, Time.time * 60, 0) * Vector3.forward * 1.1f;
                    if (distance < notice) Enter(EnemyState.Chase, 8);
                    else if (timer <= 0) Wander();
                    break;

                case EnemyState.Chase:
                    // Hover in front of the face so the player can see what is attacking.
                    goal = Target.position + Target.forward * (Def.attackRange * 0.8f) + Vector3.down * 0.08f;
                    if (distance < Def.attackRange + 0.25f && attackCooldown <= 0) Enter(EnemyState.Attack, 1.2f);
                    else if (timer <= 0 && !swarming && !Def.Boss) Wander();
                    break;

                case EnemyState.Attack:
                    goal = Target.position + Vector3.down * 0.12f;
                    if (distance < 0.3f + Def.size * 0.6f)
                    {
                        Health.Bite(Def.damage, Def.disease);
                        Sound.Play("bite");
                        attackCooldown = Def.attackCooldown;
                        goal = RandomAway(1.4f);
                        Enter(EnemyState.Evade, 0.8f);
                    }
                    else if (timer <= 0)
                    {
                        attackCooldown = Def.attackCooldown;
                        Enter(EnemyState.Chase, 6);
                    }
                    break;

                case EnemyState.Evade:
                    if (timer <= 0) Enter(EnemyState.Chase, 6);
                    break;

                case EnemyState.Land:
                    if (timer <= 0 || distance < 0.9f)
                    {
                        velocity = normal * Def.speed;
                        transform.rotation = Quaternion.identity;
                        Wander();
                    }
                    break;

                case EnemyState.TakeDamage:
                    if (timer <= 0) Enter(EnemyState.Evade, 0.7f);
                    break;
            }
        }

        void Enter(EnemyState next, float time)
        {
            state = next;
            timer = time;
        }

        void Wander()
        {
            goal = Game.I.world.RandomAirPoint();
            Enter(EnemyState.Idle, Random.Range(2f, 5f));
        }

        void TryLand()
        {
            var dir = Random.onUnitSphere;
            dir.y = -Mathf.Abs(dir.y);
            if (Physics.Raycast(transform.position, dir, out var hit, 2.5f) && hit.collider.GetComponent<Player>() == null)
            {
                normal = hit.normal;
                transform.position = hit.point + hit.normal * Def.size * 0.4f;
                transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
                velocity = Vector3.zero;
                Enter(EnemyState.Land, Random.Range(2f, 4f));
            }
        }

        Vector3 RandomAway(float d)
        {
            var away = (transform.position - Target.position).normalized + Random.insideUnitSphere * 0.9f;
            return Game.I.world.Clamp(transform.position + away.normalized * d);
        }

        void Fly(float dt)
        {
            float speed = Def.speed * (state == EnemyState.Attack ? 1.5f : state == EnemyState.Evade ? 1.9f : 1f) * (charge > 0 ? 3f : 1f);
            var toGoal = goal - transform.position;
            var desired = Vector3.ClampMagnitude(toGoal * 2.5f, 1) * speed;

            // Insects wobble; flies change direction much harder than mosquitoes.
            float jitter = Def.type == Bug.Fly ? 1.4f : Def.Boss ? 0.25f : 0.6f;
            if (state == EnemyState.Attack) jitter *= 0.3f;
            float t = Time.time * (Def.type == Bug.Fly ? 2.6f : 1.6f) + GetInstanceID() % 97;
            desired += new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, Mathf.PerlinNoise(t, t) - 0.5f) * 2 * jitter;

            if (velocity.sqrMagnitude > 0.01f && Physics.SphereCast(transform.position, 0.05f, velocity.normalized, out var hit, 0.35f + Def.size * 0.4f)
                && hit.collider.GetComponent<Player>() == null)
                desired += hit.normal * speed * 1.8f + Vector3.up * 0.4f;

            velocity = Vector3.Lerp(velocity, desired, 1 - Mathf.Exp(-(state == EnemyState.Evade ? 8f : 4f) * dt));
            transform.position = Game.I.world.Clamp(transform.position + velocity * dt);

            var face = state == EnemyState.Chase || state == EnemyState.Attack ? Target.position - transform.position : velocity;
            face.y *= 0.3f;
            if (face.sqrMagnitude > 0.01f) // models face +Z after import
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 1 - Mathf.Exp(-8 * dt));
        }

        void Flap(float dt)
        {
            wing += dt * (state == EnemyState.Land ? 0 : 55);
            float angle = Mathf.Sin(wing) * 35;
            var axis = transform.forward;
            if (wingL) { wingL.localRotation = wingBaseL; wingL.Rotate(axis, -angle, Space.World); }
            if (wingR) { wingR.localRotation = wingBaseR; wingR.Rotate(axis, angle, Space.World); }
        }

        void BossSpecial(float dt)
        {
            charge -= dt;
            special -= dt;
            if (special > 0 || state == EnemyState.TakeDamage) return;
            bool enraged = health < Def.health * 0.4f;
            special = enraged ? 5f : 8f;
            switch (Def.type)
            {
                case Bug.Giant: // dive charge
                    charge = 1.3f;
                    attackCooldown = 0;
                    Enter(EnemyState.Attack, 1.8f);
                    Game.Notify("Giant Mosquito is charging!", new Color(1f, .5f, .3f));
                    break;
                case Bug.Queen: // lays a brood
                    for (int i = 0; i < (enraged ? 4 : 2); i++) Spawn(Bug.Common, transform.position + Random.insideUnitSphere * 0.5f, true);
                    Game.Notify("The Queen released her brood!", new Color(.8f, .5f, 1f));
                    break;
                case Bug.Commander: // orders everyone to attack
                    Spawn(Bug.Fly, transform.position + Random.insideUnitSphere * 0.6f, true);
                    foreach (var o in All)
                        if (o != this && o.state != EnemyState.Dead) { o.attackCooldown = 0; o.swarming = true; o.Enter(EnemyState.Chase, 8); }
                    Game.Notify("Swarm Commander: ATTACK!", new Color(.4f, .9f, 1f));
                    break;
            }
        }

        // Special traits. Returns true when the insect has left the level.
        bool Anomaly(float dt)
        {
            life += dt;
            if (Def.type == Bug.Ghost)
            {
                ghostClock = (ghostClock + dt) % 4.4f;
                SetHidden(ghostClock > 2.4f);
            }
            else if (Def.type == Bug.Golden)
            {
                if (Random.value < dt * 8) Fx.Burst(transform.position, new Color(1f, .82f, .2f), 1, 0.014f);
                if (Vector3.Distance(transform.position, Target.position) < 1.6f && state == EnemyState.Idle)
                {
                    goal = RandomAway(2.5f);
                    Enter(EnemyState.Evade, 1f);
                }
                if (life > 25)
                {
                    Game.Notify("The Golden Mosquito got away!", new Color(1f, .8f, .3f));
                    Destroy(gameObject);
                    return true;
                }
            }
            else if (Def.type == Bug.Bloated)
            {
                transform.localScale = Vector3.one * (1f + Mathf.Sin(life * 5) * 0.08f);
            }
            else if (Def.type == Bug.Glitch && Random.value < dt * 2.5f)
            {
                velocity += Random.onUnitSphere * Def.speed * 1.6f; // sudden jerk, still flown through
            }
            return false;
        }

        public void SetHidden(bool hide)
        {
            if (hide == Hidden) return;
            Hidden = hide;
            foreach (var r in renderers) r.enabled = !hide;
        }

        void DeathTrait(Vector3 at)
        {
            if (Def.type == Bug.Bloated)
            {
                Sound.Play("zap");
                Sound.Play("squish");
                Fx.Burst(at, new Color(.8f, .05f, .05f), 30, 0.05f);
                Fx.Burst(at, new Color(.45f, .9f, .2f), 30, 0.04f);
                foreach (var o in All.ToArray())
                    if (o != this && o.Alive && Vector3.Distance(o.transform.position, at) < 1.8f) o.Hurt(60, false, false, Weapon.Hands);
                foreach (var n in Nest.All.ToArray())
                    if (Vector3.Distance(n.Centre, at) < 1.8f) n.Hurt(60);
                if (Vector3.Distance(at, Target.position) < 1.3f)
                {
                    Game.Notify("The Bloated Mosquito burst in your face!", new Color(1f, .45f, .3f));
                    Health.Bite(12, Def.disease);
                }
            }
            else if (Def.type == Bug.Glitch && !split)
            {
                Game.Notify("The Glitch Mosquito split in two!", new Color(1f, .4f, .9f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var copy = Spawn(Bug.Glitch, at + transform.right * side * 0.3f, swarming);
                    copy.split = true;
                    copy.health = Def.health * 0.4f;
                    copy.transform.GetChild(0).localScale *= 0.65f;
                }
            }
        }

        // A missed swing nearby can make an insect jink away.
        public void Dodge(Vector3 swingAt)
        {
            if (state == EnemyState.Dead || Def.Boss || Vector3.Distance(transform.position, swingAt) > 0.9f) return;
            if (Random.value > Def.evade) return;
            goal = RandomAway(1.2f);
            velocity = (goal - transform.position).normalized * Def.speed * 1.5f;
            transform.rotation = Quaternion.identity;
            Enter(EnemyState.Evade, 0.6f);
        }

        public void Hurt(float damage, bool crit, bool clap, Weapon source)
        {
            if (state == EnemyState.Dead) return;
            health -= damage;
            if (Def.type == Bug.Ghost) { ghostClock = 0; SetHidden(false); } // a hit reveals it
            var at = transform.position;
            string label = (clap ? "CLAP " : crit ? "CRIT " : "") + Mathf.RoundToInt(damage);
            if (source != Weapon.Spray || health <= 0)
                Fx.Text(at + Vector3.up * (0.1f + Def.size * 0.4f), label, crit || clap ? new Color(1f, .8f, .1f) : Color.white, crit || clap ? 1.5f : 1f);
            Fx.Burst(at, crit || clap ? new Color(1f, .8f, .2f) : new Color(.55f, .75f, .25f), crit ? 12 : 6, 0.015f + Def.size * 0.02f);
            if (health > 0)
            {
                if (!Def.Boss)
                {
                    velocity = (at - Target.position).normalized * 1.5f;
                    goal = RandomAway(1f);
                    Enter(EnemyState.TakeDamage, 0.18f);
                }
                return;
            }

            Progress.RewardKill(Def, crit || clap, out int gold, out int xp);
            Fx.Text(at + Vector3.up * 0.22f, $"+{gold} G   +{xp} XP", new Color(1f, .9f, .35f), 0.9f);
            Missions.OnKill(Def, crit, clap, source);
            Sound.Play("squish");
            if (Def.Boss)
            {
                Game.Notify(Def.name.ToUpper() + " DEFEATED!", new Color(1f, .7f, .2f));
                for (int i = 0; i < 4; i++) Fx.Burst(at + Random.insideUnitSphere * 0.5f, new Color(1f, .4f, .1f), 18, 0.05f);
            }
            state = EnemyState.Dead;
            timer = Def.Boss ? 3f : 1.2f;
            velocity = (at - Target.position).normalized * 1.2f;
            buzz.Stop();
            DeathTrait(at);
        }

        void Fall(float dt)
        {
            timer -= dt;
            velocity += Vector3.down * 6 * dt;
            var next = transform.position + velocity * dt;
            if (next.y < 0.03f) { next.y = 0.03f; velocity = Vector3.zero; }
            else transform.Rotate(500 * dt, 120 * dt, 260 * dt);
            transform.position = next;
            if (timer < 0.4f) transform.localScale = Vector3.one * Mathf.Max(0.01f, timer / 0.4f);
            if (timer <= 0) Destroy(gameObject);
        }

        public bool Alive => state != EnemyState.Dead;
        public Vector3 Velocity => velocity;
        public Renderer[] Renderers => renderers;
    }

    public class Spawner : MonoBehaviour
    {
        public float survivalLeft = -1;
        public bool bossesSpawned;
        StageDef def;
        int stage;
        float next, swarmNext, anomalyNext;

        public bool Swarming => survivalLeft > 0;

        public void Clear()
        {
            def = null;
            survivalLeft = -1;
            foreach (var e in Enemy.All.ToArray()) { e.gameObject.SetActive(false); Destroy(e.gameObject); }
            Enemy.All.Clear();
        }

        public void Begin(int index)
        {
            stage = index;
            def = Balance.I.stages[index];
            next = 2.5f;
            anomalyNext = 15f;
            survivalLeft = -1;
            bossesSpawned = false;
        }

        Bug Pick()
        {
            // A dangerous-kill mission must never starve for targets.
            if (Missions.Find(Goal.DangerousKill) != null && !Enemy.All.Exists(e => e.Alive && e.Def.Dangerous))
                return Random.value < 0.5f ? Bug.Malaria : Bug.Dengue;
            int total = 0;
            foreach (var s in def.spawns) total += s.weight;
            int roll = Random.Range(0, total);
            foreach (var s in def.spawns)
            {
                roll -= s.weight;
                if (roll < 0) return s.type;
            }
            return def.spawns[0].type;
        }

        public static Enemy SpawnAnomaly(Bug type, Vector3 at)
        {
            var e = Enemy.Spawn(type, at);
            string trait = type == Bug.Ghost ? "turns invisible" : type == Bug.Golden ? "huge bounty, flees in 25 s"
                : type == Bug.Bloated ? "explodes when killed" : "splits in two";
            Game.Notify($"ANOMALY: {e.Def.name} ({trait})", new Color(1f, .45f, .95f));
            Sound.Play("watch");
            return e;
        }

        Vector3 SpawnPoint()
        {
            var eye = Game.I.player.cam.transform.position;
            var p = Game.I.world.RandomAirPoint();
            for (int i = 0; i < 8 && Vector3.Distance(p, eye) < 2.2f; i++) p = Game.I.world.RandomAirPoint();
            return p;
        }

        void Update()
        {
            if (def == null || Game.State != GameState.Playing) return;
            float dt = Time.deltaTime;

            next -= dt;
            if (next <= 0 && Enemy.All.FindAll(e => e.Alive && !e.Def.Boss && !e.swarming).Count < def.maxAlive)
            {
                next = def.spawnDelay;
                Enemy.Spawn(Pick(), SpawnPoint());
            }

            // Now and then an anomaly shows up, from the second stage on. Never two at once.
            if (stage >= 1 && (anomalyNext -= dt) <= 0)
            {
                anomalyNext = 15f;
                if (Random.value < Balance.I.anomalyChance * 3 && !Enemy.All.Exists(e => e.Alive && e.Def.Anomaly))
                    SpawnAnomaly((Bug)Random.Range((int)Bug.Ghost, (int)Bug.Glitch + 1), SpawnPoint());
            }

            bool nestsDone = Missions.Find(Goal.Nests) == null;
            var boss = Missions.Find(Goal.Boss);
            if (boss != null && !bossesSpawned && nestsDone && (stage == 5 || survivalLeft == 0))
            {
                bossesSpawned = true;
                if (stage == 5) Enemy.Spawn(Bug.Giant, Game.I.world.BossPoint);
                else
                {
                    Enemy.Spawn(Bug.Queen, Game.I.world.BossPoint + Vector3.left);
                    Enemy.Spawn(Bug.Commander, Game.I.world.BossPoint + Vector3.right);
                }
                Game.Notify("BOSS INCOMING!", new Color(1f, .35f, .3f));
                Sound.Play("over", 0.5f);
            }

            var survive = Missions.Find(Goal.Survive);
            if (survive == null) return;
            // Stage 6 order: nests, boss, swarm. Backyard: nests, swarm. Final: swarm, bosses.
            bool ready = nestsDone && (stage != 5 || Missions.Find(Goal.Boss) == null);
            if (survivalLeft < 0 && ready)
            {
                survivalLeft = survive.def.target;
                Health.BitesThisSwarm = 0;
                swarmNext = 1;
                Game.Notify($"SWARM! Survive {survive.def.target} seconds.", new Color(1f, .35f, .3f));
                Sound.Play("over", 0.5f);
            }
            if (survivalLeft <= 0) return;

            float elapsed = survive.def.target - survivalLeft;
            swarmNext -= dt;
            int cap = 6 + (int)(elapsed / 20);
            if (swarmNext <= 0 && Enemy.All.FindAll(e => e.Alive && e.swarming).Count < cap)
            {
                swarmNext = Mathf.Lerp(3.2f, 1.2f, elapsed / survive.def.target);
                Enemy.Spawn(Pick(), SpawnPoint(), true);
            }
            float step = Mathf.Min(dt, survivalLeft);
            survivalLeft -= step;
            Missions.Add(Goal.Survive, step);
            if (survivalLeft <= 0.001f)
            {
                survivalLeft = 0;
                Missions.Add(Goal.Survive, 1);
                if (Health.BitesThisSwarm == 0) Missions.Unlock("survivor");
            }
        }
    }
}
