using System.Collections.Generic;
using System.IO;
using System.Text;
using Gloub.AI;
using Gloub.Village;
using UnityEngine;

namespace Gloub.Life
{
    public sealed class VillageEvent
    {
        public enum T { Mariage, Funerailles, Fete }
        public T Type;
        public string Label;
        public Vector3 Center;
        public float Start, EndH, Radius = 3.2f;
        public HashSet<int> Invited;          // null = everybody
        public GloubVillager A, B;
        public int DeadId = -1;
        public string DeadName;
        public readonly HashSet<int> Attendees = new HashSet<int>();
        public bool Closed;
        public Society S;

        public bool Over => S.Now >= EndH;
        public bool Open => S.Now >= Start - 1.2f && S.Now < EndH;

        public float PriorityFor(GloubVillager v)
        {
            if (!Open || Closed) return 0f;
            if (Invited != null && !Invited.Contains(v.Id)) return 0f;
            if (v.Stage == LifeStage.Bebe) return 0f;
            switch (Type)
            {
                case T.Mariage:
                    if (v == A || v == B) return 3f;
                    return S.Kin(v.Id, A.Id) != null || S.Kin(v.Id, B.Id) != null ? 1.3f : 0.85f;
                case T.Funerailles:
                    return S.Kin(v.Id, DeadId) != null || v.PartnerId == DeadId ? 1.4f : 0.75f;
                default:
                    float c = S.Compliance(v);
                    float p = (0.4f + v.Traits.E * 0.35f + (v.Traits.Has(Quirk.Fetard) ? 0.35f : 0f) - (v.Traits.Has(Quirk.Solitaire) ? 0.25f : 0f)) * c;
                    if (v.IsChild) p = 0.75f;
                    if (v.Needs[Need.Energie] < 0.2f) p *= 0.3f;
                    return p;
            }
        }

        public Vector3 PointFor(GloubVillager v)
        {
            if (Type == T.Mariage && (v == A || v == B))
                return Center + new Vector3(v == A ? -0.8f : 0.8f, 0f, -1.4f);
            float ang = (v.Id * 137.5f) * Mathf.Deg2Rad;
            float r = Radius + (v.Id % 3) * 0.9f;
            return Center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
        }

        public void Arrive(GloubVillager v) => Attendees.Add(v.Id);
    }

    /// <summary>
    /// The village as a society: population registry, families and kinship, love life,
    /// births and deaths, work and economy, housing, hierarchy and politics, events and the news feed.
    /// </summary>
    public sealed partial class Society
    {
        public readonly VillageController V;
        public SimClock Clock => V.Clock;
        public float Now => V.Clock.TotalHours;

        public readonly Dictionary<int, Record> Records = new Dictionary<int, Record>();
        public readonly List<LogEntry> LogEntries = new List<LogEntry>(512);
        public readonly List<VillageEvent> Events = new List<VillageEvent>();
        public readonly Dictionary<int, Transform> Tombs = new Dictionary<int, Transform>();
        public readonly List<DayStats> History = new List<DayStats>();
        readonly List<(GloubVillager v, float until)> _corpses = new List<(GloubVillager, float)>();

        public int ChiefId = -1;
        public float ChiefSinceDay;
        public int NextElectionDay = 1;
        public float Treasury = 160f;
        public float FoodRaw = 120f, Meals = 15f;
        public float ProducedToday, EatenToday;
        public readonly float[] WorkH = new float[16];
        public float FoodTotal => FoodRaw + Meals;
        public float Salary = 6f;
        public bool FreeSoup, Rationing;
        public HomeBed Project;
        public int NextId;
        public System.Random Rng;
        public string LogFile;

        // today's counters
        public int BirthsToday, DeathsToday, FightsToday, BreaksToday, LeftToday, ArrivedToday;
        public int TotalBirths, TotalDeaths, TotalMarriages, TotalDivorces, TotalFights, TotalLeft, TotalArrived, TotalElections;
        float _lastFestivalDay = -10f;
        int _lastHour = -1, _lastDay = -1;

        public Society(VillageController v, int seed)
        {
            V = v;
            Rng = new System.Random(seed);
        }

        public GloubVillager Chief => ChiefId >= 0 ? V.Find(ChiefId) : null;
        public List<GloubVillager> People => V.Villagers;

        // =============== log ===============

        public void Log(LogCat cat, string text)
        {
            var e = new LogEntry { Day = Clock.Day, Time = Clock.TimeLabel, Cat = cat, Text = text };
            LogEntries.Add(e);
            if (LogEntries.Count > 600) LogEntries.RemoveRange(0, 100);
            if (LogFile != null)
            {
                try { File.AppendAllText(LogFile, $"[J{e.Day} {e.Time}] [{cat}] {text}\n"); } catch { }
            }
        }

        // =============== records / kinship ===============

        public Record Rec(int id) => Records.TryGetValue(id, out var r) ? r : null;

