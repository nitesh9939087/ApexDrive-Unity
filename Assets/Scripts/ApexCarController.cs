using UnityEngine;

namespace ApexDrive
{
    public class ApexCarController : MonoBehaviour
    {
        public Transform visualRig;
        public CarVisualLoader visualLoader;
        public ParticleSystem driftSmokeL;
        public ParticleSystem driftSmokeR;
        public ParticleSystem nitroFlameL;
        public ParticleSystem nitroFlameR;
        public ParticleSystem shockBurst;
        public ParticleSystem crashSparks;
        public TrailRenderer skidTrailL;
        public TrailRenderer skidTrailR;
        public Material tailLightMat;
        public Light headLightL;
        public Light headLightR;

        // 3D Exhaust Flame Cones + Speed Lines
        public Transform exhaustConeL;
        public Transform exhaustConeR;
        public Material exhaustFlameMat;
        public ParticleSystem speedStreaks;

        // Performance specs
        public float topSpeedKmh = 285f;
        public float nitroTopSpeedKmh = 355f;
        public float shockTopSpeedKmh = 410f;
        public float accelKmhPerSec = 84f;
        public float laneChangeSpeed = 15.0f;
        public float driftBonusMult = 1.0f;
        public float roadHalfWidth = 6.7f;

        // Runtime state
        public float speedKmh = 0f;
        public float maxSpeedReached = 0f;
        public float distanceMeters = 0f;
        public int gear = 1;
        public float rpmNorm = 0.25f;
        public float nitro = 100f;
        public float shockTime = 0f;
        public float hp = 100f;
        public float maxHp = 100f;

        // Airborne & Stunt state
        public float verticalY = 0f;
        public float verticalVel = 0f;
        public float airTime = 0f;
        public bool isAirborne => verticalY > 0.08f || verticalVel > 0.5f;
        public float landingPunch = 0f;

        public bool isBoosting;
        public bool isShockwave => shockTime > 0f;
        public bool isDrifting;
        public bool isCrashed;
        public bool isRacing;
        public bool isPaused;

        public float CrashShake => crashShake;
        public float VisualYaw => currentYaw;
        public float VisualRoll => currentRoll;

        // Touch / Keyboard inputs
        [HideInInspector] public float inputSteer;
        [HideInInspector] public bool inputBrake;
        [HideInInspector] public bool inputDrift;
        [HideInInspector] public bool inputNitro;

        private float lateralVel;
        private float currentYaw;
        private float currentRoll;
        private float currentPitch;
        private float crashShake;
        private float boostPadTimer;
        private float slowMoTimer;
        private float suspensionOffset;
        private float suspensionVel;

        private AudioSource engineAudio;
        private AudioSource turboAudio;
        private AudioSource driftAudio;
        private AudioSource nitroAudio;
        private AudioSource sfxAudio;
        private AudioClip crashClip;
        private AudioClip chimeClip;
        private AudioClip jumpClip;

        public System.Action<float> OnLandedAirTime;

        private void Awake()
        {
            SetupAudioLayers();
        }

        public void ApplySpecAndUpgrades(CarSpec spec)
        {
            int eng = SaveSystem.GetUpgrade("eng");
            int trb = SaveSystem.GetUpgrade("trb");
            int nos = SaveSystem.GetUpgrade("nos");

            topSpeedKmh = spec.top + (eng - 1) * 14f;
            accelKmhPerSec = spec.acc + (trb - 1) * 9f;
            laneChangeSpeed = 13.8f * spec.handling;
            driftBonusMult = spec.drift;
            nitroTopSpeedKmh = topSpeedKmh + 62f + (nos - 1) * 10f;
            shockTopSpeedKmh = spec.shock + (eng - 1) * 12f + (nos - 1) * 8f;
        }

