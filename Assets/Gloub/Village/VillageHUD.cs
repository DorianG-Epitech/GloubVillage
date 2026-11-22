using System.Collections.Generic;
using System.Linq;
using System.Text;
using Gloub.AI;
using Gloub.Life;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gloub.Village
{
    /// <summary>
    /// IMGUI overlay in French: top bar with time controls, news feed, click-to-inspect panel,
    /// statistics window, inhabitants list and help.
    /// </summary>
    public sealed class VillageHUD : MonoBehaviour
    {
        public static VillageHUD Instance { get; private set; }
        public bool MouseOverUi { get; private set; }
        public bool BlockKeys => false;

        public bool ShowLog = true, ShowStats, ShowList, ShowHelp;
        public int Tab;
        public float Speed = 1f;
        float _speedBeforePause = 1f;
        readonly bool[] _catOn = { true, true, true, true, true, true, true };

        VillageController _vc;
        CameraRig _rig;
        Texture2D _white;
        GUIStyle _label, _small, _bold, _title, _box, _btn, _btnOn, _rich;
        Vector2 _logScroll, _panelScroll, _listScroll, _statsScroll;
        readonly List<Rect> _uiRects = new List<Rect>();
        float _scale = 1f;
        int _listSort;

        static readonly string[] TabNames = { "Profil", "Humeur", "Relations", "Famille" };
        static readonly string[] CatNames = { "Amour", "Famille", "Décès", "Conflits", "Travail", "Politique", "Village" };
        static readonly Color[] CatColors =
        {
            new Color(1f, 0.55f, 0.75f), new Color(0.55f, 0.9f, 0.55f), new Color(0.75f, 0.75f, 0.8f), new Color(1f, 0.45f, 0.4f),
            new Color(0.9f, 0.72f, 0.45f), new Color(1f, 0.85f, 0.35f), new Color(0.55f, 0.8f, 1f)
        };
        static readonly float[] Speeds = { 1f, 2f, 5f, 10f };

        void Awake() { Instance = this; }

        void Start()
        {
            _vc = FindFirstObjectByType<VillageController>();
            _rig = FindFirstObjectByType<CameraRig>();
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            SetSpeed(1f);
        }

        public void SetSpeed(float s)
        {
            Speed = s;
            if (s > 0f) _speedBeforePause = s;
            if (FindFirstObjectByType<SimDriver>() is SimDriver d && d.Active) return;
            Time.timeScale = s;
        }

        // ================= input =================

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) SetSpeed(Speed > 0f ? 0f : _speedBeforePause);
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SetSpeed(1f);
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SetSpeed(2f);
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SetSpeed(5f);
                if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SetSpeed(10f);
                if (kb.jKey.wasPressedThisFrame) ShowLog = !ShowLog;
                if (kb.tKey.wasPressedThisFrame) ShowStats = !ShowStats;
                if (kb.pKey.wasPressedThisFrame) ShowList = !ShowList;
                if (kb.hKey.wasPressedThisFrame) ShowHelp = !ShowHelp;
                if (kb.escapeKey.wasPressedThisFrame) { GloubEmotes.Selected = null; ShowStats = ShowList = ShowHelp = false; }
                if (kb.tabKey.wasPressedThisFrame && GloubEmotes.Selected != null) Tab = (Tab + 1) % TabNames.Length;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var mp = mouse.position.ReadValue();
                var gp = new Vector2(mp.x, Screen.height - mp.y);
                MouseOverUi = _uiRects.Any(r => r.Contains(gp));
                if (mouse.leftButton.wasPressedThisFrame && !MouseOverUi) Pick(mp);
            }
        }

        void Pick(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null || _vc == null) return;
            GloubVillager best = null; float bd = 55f;
            foreach (var v in _vc.Villagers)
            {
                if (!v.Alive || v.Inside) continue;
                var c = cam.WorldToScreenPoint(v.transform.position + Vector3.up * 0.7f * v.transform.localScale.x);
                if (c.z < 0f) continue;
                float d = Vector2.Distance(screen, new Vector2(c.x, c.y));
                if (d < bd) { bd = d; best = v; }
            }
            if (best != null) Select(best);
        }

        public void Select(GloubVillager v)
        {
            GloubEmotes.Selected = v;
            if (v != null && v.Inside && v.InsideHouse != null && _rig != null) _rig.Pivot = v.InsideHouse.transform.position;
        }

        // ================= drawing =================

        void Styles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, richText = true };
            _label.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
            _small = new GUIStyle(_label) { fontSize = 13 };
            _bold = new GUIStyle(_label) { fontStyle = FontStyle.Bold };
            _title = new GUIStyle(_label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _rich = new GUIStyle(_label) { wordWrap = false };
            _box = new GUIStyle(GUI.skin.box);
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 14, richText = true };
            _btnOn = new GUIStyle(_btn);
            _btnOn.normal.textColor = new Color(1f, 0.85f, 0.3f);
            _btnOn.fontStyle = FontStyle.Bold;
        }

        Rect Panel(Rect r, float alpha = 0.82f)
        {
            var c = GUI.color;
            GUI.color = new Color(0.07f, 0.06f, 0.09f, alpha);
            GUI.DrawTexture(r, _white);
            GUI.color = c;
            _uiRects.Add(new Rect(r.x * _scale, r.y * _scale, r.width * _scale, r.height * _scale));
            return r;
        }

        void Bar(Rect r, float v, Color c, string text = null)
        {
            var old = GUI.color;
            GUI.color = new Color(0.2f, 0.2f, 0.24f, 0.9f);
            GUI.DrawTexture(r, _white);
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), _white);
            GUI.color = old;
            if (text != null) GUI.Label(new Rect(r.x + 4, r.y - 3, r.width, r.height + 6), text, _small);
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static string Col(string s, Color c) => $"<color=#{Hex(c)}>{s}</color>";

        void OnGUI()
        {
            if (_vc == null || !_vc.Ready) return;
            Styles();
            _uiRects.Clear();
            _scale = Mathf.Max(0.6f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float W = Screen.width / _scale, H = Screen.height / _scale;

            TopBar(W);
            if (ShowLog) LogPanel(H);
            var sel = GloubEmotes.Selected;
            if (sel != null && !sel.Alive) GloubEmotes.Selected = sel = null;
            if (sel != null) Inspect(sel, W, H);
            if (ShowStats) Stats(W, H);
            if (ShowList) List(W, H);
            if (ShowHelp) Help(W, H);
        }

        void TopBar(float W)
        {
            var soc = _vc.Society;
            var clock = _vc.Clock;
            Panel(new Rect(0, 0, W, 46));
            int kids = 0, babies = 0;
            foreach (var p in _vc.Villagers) { if (p.Stage == LifeStage.Bebe) babies++; else if (p.IsChild) kids++; }
            int couples = soc.CountCouples(out int married);
            var chief = soc.Chief;
            float mood = soc.AverageMood();
            string moodCol = Hex(MoodColor(mood));
            string s = $"<b>Jour {clock.Day}</b> · {clock.TimeLabel} · {clock.SeasonName} (an {clock.Year})   |   " +
                       $"<b>{_vc.Villagers.Count}</b> Gloubs ({kids} enfants, {babies} bébés)   |   ♥ {couples} couples ({married} mariés)   |   " +
                       $"Humeur <color=#{moodCol}><b>{mood:F0}</b></color>   |   Nourriture {soc.FoodTotal:F0}{(soc.Rationing ? " <color=#ff8866>(rationnement)</color>" : "")}   |   " +
                       $"Trésor {soc.Treasury:F0} glands   |   {(chief != null ? (chief.Sex == Sex.Femme ? "Cheffe" : "Chef") + " : <b>" + chief.FirstName + "</b>" : "Pas de chef")}";
            GUI.Label(new Rect(12, 12, W - 520, 30), s, _rich);
            float x = W - 505;
            bool paused = Speed <= 0f;
            if (GUI.Button(new Rect(x, 8, 62, 30), paused ? "▶" : "II", paused ? _btnOn : _btn)) SetSpeed(paused ? _speedBeforePause : 0f);
            x += 66;
            for (int i = 0; i < Speeds.Length; i++)
            {
                bool on = Mathf.Approximately(Speed, Speeds[i]);
                if (GUI.Button(new Rect(x, 8, 48, 30), "x" + Speeds[i], on ? _btnOn : _btn)) SetSpeed(Speeds[i]);
                x += 51;
            }
            x += 6;
            if (GUI.Button(new Rect(x, 8, 36, 30), "J", ShowLog ? _btnOn : _btn)) ShowLog = !ShowLog; x += 39;
            if (GUI.Button(new Rect(x, 8, 36, 30), "T", ShowStats ? _btnOn : _btn)) ShowStats = !ShowStats; x += 39;
            if (GUI.Button(new Rect(x, 8, 36, 30), "P", ShowList ? _btnOn : _btn)) ShowList = !ShowList; x += 39;
            if (GUI.Button(new Rect(x, 8, 36, 30), "?", ShowHelp ? _btnOn : _btn)) ShowHelp = !ShowHelp;
        }

        void LogPanel(float H)
        {
            var soc = _vc.Society;
            var r = Panel(new Rect(8, H - 348, 660, 340));
            GUI.Label(new Rect(r.x + 10, r.y + 6, 300, 26), "Journal du village", _title);
            float x = r.x + 210;
            for (int i = 0; i < CatNames.Length; i++)
            {
                var st = _catOn[i] ? _btnOn : _btn;
                string t = Col(CatNames[i], _catOn[i] ? CatColors[i] : Color.gray);
                if (GUI.Button(new Rect(x, r.y + 8, 62, 22), t, st)) _catOn[i] = !_catOn[i];
                x += 64;
            }
            var entries = soc.LogEntries.Where(e => _catOn[(int)e.Cat]).Reverse().Take(80).ToList();
            float lineH = 20f;
            var view = new Rect(0, 0, r.width - 30, entries.Count * lineH + 4);
            _logScroll = GUI.BeginScrollView(new Rect(r.x + 6, r.y + 38, r.width - 12, r.height - 44), _logScroll, view);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                GUI.Label(new Rect(4, i * lineH, view.width, lineH + 4),
                    $"<color=#999999>J{e.Day} {e.Time}</color>  {Col(e.Text, CatColors[(int)e.Cat])}", _small);
            }
            GUI.EndScrollView();
        }

        // ---------------- inspect panel

        void Inspect(GloubVillager v, float W, float H)
        {
            var soc = _vc.Society;
            var r = Panel(new Rect(W - 570, 54, 562, Mathf.Min(H - 64, 900)));
            string sexSym = v.Sex == Sex.Femme ? "♀" : "♂";
            GUI.Label(new Rect(r.x + 12, r.y + 8, 440, 30), $"{(v.IsChief ? "★ " : "")}{v.DisplayName} {sexSym}", _title);
            if (GUI.Button(new Rect(r.xMax - 118, r.y + 10, 74, 24), _rig != null && _rig.Follow ? "<b>Suivi</b>" : "Suivre", _btn) && _rig != null) _rig.Follow = !_rig.Follow;
            if (GUI.Button(new Rect(r.xMax - 40, r.y + 10, 30, 24), "X", _btn)) { GloubEmotes.Selected = null; return; }
            GUI.Label(new Rect(r.x + 12, r.y + 38, 540, 22),
                $"{Mathf.FloorToInt(v.Age)} ans · {FR.StageName(v.Stage, v.Sex)} · {FR.JobName(v.Job, v.Sex)} · <i>{v.CurrentActionLabel}</i>", _small);
            for (int i = 0; i < TabNames.Length; i++)
                if (GUI.Button(new Rect(r.x + 12 + i * 112, r.y + 64, 108, 26), TabNames[i], Tab == i ? _btnOn : _btn)) Tab = i;
            var area = new Rect(r.x + 8, r.y + 98, r.width - 16, r.height - 106);
            var view = new Rect(0, 0, area.width - 20, 1400);
            _panelScroll = GUI.BeginScrollView(area, _panelScroll, view);
            float y = 4;
            switch (Tab)
            {
                case 0: y = ProfileTab(v, view.width, y); break;
                case 1: y = MoodTab(v, view.width, y); break;
                case 2: y = RelationsTab(v, view.width, y); break;
                case 3: y = FamilyTab(v, view.width, y); break;
            }
            GUI.EndScrollView();
        }

        float Line(float y, string text, float w, GUIStyle st = null)
        {
            st = st ?? _label;
            float h = st.CalcHeight(new GUIContent(text), w);
            GUI.Label(new Rect(4, y, w, h), text, st);
            return y + h + 1;
        }

        float Section(float y, string t, float w) => Line(y + 6, $"<b><color=#ffd866>{t}</color></b>", w);

        float ProfileTab(GloubVillager v, float w, float y)
        {
            var soc = _vc.Society;
            string orient = v.Orient == Orientation.Hetero ? "hétéro" : v.Orient == Orientation.Homo ? (v.Sex == Sex.Femme ? "lesbienne" : "gay") : "bi";
            y = Section(y, "Identité", w);
            y = Line(y, $"Né{E(v)} le jour {Mathf.FloorToInt(soc.Rec(v.Id)?.BornDay ?? 0)} · {orient} · prestige <b>{v.Prestige:F0}</b>/100", w);
            string love = "Célibataire";
            var p = v.Partner;
            if (p != null) love = v.Married ? $"Marié{E(v)} à <b>{p.FirstName}</b> (♥ {v.PartnerRomance:F0})" : $"En couple avec <b>{p.FirstName}</b> (♥ {v.PartnerRomance:F0})";
            else if (v.Widowed) love = v.Sex == Sex.Femme ? "Veuve" : "Veuf";
            if (v.AffairId >= 0) { var a = _vc.Find(v.AffairId); if (a != null) love += $"  ·  <color=#ff77aa>liaison secrète avec {a.FirstName}</color>"; }
            y = Line(y, "Amour : " + love, w);
            var home = v.Home;
            y = Line(y, "Maison : " + (home != null && home.Built ? $"{home.FamilyName} (n°{home.Index}, {home.Occupants.Count}/{home.Capacity} habitants{(home.OwnerId == v.Id ? ", propriétaire" : "")})" : "<color=#ff8866>sans-abri</color>"), w);
            y = Section(y, "Travail & argent", w);
            if (v.IsAdult) y = Line(y, $"{FR.JobName(v.Job, v.Sex)}{(v.HasRealJob ? $" · niveau {v.Skill:F1}/10 · {v.HoursWorkedToday:F1} h aujourd'hui · aptitude {soc.Aptitude(v, v.Job) * 100f:F0}%" : "")}", w);
            y = Line(y, $"Argent : <b>{v.Money:F0}</b> glands · Instruction : {v.Education:F1}", w);
            var best = Enumerable.Range(1, 8).Select(i => ((Job)i, v.Skills[i])).Where(t => t.Item2 >= 0.5f).OrderByDescending(t => t.Item2).Take(4);
            string sk = string.Join(", ", best.Select(t => $"{FR.JobName(t.Item1, v.Sex)} {t.Item2:F1}"));
            if (sk.Length > 0) y = Line(y, "Compétences : " + sk, w, _small);
            y = Section(y, "Santé", w);
            Bar(new Rect(4, y + 3, 200, 14), v.Health, Color.Lerp(new Color(0.9f, 0.3f, 0.3f), new Color(0.4f, 0.85f, 0.4f), v.Health), $"Santé {v.Health * 100f:F0}%");
            string st = (v.Sick ? "<color=#ff8866>malade</color> " : "") + (v.Injury > 0.3f ? "<color=#ff8866>blessé" + E(v) + "</color> " : "") + (v.Pregnant ? $"<color=#ffaacc>enceinte ({v.PregHours / Tune.PregnancyHours * 100f:F0}%)</color>" : "");
            GUI.Label(new Rect(214, y, w - 214, 22), st, _small);
            y += 22;
            y = Section(y, "Personnalité  (" + v.Traits.Mbti + ")", w);
            y = Trait(y, "Ouverture", v.Traits.O, w);
            y = Trait(y, "Conscience", v.Traits.C, w);
            y = Trait(y, "Extraversion", v.Traits.E, w);
            y = Trait(y, "Agréabilité", v.Traits.A, w);
            y = Trait(y, "Névrosisme", v.Traits.N, w);
            y = Line(y, "Traits : <b>" + v.Traits.QuirkList(v.Sex) + "</b>", w);
            y = Line(y, $"Veut {v.Traits.WantedChildren} enfant(s) · Objectif : {v.GoalLabel}", w, _small);
            return y;
        }

        static string E(GloubVillager v) => v.Sex == Sex.Femme ? "e" : "";

        float Trait(float y, string name, float val, float w)
        {
            GUI.Label(new Rect(4, y, 130, 20), name, _small);
            Bar(new Rect(130, y + 4, 240, 12), val, new Color(0.55f, 0.75f, 1f));
            GUI.Label(new Rect(378, y, 60, 20), (val * 100f).ToString("F0"), _small);
            return y + 20;
        }

        static Color MoodColor(float m) => m >= 50f ? Color.Lerp(new Color(0.95f, 0.9f, 0.4f), new Color(0.45f, 0.95f, 0.45f), (m - 50f) / 40f)
                                                     : Color.Lerp(new Color(0.95f, 0.3f, 0.3f), new Color(0.95f, 0.9f, 0.4f), m / 50f);

        static string MoodWord(float m) => m >= 85 ? "Radieux" : m >= 70 ? "Heureux" : m >= 55 ? "Bien" : m >= 42 ? "Neutre" : m >= 30 ? "Morose" : m >= 18 ? "Malheureux" : "Au bord du gouffre";

        float MoodTab(GloubVillager v, float w, float y)
        {
            var m = v.Mind;
            y = Section(y, "Humeur", w);
            Bar(new Rect(4, y + 3, 300, 18), m.Mood / 100f, MoodColor(m.Mood), $"{m.Mood:F0}/100 · {MoodWord(m.Mood)}");
            y += 26;
            if (m.Break != Breakdown.Aucune) y = Line(y, $"<color=#ff7766><b>Crise : {FR.BreakName(m.Break)}</b></color>", w);
            y = Section(y, "Émotions", w);
            for (int i = 0; i < m.Emo.Length; i++)
            {
                GUI.Label(new Rect(4 + (i % 2) * 260, y, 100, 20), FR.EmotionNames[i], _small);
                Bar(new Rect(100 + (i % 2) * 260, y + 4, 140, 12), m.Emo[i], FR.EmotionColors[i]);
                if (i % 2 == 1) y += 20;
            }
            y += 24;
            y = Section(y, "Besoins", w);
            for (int i = 0; i < v.Needs.V.Length; i++)
            {
                float val = v.Needs.V[i];
                GUI.Label(new Rect(4 + (i % 2) * 260, y, 120, 20), FR.NeedNames[i], _small);
                Bar(new Rect(120 + (i % 2) * 260, y + 4, 120, 12), val, Color.Lerp(new Color(0.9f, 0.35f, 0.3f), new Color(0.45f, 0.85f, 0.5f), val));
                if (i % 2 == 1) y += 20;
            }
            y += 8;
            y = Section(y, "Pensées", w);
            var items = new List<(string, float)>();
            foreach (var s in m.Situational) items.Add((s.Key, s.Value));
            foreach (var t in m.List) items.Add((t.Text, t.Mood * t.Fade(v.Now)));
            foreach (var (text, val) in items.OrderBy(t => t.Item2))
            {
                var c = val >= 0 ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.45f);
                GUI.Label(new Rect(4, y, w - 70, 20), text, _small);
                GUI.Label(new Rect(w - 60, y, 60, 20), Col((val >= 0 ? "+" : "") + val.ToString("F0"), c), _small);
                y += 19;
            }
            return y;
        }

        public string RelLabel(GloubVillager v, int otherId, Relation r)
        {
            var soc = _vc.Society;
            var rec = soc.Rec(otherId);
            bool f = rec != null && rec.Sex == Sex.Femme;
            if (otherId == v.PartnerId) return v.Married ? (f ? "Épouse" : "Époux") : (f ? "Amoureuse" : "Amoureux");
            if (otherId == v.AffairId) return f ? "Amante secrète" : "Amant secret";
            string kin = soc.Kin(v.Id, otherId);
            if (kin != null) return kin;
            if (r.Ex) return "Ex";
            float op = r.Opinion;
            if (op >= 70) return f ? "Meilleure amie" : "Meilleur ami";
            if (op >= 35) return f ? "Amie" : "Ami";
            if (op >= 12) return f ? "Copine" : "Copain";
            if (op > -12) return "Connaissance";
            if (op > -40) return f ? "Rivale" : "Rival";
            if (op > -70) return f ? "Ennemie" : "Ennemi";
            return "Haine viscérale";
        }

        float RelationsTab(GloubVillager v, float w, float y)
        {
            y = Section(y, "Relations (opinion de " + v.FirstName + ")", w);
            GUI.Label(new Rect(4, y, 200, 20), "<color=#aaaaaa>Gloub</color>", _small);
            GUI.Label(new Rect(170, y, 150, 20), "<color=#aaaaaa>Lien</color>", _small);
            GUI.Label(new Rect(320, y, 80, 20), "<color=#aaaaaa>Opinion</color>", _small);
            GUI.Label(new Rect(440, y, 80, 20), "<color=#aaaaaa>Amour</color>", _small);
            y += 22;
            var rels = v.Relations.Values.Where(r => _vc.Find(r.Other) != null)
                .OrderByDescending(r => Mathf.Abs(r.Opinion) + r.Romance + (r.Other == v.PartnerId ? 500 : 0) + (_vc.Society.Kin(v.Id, r.Other) != null ? 40 : 0)).Take(26).ToList();
            foreach (var r in rels)
            {
                var o = _vc.Find(r.Other);
                if (GUI.Button(new Rect(4, y, 160, 20), o.FirstName, _btn)) { Select(o); return y; }
                GUI.Label(new Rect(170, y, 150, 20), RelLabel(v, r.Other, r), _small);
                var c = r.Opinion >= 0 ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.45f);
                Bar(new Rect(320, y + 4, 100, 12), (r.Opinion + 100f) / 200f, c, r.Opinion.ToString("F0"));
                if (r.Romance > 1f) Bar(new Rect(440, y + 4, 80, 12), r.Romance / 100f, new Color(1f, 0.45f, 0.65f), "♥ " + r.Romance.ToString("F0"));
                y += 22;
            }
            return y;
        }

        float FamilyTab(GloubVillager v, float w, float y)
        {
            var soc = _vc.Society;
            var rec = soc.Rec(v.Id);
            y = Section(y, "Famille " + v.LastName, w);
            void Person(string role, int id)
            {
                var r = soc.Rec(id);
                if (r == null) return;
                bool alive = r.Alive;
                string extra = alive ? $"{Mathf.FloorToInt(r.V.Age)} ans" : r.Left ? "parti(e) du village" : $"† jour {Mathf.FloorToInt(r.DiedDay)} ({r.Cause})";
                GUI.Label(new Rect(4, y, 130, 20), $"<color=#aaaaaa>{role}</color>", _small);
                if (alive) { if (GUI.Button(new Rect(130, y, 170, 20), r.Name, _btn)) Select(r.V); }
                else GUI.Label(new Rect(134, y, 170, 20), $"<color=#888888>{r.Name}</color>", _small);
                GUI.Label(new Rect(306, y, w - 306, 20), extra, _small);
                y += 22;
            }
            if (rec != null)
            {
                foreach (var pid in new[] { rec.Mother, rec.Father })
                {
                    if (pid < 0) continue;
                    var pr = soc.Rec(pid);
                    if (pr == null) continue;
                    foreach (var gid in new[] { pr.Mother, pr.Father }) if (gid >= 0) Person(soc.Rec(gid)?.Sex == Sex.Femme ? "Grand-mère" : "Grand-père", gid);
                }
                foreach (var pid in new[] { rec.Mother, rec.Father }) if (pid >= 0) Person(soc.Rec(pid)?.Sex == Sex.Femme ? "Mère" : "Père", pid);
                if (rec.Mother < 0 && rec.Father < 0) y = Line(y, "<color=#999999>Parents inconnus (fondateur ou nouveau venu)</color>", w, _small);
            }
            if (v.PartnerId >= 0) Person(v.Married ? (v.Partner?.Sex == Sex.Femme ? "Épouse" : "Époux") : "Partenaire", v.PartnerId);
            foreach (var kv in v.Relations) if (kv.Value.Ex && kv.Key != v.PartnerId) Person("Ex", kv.Key);
            foreach (var r in soc.Records.Values)
            {
                if (r.Id == v.Id) continue;
                string k = soc.Kin(v.Id, r.Id);
                if (k == "Frère" || k == "Sœur") Person(k, r.Id);
            }
            if (rec != null)
                foreach (var cid in rec.Children)
                {
                    var cr = soc.Rec(cid);
                    Person(cr != null && cr.Sex == Sex.Femme ? "Fille" : "Fils", cid);
                    if (cr != null) foreach (var gc in cr.Children) Person(soc.Rec(gc)?.Sex == Sex.Femme ? "  Petite-fille" : "  Petit-fils", gc);
                }
            y += 6;
            var home = v.Home;
            if (home != null)
            {
                y = Section(y, "Sous le même toit", w);
                foreach (var o in home.Occupants) if (o != v) Person(soc.Kin(v.Id, o.Id) ?? (o.Id == v.PartnerId ? "Partenaire" : "Colocataire"), o.Id);
            }
            return y;
        }

        // ---------------- stats / list / help

        void Stats(float W, float H)
        {
            var soc = _vc.Society;
            var r = Panel(new Rect(W * 0.5f - 470, 70, 940, Mathf.Min(H - 440, 640)), 0.92f);
            GUI.Label(new Rect(r.x + 12, r.y + 8, 400, 30), "Statistiques du village", _title);
            if (GUI.Button(new Rect(r.xMax - 40, r.y + 10, 30, 24), "X", _btn)) ShowStats = false;
            var ppl = _vc.Villagers;
            float y = r.y + 44, x = r.x + 14;
            var sb = new StringBuilder();
            int f = ppl.Count(p => p.Sex == Sex.Femme);
            sb.AppendLine($"<b>Population</b> : {ppl.Count} ({f} ♀, {ppl.Count - f} ♂)");
            foreach (LifeStage st in System.Enum.GetValues(typeof(LifeStage))) sb.Append($"{FR.StageName(st, Sex.Homme)} {ppl.Count(p => p.Stage == st)} · ");
            sb.AppendLine();
            sb.AppendLine($"Naissances {soc.TotalBirths} · Décès {soc.TotalDeaths} · Arrivées {soc.TotalArrived} · Départs {soc.TotalLeft}");
            sb.AppendLine($"Mariages {soc.TotalMarriages} · Divorces {soc.TotalDivorces} · Bagarres {soc.TotalFights} · Élections {soc.TotalElections}");
            sb.AppendLine($"Maisons {_vc.Homes.Count(h => h.Built)} (+{_vc.Homes.Count(h => !h.Built)} terrains) · Sans-abri {ppl.Count(p => p.Stage != LifeStage.Bebe && (p.Home == null || !p.Home.Built))}");
            sb.AppendLine($"Récoltes {soc.FoodRaw:F0} · Repas {soc.Meals:F0} · Trésor {soc.Treasury:F0} · Salaire {soc.Salary:F0}{(soc.FreeSoup ? " · soupe populaire" : "")}{(soc.Rationing ? " · rationnement" : "")}");
            sb.AppendLine("<b>Métiers</b> : " + string.Join(" · ", ppl.Where(p => p.IsAdult).GroupBy(p => p.Job).OrderByDescending(g => g.Count()).Select(g => $"{FR.JobName(g.Key, Sex.Homme)} {g.Count()}")));
            var adults = ppl.Where(p => p.Stage != LifeStage.Bebe).ToList();
            if (adults.Count > 0)
            {
                var loved = adults.OrderByDescending(p => ppl.Sum(o => o.Relations.TryGetValue(p.Id, out var rr) ? rr.Opinion : 0f)).First();
                var hated = adults.OrderBy(p => ppl.Sum(o => o.Relations.TryGetValue(p.Id, out var rr) ? rr.Opinion : 0f)).First();
                var rich = adults.OrderByDescending(p => p.Money).First();
                var old = adults.OrderByDescending(p => p.Age).First();
                var happy = adults.OrderByDescending(p => p.Mind.Mood).First();
                var sad = adults.OrderBy(p => p.Mind.Mood).First();
                sb.AppendLine($"Le plus aimé : <b>{loved.FirstName}</b> · Le plus détesté : <b>{hated.FirstName}</b> · Le plus riche : <b>{rich.FirstName}</b> ({rich.Money:F0})");
                sb.AppendLine($"Doyen : <b>{old.FirstName}</b> ({old.Age:F0} ans) · Le plus heureux : <b>{happy.FirstName}</b> · Le plus malheureux : <b>{sad.FirstName}</b>");
            }
            GUI.Label(new Rect(x, y, r.width - 28, 240), sb.ToString(), _label);
            y += 236;
            // Charts
            var hist = soc.History;
            if (hist.Count > 0)
            {
                float cw = r.width - 40, ch = 120;
                Chart(new Rect(x, y, cw * 0.5f - 8, ch), hist.Select(h => (float)h.Pop).ToList(), new Color(0.5f, 0.8f, 1f), "Population");
                Chart(new Rect(x + cw * 0.5f + 8, y, cw * 0.5f - 8, ch), hist.Select(h => h.Mood).ToList(), new Color(0.6f, 0.95f, 0.5f), "Humeur moyenne", 100f);
                y += ch + 30;
                Chart(new Rect(x, y, cw * 0.5f - 8, ch * 0.8f), hist.Select(h => h.Food).ToList(), new Color(0.95f, 0.75f, 0.4f), "Nourriture");
                Chart(new Rect(x + cw * 0.5f + 8, y, cw * 0.5f - 8, ch * 0.8f), hist.Select(h => (float)h.Couples).ToList(), new Color(1f, 0.5f, 0.7f), "Couples");
            }
        }

        void Chart(Rect r, List<float> vals, Color c, string label, float max = -1f)
        {
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.06f);
            GUI.DrawTexture(r, _white);
            if (max < 0f) max = Mathf.Max(1f, vals.Max() * 1.1f);
            int n = vals.Count;
            float bw = r.width / Mathf.Max(n, 1);
            GUI.color = c;
            for (int i = 0; i < n; i++)
            {
                float h = Mathf.Clamp01(vals[i] / max) * r.height;
                GUI.DrawTexture(new Rect(r.x + i * bw, r.yMax - h, Mathf.Max(1f, bw - 1f), h), _white);
            }
            GUI.color = old;
            GUI.Label(new Rect(r.x + 4, r.y - 20, r.width, 20), $"{label}  <color=#aaaaaa>(dernier : {(n > 0 ? vals[n - 1] : 0):F0}, max {max:F0})</color>", _small);
        }

        void List(float W, float H)
        {
            var r = Panel(new Rect(W * 0.5f - 430, 70, 860, H - 440), 0.92f);
            GUI.Label(new Rect(r.x + 12, r.y + 8, 300, 30), "Habitants", _title);
            if (GUI.Button(new Rect(r.xMax - 40, r.y + 10, 30, 24), "X", _btn)) ShowList = false;
            string[] sorts = { "Nom", "Âge", "Humeur", "Métier", "Famille" };
            for (int i = 0; i < sorts.Length; i++)
                if (GUI.Button(new Rect(r.x + 160 + i * 86, r.y + 10, 82, 24), sorts[i], _listSort == i ? _btnOn : _btn)) _listSort = i;
            IEnumerable<GloubVillager> q = _vc.Villagers;
            switch (_listSort)
            {
                case 0: q = q.OrderBy(p => p.FirstName); break;
                case 1: q = q.OrderByDescending(p => p.Age); break;
                case 2: q = q.OrderBy(p => p.Mind.Mood); break;
                case 3: q = q.OrderBy(p => p.Job); break;
                case 4: q = q.OrderBy(p => p.LastName).ThenByDescending(p => p.Age); break;
            }
            var list = q.ToList();
            var view = new Rect(0, 0, r.width - 30, list.Count * 22 + 10);
            _listScroll = GUI.BeginScrollView(new Rect(r.x + 8, r.y + 44, r.width - 16, r.height - 52), _listScroll, view);
            float y = 0;
            foreach (var p in list)
            {
                if (GUI.Button(new Rect(0, y, 200, 20), p.DisplayName, _btn)) Select(p);
                GUI.Label(new Rect(206, y, 640, 20),
                    $"{(p.Sex == Sex.Femme ? "♀" : "♂")} {Mathf.FloorToInt(p.Age)} ans · {FR.JobName(p.Job, p.Sex)} · humeur <color=#{Hex(MoodColor(p.Mind.Mood))}>{p.Mind.Mood:F0}</color> · <i>{p.CurrentActionLabel}</i>", _small);
                y += 22;
            }
            GUI.EndScrollView();
        }

        void Help(float W, float H)
        {
            var r = Panel(new Rect(W * 0.5f - 300, H * 0.5f - 230, 600, 460), 0.95f);
            GUI.Label(new Rect(r.x + 14, r.y + 10, 500, 30), "Commandes", _title);
            string t =
                "<b>Clic gauche</b> sur un Gloub : l'inspecter (Tab : onglet suivant)\n" +
                "<b>ZQSD / flèches</b> : déplacer la caméra · <b>A / E</b> : tourner\n" +
                "<b>Clic droit</b> glissé : orbiter · <b>molette</b> : zoom · <b>clic milieu</b> : glisser\n" +
                "<b>F</b> : suivre le Gloub sélectionné · <b>Échap</b> : désélectionner\n\n" +
                "<b>Espace</b> : pause · <b>1 2 3 4</b> : vitesse x1 x2 x5 x10\n" +
                "<b>J</b> : journal · <b>T</b> : statistiques · <b>P</b> : habitants · <b>H</b> : aide\n\n" +
                "Chaque Gloub a une personnalité (Big Five + traits), des besoins, des émotions et des pensées, " +
                "des relations (amitié, amour, haine), une famille, un métier et une maison. " +
                "Ils naissent, grandissent, tombent amoureux, se marient, se disputent, se trompent, " +
                "travaillent, élisent un chef, vieillissent et meurent.";
            GUI.Label(new Rect(r.x + 14, r.y + 48, r.width - 28, r.height - 60), t, _label);
        }
    }
}
