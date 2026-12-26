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
        public readonly string[] viewNames = { "CHASE", "LOW", "HOOD" };

        private Camera cam;
        private Vector3 velocity;
        private float garageAngle = 32f;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            cam.nearClipPlane = 0.22f;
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
                // Swipe upper half of portrait screen to rotate 3D car
                if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Moved)
                {
                    Touch t = Input.GetTouch(0);
                    if (t.position.y > Screen.height * 0.42f && t.position.y < Screen.height * 0.88f)
                        garageAngle += t.deltaPosition.x * 0.42f;
                }
                else
                {
                    garageAngle += Time.deltaTime * 18f;
                }

                float rad = garageAngle * Mathf.Deg2Rad;
                // Positioned nicely in upper-middle of portrait screen above bottom menu sheet
                Vector3 orbit = new Vector3(Mathf.Sin(rad) * 7.6f, 2.25f, Mathf.Cos(rad) * 7.6f);
                transform.position = Vector3.Lerp(transform.position, target.transform.position + orbit, Time.deltaTime * 6f);
                transform.LookAt(target.transform.position + Vector3.up * 0.25f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 52f, Time.deltaTime * 5f);
                UpdateNitroFX(0f);
                return;
            }

            // Portrait-tuned camera offsets so all 4 lanes + car + city buildings frame cleanly!
            Vector3 offset = viewIndex == 0
                ? new Vector3(0f, 3.25f, -8.4f)
                : viewIndex == 1
                    ? new Vector3(0f, 2.05f, -6.2f)
                    : new Vector3(0f, 1.38f, 0.78f);

            float driftOffsetX = target.VisualYaw * 0.032f;
            Vector3 desired = target.transform.position + offset + new Vector3(driftOffsetX, 0f, 0f);
            if (target.CrashShake > 0.01f)
                desired += Random.insideUnitSphere * (target.CrashShake * 0.30f);

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, viewIndex == 2 ? 0.01f : 0.055f);
            Vector3 lookAt = target.transform.position + new Vector3(0f, 1.05f, 22f);
            transform.LookAt(lookAt);

            float speedRatio = Mathf.Clamp01((target.speedKmh - 110f) / 260f);
            float targetFov = 70f + speedRatio * 12f + (target.isShockwave ? 14f : target.isBoosting ? 8f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 6.5f);

            float fxStrength = target.isShockwave ? 1.0f : (target.isBoosting ? 0.6f : speedRatio * 0.2f);
            UpdateNitroFX(fxStrength);
        }

        private void UpdateNitroFX(float strength)
        {
            if (chromaticAberration != null)
                chromaticAberration.intensity.Override(Mathf.Lerp(chromaticAberration.intensity.value, strength * 0.42f, Time.deltaTime * 8f));
            if (motionBlur != null)
                motionBlur.intensity.Override(Mathf.Lerp(motionBlur.intensity.value, strength * 0.35f, Time.deltaTime * 8f));
        }
    }
}
