using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>A "Gnasher": wanders, gets hungry, hunts the nearest Gloub that is outside and away from fire.</summary>
    public sealed class ExpPredator : MonoBehaviour
    {
        public enum Mode { Wander, Hunt, Eat }
        public Mode State = Mode.Wander;
        public float Hunger = 0.4f;
        public ExpGloub Target;
        ExpMover _mover;
        Vector3 _wp;
        float _eatHours;
        Transform _body;
        float _phase;
        public string AddedBy;

        public bool Hunting => State == Mode.Hunt;

        void Start()
        {
            _mover = gameObject.AddComponent<ExpMover>();
            _mover.FaceMinusZ = false;
            _mover.Radius = 0.6f;
            _body = transform.Find("Body");
            _wp = transform.position;
        }

        void Update()
        {
            var w = ExpWorld.I;
            if (w == null || GetComponent<DropIn>() != null) return;
            float h = Time.deltaTime * ExpTune.HoursPerSecond;
            if (h <= 0f) return;
            Hunger = Mathf.Clamp01(Hunger + h / 18f);
            switch (State)
            {
                case Mode.Wander:
                    _mover.Speed = 1.4f;
                    if (_mover.HasArrived(_wp, 1f)) _wp = w.FreeSpot(transform.position, 4f, 12f);
                    _mover.MoveTo(_wp);
                    if (Hunger > 0.6f) { Target = w.PreyFor(this); if (Target != null) State = Mode.Hunt; }
                    break;
                case Mode.Hunt:
                    if (Target == null || !Target.Alive || Target.InShelter || w.NearFire(Target.transform.position, 1.5f))
                    {
                        Target = w.PreyFor(this);
                        if (Target == null) { State = Mode.Wander; break; }
                    }
                    _mover.Speed = 3.1f;
                    _mover.MoveTo(Target.transform.position);
                    var d = Target.transform.position - transform.position; d.y = 0f;
                    if (d.magnitude < 1.1f)
                    {
                        Target.Die(DeathCause.Predator);
                        w.Log("A predator ate " + Target.Label + "!");
                        State = Mode.Eat; _eatHours = 0f; Hunger = 0f;
                        _mover.StopMoving();
                    }
                    break;
                case Mode.Eat:
                    _eatHours += h;
                    _mover.StopMoving();
                    if (_eatHours > 3f) { State = Mode.Wander; Target = null; }
                    break;
            }
            // fire scares it away
            var fire = w.NearestFire(transform.position);
            if (fire != null)
            {
                var away = transform.position - fire.Pos; away.y = 0f;
                if (away.magnitude < fire.WarmRadius + 1f)
                {
                    _wp = w.ClampToWorld(transform.position + away.normalized * 8f);
                    if (State == Mode.Hunt) State = Mode.Wander;
                    _mover.MoveTo(_wp);
                }
            }
            // cosmetic: bouncy gallop
            if (_body != null)
            {
                bool moving = _mover.HorizontalSpeed > 0.2f;
                _phase += Time.deltaTime * (moving ? 7f : 2f);
                float y = moving ? Mathf.Abs(Mathf.Sin(_phase)) * 0.25f : Mathf.Sin(_phase) * 0.03f;
                _body.localPosition = new Vector3(0f, 0.55f + y, 0f);
            }
        }
    }
}
