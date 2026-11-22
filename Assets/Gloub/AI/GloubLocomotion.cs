using Gloub.Life;
using UnityEngine;

namespace Gloub.AI
{
    /// <summary>
    /// Procedural hop / squash on AnimRoot so walking reads on top of GloubIdle
    /// breathing and blinks, plus mood body language: fighting shake, dancing bounce,
    /// sad droop when crying or depressed, sleeping tilt.
    /// Runs in LateUpdate after GloubIdle writes its breath scale.
    /// </summary>
    public sealed class GloubLocomotion : MonoBehaviour
    {
        public Transform AnimRoot;
        public float HopHeight = 0.085f;
        public float HopFrequency = 5.6f;
        public float Stretch = 0.07f;

        GloubMover _mover;
        GloubVillager _villager;
        float _phase;

        public void Setup(Transform animRoot, GloubMover mover, GloubVillager villager)
        {
            AnimRoot = animRoot;
            _mover = mover;
            _villager = villager;
        }

        void LateUpdate()
        {
            if (AnimRoot == null || _mover == null || _villager == null) return;
            var v = _villager;
            bool sleeping = v.Sleeping;
            float speed = _mover.HorizontalSpeed;
            bool walking = !sleeping && speed > 0.25f;
            float t = Time.time;
            var run = v.Agent != null ? v.Agent.RunningAction : null;
            bool dancing = !walking && run != null && (run.Name == "Danser au feu de camp" || run.Name == "Jouer" || run.Name == "Participer à l'événement" && v.Village.Society.EventFor(v)?.Type == VillageEvent.T.Fete);
            bool sad = v.Mind != null && (v.Mind.Break == Breakdown.Pleurer || v.Mind.Break == Breakdown.Deprime || v.Mind.Mood < 22f);
            bool angry = v.Mind != null && v.Mind.Break == Breakdown.CriseDeColere;

            if (v.Fighting)
            {
                AnimRoot.localPosition = new Vector3(Mathf.Sin(t * 47f) * 0.06f, Mathf.Abs(Mathf.Sin(t * 23f)) * 0.12f, Mathf.Cos(t * 39f) * 0.05f);
                AnimRoot.localEulerAngles = new Vector3(Mathf.Sin(t * 31f) * 12f, 0f, Mathf.Sin(t * 37f) * 14f);
                return;
            }
            if (walking)
            {
                _phase += Time.deltaTime * HopFrequency * Mathf.Clamp(speed / 1.6f, 0.65f, 1.35f);
                float wave = Mathf.Abs(Mathf.Sin(_phase * Mathf.PI));
                AnimRoot.localPosition = new Vector3(0f, wave * HopHeight * (angry ? 1.6f : sad ? 0.5f : 1f), 0f);
                var s = AnimRoot.localScale;
                float squash = 1f - wave * Stretch * 0.5f;
                AnimRoot.localScale = new Vector3(s.x * squash, s.y * (1f + wave * Stretch), s.z * squash);
                AnimRoot.localEulerAngles = new Vector3(sad ? 10f : 0f, 0f, 0f);
                return;
            }
            _phase = 0f;
            if (dancing)
            {
                float w = Mathf.Abs(Mathf.Sin(t * 7f + v.Id));
                AnimRoot.localPosition = new Vector3(0f, w * 0.14f, 0f);
                AnimRoot.localEulerAngles = new Vector3(0f, Mathf.Sin(t * 3.5f + v.Id) * 25f, Mathf.Sin(t * 7f + v.Id) * 9f);
                return;
            }
            var p = AnimRoot.localPosition;
            p.x = 0f;
            p.z = 0f;
            float targetY = sleeping ? -0.045f : sad ? -0.03f + Mathf.Sin(t * 9f) * (v.Mind.Break == Breakdown.Pleurer ? 0.015f : 0f) : 0f;
            if (angry) targetY = Mathf.Abs(Mathf.Sin(t * 12f)) * 0.08f;
            p.y = Mathf.Lerp(p.y, targetY, Time.deltaTime * 8f);
            AnimRoot.localPosition = p;
            var r = AnimRoot.localEulerAngles;
            float targetZ = sleeping ? 12f : 0f;
            float targetX = sad ? 14f : 0f;
            r.z = Mathf.LerpAngle(r.z, targetZ, Time.deltaTime * (sleeping ? 3f : 6f));
            r.x = Mathf.LerpAngle(r.x, targetX, Time.deltaTime * 4f);
            r.y = Mathf.LerpAngle(r.y, 0f, Time.deltaTime * 6f);
            AnimRoot.localEulerAngles = r;
        }
    }
}
