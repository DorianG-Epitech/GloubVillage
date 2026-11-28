using System;
using System.Collections.Generic;
using System.IO;
using Gloub.Life;
using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>
    /// THE GLOUB EXPERIMENT: an empty grey world, one Gloub, and whatever the viewers add.
    /// Owns the clock, the world objects, weather, deaths and the experiment.json config.
    /// </summary>
    public sealed class ExpWorld : MonoBehaviour
    {
        public static ExpWorld I { get; private set; }

        public GameObject GloubPrefab;
        public Material LitTemplate;
        public Material UnlitTemplate;

        // ---------- clock
        public float Hours = ExpTune.StartHour;
        public int Day => 1 + Mathf.FloorToInt(Hours / 24f);
        public float HourOfDay => Mathf.Repeat(Hours, 24f);
        public bool IsNight => HourOfDay >= 21f || HourOfDay < 6f;
        public string Clock => $"{Mathf.FloorToInt(HourOfDay):00}:{Mathf.FloorToInt(HourOfDay % 1f * 60f):00}";
        public float Speed = 1f;
        public bool Paused;
        public static readonly float[] Speeds = { 1f, 2f, 5f, 10f, 50f };

        // ---------- contents
        public readonly List<ExpGloub> Gloubs = new List<ExpGloub>();
        public readonly List<ExpThing> Things = new List<ExpThing>();
        public readonly List<ExpPredator> Predators = new List<ExpPredator>();
        public readonly List<(string what, string by, int day)> Added = new List<(string, string, int)>();
        public readonly List<(ExpGloub g, Transform tomb)> Tombs = new List<(ExpGloub, Transform)>();
        public readonly List<string> EventLog = new List<string>();
        public int NextNumber = 1;
        public int SessionDeaths;
        public int TotalDeaths => Config.previousDeaths + SessionDeaths;
        public int Population { get { int n = 0; foreach (var g in Gloubs) if (g != null && g.Alive) n++; return n; } }
        public bool HasTools, HasSeeds;

        // ---------- weather (in-game hours left)
        public float RainLeft, HeatLeft, ColdLeft, StormLeft;
        public bool Raining => RainLeft > 0f || StormLeft > 0f;
        public bool Heatwave => HeatLeft > 0f;
        public bool Cold => ColdLeft > 0f;
        public bool Storm => StormLeft > 0f;
        public float GrowthMultiplier => (Raining ? 2f : 1f) * (Cold ? 0.3f : 1f) * (Heatwave ? 0.6f : 1f);
        public string WeatherLabel => Storm ? "Lightning storm" : Raining ? "Rain" : Heatwave ? "Heatwave" : Cold ? "Cold snap" : "";

        public ExpConfig Config = new ExpConfig();
        public string ConfigPath;
        public event Action<ExpGloub> Died;
        public event Action<ExpGloub, ExpState, ExpState> StateChanged;
        public event Action<string, string> ElementAdded;

        System.Random _rng;
        Light _sun;
        Camera _cam;
        readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        Weather _weather;
        float _nextStrike;

        // ================= startup =================

        void Awake()
        {
            I = this;
            Time.maximumDeltaTime = 4f;
            LoadConfig();
            _rng = new System.Random(Config.seed);
            var sp = Arg("-expSpeed");
            Speed = sp != null && float.TryParse(sp, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : Mathf.Max(0.1f, Config.startSpeed);
            var qa = Arg("-expQuitAfter");
            if (qa != null) float.TryParse(qa, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _quitAfter);
            BuildWorld();
        }

        void Start()
        {
            for (int i = 0; i < Mathf.Max(0, Config.startGloubs); i++)
                SpawnGloub(i == 0 ? Vector3.zero : FreeSpot(Vector3.zero, 2f, 5f), i % 2 == 0 ? Sex.Homme : Sex.Femme, 4f, true);
            // elements already added in previous days (the Gloubs still have to discover them)
            foreach (var e in Config.elements)
            {
                if (!ExpText.TryParse(e.type, out var t)) { Debug.LogWarning("[EXP] unknown element " + e.type); continue; }
                Spawn(t, e.by, e.HasPos ? new Vector3(e.x, 0f, e.z) : (Vector3?)null, false, e.day);
            }
            Debug.Log($"[EXP] start seed={Config.seed} elements={Config.elements.Count} speed={Speed} config={ConfigPath}");
        }

        public static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
        public static bool Flag(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        void LoadConfig()
        {
            ConfigPath = Arg("-expConfig") ?? Path.Combine(Application.streamingAssetsPath, "experiment.json");
            try
            {
                if (File.Exists(ConfigPath)) Config = JsonUtility.FromJson<ExpConfig>(File.ReadAllText(ConfigPath)) ?? new ExpConfig();
                else { Config = new ExpConfig(); SaveConfig(); }
            }
            catch (Exception ex) { Debug.LogError("[EXP] cannot read " + ConfigPath + ": " + ex.Message); Config = new ExpConfig(); }
            if (Config.elements == null) Config.elements = new List<ExpElementEntry>();
            if (Flag("-expFresh")) Config.elements.Clear();
        }

        public void SaveConfig()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                File.WriteAllText(ConfigPath, JsonUtility.ToJson(Config, true));
            }
            catch (Exception ex) { Debug.LogWarning("[EXP] cannot save " + ConfigPath + ": " + ex.Message); }
        }

        public Material Mat(string key, Color c, bool unlit = false)
        {
            string k = key + (unlit ? "#u" : "") + ColorUtility.ToHtmlStringRGBA(c);
            if (_mats.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(unlit && UnlitTemplate != null ? UnlitTemplate : LitTemplate);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            _mats[k] = m;
            return m;
        }

        void BuildWorld()
        {
            // ground: an endless grey floor that fades into grey fog
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Void";
            Destroy(ground.GetComponent<Collider>());
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = Mat("ground", new Color(0.6f, 0.6f, 0.62f));
            ground.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var sunGo = new GameObject("Sun");
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.6f;

            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera";
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.fieldOfView = 50f;
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 400f;
            camGo.AddComponent<ExpCamera>();
            camGo.AddComponent<AudioListener>();

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 105f;

            _weather = new GameObject("Weather").AddComponent<Weather>();
            _weather.Setup(this);
            gameObject.AddComponent<ExpHUD>();
            if (Arg("-expSmoke") != null) gameObject.AddComponent<ExpSmoke>();
            UpdateLighting();
        }

        // ================= main loop =================

        void Update()
        {
            Time.timeScale = Paused ? 0f : Speed;
            float h = Time.deltaTime * ExpTune.HoursPerSecond;
            if (h > 0f)
            {
                // integrate the sim in small steps so x50 behaves like x1
                int steps = Mathf.Max(1, Mathf.CeilToInt(h / 0.1f));
                float sh = h / steps;
                for (int s = 0; s < steps; s++)
                {
                    Hours += sh;
                    for (int i = 0; i < Gloubs.Count; i++) if (Gloubs[i] != null && Gloubs[i].GetComponent<DropIn>() == null) Gloubs[i].SimTick(sh);
                    for (int i = 0; i < Things.Count; i++) if (Things[i] != null) Things[i].SimTick(sh);
                    WeatherTick(sh);
                }
                Things.RemoveAll(t => t == null);
            }
            UpdateLighting();
            if (Day != _lastDay)
            {
                _lastDay = Day;
                var sb = new System.Text.StringBuilder();
                foreach (var g in Gloubs) if (g != null && g.Alive) { sb.Append($" #{g.Number}{(g.Sex == Sex.Femme ? "F" : "M")}{(g.IsAdult ? "" : "baby")}{(g.Pregnant ? "+preg" : "")}:"); foreach (var kv in g.Bond) if (kv.Key != null) sb.Append($"{kv.Key.Number}={kv.Value:F2},"); }
                Debug.Log($"EXP_DAY day={Day} population={Population} deaths={SessionDeaths} things={Things.Count} bonds:{sb}");
            }
            if (_quitAfter > 0f && Time.realtimeSinceStartup > _quitAfter) Application.Quit();
        }

        int _lastDay;
        float _quitAfter = -1f;

        void WeatherTick(float h)
        {
            RainLeft = Mathf.Max(0f, RainLeft - h);
            HeatLeft = Mathf.Max(0f, HeatLeft - h);
            ColdLeft = Mathf.Max(0f, ColdLeft - h);
            if (StormLeft > 0f)
            {
                StormLeft = Mathf.Max(0f, StormLeft - h);
                _nextStrike -= h;
                if (_nextStrike <= 0f)
                {
                    _nextStrike = 0.4f + (float)_rng.NextDouble() * 1.2f;
                    // lightning hits near the Gloubs (it is a TikTok experiment after all)
                    var center = RandomAliveGloubPos() ?? Vector3.zero;
                    var p = center + Flat((float)_rng.NextDouble() * 360f) * (float)(_rng.NextDouble() * 9.0);
                    Strike(ClampToWorld(p), 1.4f, DeathCause.Lightning);
                }
            }
        }

        void UpdateLighting()
        {
            float hr = HourOfDay;
            float day = Mathf.Clamp01(Mathf.InverseLerp(5f, 8f, hr)) * Mathf.Clamp01(Mathf.InverseLerp(21.5f, 18.5f, hr));
            float sunAngle = Mathf.InverseLerp(6f, 20f, hr) * 180f;
            _sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(18f, 62f, Mathf.Sin(Mathf.Clamp01(sunAngle / 180f) * Mathf.PI)), -40f + sunAngle * 0.6f, 0f);
            float dark = Raining ? 0.65f : 1f;
            _sun.intensity = Mathf.Lerp(0.25f, 1.15f, day) * dark;
            var sunCol = new Color(1f, 0.96f, 0.9f);
            if (Heatwave) sunCol = new Color(1f, 0.82f, 0.6f);
            if (Cold) sunCol = new Color(0.8f, 0.9f, 1f);
            _sun.color = Color.Lerp(new Color(0.55f, 0.6f, 0.9f), sunCol, day);
            var fogDay = new Color(0.74f, 0.75f, 0.77f);
            if (Raining) fogDay = new Color(0.55f, 0.58f, 0.62f);
            if (Heatwave) fogDay = new Color(0.86f, 0.78f, 0.66f);
            if (Cold) fogDay = new Color(0.8f, 0.86f, 0.92f);
            var fog = Color.Lerp(new Color(0.2f, 0.22f, 0.3f), fogDay, day);
            RenderSettings.fogColor = fog;
            if (_cam != null) _cam.backgroundColor = fog;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.3f, 0.33f, 0.48f), new Color(0.8f, 0.82f, 0.86f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.22f, 0.24f, 0.34f), new Color(0.6f, 0.6f, 0.6f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.12f, 0.12f, 0.18f), new Color(0.35f, 0.35f, 0.36f), day);
        }

        // ================= queries used by Gloubs =================

        public void Perceive(ExpGloub g)
        {
            var p = g.transform.position;
            foreach (var t in Things)
            {
                if (t == null || g.Known.Contains(t)) continue;
                if (t is ExpShelter s && !s.Built) continue;
                if (t.EdgeDistance(p) <= ExpTune.SightRadius)
                {
                    g.Known.Add(t);
                    Log($"{g.Label} discovered the {ExpText.Element(t.Type).ToLowerInvariant()}");
                }
            }
            g.Known.RemoveWhere(t => t == null);
        }

        public Vector3 ExploreTarget(ExpGloub g)
        {
            var p = g.transform.position;
            Vector3 best = p; float bestScore = float.MinValue;
            for (int i = 0; i < 6; i++)
            {
                var c = ClampToWorld(p + Flat((float)g.Rng.NextDouble() * 360f) * (8f + (float)g.Rng.NextDouble() * 12f), 0.85f);
                // prefer places not seen recently and not hugging the edge of the world
                float score = (c - p).magnitude - c.magnitude * 0.25f + (float)g.Rng.NextDouble() * 6f;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        public Vector3 FreeSpot(Vector3 around, float rMin, float rMax)
        {
            for (int i = 0; i < 20; i++)
            {
                var c = ClampToWorld(around + Flat((float)_rng.NextDouble() * 360f) * Mathf.Lerp(rMin, rMax, (float)_rng.NextDouble()), 0.9f);
                bool ok = true;
                foreach (var t in Things) if (t != null && t.ObstacleRadius > 0f && t.EdgeDistance(c) < 1.2f) { ok = false; break; }
                if (ok) return c;
            }
            return ClampToWorld(around);
        }

        /// <summary>A free spot next to a thing (not blocked by bushes, trees, other huts), closest to 'from'.</summary>
        public Vector3 Reachable(ExpThing t, Vector3 from)
        {
            if (t is ExpWater wr && wr.IsRiver) return t.Approach(from);
            var direct = t.Approach(from);
            if (!Blocked(direct, t)) return direct;
            Vector3 best = direct; float bd = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                var c = t.Pos + Flat(i * 22.5f) * (t.ObstacleRadius + 0.75f);
                c.y = 0f;
                if (Blocked(c, t)) continue;
                float d = (c - from).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        bool Blocked(Vector3 p, ExpThing except)
        {
            foreach (var o in Things)
                if (o != null && o != except && o.ObstacleRadius > 0f && o.EdgeDistance(p) < 0.5f) return true;
            return false;
        }

        public Vector3 ClampToWorld(Vector3 p, float frac = 1f)
        {
            p.y = 0f;
            float r = ExpTune.WorldRadius * frac;
            return p.magnitude > r ? p.normalized * r : p;
        }

        public Vector3 Resolve(Vector3 p, float r, ExpMover self)
        {
            foreach (var t in Things) if (t != null && t.ObstacleRadius > 0f) p = t.PushOut(p, r);
            foreach (var g in Gloubs)
            {
                if (g == null || !g.Alive || g.InShelter || g.Mover == self || g.Mover == null) continue;
                var d = p - g.transform.position; d.y = 0f;
                float m = d.magnitude, min = r + 0.35f;
                if (m < min && m > 0.001f) p += d / m * (min - m) * 0.5f;
            }
            return ClampToWorld(p);
        }

        public static Vector3 Flat(float deg) => Quaternion.Euler(0f, deg, 0f) * Vector3.forward;

        public bool NearFire(Vector3 p, float extra = 0f)
        {
            foreach (var t in Things) if (t is ExpFire f && f.EdgeDistance(p) < f.WarmRadius + extra) return true;
            return false;
        }

        public ExpFire NearestFire(Vector3 p)
        {
            ExpFire best = null; float bd = float.MaxValue;
            foreach (var t in Things) if (t is ExpFire f) { float d = f.EdgeDistance(p); if (d < bd) { bd = d; best = f; } }
            return best;
        }

        public bool FriendNear(ExpGloub g, float r)
        {
            foreach (var o in Gloubs) if (o != null && o != g && o.Alive && !o.InShelter && Vector3.Distance(o.transform.position, g.transform.position) < r) return true;
            return false;
        }

        public bool AnyOtherAlive(ExpGloub g)
        {
            foreach (var o in Gloubs) if (o != null && o != g && o.Alive) return true;
            return false;
        }

        public ExpPredator ThreatFor(ExpGloub g)
        {
            if (g.InShelter) return null;
            foreach (var p in Predators)
            {
                if (p == null) continue;
                float d = Vector3.Distance(p.transform.position, g.transform.position);
                if (p.Hunting && d < 12f || d < 5f) return p;
            }
            return null;
        }

        public ExpGloub PreyFor(ExpPredator pr)
        {
            ExpGloub best = null; float bd = 30f;
            foreach (var g in Gloubs)
            {
                if (g == null || !g.Alive || g.InShelter || NearFire(g.transform.position, 1.5f) || g.GetComponent<DropIn>() != null) continue;
                float d = Vector3.Distance(g.transform.position, pr.transform.position);
                if (d < bd) { bd = d; best = g; }
            }
            return best;
        }

        public ExpGloub ChatPartnerFor(ExpGloub g)
        {
            if (g.Social > 0.85f || Hours - g.LastChatHour < 2f) return null;
            ExpGloub best = null; float bd = 30f;
            foreach (var o in Gloubs)
            {
                if (o == null || o == g || !o.Alive || o.Sleeping || o.InShelter || o.LyingDown || o.GetComponent<DropIn>() != null) continue;
                float d = Vector3.Distance(o.transform.position, g.transform.position);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        public float BondOf(ExpGloub a, ExpGloub b) => a.Bond.TryGetValue(b, out var v) ? v : 0f;

        public void AddBond(ExpGloub a, ExpGloub b, float x)
        {
            a.Bond[b] = Mathf.Clamp01(BondOf(a, b) + x);
            b.Bond[a] = Mathf.Clamp01(BondOf(b, a) + x);
            // they tell each other where things are
            foreach (var t in a.Known) b.Known.Add(t);
            foreach (var t in b.Known) a.Known.Add(t);
        }

        bool Fertile(ExpGloub g) => g != null && g.Alive && g.IsAdult && g.AgeDays < ExpTune.ElderAgeDays && !g.Sick && g.Satiety > 0.45f && g.Hydration > 0.45f
                                     && !g.Sleeping && !g.InShelter && g.GetComponent<DropIn>() == null;

        public ExpGloub MateFor(ExpGloub g)
        {
            if (!Fertile(g) || Population >= 40) return null;
            var mom = g.Sex == Sex.Femme ? g : null;
            if (mom != null && (mom.Pregnant || Hours - mom.LastBirthHour < 36f)) return null;
            if (Hours - g.LastMateHour < 12f) return null;
            ExpGloub best = null; float bb = 0.3f;
            foreach (var o in Gloubs)
            {
                if (o == null || o == g || o.Sex == g.Sex || !Fertile(o)) continue;
                var f = g.Sex == Sex.Femme ? g : o;
                if (f.Pregnant || Hours - f.LastBirthHour < 36f) continue;
                float b = BondOf(g, o);
                if (b >= bb) { bb = b; best = o; }
            }
            return best;
        }

        public void Conceive(ExpGloub a, ExpGloub b)
        {
            var mom = a.Sex == Sex.Femme ? a : b;
            a.LastMateHour = b.LastMateHour = Hours;
            if (mom.Pregnant) return;
            mom.Pregnant = true;
            mom.PregHours = 0f;
            AddBond(a, b, 0.1f);
            Log($"{mom.Label} is expecting a baby!");
        }

        public void Birth(ExpGloub mom)
        {
            var baby = SpawnGloub(FreeSpot(mom.transform.position, 0.8f, 1.6f), _rng.NextDouble() < 0.5 ? Sex.Femme : Sex.Homme, 0f, false);
            baby.Hue = Mathf.Repeat(mom.Hue + (float)(_rng.NextDouble() - 0.5) * 0.15f, 1f);
            foreach (var t in mom.Known) baby.Known.Add(t);
            AddBond(mom, baby, 0.5f);
            Log($"{baby.Label} was born!");
        }

        public void SpreadDisease(ExpGloub g, float h)
        {
            foreach (var o in Gloubs)
            {
                if (o == null || o == g || !o.Alive || o.Sick) continue;
                if (Vector3.Distance(o.transform.position, g.transform.position) < 2.5f && _rng.NextDouble() < 0.12f * h)
                {
                    o.Sick = true; o.SickHours = 0f;
                    Log($"{o.Label} caught the disease from {g.Label}");
                }
            }
        }

        public bool EnterShelter(ExpGloub g, ExpShelter s)
        {
            if (s == null || !s.Built) return false;
            if (g.InShelter) return true;
            if (s.Inside.Count >= s.Capacity) return false;
            s.Inside.Add(g);
            g.InShelter = true;
            g.CurrentShelter = s;
            g.Mover.StopMoving();
            g.SetVisible(false);
            return true;
        }

        public void LeaveShelter(ExpGloub g)
        {
            if (!g.InShelter) return;
            var s = g.CurrentShelter;
            if (s != null) { s.Inside.Remove(g); g.transform.position = s.Approach(g.transform.position); }
            g.InShelter = false;
            g.CurrentShelter = null;
            g.SetVisible(true);
        }

        public ExpShelter ShelterSite(ExpGloub g)
        {
            foreach (var t in Things) if (t is ExpShelter s && !s.Built) return s;
            var site = BuildShelter(FreeSpot(g.transform.position, 3f, 6f), "");
            site.BuildProgress = 0f;
            site.AddProgress(0.02f);
            return site;
        }

        public void PlantBush(ExpGloub g, Vector3 p)
        {
            int bushes = 0;
            foreach (var t in Things) if (t is ExpFood f && !f.Medicinal) bushes++;
            if (bushes >= 25) return;
            Vector3 spot = FreeSpot(p, 0f, 2f);
            for (int i = 0; i < 12; i++)
            {
                bool near = false;
                foreach (var t in Things) if ((t is ExpWater || t is ExpShelter || t is ExpFire) && t.EdgeDistance(spot) < 3.5f) { near = true; break; }
                if (!near) break;
                spot = FreeSpot(p, 2f, 7f);
            }
            var b = BuildFood(ElementType.BerryBush, spot, "");
            b.Stock = 0; b.Refresh();
            g.Known.Add(b);
            Log($"{g.Label} planted a berry bush");
        }

        Vector3? RandomAliveGloubPos()
        {
            var alive = Gloubs.FindAll(x => x != null && x.Alive && !x.InShelter);
            if (alive.Count == 0) return null;
            return alive[_rng.Next(alive.Count)].transform.position;
        }

        public void Strike(Vector3 p, float radius, DeathCause cause)
        {
            _weather.Flash(p, cause == DeathCause.Meteor);
            foreach (var g in Gloubs)
            {
                if (g == null || !g.Alive || g.InShelter) continue;
                var d = g.transform.position - p; d.y = 0f;
                if (d.magnitude < radius) g.Die(cause);
            }
            if (cause == DeathCause.Meteor)
            {
                var crater = Prim(PrimitiveType.Cylinder, "Crater", p + Vector3.up * 0.01f, new Vector3(radius * 2.2f, 0.02f, radius * 2.2f), Mat("crater", new Color(0.25f, 0.23f, 0.22f)));
                crater.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ================= events =================

        public void Log(string s)
        {
            string line = $"Day {Day} {Clock} - {s}";
            EventLog.Add(line);
            if (EventLog.Count > 60) EventLog.RemoveAt(0);
            Debug.Log("[EXP] " + line);
        }

        public void OnStateChanged(ExpGloub g, ExpState old, ExpState now)
        {
            Debug.Log($"EXP_STATE gloub={g.Number} state={ExpText.State(now)} from={ExpText.State(old)} simHours={Hours - ExpTune.StartHour:F2} day={Day} clock={Clock} alive={g.AliveHours:F2}h sat={g.Satiety:F2} hyd={g.Hydration:F2} en={g.Energy:F2} stress={g.Stress:F2} hp={g.Health:F2} act=\"{g.Activity}\"");
            StateChanged?.Invoke(g, old, now);
        }

        public void OnDeath(ExpGloub g)
        {
            SessionDeaths++;
            Log($"{g.Label} died. Cause: {ExpText.Cause(g.Cause)}. Survived {ExpText.Duration(g.AliveHours)}");
            Debug.Log($"EXP_DEATH gloub={g.Number} cause={ExpText.Cause(g.Cause)} survivedHours={g.AliveHours:F2} day={Day} clock={Clock} age={g.AgeDays:F1} knowsWater={g.KnowsWater} knowsFood={g.KnowsFood} act=\"{g.Activity}\" lastFail={g.Agent.LastFail}");
            var tomb = BuildTomb(g);
            Tombs.Add((g, tomb));
            if (Config.pauseOnDeath) Paused = true;
            else if (Config.slowMotionOnDeath && Speed > 1f) Speed = 1f;
            Died?.Invoke(g);
        }

        // ================= adding elements =================

        /// <summary>Add an element now (from the in-game menu). Saves it to experiment.json when asked.</summary>
        public void AddElement(ElementType t, string by, bool save)
        {
            by = (by ?? "").Trim();
            if (by.Length > 0 && !by.StartsWith("@")) by = "@" + by;
            var focus = ExpHUD.Instance != null ? ExpHUD.Instance.Focus : null;
            var center = focus != null ? focus.transform.position : (RandomAliveGloubPos() ?? Vector3.zero);
            var pos = DefaultSpot(t, center);
            Spawn(t, by, pos, true, Day);
            if (save && t != ElementType.NewGloub)
            {
                Config.elements.Add(new ExpElementEntry { type = ExpText.Key(t), by = by, day = Config.episode > 0 ? Config.episode : Day, x = Mathf.Round(pos.x * 10f) / 10f, z = Mathf.Round(pos.z * 10f) / 10f });
                SaveConfig();
            }
        }

        Vector3 DefaultSpot(ElementType t, Vector3 center)
        {
            switch (t)
            {
                case ElementType.MaleGloub: case ElementType.FemaleGloub: case ElementType.NewGloub:
                    return FreeSpot(Tombs.Count > 0 && Population == 0 ? Tombs[Tombs.Count - 1].tomb.position : center, 2f, 4f);
                case ElementType.Predator: return FreeSpot(center, 22f, 30f);
                case ElementType.Campfire: case ElementType.StoneTools: case ElementType.Seeds: return FreeSpot(center, 3f, 6f);
                case ElementType.River: return center;
                default: return FreeSpot(center, 7f, 17f);
            }
        }

        public void Spawn(ElementType t, string by, Vector3? at, bool drop, int day)
        {
            var center = RandomAliveGloubPos() ?? Vector3.zero;
            Vector3 pos = at ?? FreeSpot(center, 8f, 18f);
            GameObject go = null;
            switch (t)
            {
                case ElementType.BerryBush: case ElementType.FruitTree: case ElementType.MedicinalHerb:
                    go = BuildFood(t, pos, by).gameObject; break;
                case ElementType.Pond: go = BuildPond(pos, by).gameObject; break;
                case ElementType.River: go = BuildRiver(pos, by).gameObject; drop = false; break;
                case ElementType.Shelter: go = BuildShelter(pos, by).gameObject; break;
                case ElementType.Campfire: go = BuildFire(pos, by).gameObject; break;
                case ElementType.StoneTools: HasTools = true; go = BuildProp(t, pos, by); break;
                case ElementType.Seeds: HasSeeds = true; go = BuildProp(t, pos, by); break;
                case ElementType.MaleGloub: SpawnGloub(pos, Sex.Homme, 4f, drop); drop = false; break;
                case ElementType.FemaleGloub: SpawnGloub(pos, Sex.Femme, 4f, drop); drop = false; break;
                case ElementType.NewGloub: SpawnGloub(pos, _rng.NextDouble() < 0.5 ? Sex.Homme : Sex.Femme, 4f, drop); drop = false; break;
                case ElementType.Predator: go = BuildPredator(pos, by); break;
                case ElementType.Disease:
                {
                    var alive = Gloubs.FindAll(x => x != null && x.Alive && !x.Sick);
                    if (alive.Count > 0) { var v = alive[_rng.Next(alive.Count)]; v.Sick = true; v.SickHours = 0f; Log($"{v.Label} caught a disease"); }
                    break;
                }
                case ElementType.Rain: RainLeft = 18f; break;
                case ElementType.Heatwave: HeatLeft = 36f; break;
                case ElementType.ColdSnap: ColdLeft = 36f; break;
                case ElementType.LightningStorm: StormLeft = 10f; _nextStrike = 0.5f; break;
                case ElementType.Meteor: _weather.LaunchMeteor(FreeSpot(center, 0f, 5f)); break;
            }
            if (go != null && drop) go.AddComponent<DropIn>();
            string what = ExpText.Element(t);
            Added.Add((what, by, day));
            Log($"NEW: {what}" + (string.IsNullOrEmpty(by) ? "" : " (added by " + by + ")"));
            ElementAdded?.Invoke(what, by);
        }

        public ExpGloub SpawnGloub(Vector3 pos, Sex sex, float ageDays, bool drop)
        {
            pos = ClampToWorld(pos);
            var go = Instantiate(GloubPrefab, pos, Quaternion.Euler(0f, 180f + (float)(_rng.NextDouble() - 0.5) * 60f, 0f));
            var g = go.AddComponent<ExpGloub>();
            g.Hue = sex == Sex.Femme ? 0.9f + (float)_rng.NextDouble() * 0.06f : 0.28f + (float)_rng.NextDouble() * 0.06f;
            int n = NextNumber++;
            g.Setup(this, n, sex, ageDays, new System.Random(Config.seed * 7919 + n * 104729));
            if (drop) go.AddComponent<DropIn>().Height = 18f;
            Gloubs.Add(g);
            if (n > 1 || ageDays > 0f) Log($"{g.Label} ({(sex == Sex.Femme ? "female" : "male")}) " + (ageDays > 0f ? "dropped in" : "joined"));
            return g;
        }

        // ================= builders (primitives + project materials) =================

        GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            if (parent != null) { go.transform.SetParent(parent, false); go.transform.localPosition = pos; }
            else go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        T Root<T>(string name, Vector3 pos, ElementType t, string by, float obstacle) where T : ExpThing
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, (float)_rng.NextDouble() * 360f, 0f);
            var c = go.AddComponent<T>();
            c.Type = t; c.AddedBy = by; c.ObstacleRadius = obstacle;
            Things.Add(c);
            return c;
        }

        ExpFood BuildFood(ElementType t, Vector3 pos, string by)
        {
            var f = Root<ExpFood>(ExpText.Element(t), pos, t, by, t == ElementType.FruitTree ? 0.5f : t == ElementType.MedicinalHerb ? 0f : 0.7f);
            var tr = f.transform;
            if (t == ElementType.BerryBush)
            {
                Prim(PrimitiveType.Sphere, "Bush", new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 1.15f, 1.6f), Mat("leaf", new Color(0.3f, 0.6f, 0.28f)), tr);
                Prim(PrimitiveType.Sphere, "Bush2", new Vector3(0.45f, 0.45f, 0.2f), new Vector3(1f, 0.85f, 1f), Mat("leaf2", new Color(0.26f, 0.54f, 0.25f)), tr);
                f.MaxStock = 6; f.RegrowHours = 5f; f.Nutrition = 0.28f; f.Water = 0.04f;
                for (int i = 0; i < f.MaxStock; i++)
                {
                    float a = i * 60f + 15f;
                    var d = Flat(a);
                    var b = Prim(PrimitiveType.Sphere, "Berry" + i, d * 0.78f + new Vector3(0f, 0.45f + (i % 3) * 0.22f, 0f), Vector3.one * 0.22f, Mat("berry", new Color(0.85f, 0.12f, 0.25f)), tr);
                    f.Fruits.Add(b);
                }
            }
            else if (t == ElementType.FruitTree)
            {
                Prim(PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.3f, 0f), new Vector3(0.45f, 1.3f, 0.45f), Mat("trunk", new Color(0.45f, 0.3f, 0.2f)), tr);
                Prim(PrimitiveType.Sphere, "Crown", new Vector3(0f, 3.3f, 0f), new Vector3(3.2f, 2.6f, 3.2f), Mat("crown", new Color(0.28f, 0.55f, 0.27f)), tr);
                f.MaxStock = 10; f.RegrowHours = 3.5f; f.Nutrition = 0.35f; f.Water = 0.08f;
                for (int i = 0; i < f.MaxStock; i++)
                {
                    var d = Flat(i * 36f);
                    var b = Prim(PrimitiveType.Sphere, "Fruit" + i, d * 1.45f + new Vector3(0f, 2.6f + (i % 3) * 0.45f, 0f), Vector3.one * 0.32f, Mat("fruit", new Color(1f, 0.55f, 0.12f)), tr);
                    f.Fruits.Add(b);
                }
            }
            else
            {
                f.Medicinal = true;
                for (int i = 0; i < 5; i++)
                    Prim(PrimitiveType.Capsule, "Leaf" + i, Flat(i * 72f) * 0.18f + new Vector3(0f, 0.25f, 0f), new Vector3(0.12f, 0.28f, 0.12f), Mat("herb", new Color(0.45f, 0.75f, 0.35f)), tr);
                f.MaxStock = 4; f.RegrowHours = 8f; f.Nutrition = 0.1f;
                for (int i = 0; i < f.MaxStock; i++)
                    f.Fruits.Add(Prim(PrimitiveType.Sphere, "Flower" + i, Flat(i * 90f + 45f) * 0.22f + new Vector3(0f, 0.55f, 0f), Vector3.one * 0.14f, Mat("herbfl", new Color(0.65f, 0.3f, 0.95f)), tr));
            }
            f.Stock = f.MaxStock;
            f.Refresh();
            return f;
        }

        ExpWater BuildPond(Vector3 pos, string by)
        {
            var w = Root<ExpWater>("Pond", pos, ElementType.Pond, by, 2.6f);
            Prim(PrimitiveType.Cylinder, "Water", new Vector3(0f, 0.03f, 0f), new Vector3(5.4f, 0.03f, 4.6f), Mat("water", new Color(0.28f, 0.55f, 0.85f)), w.transform)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Prim(PrimitiveType.Cylinder, "Shore", new Vector3(0f, 0.015f, 0f), new Vector3(6.2f, 0.015f, 5.4f), Mat("shore", new Color(0.55f, 0.5f, 0.42f)), w.transform)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Sphere, "Rock" + i, Flat(i * 60f + 20f) * 2.85f + new Vector3(0f, 0.08f, 0f), new Vector3(0.45f, 0.25f, 0.4f), Mat("rock", new Color(0.5f, 0.5f, 0.52f)), w.transform);
            return w;
        }

        ExpWater BuildRiver(Vector3 near, string by)
        {
            // a straight river crossing the world, passing 10-16 m from the Gloubs
            float ang = (float)_rng.NextDouble() * 180f;
            var dir = Flat(ang);
            var normal = Vector3.Cross(Vector3.up, dir);
            var mid = near + normal * (10f + (float)_rng.NextDouble() * 6f);
            var w = Root<ExpWater>("River", mid, ElementType.River, by, 0f);
            w.transform.rotation = Quaternion.LookRotation(dir);
            w.IsRiver = true;
            w.HalfWidth = 1.6f;
            w.A = mid - dir * 120f; w.B = mid + dir * 120f;
            Prim(PrimitiveType.Cube, "Water", new Vector3(0f, 0.02f, 0f), new Vector3(3.2f, 0.03f, 240f), Mat("water", new Color(0.28f, 0.55f, 0.85f)), w.transform)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Prim(PrimitiveType.Cube, "Banks", new Vector3(0f, 0.01f, 0f), new Vector3(4.4f, 0.015f, 240f), Mat("shore", new Color(0.55f, 0.5f, 0.42f)), w.transform)
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            w.ObstacleRadius = 0.01f; // handled by the river PushOut
            return w;
        }

        ExpShelter BuildShelter(Vector3 pos, string by)
        {
            var s = Root<ExpShelter>("Shelter", pos, ElementType.Shelter, by, 1.7f);
            var vis = new GameObject("Visual").transform;
            vis.SetParent(s.transform, false);
            s.Visual = vis;
            var wall = Mat("wall", new Color(0.78f, 0.62f, 0.42f));
            Prim(PrimitiveType.Cube, "Walls", new Vector3(0f, 0.8f, 0f), new Vector3(2.6f, 1.6f, 2.6f), wall, vis);
            var roof = Prim(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.9f, 0f), new Vector3(2.3f, 2.3f, 3f), Mat("roof", new Color(0.72f, 0.3f, 0.22f)), vis);
            roof.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            roof.transform.localScale = new Vector3(2.15f, 2.15f, 3.0f);
            Prim(PrimitiveType.Cube, "Door", new Vector3(0f, 0.55f, -1.31f), new Vector3(0.8f, 1.1f, 0.05f), Mat("door", new Color(0.35f, 0.22f, 0.14f)), vis);
            return s;
        }

        ExpFire BuildFire(Vector3 pos, string by)
        {
            var f = Root<ExpFire>("Campfire", pos, ElementType.Campfire, by, 0.5f);
            for (int i = 0; i < 7; i++)
                Prim(PrimitiveType.Sphere, "Stone" + i, Flat(i * 51f) * 0.55f + new Vector3(0f, 0.08f, 0f), new Vector3(0.28f, 0.18f, 0.28f), Mat("rock", new Color(0.5f, 0.5f, 0.52f)), f.transform);
            for (int i = 0; i < 3; i++)
            {
                var log = Prim(PrimitiveType.Cylinder, "Log" + i, new Vector3(0f, 0.12f, 0f), new Vector3(0.14f, 0.45f, 0.14f), Mat("trunk", new Color(0.45f, 0.3f, 0.2f)), f.transform);
                log.transform.localRotation = Quaternion.Euler(80f, i * 60f, 0f);
            }
            var flame = Prim(PrimitiveType.Sphere, "Flame", new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.85f, 0.55f), Mat("flame", new Color(1f, 0.6f, 0.15f), true), f.transform);
            flame.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lg = new GameObject("Glow").AddComponent<Light>();
            lg.transform.SetParent(f.transform, false);
            lg.transform.localPosition = new Vector3(0f, 1f, 0f);
            lg.type = LightType.Point; lg.range = 7f; lg.color = new Color(1f, 0.6f, 0.25f); lg.intensity = 2.2f;
            f.Glow = lg;
            return f;
        }

        GameObject BuildProp(ElementType t, Vector3 pos, string by)
        {
            var p = Root<ExpThing>(ExpText.Element(t), pos, t, by, 0f);
            if (t == ElementType.StoneTools)
            {
                var handle = Prim(PrimitiveType.Cylinder, "Handle", new Vector3(0f, 0.06f, 0f), new Vector3(0.08f, 0.4f, 0.08f), Mat("trunk", new Color(0.45f, 0.3f, 0.2f)), p.transform);
                handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prim(PrimitiveType.Cube, "Head", new Vector3(0f, 0.1f, 0.35f), new Vector3(0.3f, 0.18f, 0.14f), Mat("rock", new Color(0.5f, 0.5f, 0.52f)), p.transform);
            }
            else
            {
                Prim(PrimitiveType.Sphere, "Sack", new Vector3(0f, 0.22f, 0f), new Vector3(0.45f, 0.45f, 0.45f), Mat("sack", new Color(0.8f, 0.7f, 0.5f)), p.transform);
                Prim(PrimitiveType.Cylinder, "Neck", new Vector3(0f, 0.48f, 0f), new Vector3(0.15f, 0.08f, 0.15f), Mat("sack", new Color(0.8f, 0.7f, 0.5f)), p.transform);
            }
            return p.gameObject;
        }

        GameObject BuildPredator(Vector3 pos, string by)
        {
            var go = new GameObject("Predator");
            go.transform.position = pos;
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            body.localPosition = new Vector3(0f, 0.55f, 0f);
            var dark = Mat("pred", new Color(0.32f, 0.08f, 0.12f));
            Prim(PrimitiveType.Sphere, "Torso", Vector3.zero, new Vector3(1.1f, 0.9f, 1.6f), dark, body);
            Prim(PrimitiveType.Sphere, "Head", new Vector3(0f, 0.25f, 0.85f), new Vector3(0.8f, 0.7f, 0.8f), dark, body);
            var white = Mat("teeth", Color.white);
            for (int i = 0; i < 4; i++)
            {
                var tooth = Prim(PrimitiveType.Cube, "Tooth" + i, new Vector3(-0.21f + i * 0.14f, 0.05f, 1.22f), new Vector3(0.08f, 0.16f, 0.06f), white, body);
                tooth.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            var eye = Mat("predeye", new Color(1f, 0.85f, 0.1f), true);
            Prim(PrimitiveType.Sphere, "EyeL", new Vector3(-0.2f, 0.45f, 1.15f), Vector3.one * 0.16f, eye, body);
            Prim(PrimitiveType.Sphere, "EyeR", new Vector3(0.2f, 0.45f, 1.15f), Vector3.one * 0.16f, eye, body);
            for (int i = 0; i < 5; i++)
            {
                var spike = Prim(PrimitiveType.Cube, "Spike" + i, new Vector3(0f, 0.45f, 0.5f - i * 0.25f), new Vector3(0.12f, 0.3f, 0.12f), Mat("predsp", new Color(0.15f, 0.03f, 0.05f)), body);
                spike.transform.localRotation = Quaternion.Euler(30f, 0f, 45f);
            }
            var p = go.AddComponent<ExpPredator>();
            p.AddedBy = by;
            Predators.Add(p);
            return go;
        }

        Transform BuildTomb(ExpGloub g)
        {
            var d = g.transform.right; d.y = 0f;
            var pos = FreeSpot(g.transform.position + d.normalized * 1.3f, 0f, 0.4f);
            var root = new GameObject("Tomb_" + g.Number).transform;
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, 180f, 0f);
            Prim(PrimitiveType.Sphere, "Mound", new Vector3(0f, 0.02f, 0.5f), new Vector3(0.9f, 0.2f, 1.5f), Mat("dirt", new Color(0.42f, 0.33f, 0.25f)), root);
            Prim(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.45f, 0f), new Vector3(0.75f, 0.9f, 0.16f), Mat("tomb", new Color(0.55f, 0.55f, 0.58f)), root);
            Prim(PrimitiveType.Cylinder, "Top", new Vector3(0f, 0.9f, 0f), new Vector3(0.75f, 0.08f, 0.75f), Mat("tomb", new Color(0.55f, 0.55f, 0.58f)), root)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prim(PrimitiveType.Cube, "CrossV", new Vector3(0f, 0.55f, -0.09f), new Vector3(0.08f, 0.4f, 0.02f), Mat("cross", new Color(0.3f, 0.3f, 0.32f)), root);
            Prim(PrimitiveType.Cube, "CrossH", new Vector3(0f, 0.62f, -0.09f), new Vector3(0.26f, 0.07f, 0.02f), Mat("cross", new Color(0.3f, 0.3f, 0.32f)), root);
            root.gameObject.AddComponent<DropIn>().Height = 10f;
            return root;
        }
    }
}
