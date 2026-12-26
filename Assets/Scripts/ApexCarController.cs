using UnityEngine;

namespace ApexDrive
{
    [RequireComponent(typeof(Rigidbody))]
    public class ApexCarController : MonoBehaviour
    {
        public WheelCollider wheelFL;
        public WheelCollider wheelFR;
        public WheelCollider wheelRL;
        public WheelCollider wheelRR;

        public Transform meshFL;
        public Transform meshFR;
        public Transform meshRL;
        public Transform meshRR;

        public ParticleSystem driftSmokeL;
        public ParticleSystem driftSmokeR;
        public ParticleSystem nitroFlameL;
        public ParticleSystem nitroFlameR;
        public ParticleSystem crashSparks;
        public Material tailLightMat;

        [Header("Pro Handling")]
        public float motorTorque = 2850f;
        public float brakeTorque = 4600f;
        public float maxSteerAngle = 28f;
        public float topSpeedKmh = 325f;
        public float nitroTopSpeedKmh = 405f;
        public float nitroForce = 21500f;
        public float downforce = 82f;
        public float antiRollForce = 7600f;
        public float roadHalfWidth = 7.35f;

        [Header("Runtime State")]
        public float speedKmh;
        public int gear = 1;
        public float rpmNorm = 0.2f;
        public float nitro = 85f;
        public float hp = 100f;
        public bool isBoosting;
        public bool isDrifting;
        public bool isCrashed;
        public bool useTilt;

        [HideInInspector] public float steerInput;
        [HideInInspector] public bool driftInput;
        [HideInInspector] public bool nitroInput;
        [HideInInspector] public bool autoGas = true;

        private Rigidbody rb;
        private float crashShake;
        private AudioSource engineAudio;
        private AudioSource turboAudio;
        private AudioSource tireAudio;
        private AudioSource sfxAudio;
        private AudioClip chimeClip;
        private AudioClip crashClip;

        public float CrashShake => crashShake;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = 1360f;
            rb.linearDamping = 0.055f;
            rb.angularDamping = 1.65f;
            rb.centerOfMass = new Vector3(0f, -0.45f, 0.16f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            SetupAudioLayers();
        }

        private void SetupAudioLayers()
        {
            int sr = 22050;

            // 1. Multi-harmonic V10/Turbo engine loop
            engineAudio = gameObject.AddComponent<AudioSource>();
            engineAudio.loop = true;
            engineAudio.volume = 0.24f;
            AudioClip engClip = AudioClip.Create("EngineLoop", sr, 1, sr, false);
            float[] eData = new float[sr];
            for (int i = 0; i < sr; i++)
            {
                float t = (float)i / sr;
                float f = 62f;
                float s = Mathf.Sin(2f * Mathf.PI * f * t) * 0.42f
                        + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.28f
                        + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.17f
                        + Mathf.Sin(2f * Mathf.PI * f * 5f * t) * 0.09f;
                eData[i] = Mathf.Clamp(s, -1f, 1f);
            }
            engClip.SetData(eData, 0);
            engineAudio.clip = engClip;
            engineAudio.Play();

            // 2. High-pitch Turbo whine
            turboAudio = gameObject.AddComponent<AudioSource>();
            turboAudio.loop = true;
            turboAudio.volume = 0f;
            AudioClip tClip = AudioClip.Create("TurboLoop", sr / 2, 1, sr, false);
            float[] tData = new float[sr / 2];
            for (int i = 0; i < tData.Length; i++)
                tData[i] = Mathf.Sin(2f * Mathf.PI * 1180f * i / sr) * 0.35f;
            tClip.SetData(tData, 0);
            turboAudio.clip = tClip;
            turboAudio.Play();

            // 3. Tire drift screech (band-filtered noise)
            tireAudio = gameObject.AddComponent<AudioSource>();
            tireAudio.loop = true;
            tireAudio.volume = 0f;
            AudioClip sClip = AudioClip.Create("TireScreech", sr, 1, sr, false);
            float[] sData = new float[sr];
            for (int i = 0; i < sr; i++)
            {
                float t = (float)i / sr;
                sData[i] = (Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.3f + (Random.value * 2f - 1f) * 0.25f);
            }
            sClip.SetData(sData, 0);
            tireAudio.clip = sClip;
            tireAudio.Play();

            // 4. One-shot SFX (near-miss chime + crash thud)
            sfxAudio = gameObject.AddComponent<AudioSource>();
            sfxAudio.playOnAwake = false;

            chimeClip = AudioClip.Create("NearMissChime", sr / 4, 1, sr, false);
            float[] cData = new float[sr / 4];
            for (int i = 0; i < cData.Length; i++)
            {
                float env = 1f - (float)i / cData.Length;
                float freq = Mathf.Lerp(660f, 1180f, (float)i / cData.Length);
                cData[i] = Mathf.Sin(2f * Mathf.PI * freq * i / sr) * env * 0.55f;
            }
            chimeClip.SetData(cData, 0);

            crashClip = AudioClip.Create("CrashBoom", sr / 3, 1, sr, false);
            float[] kData = new float[sr / 3];
            for (int i = 0; i < kData.Length; i++)
            {
                float env = Mathf.Pow(1f - (float)i / kData.Length, 2f);
                float freq = Mathf.Lerp(140f, 34f, (float)i / kData.Length);
                kData[i] = (Mathf.Sin(2f * Mathf.PI * freq * i / sr) * 0.7f + (Random.value * 2f - 1f) * 0.35f) * env;
            }
            crashClip.SetData(kData, 0);
        }

