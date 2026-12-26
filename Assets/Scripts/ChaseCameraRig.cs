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

        private Camera cam;
        private Vector3 velocity;
        private float garageAngle = 35f;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 720f;

            var urpCam = gameObject.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        public void NextView() => viewIndex = (viewIndex + 1) % 3;

        private void LateUpdate()
        {
            if (target == null) return;

            if (!target.isRacing)
            {
                // Drag horizontally in center to rotate car, otherwise gentle turntable orbit!
                if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Moved)
                {
                    Touch t = Input.GetTouch(0);
                    if (t.position.x > Screen.width * 0.28f && t.position.x < Screen.width * 0.72f)
                        garageAngle += t.deltaPosition.x * 0.35f;
                }
                else
                {
                    garageAngle += Time.deltaTime * 18f;
                }

                float rad = garageAngle * Mathf.Deg2Rad;
                Vector3 orbit = new Vector3(Mathf.Sin(rad) * 6.4f, 1.95f, Mathf.Cos(rad) * 6.4f);
                transform.position = Vector3.Lerp(transform.position, target.transform.position + orbit, Time.deltaTime * 6f);
                transform.LookAt(target.transform.position + Vector3.up * 0.8f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 48f, Time.deltaTime * 5f);
                UpdateNitroFX(0f);
                return;
            }

            Vector3 offset = viewIndex == 0
                ? new Vector3(0f, 2.75f, -7.2f)
                : viewIndex == 1
                    ? new Vector3(0f, 1.85f, -5.2f)
                    : new Vector3(0f, 1.35f, 0.75f);

            float driftOffsetX = target.VisualYaw * 0.035f;
            Vector3 desired = target.transform.position + offset + new Vector3(driftOffsetX, 0f, 0f);
            if (target.CrashShake > 0.01f)
                desired += Random.insideUnitSphere * (target.CrashShake * 0.34f);

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, viewIndex == 2 ? 0.01f : 0.055f);
            Vector3 lookAt = target.transform.position + new Vector3(0f, 1.15f, 22f);
            transform.LookAt(lookAt);

            float speedRatio = Mathf.Clamp01((target.speedKmh - 120f) / 260f);
            float targetFov = 62f + speedRatio * 15f + (target.isShockwave ? 16f : target.isBoosting ? 10f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 6.5f);

            float fxStrength = target.isShockwave ? 1.0f : (target.isBoosting ? 0.65f : speedRatio * 0.25f);
            UpdateNitroFX(fxStrength);
        }

        private void UpdateNitroFX(float strength)
        {
            if (chromaticAberration != null)
                chromaticAberration.intensity.Override(Mathf.Lerp(chromaticAberration.intensity.value, strength * 0.45f, Time.deltaTime * 8f));
            if (motionBlur != null)
                motionBlur.intensity.Override(Mathf.Lerp(motionBlur.intensity.value, strength * 0.40f, Time.deltaTime * 8f));
        }
    }
}
