using UnityEngine;

namespace ShatterPulse
{
    public enum ObstacleKind
    {
        CrystalBonus,    // Cyan glowing pyramid: +3 Orbs + streak!
        GlassBarrier,    // Shatterable wall/door blocking your path
        SlowMoCrystal,   // Gold octahedron: 5s Matrix Slow-Mo!
        RapidFireCrystal // Magenta octahedron: 5s Infinite Rapid Fire!
    }

    public class ShatterableObstacle : MonoBehaviour
    {
        public ObstacleKind kind = ObstacleKind.GlassBarrier;
        public Color shardColor = new Color(0.2f, 0.9f, 1f);
        public int shardCount = 12;
        public bool isShattered;
        public float rotateSpeed;
        public float slideAmp;
        public float slideSpeed;
        private Vector3 startPos;

        private void Start()
        {
            startPos = transform.localPosition;
        }

        private void Update()
        {
            if (isShattered) return;
            if (Mathf.Abs(rotateSpeed) > 0.01f)
                transform.Rotate(0f, 0f, rotateSpeed * Time.deltaTime, Space.Self);
            if (slideAmp > 0.01f)
            {
                Vector3 p = startPos;
                p.x += Mathf.Sin(Time.time * slideSpeed) * slideAmp;
                transform.localPosition = p;
            }
        }

        public void Shatter(Vector3 hitPoint, Vector3 impactVelocity)
        {
            if (isShattered) return;
            isShattered = true;

            // Spawn real 3D Physics Glass Shards tumbling with gravity & bounce!
            Material shardMat = CrystalMaterials.MakeGlow(shardColor, shardColor * 2.2f, 0.45f, 0.95f);
            Mesh mesh = CrystalMaterials.GetShardMesh();
            Bounds b = GetComponent<Renderer>() != null ? GetComponent<Renderer>().bounds : new Bounds(transform.position, Vector3.one);

            for (int i = 0; i < shardCount; i++)
            {
                GameObject sh = new GameObject("Shard");
                Vector3 offset = new Vector3(
                    Random.Range(-b.extents.x, b.extents.x),
                    Random.Range(-b.extents.y, b.extents.y),
                    Random.Range(-b.extents.z, b.extents.z));
                sh.transform.position = b.center + offset;
                sh.transform.rotation = Random.rotation;
                float sc = Random.Range(0.45f, 1.15f);
                sh.transform.localScale = new Vector3(sc, sc * Random.Range(0.8f, 1.5f), sc * 0.4f);

                sh.AddComponent<MeshFilter>().sharedMesh = mesh;
                sh.AddComponent<MeshRenderer>().sharedMaterial = shardMat;

                var col = sh.AddComponent<BoxCollider>();
                col.size = new Vector3(0.4f, 0.5f, 0.25f);

                var rb = sh.AddComponent<Rigidbody>();
                rb.mass = 0.25f;
                rb.linearVelocity = impactVelocity * Random.Range(0.25f, 0.55f) + Random.insideUnitSphere * 6.5f + Vector3.up * Random.Range(1.5f, 5.5f);
                rb.angularVelocity = Random.insideUnitSphere * 14f;
                Destroy(sh, 2.4f);
            }

            if (ShatterGameManager.Instance != null)
                ShatterGameManager.Instance.OnObstacleShattered(this, hitPoint);

            Destroy(gameObject);
        }
    }

    public class ChromeOrb : MonoBehaviour
    {
        public float lifeTime = 2.6f;

        private void Update()
        {
            lifeTime -= Time.deltaTime;
            if (lifeTime <= 0f) Destroy(gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            var obs = collision.gameObject.GetComponent<ShatterableObstacle>();
            if (obs == null) obs = collision.gameObject.GetComponentInParent<ShatterableObstacle>();
            if (obs != null && !obs.isShattered)
            {
                Vector3 hitPt = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
                Rigidbody rb = GetComponent<Rigidbody>();
                obs.Shatter(hitPt, rb != null ? rb.linearVelocity : Vector3.forward * 30f);
            }
        }
    }
}
