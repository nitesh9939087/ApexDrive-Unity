using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    public class ChaseCameraRig : MonoBehaviour
    {
        public ApexCarController target;
        public ChromaticAberration chromaticAberration;
        public MotionBlur motionBlur;
        public int viewIndex;
        public readonly string[] viewNames = { "CHASE", "LOW", "HOOD", "WIDE" };

        private Camera cam;
        private Vector3 velocity;
        private float garageAngle = 35f;
        private float currentDutch;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            cam.nearClipPlane = 0.22f;
            cam.farClipPlane = 760f;

            var urpCam = gameObject.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        public void NextView() => viewIndex = (viewIndex + 1) % 4;

        private void LateUpdate()
        {
            if (target == null) return;

            if (!target.isRacing)
            {
                if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Moved)
                {
                    Touch t = Input.GetTouch(0);
                    if (t.position.x > Screen.width * 0.25f && t.position.x < Screen.width * 0.75f)
                        garageAngle += t.deltaPosition.x * 0.38f;
                }
                else
                {
                    garageAngle += Time.deltaTime * 20f;
                }

                float rad = garageAngle * Mathf.Deg2Rad;
                Vector3 orbit = new Vector3(Mathf.Sin(rad) * 6.0f, 1.80f, Mathf.Cos(rad) * 6.0f);
                transform.position = Vector3.Lerp(transform.position, target.transform.position + orbit, Time.deltaTime * 6f);
                transform.LookAt(target.transform.position + Vector3.up * 0.78f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 46f, Time.deltaTime * 5f);
                UpdateNitroFX(0f);
                return;
            }

            float speedRatio = Mathf.Clamp01((target.speedKmh - 100f) / 260f);

            Vector3 offset;
            if (viewIndex == 0)
                offset = new Vector3(0f, Mathf.Lerp(2.60f, 2.15f, speedRatio), Mathf.Lerp(-6.9f, -6.1f, speedRatio));
            else if (viewIndex == 1)
                offset = new Vector3(0f, 1.55f, -4.85f);
            else if (viewIndex == 2)
                offset = new Vector3(0f, 1.32f, 0.80f);
            else
                offset = new Vector3(0f, 3.85f, -9.2f);

            float driftSwingX = target.VisualYaw * 0.048f;
            float airDropY = target.isAirborne ? -0.35f : 0f;
            Vector3 desired = target.transform.position + offset + new Vector3(driftSwingX, airDropY - target.landingPunch * 0.35f, 0f);

            if (target.CrashShake > 0.01f)
                desired += Random.insideUnitSphere * (target.CrashShake * 0.36f);

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, viewIndex == 2 ? 0.008f : 0.048f);

            Vector3 lookAt = target.transform.position + new Vector3(target.VisualYaw * 0.04f, 1.12f, 24f);
            transform.LookAt(lookAt);

            // Dynamic Asphalt-style Dutch angle roll when drifting
            float targetDutch = -target.VisualRoll * 0.45f;
            currentDutch = Mathf.Lerp(currentDutch, targetDutch, Time.deltaTime * 7f);
            transform.rotation *= Quaternion.Euler(0f, 0f, currentDutch);

            float targetFov = (viewIndex == 1 ? 68f : 63f) + speedRatio * 15f + (target.isShockwave ? 16f : target.isBoosting ? 10f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 7f);

            float fxStrength = target.isShockwave ? 1.0f : (target.isBoosting ? 0.65f : speedRatio * 0.25f);
            UpdateNitroFX(fxStrength);
        }

        private void UpdateNitroFX(float strength)
        {
            if (chromaticAberration != null)
                chromaticAberration.intensity.Override(Mathf.Lerp(chromaticAberration.intensity.value, strength * 0.50f, Time.deltaTime * 8f));
            if (motionBlur != null)
                motionBlur.intensity.Override(Mathf.Lerp(motionBlur.intensity.value, strength * 0.45f, Time.deltaTime * 8f));
        }
    }
}
