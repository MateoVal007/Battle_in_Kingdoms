using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public sealed class ShootEmUpCamera : MonoBehaviour
    {
        public ShootEmUpManager manager;
        public Camera Cam { get; private set; }

        void Awake() => Cam = GetComponent<Camera>();

        void LateUpdate()
        {
            if (!manager || !Cam) return;

            Vector3 targetPos;
            float targetFov;

            if (manager.Mode == LevelMode.Flight || manager.Mode == LevelMode.TransitionToFlight)
            {
                // Forgotten Worlds wide panoramic auto-scroll framing
                targetPos = new Vector3(manager.ScrollX, manager.FlightBaseY, -21.5f);
                targetFov = 36f;
            }
            else
            {
                // Shared framing for active heroes on foot (adapts slightly closer in closed Legendary Wings chamber)
                Vector3 focus = ComputeHeroesCenter();
                bool inChamber = focus.x >= 228f && focus.x <= 320f;
                float camY = inChamber ? Mathf.Clamp(focus.y + 1.4f, 4.2f, 7.6f) : Mathf.Max(4.2f, focus.y + 2.4f);
                float camZ = inChamber ? -17.5f : -19.5f;
                targetPos = new Vector3(focus.x + 1.2f, camY, camZ);
                targetFov = inChamber ? 38f : 35f;
            }

            transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * 6.5f);
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(3f, 0f, 0f), Time.deltaTime * 6.5f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, Time.deltaTime * 5f);
        }

        Vector3 ComputeHeroesCenter()
        {
            // In local mode, frame the actively controlled hero cleanly (inactive partner stays parked without pulling camera!)
            if (!manager.IsOnlineSession)
            {
                var active = manager.heroes[manager.ActiveLocalHero];
                if (active) return active.transform.position;
            }

            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (var h in manager.heroes)
            {
                if (!h || h.IsDown) continue;
                sum += h.transform.position;
                count++;
            }
            if (count > 0) return sum / count;
            var fallback = manager.heroes[manager.ActiveLocalHero];
            return fallback ? fallback.transform.position : Vector3.zero;
        }
    }
}