        public Record Register(GloubVillager v)
        {
            var r = new Record { Id = v.Id, First = v.FirstName, Last = v.LastName, Sex = v.Sex, Mother = v.MotherId, Father = v.FatherId, BornDay = Clock.Day - v.Age, V = v };
            Records[v.Id] = r;
            if (v.MotherId >= 0 && Records.TryGetValue(v.MotherId, out var m) && !m.Children.Contains(v.Id)) m.Children.Add(v.Id);
            if (v.FatherId >= 0 && Records.TryGetValue(v.FatherId, out var f) && !f.Children.Contains(v.Id)) f.Children.Add(v.Id);
            return r;
        }

        bool IsParentOf(int p, int c) { var r = Rec(c); return r != null && p >= 0 && (r.Mother == p || r.Father == p); }
        bool Siblings(int a, int b)
        {
            if (a == b) return false;
            var ra = Rec(a); var rb = Rec(b);
            if (ra == null || rb == null) return false;
            return ra.Mother >= 0 && (ra.Mother == rb.Mother || ra.Mother == rb.Father) || ra.Father >= 0 && (ra.Father == rb.Father || ra.Father == rb.Mother);
        }
        IEnumerable<int> ParentsOf(int id)
        {
            var r = Rec(id);
            if (r == null) yield break;
            if (r.Mother >= 0) yield return r.Mother;
            if (r.Father >= 0) yield return r.Father;
        }

        /// <summary>What b is to a (French label), or null if not family.</summary>
        public string Kin(int a, int b)
        {
            if (a == b) return null;
            var rb = Rec(b);
            if (rb == null) return null;
            bool f = rb.Sex == Sex.Femme;
            if (IsParentOf(b, a)) return f ? "Mère" : "Père";
            if (IsParentOf(a, b)) return f ? "Fille" : "Fils";
            if (Siblings(a, b)) return f ? "Sœur" : "Frère";
            foreach (var p in ParentsOf(a))
            {
                if (IsParentOf(b, p)) return f ? "Grand-mère" : "Grand-père";
                if (Siblings(p, b)) return f ? "Tante" : "Oncle";
                foreach (var q in ParentsOf(b)) if (Siblings(p, q)) return f ? "Cousine" : "Cousin";
            }
            foreach (var p in ParentsOf(b))
            {
                if (IsParentOf(a, p)) return f ? "Petite-fille" : "Petit-fils";
                if (Siblings(p, a)) return f ? "Nièce" : "Neveu";
            }
            return null;
        }

        public bool CloseKin(int a, int b) => Kin(a, b) != null;

        public List<int> ChildrenOf(int id) { var r = Rec(id); return r != null ? r.Children : new List<int>(); }

        // =============== frame tick ===============

        public void Tick()
        {
            Interactions.TickAll(Now);
            int hour = Mathf.FloorToInt(Now);
            if (_lastHour < 0) { _lastHour = hour; _lastDay = Clock.Day; }
            while (_lastHour < hour)
            {
                _lastHour++;
                HourTick(_lastHour % 24);
            }
            for (int i = Events.Count - 1; i >= 0; i--)
            {
                var e = Events[i];
                if (!e.Closed && e.Over) CloseEvent(e);
                if (e.Closed && Now > e.EndH + 2f) Events.RemoveAt(i);
            }
            for (int i = _corpses.Count - 1; i >= 0; i--)
            {
                if (Now >= _corpses[i].until)
                {
                    var c = _corpses[i].v;
                    _corpses.RemoveAt(i);
                    BuryCorpse(c);
                }
            }
        }

        void HourTick(int h)
        {
            if (h == 0) DailyTick();
            if (h == 2) Conceptions();
            if (h == 4) foreach (var p in People) p.HoursWorkedToday = 0f;
            if (h == 6) AssignJobs();
            if (h == 7) { Housing(); Projects(); }
            if (h == 9) { if (Clock.Day >= NextElectionDay || Chief == null) Election(); ChiefDecisions(); }
            if (h == 10) Migration();
            if (h == 12) LoveDaily();
            if (h == 18) PaySalaries();
            if (h == 21 && Clock.Season == 3) foreach (var p in People) if (!p.Inside && p.IsAdult && Rng.NextDouble() < 0.3) p.Think("hiver");
        }

