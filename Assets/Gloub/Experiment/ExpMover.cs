using Gloub.AI.GOAP;
using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>
    /// Steering movement for the experiment (flat open world, no NavMesh needed):
    /// seek the target, push away from round obstacles (pond, shelter, trees) and other creatures.
    /// The face of the Gloub prefab is local -Z.
    /// </summary>
    public sealed class ExpMover : MonoBehaviour, IGoapMover
    {
        public float Speed = 2.4f;
        public float Radius = 0.45f;
        Vector3 _target;
        bool _moving;
        float _speedNow;
        Vector3 _dir;
        Vector3? _look;
        public bool FaceMinusZ = true;
        DropIn _drop;

        public float HorizontalSpeed => _speedNow;
        public Vector3 Position => transform.position;
        public bool Moving => _moving && _speedNow > 0.05f;

        public void MoveTo(Vector3 destination)
        {
            destination.y = 0f;
            _target = destination;
            _moving = true;
        }

        public bool HasArrived(Vector3 destination, float radius)
        {
            var p = transform.position; p.y = 0f; destination.y = 0f;
            return Vector3.Distance(p, destination) <= radius;
        }

        public void StopMoving()
        {
            _moving = false;
            _speedNow = 0f;
        }

        public void SetLook(Vector3? p) => _look = p;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _drop = GetComponent<DropIn>();
            if (_drop != null) return;
            // Substep large scaled dts (x10 / x50) so we don't jump over a pond or a door.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.05f), 1, 40);
            float sdt = dt / steps;
            float travelled = 0f;
            for (int i = 0; i < steps; i++) travelled += Step(sdt);
            _speedNow = dt > 0.0001f ? travelled / dt : 0f;

            var pos = transform.position;
            Vector3 want = _speedNow > 0.05f ? _dir : Vector3.zero;
            if (want.sqrMagnitude < 0.001f && _look.HasValue) { want = _look.Value - pos; want.y = 0f; }
            if (want.sqrMagnitude > 0.001f)
            {
                var rot = Quaternion.LookRotation(FaceMinusZ ? -want.normalized : want.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, rot, 540f * Mathf.Min(dt, 0.1f) * 3f);
            }
        }

        float Step(float dt)
        {
            var pos = transform.position;
            float travelled = 0f;
            if (_moving)
            {
                var to = _target - pos; to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.08f) { _speedNow = 0f; }
                else
                {
                    var dir = to / dist;
                    dir = Avoid(pos, dir, dist);
                    float step = Mathf.Min(dist, Speed * dt);
                    pos += dir * step;
                    travelled = step;
                    _dir = dir;
                }
            }
            pos = ExpWorld.I != null ? ExpWorld.I.Resolve(pos, Radius, this) : pos;
            if (_drop == null) pos.y = 0f;
            transform.position = pos;
            return travelled;
        }

        Vector3 Avoid(Vector3 pos, Vector3 dir, float distToTarget)
        {
            var w = ExpWorld.I;
            if (w == null) return dir;
            Vector3 push = Vector3.zero;
            foreach (var o in w.Things)
            {
                if (o == null || o.ObstacleRadius <= 0f) continue;
                var d = pos - o.transform.position; d.y = 0f;
                float r = o.ObstacleRadius + Radius + 0.9f;
                float m = d.magnitude;
                if (m < 0.001f || m > r) continue;
                // do not avoid the thing we are walking to when we are almost there
                var tt = _target - o.transform.position; tt.y = 0f;
                if (tt.magnitude < o.ObstacleRadius + 1.6f && distToTarget < 2.5f) continue;
                var away = d / m;
                // steer sideways around it rather than straight back
                var side = Vector3.Cross(Vector3.up, away);
                if (Vector3.Dot(side, dir) < 0f) side = -side;
                push += (away * 0.6f + side) * (1f - m / r) * 2.2f;
            }
            return (dir + push).normalized;
        }
    }
}
