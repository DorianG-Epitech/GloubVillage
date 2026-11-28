using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Gloub.Experiment
{
    /// <summary>
    /// TikTok-ready overlay (designed for a 1080x1920 portrait window, scales to anything):
    /// title, DAY counter, deaths, population, elements added by viewers, status tags over the Gloubs,
    /// inspect panel with bars, death card, time controls and the "Add element" menu.
    /// </summary>
    public sealed class ExpHUD : MonoBehaviour
    {
        public static ExpHUD Instance { get; private set; }
        public ExpGloub Focus;
        public bool GroupView;
        public bool MenuOpen;
        public bool Typing => MenuOpen;
        public bool HideControls, HideAll, HidePanel;

        ExpWorld _w;
        string _user = "";
        bool _save = true;
        int _preset;

        struct Card { public ExpGloub G; public float Until; }
        readonly List<Card> _cards = new List<Card>();
        string _toast, _toastBy;
        float _toastUntil;

        Font _font;
        Texture2D _white, _round, _skull;
        GUIStyle _st;
        float _s = 1f;
        float VW => Screen.width / _s;
        float VH => Screen.height / _s;

        void Awake()
        {
            Instance = this;
            _w = GetComponent<ExpWorld>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _white = Texture2D.whiteTexture;
            _round = MakeRound(32, 12);
            _skull = MakeSkull();
            _w.Died += g => { _cards.Add(new Card { G = g, Until = Time.unscaledTime + 7f }); };
            _w.ElementAdded += (what, by) => { _toast = what; _toastBy = by; _toastUntil = Time.unscaledTime + 4f; };
            if (ExpWorld.Flag("-expHideControls")) HideControls = true;
            var res = ExpWorld.Arg("-expRes");
            if (res != null)
            {
                var p = res.ToLowerInvariant().Split('x');
                if (p.Length == 2 && int.TryParse(p[0], out var rw) && int.TryParse(p[1], out var rh)) Screen.SetResolution(rw, rh, FullScreenMode.Windowed);
            }
        }

        static Texture2D MakeRound(int size, int r)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x - 0.5f, x + 0.5f - (size - r))), dy = Mathf.Max(0, Mathf.Max(r - y - 0.5f, y + 0.5f - (size - r)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
            }
            t.Apply();
            return t;
        }

        static Texture2D MakeSkull()
        {
            string[] rows =
            {
                "....######....",
                "..##########..",
                ".############.",
                ".############.",
                "###..####..###",
                "###..####..###",
                "##############",
                ".######.#####.",
                "..####...####.",
                "..##########..",
                "...#.#.#.#.#..",
                "...#.#.#.#.#..",
            };
            int w = rows[0].Length, h = rows.Length;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                t.SetPixel(x, h - 1 - y, rows[y][x] == '#' ? Color.white : new Color(1, 1, 1, 0));
            t.Apply();
            return t;
        }

        // ================= input =================

        void Update()
        {
            if (Focus == null || (!Focus.Alive && !CardShowing(Focus) && _w.Population > 0)) Focus = PickFocus();
            var kb = Keyboard.current;
            if (kb == null) return;
            if (MenuOpen)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) MenuOpen = false;
                return;
            }
            if (kb.tabKey.wasPressedThisFrame) MenuOpen = true;
            if (kb.spaceKey.wasPressedThisFrame) _w.Paused = !_w.Paused;
            if (kb.digit1Key.wasPressedThisFrame) SetSpeed(1f);
            if (kb.digit2Key.wasPressedThisFrame) SetSpeed(2f);
            if (kb.digit3Key.wasPressedThisFrame) SetSpeed(5f);
            if (kb.digit4Key.wasPressedThisFrame) SetSpeed(10f);
            if (kb.digit5Key.wasPressedThisFrame) SetSpeed(50f);
            if (kb.nKey.wasPressedThisFrame) _w.AddElement(ElementType.NewGloub, "", false);
            if (kb.gKey.wasPressedThisFrame) GroupView = !GroupView;
            if (kb.fKey.wasPressedThisFrame) Focus = NextFocus();
            if (kb.hKey.wasPressedThisFrame) HideControls = !HideControls;
            if (kb.iKey.wasPressedThisFrame) HidePanel = !HidePanel;
            if (kb.f1Key.wasPressedThisFrame) HideAll = !HideAll;
            if (kb.escapeKey.wasPressedThisFrame) _cards.Clear();
            if (kb.f2Key.wasPressedThisFrame)
            {
                // portrait window presets for recording (9:16)
                int[,] presets = { { 576, 1024 }, { 720, 1280 }, { 1080, 1920 } };
                _preset = (_preset + 1) % 3;
                Screen.SetResolution(presets[_preset, 0], presets[_preset, 1], FullScreenMode.Windowed);
            }
            if (kb.f5Key.wasPressedThisFrame) { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !OverControls(mouse.position.ReadValue()))
            {
                var cam = Camera.main;
                ExpGloub best = null; float bd = 60f * _s * 2f;
                var mp = mouse.position.ReadValue();
                foreach (var g in _w.Gloubs)
                {
                    if (g == null || g.InShelter) continue;
                    var sp = cam.WorldToScreenPoint(g.transform.position + Vector3.up * 0.7f);
                    if (sp.z < 0f) continue;
                    float d = Vector2.Distance(mp, sp);
                    if (d < bd) { bd = d; best = g; }
                }
                if (best != null) { Focus = best; GroupView = false; }
            }
        }

        bool OverControls(Vector2 screenPos)
        {
            // controls live in the top-right corner and the bottom strip
            float y = (Screen.height - screenPos.y) / _s, x = screenPos.x / _s;
            return y > VH - 190f || MenuOpen;
        }

        void SetSpeed(float s) { _w.Speed = s; _w.Paused = false; }

        bool CardShowing(ExpGloub g) { foreach (var c in _cards) if (c.G == g && Time.unscaledTime < c.Until) return true; return false; }

        ExpGloub PickFocus()
        {
            ExpGloub best = null;
            foreach (var g in _w.Gloubs) if (g != null && g.Alive && (best == null || g.Number < best.Number)) best = g;
            if (best == null && _w.Gloubs.Count > 0) best = _w.Gloubs[_w.Gloubs.Count - 1];
            return best;
        }

        ExpGloub NextFocus()
        {
            var alive = _w.Gloubs.FindAll(g => g != null && g.Alive);
            if (alive.Count == 0) return Focus;
            int i = Focus != null ? alive.IndexOf(Focus) : -1;
            GroupView = false;
            return alive[(i + 1) % alive.Count];
        }

        // ================= drawing helpers =================

        GUIStyle S(int size, FontStyle fs = FontStyle.Bold, TextAnchor a = TextAnchor.MiddleCenter)
        {
            if (_st == null) _st = new GUIStyle { font = _font, richText = true, wordWrap = false };
            _st.fontSize = size; _st.fontStyle = fs; _st.alignment = a; _st.normal.textColor = Color.white; _st.wordWrap = false;
            return _st;
        }

        void Text(Rect r, string t, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, FontStyle fs = FontStyle.Bold, float outline = 3f)
        {
            var st = S(size, fs, a);
            if (outline > 0f)
            {
                st.normal.textColor = new Color(0f, 0f, 0f, 0.85f * c.a);
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * Mathf.PI / 4f;
                    GUI.Label(new Rect(r.x + Mathf.Cos(ang) * outline, r.y + Mathf.Sin(ang) * outline, r.width, r.height), t, st);
                }
            }
            st.normal.textColor = c;
            GUI.Label(r, t, st);
        }

        float TextWidth(string t, int size, FontStyle fs = FontStyle.Bold) => S(size, fs).CalcSize(new GUIContent(t)).x;

        void Box(Rect r, Color c, bool round = true)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (round) GUI.DrawTexture(r, _white, ScaleMode.StretchToFill, true, 0, c, 0, Mathf.Min(16f, r.height * 0.5f));
            else GUI.DrawTexture(r, _white, ScaleMode.StretchToFill, true, 0, c, 0, 0);
        }

        void Pill(Rect r, Color c) => Box(r, c);

        bool Button(Rect r, string label, bool active = false)
        {
            Box(r, active ? new Color(1f, 0.82f, 0.25f, 0.95f) : new Color(0.1f, 0.1f, 0.12f, 0.75f));
            int fsz = Mathf.RoundToInt(r.height * 0.42f);
            while (fsz > 14 && TextWidth(label, fsz) > r.width - 16f) fsz--;
            Text(r, label, fsz, active ? Color.black : Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            var e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) { e.Use(); return true; }
            return false;
        }

        // ================= OnGUI =================

        void OnGUI()
        {
            if (_w == null) return;
            _s = Mathf.Min(Screen.width / 1080f, Screen.height / 1920f);
            if (Screen.width > Screen.height) _s = Screen.height / 1500f;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(_s, _s, 1f));
            if (HideAll) { if (MenuOpen) DrawMenu(); return; }

            DrawWorldLabels();
            DrawHeader();
            DrawAddedList();
            if (!HidePanel && Focus != null) DrawPanel(Focus);
            DrawToast();
            DrawCards();
            if (!HideControls) DrawControls();
            if (MenuOpen) DrawMenu();
        }

        void DrawHeader()
        {
            float cx = VW * 0.5f;
            Text(new Rect(0, 34, VW, 80), _w.Config.title, 66, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, 4f);
            float y = 112;
            if (_w.Config.episode > 0) { Text(new Rect(0, y, VW, 40), "EPISODE " + _w.Config.episode, 34, new Color(1f, 0.85f, 0.3f)); y += 40; }
            Text(new Rect(0, y, VW, 140), "DAY " + _w.Day, 132, new Color(1f, 0.86f, 0.28f), TextAnchor.MiddleCenter, FontStyle.Bold, 5f);
            y += 138;
            string sub = _w.Clock + (string.IsNullOrEmpty(_w.WeatherLabel) ? "" : "   ·   " + _w.WeatherLabel);
            Text(new Rect(0, y, VW, 44), sub, 38, new Color(1f, 1f, 1f, 0.92f));
            y += 58;

            // deaths + population pills
            string dead = "Gloubs lost: " + _w.TotalDeaths;
            string pop = "Population: " + _w.Population;
            float w1 = TextWidth(dead, 36) + 100f, w2 = TextWidth(pop, 36) + 56f, gap = 24f;
            float x = cx - (w1 + w2 + gap) * 0.5f;
            Pill(new Rect(x, y, w1, 64), new Color(0.08f, 0.08f, 0.1f, 0.78f));
            var old = GUI.color; GUI.color = new Color(0.95f, 0.95f, 0.95f);
            GUI.DrawTexture(new Rect(x + 22, y + 12, 46, 40), _skull, ScaleMode.ScaleToFit);
            GUI.color = old;
            Text(new Rect(x + 78, y, w1 - 90, 64), dead, 36, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 0f);
            x += w1 + gap;
            Pill(new Rect(x, y, w2, 64), new Color(0.08f, 0.08f, 0.1f, 0.78f));
            Text(new Rect(x, y, w2, 64), pop, 36, _w.Population > 0 ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.55f, 0.5f), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
        }

        void DrawAddedList()
        {
            var list = _w.Added;
            float y = 440f, x = 36f;
            if (list.Count == 0)
            {
                Text(new Rect(x, y, 700, 40), "NOTHING ADDED YET", 30, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft);
                return;
            }
            Text(new Rect(x, y, 700, 40), "ADDED SO FAR", 30, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleLeft);
            y += 44f;
            int start = Mathf.Max(0, list.Count - 7);
            for (int i = start; i < list.Count; i++)
            {
                var e = list[i];
                string line = $"{e.what}";
                string by = string.IsNullOrEmpty(e.by) ? "" : $"Added by {e.by}";
                float w = Mathf.Max(TextWidth(line, 30), TextWidth(by, 24, FontStyle.Normal)) + 40f;
                float hgt = string.IsNullOrEmpty(by) ? 46f : 72f;
                Box(new Rect(x, y, w, hgt), new Color(0.08f, 0.08f, 0.1f, 0.62f));
                Text(new Rect(x + 18, y + 4, w, 38), line, 30, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 0f);
                if (by.Length > 0) Text(new Rect(x + 18, y + 38, w, 30), by, 24, new Color(0.75f, 0.9f, 1f), TextAnchor.MiddleLeft, FontStyle.Normal, 0f);
                y += hgt + 8f;
            }
        }

        void DrawPanel(ExpGloub g)
        {
            float w = Mathf.Min(1000f, VW - 40f), h = 470f;
            float x = (VW - w) * 0.5f, y = VH - h - (HideControls ? 30f : 200f);
            Box(new Rect(x, y, w, h), new Color(0.06f, 0.06f, 0.08f, 0.8f));
            Text(new Rect(x + 34, y + 18, 400, 60), g.Label, 50, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 0f);
            // status tag
            string st = ExpText.State(g.State);
            float tw = TextWidth(st, 40) + 50f;
            var sc = ExpText.StateColor(g.State);
            Pill(new Rect(x + w - tw - 30, y + 20, tw, 58), sc);
            Text(new Rect(x + w - tw - 30, y + 20, tw, 58), st, 40, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            string info = (g.Alive ? g.Activity : "Cause of death: " + ExpText.Cause(g.Cause));
            Text(new Rect(x + 34, y + 82, w - 60, 44), info, 32, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleLeft, FontStyle.Italic, 0f);
            string age = (g.Alive ? "Alive for " : "Survived ") + ExpText.Duration(g.AliveHours) + (g.Sex == Gloub.Life.Sex.Femme ? "   ·   female" : "   ·   male")
                         + (!g.IsAdult && g.Alive ? "   ·   baby" : "") + (g.Pregnant ? "   ·   pregnant" : "");
            Text(new Rect(x + 34, y + 122, w - 60, 36), age, 26, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Normal, 0f);

            float by = y + 172f, bh = 50f;
            Bar(x + 34, by, w - 68, "Hunger", 1f - g.Satiety, true); by += bh + 6;
            Bar(x + 34, by, w - 68, "Thirst", 1f - g.Hydration, true); by += bh + 6;
            Bar(x + 34, by, w - 68, "Stress", g.Stress, true); by += bh + 6;
            Bar(x + 34, by, w - 68, "Energy", g.Energy, false); by += bh + 6;
            Bar(x + 34, by, w - 68, "Health", g.Alive ? g.Health : 0f, false);
        }

        void Bar(float x, float y, float w, string label, float v, bool badWhenHigh)
        {
            v = Mathf.Clamp01(v);
            Text(new Rect(x, y, 180, 46), label, 32, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 0f);
            float bx = x + 190, bw = w - 190 - 100;
            Box(new Rect(bx, y + 8, bw, 32), new Color(1f, 1f, 1f, 0.12f));
            float good = badWhenHigh ? 1f - v : v;
            var c = good > 0.6f ? Color.Lerp(new Color(1f, 0.8f, 0.2f), new Color(0.35f, 0.9f, 0.4f), (good - 0.6f) / 0.4f)
                                : Color.Lerp(new Color(0.95f, 0.2f, 0.15f), new Color(1f, 0.8f, 0.2f), good / 0.6f);
            if (v > 0.005f) Box(new Rect(bx, y + 8, Mathf.Max(20f, bw * v), 32), c);
            Text(new Rect(bx + bw + 10, y, 90, 46), Mathf.RoundToInt(v * 100f) + "%", 30, Color.white, TextAnchor.MiddleRight, FontStyle.Bold, 0f);
        }

        void DrawWorldLabels()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var g in _w.Gloubs)
            {
                if (g == null || g.InShelter) continue;
                var head = g.transform.position + Vector3.up * (g.Alive ? 2.1f * g.transform.localScale.x : 1.2f);
                var sp = cam.WorldToScreenPoint(head);
                if (sp.z < 0f) continue;
                float x = sp.x / _s, y = (Screen.height - sp.y) / _s;
                if (!g.Alive) continue;
                string st = ExpText.State(g.State);
                bool focus = g == Focus;
                int fs = focus ? 34 : 26;
                float tw = TextWidth(st, fs) + 34f, th = focus ? 52f : 40f;
                var r = new Rect(x - tw * 0.5f, y - th, tw, th);
                Pill(r, ExpText.StateColor(g.State));
                Text(r, st, fs, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
                Text(new Rect(x - 200, y - th - 38, 400, 36), g.Label, focus ? 28 : 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, 2f);
                if (!string.IsNullOrEmpty(g.Emote) && g.Now < g.EmoteUntil)
                {
                    float ew = TextWidth(g.Emote, 30) + 30f;
                    var er = new Rect(x + tw * 0.5f + 6f, y - th - 50f, ew, 46f);
                    Box(er, new Color(1f, 1f, 1f, 0.92f));
                    Text(er, g.Emote, 30, new Color(0.15f, 0.12f, 0.18f), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
                }
            }
            foreach (var t in _w.Tombs)
            {
                if (t.tomb == null) continue;
                var sp = cam.WorldToScreenPoint(t.tomb.position + Vector3.up * 1.35f);
                if (sp.z < 0f) continue;
                float x = sp.x / _s, y = (Screen.height - sp.y) / _s;
                Text(new Rect(x - 200, y - 40, 400, 34), "R.I.P. " + t.g.Label, 24, new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleCenter, FontStyle.Bold, 2f);
                Text(new Rect(x - 250, y - 10, 500, 30), ExpText.Cause(t.g.Cause), 20, new Color(1f, 0.75f, 0.7f), TextAnchor.MiddleCenter, FontStyle.Normal, 2f);
            }
        }

        void DrawToast()
        {
            if (_toast == null || Time.unscaledTime > _toastUntil) return;
            float a = Mathf.Clamp01((_toastUntil - Time.unscaledTime) / 0.5f);
            float w = Mathf.Max(TextWidth("NEW: " + _toast.ToUpperInvariant(), 46), TextWidth("added by " + _toastBy, 32)) + 80f;
            var r = new Rect((VW - w) * 0.5f, VH * 0.42f, w, string.IsNullOrEmpty(_toastBy) ? 90f : 136f);
            Box(r, new Color(1f, 0.82f, 0.25f, 0.95f * a));
            Text(new Rect(r.x, r.y + 12, r.width, 64), "NEW: " + _toast.ToUpperInvariant(), 46, new Color(0.1f, 0.08f, 0.05f, a), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            if (!string.IsNullOrEmpty(_toastBy)) Text(new Rect(r.x, r.y + 76, r.width, 44), "added by " + _toastBy, 32, new Color(0.15f, 0.1f, 0.05f, a), TextAnchor.MiddleCenter, FontStyle.Normal, 0f);
        }

        void DrawCards()
        {
            _cards.RemoveAll(c => Time.unscaledTime > c.Until);
            if (_cards.Count == 0) return;
            var card = _cards[0];
            var g = card.G;
            float a = Mathf.Clamp01((card.Until - Time.unscaledTime) / 0.6f) * Mathf.Clamp01((7f - (card.Until - Time.unscaledTime)) / 0.3f);
            float w = Mathf.Min(980f, VW - 40f), h = 400f;
            var r = new Rect((VW - w) * 0.5f, VH * 0.25f, w, h);
            Box(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.35f * a), false);
            Box(r, new Color(0.05f, 0.04f, 0.05f, 0.92f * a));
            var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect(r.x + w * 0.5f - 42, r.y + 26, 84, 72), _skull, ScaleMode.ScaleToFit);
            GUI.color = old;
            Text(new Rect(r.x, r.y + 104, w, 84), g.Label + " HAS DIED", 70, new Color(1f, 0.3f, 0.25f, a), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            Text(new Rect(r.x, r.y + 200, w, 60), "Cause of death: " + ExpText.Cause(g.Cause), 46, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            Text(new Rect(r.x, r.y + 270, w, 56), "Survived: " + ExpText.Duration(g.AliveHours), 42, new Color(1f, 0.85f, 0.3f, a), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            Text(new Rect(r.x, r.y + 332, w, 44), "Gloubs lost: " + _w.TotalDeaths, 30, new Color(1f, 1f, 1f, 0.6f * a), TextAnchor.MiddleCenter, FontStyle.Normal, 0f);
        }

        void DrawControls()
        {
            // two rows at the bottom: time controls, then actions
            float gap = 10f, bh = 70f;
            float y = VH - 2f * bh - 30f;
            int n = ExpWorld.Speeds.Length + 1;
            float bw = (VW - 40f - gap * (n - 1)) / n;
            float x = 20f;
            if (Button(new Rect(x, y, bw, bh), _w.Paused ? "PLAY" : "PAUSE", _w.Paused)) _w.Paused = !_w.Paused;
            x += bw + gap;
            foreach (var s in ExpWorld.Speeds)
            {
                if (Button(new Rect(x, y, bw, bh), "x" + s, !_w.Paused && Mathf.Approximately(_w.Speed, s))) SetSpeed(s);
                x += bw + gap;
            }
            float by = VH - bh - 14f;
            float w3 = (VW - 40f - 2f * gap) / 3f;
            if (Button(new Rect(20, by, w3, bh), "+ ELEMENT [Tab]")) MenuOpen = true;
            if (Button(new Rect(20 + w3 + gap, by, w3, bh), "NEW GLOUB [N]")) _w.AddElement(ElementType.NewGloub, "", false);
            if (Button(new Rect(20 + 2 * (w3 + gap), by, w3, bh), "HIDE UI [H]")) HideControls = true;
        }

        void DrawMenu()
        {
            var types = (ElementType[])Enum.GetValues(typeof(ElementType));
            float w = Mathf.Min(1000f, VW - 40f);
            int cols = 2, rows = Mathf.CeilToInt(types.Length / (float)cols);
            float bh = 70f, gap = 10f;
            float h = 300f + rows * (bh + gap);
            var r = new Rect((VW - w) * 0.5f, Mathf.Max(20f, (VH - h) * 0.5f), w, h);
            Box(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.5f), false);
            Box(r, new Color(0.08f, 0.08f, 0.1f, 0.97f));
            Text(new Rect(r.x, r.y + 20, w, 60), "ADD ONE ELEMENT", 52, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, FontStyle.Bold, 0f);
            Text(new Rect(r.x + 40, r.y + 100, 240, 60), "Comment by", 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 0f);
            var tf = new GUIStyle(GUI.skin.textField) { font = _font, fontSize = 36, alignment = TextAnchor.MiddleLeft };
            tf.normal.textColor = Color.white; tf.focused.textColor = Color.white;
            GUI.SetNextControlName("user");
            _user = GUI.TextField(new Rect(r.x + 290, r.y + 98, w - 330, 64), _user, 40, tf);
            if (Event.current.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != "user") GUI.FocusControl("user");
            if (Button(new Rect(r.x + 40, r.y + 178, w - 80, 54), (_save ? "[X]" : "[  ]") + "  Save to experiment.json (kept for next episodes)", _save)) _save = !_save;
            float y0 = r.y + 250f, cw = (w - 80f - gap) / cols;
            for (int i = 0; i < types.Length; i++)
            {
                int c = i % cols, row = i / cols;
                var br = new Rect(r.x + 40 + c * (cw + gap), y0 + row * (bh + gap), cw, bh);
                if (Button(br, ExpText.Element(types[i])))
                {
                    _w.AddElement(types[i], _user, _save);
                    MenuOpen = false;
                }
            }
            if (Button(new Rect(r.x + w * 0.5f - 150, r.y + h - 60, 300, 50), "CLOSE [Esc]")) MenuOpen = false;
        }
    }
}