        void DailyTick()
        {
            var st = new DayStats
            {
                Day = Clock.Day - 1, Pop = People.Count, Births = BirthsToday, Deaths = DeathsToday, Fights = FightsToday,
                Breakdowns = BreaksToday, Left = LeftToday, Arrived = ArrivedToday, Food = FoodTotal, Treasury = Treasury,
                Chief = Chief != null ? Chief.DisplayName : "—"
            };
            float mood = 0f;
            foreach (var p in People)
            {
                mood += p.Mind.Mood;
                if (p.PartnerId >= 0 && p.Id < p.PartnerId) { st.Couples++; if (p.Married) st.Married++; }
                if (p.Stage == LifeStage.Bebe || p.IsChild) st.Kids++;
                if (p.Stage == LifeStage.Ancien) st.Elders++;
                if (p.Home == null || !p.Home.Built) st.Homeless++;
                if (p.IsAdult && p.Job == Job.Aucun) st.Unemployed++;
            }
            foreach (var hb in V.Homes) if (hb.Built) st.Houses++;
            st.Mood = People.Count > 0 ? mood / People.Count : 0f;
            if (st.Day >= 1) History.Add(st);
            {
                var sbw = new System.Text.StringBuilder($"GLOUB_ECO J{st.Day} prod={ProducedToday:F0} mangé={EatenToday:F0} stock={FoodRaw:F0}+{Meals:F0} heures:");
                for (int i = 0; i < WorkH.Length; i++) if (WorkH[i] > 0f) sbw.Append($" {(Job)i}={WorkH[i]:F0}");
                sbw.Append(" | inter:");
                for (int i = 0; i < 14; i++) if (Interactions.KindCount[i] > 0) sbw.Append($" {(Interactions.Kind)i}={Interactions.KindCount[i]}");
                System.Array.Clear(Interactions.KindCount, 0, Interactions.KindCount.Length);
                Debug.Log(sbw.ToString());
                ProducedToday = EatenToday = 0f;
                System.Array.Clear(WorkH, 0, WorkH.Length);
            }
            BirthsToday = DeathsToday = FightsToday = BreaksToday = LeftToday = ArrivedToday = 0;

            DeathChecks();
            RelationshipDrift();
            if (Clock.Hour < 1f && (Clock.Day - 1) % Tune.DaysPerSeason == 0 && Clock.Day > 1)
                Log(LogCat.Village, $"Nouvelle saison : {Clock.SeasonName} (année {Clock.Year}).");
        }

        public float AverageMood()
        {
            if (People.Count == 0) return 0f;
            float s = 0f;
            foreach (var p in People) s += p.Mind.Mood;
            return s / People.Count;
        }

        // =============== events ===============

        public VillageEvent EventFor(GloubVillager v)
        {
            VillageEvent best = null; float bp = 0f;
            for (int i = 0; i < Events.Count; i++)
            {
                var e = Events[i];
                if (e.Closed || !e.Open) continue;
                float p = e.PriorityFor(v);
                if (p > bp) { bp = p; best = e; }
            }
            return best;
        }

        public VillageEvent AddEvent(VillageEvent.T type, string label, Vector3 center, float start, float end)
        {
            var e = new VillageEvent { Type = type, Label = label, Center = center, Start = start, EndH = end, S = this };
            Events.Add(e);
            return e;
        }

        void CloseEvent(VillageEvent e)
        {
            e.Closed = true;
            switch (e.Type)
            {
                case VillageEvent.T.Mariage: Wed(e); break;
                case VillageEvent.T.Funerailles:
                    foreach (var id in e.Attendees)
                    {
                        var p = V.Find(id);
                        if (p == null) continue;
                        p.ThinkName("funerailles", e.DeadId, e.DeadName);
                        p.Mind.ScaleGrief(0.8f);
                    }
                    Log(LogCat.Deces, $"Funérailles de {e.DeadName} : {e.Attendees.Count} Gloubs sont venus lui dire adieu.");
                    break;
                case VillageEvent.T.Fete:
                    foreach (var id in e.Attendees)
                    {
                        var p = V.Find(id);
                        if (p == null) continue;
                        p.Think("fete");
                        p.Needs[Need.Amusement] = 1f;
                        p.Needs[Need.Social] += 0.5f;
                        foreach (var id2 in e.Attendees) { var q = V.Find(id2); if (q != null && q != p && Rng.NextDouble() < 0.15) p.AddOpinion(q, 3f); }
                    }
                    var chief = Chief;
                    if (chief != null) chief.Prestige = Mathf.Min(100f, chief.Prestige + 3f);
                    Log(LogCat.Village, $"La fête est finie : {e.Attendees.Count} fêtards ont dansé autour du feu.");
                    break;
            }
        }

        // =============== stats for the HUD ===============

        public int CountCouples(out int married)
        {
            int c = 0; married = 0;
            foreach (var p in People) if (p.PartnerId >= 0 && p.Id < p.PartnerId) { c++; if (p.Married) married++; }
            return c;
        }

        public string DumpCsvHeader() => "jour,population,naissances,deces,couples,maries,enfants,anciens,sans_abri,bagarres,crises,departs,arrivees,maisons,chomeurs,humeur,nourriture,tresor,chef";

        public string DumpCsv(DayStats s) =>
            $"{s.Day},{s.Pop},{s.Births},{s.Deaths},{s.Couples},{s.Married},{s.Kids},{s.Elders},{s.Homeless},{s.Fights},{s.Breakdowns},{s.Left},{s.Arrived},{s.Houses},{s.Unemployed},{s.Mood:F1},{s.Food:F0},{s.Treasury:F0},{s.Chief}";
    }
}
