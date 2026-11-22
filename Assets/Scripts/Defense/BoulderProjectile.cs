using UnityEngine;

// Purely visual catapult boulder: flies on an arc, then a short dust puff. Damage is applied by SiegeEngine on the Host.
public sealed class BoulderProjectile : MonoBehaviour
{
    private static Material dustMaterial;
    private Vector3 from, to;
    private float duration, elapsed, arcHeight;
    private GameObject source;

    public static void Launch(Vector3 from, Vector3 to, float duration, GameObject source)
    {
        GameObject boulder = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(boulder.GetComponent<Collider>());
        boulder.name = "Boulder";
        boulder.transform.position = from;
        boulder.transform.localScale = Vector3.one * 0.75f;
        Renderer renderer = boulder.GetComponent<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", new Color(0.42f, 0.40f, 0.37f));
        block.SetColor("_Color", new Color(0.42f, 0.40f, 0.37f));
        renderer.SetPropertyBlock(block);
        BoulderProjectile projectile = boulder.AddComponent<BoulderProjectile>();
        projectile.from = from; projectile.to = to; projectile.duration = Mathf.Max(0.2f, duration);
        projectile.arcHeight = Mathf.Clamp(Vector3.Distance(from, to) * 0.35f, 3f, 10f);
        projectile.source = source;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        Vector3 position = Vector3.Lerp(from, to, t) + Vector3.up * (4f * arcHeight * t * (1f - t));
        transform.Rotate(new Vector3(360f, 120f, 0f) * Time.deltaTime, Space.Self);
        transform.position = position;
        if (t < 1f) return;
        GameAudio.Play(GameSound.MineStone, to, source);
        SpawnDust(to);
        Destroy(gameObject);
    }

    private static void SpawnDust(Vector3 at)
    {
        if (dustMaterial == null) dustMaterial = new Material(Shader.Find("Sprites/Default"));
        for (int i = 0; i < 6; i++)
        {
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(puff.GetComponent<Collider>());
            puff.GetComponent<Renderer>().sharedMaterial = dustMaterial;
            puff.transform.position = at + Vector3.up * 0.3f;
            puff.AddComponent<DustPuff>().Direction = Quaternion.Euler(0f, i * 60f + Random.Range(-20f, 20f), 0f) * new Vector3(1f, 0.6f, 0f);
        }
    }

    private sealed class DustPuff : MonoBehaviour
    {
        public Vector3 Direction;
        private float age;
        private MaterialPropertyBlock block;
        private Renderer view;

        private void Awake() { view = GetComponent<Renderer>(); block = new MaterialPropertyBlock(); }

        private void Update()
        {
            age += Time.deltaTime;
            float t = age / 0.7f;
            if (t >= 1f) { Destroy(gameObject); return; }
            transform.position += Direction * (3f * (1f - t) * Time.deltaTime);
            transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.6f, t);
            block.SetColor("_Color", new Color(0.55f, 0.48f, 0.38f, 0.7f * (1f - t)));
            view.SetPropertyBlock(block);
        }
    }
}
