using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Real Play-Mode automated verifier + screenshot capture (only spawned when requested by ShootEmUpVerifyRequest).
    public sealed class ShootEmUpSmoke : MonoBehaviour
    {
        public string reportPath;
        public string shotsFolder;

        readonly List<string> checks = new List<string>();
        bool allPassed = true;

        void AssertCheck(bool condition, string name, string detail = "")
        {
            string line = (condition ? "PASS" : "FAIL") + " | " + name + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail);
            checks.Add(line);
            Debug.Log("NIVEL3_SMOKE " + line);
            if (!condition) allPassed = false;
        }

        IEnumerator Start()
        {
            if (!string.IsNullOrEmpty(shotsFolder))
                Directory.CreateDirectory(shotsFolder);

            yield return new WaitForSeconds(0.45f);

            var mgr = ShootEmUpManager.Instance;
            AssertCheck(mgr != null, "ManagerInitialized");
            if (!mgr) { Finish(); yield break; }

            mgr.automatedTestOverride = true;
            mgr.automatedCommand = default;

            var animal = mgr.heroes[0];
            var valk = mgr.heroes[1];

            // 1. Verify ONLY Animal Ágil & Valkiria + standing Idle clip is Armature|Idle_Loop (NOT Crouch_Idle_Loop!)
            AssertCheck(animal && animal.IsAnimal && valk && valk.IsValkyrie, "OnlyAnimalAndValkyrie",
                $"h0={animal?.DisplayName}, h1={valk?.DisplayName}");
            AssertCheck(!animal.IsCrouching && !valk.IsCrouching, "StandingNotCrouchedOnStart",
                $"c0={animal.IsCrouching}, c1={valk.IsCrouching}");

            yield return new WaitForSeconds(0.35f);
            string clip0 = GetCurrentClipName(animal);
            string clip1 = GetCurrentClipName(valk);
            AssertCheck(clip0.EndsWith("Idle_Loop") && !clip0.Contains("Crouch"), "AnimalIdleClipExact", clip0);
            AssertCheck(clip1.EndsWith("Idle_Loop") && !clip1.Contains("Crouch"), "ValkyrieIdleClipExact", clip1);

            // Close-up standing posture check (camera zoomed in briefly to inspect mesh deformation clearly!)
            CaptureShot("01_standing_closeup.png", new Vector3(3.4f, 1.35f, -5.2f), new Vector3(3.4f, 1.05f, 0f));
            yield return null;
            CaptureShot("01b_standing_wide.png");

            // 2. Walk right + Shoot on foot
            float startX = animal.transform.position.x;
            int atkBefore = animal.AttackSerial;
            var walkShoot = new ShootEmUpCommand { Move = new Vector2(1f, 0f) };
            walkShoot.Buttons.Set(2, true);
            mgr.automatedCommand = walkShoot;
            yield return new WaitForSeconds(0.85f);
            AssertCheck(animal.transform.position.x > startX + 2.0f, "AnimalWalksRight", $"dx={animal.transform.position.x - startX:F2}");
            AssertCheck(animal.AttackSerial > atkBefore, "AnimalShootsOnFoot", $"serial={animal.AttackSerial}");
            CaptureShot("02_walk_shoot.png", new Vector3(animal.transform.position.x + 1.0f, 1.6f, -7.0f), new Vector3(animal.transform.position.x + 1.0f, 1.0f, 0f));

            // 3. Crouch under low Sci-Fi beam (X = 30.5) & verify cannot stand up beneath it!
            mgr.automatedCommand = default;
            animal.ReviveAt(new Vector3(26.5f, 0.2f, 0f), 100, 0f, false);
            yield return new WaitForSeconds(0.15f);
            var crouchWalk = new ShootEmUpCommand { Move = new Vector2(1f, 0f) };
            crouchWalk.Buttons.Set(1, true);
            mgr.automatedCommand = crouchWalk;
            yield return new WaitForSeconds(1.25f);
            bool crouchedUnderBeam = animal.IsCrouching && animal.transform.position.x > 28.5f && animal.transform.position.x < 33.2f;
            float crouchHeight = animal.GetComponent<CharacterController>().height;
            CaptureShot("03_crouch_under_beam.png", new Vector3(animal.transform.position.x, 1.4f, -6.5f), new Vector3(animal.transform.position.x, 0.9f, 0f));

            // Release crouch while directly under beam -> MUST stay crouched!
            mgr.automatedCommand = default;
            yield return new WaitForSeconds(0.25f);
            bool stayedCrouched = animal.IsCrouching;
            AssertCheck(crouchedUnderBeam && crouchHeight < 1.25f, "CrouchUnderLowBeam",
                $"x={animal.transform.position.x:F2}, h={crouchHeight:F2}, crouch={animal.IsCrouching}");
            AssertCheck(stayedCrouched, "CeilingBlocksUncrouch", $"stayedCrouched={stayedCrouched}");

            // 4. Pitfall / Fall-out-of-world test!
            animal.ReviveAt(new Vector3(14.0f, 0.2f, 0f), 100, 0f, false);
            yield return new WaitForSeconds(0.15f); // registers safe ground at X=14
            int hpBeforeFall = animal.health;
            int pitfallsBefore = animal.PitfallCount;
            // Drop into trench gap at X=19.8, Y=-2.2
            var cc = animal.GetComponent<CharacterController>();
            cc.enabled = false;
            animal.transform.position = new Vector3(19.8f, -2.2f, 0f);
            cc.enabled = true;
            yield return new WaitForSeconds(0.85f);
            AssertCheck(animal.PitfallCount > pitfallsBefore, "PitfallDetected", $"pitfalls={animal.PitfallCount}");
            AssertCheck(animal.health < hpBeforeFall, "PitfallDealsDamage", $"hp={animal.health}/{hpBeforeFall}");
            AssertCheck(animal.transform.position.y >= -0.1f, "PitfallRespawnsSafely", $"pos={animal.transform.position}");

            // 5. Valkyrie 2-second Winged Glide test!
            mgr.ActiveLocalHero = 1;
            valk.ReviveAt(new Vector3(8.0f, 0.2f, 0f), 100, 0f, false);
            yield return new WaitForSeconds(0.15f);
            var jumpCmd = new ShootEmUpCommand { Move = new Vector2(1f, 0f) };
            jumpCmd.Buttons.Set(0, true);
            mgr.automatedCommand = jumpCmd;
            yield return new WaitForSeconds(0.55f); // peak & glide triggers
            bool sawGlide = valk.IsGliding || valk.GlideEnergy < mgr.config.valkyrieGlideDuration - 0.05f;
            CaptureShot("04_valkyrie_glide.png", new Vector3(valk.transform.position.x, valk.transform.position.y + 0.5f, -6.5f), valk.transform.position + Vector3.up);
            AssertCheck(sawGlide, "ValkyrieWingedGlide", $"gliding={valk.IsGliding}, energy={valk.GlideEnergy:F2}");

            // 6. Sci-Fi Flight 360° Mode (Section 2)
            mgr.automatedCommand = default;
            mgr.ActiveLocalHero = 0;
            mgr.JumpToSection(1);
            yield return new WaitForSeconds(mgr.config.modeTransitionDuration + 0.4f);
            var flightAimShoot = new ShootEmUpCommand { Move = new Vector2(0.2f, 0.3f), AimAngleDeg = -25f, HasExplicitAim = true };
            flightAimShoot.Buttons.Set(2, true);
            mgr.automatedCommand = flightAimShoot;
            yield return new WaitForSeconds(1.6f);
            AssertCheck(mgr.Mode == LevelMode.Flight, "EnteredSciFiFlight360", $"mode={mgr.Mode}, scrollX={mgr.ScrollX:F1}");
            CaptureShot("05_scifi_flight360.png");

            // 7. Enclosed Legendary Wings Chamber + Ladders (Section 3)
            mgr.automatedCommand = default;
            mgr.JumpToSection(2);
            yield return new WaitForSeconds(0.55f);
            CaptureShot("06_chamber_ladders.png");

            // 8. Sci-Fi Reactor Core Boss (Section 5)
            mgr.JumpToSection(4);
            yield return new WaitForSeconds(mgr.config.modeTransitionDuration + 2.5f);
            CaptureShot("07_scifi_reactor_boss.png");

            // 9. Real Photon Fusion Online Multiplayer Host Connect + NetworkWorld Spawn Check!
            mgr.automatedCommand = default;
            var session = ShootEmUpSession.Instance;
            AssertCheck(session != null, "PhotonSessionExists");
            if (session)
            {
                session.room = "n3-smoke-" + Random.Range(1000, 9999);
                session.Connect(true);
                float t0 = Time.realtimeSinceStartup;
                while (!session.Connected && Time.realtimeSinceStartup - t0 < 10f)
                    yield return null;

                bool hostOk = session.Connected && session.IsHost;
                yield return new WaitForSeconds(0.5f);
                var netWorld = FindFirstObjectByType<ShootEmUpNetworkWorld>();
                bool worldOk = netWorld && netWorld.Object && netWorld.Object.IsValid && netWorld.HasStateAuthority;
                AssertCheck(hostOk, "PhotonFusionHostConnected", $"status={session.status}");
                AssertCheck(worldOk, "PhotonFusionNetworkWorldSpawned", $"world={netWorld != null}");

                if (session.Connected)
                {
                    session.Leave();
                    yield return new WaitForSeconds(0.4f);
                }
            }

            Finish();
        }

        static string GetCurrentClipName(ShootEmUpHero hero)
        {
            if (!hero) return "";
            var anim = hero.GetComponentInChildren<Animator>();
            if (!anim) return "no-animator";
            var infos = anim.GetCurrentAnimatorClipInfo(0);
            if (infos != null && infos.Length > 0 && infos[0].clip)
                return infos[0].clip.name;
            return "none";
        }

        void CaptureShot(string fileName, Vector3? overrideCamPos = null, Vector3? overrideLookAt = null)
        {
            if (string.IsNullOrEmpty(shotsFolder)) return;
            var cam = Camera.main;
            if (!cam) return;

            Vector3 prevPos = cam.transform.position;
            Quaternion prevRot = cam.transform.rotation;

            if (overrideCamPos.HasValue)
            {
                cam.transform.position = overrideCamPos.Value;
                if (overrideLookAt.HasValue)
                    cam.transform.LookAt(overrideLookAt.Value);
            }

            var rt = new RenderTexture(1280, 720, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(shotsFolder, fileName), tex.EncodeToPNG());
                Destroy(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Destroy(rt);
                if (overrideCamPos.HasValue)
                {
                    cam.transform.position = prevPos;
                    cam.transform.rotation = prevRot;
                }
            }
        }

        void Finish()
        {
            string summary = (allPassed ? "OVERALL: PASS\n" : "OVERALL: FAIL\n") + string.Join("\n", checks);
            if (!string.IsNullOrEmpty(reportPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, summary);
            }
            Debug.Log("NIVEL3_SMOKE_DONE\n" + summary);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
