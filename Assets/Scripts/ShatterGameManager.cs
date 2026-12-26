using UnityEngine;
using UnityEngine.EventSystems;

namespace ShatterPulse
{
    public class ShatterGameManager : MonoBehaviour
    {
        public static ShatterGameManager Instance { get; private set; }

        public CorridorGenerator corridor;
        public Transform camTransform;
        public Camera mainCam;

        public bool isPlaying;
        public bool isPaused;
        public bool isGameOver;

        public int orbs = 25;
        public int streak = 0;
        public int multiBall = 1; // 1, 2, 3, or 5!
        public int shardsShattered = 0;
        public float distanceMeters = 0f;
        public int currentZone = 0;

        public float slowMoTimer = 0f;
        public float rapidFireTimer = 0f;
        public float damageFlash = 0f;
        public string popupText = "";
        public Color popupColor = Color.white;
        public float popupTimer = 0f;

        private float forwardSpeed = 13.5f;
        private float camShake = 0f;
        private float rapidCooldown = 0f;
        private Material orbMat;
        private ParticleSystem impactSparks;

        public int BestDistance
        {
            get => PlayerPrefs.GetInt("sp_best_dist", 0);
            set { if (value > BestDistance) { PlayerPrefs.SetInt("sp_best_dist", value); PlayerPrefs.Save(); } }
        }

        private void Awake()
        {
            Instance = this;
            orbMat = CrystalMaterials.MakeGlow(new Color(0.85f, 0.92f, 1.0f), new Color(0.35f, 0.72f, 1.0f) * 2.2f, 0.95f, 0.98f);

            var spObj = new GameObject("ImpactSparks");
            spObj.transform.parent = transform;
            impactSparks = spObj.AddComponent<ParticleSystem>();
            var main = impactSparks.main;
            main.startColor = new Color(0.4f, 0.95f, 1f);
            main.startSize = 0.22f;
            main.startLifetime = 0.45f;
            main.startSpeed = 12f;
            main.loop = false;
            main.playOnAwake = false;
            var em = impactSparks.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            var sh = impactSparks.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.35f;
            var pr = impactSparks.GetComponent<ParticleSystemRenderer>();
            Material tpl = Resources.Load<Material>("Materials/URPParticleTemplate");
            if (tpl != null) pr.sharedMaterial = tpl;
        }

        public void StartGame()
        {
            Time.timeScale = 1f;
            isPlaying = true;
            isPaused = false;
            isGameOver = false;
            orbs = 25;
            streak = 0;
            multiBall = 1;
            shardsShattered = 0;
            distanceMeters = 0f;
            currentZone = 0;
            slowMoTimer = 0f;
            rapidFireTimer = 0f;
            damageFlash = 0f;
            camShake = 0f;
            forwardSpeed = 14.0f;

            camTransform.position = new Vector3(0f, 3.0f, 0f);
            camTransform.rotation = Quaternion.identity;
            corridor.ResetCorridor();
            ShowPopup("ZONE 1 // CYBER CITADEL", corridor.zoneAccents[0]);
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            isPlaying = false;
            isPaused = false;
            isGameOver = false;
            camTransform.position = new Vector3(0f, 3.0f, 0f);
            corridor.ResetCorridor();
        }

        public void ShowPopup(string txt, Color col)
        {
            popupText = txt;
            popupColor = col;
            popupTimer = 1.6f;
        }

        public void OnObstacleShattered(ShatterableObstacle obs, Vector3 hitPt)
        {
            shardsShattered += obs.shardCount;
            if (impactSparks != null)
            {
                impactSparks.transform.position = hitPt;
                var m = impactSparks.main;
                m.startColor = obs.shardColor;
                impactSparks.Play();
            }

            if (obs.kind == ObstacleKind.CrystalBonus)
            {
                orbs += 3;
                streak++;
                ShatterAudio.Instance?.PlayCrystal(streak);
                camShake = Mathf.Max(camShake, 0.08f);

                int prevMulti = multiBall;
                multiBall = streak >= 30 ? 5 : (streak >= 20 ? 3 : (streak >= 10 ? 2 : 1));
                if (multiBall > prevMulti)
                {
                    ShatterAudio.Instance?.PlayPowerUp();
                    ShowPopup("MULTI-BALL x" + multiBall + "!", new Color(0.15f, 1f, 0.65f));
                }
            }
            else if (obs.kind == ObstacleKind.SlowMoCrystal)
            {
                slowMoTimer = 5.5f;
                orbs += 5;
                ShatterAudio.Instance?.PlayPowerUp();
                ShowPopup("SLOW-MO MATRIX!  +5 ORBS", new Color(1f, 0.82f, 0.16f));
            }
            else if (obs.kind == ObstacleKind.RapidFireCrystal)
            {
                rapidFireTimer = 5.5f;
                orbs += 5;
                ShatterAudio.Instance?.PlayPowerUp();
                ShowPopup("RAPID LASER PULSE!  +5 ORBS", new Color(0.98f, 0.22f, 0.94f));
            }
            else
            {
                ShatterAudio.Instance?.PlayGlassSmash();
                camShake = Mathf.Max(camShake, 0.16f);
            }
        }

