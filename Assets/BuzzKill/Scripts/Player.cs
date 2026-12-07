using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BuzzKill
{
    // First-person mouse and keyboard controller plus all combat.
    public class Player : MonoBehaviour
    {
        public Camera cam;
        public Weapon weapon = Weapon.Hands;
        public string prompt = "";
        public float swingSpeed;          // smoothed mouse speed in pixels per second
        public float lastHitTime = -9;

        CharacterController body;
        Transform leftArm, rightArm, held;
        GameObject openHand, fist, sprayFist;
        ParticleSystem mist;
        float yaw, pitch, fall, bob, sprayTick;
        float leftTimer = 9, rightTimer = 9, clapTimer = 9, pendingSide, pendingTime = -1;
        bool menu;

        static readonly Vector3 RestL = new Vector3(-0.34f, -0.34f, 0.58f), RestR = new Vector3(0.34f, -0.34f, 0.58f);
        const float SwingTime = 0.28f, ClapWindow = 0.09f;

        public static Player Create()
        {
            var go = new GameObject("Player");
            var p = go.AddComponent<Player>();
            p.body = go.AddComponent<CharacterController>();
            p.body.height = 1.7f;
            p.body.radius = 0.25f;
            p.body.center = new Vector3(0, 0.85f, 0);
            p.body.stepOffset = 0.25f;

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.55f, 0);
            p.cam = camGo.AddComponent<Camera>();
            p.cam.nearClipPlane = 0.03f;
            p.cam.fieldOfView = 70;
            p.cam.clearFlags = CameraClearFlags.SolidColor;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();

            p.leftArm = Models.Spawn("Arm Left", camGo.transform, RestL, 0, false).transform;
            p.rightArm = new GameObject("Right Hand").transform;
            p.rightArm.SetParent(camGo.transform, false);
            p.rightArm.localPosition = RestR;
            p.openHand = Models.Spawn("Arm Right", p.rightArm, Vector3.zero, 0, false);
            p.fist = Models.Spawn("Fist Right", p.rightArm, Vector3.zero, 0, false);
            p.sprayFist = Models.Spawn("Fist Spray", p.rightArm, Vector3.zero, 0, false);
            p.mist = Fx.Mist(camGo.transform);
            return p;
        }

        public void MenuView()
        {
            menu = true;
            body.enabled = false;
            transform.SetPositionAndRotation(Game.I.world.PlayerStart, Quaternion.identity);
            cam.transform.localRotation = Quaternion.Euler(8, 0, 0);
            Equip(Weapon.Hands);
            ShowArms(false);
        }

        public void Spawn(Vector3 at)
        {
            menu = false;
            body.enabled = false;
            transform.position = at;
            yaw = pitch = 0;
            transform.rotation = Quaternion.identity;
            cam.transform.localRotation = Quaternion.identity;
            body.enabled = true;
            fall = 0;
            pendingTime = -1;
            ShowArms(true);
            Equip(Weapon.Hands);
        }

        public void ShowArms(bool on)
        {
            leftArm.gameObject.SetActive(on);
            rightArm.gameObject.SetActive(on);
        }

        public void LookAt(Vector3 point)
        {
            var dir = point - cam.transform.position;
            yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1, 1)) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        public void Teleport(Vector3 at)
        {
            body.enabled = false;
            transform.position = at;
            body.enabled = true;
        }

        public bool Equip(Weapon w)
        {
            if (!Progress.Owns(w))
            {
                Game.Notify($"You do not own the {Balance.I.Gun(w).name}. Buy it at the shop.", Color.white);
                return false;
            }
            weapon = w;
            if (held != null) Destroy(held.gameObject);
            held = null;
            openHand.SetActive(w == Weapon.Hands);
            sprayFist.SetActive(w == Weapon.Spray);
            fist.SetActive(w != Weapon.Hands && w != Weapon.Spray);
            if (w != Weapon.Hands)
            {
                // The item sits in the middle of the closed fingers (see arm() in make_assets.py).
                float ring = w == Weapon.Spray ? 0.047f : 0.031f;
                held = Models.Spawn(w.ToString(), rightArm, new Vector3(-ring * 0.72f, 0, 0.05f), 0, false, w == Weapon.Spray ? 0.72f : 1f).transform;
                // Handles leave the fist on the thumb side, leaning forward.
                if (w != Weapon.Spray) held.localRotation = Quaternion.Euler(-48, -10, 0) * held.localRotation;
            }
            return true;
        }

        void Update()
        {
            if (menu || Game.State != GameState.Playing && Game.State != GameState.Watch) { prompt = ""; Animate(); return; }
            if (Game.State == GameState.Playing)
            {
                Look();
                Move();
                Keys();
                Mouse();
                Interact();
            }
            Animate();
        }

        void Look()
        {
            var s = SaveSystem.Data.settings;
            float mx = Input.GetAxisRaw("Mouse X"), my = Input.GetAxisRaw("Mouse Y");
            yaw += mx * 2.2f * s.sensitivity;
            pitch = Mathf.Clamp(pitch - my * 2.2f * s.sensitivity, -85, 85);

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            float pixels = new Vector2(mx, my).magnitude * 20f; // axis units are roughly 0.05 per pixel
            swingSpeed = Mathf.Lerp(swingSpeed, pixels / dt, 1 - Mathf.Exp(-18 * dt));

            // Disease sway, scaled by the comfort setting.
            float sway = new[] { 0f, 0.4f, 1.3f, 2.6f }[Health.Level] * s.effects;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cam.transform.localRotation = Quaternion.Euler(pitch + Mathf.Sin(Time.time * 1.3f) * sway, Mathf.Sin(Time.time * 0.7f) * sway, Mathf.Sin(Time.time * 0.9f) * sway * 1.5f);
        }

        void Move()
        {
            var s = SaveSystem.Data.settings;
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
            input = Vector3.ClampMagnitude(input, 1);
            float speed = Balance.I.walkSpeed * s.speed * Health.SpeedFactor * (Input.GetKey(KeyCode.LeftShift) ? Balance.I.sprintMultiplier : 1);
            if (body.isGrounded)
            {
                if (fall <= 0) fall = -1f; // keep an upward impulse set this frame
                if (Input.GetKeyDown(KeyCode.Space)) Jump();
            }
            else if ((body.collisionFlags & CollisionFlags.Above) != 0 && fall > 0) fall = 0;
            fall -= Balance.I.gravity * Time.deltaTime;
            body.Move((transform.TransformDirection(input) * speed + Vector3.up * fall) * Time.deltaTime);

            if (s.headBob && input.sqrMagnitude > 0.1f && body.isGrounded) bob += Time.deltaTime * speed * 2.8f;
            else bob = 0;
            cam.transform.localPosition = new Vector3(0, 1.55f + Mathf.Sin(bob) * 0.025f, 0);
        }

        public void Jump() => fall = Balance.I.jumpSpeed;

        // Used by the automated test, which has no keyboard.
        public void Step() => Move();

        void Keys()
        {
            for (int i = 0; i < 5; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Equip((Weapon)i);
            if (Input.GetKeyDown(KeyCode.Q)) Health.TakeMedicine();
            if (Input.GetKeyDown(KeyCode.V)) Health.TakeVitamin();
            if (Input.GetKeyDown(KeyCode.R)) Progress.Refill(weapon);
            if (Input.GetKeyDown(KeyCode.G) && weapon != Weapon.Hands) Equip(Weapon.Hands);
            if (Input.GetKeyDown(KeyCode.F) && weapon == Weapon.Hands) Clap();
        }

        void Mouse()
        {
            if (weapon == Weapon.Spray)
            {
                if (Input.GetMouseButton(0)) Spray();
                return;
            }
            bool left = Input.GetMouseButtonDown(0), right = Input.GetMouseButtonDown(1);
            if (weapon != Weapon.Hands)
            {
                if (left || right) Swing(1);
                return;
            }

            // Bare hands: wait a moment so that pressing both buttons becomes a clap instead of two slaps.
            if (left && right) { pendingTime = -1; Clap(); return; }
            if (left || right)
            {
                float side = left ? -1 : 1;
                if (pendingTime >= 0 && pendingSide != side) { pendingTime = -1; Clap(); return; }
                pendingSide = side;
                pendingTime = Time.time;
            }
            if (pendingTime >= 0 && Time.time - pendingTime >= ClapWindow)
            {
                pendingTime = -1;
                Swing(pendingSide);
            }
        }

        public bool Swing(float side)
        {
            var def = Balance.I.Gun(weapon);
            float cooldown = def.cooldown / Progress.Bonus(Skill.SwingSpeed, .08f);
            if ((side < 0 ? leftTimer : rightTimer) < cooldown) return false;
            if (weapon == Weapon.Racket && SaveSystem.Data.racketCharge <= 0)
            {
                Game.Notify("Racket battery empty. Press R to recharge.", Color.white);
                Sound.Play("deny");
                rightTimer = 0;
                return false;
            }
            if (side < 0) leftTimer = 0; else rightTimer = 0;
            Sound.Play("whoosh");
            if (weapon == Weapon.Racket) SaveSystem.Data.racketCharge--;

            // A fast mouse flick during the click is a critical hit.
            bool crit = swingSpeed >= Balance.I.critSwingSpeed || Random.value < Balance.I.critBaseChance + Progress.Rank(Skill.CritChance) * .05f;
            float strength = Mathf.Clamp(swingSpeed / Balance.I.critSwingSpeed, 0, 1) * 0.3f;
            float damage = def.damage * Progress.Bonus(Skill.Damage, .12f) * (1 + strength) * (crit ? 2 : 1);

            var eye = cam.transform.position;
            var aim = (cam.transform.forward + cam.transform.right * side * 0.04f).normalized;
            bool hit = false;
            foreach (var e in Enemy.All.ToArray())
            {
                if (!InReach(e.transform.position, eye, aim, def.range, def.radius + e.Def.size * 0.5f) || Blocked(eye, e.transform.position)) continue;
                e.Hurt(damage, crit, false, weapon);
                hit = true;
                if (weapon == Weapon.Racket) Fx.Burst(e.transform.position, new Color(.4f, .9f, 1f), 14, 0.025f);
                if (weapon == Weapon.Hands) break; // one palm, one insect
            }
            foreach (var n in Nest.All.ToArray())
            {
                if (!InReach(n.Centre, eye, aim, def.range + 0.2f, def.radius + 0.35f)) continue;
                n.Hurt(damage);
                hit = true;
                break;
            }
            if (weapon == Weapon.Net)
                foreach (var w in WaterSource.All)
                    if (w.TryScoop(new Ray(eye, aim), def.range)) { hit = true; break; }

            if (hit)
            {
                lastHitTime = Time.time;
                if (weapon == Weapon.Racket) Sound.Play("zap");
                else if (weapon != Weapon.Net) Sound.Play(crit ? "crit" : "slap");
            }
            else
            {
                foreach (var e in Enemy.All) e.Dodge(eye + aim * 1.2f);
            }
            return hit;
        }

        public bool Clap()
        {
            if (clapTimer < 0.8f || weapon != Weapon.Hands) return false;
            clapTimer = 0;
            leftTimer = rightTimer = 0;
            Sound.Play("clap");
            var zone = cam.transform.position + cam.transform.forward * 0.75f;
            float radius = 0.45f * Progress.Bonus(Skill.ClapRadius, .12f);
            float damage = Balance.I.Gun(Weapon.Hands).damage * 2.5f * Progress.Bonus(Skill.Damage, .12f);
            bool hit = false;
            foreach (var e in Enemy.All.ToArray())
            {
                // The clap zone is a short capsule in front of the face.
                var p = e.transform.position;
                float along = Mathf.Clamp(Vector3.Dot(p - zone, cam.transform.forward), -0.25f, 0.55f);
                if (Vector3.Distance(p, zone + cam.transform.forward * along) > radius + e.Def.size * 0.5f) continue;
                e.Hurt(damage, false, true, Weapon.Hands);
                hit = true;
            }
            foreach (var n in Nest.All.ToArray())
                if (Vector3.Distance(n.Centre, zone) < radius + 0.4f) { n.Hurt(damage); hit = true; }
            if (hit) { lastHitTime = Time.time; Fx.Burst(zone, new Color(1f, .95f, .6f), 16, 0.02f); }
            return hit;
        }

        public int Spray()
        {
            if (sprayTick > 0) return 0;
            var d = SaveSystem.Data;
            var def = Balance.I.Gun(Weapon.Spray);
            if (d.sprayCharge <= 0)
            {
                sprayTick = 0.6f;
                Game.Notify("Spray can is empty. Press R to refill.", Color.white);
                Sound.Play("deny");
                return 0;
            }
            sprayTick = def.cooldown;
            d.sprayCharge--;
            rightTimer = SwingTime;
            Sound.Play("spray", 0.7f);
            mist.Emit(9);
            var eye = cam.transform.position;
            float damage = def.damage * Progress.Bonus(Skill.Damage, .12f);
            int hits = 0;
            foreach (var e in Enemy.All.ToArray())
            {
                var to = e.transform.position - eye;
                if (to.magnitude > def.range || Vector3.Angle(cam.transform.forward, to) > 24 || Blocked(eye, e.transform.position)) continue;
                e.Hurt(damage, false, false, Weapon.Spray);
                hits++;
            }
            foreach (var n in Nest.All.ToArray())
                if ((n.Centre - eye).magnitude < def.range && Vector3.Angle(cam.transform.forward, n.Centre - eye) < 24) n.Hurt(damage);
            return hits;
        }

        static bool InReach(Vector3 target, Vector3 eye, Vector3 aim, float range, float radius)
        {
            float along = Vector3.Dot(target - eye, aim);
            if (along < 0 || along > range) return false;
            return Vector3.Distance(target, eye + aim * along) <= radius;
        }

        static bool Blocked(Vector3 from, Vector3 to)
            => Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<Player>() == null
               && Vector3.Distance(hit.point, to) > 0.2f;

        void Interact()
        {
            prompt = "";
            var best = (Interactable)null;
            float bestAngle = 40;
            foreach (var i in Interactable.All)
            {
                var to = i.Focus - cam.transform.position;
                if (to.magnitude > i.reach) continue;
                if (Physics.Linecast(cam.transform.position, i.Focus, out var wall) && !wall.transform.IsChildOf(i.transform)) continue;
                float angle = Vector3.Angle(cam.transform.forward, to);
                if (angle < bestAngle) { bestAngle = angle; best = i; }
            }
            if (best == null) return;
            prompt = "[E]  " + best.Label;
            if (Input.GetKeyDown(KeyCode.E)) best.Use();
        }

        void Animate()
        {
            float dt = Time.deltaTime;
            leftTimer += dt;
            rightTimer += dt;
            clapTimer += dt;
            sprayTick -= dt;
            if (!leftArm.gameObject.activeSelf) return;

            float clap = clapTimer < 0.3f ? Mathf.Sin(clapTimer / 0.3f * Mathf.PI) : 0;
            Pose(leftArm, RestL, leftTimer, -1, clap);
            Pose(rightArm, RestR, rightTimer, 1, clap);

            if (Game.State == GameState.Watch) // raise the wrist to look at the watch
            {
                leftArm.localPosition = new Vector3(-0.16f, -0.12f, 0.34f);
                // forearm across the view, back of the wrist (model -X) towards the eyes
                leftArm.localRotation = Quaternion.LookRotation(new Vector3(1, 0.2f, 0.1f), Vector3.back) * Quaternion.Euler(0, 0, -90);
            }
        }

        void Pose(Transform arm, Vector3 rest, float timer, float side, float clap)
        {
            float s = timer < SwingTime && clapTimer > 0.3f ? Mathf.Sin(timer / SwingTime * Mathf.PI) : 0;
            if (weapon == Weapon.Spray && side > 0) s *= 0.2f;
            var idle = new Vector3(0, Mathf.Sin(Time.time * 2 + side) * 0.006f, 0);
            var pos = rest + idle + new Vector3(-side * 0.2f * s, 0.14f * s, 0.24f * s);
            pos = Vector3.Lerp(pos, new Vector3(side * 0.04f, -0.14f, 0.55f), clap);
            arm.localPosition = pos;
            // Resting hands show their backs; a hand holding something stays thumb up; a clap turns the palms inwards.
            float roll = side > 0 && weapon != Weapon.Hands ? 12 : 55;
            arm.localRotation = Quaternion.Euler(-18 * s, -side * (28 * s + 6) - side * 20 * clap, side * roll * (1 - clap));
        }

        public void SwingPose() { rightTimer = 0.12f; }
    }
}
