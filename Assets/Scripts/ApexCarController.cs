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

        public float topSpeedKmh = 285f;
        public float nitroTopSpeedKmh = 355f;
        public float shockTopSpeedKmh = 395f;
        public float accelKmhPerSec = 80f;
        public float laneChangeSpeed = 14.0f;
        public float driftBonusMult = 1.0f;
        public float roadHalfWidth = 6.7f;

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
        public bool soundMuted;

        public float CrashShake => crashShake;
        public float VisualYaw => currentYaw;

        [HideInInspector] public float inputSteer;
        [HideInInspector] public bool inputBrake;
        [HideInInspector] public bool inputDrift;
        [HideInInspector] public bool inputNitro;

        private float lateralVel;
        private float currentYaw;
        private float currentRoll;
        private float currentPitch;
        private float crashShake;

        private AudioSource engineAudio;
        private AudioSource driftAudio;
        private AudioSource nitroAudio;
        private AudioSource sfxAudio;
        private AudioClip crashClip;
        private AudioClip chimeClip;

        private void Awake()
        {
            SetupAudioLayers();
        }

        public void ToggleSound()
        {
            soundMuted = !soundMuted;
            AudioListener.volume = soundMuted ? 0f : 1f;
        }

        public void ApplySpecAndUpgrades(CarSpec spec)
        {
            int eng = SaveSystem.GetUpgrade("eng");
            int trb = SaveSystem.GetUpgrade("trb");
            int nos = SaveSystem.GetUpgrade("nos");

            topSpeedKmh = spec.top + (eng - 1) * 14f;
            accelKmhPerSec = spec.acc + (trb - 1) * 8f;
            laneChangeSpeed = 13.5f * spec.handling;
            driftBonusMult = spec.drift;
            nitroTopSpeedKmh = topSpeedKmh + 58f + (nos - 1) * 9f;
            shockTopSpeedKmh = spec.shock + (eng - 1) * 10f + (nos - 1) * 8f;
        }

        private void SetupAudioLayers()
        {
            int sr = 22050;
            AudioClip engClip = AudioClip.Create("Engine", sr * 2, 1, sr, false);
            float[] engData = new float[sr * 2];
            for (int i = 0; i < engData.Length; i++)
            {
                float t = i / (float)sr;
                float f = 68f;
                engData[i] = Mathf.Clamp(
                    Mathf.Sin(2f * Mathf.PI * f * t) * 0.42f +
                    Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.28f +
                    Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.14f +
                    Mathf.Sin(2f * Mathf.PI * f * 0.5f * t) * 0.16f, -0.95f, 0.95f);
            }
            engClip.SetData(engData, 0);
            engineAudio = gameObject.AddComponent<AudioSource>();
            engineAudio.clip = engClip;
            engineAudio.loop = true;
            engineAudio.volume = 0.22f;
            engineAudio.Play();

            AudioClip scrClip = AudioClip.Create("Drift", sr, 1, sr, false);
            float[] scrData = new float[sr];
            for (int i = 0; i < scrData.Length; i++)
                scrData[i] = Random.Range(-0.4f, 0.4f) + Mathf.Sin(2f * Mathf.PI * 950f * (i / (float)sr)) * 0.2f;
            scrClip.SetData(scrData, 0);
            driftAudio = gameObject.AddComponent<AudioSource>();
            driftAudio.clip = scrClip;
            driftAudio.loop = true;
            driftAudio.volume = 0f;
            driftAudio.Play();

            AudioClip nitClip = AudioClip.Create("Nitro", sr, 1, sr, false);
            float[] nitData = new float[sr];
            for (int i = 0; i < nitData.Length; i++)
                nitData[i] = Random.Range(-0.5f, 0.5f) + Mathf.Sin(2f * Mathf.PI * 145f * (i / (float)sr)) * 0.4f;
            nitClip.SetData(nitData, 0);
            nitroAudio = gameObject.AddComponent<AudioSource>();
            nitroAudio.clip = nitClip;
            nitroAudio.loop = true;
            nitroAudio.volume = 0f;
            nitroAudio.Play();

            crashClip = AudioClip.Create("Crash", sr / 2, 1, sr, false);
            float[] cData = new float[sr / 2];
            for (int i = 0; i < cData.Length; i++)
                cData[i] = Random.Range(-0.9f, 0.9f) * Mathf.Pow(1f - (float)i / cData.Length, 2f);
            crashClip.SetData(cData, 0);

            chimeClip = AudioClip.Create("Chime", sr / 4, 1, sr, false);
            float[] chData = new float[sr / 4];
            for (int i = 0; i < chData.Length; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Pow(1f - (float)i / chData.Length, 1.5f);
                chData[i] = (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1320f * t)) * 0.35f * env;
            }
            chimeClip.SetData(chData, 0);

            sfxAudio = gameObject.AddComponent<AudioSource>();
            sfxAudio.volume = 0.55f;
        }

        public void PlayChime(int combo)
        {
            if (sfxAudio == null || chimeClip == null) return;
            sfxAudio.pitch = Mathf.Clamp(0.95f + combo * 0.08f, 0.95f, 1.85f);
            sfxAudio.PlayOneShot(chimeClip, 0.5f);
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
                crashShake = Mathf.Max(crashShake, 0.4f);
                if (crashSparks != null) crashSparks.Play();
                return;
            }

            float dmg = isCop ? 10f : Mathf.Clamp(impactKmh * 0.24f, 10f, 34f);
            hp = Mathf.Max(0f, hp - dmg);
            speedKmh = Mathf.Max(55f, speedKmh * (isCop ? 0.86f : 0.65f));
            lateralVel += pushX * 8f;
            crashShake = 0.8f;

            if (crashSparks != null) crashSparks.Play();
            if (sfxAudio != null && crashClip != null)
            {
                sfxAudio.pitch = Random.Range(0.92f, 1.08f);
                sfxAudio.PlayOneShot(crashClip, 0.7f);
            }

            if (hp <= 0f)
            {
                isCrashed = true;
                SetEffects(false, false);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (!isRacing || isPaused)
            {
                if (engineAudio != null) { engineAudio.pitch = 0.72f; engineAudio.volume = isPaused ? 0f : 0.06f; }
                if (driftAudio != null) driftAudio.volume = 0f;
                if (nitroAudio != null) nitroAudio.volume = 0f;
                return;
            }

            if (isCrashed)
            {
                speedKmh = Mathf.MoveTowards(speedKmh, 0f, 110f * dt);
                transform.position += Vector3.forward * (speedKmh / 3.6f) * dt;
                crashShake = Mathf.MoveTowards(crashShake, 0f, dt * 1.5f);
                if (engineAudio != null) engineAudio.volume = Mathf.Lerp(engineAudio.volume, 0f, dt * 4f);
                if (driftAudio != null) driftAudio.volume = 0f;
                if (nitroAudio != null) nitroAudio.volume = 0f;
                return;
            }

            float steer = inputSteer;
            if (Mathf.Abs(steer) < 0.01f)
            {
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steer -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steer += 1f;
                if (SaveSystem.SelectedSteer == SteerMode.Tilt)
                    steer = Mathf.Clamp(Input.acceleration.x * 2.5f, -1f, 1f);
            }

            bool braking = inputBrake || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            bool drifting = (inputDrift || Input.GetKey(KeyCode.Space)) && speedKmh > 65f;
            bool wantNitro = inputNitro || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.N);

            if (braking && shockTime > 0f) shockTime = 0f;

            if (wantNitro && shockTime <= 0f && nitro >= 99.5f)
            {
                shockTime = 4.5f;
                nitro = 100f;
                crashShake = Mathf.Max(crashShake, 0.32f);
                if (shockBurst != null) shockBurst.Play();
            }

            if (shockTime > 0f)
            {
                shockTime = Mathf.Max(0f, shockTime - dt);
                nitro = (shockTime / 4.5f) * 100f;
                isBoosting = true;
            }
            else if (wantNitro && nitro > 2f)
            {
                isBoosting = true;
                nitro = Mathf.Max(0f, nitro - 24f * dt);
            }
            else
            {
                isBoosting = false;
                float recharge = (drifting && Mathf.Abs(steer) > 0.1f) ? (18f * driftBonusMult) : 4.2f;
                nitro = Mathf.Min(100f, nitro + recharge * dt);
            }

            isDrifting = drifting && Mathf.Abs(steer) > 0.08f;

            float maxTarget = isShockwave ? shockTopSpeedKmh : (isBoosting ? nitroTopSpeedKmh : topSpeedKmh);
            if (braking)
                speedKmh = Mathf.MoveTowards(speedKmh, 45f, 190f * dt);
            else if (isDrifting)
                speedKmh = Mathf.MoveTowards(speedKmh, maxTarget * 0.90f, accelKmhPerSec * 0.72f * dt);
            else
            {
                float mult = isShockwave ? 2.4f : (isBoosting ? 1.8f : 1.0f);
                speedKmh = Mathf.MoveTowards(speedKmh, maxTarget, accelKmhPerSec * mult * dt);
            }

            if (speedKmh > maxSpeedReached) maxSpeedReached = speedKmh;

            float steerSpeed = laneChangeSpeed * (isDrifting ? 1.22f : 1.0f);
            lateralVel = Mathf.Lerp(lateralVel, steer * steerSpeed, dt * (isDrifting ? 5.5f : 11f));

            float forwardStep = (speedKmh / 3.6f) * dt;
            distanceMeters += forwardStep;

            Vector3 pos = transform.position;
            pos.x += lateralVel * dt;
            pos.z += forwardStep;
            if (Mathf.Abs(pos.x) > roadHalfWidth)
            {
                pos.x = Mathf.Sign(pos.x) * roadHalfWidth;
                lateralVel *= -0.28f;
            }
            transform.position = pos;

            float targetYaw = steer * (isDrifting ? 22f : 8.5f);
            float targetRoll = -steer * (isDrifting ? 7.5f : 3.2f);
            float targetPitch = braking ? 3.2f : (isBoosting ? -2.8f : 0f);

            currentYaw = Mathf.Lerp(currentYaw, targetYaw, dt * 10f);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, dt * 10f);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, dt * 8f);
            if (visualRig != null)
                visualRig.localRotation = Quaternion.Euler(currentPitch, currentYaw, currentRoll);

            if (visualLoader != null) visualLoader.SpinWheels(speedKmh, dt);

            gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedKmh / 54f), 1, 6);
            rpmNorm = Mathf.Clamp01((speedKmh - (gear - 1) * 54f) / 60f);

            if (engineAudio != null)
            {
                engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, 0.78f + rpmNorm * 1.4f + (isShockwave ? 0.3f : 0f), dt * 9f);
                engineAudio.volume = 0.24f;
            }
            if (driftAudio != null) driftAudio.volume = Mathf.Lerp(driftAudio.volume, isDrifting ? 0.18f : 0f, dt * 8f);
            if (nitroAudio != null)
            {
                nitroAudio.volume = Mathf.Lerp(nitroAudio.volume, isBoosting ? (isShockwave ? 0.34f : 0.22f) : 0f, dt * 8f);
                nitroAudio.pitch = isShockwave ? 1.4f : 1.05f;
            }

            if (tailLightMat != null)
            {
                Color em = braking ? new Color(1f, 0.05f, 0.02f) * 6.0f
                         : isShockwave ? new Color(0.95f, 0.12f, 1f) * 5.2f
                         : new Color(1f, 0.08f, 0.04f) * 2.2f;
                tailLightMat.SetColor("_EmissionColor", em);
            }

            SetEffects(isDrifting, isBoosting);
            crashShake = Mathf.MoveTowards(crashShake, 0f, dt * 1.9f);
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
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;
            lateralVel = 0f;
            currentYaw = 0f;
            currentRoll = 0f;
            currentPitch = 0f;
            speedKmh = 90f;
            maxSpeedReached = 90f;
            distanceMeters = 0f;
            nitro = 55f;
            shockTime = 0f;
            hp = maxHp;
            isCrashed = false;
            isPaused = false;
            isRacing = true;
            if (visualRig != null) visualRig.localRotation = Quaternion.identity;
            SetEffects(false, false);
        }

        public void EnterGaragePose()
        {
            Time.timeScale = 1f;
            isRacing = false;
            isPaused = false;
            isCrashed = false;
            speedKmh = 0f;
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;
            if (visualRig != null) visualRig.localRotation = Quaternion.identity;
            SetEffects(false, false);
        }
    }
}
