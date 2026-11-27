using System.Collections.Generic;
using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>Anything placed in the world (food, water, shelter, fire, tomb...).</summary>
    public class ExpThing : MonoBehaviour
    {
        public ElementType Type;
        public float ObstacleRadius;
        public string AddedBy = "";
        public Vector3 Pos => transform.position;

        /// <summary>Point a Gloub walks to in order to use this thing.</summary>
        public virtual Vector3 Approach(Vector3 from)
        {
            var d = from - Pos; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            return Pos + d.normalized * (ObstacleRadius + 0.75f);
        }

        /// <summary>Horizontal distance from p to the edge of this thing.</summary>
        public virtual float EdgeDistance(Vector3 p)
        {
            var d = p - Pos; d.y = 0f;
            return Mathf.Max(0f, d.magnitude - ObstacleRadius);
        }

        public virtual Vector3 PushOut(Vector3 p, float r)
        {
            if (ObstacleRadius <= 0f) return p;
            var d = p - Pos; d.y = 0f;
            float m = d.magnitude, min = ObstacleRadius + r;
            if (m >= min) return p;
            if (m < 0.001f) d = Vector3.right; else d /= m;
            return Pos + d * min;
        }

        public virtual void SimTick(float h) { }
    }

    public sealed class ExpFood : ExpThing
    {
        public int Stock, MaxStock;
        public float RegrowHours = 4f, Nutrition = 0.3f, Water = 0.04f;
        public bool Medicinal;
        public readonly List<GameObject> Fruits = new List<GameObject>();
        float _regrow;

        public bool HasFood => Stock > 0;

        public bool Take()
        {
            if (Stock <= 0) return false;
            Stock--;
            Refresh();
            return true;
        }

        public override void SimTick(float h)
        {
            if (Stock >= MaxStock) { _regrow = 0f; return; }
            float mult = ExpWorld.I != null ? ExpWorld.I.GrowthMultiplier : 1f;
            _regrow += h * mult;
            if (_regrow >= RegrowHours)
            {
                _regrow = 0f;
                Stock++;
                Refresh();
            }
        }

        public void Refresh()
        {
            for (int i = 0; i < Fruits.Count; i++) if (Fruits[i] != null) Fruits[i].SetActive(i < Stock);
        }
    }

    public sealed class ExpWater : ExpThing
    {
        public bool IsRiver;
        public Vector3 A, B;       // river segment ends
        public float HalfWidth = 2f;

        Vector3 Closest(Vector3 p)
        {
            var ab = B - A; ab.y = 0f;
            var ap = p - A; ap.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
            var c = A + ab * t; c.y = 0f;
            return c;
        }

        public override Vector3 Approach(Vector3 from)
        {
            if (!IsRiver) return base.Approach(from);
            var c = Closest(from);
            var d = from - c; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = Vector3.Cross(Vector3.up, (B - A).normalized);
            return c + d.normalized * (HalfWidth + 0.75f);
        }

        public override float EdgeDistance(Vector3 p)
        {
            if (!IsRiver) return base.EdgeDistance(p);
            var c = Closest(p); var d = p - c; d.y = 0f;
            return Mathf.Max(0f, d.magnitude - HalfWidth);
        }

        public override Vector3 PushOut(Vector3 p, float r)
        {
            if (!IsRiver) return base.PushOut(p, r);
            var c = Closest(p); var d = p - c; d.y = 0f;
            float m = d.magnitude, min = HalfWidth + r;
            if (m >= min) return p;
            if (m < 0.001f) d = Vector3.Cross(Vector3.up, (B - A).normalized); else d /= m;
            return c + d * min;
        }
    }

    public sealed class ExpShelter : ExpThing
    {
        public float BuildProgress = 1f; // 0..1, built by a Gloub with tools when < 1
        public bool Built => BuildProgress >= 1f;
        public Transform Visual;
        public int Capacity = 6;
        public readonly List<ExpGloub> Inside = new List<ExpGloub>();

        public void AddProgress(float p)
        {
            BuildProgress = Mathf.Clamp01(BuildProgress + p);
            if (Visual != null)
            {
                float s = Mathf.Lerp(0.15f, 1f, BuildProgress);
                Visual.localScale = new Vector3(1f, s, 1f);
            }
        }

        public override Vector3 Approach(Vector3 from)
        {
            // the door faces local -Z
            return Pos - transform.forward * (ObstacleRadius + 0.7f);
        }
    }

    public sealed class ExpFire : ExpThing
    {
        public float WarmRadius = 5.5f;
        public Light Glow;
        Transform _flame;
        void Start() { var f = transform.Find("Flame"); if (f != null) _flame = f; }
        void Update()
        {
            if (_flame == null) return;
            float t = Time.time;
            float s = 1f + Mathf.Sin(t * 13f) * 0.12f + Mathf.Sin(t * 7.3f) * 0.08f;
            _flame.localScale = new Vector3(0.55f, 0.85f * s, 0.55f);
            if (Glow != null) Glow.intensity = 2.2f + Mathf.Sin(t * 11f) * 0.4f;
        }
    }

    /// <summary>Gives a spawned object a quick "dropped from the sky" entrance (real time, purely cosmetic).</summary>
    public sealed class DropIn : MonoBehaviour
    {
        public float Height = 14f, Duration = 0.7f;
        Vector3 _end;
        float _t;
        void Start() { _end = transform.position; transform.position = _end + Vector3.up * Height; }
        void Update()
        {
            _t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(_t / Duration);
            float y = Height * (1f - u * u);
            if (u >= 1f)
            {
                float b = Mathf.Clamp01((_t - Duration) / 0.25f);
                y = Mathf.Sin(b * Mathf.PI) * 0.35f;
                if (b >= 1f) { transform.position = _end; Destroy(this); return; }
            }
            transform.position = _end + Vector3.up * y;
        }
    }
}
