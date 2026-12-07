using UnityEngine;
using UnityEngine.InputSystem;

namespace Kingdoms.ShootEmUp
{
    // Pure New Input System wrapper (Keyboard + Mouse + Gamepad) — project uses activeInputHandler = 1.
    public static class ShootEmUpInput
    {
        public static bool KeyHeld(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;
        public static bool KeyDown(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

        public static bool LeftMouseHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool LeftMouseDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool RightMouseHeld => Mouse.current != null && Mouse.current.rightButton.isPressed;

        public static bool HasMouse => Mouse.current != null;
        public static Vector2 MousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        public static Vector2 ReadMove()
        {
            Vector2 v = Vector2.zero;
            if (KeyHeld(Key.A) || KeyHeld(Key.LeftArrow)) v.x -= 1f;
            if (KeyHeld(Key.D) || KeyHeld(Key.RightArrow)) v.x += 1f;
            if (KeyHeld(Key.W) || KeyHeld(Key.UpArrow)) v.y += 1f;
            if (KeyHeld(Key.S) || KeyHeld(Key.DownArrow)) v.y -= 1f;

            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.04f) v += stick;
            }

            if (v.sqrMagnitude > 1f) v.Normalize();
            return v;
        }

        public static bool TryReadGamepadAim(out Vector2 aim)
        {
            aim = Vector2.zero;
            if (Gamepad.current == null) return false;
            Vector2 rs = Gamepad.current.rightStick.ReadValue();
            if (rs.sqrMagnitude < 0.09f) return false;
            aim = rs.normalized;
            return true;
        }

        public static bool JumpDown => KeyDown(Key.Space) || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        public static bool JumpHeld => KeyHeld(Key.Space) || (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
        public static bool CrouchHeld => KeyHeld(Key.S) || KeyHeld(Key.DownArrow) || KeyHeld(Key.LeftCtrl)
            || (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().y < -0.55f);

        public static bool AttackDown => KeyDown(Key.F) || LeftMouseDown || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
        public static bool AttackHeld => KeyHeld(Key.F) || LeftMouseHeld || (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);
        public static bool FlightFireHeld => AttackHeld || KeyHeld(Key.Space);

        public static bool ChargeHeld => KeyHeld(Key.G) || RightMouseHeld || (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);
        public static bool SpecialDown => KeyDown(Key.R) || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
        public static bool SpecialHeld => KeyHeld(Key.R) || (Gamepad.current != null && Gamepad.current.buttonNorth.isPressed);
        public static bool ComboDown => KeyDown(Key.C) || (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame);
        public static bool SwitchHeroDown => KeyDown(Key.Tab);
        public static bool RestartDown => KeyDown(Key.R);

        public static float KeyboardAimSpin()
        {
            float s = 0f;
            if (KeyHeld(Key.J)) s += 1f;
            if (KeyHeld(Key.L)) s -= 1f;
            return s;
        }

        // Capture a complete network-ready ShootEmUpCommand for the local player!
        public static ShootEmUpCommand SampleCommand(ShootEmUpHero hero, ShootEmUpManager manager, float dt, ref float cachedAimDeg)
        {
            var cmd = new ShootEmUpCommand();
            if (!Application.isFocused || Kingdoms.Menu.BattlePauseMenu.IsPaused) return cmd;

            cmd.Move = ReadMove();
            bool flying = hero && hero.IsFlying;

            if (flying)
            {
                float spin = KeyboardAimSpin();
                if (TryReadGamepadAim(out Vector2 padAim))
                {
                    float target = Mathf.Atan2(padAim.y, padAim.x) * Mathf.Rad2Deg;
                    cachedAimDeg = Mathf.MoveTowardsAngle(cachedAimDeg, target, manager.config.flightAimTurnSpeed * dt);
                    cmd.HasExplicitAim = true;
                }
                else if (Mathf.Abs(spin) > 0.01f)
                {
                    cachedAimDeg = Mathf.Repeat(cachedAimDeg + spin * manager.config.keyboardAimSpinSpeed * dt + 180f, 360f) - 180f;
                    cmd.HasExplicitAim = true;
                }
                else if (HasMouse && hero && manager)
                {
                    var cam = (manager.levelCamera && manager.levelCamera.Cam) ? manager.levelCamera.Cam : Camera.main;
                    if (cam)
                    {
                        Ray ray = cam.ScreenPointToRay(MousePosition);
                        Plane playPlane = new Plane(Vector3.forward, Vector3.zero);
                        if (playPlane.Raycast(ray, out float enter))
                        {
                            Vector3 target = ray.GetPoint(enter);
                            Vector2 diff = new Vector2(target.x - hero.transform.position.x, target.y - (hero.transform.position.y + 1.0f));
                            if (diff.sqrMagnitude >= 0.08f)
                            {
                                float targetAngle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
                                cachedAimDeg = Mathf.MoveTowardsAngle(cachedAimDeg, targetAngle, manager.config.flightAimTurnSpeed * dt);
                                cmd.HasExplicitAim = true;
                            }
                        }
                    }
                }
                cmd.AimAngleDeg = cachedAimDeg;
            }
            else if (Mathf.Abs(cmd.Move.x) > 0.05f)
            {
                cachedAimDeg = cmd.Move.x > 0f ? 0f : 180f;
                cmd.AimAngleDeg = cachedAimDeg;
            }

            cmd.Buttons.Set(0, JumpHeld);
            cmd.Buttons.Set(1, CrouchHeld);
            cmd.Buttons.Set(2, flying ? FlightFireHeld : AttackHeld);
            cmd.Buttons.Set(3, ChargeHeld);
            cmd.Buttons.Set(4, SpecialHeld);
            cmd.Buttons.Set(5, KeyHeld(Key.C));
            cmd.Buttons.Set(6, KeyHeld(Key.T));
            return cmd;
        }
    }
}
