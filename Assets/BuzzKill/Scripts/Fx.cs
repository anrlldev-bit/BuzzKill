using UnityEngine;

namespace BuzzKill
{
    public static class Fx
    {
        public static void Burst(Vector3 at, Color colour, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(g.GetComponent<Collider>());
                g.transform.position = at;
                g.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.4f);
                g.GetComponent<Renderer>().sharedMaterial = World.Mat(colour, true);
                var d = g.AddComponent<Debris>();
                d.velocity = Random.insideUnitSphere * 1.6f + Vector3.up * 0.6f;
            }
        }

        static TextMesh Label(Vector3 at, string text, Color colour, float size)
        {
            var g = new GameObject("Label");
            g.transform.position = at;
            var t = g.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.font = font;
            g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            t.text = text;
            t.color = colour;
            t.anchor = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            t.fontSize = 64;
            t.characterSize = size;
            return t;
        }

        public static void Text(Vector3 at, string text, Color colour, float scale)
        {
            var t = Label(at, text, colour, 0.0065f * scale);
            t.gameObject.AddComponent<FloatingText>();
        }

        public static void Sign(Transform parent, Vector3 at, string text)
        {
            var t = Label(at, text, new Color(1f, .9f, .35f), 0.022f);
            t.transform.SetParent(parent, true);
            t.gameObject.AddComponent<Billboard>();
        }

        public static ParticleSystem Mist(Transform camera)
        {
            var g = new GameObject("Mist");
            g.transform.SetParent(camera, false);
            g.transform.localPosition = new Vector3(0.24f, -0.16f, 0.8f);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = 4.5f;
            main.startSize = 0.05f;
            main.startColor = new Color(.8f, 1f, .85f, 0.8f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20;
            shape.radius = 0.02f;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 2.5f));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(cube);
            r.sharedMaterial = World.Mat(new Color(.75f, 1f, .8f), true);
            main.startSize = 0.018f;
            return ps;
        }
    }

    public class Debris : MonoBehaviour
    {
        public Vector3 velocity;
        float life = 0.6f;
        void Update()
        {
            velocity += Vector3.down * 4 * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(360 * Time.deltaTime, 200 * Time.deltaTime, 0);
            transform.localScale *= 1 - Time.deltaTime * 1.5f;
            if ((life -= Time.deltaTime) <= 0) Destroy(gameObject);
        }
    }

    public class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var eye = Game.I.player.cam.transform.position;
            transform.rotation = Quaternion.LookRotation(transform.position - eye);
            GetComponent<Renderer>().enabled = !Physics.Linecast(eye, transform.position);
        }
    }

    public class FloatingText : MonoBehaviour
    {
        float life = 1.1f;
        void LateUpdate()
        {
            transform.position += Vector3.up * 0.28f * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(transform.position - Game.I.player.cam.transform.position);
            if ((life -= Time.deltaTime) <= 0) Destroy(gameObject);
        }
    }
}
