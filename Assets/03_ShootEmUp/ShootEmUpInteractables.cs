using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public enum ModeGateKind
    {
        FlightStart,
        LandingZone,
        ExitGoal
    }

    public enum PickupKind
    {
        Health,
        ExtraLife,
        Armor,
        PowerBoost,
        Star,
        AnimalLife,
        ValkyrieLife
    }

    // Legendary Wings vertical climbable ladder connecting stacked chamber tiers.
    // Note: ShootEmUpModeGate and ShootEmUpPickup live in their own matching .cs files
    // so Unity always serializes every MonoBehaviour with a valid script GUID in standalone builds!
    public sealed class ShootEmUpLadder : MonoBehaviour
    {
        public float halfWidth = 0.85f;
        public float height = 3.8f;
        public Collider topPlatformCollider;

        public float BottomY => transform.position.y;
        public float TopY => transform.position.y + height;

        void Start()
        {
            EnsureTopLandingPlatform();
        }

        public void EnsureTopLandingPlatform()
        {
            if (topPlatformCollider) return;
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "Plataforma superior escalera";
            deck.transform.SetParent(transform, false);
            float deckTopY = height - 0.175f;
            deck.transform.localPosition = new Vector3(0f, deckTopY - 0.14f, 0f);
            deck.transform.localScale = new Vector3(4.1f, 0.28f, 3.2f);
            var r = deck.GetComponent<Renderer>();
            if (r)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", new Color(0.24f, 0.34f, 0.44f));
                mat.SetFloat("_Metallic", 0.55f);
                mat.SetFloat("_Smoothness", 0.45f);
                r.sharedMaterial = mat;
            }
            topPlatformCollider = deck.GetComponent<Collider>();
        }

        public bool Contains(Vector3 heroFootPos)
        {
            return Mathf.Abs(heroFootPos.x - transform.position.x) <= halfWidth
                && heroFootPos.y >= BottomY - 0.35f
                && heroFootPos.y <= TopY + 0.30f;
        }
    }
}