        private void SetupAudioLayers()
        {
            int sr = 22050;

            // Rich multi-harmonic V8/V12 engine growl
            AudioClip engClip = AudioClip.Create("EngineV8", sr * 2, 1, sr, false);
            float[] engData = new float[sr * 2];
            for (int i = 0; i < engData.Length; i++)
            {
                float t = i / (float)sr;
                float f = 68f;
                float s = Mathf.Sin(2f * Mathf.PI * f * t) * 0.40f
                        + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.28f
                        + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.16f
                        + Mathf.Sin(2f * Mathf.PI * f * 4.5f * t) * 0.08f
                        + Mathf.Sin(2f * Mathf.PI * f * 0.5f * t) * 0.18f;
                engData[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            engClip.SetData(engData, 0);

            engineAudio = gameObject.AddComponent<AudioSource>();
            engineAudio.clip = engClip;
            engineAudio.loop = true;
            engineAudio.volume = 0.22f;
            engineAudio.Play();

            // High-pitched turbo whine
            AudioClip trbClip = AudioClip.Create("TurboWhine", sr, 1, sr, false);
            float[] trbData = new float[sr];
            for (int i = 0; i < trbData.Length; i++)
            {
                float t = i / (float)sr;
                trbData[i] = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 1040f * t) * 0.15f;
            }
            trbClip.SetData(trbData, 0);
            turboAudio = gameObject.AddComponent<AudioSource>();
            turboAudio.clip = trbClip;
            turboAudio.loop = true;
            turboAudio.volume = 0f;
            turboAudio.Play();

            // Tire screech
            AudioClip scrClip = AudioClip.Create("DriftScreech", sr, 1, sr, false);
            float[] scrData = new float[sr];
            for (int i = 0; i < scrData.Length; i++)
            {
                float t = i / (float)sr;
                scrData[i] = (Random.Range(-1f, 1f) * 0.45f) + Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.25f;
            }
            scrClip.SetData(scrData, 0);
            driftAudio = gameObject.AddComponent<AudioSource>();
            driftAudio.clip = scrClip;
            driftAudio.loop = true;
            driftAudio.volume = 0f;
            driftAudio.Play();

            // Jet Nitro roar
            AudioClip nitClip = AudioClip.Create("NitroRoar", sr, 1, sr, false);
            float[] nitData = new float[sr];
            for (int i = 0; i < nitData.Length; i++)
            {
                float t = i / (float)sr;
                nitData[i] = Random.Range(-0.55f, 0.55f) + Mathf.Sin(2f * Mathf.PI * 140f * t) * 0.45f;
            }
            nitClip.SetData(nitData, 0);
            nitroAudio = gameObject.AddComponent<AudioSource>();
            nitroAudio.clip = nitClip;
            nitroAudio.loop = true;
            nitroAudio.volume = 0f;
            nitroAudio.Play();

            // Heavy Takedown / Crash Boom
            crashClip = AudioClip.Create("CrashBoom", sr / 2, 1, sr, false);
            float[] cData = new float[sr / 2];
            for (int i = 0; i < cData.Length; i++)
            {
                float env = Mathf.Pow(1f - (float)i / cData.Length, 2.0f);
                float t = i / (float)sr;
                cData[i] = (Random.Range(-1f, 1f) * 0.7f + Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.5f) * env;
            }
            crashClip.SetData(cData, 0);

            // Crisp reward chime
            chimeClip = AudioClip.Create("Chime", sr / 4, 1, sr, false);
            float[] chData = new float[sr / 4];
            for (int i = 0; i < chData.Length; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Pow(1f - (float)i / chData.Length, 1.5f);
                chData[i] = (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1320f * t)) * 0.35f * env;
            }
            chimeClip.SetData(chData, 0);

            // Whoosh jump sound
            jumpClip = AudioClip.Create("JumpWhoosh", sr / 3, 1, sr, false);
            float[] jData = new float[sr / 3];
            for (int i = 0; i < jData.Length; i++)
            {
                float p = (float)i / jData.Length;
                float freq = Mathf.Lerp(180f, 680f, p);
                jData[i] = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sr)) * (1f - p) * 0.45f;
            }
            jumpClip.SetData(jData, 0);

