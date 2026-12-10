using UnityEngine;

namespace Kingdoms.Survival
{
    [RequireComponent(typeof(Camera))]
    public sealed class SurvivalCamera : MonoBehaviour
    {
        public SurvivalArena arena;
        public float minimumDistance = 15.5f, maximumDistance = 42f, padding = 2.4f;
        public float fittedDistance;
        Camera view;
        Vector3 focus;
        bool initialized;
        // Comfortable lower-pitched indoor angle so players stay crisp and camera NEVER tilts steeply downward!
        readonly Vector3 offset = new Vector3(0f, 0.39f, -0.920f).normalized;

        // Interior hall clamping bounds kept cleanly inside the 3D grey fortress stone walls and below the oak ceiling beams
        const float MinCamX = -27.2f, MaxCamX = 27.2f;
        const float MinCamY = 5.2f,   MaxCamY = 18.5f;
        const float MinCamZ = -52.6f, MaxCamZ = 15.8f;
        const float MinFocusZ = -39.0f;

        void Awake() { view = GetComponent<Camera>(); }
        void LateUpdate() { Fit(Time.deltaTime); }

        public void Fit(float dt, bool immediate = false)
        {
            if (!view) view = GetComponent<Camera>();
            if (!arena || arena.heroes == null || arena.heroes.Length != 2) return;

            var h0 = arena.heroes[0];
            var h1 = arena.heroes[1];
            var a = h0.transform.position;
            var b = h1.transform.position;

            // If one player is down, frame closer around the living player until revived
            Vector3 center = (h0.Down && !h1.Down) ? b + Vector3.up * 1.1f
                           : (h1.Down && !h0.Down) ? a + Vector3.up * 1.1f
                           : (a + b) * 0.5f + Vector3.up * 1.1f;
            center.z = Mathf.Max(center.z, MinFocusZ);

            focus = immediate || !initialized ? center : Vector3.Lerp(focus, center, 1f - Mathf.Exp(-6.5f * dt));
            initialized = true;

            var rotation = Quaternion.LookRotation(-offset, Vector3.up);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = -offset;
            float tangent = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);

            // Zoom noticeably closer when both heroes stand near each other!
            float pairSep = Vector3.Distance(a, b);
            float dynamicMin = Mathf.Lerp(13.5f, minimumDistance, Mathf.Clamp01((pairSep - 3f) / 8f));
            float desired = dynamicMin;

            foreach (var p in new[] { a, b, a + Vector3.up * 2f, b + Vector3.up * 2f })
            {
                var d = p - focus;
                float depth = Vector3.Dot(d, forward);
                desired = Mathf.Max(
                    desired,
                    (Mathf.Abs(Vector3.Dot(d, right)) + padding) / (tangent * view.aspect * 0.88f) - depth,
                    (Mathf.Abs(Vector3.Dot(d, up)) + padding) / (tangent * 0.68f) - depth
                );
            }

            desired = Mathf.Clamp(desired, 13.5f, maximumDistance);
            fittedDistance = immediate || desired > fittedDistance || fittedDistance < 1f
                ? desired
                : Mathf.Lerp(fittedDistance, desired, 1f - Mathf.Exp(-2.8f * dt));

            Vector3 camPos = focus + offset * fittedDistance;
            camPos.x = Mathf.Clamp(camPos.x, MinCamX, MaxCamX);
            camPos.y = Mathf.Clamp(camPos.y, MinCamY, MaxCamY);
            camPos.z = Mathf.Clamp(camPos.z, MinCamZ, MaxCamZ);

            transform.position = camPos;
            // Smoothly aim at focus from clamped indoor position so players always stay centered inside the hall
            Vector3 lookDir = (focus - camPos).normalized;
            transform.rotation = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir, Vector3.up) : rotation;
        }
    }
}
