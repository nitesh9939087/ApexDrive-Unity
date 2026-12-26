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
        public float comboTimer = 0f;
        public int nearMissCount = 0;
        public float score = 0f;
        public int runCash = 0;

        public int checkpointsCleared = 0;
        public float timeLeft = 22f;
        private float nextCheckpointZ = 340f;
        private GameObject checkpointGate;

        public int heatLevel = 1;
        public float bustMeter = 0f;
        public float escapeMeter = 0f;
        public bool wasBusted = false;
        public bool wonTimeAttack = false;
        private GameObject policeCar;
        private Light policeLightR;
        private Light policeLightB;
        private float policeSpeedMs;

        public string lastBanner = "";
        public Color bannerColor = new Color(0.84f, 1f, 0.26f);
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
        private readonly List<GameObject> trafficPrefabs = new List<GameObject>();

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
            foreach (string tp in trafficPaths)
            {
                var p = Resources.Load<GameObject>(tp);
                if (p != null) trafficPrefabs.Add(p);
            }

            Material tailMat = ModelUtils.MakeEmissiveMaterial(Color.red, new Color(1f, 0.08f, 0.04f) * 3.4f);
            Material headMat = ModelUtils.MakeEmissiveMaterial(Color.white, new Color(1f, 0.96f, 0.85f) * 4.2f);

            for (int i = 0; i < poolSize; i++)
            {
                GameObject holder = new GameObject("Traffic_" + i);
                holder.transform.parent = transform;

                float targetLen = 4.4f;
                if (trafficPrefabs.Count > 0)
                {
                    int idx = i % trafficPrefabs.Count;
                    if (idx == trafficPrefabs.Count - 1) targetLen = 7.4f;
                    else if (idx == trafficPrefabs.Count - 2) targetLen = 5.1f;

                    GameObject model = Instantiate(trafficPrefabs[idx], holder.transform);
                    foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    ModelUtils.EnsureVisibleMaterials(model);
                    ModelUtils.NormalizeModel(model, targetLen, false, 0f);
                }

                GameObject tl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tl.GetComponent<Collider>());
                tl.transform.SetParent(holder.transform, false);
                tl.transform.localScale = new Vector3(1.45f, 0.16f, 0.12f);
                tl.transform.localPosition = new Vector3(0f, 0.62f, -targetLen * 0.49f);
                tl.GetComponent<Renderer>().sharedMaterial = tailMat;

                GameObject hl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(hl.GetComponent<Collider>());
                hl.transform.SetParent(holder.transform, false);
                hl.transform.localScale = new Vector3(1.45f, 0.16f, 0.12f);
                hl.transform.localPosition = new Vector3(0f, 0.62f, targetLen * 0.49f);
                hl.GetComponent<Renderer>().sharedMaterial = headMat;

                pool.Add(new TrafficCar { root = holder, halfLen = targetLen * 0.5f });
            }

            checkpointGate = new GameObject("CheckpointGate");
            checkpointGate.transform.parent = transform;
            Material cpMat = ModelUtils.MakeEmissiveMaterial(new Color(0.84f, 1f, 0.25f), new Color(0.84f, 1f, 0.25f) * 3.8f);
            for (int s = -1; s <= 1; s += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(checkpointGate.transform, false);
                p.transform.localScale = new Vector3(0.55f, 7.5f, 0.55f);
                p.transform.localPosition = new Vector3(s * 8.2f, 3.75f, 0f);
                p.GetComponent<Renderer>().sharedMaterial = cpMat;
            }
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(checkpointGate.transform, false);
            bar.transform.localScale = new Vector3(17f, 0.7f, 0.5f);
            bar.transform.localPosition = new Vector3(0f, 7.2f, 0f);
            bar.GetComponent<Renderer>().sharedMaterial = cpMat;
            checkpointGate.SetActive(false);

            policeCar = new GameObject("PolicePursuit");
            policeCar.transform.parent = transform;
            var copPrefab = Resources.Load<GameObject>("Models/cars/police_car");
            if (copPrefab != null)
            {
                var m = Instantiate(copPrefab, policeCar.transform);
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Destroy(c);
                ModelUtils.EnsureVisibleMaterials(m);
                ModelUtils.NormalizeModel(m, 4.65f, false, 0f);
            }
            var rBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(rBar.GetComponent<Collider>());
            rBar.transform.SetParent(policeCar.transform, false);
            rBar.transform.localScale = new Vector3(0.55f, 0.16f, 0.25f);
            rBar.transform.localPosition = new Vector3(-0.35f, 1.58f, 0.1f);
            rBar.GetComponent<Renderer>().sharedMaterial = ModelUtils.MakeEmissiveMaterial(Color.red, Color.red * 7f);

            var bBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bBar.GetComponent<Collider>());
            bBar.transform.SetParent(policeCar.transform, false);
            bBar.transform.localScale = new Vector3(0.55f, 0.16f, 0.25f);
            bBar.transform.localPosition = new Vector3(0.35f, 1.58f, 0.1f);
            bBar.GetComponent<Renderer>().sharedMaterial = ModelUtils.MakeEmissiveMaterial(Color.blue, new Color(0.1f, 0.45f, 1f) * 7f);

            var lrObj = new GameObject("CopRedLight");
            lrObj.transform.SetParent(policeCar.transform, false);
            lrObj.transform.localPosition = new Vector3(-0.4f, 2.0f, 0.1f);
            policeLightR = lrObj.AddComponent<Light>();
            policeLightR.color = Color.red;
            policeLightR.range = 15f;
            policeLightR.intensity = 6.5f;

            var lbObj = new GameObject("CopBlueLight");
            lbObj.transform.SetParent(policeCar.transform, false);
            lbObj.transform.localPosition = new Vector3(0.4f, 2.0f, 0.1f);
            policeLightB = lbObj.AddComponent<Light>();
            policeLightB.color = new Color(0.15f, 0.55f, 1f);
            policeLightB.range = 15f;
            policeLightB.intensity = 6.5f;
            policeCar.SetActive(false);
        }

        public void ShowBanner(string text, Color col)
        {
            lastBanner = text;
            bannerColor = col;
            bannerTimer = 1.5f;
        }

        public void SetEntitiesVisible(bool visible)
        {
            foreach (var tc in pool) if (tc.root != null) tc.root.SetActive(visible);
            if (!visible)
            {
                if (checkpointGate != null) checkpointGate.SetActive(false);
                if (policeCar != null) policeCar.SetActive(false);
            }
        }

        public void ResetForRun(RaceMode mode)
        {
            activeMode = mode;
            combo = 1;
            comboTimer = 0f;
            nearMissCount = 0;
            score = 0f;
            runCash = 0;
            checkpointsCleared = 0;
            timeLeft = 22f;
            nextCheckpointZ = 340f;
            heatLevel = 1;
            bustMeter = 0f;
            escapeMeter = 0f;
            wasBusted = false;
            wonTimeAttack = false;
            runFinished = false;
            lastBanner = "";
            bannerTimer = 0f;

            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].root.SetActive(true);
                Respawn(pool[i], 55f + i * 32f);
            }

            if (checkpointGate != null)
            {
                checkpointGate.SetActive(mode == RaceMode.TimeAttack);
                checkpointGate.transform.position = new Vector3(0f, 0f, nextCheckpointZ);
            }

            if (policeCar != null)
            {
                policeCar.SetActive(mode == RaceMode.HeatChase);
                policeCar.transform.position = new Vector3(2f, 0f, -22f);
                policeSpeedMs = 42f;
            }
        }

        private void Respawn(TrafficCar tc, float zOffset)
        {
            int laneIdx = Random.Range(0, lanes.Length);
            bool isOncoming = (activeMode == RaceMode.TwoWay) && (laneIdx < 2);
            tc.oncoming = isOncoming;
            tc.passed = false;
            tc.speedMs = isOncoming ? Random.Range(24f, 38f) : Random.Range(18f, 34f);

            float pz = player != null ? player.transform.position.z : 0f;
            tc.root.transform.position = new Vector3(lanes[laneIdx], 0f, pz + zOffset);
            tc.root.transform.rotation = Quaternion.Euler(0f, isOncoming ? 180f : 0f, 0f);
        }

        private void Update()
        {
            if (player == null || !player.isRacing || player.isPaused || runFinished) return;

            float dt = Time.deltaTime;
            if (bannerTimer > 0f) bannerTimer -= dt;
            if (comboTimer > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) combo = 1;
            }

            if (player.isCrashed)
            {
                runFinished = true;
                SaveRunRewards();
                return;
            }

            float modeMult = activeMode == RaceMode.TwoWay ? 2f : 1f;
            score += (player.speedKmh * 0.24f * combo * modeMult) * dt;
            if (player.isDrifting) score += 26f * player.driftBonusMult * dt;

            Vector3 pPos = player.transform.position;

            if (activeMode == RaceMode.TimeAttack)
            {
                timeLeft -= dt;
                if (pPos.z >= nextCheckpointZ)
                {
                    checkpointsCleared++;
                    timeLeft += 12f;
                    runCash += 400;
                    player.PlayChime(checkpointsCleared + 2);
                    ShowBanner("CHECKPOINT " + checkpointsCleared + "/10  +12s", new Color(0.84f, 1f, 0.25f));
                    if (checkpointsCleared >= 10)
                    {
                        wonTimeAttack = true;
                        runFinished = true;
                        runCash += 3000;
                        SaveRunRewards();
                        return;
                    }
                    nextCheckpointZ += 360f;
                    if (checkpointGate != null) checkpointGate.transform.position = new Vector3(0f, 0f, nextCheckpointZ);
                }
                else if (timeLeft <= 0f)
                {
                    timeLeft = 0f;
                    runFinished = true;
                    SaveRunRewards();
                    return;
                }
            }

            if (activeMode == RaceMode.HeatChase && policeCar != null)
                UpdatePoliceAI(dt, pPos);

            for (int i = 0; i < pool.Count; i++)
            {
                TrafficCar tc = pool[i];
                Vector3 tp = tc.root.transform.position;
                tp.z += (tc.oncoming ? -tc.speedMs : tc.speedMs) * dt;
                tc.root.transform.position = tp;

                float dz = tp.z - pPos.z;
                float dx = Mathf.Abs(tp.x - pPos.x);

                if (Mathf.Abs(dz) < (tc.halfLen + 2.0f) && dx < 1.85f)
                {
                    float push = pPos.x >= tp.x ? 1f : -1f;
                    float relKmh = tc.oncoming ? (player.speedKmh + tc.speedMs * 3.6f) : Mathf.Abs(player.speedKmh - tc.speedMs * 3.6f);
                    player.ApplyImpact(push, relKmh, false);
                    combo = 1;
                    Respawn(tc, Random.Range(220f, 340f));
                    continue;
                }

                if (!tc.passed && dz < -1.5f)
                {
                    tc.passed = true;
                    if (dx < 3.4f && player.speedKmh > 110f)
                    {
                        nearMissCount++;
                        combo = Mathf.Min(12, combo + 1);
                        comboTimer = 4.0f;
                        int bonus = Mathf.RoundToInt((tc.oncoming ? 110 : 60) * combo * modeMult);
                        runCash += bonus;
                        score += 220f * combo;
                        player.nitro = Mathf.Min(100f, player.nitro + (tc.oncoming ? 15f : 10f));
                        player.PlayChime(combo);
                        ShowBanner((tc.oncoming ? "ONCOMING x" : "NEAR MISS x") + combo + "  +$" + bonus, new Color(0.84f, 1f, 0.25f));
                    }
                }

                if (dz < -32f || dz > 420f)
                    Respawn(tc, Random.Range(220f, 360f));
            }
        }

        private void UpdatePoliceAI(float dt, Vector3 pPos)
        {
            bool flash = Mathf.FloorToInt(Time.time * 10f) % 2 == 0;
            if (policeLightR != null) policeLightR.enabled = flash;
            if (policeLightB != null) policeLightB.enabled = !flash;

            heatLevel = Mathf.Clamp(1 + Mathf.FloorToInt(player.distanceMeters / 750f), 1, 5);
            Vector3 cp = policeCar.transform.position;
            float targetSpeed = (player.speedKmh / 3.6f) + (cp.z < pPos.z - 8f ? 15f : 2.5f) + heatLevel * 1.8f;
            policeSpeedMs = Mathf.Lerp(policeSpeedMs, Mathf.Min(targetSpeed, 100f), dt * 2.5f);

            cp.z += policeSpeedMs * dt;
            cp.x = Mathf.Lerp(cp.x, pPos.x, dt * (2.6f + heatLevel * 0.45f));
            policeCar.transform.position = cp;

            float dz = Mathf.Abs(cp.z - pPos.z);
            float dx = Mathf.Abs(cp.x - pPos.x);

            if (dz < 4.4f && dx < 2.2f)
            {
                player.ApplyImpact(pPos.x >= cp.x ? 1f : -1f, 65f, true);
                cp.z = pPos.z - 14f;
                policeCar.transform.position = cp;
            }

            if (dz < 14f && player.speedKmh < 125f) bustMeter = Mathf.Min(100f, bustMeter + 26f * dt);
            else bustMeter = Mathf.Max(0f, bustMeter - 14f * dt);

            if (pPos.z - cp.z > 32f && player.speedKmh > 250f) escapeMeter = Mathf.Min(100f, escapeMeter + 20f * dt);
            else escapeMeter = Mathf.Max(0f, escapeMeter - 8f * dt);

            if (escapeMeter >= 100f)
            {
                escapeMeter = 0f;
                runCash += 900 * heatLevel;
                ShowBanner("ESCAPED HEAT " + heatLevel + "!  +$" + (900 * heatLevel), new Color(0.2f, 1f, 0.55f));
                cp.z = pPos.z - 65f;
                policeCar.transform.position = cp;
            }

            if (bustMeter >= 100f)
            {
                wasBusted = true;
                runFinished = true;
                SaveRunRewards();
            }
        }

        public void SaveRunRewards()
        {
            int distCash = Mathf.FloorToInt(player.distanceMeters * 0.35f);
            runCash += distCash;
            SaveSystem.Cash += runCash;
            SaveSystem.SetBest(activeMode, Mathf.FloorToInt(score));
        }
    }
}
