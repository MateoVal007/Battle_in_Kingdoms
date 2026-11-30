using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Lightweight runtime visual driver for Humanoid Universal Animation Library heroes (Character 3 & 4).
    public sealed class ShootEmUpHumanoidVisual : MonoBehaviour
    {
        public HeroArchetype archetype = HeroArchetype.AgileAnimal;
        public Animator animator;
        public Transform leftWing;
        public Transform rightWing;
        public Quaternion leftWingRest = Quaternion.identity;
        public Quaternion rightWingRest = Quaternion.identity;
        public float facingYawOffset = 0f;

        bool cachedRest;

        void Awake()
        {
            CacheWingRest();
        }

        public void CacheWingRest()
        {
            if (cachedRest) return;
            if (leftWing) leftWingRest = leftWing.localRotation;
            if (rightWing) rightWingRest = rightWing.localRotation;
            cachedRest = true;
        }

        public void AnimateWings(bool flyingOrGliding, float moveIntensity)
        {
            if (!leftWing && !rightWing) return;
            CacheWingRest();

            float freq = flyingOrGliding ? 11.5f : 2.6f;
            float amp = flyingOrGliding ? 28f : (5f + moveIntensity * 4f);
            float phase = Mathf.Sin(Time.time * freq) * amp;
            float sweep = flyingOrGliding ? -12f : 0f;

            if (leftWing)
                leftWing.localRotation = leftWingRest * Quaternion.Euler(0f, phase + sweep, phase * 0.25f);
            if (rightWing)
                rightWing.localRotation = rightWingRest * Quaternion.Euler(0f, -phase - sweep, -phase * 0.25f);
        }
    }
}
