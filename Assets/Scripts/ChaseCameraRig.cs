using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    public class ChaseCameraRig : MonoBehaviour
    {
        public ApexCarController target;
        public int viewIndex;

        private Camera cam;
        private Vector3 velocity;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 680f;

            var urpCam = gameObject.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        public void NextView() => viewIndex = (viewIndex + 1) % 3;

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 offset = viewIndex == 0
                ? new Vector3(0f, 3.05f, -7.6f)
                : viewIndex == 1
                    ? new Vector3(0f, 1.85f, -5.5f)
                    : new Vector3(0f, 1.32f, 0.55f);

            Vector3 desired = target.transform.position + target.transform.TransformDirection(offset);
            if (target.CrashShake > 0.01f)
                desired += Random.insideUnitSphere * (target.CrashShake * 0.36f);

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, viewIndex == 2 ? 0.02f : 0.08f);
            Vector3 lookAt = target.transform.position + target.transform.forward * 15f + Vector3.up * 1.1f;
            transform.LookAt(lookAt);

            float speedRatio = Mathf.Clamp01((target.speedKmh - 140f) / 230f);
            float targetFov = 62f + speedRatio * 15f + (target.isBoosting ? 11f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 6.5f);
        }
    }
}
