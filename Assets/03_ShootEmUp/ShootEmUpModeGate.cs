using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Safe mode-transition portal (OnFoot <-> Forgotten Worlds 360 Flight) or Level Exit.
    public sealed class ShootEmUpModeGate : MonoBehaviour
    {
        public ModeGateKind kind = ModeGateKind.FlightStart;
        public float triggerHalfWidth = 1.05f;
        public float triggerHeight = 2.45f;
        public float flightEndX = 208f;
        public float flightBaseY = 5.4f;
        public bool setsCheckpoint = true;
        public Transform visualRing;
        public GameObject onFootStopperWall;

        bool triggered;

        public void ResetGate()
        {
            triggered = false;
            if (onFootStopperWall) onFootStopperWall.SetActive(true);
        }

        void Update()
        {
            if (visualRing) visualRing.Rotate(0f, 0f, 80f * Time.deltaTime);

            var manager = ShootEmUpManager.Instance;
            if (!manager) return;

            if (onFootStopperWall)
                onFootStopperWall.SetActive(manager.Mode == LevelMode.OnFoot);

            if (triggered || manager.externalClientMode) return;
            if (kind == ModeGateKind.LandingZone)
            {
                if (manager.Mode != LevelMode.Flight) return;
                if (manager.ScrollX < transform.position.x - 11f) return;
                foreach (var h in manager.heroes)
                {
                    if (!h || h.IsDown) continue;
                    if (Mathf.Abs(h.transform.position.x - transform.position.x) <= 2.4f)
                    {
                        triggered = true;
                        manager.BeginTransitionToFoot(transform.position, setsCheckpoint);
                        break;
                    }
                }
                return;
            }
            if (manager.Mode != LevelMode.OnFoot) return;

            // Never allow entering Punto de Vuelo 02 while the chamber exit door directly in front of it is still locked!
            if (kind == ModeGateKind.FlightStart && manager.chamberGate && manager.chamberGate.gameObject.activeSelf)
            {
                float gateX = manager.chamberGate.position.x;
                if (transform.position.x >= gateX - 2f && transform.position.x <= gateX + 14f)
                    return;
            }

            // Tight, deliberate portal ring overlap so walking nearby NEVER accidentally launches flight!
            float halfW = Mathf.Min(triggerHalfWidth, 1.05f);
            float maxH = Mathf.Min(triggerHeight, 2.45f);

            foreach (var h in manager.heroes)
            {
                if (!h || h.IsDown) continue;
                Vector3 p = h.transform.position;
                bool inZone = Mathf.Abs(p.x - transform.position.x) <= halfW
                    && p.y >= transform.position.y - 0.35f
                    && p.y <= transform.position.y + maxH;

                if (inZone)
                {
                    triggered = true;
                    if (onFootStopperWall) onFootStopperWall.SetActive(false);
                    if (kind == ModeGateKind.FlightStart)
                        manager.BeginTransitionToFlight(transform.position.x + 2f, flightEndX, flightBaseY);
                    else if (kind == ModeGateKind.ExitGoal)
                        manager.RequestVictorySequence();
                    break;
                }
            }
        }
    }
}
