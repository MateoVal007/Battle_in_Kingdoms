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
                float camX = Mathf.Clamp(focus.x + 1.2f, 12.2f, 825f);
                targetPos = new Vector3(camX, camY, camZ);
                targetFov = inChamber ? 38f : 35f;
            }

            transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * 6.5f);
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(3f, 0f, 0f), Time.deltaTime * 6.5f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, Time.deltaTime * 5f);
        }

        Vector3 ComputeHeroesCenter()
        {
            // OnFoot mode ALWAYS follows each player's own local character independently (just like Level 1!),
            // falling back to the surviving partner only if the local hero is down.
            int idx = Mathf.Clamp(manager.ActiveLocalHero, 0, manager.heroes.Length - 1);
            var localHero = manager.heroes[idx];
            if (localHero && !localHero.IsDown)
                return localHero.transform.position;

            var partner = manager.heroes[1 - idx];
            if (partner && !partner.IsDown)
                return partner.transform.position;

            return localHero ? localHero.transform.position : Vector3.zero;
        }
    }
}
