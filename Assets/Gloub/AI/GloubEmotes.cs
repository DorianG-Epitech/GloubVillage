using Gloub.Life;
using UnityEngine;

namespace Gloub.AI
{
    /// <summary>
    /// World-space feedback over each Gloub: name, current activity, an emote bubble
    /// (♥, T_T, GRRR, zZ…), falling tears, and a selection ring. Built from TextMesh + quads
    /// so camera captures include it.
    /// </summary>
    public sealed class GloubEmotes : MonoBehaviour
    {
        public static GloubVillager Selected;

        GloubVillager _v;
        Transform _hud, _bubble, _ring;
        TextMesh _name, _action, _emote;
        Renderer _bubbleBg;
        Transform[] _tears;
        bool _hidden;
        float _nextText;
        Material _bubbleMat;

        public void Setup(GloubVillager v, Material unlitTemplate)
        {
            _v = v;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var hud = new GameObject("HUD");
            hud.transform.SetParent(transform, false);
            hud.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            _hud = hud.transform;

            _name = Text(_hud, "Name", new Vector3(0f, 0.12f, 0f), 0.085f, new Color(0.12f, 0.1f, 0.14f), font);
            _action = Text(_hud, "Action", new Vector3(0f, -0.02f, 0f), 0.06f, new Color(0.3f, 0.22f, 0.3f), font);
            _bubble = new GameObject("Bubble").transform;
            _bubble.SetParent(_hud, false);
            _bubble.localPosition = new Vector3(0f, 0.42f, 0f);
            _emote = Text(_bubble, "Emote", new Vector3(0f, 0f, -0.01f), 0.12f, Color.white, font);
            _bubbleMat = unlitTemplate != null ? new Material(unlitTemplate) : null;
            var bg = Quad(_bubble, "Bg", new Vector3(0f, 0f, 0.01f), new Vector3(0.9f, 0.42f, 1f), new Color(0.15f, 0.12f, 0.16f, 1f), _bubbleMat);
            _bubbleBg = bg.GetComponent<Renderer>();
            _bubble.gameObject.SetActive(false);

            _tears = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var tear = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(tear.GetComponent<Collider>());
                tear.name = "Tear" + i;
                tear.transform.SetParent(transform, false);
                tear.transform.localScale = new Vector3(0.07f, 0.11f, 0.07f);
                var mr = tear.GetComponent<MeshRenderer>();
                if (unlitTemplate != null) { var m = new Material(unlitTemplate); SetColor(m, new Color(0.45f, 0.7f, 1f)); mr.sharedMaterial = m; }
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tear.SetActive(false);
                _tears[i] = tear.transform;
            }

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.name = "SelectRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            ring.transform.localScale = new Vector3(1.5f, 0.01f, 1.5f);
            var rmr = ring.GetComponent<MeshRenderer>();
            if (unlitTemplate != null) { var m = new Material(unlitTemplate); SetColor(m, new Color(1f, 0.85f, 0.2f)); rmr.sharedMaterial = m; }
            rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.SetActive(false);
            _ring = ring.transform;
        }

        public void SetHidden(bool hidden)
        {
            _hidden = hidden;
            if (_hud != null) _hud.gameObject.SetActive(!hidden);
            if (hidden && _tears != null) foreach (var t in _tears) t.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (_v == null || _hud == null) return;
            bool sel = Selected == _v;
            if (_ring.gameObject.activeSelf != (sel && !_hidden)) _ring.gameObject.SetActive(sel && !_hidden);
            if (_hidden) return;
            var cam = Camera.main;
            if (cam == null) return;
            float dist = Vector3.Distance(cam.transform.position, transform.position);
            _hud.rotation = Quaternion.LookRotation(_hud.position - cam.transform.position, cam.transform.up);
            // keep the HUD readable regardless of the Gloub's age scale
            float s = transform.lossyScale.x;
            _hud.localScale = Vector3.one * (Mathf.Clamp(dist / 22f, 0.8f, 2.4f) / Mathf.Max(0.3f, s));
            _hud.localPosition = new Vector3(0f, 1.95f + (1f / Mathf.Max(0.35f, s) - 1f) * 0.25f, 0f);

            bool near = sel || dist < 26f;
            if (Time.unscaledTime >= _nextText)
            {
                _nextText = Time.unscaledTime + 0.2f;
                string nm = _v.Alive ? _v.FirstName : _v.FirstName + " †";
                if (_v.IsChief) nm = "★ " + nm;
                _name.text = near ? nm : "";
                _action.text = near ? _v.CurrentActionLabel : "";
            }

            bool sleeping = _v.Sleeping && _v.Alive;
            bool show = _v.Alive && (_v.Now < _v.EmoteUntil || sleeping) && dist < 60f;
            if (_bubble.gameObject.activeSelf != show) _bubble.gameObject.SetActive(show);
            if (show)
            {
                string txt = sleeping && _v.Now >= _v.EmoteUntil ? (Mathf.FloorToInt(Time.time * 2f) % 2 == 0 ? "z z" : "Z z") : _v.Emote;
                if (_emote.text != txt) _emote.text = txt;
                var c = sleeping && _v.Now >= _v.EmoteUntil ? new Color(0.75f, 0.8f, 1f) : _v.EmoteColor;
                _emote.color = c;
                _bubbleBg.transform.localScale = new Vector3(0.22f + txt.Length * 0.085f, 0.3f, 1f);
                _bubble.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.time * 6f));
            }

            bool crying = _v.Alive && _v.Mind != null && (_v.Mind.Break == Breakdown.Pleurer || _v.Mind.Break == Breakdown.Deprime || _v.Stage == LifeStage.Bebe && _v.Needs[Need.Faim] < 0.3f) && !_v.Inside;
            for (int i = 0; i < _tears.Length; i++)
            {
                var t = _tears[i];
                if (t.gameObject.activeSelf != crying) t.gameObject.SetActive(crying);
                if (!crying) continue;
                float ph = Mathf.Repeat(Time.time * 1.4f + i * 0.5f, 1f);
                t.localPosition = new Vector3(i == 0 ? -0.28f : 0.28f, 1.05f - ph * 0.7f, -0.52f - ph * 0.15f);
            }
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static TextMesh Text(Transform parent, string name, Vector3 pos, float size, Color color, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.characterSize = size;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return tm;
        }

        static GameObject Quad(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (mat != null) { SetColor(mat, color); mr.sharedMaterial = mat; }
            return go;
        }
    }
}
