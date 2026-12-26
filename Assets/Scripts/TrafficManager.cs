using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class TrafficManager : MonoBehaviour
    {
        public ApexCarController player;
        public int poolSize = 12;
        public float[] lanes = { -5.8f, -2f, 2f, 5.8f };

        public RaceMode activeMode = RaceMode.Endless;
        public int combo = 1;
        public int nearMissCount = 0;
        public float score = 0f;
        public int runCash = 0;

        // Time Attack (10 checkpoints)
        public int checkpointsCleared = 0;
        public float timeLeft = 22f;
        private GameObject checkpointArch;
        private float nextCheckpointZ = 550f;

        // Heat Chase (Police AI)
        public int heatLevel = 1;
        public float bustMeter = 0f;
        public float escapeMeter = 0f;
        public bool wasBusted = false;
        public bool wonTimeAttack = false;
        private GameObject policeRoot;
        private Light sirenRed;
        private Light sirenBlue;
        private float policeSpeedMs;
        private float sirenTimer;

        public string lastBanner = "";
        public float bannerTimer = 0f;
        public bool runFinished = false;

        public class TrafficCar
        {
            public GameObject root;
            public float speedMs;
            public float halfLen;
            public bool oncoming;
            public bool passed;
        }

        public readonly List<TrafficCar> pool = new List<TrafficCar>();
        private float comboTimer;
        private float wrongWayAccum;

        private readonly string[] trafficPaths =
        {
            "Models/cars/city_sedan",
            "Models/cars/city_hatch",
            "Models/cars/city_coupe",
            "Models/cars/city_muscle",
            "Models/cars/city_suv",
            "Models/cars/city_pickup",
            "Models/cars/city_van",
            "Models/cars/city_bus"
        };

        public void InitTraffic()
        {
            var prefabs = new List<GameObject>();
            var isBusList = new List<bool>();
            foreach (string tp in trafficPaths)
            {
                var p = Resources.Load<GameObject>(tp);
                if (p != null) { prefabs.Add(p); isBusList.Add(tp.Contains("bus")); }
            }

            Material tailMat = ModelUtils.MakeEmissiveMaterial(Color.red, new Color(1f, 0.08f, 0.04f) * 3.4f);
            Material headMat = ModelUtils.MakeEmissiveMaterial(Color.white, new Color(1f, 0.96f, 0.85f) * 4.2f);

            for (int i = 0; i < poolSize; i++)
            {
                GameObject root = new GameObject("TrafficCar_" + i);
                bool isBus = false;

                if (prefabs.Count > 0)
                {
                    int pick = i % prefabs.Count;
                    isBus = isBusList[pick];
                    GameObject model = Instantiate(prefabs[pick], root.transform);
                    foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    ModelUtils.EnsureVisibleMaterials(model);
                    ModelUtils.NormalizeModel(model, isBus ? 7.4f : 4.4f, false, 0f);
                }

                float zEnd = isBus ? 3.72f : 2.22f;
                var tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tail.GetComponent<Collider>());
                tail.transform.SetParent(root.transform, false);
                tail.transform.localScale = new Vector3(1.6f, 0.14f, 0.06f);
                tail.transform.localPosition = new Vector3(0f, 0.72f, -zEnd);
                tail.GetComponent<Renderer>().sharedMaterial = tailMat;

                var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(head.GetComponent<Collider>());
                head.transform.SetParent(root.transform, false);
                head.transform.localScale = new Vector3(1.6f, 0.16f, 0.06f);
                head.transform.localPosition = new Vector3(0f, 0.68f, zEnd);
                head.GetComponent<Renderer>().sharedMaterial = headMat;

                pool.Add(new TrafficCar { root = root, halfLen = isBus ? 3.8f : 2.25f });
            }

            // Build Glowing Checkpoint Arch for Time Attack
            checkpointArch = new GameObject("CheckpointArch");
            Material cpMat = ModelUtils.MakeEmissiveMaterial(new Color(0.84f, 1f, 0.25f), new Color(0.84f, 1f, 0.25f) * 3.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(checkpointArch.transform, false);
                p.transform.localScale = new Vector3(0.6f, 9f, 0.6f);
                p.transform.localPosition = new Vector3(s * 8.2f, 4.5f, 0f);
                p.GetComponent<Renderer>().sharedMaterial = cpMat;
            }
            var topBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(topBar.GetComponent<Collider>());
            topBar.transform.SetParent(checkpointArch.transform, false);
            topBar.transform.localScale = new Vector3(17f, 0.9f, 0.6f);
            topBar.transform.localPosition = new Vector3(0f, 8.8f, 0f);
            topBar.GetComponent<Renderer>().sharedMaterial = cpMat;

            // Build Real 3D Police Interceptor for Heat Chase mode!
            policeRoot = new GameObject("PoliceInterceptor");
            var copPrefab = Resources.Load<GameObject>("Models/cars/police_car");
            if (copPrefab != null)
            {
                var m = Instantiate(copPrefab, policeRoot.transform);
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Destroy(c);
                ModelUtils.EnsureVisibleMaterials(m);
                ModelUtils.NormalizeModel(m, 4.65f, false, 0f);
            }
            sirenRed = MakeSirenLight(policeRoot.transform, new Vector3(-0.45f, 1.8f, 0f), Color.red);
            sirenBlue = MakeSirenLight(policeRoot.transform, new Vector3(0.45f, 1.8f, 0f), new Color(0.15f, 0.45f, 1f));

            SetEntitiesVisible(false);
        }

        private Light MakeSirenLight(Transform parent, Vector3 pos, Color col)
        {
            var go = new GameObject("Siren");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 10f;
            l.color = col;
            l.intensity = 6f;
            return l;
        }

        public void SetEntitiesVisible(bool visible)
        {
            foreach (var tc in pool) tc.root.SetActive(visible);
            if (checkpointArch != null) checkpointArch.SetActive(visible && activeMode == RaceMode.TimeAttack);
            if (policeRoot != null) policeRoot.SetActive(visible && activeMode == RaceMode.HeatChase);
        }

        public void ResetForRun(RaceMode mode)
        {
            activeMode = mode;
            combo = 1;
            nearMissCount = 0;
            score = 0f;
            runCash = 0;
            checkpointsCleared = 0;
            timeLeft = 24f;
            nextCheckpointZ = 520f;
            heatLevel = 1;
            bustMeter = 0f;
            escapeMeter = 0f;
            wasBusted = false;
            wonTimeAttack = false;
            bannerTimer = 0f;
            lastBanner = "";
            wrongWayAccum = 0f;
            runFinished = false;

            SetEntitiesVisible(true);
            for (int i = 0; i < pool.Count; i++) Respawn(pool[i], 75f + i * 35f);

            if (checkpointArch != null)
                checkpointArch.transform.position = new Vector3(0f, 0f, nextCheckpointZ);
            if (policeRoot != null)
            {
                policeRoot.transform.position = new Vector3(-2f, 0.02f, -24f);
                policeSpeedMs = 35f;
            }
        }

        private void Respawn(TrafficCar tc, float zOffset)
        {
            int laneIdx = Random.Range(0, lanes.Length);
            float laneX = lanes[laneIdx];
            bool isOncoming = (activeMode == RaceMode.TwoWay) && (laneIdx < 2);
            float baseZ = player != null ? player.transform.position.z : 0f;

            tc.oncoming = isOncoming;
            tc.root.transform.position = new Vector3(laneX, 0.02f, baseZ + zOffset);
            tc.root.transform.rotation = isOncoming ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            tc.speedMs = isOncoming ? -Random.Range(24f, 36f) : Random.Range(22f, 38f);
            tc.passed = false;
        }

        private void Update()
        {
            if (player == null || !player.isRacing || player.isPaused || player.isCrashed || runFinished) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 pPos = player.transform.position;

            // Mode 2: Time Attack (10 Checkpoints!)
            if (activeMode == RaceMode.TimeAttack)
            {
                timeLeft -= dt;
                if (pPos.z >= nextCheckpointZ)
                {
                    checkpointsCleared++;
                    runCash += 350;
                    player.PlayChime(checkpointsCleared);
                    if (checkpointsCleared >= 10)
                    {
                        wonTimeAttack = true;
                        runCash += 2500;
                        runFinished = true;
                        SaveRunRewards();
                        return;
                    }
                    timeLeft += 14f;
                    nextCheckpointZ += 560f;
                    checkpointArch.transform.position = new Vector3(0f, 0f, nextCheckpointZ);
                    lastBanner = $"CHECKPOINT {checkpointsCleared}/10  +14s";
                    bannerTimer = 1.6f;
                }
                else if (timeLeft <= 0f)
                {
                    timeLeft = 0f;
                    runFinished = true;
                    SaveRunRewards();
                    return;
                }
            }

            // Mode 3: Heat Chase (Police AI)
            if (activeMode == RaceMode.HeatChase && policeRoot != null)
            {
                UpdatePoliceAI(dt, pPos);
                if (runFinished) return;
            }

            // Mode 1: Two-Way Wrong-Way Bonus
            if (activeMode == RaceMode.TwoWay && pPos.x < -0.2f && player.speedKmh > 120f)
            {
                wrongWayAccum += dt;
                if (wrongWayAccum >= 1.5f)
                {
                    wrongWayAccum = 0f;
                    runCash += 80;
                    score += 200f;
                    lastBanner = "WRONG WAY! +$80";
                    bannerTimer = 0.9f;
                }
            }

            score += player.speedKmh * dt * 0.28f * combo;
            if (comboTimer > 0f) { comboTimer -= dt; if (comboTimer <= 0f) combo = 1; }
            if (bannerTimer > 0f) bannerTimer -= dt;

            foreach (var tc in pool)
            {
                Vector3 pos = tc.root.transform.position;
                pos.z += tc.speedMs * dt;
                tc.root.transform.position = pos;

                float dz = pos.z - pPos.z;
                float dx = pos.x - pPos.x;
                float absDx = Mathf.Abs(dx);

                if (absDx < 1.82f && Mathf.Abs(dz) < (tc.halfLen + 2.1f))
                {
                    float pushDir = dx >= 0f ? -1f : 1f;
                    float relKmh = Mathf.Max(50f, Mathf.Abs(player.speedKmh - tc.speedMs * 3.6f));
                    player.ApplyImpact(pushDir, relKmh, false);
                    Respawn(tc, Random.Range(210f, 360f));
                    if (player.isCrashed) { runFinished = true; SaveRunRewards(); }
                    continue;
                }

                if (!tc.passed && dz < -(tc.halfLen + 1.5f))
                {
                    tc.passed = true;
                    if (absDx < 3.45f && player.speedKmh > 110f)
                    {
                        combo = Mathf.Min(12, combo + 1);
                        comboTimer = 4.2f;
                        nearMissCount++;
                        int mult = activeMode == RaceMode.TwoWay ? 2 : 1;
                        int reward = 95 * combo * mult;
                        runCash += reward;
                        player.nitro = Mathf.Min(100f, player.nitro + 18f);
                        player.PlayChime(combo);
                        lastBanner = tc.oncoming ? $"ONCOMING MISS x{combo}! +${reward}" : $"NEAR MISS x{combo}  +${reward}";
                        bannerTimer = 1.3f;
                    }
                }

                if (dz < -32f || dz > 450f) Respawn(tc, Random.Range(165f, 380f));
            }
        }

        private void UpdatePoliceAI(float dt, Vector3 pPos)
        {
            sirenTimer += dt * 9f;
            bool redOn = Mathf.Sin(sirenTimer) > 0f;
            if (sirenRed != null) sirenRed.intensity = redOn ? 9f : 0.2f;
            if (sirenBlue != null) sirenBlue.intensity = redOn ? 0.2f : 9f;

            heatLevel = Mathf.Clamp(1 + Mathf.FloorToInt(player.distanceMeters / 900f), 1, 5);
            runCash += Mathf.FloorToInt(dt * heatLevel * 12f);

            Vector3 cPos = policeRoot.transform.position;
            float targetZ = pPos.z - 2.5f;
            float desiredSpeed = (player.speedKmh / 3.6f) + Mathf.Clamp((targetZ - cPos.z) * 1.4f, -15f, 22f + heatLevel * 3f);
            policeSpeedMs = Mathf.Lerp(policeSpeedMs, Mathf.Clamp(desiredSpeed, 25f, 92f + heatLevel * 5f), dt * 3f);

            cPos.z += policeSpeedMs * dt;
            cPos.x = Mathf.Lerp(cPos.x, Mathf.Clamp(pPos.x, -6.5f, 6.5f), dt * (2.6f + heatLevel * 0.4f));
            policeRoot.transform.position = cPos;

            float dz = Mathf.Abs(cPos.z - pPos.z);
            float dx = Mathf.Abs(cPos.x - pPos.x);

            if (dx < 2.0f && dz < 4.4f)
            {
                if (player.isShockwave)
                {
                    cPos.z -= 45f;
                    policeRoot.transform.position = cPos;
                    runCash += 400;
                    lastBanner = "COP TAKEDOWN! +$400";
                    bannerTimer = 1.5f;
                    return;
                }
                player.ApplyImpact(pPos.x >= cPos.x ? 1f : -1f, 80f, true);
                bustMeter = Mathf.Min(100f, bustMeter + 28f * dt);
            }
            else if (dz < 14f && player.speedKmh < 125f)
            {
                bustMeter = Mathf.Min(100f, bustMeter + 24f * dt);
            }
            else
            {
                bustMeter = Mathf.Max(0f, bustMeter - 14f * dt);
            }

            if (pPos.z - cPos.z > 55f)
            {
                escapeMeter = Mathf.Min(100f, escapeMeter + 25f * dt);
                if (escapeMeter >= 100f)
                {
                    escapeMeter = 0f;
                    runCash += 600 * heatLevel;
                    lastBanner = $"ESCAPED HEAT {heatLevel}! +${600 * heatLevel}";
                    bannerTimer = 1.8f;
                    policeRoot.transform.position = new Vector3(pPos.x, 0.02f, pPos.z - 32f);
                }
            }
            else escapeMeter = Mathf.Max(0f, escapeMeter - 10f * dt);

            if (bustMeter >= 100f || player.isCrashed)
            {
                wasBusted = bustMeter >= 100f;
                runFinished = true;
                SaveRunRewards();
            }
        }

        public void SaveRunRewards()
        {
            int distBonus = Mathf.FloorToInt(player.distanceMeters * 0.08f);
            runCash += distBonus;
            SaveSystem.Cash += runCash;
            SaveSystem.SetBest(activeMode, Mathf.FloorToInt(score));
        }
    }
}