        public void PlayNearMissSfx(int combo)
        {
            if (sfxAudio == null || chimeClip == null) return;
            sfxAudio.pitch = 1f + Mathf.Min(combo, 10) * 0.07f;
            sfxAudio.PlayOneShot(chimeClip, 0.55f);
        }

        private void FixedUpdate()
        {
            if (isCrashed)
            {
                ApplyBrakes(brakeTorque);
                SetParticleEmit(driftSmokeL, false);
                SetParticleEmit(driftSmokeR, false);
                SetParticleEmit(nitroFlameL, false);
                SetParticleEmit(nitroFlameR, false);
                return;
            }

            float kbSteer = Input.GetAxis("Horizontal");
            float tiltSteer = useTilt ? Mathf.Clamp(Input.acceleration.x * 2.1f, -1f, 1f) : 0f;
            float finalSteer = Mathf.Abs(steerInput) > 0.01f ? steerInput : (Mathf.Abs(tiltSteer) > 0.04f ? tiltSteer : kbSteer);
            bool finalDrift = driftInput || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            bool finalNitro = nitroInput || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift);

            float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);
            speedKmh = Mathf.Max(0f, forwardSpeed * 3.6f);

            // Razor-sharp speed-sensitive steering
            float speedFactor = Mathf.Clamp01(speedKmh / 310f);
            float currentMaxSteer = Mathf.Lerp(maxSteerAngle, 11.5f, speedFactor);
            float steerAngle = finalSteer * currentMaxSteer;

            wheelFL.steerAngle = steerAngle;
            wheelFR.steerAngle = steerAngle;

            // Nitro boost
            isBoosting = finalNitro && nitro > 1f && !finalDrift;
            if (isBoosting)
            {
                nitro = Mathf.Max(0f, nitro - 21f * Time.fixedDeltaTime);
                if (speedKmh < nitroTopSpeedKmh)
                    rb.AddForce(transform.forward * nitroForce, ForceMode.Force);
            }
            else
            {
                nitro = Mathf.Min(100f, nitro + (isDrifting ? 22f : 4.8f) * Time.fixedDeltaTime);
            }

            // Smooth controllable drift assist
            isDrifting = finalDrift && speedKmh > 62f && Mathf.Abs(finalSteer) > 0.14f;
            SetRearSidewaysStiffness(isDrifting ? 1.08f : 2.35f);