        private void Update()
        {
            if (corridor == null || camTransform == null) return;

            if (!isPlaying)
            {
                // Scenic attract-mode glide on Title Screen!
                camTransform.position += Vector3.forward * 9.0f * Time.deltaTime;
                corridor.UpdateZoneTheme(0, Time.deltaTime);
                return;
            }

            if (isPaused || isGameOver) return;

            // Slow-Mo time dilation
            if (slowMoTimer > 0f)
            {
                slowMoTimer -= Time.unscaledDeltaTime;
                Time.timeScale = Mathf.Lerp(Time.timeScale, 0.45f, Time.unscaledDeltaTime * 8f);
            }
            else
            {
                Time.timeScale = Mathf.Lerp(Time.timeScale, 1.0f, Time.unscaledDeltaTime * 6f);
            }

            if (rapidFireTimer > 0f) rapidFireTimer -= Time.unscaledDeltaTime;
            if (damageFlash > 0f) damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.unscaledDeltaTime * 2.2f);
            if (popupTimer > 0f) popupTimer -= Time.unscaledDeltaTime;

            float dt = Time.deltaTime;
            forwardSpeed = Mathf.Min(26f, 14.0f + distanceMeters * 0.014f);
            float step = forwardSpeed * dt;
            distanceMeters += step;

            // Zone progression every 140m
            int newZone = Mathf.FloorToInt(distanceMeters / 140f) % corridor.zoneNames.Length;
            if (newZone != currentZone)
            {
                currentZone = newZone;
                ShatterAudio.Instance?.PlayPowerUp();
                ShowPopup("ZONE " + (currentZone + 1) + " // " + corridor.zoneNames[currentZone], corridor.zoneAccents[currentZone]);
            }
            corridor.UpdateZoneTheme(currentZone, dt);

            // Smooth camera forward glide + subtle breathing bob + impact shake
            Vector3 p = camTransform.position;
            p.z += step;
            p.y = 3.0f + Mathf.Sin(Time.time * 2.2f) * 0.08f;
            p.x = Mathf.Sin(Time.time * 0.9f) * 0.15f;
            if (camShake > 0.005f)
            {
                p += Random.insideUnitSphere * camShake;
                camShake = Mathf.MoveTowards(camShake, 0f, Time.unscaledDeltaTime * 1.4f);
            }
            camTransform.position = p;

            // Check obstacle collision directly in front of camera
            CheckCameraImpact();

            // Handle Tap-to-Throw (Touch + Mouse + Rapid-Fire hold!)
            HandleThrowInput();

            if (orbs <= 0 && rapidFireTimer <= 0f)
            {
                TriggerGameOver();
            }
        }

        private void CheckCameraImpact()
        {
            Collider[] hits = Physics.OverlapSphere(camTransform.position + Vector3.forward * 0.85f, 0.95f);
            foreach (var c in hits)
            {
                var obs = c.GetComponent<ShatterableObstacle>();
                if (obs != null && !obs.isShattered && obs.kind == ObstacleKind.GlassBarrier)
                {
                    obs.Shatter(camTransform.position + Vector3.forward, Vector3.forward * 18f);
                    orbs = Mathf.Max(0, orbs - 10);
                    streak = 0;
                    multiBall = 1;
                    damageFlash = 0.85f;
                    camShake = 0.48f;
                    ShatterAudio.Instance?.PlayPenalty();
                    ShowPopup("IMPACT!  -10 ORBS", new Color(1f, 0.22f, 0.22f));
                    #if UNITY_ANDROID && !UNITY_EDITOR
                    Handheld.Vibrate();
                    #endif
                }
            }
        }

        private void HandleThrowInput()
        {
            if (rapidCooldown > 0f) rapidCooldown -= Time.unscaledDeltaTime;

            bool fire = false;
            Vector2 screenPos = Vector2.zero;

            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                if (!IsPointerOverUI(t.fingerId))
                {
                    if (t.phase == TouchPhase.Began || (rapidFireTimer > 0f && rapidCooldown <= 0f))
                    {
                        fire = true;
                        screenPos = t.position;
                    }
                }
            }
            else if (Input.GetMouseButtonDown(0) || (rapidFireTimer > 0f && Input.GetMouseButton(0) && rapidCooldown <= 0f))
            {
                if (!EventSystem.current || !EventSystem.current.IsPointerOverGameObject())
                {
                    fire = true;
                    screenPos = Input.mousePosition;
                }
            }

            if (fire && (orbs > 0 || rapidFireTimer > 0f))
            {
                if (rapidFireTimer <= 0f) orbs--;
                rapidCooldown = 0.085f;
                LaunchOrbs(screenPos);
            }
        }

        private bool IsPointerOverUI(int fingerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
        }

        private void LaunchOrbs(Vector2 screenPos)
        {
            if (mainCam == null) return;
            Ray ray = mainCam.ScreenPointToRay(screenPos);
            Vector3 targetPt = ray.origin + ray.direction * 34f;
            if (Physics.Raycast(ray, out RaycastHit hit, 75f))
                targetPt = hit.point;

            int count = rapidFireTimer > 0f ? Mathf.Max(2, multiBall) : multiBall;
            ShatterAudio.Instance?.PlayThrow();

            for (int i = 0; i < count; i++)
            {
                float spread = (count == 1) ? 0f : ((i - (count - 1) * 0.5f) * 0.42f);
                Vector3 spawnPos = camTransform.position + Vector3.down * 0.55f + Vector3.forward * 1.15f + Vector3.right * spread;
                Vector3 dir = (targetPt - spawnPos).normalized;

                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "ChromeOrb";
                orb.transform.position = spawnPos;
                orb.transform.localScale = Vector3.one * 0.46f;
                orb.GetComponent<Renderer>().sharedMaterial = orbMat;

                var rb = orb.AddComponent<Rigidbody>();
                rb.mass = 2.5f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearVelocity = dir * (56f + forwardSpeed) + Vector3.up * 2.2f;

                orb.AddComponent<ChromeOrb>();
            }
        }

        private void TriggerGameOver()
        {
            isGameOver = true;
            Time.timeScale = 1f;
            BestDistance = Mathf.FloorToInt(distanceMeters);
        }
    }
}
