using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class TrafficManager : MonoBehaviour
    {
        public ApexCarController player;
        public HighwayEndlessTrack track;
        public int poolSize = 12;
        public float[] lanes = { -5.8f, -2f, 2f, 5.8f };

        public RaceMode activeMode = RaceMode.Endless;
        public int combo = 1;
        public int nearMissCount = 0;
        public int takedownCount = 0;
        public float score = 0f;
        public int runCash = 0;

        // Time Attack
        public int checkpointsCleared = 0;
        public float timeLeft = 22f;
        private float nextCheckpointZ = 340f;
        private GameObject checkpointGate;

        // Heat Chase Police
        public int heatLevel = 1;
        public float bustMeter = 0f;
        public float escapeMeter = 0f;
        public bool wasBusted = false;
        public bool wonTimeAttack = false;
        private GameObject policeCar;
        private Light policeLightR;
        private Light policeLightB;
        private float policeSpeedMs;
        private bool policeFlying;
        private Vector3 policeFlyVel;

        public string lastBanner = "";
        public Color bannerColor = new Color(0.2f, 1f, 0.5f);
        public float bannerTimer = 0f;
        public bool runFinished = false;

        private float comboTimer = 0f;
        private float oncomingTick = 0f;

        public class TrafficCar
        {
            public GameObject root;
            public float speedMs;
            public float halfLen;
            public bool oncoming;
            public bool passed;
            public bool flying;
            public Vector3 flyVel;
            public Vector3 flySpin;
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

            if (player != null)
            {
                player.OnLandedAirTime = (airSec) =>
                {
                    int bonus = Mathf.RoundToInt(120 + airSec * 160f);
                    runCash += bonus;
                    score += bonus * 2f;
                    ShowBanner("AIR TIME " + airSec.ToString("0.0") + "s!  +$" + bonus, new Color(1f, 0.72f, 0.12f));
                    player.PlayChime(combo + 2);
                };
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
                else
                {
                    GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(box.GetComponent<Collider>());
                    box.transform.SetParent(holder.transform, false);
                    box.transform.localScale = new Vector3(1.9f, 1.35f, targetLen);
                    box.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                    box.GetComponent<Renderer>().sharedMaterial = ModelUtils.MakeLitMaterial(Color.HSVToRGB((i * 0.17f) % 1f, 0.65f, 0.82f), 0.3f, 0.7f);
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

            // Time Attack Checkpoint Gate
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

            // Police Car (Heat Chase)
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
            policeLightR.range = 14f;
            policeLightR.intensity = 6f;

            var lbObj = new GameObject("CopBlueLight");
            lbObj.transform.SetParent(policeCar.transform, false);
            lbObj.transform.localPosition = new Vector3(0.4f, 2.0f, 0.1f);
            policeLightB = lbObj.AddComponent<Light>();
            policeLightB.color = new Color(0.15f, 0.55f, 1f);
            policeLightB.range = 14f;
            policeLightB.intensity = 6f;
            policeCar.SetActive(false);
        }

        public void ShowBanner(string text, Color col)
        {
            lastBanner = text;
            bannerColor = col;
            bannerTimer = 1.65f;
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
            takedownCount = 0;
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
            policeFlying = false;
            lastBanner = "";
            bannerTimer = 0f;

            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].root.SetActive(true);
                pool[i].flying = false;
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
                policeCar.transform.rotation = Quaternion.identity;
                policeSpeedMs = 42f;
            }
        }

        private void Respawn(TrafficCar tc, float zOffset)
        {
            int laneIdx = Random.Range(0, lanes.Length);
            bool isOncoming = (activeMode == RaceMode.TwoWay) && (laneIdx < 2);
            tc.oncoming = isOncoming;
            tc.passed = false;
            tc.flying = false;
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
            if (player.isDrifting) score += 28f * player.driftBonusMult * dt;

            Vector3 pPos = player.transform.position;

            // Check Jump Ramps & Boost Pads on the highway!
            if (track != null && !player.isAirborne)
            {
                for (int i = 0; i < track.features.Count; i++)
                {
                    var f = track.features[i];
                    if (f.triggered || f.tr == null) continue;
                    Vector3 fp = f.tr.position;
                    float dz = Mathf.Abs(fp.z - pPos.z);
                    float dx = Mathf.Abs(fp.x - pPos.x);
                    if (dz < 3.6f && dx < 2.2f)
                    {
                        f.triggered = true;
                        if (f.isRamp)
                        {
                            player.TriggerJump(14.0f);
                            ShowBanner("STUNT LAUNCH!", new Color(1f, 0.62f, 0.10f));
                        }
                        else
                        {
                            player.TriggerBoostPad();
                            runCash += 75;
                            ShowBanner("NITRO PAD!  +28% NOS", new Color(0.10f, 0.90f, 1f));
                        }
                    }
                }
            }

            // Oncoming lane bonus in Two-Way mode
            if (activeMode == RaceMode.TwoWay && pPos.x < -0.5f && player.speedKmh > 130f)
            {
                oncomingTick += dt;
                if (oncomingTick >= 0.75f)
                {
                    oncomingTick = 0f;
                    runCash += 25;
                    player.nitro = Mathf.Min(100f, player.nitro + 4f);
                }
            }

            // Time Attack Checkpoints
            if (activeMode == RaceMode.TimeAttack)
            {
                timeLeft -= dt;
                if (pPos.z >= nextCheckpointZ)
                {
                    checkpointsCleared++;
                    timeLeft += 12f;
                    runCash += 400;
                    player.PlayChime(checkpointsCleared + 2);
                    ShowBanner("CHECKPOINT " + checkpointsCleared + "/10   +12s  +$400", new Color(0.84f, 1f, 0.25f));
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

            // Heat Chase Police AI
            if (activeMode == RaceMode.HeatChase && policeCar != null)
            {
                UpdatePoliceAI(dt, pPos);
            }

            // Update Traffic Pool
            for (int i = 0; i < pool.Count; i++)
            {
                TrafficCar tc = pool[i];
                if (tc.flying)
                {
                    tc.flyVel.y -= 28f * dt;
                    tc.root.transform.position += tc.flyVel * dt;
                    tc.root.transform.Rotate(tc.flySpin * dt, Space.Self);
                    if (tc.root.transform.position.y < -4f || tc.root.transform.position.z < pPos.z - 40f)
                        Respawn(tc, Random.Range(240f, 360f));
                    continue;
                }

                Vector3 tp = tc.root.transform.position;
                tp.z += (tc.oncoming ? -tc.speedMs : tc.speedMs) * dt;
                tc.root.transform.position = tp;

                float dz = tp.z - pPos.z;
                float dx = Mathf.Abs(tp.x - pPos.x);

                // Can jump OVER traffic if airborne high enough!
                bool clearedOver = pPos.y > 2.2f;

                // Collision or TAKEDOWN!
                if (!clearedOver && Mathf.Abs(dz) < (tc.halfLen + 2.0f) && dx < 1.85f)
                {
                    bool canTakedown = player.isShockwave || (player.isBoosting && player.speedKmh > 295f);
                    if (canTakedown)
                    {
                        // ASPHALT-STYLE TAKEDOWN!!
                        tc.flying = true;
                        float sideDir = tp.x >= pPos.x ? 1f : -1f;
                        tc.flyVel = new Vector3(sideDir * Random.Range(14f, 22f), Random.Range(12f, 18f), (player.speedKmh / 3.6f) * 0.9f);
                        tc.flySpin = new Vector3(Random.Range(220f, 420f), Random.Range(260f, 480f), Random.Range(-320f, 320f));

                        takedownCount++;
                        combo = Mathf.Min(15, combo + 1);
                        comboTimer = 4.5f;
                        int tdBonus = Mathf.RoundToInt(300 * modeMult);
                        runCash += tdBonus;
                        score += 650f * combo;
                        player.nitro = Mathf.Min(100f, player.nitro + 16f);
                        player.TriggerSlowMoHitStop(0.16f);
                        ShowBanner("TAKEDOWN!  x" + combo + "  +$" + tdBonus, new Color(1f, 0.20f, 0.90f));
                    }
                    else
                    {
                        float push = pPos.x >= tp.x ? 1f : -1f;
                        float relKmh = tc.oncoming ? (player.speedKmh + tc.speedMs * 3.6f) : Mathf.Abs(player.speedKmh - tc.speedMs * 3.6f);
                        player.ApplyImpact(push, relKmh, false);
                        combo = 1;
                        Respawn(tc, Random.Range(220f, 340f));
                    }
                    continue;
                }

                // Near-Miss Combo!
                if (!tc.passed && dz < -1.5f)
                {
                    tc.passed = true;
                    if (dx < 3.4f && player.speedKmh > 110f)
                    {
                        nearMissCount++;
                        combo = Mathf.Min(15, combo + 1);
                        comboTimer = 4.0f;
                        int bonus = Mathf.RoundToInt((tc.oncoming ? 120 : 65) * combo * modeMult);
                        runCash += bonus;
                        score += 240f * combo;
                        player.nitro = Mathf.Min(100f, player.nitro + (tc.oncoming ? 16f : 11f));
                        player.PlayChime(combo);
                        ShowBanner((tc.oncoming ? "ONCOMING MISS x" : "NEAR MISS x") + combo + "   +$" + bonus, new Color(0.20f, 1f, 0.55f));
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

            if (policeFlying)
            {
                policeFlyVel.y -= 26f * dt;
                policeCar.transform.position += policeFlyVel * dt;
                policeCar.transform.Rotate(new Vector3(320f, 420f, 240f) * dt, Space.Self);
                if (policeCar.transform.position.y < -5f)
                {
                    policeFlying = false;
                    policeCar.transform.rotation = Quaternion.identity;
                    policeCar.transform.position = new Vector3(pPos.x, 0f, pPos.z - 55f);
                }
                return;
            }

            heatLevel = Mathf.Clamp(1 + Mathf.FloorToInt(player.distanceMeters / 750f), 1, 5);
            Vector3 cp = policeCar.transform.position;
            float targetSpeed = (player.speedKmh / 3.6f) + (cp.z < pPos.z - 8f ? 15f : 2.5f) + heatLevel * 1.8f;
            policeSpeedMs = Mathf.Lerp(policeSpeedMs, Mathf.Min(targetSpeed, 102f), dt * 2.5f);

            cp.z += policeSpeedMs * dt;
            cp.x = Mathf.Lerp(cp.x, pPos.x, dt * (2.6f + heatLevel * 0.45f));
            policeCar.transform.position = cp;

            float dz = Mathf.Abs(cp.z - pPos.z);
            float dx = Mathf.Abs(cp.x - pPos.x);

            if (dz < 4.4f && dx < 2.2f && pPos.y < 1.8f)
            {
                if (player.isShockwave)
                {
                    policeFlying = true;
                    policeFlyVel = new Vector3((cp.x >= pPos.x ? 1f : -1f) * 18f, 15f, (player.speedKmh / 3.6f) * 0.85f);
                    takedownCount++;
                    runCash += 500;
                    score += 1200f;
                    player.TriggerSlowMoHitStop(0.20f);
                    ShowBanner("COP TAKEDOWN!   +$500", new Color(1f, 0.25f, 0.25f));
                    return;
                }
                else
                {
                    player.ApplyImpact(pPos.x >= cp.x ? 1f : -1f, 65f, true);
                    cp.z = pPos.z - 14f;
                    policeCar.transform.position = cp;
                }
            }

            if (dz < 14f && player.speedKmh < 125f)
                bustMeter = Mathf.Min(100f, bustMeter + 26f * dt);
            else
                bustMeter = Mathf.Max(0f, bustMeter - 14f * dt);

            if (pPos.z - cp.z > 32f && player.speedKmh > 250f)
                escapeMeter = Mathf.Min(100f, escapeMeter + 20f * dt);
            else
                escapeMeter = Mathf.Max(0f, escapeMeter - 8f * dt);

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
            int distCash = Mathf.FloorToInt(player.distanceMeters * 0.40f);
            runCash += distCash;
            SaveSystem.Cash += runCash;
            SaveSystem.SetBest(activeMode, Mathf.FloorToInt(score));
        }
    }
}
