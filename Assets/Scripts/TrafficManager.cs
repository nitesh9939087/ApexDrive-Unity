using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class TrafficManager : MonoBehaviour
    {
        public ApexCarController player;
        public int poolSize = 11;
        public float[] lanes = { -5.8f, -2f, 2f, 5.8f };

        public int combo = 1;
        public float score;
        public int cash;
        public string lastBanner = "";
        public float bannerTimer;

        public class TrafficCar
        {
            public GameObject root;
            public Rigidbody rb;
            public float speedMs;
            public bool passed;
        }

        public readonly List<TrafficCar> pool = new List<TrafficCar>();
        private float comboTimer;

        public void InitTraffic()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color[] colors =
            {
                new Color(0.88f, 0.18f, 0.16f),
                new Color(0.14f, 0.54f, 0.95f),
                new Color(0.92f, 0.93f, 0.96f),
                new Color(0.98f, 0.72f, 0.14f),
                new Color(0.18f, 0.80f, 0.56f)
            };

            Material tailMat = new Material(lit);
            tailMat.color = Color.red;
            tailMat.EnableKeyword("_EMISSION");
            tailMat.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.04f) * 3.2f);

            for (int i = 0; i < poolSize; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "TrafficCar_" + i;
                go.tag = "Traffic";
                go.transform.localScale = new Vector3(1.92f, 1.38f, 4.35f);

                var mat = new Material(lit);
                mat.color = colors[i % colors.Length];
                mat.SetFloat("_Metallic", 0.55f);
                mat.SetFloat("_Smoothness", 0.82f);
                go.GetComponent<Renderer>().sharedMaterial = mat;

                // Glowing rear brake strip
                var tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tail.GetComponent<Collider>());
                tail.transform.SetParent(go.transform, false);
                tail.transform.localScale = new Vector3(0.88f, 0.14f, 0.04f);
                tail.transform.localPosition = new Vector3(0f, 0.08f, -0.51f);
                tail.GetComponent<Renderer>().sharedMaterial = tailMat;

                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 1500f;
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

                var tc = new TrafficCar { root = go, rb = rb };
                Respawn(tc, 50f + i * 31f);
                pool.Add(tc);
            }
        }

        private void Respawn(TrafficCar tc, float zOffset)
        {
            float laneX = lanes[Random.Range(0, lanes.Length)];
            float baseZ = player != null ? player.transform.position.z : 0f;
            tc.root.transform.position = new Vector3(laneX, 0.78f, baseZ + zOffset);
            tc.root.transform.rotation = Quaternion.identity;
            tc.rb.linearVelocity = Vector3.zero;
            tc.rb.angularVelocity = Vector3.zero;
            tc.speedMs = Random.Range(22f, 38f);
            tc.passed = false;
        }

        private void Update()
        {
            if (player == null || player.isCrashed) return;

            score += player.speedKmh * Time.deltaTime * 0.25f * combo;
            if (comboTimer > 0f)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f) combo = 1;
            }
            if (bannerTimer > 0f) bannerTimer -= Time.deltaTime;

            Vector3 pPos = player.transform.position;

            foreach (var tc in pool)
            {
                tc.rb.linearVelocity = new Vector3(tc.rb.linearVelocity.x * 0.92f, tc.rb.linearVelocity.y, tc.speedMs);
                float dz = tc.root.transform.position.z - pPos.z;
                float dx = Mathf.Abs(tc.root.transform.position.x - pPos.x);

                if (!tc.passed && dz < -3.4f)
                {
                    tc.passed = true;
                    if (dx < 3.45f && player.speedKmh > 105f)
                    {
                        combo = Mathf.Min(12, combo + 1);
                        comboTimer = 4.2f;
                        int reward = 85 * combo;
                        cash += reward;
                        player.nitro = Mathf.Min(100f, player.nitro + 16f);
                        player.PlayNearMissSfx(combo);
                        lastBanner = $"NEAR MISS x{combo}  +${reward}";
                        bannerTimer = 1.4f;
                    }
                }

                if (dz < -35f || dz > 430f)
                {
                    Respawn(tc, Random.Range(145f, 360f));
                }
            }
        }
    }
}