            float limit = isBoosting ? nitroTopSpeedKmh : topSpeedKmh;
            if (finalDrift && !isDrifting)
            {
                ApplyMotor(0f);
                ApplyBrakes(brakeTorque * 0.65f);
            }
            else if (autoGas || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
            {
                ApplyBrakes(0f);
                ApplyMotor(speedKmh < limit ? motorTorque : 0f);
            }
            else
            {
                ApplyMotor(0f);
                ApplyBrakes(0f);
            }

            // Downforce + Anti-Roll + Lane Stability
            rb.AddForce(-transform.up * downforce * rb.linearVelocity.magnitude, ForceMode.Force);
            ApplyAntiRoll(wheelFL, wheelFR);
            ApplyAntiRoll(wheelRL, wheelRR);

            Vector3 pos = rb.position;
            if (Mathf.Abs(pos.x) > roadHalfWidth)
            {
                pos.x = Mathf.Clamp(pos.x, -roadHalfWidth, roadHalfWidth);
                rb.position = pos;
                Vector3 vel = rb.linearVelocity;
                vel.x *= -0.22f;
                vel.z *= 0.95f;
                rb.linearVelocity = vel;
            }

            // Smooth yaw stabilization so car never spins uncontrollably
            float yawErr = Mathf.DeltaAngle(0f, rb.rotation.eulerAngles.y);
            float maxAllowedYaw = isDrifting ? 26f : 14f;
            if (Mathf.Abs(yawErr) > maxAllowedYaw)
            {
                rb.AddTorque(Vector3.up * (-yawErr * 240f), ForceMode.Force);
            }

            // Gear, RPM & Multi-Layer Audio
            gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedKmh / 48f), 1, 8);
            float gearMin = (gear - 1) * 48f;
            rpmNorm = Mathf.Clamp01(0.22f + (speedKmh - gearMin) / 55f);

            if (engineAudio != null)
                engineAudio.pitch = Mathf.Lerp(0.72f, 2.42f, rpmNorm) + (isBoosting ? 0.26f : 0f);
            if (turboAudio != null)
            {
                turboAudio.volume = Mathf.Lerp(turboAudio.volume, isBoosting ? 0.14f : 0f, Time.fixedDeltaTime * 6f);
                turboAudio.pitch = Mathf.Lerp(0.85f, 1.7f, rpmNorm);
            }
            if (tireAudio != null)
                tireAudio.volume = Mathf.Lerp(tireAudio.volume, isDrifting ? 0.18f : 0f, Time.fixedDeltaTime * 8f);

            // VFX & Tail Lights
            SetParticleEmit(driftSmokeL, isDrifting);
            SetParticleEmit(driftSmokeR, isDrifting);
            SetParticleEmit(nitroFlameL, isBoosting);
            SetParticleEmit(nitroFlameR, isBoosting);

            if (tailLightMat != null)
            {
                float intensity = (finalDrift || isDrifting) ? 4.8f : 1.6f;
                tailLightMat.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.04f) * intensity);
            }

            crashShake = Mathf.Max(0f, crashShake - Time.fixedDeltaTime * 2.5f);
            UpdateWheelVisuals();
        }

        private void SetParticleEmit(ParticleSystem ps, bool active)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.enabled = active;
        }

        private void ApplyMotor(float torque)
        {
            wheelRL.motorTorque = torque;
            wheelRR.motorTorque = torque;
            wheelFL.motorTorque = torque * 0.42f;
            wheelFR.motorTorque = torque * 0.42f;
        }

        private void ApplyBrakes(float torque)
        {
            wheelFL.brakeTorque = torque;
            wheelFR.brakeTorque = torque;
            wheelRL.brakeTorque = torque;
            wheelRR.brakeTorque = torque;
        }

        private void SetRearSidewaysStiffness(float stiffness)
        {
            WheelFrictionCurve fcL = wheelRL.sidewaysFriction;
            fcL.stiffness = stiffness;
            wheelRL.sidewaysFriction = fcL;

            WheelFrictionCurve fcR = wheelRR.sidewaysFriction;
            fcR.stiffness = stiffness;
            wheelRR.sidewaysFriction = fcR;
        }

        private void ApplyAntiRoll(WheelCollider left, WheelCollider right)
        {
            WheelHit hit;
            float travelL = 1f, travelR = 1f;
            bool gL = left.GetGroundHit(out hit);
            if (gL) travelL = (-left.transform.InverseTransformPoint(hit.point).y - left.radius) / left.suspensionDistance;
            bool gR = right.GetGroundHit(out hit);
            if (gR) travelR = (-right.transform.InverseTransformPoint(hit.point).y - right.radius) / right.suspensionDistance;

            float force = (travelL - travelR) * antiRollForce;
            if (gL) rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (gR) rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }

        private void UpdateWheelVisuals()
        {
            SyncWheel(wheelFL, meshFL);
            SyncWheel(wheelFR, meshFR);
            SyncWheel(wheelRL, meshRL);
            SyncWheel(wheelRR, meshRR);
        }

        private void SyncWheel(WheelCollider col, Transform mesh)
        {
            if (col == null || mesh == null) return;
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            mesh.position = pos;
            mesh.rotation = rot;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.gameObject.CompareTag("Traffic"))
            {
                float impact = collision.relativeVelocity.magnitude;
                if (impact > 4f)
                {
                    float dmg = Mathf.Clamp(impact * 0.65f, 5f, 26f);
                    hp = Mathf.Max(0f, hp - dmg);
                    crashShake = 1f;
                    if (crashSparks != null) crashSparks.Emit(24);
                    if (sfxAudio != null && crashClip != null)
                    {
                        sfxAudio.pitch = Random.Range(0.88f, 1.12f);
                        sfxAudio.PlayOneShot(crashClip, 0.75f);
                    }
                    if (hp <= 0f) isCrashed = true;
                }
            }
        }

        public void ResetCar()
        {
            isCrashed = false;
            hp = 100f;
            nitro = 85f;
            rb.linearVelocity = Vector3.forward * 22f;
            rb.angularVelocity = Vector3.zero;
            transform.position = new Vector3(1.9f, 0.85f, 0f);
            transform.rotation = Quaternion.identity;
        }
    }
}
