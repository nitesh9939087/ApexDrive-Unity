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

        [Header("Specs")]
        public float topSpeedKmh = 285f;
        public float nitroTopSpeedKmh = 355f;
        public float shockTopSpeedKmh = 395f;
        public float accelKmhPerSec = 80f;
        public float laneChangeSpeed = 14.0f;
        public float driftBonusMult = 1.0f;
        public float roadHalfWidth = 6.7f;

        [Header("Runtime")]
        public float speedKmh = 0f;
        public float maxSpeedReached = 0f;
        public float distanceMeters = 0f;
        public int gear = 1;
        public float rpmNorm = 0.25f;
        public float nitro = 100f;
        public float shockTime = 0f;
        public float hp = 100f;
        public float maxHp = 100f;
        public bool isBoosting;
        public bool isShockwave => shockTime > 0f;
        public bool isDrifting;
        public bool isCrashed;
        public bool isRacing;
        public bool isPaused;

        [HideInInspector] public float steerInput;
        [HideInInspector] public bool driftInput;
        [HideInInspector] public bool nitroInput;

        private float lateralVel;
        private float currentYaw;
        private float currentRoll;
        private float currentPitch;
        private float crashShake;
        private float hitCooldown;

        private AudioSource engineAudio;
        private AudioSource turboAudio;
        private AudioSource tireAudio;
        private AudioSource sfxAudio;
        private AudioClip chimeClip;
        private AudioClip shockClip;
        private AudioClip crashClip;

        public float CrashShake => crashShake;
        public float VisualYaw => currentYaw;

        private void Awake()
        {
            SetupAudioLayers();
        }

        public void ApplySpecAndUpgrades(CarSpec spec)
        {
            int eng = SaveSystem.GetUpgrade("engine");
            int nit = SaveSystem.GetUpgrade("nitro");
            int arm = SaveSystem.GetUpgrade("armor");

            topSpeedKmh = spec.top + (eng - 1) * 14f;
            accelKmhPerSec = spec.acc + (eng - 1) * 8f;
            nitroTopSpeedKmh = topSpeedKmh + 58f + (nit - 1) * 10f;
            shockTopSpeedKmh = spec.shock + (nit - 1) * 14f;
            laneChangeSpeed = 13.5f * spec.handling;
            driftBonusMult = spec.drift;
            maxHp = 100f + (arm - 1) * 25f;
            hp = maxHp;
        }

        private void SetupAudioLayers()
        {
            int sr = 22050;

            engineAudio = gameObject.AddComponent<AudioSource>();
            engineAudio.loop = true;
            engineAudio.volume = 0f;
            AudioClip engClip = AudioClip.Create("EngineLoop", sr, 1, sr, false);
            float[] eData = new float[sr];
            for (int i = 0; i < sr; i++)
            {
                float t = (float)i / sr;
                float f = 64f;
                eData[i] = Mathf.Clamp(
                    Mathf.Sin(2f * Mathf.PI * f * t) * 0.42f +
                    Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.28f +
                    Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.16f +
                    Mathf.Sin(2f * Mathf.PI * f * 5f * t) * 0.08f, -1f, 1f);
            }
            engClip.SetData(eData, 0);
            engineAudio.clip = engClip;
            engineAudio.Play();

            turboAudio = gameObject.AddComponent<AudioSource>();
            turboAudio.loop = true;
            turboAudio.volume = 0f;
            AudioClip tClip = AudioClip.Create("TurboLoop", sr / 2, 1, sr, false);
            float[] tData = new float[sr / 2];
            for (int i = 0; i < tData.Length; i++) tData[i] = Mathf.Sin(2f * Mathf.PI * 1180f * i / sr) * 0.35f;
            tClip.SetData(tData, 0);
            turboAudio.clip = tClip;
            turboAudio.Play();

            tireAudio = gameObject.AddComponent<AudioSource>();
            tireAudio.loop = true;
            tireAudio.volume = 0f;
            AudioClip sClip = AudioClip.Create("TireScreech", sr, 1, sr, false);
            float[] sData = new float[sr];
            for (int i = 0; i < sr; i++)
                sData[i] = Mathf.Sin(2f * Mathf.PI * 1380f * ((float)i / sr)) * 0.28f + (Random.value * 2f - 1f) * 0.24f;
            sClip.SetData(sData, 0);
            tireAudio.clip = sClip;
            tireAudio.Play();

            sfxAudio = gameObject.AddComponent<AudioSource>();
            sfxAudio.playOnAwake = false;

            chimeClip = AudioClip.Create("Chime", sr / 4, 1, sr, false);
            float[] cData = new float[sr / 4];
            for (int i = 0; i < cData.Length; i++)
            {
                float env = 1f - (float)i / cData.Length;
                cData[i] = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(680f, 1280f, (float)i / cData.Length) * i / sr) * env * 0.55f;
            }
            chimeClip.SetData(cData, 0);

            shockClip = AudioClip.Create("Shock", sr / 2, 1, sr, false);
            float[] shData = new float[sr / 2];
            for (int i = 0; i < shData.Length; i++)
            {
                float env = 1f - (float)i / shData.Length;
                shData[i] = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(220f, 920f, (float)i / shData.Length) * i / sr) * env * 0.72f;
            }
            shockClip.SetData(shData, 0);

            crashClip = AudioClip.Create("Crash", sr / 3, 1, sr, false);
            float[] kData = new float[sr / 3];
            for (int i = 0; i < kData.Length; i++)
            {
                float env = Mathf.Pow(1f - (float)i / kData.Length, 2f);
                kData[i] = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 34f, (float)i / kData.Length) * i / sr) * 0.7f + (Random.value * 2f - 1f) * 0.35f) * env;
            }
            crashClip.SetData(kData, 0);
        }

        public void PlayChime(int combo)
        {
            if (sfxAudio == null || chimeClip == null) return;
            sfxAudio.pitch = 1f + Mathf.Min(combo, 10) * 0.07f;
            sfxAudio.PlayOneShot(chimeClip, 0.55f);
        }

        public void SetNightHeadlights(bool on)
        {
            float intensity = on ? 14f : 0f;
            if (headLightL != null) headLightL.intensity = intensity;
            if (headLightR != null) headLightR.intensity = intensity;
        }

        public void ApplyImpact(float pushX, float impactKmh, bool isCop = false)
        {
            if (!isRacing || isCrashed || hitCooldown > 0f) return;
            if (isShockwave)
            {
                // Shockwave blasts traffic/cops aside with zero damage!
                crashShake = 0.45f;
                if (crashSparks != null) crashSparks.Emit(24);
                return;
            }

            hitCooldown = 0.42f;
            float dmg = Mathf.Clamp(impactKmh * (isCop ? 0.12f : 0.15f), 8f, 26f);
            hp = Mathf.Max(0f, hp - dmg);
            speedKmh = Mathf.Max(75f, speedKmh * 0.65f);
            lateralVel = pushX * 9.5f;
            crashShake = 1f;
            if (crashSparks != null) crashSparks.Emit(30);
            if (sfxAudio != null && crashClip != null)
            {
                sfxAudio.pitch = Random.Range(0.88f, 1.12f);
                sfxAudio.PlayOneShot(crashClip, 0.78f);
            }
            if (hp <= 0f) isCrashed = true;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (hitCooldown > 0f) hitCooldown -= dt;

            if (!isRacing || isPaused)
            {
                if (engineAudio != null) engineAudio.volume = Mathf.Lerp(engineAudio.volume, 0f, dt * 8f);
                if (turboAudio != null) turboAudio.volume = 0f;
                if (tireAudio != null) tireAudio.volume = 0f;
                SetEffects(false, false);
                return;
            }

            if (isCrashed)
            {
                speedKmh = Mathf.MoveTowards(speedKmh, 0f, 180f * dt);
                if (engineAudio != null) engineAudio.volume = Mathf.Lerp(engineAudio.volume, 0f, dt * 5f);
                SetEffects(false, false);
                return;
            }

            float kbSteer = Input.GetAxis("Horizontal");
            float tiltSteer = SaveSystem.SelectedSteer == SteerMode.Tilt ? Mathf.Clamp(Input.acceleration.x * 2.2f, -1f, 1f) : 0f;
            float finalSteer = Mathf.Abs(steerInput) > 0.01f ? steerInput : (Mathf.Abs(tiltSteer) > 0.04f ? tiltSteer : kbSteer);
            bool finalDrift = driftInput || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            bool finalNitro = nitroInput || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift);

            // Pressing brake cancels Shockwave (exact apex-drive-web mechanic)
            if (finalDrift && shockTime > 0f) shockTime = 0f;

            // Trigger SHOCKWAVE if Nitro is full (98%+)!
            if (finalNitro && !finalDrift && nitro >= 98f && shockTime <= 0f)
            {
                shockTime = 3.8f;
                nitro = 0f;
                crashShake = 0.6f;
                if (shockBurst != null) shockBurst.Emit(40);
                if (sfxAudio != null && shockClip != null) sfxAudio.PlayOneShot(shockClip, 0.85f);
            }

            if (shockTime > 0f)
            {
                shockTime = Mathf.Max(0f, shockTime - dt);
                isBoosting = true;
            }
            else
            {
                isBoosting = finalNitro && nitro > 1f && !finalDrift;
                if (isBoosting) nitro = Mathf.Max(0f, nitro - 20f * dt);
                else nitro = Mathf.Min(100f, nitro + (isDrifting ? 26f * driftBonusMult : 6.0f) * dt);
            }

            isDrifting = finalDrift && speedKmh > 75f && Mathf.Abs(finalSteer) > 0.12f;

            float targetLimit = isShockwave ? shockTopSpeedKmh : (isBoosting ? nitroTopSpeedKmh : topSpeedKmh);
            if (finalDrift && !isDrifting)
            {
                speedKmh = Mathf.Max(55f, speedKmh - 135f * dt);
            }
            else
            {
                float accel = (accelKmhPerSec + (isShockwave ? 145f : isBoosting ? 90f : 0f)) * (isDrifting ? 0.74f : 1f);
                float falloff = Mathf.Lerp(1.1f, 0.36f, Mathf.Clamp01(speedKmh / targetLimit));
                if (speedKmh < targetLimit) speedKmh = Mathf.Min(targetLimit, speedKmh + accel * falloff * dt);
                else speedKmh = Mathf.MoveTowards(speedKmh, targetLimit, 55f * dt);
            }

            if (speedKmh > maxSpeedReached) maxSpeedReached = speedKmh;

            float steerMult = isDrifting ? 1.28f : 1.0f;
            float targetLatVel = finalSteer * laneChangeSpeed * steerMult;
            lateralVel = Mathf.Lerp(lateralVel, targetLatVel, dt * (isDrifting ? 6.5f : 11.5f));

            float dz = (speedKmh / 3.6f) * dt;
            distanceMeters += dz;

            Vector3 pos = transform.position;
            pos.z += dz;
            pos.x += lateralVel * dt;
            pos.y = 0.02f;

            if (Mathf.Abs(pos.x) > roadHalfWidth)
            {
                pos.x = Mathf.Clamp(pos.x, -roadHalfWidth, roadHalfWidth);
                lateralVel *= -0.35f;
                speedKmh = Mathf.Max(75f, speedKmh * 0.96f);
                crashShake = Mathf.Max(crashShake, 0.25f);
                if (crashSparks != null) crashSparks.Emit(6);
            }

            transform.position = pos;
            transform.rotation = Quaternion.identity;

            float targetYaw = finalSteer * (isDrifting ? 22f : 9.5f);
            float targetRoll = -finalSteer * (isDrifting ? 6.8f : 3.2f);
            float targetPitch = isShockwave ? -3.2f : (isBoosting ? -2.2f : (finalDrift ? 1.8f : 0f));
            currentYaw = Mathf.Lerp(currentYaw, targetYaw, dt * 10f);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, dt * 10f);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, dt * 8f);

            if (visualRig != null)
                visualRig.localRotation = Quaternion.Euler(currentPitch, currentYaw, currentRoll);

            if (visualLoader != null) visualLoader.SpinWheels(speedKmh, dt);

            gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedKmh / 48f), 1, 8);
            rpmNorm = Mathf.Clamp01(0.24f + (speedKmh - (gear - 1) * 48f) / 54f);

            if (engineAudio != null)
            {
                engineAudio.volume = Mathf.Lerp(engineAudio.volume, 0.22f, dt * 6f);
                engineAudio.pitch = Mathf.Lerp(0.75f, 2.5f, rpmNorm) + (isShockwave ? 0.42f : isBoosting ? 0.26f : 0f);
            }
            if (turboAudio != null)
            {
                turboAudio.volume = Mathf.Lerp(turboAudio.volume, isBoosting ? 0.18f : 0f, dt * 6f);
                turboAudio.pitch = Mathf.Lerp(0.9f, 1.9f, rpmNorm);
            }
            if (tireAudio != null)
                tireAudio.volume = Mathf.Lerp(tireAudio.volume, isDrifting ? 0.18f : 0f, dt * 8f);

            SetEffects(isDrifting, isBoosting);

            if (tailLightMat != null && tailLightMat.HasProperty("_EmissionColor"))
                tailLightMat.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.04f) * ((finalDrift || isDrifting) ? 5.2f : 1.8f));

            crashShake = Mathf.Max(0f, crashShake - dt * 2.8f);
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
        }

        public void StartNewRun(CarSpec spec)
        {
            ApplySpecAndUpgrades(spec);
            isCrashed = false;
            isPaused = false;
            isRacing = true;
            nitro = 100f;
            shockTime = 0f;
            speedKmh = 95f;
            maxSpeedReached = 95f;
            distanceMeters = 0f;
            lateralVel = 0f;
            currentYaw = 0f;
            currentRoll = 0f;
            currentPitch = 0f;
            if (skidTrailL != null) skidTrailL.Clear();
            if (skidTrailR != null) skidTrailR.Clear();
            transform.position = new Vector3(2f, 0.02f, 0f);
            if (visualRig != null) visualRig.localRotation = Quaternion.identity;
        }

        public void EnterGaragePose()
        {
            isRacing = false;
            isPaused = false;
            isCrashed = false;
            shockTime = 0f;
            speedKmh = 0f;
            if (skidTrailL != null) skidTrailL.Clear();
            if (skidTrailR != null) skidTrailR.Clear();
            transform.position = new Vector3(0f, 0.02f, 0f);
            if (visualRig != null) visualRig.localRotation = Quaternion.identity;
        }
    }
}
