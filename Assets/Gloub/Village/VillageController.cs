using System.Collections.Generic;
using Gloub.AI;
using Gloub.Life;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Gloub.Village
{
    /// <summary>
    /// Scene hub: collects places, bakes the NavMesh, owns the clock and the Society,
    /// spawns Gloubs (founders, babies, newcomers) and tombstones, drives day/night lighting.
    /// </summary>
    public sealed class VillageController : MonoBehaviour
    {
        public static VillageController Instance { get; private set; }

        public int Seed = 20261122;
        public GameObject GloubPrefab;
        public GameObject TombTemplate;
        public Material UnlitTemplate;
        public Material FlowerMaterial;
        public float VillageRadius = 33f;
        public Light Sun;
        public Light FireLight;
        public Renderer Ground;

        public bool Ready { get; private set; }
        public SimClock Clock { get; } = new SimClock();
        public Society Society { get; private set; }

        public readonly List<WaterSource> Wells = new List<WaterSource>();
        public readonly List<FruitBush> Bushes = new List<FruitBush>();
        public readonly List<HomeBed> Homes = new List<HomeBed>();
        public readonly List<Workplace> Places = new List<Workplace>();
        public readonly List<GloubVillager> Villagers = new List<GloubVillager>();
        readonly Dictionary<int, GloubVillager> _byId = new Dictionary<int, GloubVillager>();
        readonly Dictionary<PlaceType, List<Workplace>> _byType = new Dictionary<PlaceType, List<Workplace>>();
        readonly Dictionary<GloubVillager, Material> _bodyMats = new Dictionary<GloubVillager, Material>();
        Material _bodyBase;
        int _tombCount;
        System.Random _rng;
        Color _groundBase;

        public Vector3 PlazaPos => Vector3.zero;

        void Awake()
        {
            Instance = this;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-seed" && int.TryParse(args[i + 1], out var sd)) Seed = sd;
            Random.InitState(Seed);
            _rng = new System.Random(Seed ^ 0x5bd1);
        }

        void Start()
        {
            Collect();
            BakeNavMesh();
            Society = new Society(this, Seed);
            if (Ground != null) _groundBase = Ground.sharedMaterial.HasProperty("_BaseColor") ? Ground.sharedMaterial.GetColor("_BaseColor") : Ground.sharedMaterial.color;
            Society.Found(Seed);
            Ready = true;
            Society.Election();
        }

        void Update()
        {
            if (!Ready) return;
            Clock.Advance(Time.deltaTime * Tune.HoursPerSecond);
            Society.Tick();
            DayNight();
        }

        // ---------------- setup

        void Collect()
        {
            Wells.Clear(); Bushes.Clear(); Homes.Clear(); Places.Clear();
            Wells.AddRange(FindObjectsByType<WaterSource>(FindObjectsSortMode.None));
            Bushes.AddRange(FindObjectsByType<FruitBush>(FindObjectsSortMode.None));
            Homes.AddRange(FindObjectsByType<HomeBed>(FindObjectsSortMode.None));
            Homes.Sort((a, b) => a.Index.CompareTo(b.Index));
            Places.AddRange(FindObjectsByType<Workplace>(FindObjectsSortMode.None));
            foreach (var p in Places)
            {
                if (!_byType.TryGetValue(p.Type, out var l)) _byType[p.Type] = l = new List<Workplace>();
                l.Add(p);
            }
            foreach (var h in Homes) h.ApplyVisual();
        }

        void BakeNavMesh()
        {
            var surfaces = FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
            foreach (var s in surfaces) s.BuildNavMesh();
        }

        // ---------------- spawning

        public GloubVillager Find(int id) => id >= 0 && _byId.TryGetValue(id, out var v) && v != null && v.Alive ? v : null;

        string UniqueFirstName(Sex s, System.Random r)
        {
            var pool = s == Sex.Femme ? FR.FemaleNames : FR.MaleNames;
            for (int k = 0; k < 40; k++)
            {
                var n = pool[r.Next(pool.Length)];
                bool used = false;
                foreach (var v in Villagers) if (v.FirstName == n) { used = true; break; }
                if (!used) return n;
            }
            return pool[r.Next(pool.Length)] + " " + (2 + r.Next(3)).ToString();
        }

        public GloubVillager SpawnGloub(Vector3 pos, string last, Traits traits, float age, Sex sex, float hue, float size, int mom, int dad)
        {
            var r = _rng;
            if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas)) pos = hit.position;
            var go = GloubPrefab != null ? Instantiate(GloubPrefab, pos, Quaternion.Euler(0f, (float)r.NextDouble() * 360f, 0f)) : new GameObject("Gloub");
            go.transform.SetParent(transform, true);
            var v = go.GetComponent<GloubVillager>();
            if (v == null) v = go.AddComponent<GloubVillager>();
            int id = Society.NextId++;
            v.FirstName = UniqueFirstName(sex, r);
            v.LastName = last;
            v.Sex = sex;
            double o = r.NextDouble();
            v.Orient = o < 0.86 ? Orientation.Hetero : o < 0.93 ? Orientation.Homo : Orientation.Bi;
            v.Age = age;
            v.Traits = traits;
            v.Hue = hue;
            v.SizeGene = size;
            v.MotherId = mom;
            v.FatherId = dad;
            v.Needs = new LifeNeeds();
            for (int i = 0; i < v.Needs.V.Length; i++) v.Needs.V[i] = 0.72f + (float)r.NextDouble() * 0.28f;
            v.Mind = new Mind();
            _byId[id] = v;
            Villagers.Add(v);
            v.Id = id;
            Society.Register(v);
            v.Setup(this, id, new System.Random(Seed * 31 + id * 7919));
            var loco = go.GetComponent<GloubLocomotion>();
            if (loco == null) loco = go.AddComponent<GloubLocomotion>();
            loco.Setup(go.transform.Find("AnimRoot"), v.Mover, v);
            var ui = go.GetComponent<GloubEmotes>();
            if (ui == null) ui = go.AddComponent<GloubEmotes>();
            ui.Setup(v, UnlitTemplate);
            AddFlower(v);
            Appearance(v);
            return v;
        }

        public GloubVillager SpawnNewcomer()
        {
            var r = _rng;
            var sex = r.NextDouble() < 0.5 ? Sex.Femme : Sex.Homme;
            var pos = EdgePoint(new Vector3((float)r.NextDouble() - 0.5f, 0f, (float)r.NextDouble() - 0.5f) * 10f);
            var g = SpawnGloub(pos * 0.95f, FR.FamilyNames[r.Next(FR.FamilyNames.Length)], Traits.Random(r), 18f + (float)r.NextDouble() * 17f, sex,
                (float)r.NextDouble(), 0.92f + (float)r.NextDouble() * 0.16f, -1, -1);
            g.Money = 12f + (float)r.NextDouble() * 20f;
            for (int i = 0; i < g.Skills.Length; i++) g.Skills[i] = (float)r.NextDouble() * 2.5f;
            g.Education = 3f + (float)r.NextDouble() * 5f;
            return g;
        }

        void AddFlower(GloubVillager v)
        {
            if (v.Sex != Sex.Femme || FlowerMaterial == null) return;
            var leaf = FindDeep(v.transform, "Leaf");
            var parent = leaf != null ? leaf.parent : v.transform;
            var flower = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flower.name = "Flower";
            Destroy(flower.GetComponent<Collider>());
            flower.transform.SetParent(parent, false);
            flower.transform.localPosition = leaf != null ? leaf.localPosition + new Vector3(-0.09f, 0.02f, 0f) : new Vector3(0f, 1.6f, 0f);
            flower.transform.localScale = Vector3.one * 0.13f;
            flower.GetComponent<MeshRenderer>().sharedMaterial = FlowerMaterial;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = FindDeep(c, n); if (f != null) return f; }
            return null;
        }

        static readonly string[] BodyParts =
        {
            "AnimRoot/Body", "AnimRoot/ArmL", "AnimRoot/ArmR", "AnimRoot/HandL", "AnimRoot/HandR",
            "AnimRoot/ShoulderL", "AnimRoot/ShoulderR", "LeftFoot", "RightFoot"
        };

        /// <summary>Body colour from genes (hue), greyer with age, grey when dead.</summary>
        public void Appearance(GloubVillager v)
        {
            if (v == null) return;
            if (!_bodyMats.TryGetValue(v, out var mat) || mat == null)
            {
                Material src = null;
                foreach (var p in BodyParts) { var t = v.transform.Find(p); if (t != null) { var mr = t.GetComponent<MeshRenderer>(); if (mr != null) { src = mr.sharedMaterial; break; } } }
                if (src == null) return;
                if (_bodyBase == null) _bodyBase = src;
                mat = new Material(_bodyBase);
                _bodyMats[v] = mat;
                foreach (var p in BodyParts) { var t = v.transform.Find(p); if (t != null) { var mr = t.GetComponent<MeshRenderer>(); if (mr != null) mr.sharedMaterial = mat; } }
            }
            var baseC = _bodyBase.HasProperty("_BaseColor") ? _bodyBase.GetColor("_BaseColor") : _bodyBase.color;
            Color.RGBToHSV(baseC, out _, out float s, out float val);
            float sat = Mathf.Clamp01(s * 1.25f + 0.08f);
            if (v.Stage == LifeStage.Ancien) sat *= 0.45f;
            if (!v.Alive) { sat = 0.05f; val *= 0.7f; }
            var c = Color.HSVToRGB(v.Hue, sat, Mathf.Clamp01(val));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            mat.color = c;
        }

        public Transform SpawnTomb(GloubVillager v)
        {
            var cem = Place(PlaceType.Cimetiere, Vector3.zero);
            if (TombTemplate == null || cem == null) return null;
            int i = _tombCount++;
            int col = i % 6, row = (i / 6) % 6;
            var pos = cem.transform.position + cem.transform.rotation * new Vector3(-3.75f + col * 1.5f, 0f, -3.2f + row * 1.6f);
            var t = Instantiate(TombTemplate, pos, cem.transform.rotation, cem.transform);
            t.SetActive(true);
            t.name = "Tombe_" + v.FirstName;
            var tm = t.GetComponentInChildren<TextMesh>();
            var rec = Society.Rec(v.Id);
            if (tm != null) tm.text = $"{v.FirstName}\n{(rec != null ? Mathf.FloorToInt(rec.BornDay) : 0)}-{Clock.Day}";
            return t.transform;
        }

        // ---------------- queries

        public List<Workplace> PlacesOf(PlaceType t) => _byType.TryGetValue(t, out var l) ? l : new List<Workplace>();

        public Workplace Place(PlaceType t, Vector3 from)
        {
            if (!_byType.TryGetValue(t, out var l) || l.Count == 0) return null;
            Workplace best = null; float bd = float.MaxValue;
            for (int i = 0; i < l.Count; i++)
            {
                float d = Horiz(from, l[i].transform.position);
                if (d < bd) { bd = d; best = l[i]; }
            }
            return best;
        }

        public Vector3 PlacePos(PlaceType t, Vector3 from) { var p = Place(t, from); return p != null ? p.ApproachPoint : from + Vector3.forward * 30f; }
        public Vector3? PlacePt(PlaceType t, Vector3 from, System.Random r) { var p = Place(t, from); return p != null ? p.RandomPoint(r) : (Vector3?)null; }

        public WaterSource NearestWater(Vector3 from)
        {
            WaterSource best = null; float bd = float.MaxValue;
            foreach (var w in Wells) { if (w == null) continue; float d = Horiz(from, w.ApproachPoint); if (d < bd) { bd = d; best = w; } }
            return best;
        }

        public FruitBush NearestStockedBush(Vector3 from)
        {
            FruitBush best = null; float bd = float.MaxValue;
            foreach (var b in Bushes) { if (b == null || !b.HasFruit) continue; float d = Horiz(from, b.ApproachPoint); if (d < bd) { bd = d; best = b; } }
            return best;
        }

        public FruitBush BushNear(Vector3 pos, float radius)
        {
            FruitBush best = null; float bd = radius;
            foreach (var b in Bushes) { if (b == null) continue; float d = Horiz(pos, b.ApproachPoint); if (d < bd) { bd = d; best = b; } }
            return best;
        }

        public bool AnyFruitAvailable()
        {
            foreach (var b in Bushes) if (b != null && b.HasFruit) return true;
            return false;
        }

        public Vector3 PlazaPoint(System.Random r, float rMin, float rMax)
        {
            float a = (float)r.NextDouble() * Mathf.PI * 2f;
            float d = Mathf.Lerp(rMin, rMax, (float)r.NextDouble());
            return Snap(PlazaPos + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d));
        }

        public Vector3 RandomWanderPoint(Vector3 from, float radiusScale)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float rad = Mathf.Lerp(3f, 9f, (float)_rng.NextDouble()) * radiusScale;
                var p = new Vector3(from.x + Mathf.Cos(a) * rad, 0f, from.z + Mathf.Sin(a) * rad);
                if (p.magnitude > VillageRadius + 2f) continue;
                if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) return hit.position;
            }
            return from;
        }

        public Vector3 RandomVillagePoint(System.Random r)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Lerp(4f, VillageRadius - 2f, (float)r.NextDouble());
                var p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) return hit.position;
            }
            return PlazaPos;
        }

        public Vector3 QuietSpot(GloubVillager v)
        {
            var best = v.Pos; float bs = float.NegativeInfinity;
            for (int k = 0; k < 5; k++)
            {
                var p = RandomWanderPoint(v.Pos, 1.4f);
                float nearest = 99f;
                foreach (var o in Villagers) if (o != v && !o.Inside) nearest = Mathf.Min(nearest, Horiz(p, o.Pos));
                if (nearest > bs) { bs = nearest; best = p; }
            }
            return best;
        }

        public Vector3 EdgePoint(Vector3 from)
        {
            var dir = from; dir.y = 0f;
            if (dir.sqrMagnitude < 1f) dir = new Vector3((float)_rng.NextDouble() - 0.5f, 0f, (float)_rng.NextDouble() - 0.5f);
            var p = dir.normalized * (VillageRadius + 4f);
            if (NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas)) return hit.position;
            return p;
        }

        public Vector3 FoundingSpawnPoint(System.Random r) => PlazaPoint(r, 4f, 9f);

        Vector3 Snap(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas) ? hit.position : p;

        static float Horiz(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        // ---------------- day / night + seasons

        bool _wasNight;
        float _nextLightUpdate;

        void DayNight()
        {
            if (Time.unscaledTime < _nextLightUpdate) return;
            _nextLightUpdate = Time.unscaledTime + 0.05f;
            float hr = Clock.Hour;
            float sunAngle = (hr - 6f) / 12f * 180f;              // 0 at 6h, 180 at 18h
            float day = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp(sunAngle, -20f, 200f) * Mathf.Deg2Rad) * 1.6f + 0.15f);
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(12f, 62f, Mathf.Sin(Mathf.Clamp01(sunAngle / 180f) * Mathf.PI)), -40f + sunAngle * 0.6f, 0f);
                Sun.intensity = Mathf.Lerp(0.08f, 1.15f, day);
                var dawn = new Color(1f, 0.62f, 0.4f);
                Sun.color = Color.Lerp(dawn, new Color(1f, 0.96f, 0.88f), Mathf.Clamp01(day * 1.4f - 0.2f));
            }
            var cam = Camera.main;
            var skyDay = Clock.Season == 3 ? new Color(0.75f, 0.82f, 0.88f) : new Color(0.62f, 0.80f, 0.93f);
            var skyNight = new Color(0.06f, 0.08f, 0.17f);
            if (cam != null) cam.backgroundColor = Color.Lerp(skyNight, skyDay, day);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.16f, 0.18f, 0.32f), new Color(0.82f, 0.88f, 0.95f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.12f, 0.13f, 0.22f), new Color(0.58f, 0.60f, 0.52f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.08f, 0.08f, 0.12f), new Color(0.36f, 0.33f, 0.28f), day);
            if (FireLight != null) FireLight.intensity = Mathf.Lerp(3.2f, 1.0f, day);
            bool night = day < 0.35f;
            if (night != _wasNight || Time.frameCount % 60 == 0)
            {
                _wasNight = night;
                foreach (var h in Homes) h.SetNight(night);
            }
            if (Ground != null)
            {
                var seasonTint = Clock.Season == 0 ? new Color(1f, 1f, 1f) : Clock.Season == 1 ? new Color(1.05f, 1.02f, 0.85f)
                    : Clock.Season == 2 ? new Color(1.15f, 0.92f, 0.7f) : new Color(1.45f, 1.45f, 1.5f);
                var c = _groundBase * seasonTint; c.a = 1f;
                var m = Ground.sharedMaterial;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            }
        }
    }
}
