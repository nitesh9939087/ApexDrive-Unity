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
            cam.farClipPlane = 820f;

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
                    if (t.position.x > Screen.width * 0.24f && t.position.x < Screen.width * 0.76f)
                        garageAngle += t.deltaPosition.x * 0.38f;
                }
                else
                {
                    garageAngle += Time.deltaTime * 20f;
                }

                float rad = garageAngle * Mathf.Deg2Rad;
                Vector3 orbit = new Vector3(Mathf.Sin(rad) * 5.8f, 1.75f, Mathf.Cos(rad) * 5.8f);
                transform.position = Vector3.Lerp(transform.position, target.transform.position + orbit, Time.deltaTime * 6f);
                transform.LookAt(target.transform.position + Vector3.up * 0.76f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 46f, Time.deltaTime * 5f);
                UpdateNitroFX(0f);
                return;
            }

            float speedRatio = Mathf.Clamp01((target.speedKmh - 100f) / 260f);

            // Follow the car's local curved highway orientation!
            Vector3 fwd = target.transform.forward;
            Vector3 right = target.transform.right;

            float backDist = viewIndex == 0 ? Mathf.Lerp(6.8f, 6.0f, speedRatio)
                           : viewIndex == 1 ? 4.75f
                           : viewIndex == 2 ? -0.80f
                           : 9.2f;
            float upDist   = viewIndex == 0 ? Mathf.Lerp(2.55f, 2.10f, speedRatio)
                           : viewIndex == 1 ? 1.52f
                           : viewIndex == 2 ? 1.32f
                           : 3.85f;

            float driftSwing = target.VisualYaw * 0.048f;
            float airDrop = target.isAirborne ? -0.35f : 0f;

            Vector3 desired = target.transform.position - fwd * backDist + Vector3.up * (upDist + airDrop - target.landingPunch * 0.35f) + right * driftSwing;

            if (target.CrashShake > 0.01f)
                desired += Random.insideUnitSphere * (target.CrashShake * 0.36f);

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, viewIndex == 2 ? 0.008f : 0.045f);

            Vector3 lookAt = target.transform.position + fwd * 26f + Vector3.up * 1.15f + right * (target.VisualYaw * 0.04f);
            transform.LookAt(lookAt);

            float targetDutch = -target.VisualRoll * 0.48f;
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
