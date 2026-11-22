using Gloub.AI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gloub.Village
{
    /// <summary>Orbit camera. Keys are physical (ZQSD on AZERTY = WASD on QWERTY): move, A/E rotate, wheel zoom, F follow.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Vector3 Pivot = Vector3.zero;
        public float Yaw = 45f, Pitch = 48f, Distance = 46f;
        public bool Follow;
        public float MinDist = 6f, MaxDist = 95f;

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool typing = VillageHUD.Instance != null && VillageHUD.Instance.BlockKeys;
            if (kb != null && !typing)
            {
                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.z -= 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (move.sqrMagnitude > 0f)
                {
                    Follow = false;
                    var rot = Quaternion.Euler(0f, Yaw, 0f);
                    Pivot += rot * move.normalized * (Distance * 0.9f + 6f) * dt;
                }
                if (kb.qKey.isPressed) Yaw += 80f * dt;
                if (kb.eKey.isPressed) Yaw -= 80f * dt;
                if (kb.rKey.isPressed) Pitch = Mathf.Clamp(Pitch + 40f * dt, 15f, 85f);
                if (kb.vKey.isPressed) Pitch = Mathf.Clamp(Pitch - 40f * dt, 15f, 85f);
                if (kb.fKey.wasPressedThisFrame) Follow = !Follow && GloubEmotes.Selected != null;
                if (kb.pageUpKey.isPressed) Distance = Mathf.Clamp(Distance * (1f - dt), MinDist, MaxDist);
                if (kb.pageDownKey.isPressed) Distance = Mathf.Clamp(Distance * (1f + dt), MinDist, MaxDist);
            }
            if (mouse != null && !(VillageHUD.Instance != null && VillageHUD.Instance.MouseOverUi))
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Distance = Mathf.Clamp(Distance * (scroll > 0 ? 0.88f : 1.13f), MinDist, MaxDist);
                if (mouse.rightButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    Yaw += d.x * 0.25f;
                    Pitch = Mathf.Clamp(Pitch - d.y * 0.2f, 15f, 85f);
                }
                if (mouse.middleButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    var rot = Quaternion.Euler(0f, Yaw, 0f);
                    Pivot -= rot * new Vector3(d.x, 0f, d.y) * Distance * 0.0018f;
                    Follow = false;
                }
            }
            var sel = GloubEmotes.Selected;
            if (Follow && sel != null && sel.Alive) Pivot = Vector3.Lerp(Pivot, sel.transform.position, 1f - Mathf.Exp(-dt * 4f));
            else if (Follow && (sel == null || !sel.Alive)) Follow = false;
            Pivot.y = 0f;
            if (Pivot.magnitude > 45f) Pivot = Pivot.normalized * 45f;
            var q = Quaternion.Euler(Pitch, Yaw, 0f);
            transform.position = Pivot + q * new Vector3(0f, 0f, -Distance);
            transform.rotation = q;
        }

        public void Focus(Vector3 p, float dist)
        {
            Pivot = p; Distance = dist;
        }
    }
}