            sfxAudio = gameObject.AddComponent<AudioSource>();
            sfxAudio.volume = 0.58f;
        }

        public void PlayChime(int combo)
        {
            if (sfxAudio == null || chimeClip == null) return;
            sfxAudio.pitch = Mathf.Clamp(0.95f + combo * 0.08f, 0.95f, 1.9f);
            sfxAudio.PlayOneShot(chimeClip, 0.55f);
        }

        public void TriggerJump(float upVelocity = 13.5f)
        {
            if (isAirborne) return;
            verticalVel = upVelocity;
            airTime = 0f;
            speedKmh = Mathf.Min(shockTopSpeedKmh + 25f, speedKmh + 24f);
            nitro = Mathf.Min(100f, nitro + 18f);
            if (sfxAudio != null && jumpClip != null)
            {
                sfxAudio.pitch = 1.0f;
                sfxAudio.PlayOneShot(jumpClip, 0.65f);
            }
        }

        public void TriggerBoostPad()
        {
            boostPadTimer = 1.6f;
            nitro = Mathf.Min(100f, nitro + 28f);
            speedKmh = Mathf.Min(shockTopSpeedKmh + 20f, speedKmh + 42f);
            if (shockBurst != null) shockBurst.Play();
            PlayChime(4);
        }

        public void TriggerSlowMoHitStop(float duration = 0.18f)
        {
            slowMoTimer = Mathf.Max(slowMoTimer, duration);
            Time.timeScale = 0.28f;
            crashShake = Mathf.Max(crashShake, 0.65f);
            if (crashSparks != null) crashSparks.Play();
            if (sfxAudio != null && crashClip != null)
            {
                sfxAudio.pitch = 0.85f;
                sfxAudio.PlayOneShot(crashClip, 0.85f);
            }
        }

        public void SetNightHeadlights(bool on)
        {
            if (headLightL != null) headLightL.enabled = on;
            if (headLightR != null) headLightR.enabled = on;
        }

        public void ApplyImpact(float pushX, float impactKmh, bool isCop = false)
        {
            if (!isRacing || isCrashed) return;
            if (isShockwave)
            {
                crashShake = Mathf.Max(crashShake, 0.45f);
                if (crashSparks != null) crashSparks.Play();
                return;
            }

            float dmg = isCop ? 10f : Mathf.Clamp(impactKmh * 0.24f, 10f, 34f);
            hp = Mathf.Max(0f, hp - dmg);
            speedKmh = Mathf.Max(55f, speedKmh * (isCop ? 0.86f : 0.64f));
            lateralVel += pushX * 8f;
            crashShake = 0.85f;

            if (crashSparks != null) crashSparks.Play();
            if (sfxAudio != null && crashClip != null)
            {
                sfxAudio.pitch = Random.Range(0.92f, 1.08f);
                sfxAudio.PlayOneShot(crashClip, 0.72f);
            }

            if (hp <= 0f)
            {
                isCrashed = true;
                SetEffects(false, false);
            }
        }

        private void Update()
        {
            // Smoothly recover from Takedown Slow-Mo Hit-Stop using unscaledDeltaTime
            if (slowMoTimer > 0f)
            {
                slowMoTimer -= Time.unscaledDeltaTime;
                if (slowMoTimer <= 0f && !isPaused) Time.timeScale = 1f;
            }
            else if (!isPaused && Time.timeScale < 0.99f)
            {
                Time.timeScale = Mathf.MoveTowards(Time.timeScale, 1f, Time.unscaledDeltaTime * 4f);
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (!isRacing || isPaused)
            {
                if (engineAudio != null) { engineAudio.pitch = 0.72f; engineAudio.volume = isPaused ? 0f : 0.08f; }
                if (turboAudio != null) turboAudio.volume = 0f;
                if (driftAudio != null) driftAudio.volume = 0f;
                if (nitroAudio != null) nitroAudio.volume = 0f;
                UpdateExhaustCones(false, false, dt);
                return;
            }

            if (isCrashed)
            {
                speedKmh = Mathf.MoveTowards(speedKmh, 0f, 110f * dt);
                transform.position += Vector3.forward * (speedKmh / 3.6f) * dt;
                crashShake = Mathf.MoveTowards(crashShake, 0f, dt * 1.5f);
                if (engineAudio != null) engineAudio.volume = Mathf.Lerp(engineAudio.volume, 0f, dt * 4f);
                if (turboAudio != null) turboAudio.volume = 0f;
                if (driftAudio != null) driftAudio.volume = 0f;
                if (nitroAudio != null) nitroAudio.volume = 0f;
                UpdateExhaustCones(false, false, dt);
                return;
            }

            // Combine keyboard + touch + tilt
            float steer = inputSteer;
            if (Mathf.Abs(steer) < 0.01f)
            {
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steer -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steer += 1f;
                if (SaveSystem.SelectedSteer == SteerMode.Tilt)
                    steer = Mathf.Clamp(Input.acceleration.x * 2.4f, -1f, 1f);
            }

            bool braking = inputBrake || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            bool drifting = !isAirborne && (inputDrift || Input.GetKey(KeyCode.Space)) && speedKmh > 65f;
            bool wantNitro = inputNitro || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.N);

            if (boostPadTimer > 0f) boostPadTimer -= dt;

            // Shockwave Nitro activation at 100% (brake cancels it!)
            if (braking && shockTime > 0f) shockTime = 0f;

            if (wantNitro && shockTime <= 0f && nitro >= 99.5f)
            {
                shockTime = 4.5f;
                nitro = 100f;
                crashShake = Mathf.Max(crashShake, 0.35f);
                if (shockBurst != null) shockBurst.Play();
            }

            if (shockTime > 0f)
            {
                shockTime = Mathf.Max(0f, shockTime - dt);
                nitro = (shockTime / 4.5f) * 100f;
                isBoosting = true;
            }
            else if ((wantNitro && nitro > 2f) || boostPadTimer > 0f)
            {
                isBoosting = true;
                if (boostPadTimer <= 0f) nitro = Mathf.Max(0f, nitro - 24f * dt);
            }
            else
            {
                isBoosting = false;
                float recharge = (drifting && Mathf.Abs(steer) > 0.1f) ? (18f * driftBonusMult) : 4.2f;
                nitro = Mathf.Min(100f, nitro + recharge * dt);
            }

            isDrifting = drifting && Mathf.Abs(steer) > 0.08f;

            // Speed & acceleration
            float maxTarget = isShockwave ? shockTopSpeedKmh : (isBoosting ? nitroTopSpeedKmh : topSpeedKmh);
            if (braking)
                speedKmh = Mathf.MoveTowards(speedKmh, 45f, 195f * dt);
            else if (isDrifting)
                speedKmh = Mathf.MoveTowards(speedKmh, maxTarget * 0.90f, accelKmhPerSec * 0.72f * dt);
            else
            {
                float mult = isShockwave ? 2.5f : (isBoosting ? 1.85f : 1.0f);
                speedKmh = Mathf.MoveTowards(speedKmh, maxTarget, accelKmhPerSec * mult * dt);
            }

            if (speedKmh > maxSpeedReached) maxSpeedReached = speedKmh;

            // Lateral steering & guardrail bounce
            float steerSpeed = laneChangeSpeed * (isDrifting ? 1.24f : 1.0f) * (isAirborne ? 0.52f : 1.0f);
            lateralVel = Mathf.Lerp(lateralVel, steer * steerSpeed, dt * (isDrifting ? 5.5f : 11.5f));

            // Airborne Vertical Physics
            if (isAirborne || verticalVel > 0f)
            {
                airTime += dt;
                verticalVel -= 28f * dt; // punchy arcade gravity
                verticalY += verticalVel * dt;
                if (verticalY <= 0f)
                {
                    verticalY = 0f;
                    verticalVel = 0f;
                    suspensionVel = -4.2f; // heavy landing compression!
                    landingPunch = Mathf.Clamp(airTime * 0.45f, 0.2f, 0.65f);
                    crashShake = Mathf.Max(crashShake, landingPunch);
                    if (crashSparks != null) crashSparks.Play();
                    if (airTime > 0.45f) OnLandedAirTime?.Invoke(airTime);
                    airTime = 0f;
                }
            }
            else
            {
                // Subtle road suspension spring
                float springForce = -suspensionOffset * 65f - suspensionVel * 9.5f;
                suspensionVel += springForce * dt;
                suspensionOffset += suspensionVel * dt;
            }
            landingPunch = Mathf.MoveTowards(landingPunch, 0f, dt * 2.4f);

            float forwardStep = (speedKmh / 3.6f) * dt;
            distanceMeters += forwardStep;

            Vector3 pos = transform.position;
            pos.x += lateralVel * dt;
            pos.y = verticalY;
            pos.z += forwardStep;

            if (Mathf.Abs(pos.x) > roadHalfWidth)
            {
                pos.x = Mathf.Sign(pos.x) * roadHalfWidth;
                lateralVel *= -0.30f;
                if (speedKmh > 120f)
                {
                    crashShake = Mathf.Max(crashShake, 0.16f);
                    if (crashSparks != null) crashSparks.Play();
                }
            }
            transform.position = pos;

            // Visual car body yaw, roll, squat/dive & airborne pitch
            float targetYaw = steer * (isDrifting ? 25f : 9.5f);
            float targetRoll = -steer * (isDrifting ? 8.5f : 3.8f);
            float targetPitch = isAirborne
                ? Mathf.Clamp(-verticalVel * 1.4f, -18f, 12f)
                : (braking ? 3.5f : (isBoosting ? -3.2f : 0f));

            currentYaw = Mathf.Lerp(currentYaw, targetYaw, dt * 10f);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, dt * 10f);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, dt * 8f);

            if (visualRig != null)
            {
                visualRig.localRotation = Quaternion.Euler(currentPitch, currentYaw, currentRoll);
                visualRig.localPosition = new Vector3(0f, Mathf.Clamp(suspensionOffset * 0.08f, -0.14f, 0.10f), 0f);
            }

            if (visualLoader != null) visualLoader.SpinWheels(speedKmh, dt);

            // Gear & RPM
            gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedKmh / 54f), 1, 6);
            float gMin = (gear - 1) * 54f;
            rpmNorm = Mathf.Clamp01((speedKmh - gMin) / 60f);

            // Audio layers
            if (engineAudio != null)
            {
                engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, 0.78f + rpmNorm * 1.45f + (isShockwave ? 0.35f : 0f), dt * 9f);
                engineAudio.volume = 0.25f;
            }
            if (turboAudio != null)
            {
                float tTarget = isBoosting ? 0.14f : Mathf.Clamp01((speedKmh - 160f) / 200f) * 0.07f;
                turboAudio.volume = Mathf.Lerp(turboAudio.volume, tTarget, dt * 6f);
                turboAudio.pitch = 0.85f + (speedKmh / 350f) * 1.15f;
            }
            if (driftAudio != null)
                driftAudio.volume = Mathf.Lerp(driftAudio.volume, isDrifting ? 0.20f : 0f, dt * 8f);
            if (nitroAudio != null)
            {
                nitroAudio.volume = Mathf.Lerp(nitroAudio.volume, isBoosting ? (isShockwave ? 0.38f : 0.24f) : 0f, dt * 8f);
                nitroAudio.pitch = isShockwave ? 1.45f : 1.05f;
            }

            // Taillight glow flare
            if (tailLightMat != null)
            {
                Color em = braking ? new Color(1f, 0.05f, 0.02f) * 6.5f
                         : isShockwave ? new Color(0.95f, 0.12f, 1f) * 5.8f
                         : new Color(1f, 0.08f, 0.04f) * 2.4f;
                tailLightMat.SetColor("_EmissionColor", em);
            }

            // Dynamic Underglow color during Shockwave
            if (visualLoader != null && visualLoader.underglowLight != null)
            {
                if (isShockwave)
                {
                    visualLoader.underglowLight.color = new Color(0.95f, 0.15f, 1f);
                    visualLoader.underglowLight.intensity = 6.0f + Mathf.Sin(Time.time * 28f) * 1.5f;
                }
                else
                {
                    int pIdx = SaveSystem.SelectedPaint;
                    visualLoader.underglowLight.color = pIdx > 0 ? ModelUtils.PaintColors[pIdx % ModelUtils.PaintColors.Length] : visualLoader.CurrentSpec.color;
                    visualLoader.underglowLight.intensity = isBoosting ? 4.8f : 2.8f;
                }
            }

            SetEffects(isDrifting, isBoosting);
            UpdateExhaustCones(isBoosting, isShockwave, dt);

            if (speedStreaks != null)
                SetParticleEmit(speedStreaks, speedKmh > 210f || isBoosting);

            crashShake = Mathf.MoveTowards(crashShake, 0f, dt * 1.9f);
        }

        private void UpdateExhaustCones(bool boost, bool shock, float dt)
        {
            if (exhaustConeL == null || exhaustConeR == null) return;
            bool show = boost || shock;
            exhaustConeL.gameObject.SetActive(show);
            exhaustConeR.gameObject.SetActive(show);
            if (!show) return;

            float pulse = 1f + Mathf.Sin(Time.time * 52f) * 0.22f;
            float len = (shock ? 2.4f : 1.35f) * pulse;
            float wid = (shock ? 0.42f : 0.24f) * pulse;
            Vector3 sc = new Vector3(wid, len, wid);
            exhaustConeL.localScale = sc;
            exhaustConeR.localScale = sc;

            if (exhaustFlameMat != null)
            {
                Color c = shock ? new Color(0.98f, 0.15f, 1f) : new Color(0.10f, 0.85f, 1f);
                exhaustFlameMat.SetColor("_BaseColor", c);
                exhaustFlameMat.SetColor("_EmissionColor", c * (shock ? 7.5f : 5.2f));
            }
        }

        private void SetEffects(bool drift, bool boost)
        {
            SetParticleEmit(driftSmokeL, drift);
            SetParticleEmit(driftSmokeR, drift);
            SetParticleEmit(nitroFlameL, boost);
            SetParticleEmit(nitroFlameR, boost);
            if (skidTrailL != null) skidTrailL.emitting = drift;
            if (skidTrailR != null) skidTrailR.emitting = drift;
        }

        private void SetParticleEmit(ParticleSystem ps, bool active)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.enabled = active;
            if (active && !ps.isPlaying) ps.Play();
        }

        public void StartNewRun(CarSpec spec)
        {
            ApplySpecAndUpgrades(spec);
            Time.timeScale = 1f;
            slowMoTimer = 0f;
            transform.position = Vector3.zero;
            lateralVel = 0f;
            verticalY = 0f;
            verticalVel = 0f;
            airTime = 0f;
            suspensionOffset = 0f;
            suspensionVel = 0f;
            currentYaw = 0f;
            currentRoll = 0f;
            currentPitch = 0f;
            speedKmh = 95f;
            maxSpeedReached = 95f;
            distanceMeters = 0f;
            nitro = 60f;
            shockTime = 0f;
            boostPadTimer = 0f;
            hp = maxHp;
            isCrashed = false;
            isPaused = false;
            isRacing = true;
            if (visualRig != null)
            {
                visualRig.localRotation = Quaternion.identity;
                visualRig.localPosition = Vector3.zero;
            }
            SetEffects(false, false);
        }

        public void EnterGaragePose()
        {
            Time.timeScale = 1f;
            slowMoTimer = 0f;
            isRacing = false;
            isPaused = false;
            isCrashed = false;
            speedKmh = 0f;
            verticalY = 0f;
            verticalVel = 0f;
            transform.position = Vector3.zero;
            if (visualRig != null)
            {
                visualRig.localRotation = Quaternion.identity;
                visualRig.localPosition = Vector3.zero;
            }
            SetEffects(false, false);
            UpdateExhaustCones(false, false, 0f);
        }
    }
}
