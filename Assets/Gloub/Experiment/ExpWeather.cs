using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>Cosmetic weather: rain streaks, snow flakes, lightning flashes and the meteor fall.</summary>
    public sealed class Weather : MonoBehaviour
    {
        ExpWorld _w;
        Transform[] _drops;
        Vector3[] _vel;
        Light _flash;
        float _flashT;
        GameObject _bolt;
        const int N = 260;

        public void Setup(ExpWorld w)
        {
            _w = w;
            _drops = new Transform[N];
            _vel = new Vector3[N];
            var mat = w.Mat("drop", new Color(0.75f, 0.85f, 1f, 1f), true);
            for (int i = 0; i < N; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(d.GetComponent<Collider>());
                d.transform.SetParent(transform, false);
                d.GetComponent<MeshRenderer>().sharedMaterial = mat;
                d.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.SetActive(false);
                _drops[i] = d.transform;
            }
            _flash = new GameObject("Flash").AddComponent<Light>();
            _flash.transform.SetParent(transform, false);
            _flash.type = LightType.Directional;
            _flash.transform.rotation = Quaternion.Euler(70f, 30f, 0f);
            _flash.intensity = 0f;
            _flash.color = new Color(0.85f, 0.9f, 1f);
            _bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(_bolt.GetComponent<Collider>());
            _bolt.GetComponent<MeshRenderer>().sharedMaterial = w.Mat("bolt", new Color(1f, 1f, 0.85f), true);
            _bolt.SetActive(false);
        }

        public void Flash(Vector3 p, bool meteor)
        {
            _flashT = 0.35f;
            if (!meteor)
            {
                _bolt.SetActive(true);
                _bolt.transform.position = p + Vector3.up * 25f;
                _bolt.transform.localScale = new Vector3(0.18f, 25f, 0.18f);
            }
        }

        public void LaunchMeteor(Vector3 target)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(m.GetComponent<Collider>());
            m.name = "Meteor";
            m.transform.localScale = Vector3.one * 1.6f;
            m.GetComponent<MeshRenderer>().sharedMaterial = _w.Mat("meteor", new Color(1f, 0.45f, 0.1f), true);
            var f = m.AddComponent<MeteorFall>();
            f.Target = target;
        }

        void Update()
        {
            if (_w == null) return;
            float dt = Time.unscaledDeltaTime;
            bool rain = _w.Raining, snow = _w.Cold && !rain;
            var cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position + cam.transform.forward * 12f : Vector3.zero;
            for (int i = 0; i < N; i++)
            {
                var d = _drops[i];
                bool on = rain || snow;
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
                if (!on) continue;
                var p = d.position;
                if (_vel[i] == Vector3.zero || p.y < 0f || (p - c).sqrMagnitude > 900f)
                {
                    p = c + new Vector3(Random.Range(-16f, 16f), Random.Range(4f, 18f), Random.Range(-16f, 16f));
                    _vel[i] = snow ? new Vector3(Random.Range(-0.4f, 0.4f), -1.4f, Random.Range(-0.4f, 0.4f)) : new Vector3(0f, -22f, 0f);
                    d.localScale = snow ? Vector3.one * 0.09f : new Vector3(0.025f, 0.55f, 0.025f);
                }
                p += _vel[i] * dt * Mathf.Clamp(Time.timeScale, 0.5f, 2.5f);
                d.position = p;
            }
            if (_flashT > 0f)
            {
                _flashT -= dt;
                _flash.intensity = Mathf.Max(0f, _flashT) * 9f;
                if (_flashT <= 0.15f) _bolt.SetActive(false);
            }
            else _flash.intensity = 0f;
        }
    }

    /// <summary>A meteor streaking down in ~1.6 real seconds, then hitting the ground (sim effect in ExpWorld.Strike).</summary>
    public sealed class MeteorFall : MonoBehaviour
    {
        public Vector3 Target;
        float _t;
        Vector3 _start;
        void Start() { _start = Target + new Vector3(30f, 60f, 20f); transform.position = _start; }
        void Update()
        {
            _t += Time.unscaledDeltaTime / 1.6f;
            transform.position = Vector3.Lerp(_start, Target, _t * _t);
            if (_t >= 1f)
            {
                ExpWorld.I.Strike(Target, 3.5f, DeathCause.Meteor);
                ExpWorld.I.Log("A meteor hit the ground!");
                Destroy(gameObject);
            }
        }
    }
}
