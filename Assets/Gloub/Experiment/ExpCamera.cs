using UnityEngine;
using UnityEngine.InputSystem;

namespace Gloub.Experiment
{
    /// <summary>
    /// Follows the focused Gloub (or the whole group). Wheel = zoom, right drag = orbit,
    /// WASD/ZQSD = move freely, C = back to auto-follow, O = slow cinematic orbit.
    /// </summary>
    public sealed class ExpCamera : MonoBehaviour
    {
        public Vector3 Pivot;
        public float Yaw = 20f, Pitch = 36f, Distance = 16f;
        public bool Auto = true, Orbit;
        float _autoDist = 16f;

        void LateUpdate()
        {
            var w = ExpWorld.I;
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool typing = ExpHUD.Instance != null && ExpHUD.Instance.Typing;
            if (kb != null && !typing)
            {
                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.z -= 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (move.sqrMagnitude > 0f) { Auto = false; Pivot += Quaternion.Euler(0f, Yaw, 0f) * move.normalized * (Distance + 4f) * dt; }
                if (kb.qKey.isPressed) Yaw += 70f * dt;
                if (kb.eKey.isPressed) Yaw -= 70f * dt;
                if (kb.cKey.wasPressedThisFrame) Auto = true;
                if (kb.oKey.wasPressedThisFrame) Orbit = !Orbit;
                if (kb.pageUpKey.isPressed) Distance = Mathf.Clamp(Distance * (1f - dt), 4f, 80f);
                if (kb.pageDownKey.isPressed) Distance = Mathf.Clamp(Distance * (1f + dt), 4f, 80f);
            }
            if (mouse != null && !(ExpHUD.Instance != null && ExpHUD.Instance.MenuOpen))
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) { Distance = Mathf.Clamp(Distance * (scroll > 0 ? 0.88f : 1.13f), 4f, 80f); _autoDist = Distance; }
                if (mouse.rightButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    Yaw += d.x * 0.25f;
                    Pitch = Mathf.Clamp(Pitch - d.y * 0.2f, 8f, 85f);
                }
            }
            if (Orbit) Yaw += 6f * dt;

            if (Auto && w != null)
            {
                var f = ExpHUD.Instance != null ? ExpHUD.Instance.Focus : null;
                Vector3 target = Pivot;
                if (ExpHUD.Instance != null && ExpHUD.Instance.GroupView)
                {
                    // frame every living Gloub
                    Vector3 sum = Vector3.zero; int n = 0; float spread = 0f;
                    foreach (var g in w.Gloubs) if (g != null && g.Alive) { sum += g.transform.position; n++; }
                    if (n > 0)
                    {
                        target = sum / n;
                        foreach (var g in w.Gloubs) if (g != null && g.Alive) spread = Mathf.Max(spread, Vector3.Distance(g.transform.position, target));
                        Distance = Mathf.Lerp(Distance, Mathf.Clamp(_autoDist + spread * 1.6f, 6f, 70f), 1f - Mathf.Exp(-dt * 2f));
                    }
                    else if (f != null) target = f.transform.position;
                }
                else if (f != null) target = f.transform.position;
                Pivot = Vector3.Lerp(Pivot, target, 1f - Mathf.Exp(-dt * 3f));
            }
            Pivot.y = 0f;
            var q = Quaternion.Euler(Pitch, Yaw, 0f);
            transform.position = Pivot + Vector3.up * 0.8f + q * new Vector3(0f, 0f, -Distance);
            transform.rotation = q;
        }
    }
}
