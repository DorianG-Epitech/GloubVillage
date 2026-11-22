using System.Collections.Generic;
using Gloub.AI.GOAP;
using Gloub.Life;
using Gloub.Village;
using UnityEngine;
using UnityEngine.AI;

namespace Gloub.AI
{
    public static class F
    {
        public const string HasFruit = "HasFruit", FruitAvail = "FruitAvail", CanBuyFood = "CanBuyFood", HasHome = "HasHome";
        public const string Fed = "Fed", Drank = "Drank", Rested = "Rested", Clean = "Clean", Worked = "Worked", Studied = "Studied";
        public const string Socialized = "Socialized", Entertained = "Entertained", Comforted = "Comforted", Accomplished = "Accomplished";
        public const string CaredChild = "CaredChild", Dated = "Dated", Mourned = "Mourned", Attended = "Attended", Healed = "Healed";
        public const string BreakDone = "BreakDone", Intervened = "Intervened", Idled = "Idled";
    }

    /// <summary>
    /// One Gloub: identity, personality, needs, mind, relationships, family, job, home, health.
    /// The GOAP agent plans concrete actions toward the goal with the highest priority;
    /// priorities come from needs, schedule (day/night, work, school), personality and social life.
    /// </summary>
    public sealed class GloubVillager : MonoBehaviour
    {
        // ---------- identity
        public int Id;
        public string FirstName = "Gloub", LastName = "";
        public string DisplayName => FirstName + " " + LastName;
        public Sex Sex;
        public Orientation Orient;
        public float Age;
        public LifeStage Stage { get; private set; }
        public float BornDay;
        public Traits Traits;
        public LifeNeeds Needs;
        public Mind Mind;
        public readonly Dictionary<int, Relation> Relations = new Dictionary<int, Relation>();

        // ---------- family / love
        public int MotherId = -1, FatherId = -1, PartnerId = -1, AffairId = -1;
        public bool Married;
        public float CoupleSinceHour, LastDateHour = -99f, LastMournHour = -99f;
        public readonly List<int> ChildrenIds = new List<int>();
        public bool Pregnant;
        public float PregHours;
        public int PregFatherId = -1;
        public bool Widowed;

        // ---------- work / status
        public Job Job;
        public readonly float[] Skills = new float[12];
        public float Education;
        public float Money;
        public float Prestige = 10f;
        public float HoursWorkedToday, HoursWorkedTotal;
        public HomeBed Home;

        // ---------- body
        public float Health = 1f;
        public bool Sick;
        public float SickHours, Injury, StarveHours;
        public float Hue, SizeGene = 1f;
        public bool Alive = true;

        // ---------- runtime
        public VillageController Village;
        public GoapAgent Agent { get; private set; }
        public GloubMover Mover { get; private set; }
        public System.Random Rng;
        public float EngagedUntil;
        public GloubVillager EngagedWith;
        public string EngagedLabel;
        public bool Fighting;
        public bool Sleeping;
        public bool Inside;
        public string Emote = "";
        public float EmoteUntil;
        public Color EmoteColor = Color.white;
        public GloubVillager InterveneTarget;
        public GloubVillager CareTarget;
        public GloubVillager SocialTarget;
        public HomeBed InsideHouse;
        public Vector3 CribOffset;
        public string LastActivity = "";
        public float NextSlowTick;
        float _nextEncounter;
        Renderer[] _renderers;
        float _lastStageScale = -1f;

        public bool IsChief => Village != null && Village.Society != null && Village.Society.ChiefId == Id;
        public bool IsAdult => Stage == LifeStage.Adulte || Stage == LifeStage.Ancien;
        public bool IsChild => Stage == LifeStage.Enfant || Stage == LifeStage.Ado;
        public float Now => Village != null ? Village.Clock.TotalHours : 0f;
        public bool Engaged => Now < EngagedUntil && EngagedWith != null;
        public bool Breaking => Mind != null && Mind.Break != Breakdown.Aucune;
        public float Skill => (int)Job < Skills.Length ? Skills[(int)Job] : 0f;

        public string CurrentActionLabel
        {
            get
            {
                if (!Alive) return "Repose en paix";
                if (Stage == LifeStage.Bebe) return Sleeping ? "Dort" : (Needs[Need.Faim] < 0.3f ? "Pleure, a faim" : "Gazouille");
                if (Engaged) return EngagedLabel ?? "Occupé(e)";
                if (Agent == null) return "…";
                return Agent.RunningAction != null ? (Agent.RunningAction.ShortLabel ?? Agent.RunningAction.Name) : "Réfléchit…";
            }
        }

        public string GoalLabel => Agent != null && Agent.ActiveGoal != null ? Agent.ActiveGoal.Name : "—";

        // ---------- goals
        readonly List<GoapGoal> _goals = new List<GoapGoal>(20);
        GoapGoal gEat, gDrink, gSleep, gWash, gWork, gSchool, gSocial, gFun, gComfort, gPurpose, gCare, gDate, gMourn, gEvent, gHeal, gBreak, gIntervene, gIdle;

        public void Setup(VillageController village, int id, System.Random rng)
        {
            Village = village;
            Id = id;
            Rng = rng;
            if (Needs == null) Needs = new LifeNeeds();
            if (Mind == null) Mind = new Mind();
            if (Traits == null) Traits = Gloub.Life.Traits.Random(rng);
            Needs.Configure(Traits, Stage);
            Mind.Baseline = (Traits.Has(Quirk.Optimiste) ? 7f : 0f) - (Traits.Has(Quirk.Pessimiste) ? 7f : 0f) + (0.5f - Traits.N) * 10f;
            name = "Gloub_" + FirstName + "_" + id;
            _renderers = GetComponentsInChildren<Renderer>(true);

            Mover = GetComponent<GloubMover>();
            if (Mover == null) Mover = gameObject.AddComponent<GloubMover>();
            Mover.Setup(20 + id % 70, village);

            Agent = GetComponent<GoapAgent>();
            if (Agent == null) Agent = gameObject.AddComponent<GoapAgent>();
            Agent.DisplayName = DisplayName;
            Agent.AgentId = id;
            Agent.Mover = Mover;
            Agent.Sense = SenseWorld;
            Agent.EvaluateGoals = EvaluateGoals;
            Agent.Log = null;
            Agent.InterruptMargin = Mathf.Lerp(0.12f, 0.34f, Traits.C);
            Agent.Actions.Clear();
            Agent.Actions.AddRange(LifeActions.Build(this));

            G(ref gEat, "Manger", F.Fed); G(ref gDrink, "Boire", F.Drank); G(ref gSleep, "Dormir", F.Rested);
            G(ref gWash, "Se laver", F.Clean); G(ref gWork, "Travailler", F.Worked); G(ref gSchool, "Aller à l'école", F.Studied);
            G(ref gSocial, "Voir du monde", F.Socialized); G(ref gFun, "S'amuser", F.Entertained); G(ref gComfort, "Se reposer", F.Comforted);
            G(ref gPurpose, "Se rendre utile", F.Accomplished); G(ref gCare, "S'occuper du bébé", F.CaredChild); G(ref gDate, "Voir son amour", F.Dated);
            G(ref gMourn, "Se recueillir", F.Mourned); G(ref gEvent, "Événement", F.Attended); G(ref gHeal, "Se soigner", F.Healed);
            G(ref gBreak, "Craquer", F.BreakDone); G(ref gIntervene, "Intervenir", F.Intervened); G(ref gIdle, "Flâner", F.Idled);

            NextSlowTick = Now + (float)rng.NextDouble();
            UpdateStage(true);
        }

        void G(ref GoapGoal g, string n, string fact)
        {
            g = new GoapGoal(n);
            g.Desired.Set(fact, 1);
            _goals.Add(g);
        }

        // ================= frame update =================

        void Update()
        {
            if (!Alive || Village == null || !Village.Ready) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float h = dt * Tune.HoursPerSecond;
            Age += h / 24f * Tune.YearsPerDay;
            UpdateStage(false);
            Needs.Tick(h, Sleeping, Stage, Inside, Village.Clock.Season == 3);
            if (Pregnant) Needs[Need.Energie] -= h * 0.01f;

            if (Now >= NextSlowTick)
            {
                NextSlowTick = Now + 0.25f;
                Village.Society.SlowTick(this, 0.25f);
            }

            if (Stage == LifeStage.Bebe)
            {
                BabyUpdate();
                return;
            }

            if (Engaged)
            {
                Mover.StopMoving();
                if (EngagedWith != null && EngagedWith.Alive) Mover.SetLookTarget(EngagedWith.transform.position);
                return;
            }
            if (EngagedWith != null) { EngagedWith = null; Fighting = false; EngagedLabel = null; }

            Agent.Tick(dt);
            if (Agent.RunningAction is LifeAction la && la.Look != null)
                Mover.SetLookTarget(la.Look(this));
            else Mover.SetLookTarget(null);

            if (!Inside && Now >= _nextEncounter)
            {
                _nextEncounter = Now + 0.35f + (float)Rng.NextDouble() * 0.3f;
                Interactions.Encounter(this);
            }
        }

        void BabyUpdate()
        {
            // Babies stay by their crib (next to the family door), inside at night.
            bool night = Village.Clock.IsNight;
            Sleeping = night || Needs[Need.Energie] < 0.25f;
            var home = Home;
            if (home != null)
            {
                if (night && !Inside) EnterHouse(home);
                else if (!night && Inside) ExitHouse();
                var p = home.ApproachPoint + home.transform.rotation * CribOffset;
                transform.position = Vector3.Lerp(transform.position, p, 0.2f);
            }
            else
            {
                var mom = Village.Find(MotherId) ?? Village.Find(FatherId);
                if (mom != null && mom.Alive)
                {
                    var p = mom.transform.position + mom.transform.right * 0.9f;
                    transform.position = Vector3.Lerp(transform.position, p, 0.1f);
                }
            }
            if (Needs[Need.Faim] < 0.3f && !Inside) ShowEmote("ouin!", new Color(0.4f, 0.6f, 1f), 0.3f);
        }

        // ================= life stage / appearance =================

        void UpdateStage(bool force)
        {
            LifeStage st = Age < Tune.AgeChild ? LifeStage.Bebe : Age < Tune.AgeTeen ? LifeStage.Enfant
                : Age < Tune.AgeAdult ? LifeStage.Ado : Age < Tune.AgeElder ? LifeStage.Adulte : LifeStage.Ancien;
            if (st != Stage || force)
            {
                var old = Stage;
                Stage = st;
                if (!force) Village.Society.OnStageChanged(this, old);
                ApplyStagePhysics();
            }
            float scale = StageScale() * SizeGene;
            if (Mathf.Abs(scale - _lastStageScale) > 0.004f)
            {
                _lastStageScale = scale;
                transform.localScale = Vector3.one * scale;
            }
        }

        float StageScale()
        {
            if (Age < Tune.AgeChild) return Mathf.Lerp(0.38f, 0.5f, Age / Tune.AgeChild);
            if (Age < Tune.AgeTeen) return Mathf.Lerp(0.5f, 0.7f, (Age - Tune.AgeChild) / (Tune.AgeTeen - Tune.AgeChild));
            if (Age < Tune.AgeAdult) return Mathf.Lerp(0.7f, 0.92f, (Age - Tune.AgeTeen) / (Tune.AgeAdult - Tune.AgeTeen));
            if (Age < Tune.AgeElder) return 1f;
            return Mathf.Lerp(1f, 0.9f, Mathf.Clamp01((Age - Tune.AgeElder) / 25f));
        }

        void ApplyStagePhysics()
        {
            var nav = GetComponent<NavMeshAgent>();
            if (Stage == LifeStage.Bebe)
            {
                if (nav != null) nav.enabled = false;
                return;
            }
            if (nav != null && !Inside && !nav.enabled)
            {
                nav.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas)) nav.Warp(hit.position);
            }
            if (Mover != null)
            {
                float speed = Stage == LifeStage.Enfant ? 2.7f : Stage == LifeStage.Ado ? 3.2f : Stage == LifeStage.Ancien ? 2.3f : 3.2f;
                if (Injury > 0.3f || Sick) speed *= 0.75f;
                Mover.SetSpeed(speed);
            }
            Village.Appearance(this);
        }

        public void RefreshSpeed() => ApplyStagePhysics();

        // ================= house / visibility =================

        public void EnterHouse(HomeBed h)
        {
            if (h == null || Inside) return;
            Inside = true;
            InsideHouse = h;
            Mover.StopMoving();
            var nav = GetComponent<NavMeshAgent>();
            if (nav != null) nav.enabled = false;
            transform.position = h.transform.position;
            SetVisible(false);
        }

        public void ExitHouse()
        {
            if (!Inside) return;
            Inside = false;
            var h = InsideHouse;
            InsideHouse = null;
            if (h != null) transform.position = h.ApproachPoint;
            SetVisible(true);
            if (Stage != LifeStage.Bebe)
            {
                var nav = GetComponent<NavMeshAgent>();
                if (nav != null)
                {
                    nav.enabled = true;
                    if (NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas)) nav.Warp(hit.position);
                }
            }
        }

        public void SetVisible(bool v)
        {
            if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < _renderers.Length; i++) if (_renderers[i] != null) _renderers[i].enabled = v;
            var ui = GetComponent<GloubEmotes>();
            if (ui != null) ui.SetHidden(!v);
        }

        public void ShowEmote(string text, Color c, float hours)
        {
            Emote = text;
            EmoteColor = c;
            EmoteUntil = Now + hours;
        }

        // ================= relations helpers =================

        public Relation Rel(GloubVillager o)
        {
            if (!Relations.TryGetValue(o.Id, out var r))
            {
                r = new Relation { Other = o.Id, Compat = Gloub.Life.Traits.Compatibility(Traits, o.Traits) };
                r.Opinion = r.Compat * 8f;
                if (Village.Society.Kin(this.Id, o.Id) != null) r.Opinion += 25f;
                Relations[o.Id] = r;
            }
            return r;
        }

        public float Opinion(GloubVillager o) => o == null ? 0f : (Relations.TryGetValue(o.Id, out var r) ? r.Opinion : 0f);

        public void AddOpinion(GloubVillager o, float d)
        {
            if (o == null || o == this) return;
            var r = Rel(o);
            if (d > 0f) d *= Mathf.Lerp(0.8f, 1.2f, Traits.A);
            else d *= Mathf.Lerp(1.2f, 0.8f, Traits.A);
            r.Opinion = Mathf.Clamp(r.Opinion + d, -100f, 100f);
        }

        public Thought Think(string key, GloubVillager other = null, float scale = 1f)
        {
            var th = Mind.Add(key, Now, other != null ? other.Id : -1, other != null ? other.FirstName : null, scale, Traits);
            if (th != null) th.Text = Genderize(th.Text);
            return th;
        }

        public Thought ThinkName(string key, int otherId, string otherName, float scale = 1f)
        {
            var th = Mind.Add(key, Now, otherId, otherName, scale, Traits);
            if (th != null) th.Text = Genderize(th.Text);
            return th;
        }

        public string Genderize(string s)
        {
            bool f = Sex == Sex.Femme;
            return s.Replace("(e)", f ? "e" : "").Replace("lui/elle", f ? "elle" : "lui").Replace("Jaloux/se", f ? "Jalouse" : "Jaloux")
                    .Replace("Fier/fière", f ? "Fière" : "Fier");
        }

        public GloubVillager Partner => PartnerId >= 0 ? Village.Find(PartnerId) : null;
        public float PartnerRomance { get { var p = Partner; return p != null && Relations.TryGetValue(p.Id, out var r) ? r.Romance : 0f; } }

        // ================= perception =================

        WorldState SenseWorld()
        {
            var s = new WorldState();
            var soc = Village.Society;
            if (HasFruitInHand) s.Set(F.HasFruit, 1);
            if (Village.AnyFruitAvailable()) s.Set(F.FruitAvail, 1);
            if (soc.FoodTotal >= 1f && (Money >= Tune.RawPrice || !IsAdult || Job == Job.Retraite || soc.FreeSoup)) s.Set(F.CanBuyFood, 1);
            if (Home != null && Home.Built) s.Set(F.HasHome, 1);
            return s;
        }

        public bool HasFruitInHand;

        public bool WorkHours
        {
            get
            {
                float hr = Village.Clock.Hour;
                if (hr < Tune.WorkStart || hr >= Tune.WorkEnd) return false;
                if (hr >= 12f && hr < 13f && Job != Job.Cuisinier && Job != Job.Garde) return false;
                return true;
            }
        }

        public bool HasRealJob => IsAdult && Job != Job.Aucun && Job != Job.Retraite && Job != Job.Ecolier;

        public float WorkTarget
        {
            get
            {
                float t = Mathf.Lerp(5.5f, 8.5f, Traits.C);
                if (Traits.Has(Quirk.Paresseux)) t -= 1.5f;
                if (Traits.Has(Quirk.Travailleur)) t += 1.2f;
                if (Pregnant && PregHours > Tune.PregnancyHours * 0.7f) t *= 0.4f;
                if (Village.Society.Rationing && (Job == Job.Fermier || Job == Job.Cueilleur)) t += 1.5f;
                return t;
            }
        }

        // ================= goal priorities =================

        List<GoapGoal> EvaluateGoals()
        {
            var t = Traits;
            var clock = Village.Clock;
            float hr = clock.Hour;
            bool night = clock.IsNight;
            var soc = Village.Society;
            foreach (var g in _goals) g.Priority = 0f;

            // --- survival
            float mealBonus = (hr >= 7f && hr < 8.5f || hr >= 12f && hr < 13.3f || hr >= 19f && hr < 20.3f) && Needs[Need.Faim] < 0.8f ? 0.22f : 0f;
            gEat.Priority = LifeNeeds.Urgency(Needs[Need.Faim]) * 1.1f + mealBonus;
            gDrink.Priority = LifeNeeds.Urgency(Needs[Need.Soif]);
            float bedtime = Stage == LifeStage.Enfant ? 20f : Stage == LifeStage.Ancien ? 21f : t.Has(Quirk.Fetard) ? 23f : Tune.NightStart;
            bool sleepTime = hr >= bedtime || hr < Tune.NightEnd;
            gSleep.Priority = LifeNeeds.Urgency(Needs[Need.Energie]) * 0.95f + (sleepTime && Needs[Need.Energie] < 0.92f ? 0.85f : 0f)
                              + (t.Has(Quirk.Paresseux) ? 0.06f : 0f);
            gWash.Priority = LifeNeeds.Urgency(Needs[Need.Hygiene]) * Mathf.Lerp(0.55f, 1.05f, t.C) * (sleepTime ? 0.2f : 1f);

            // --- schedule
            if (HasRealJob && WorkHours && HoursWorkedToday < WorkTarget && !Sick)
                gWork.Priority = 0.8f * Mathf.Lerp(0.8f, 1.25f, t.C) * (t.Has(Quirk.Paresseux) ? 0.75f : 1f) * (t.Has(Quirk.Travailleur) ? 1.2f : 1f)
                                 * (soc.ChiefRespect(this) > -30f ? 1f : 0.8f);
            if (IsChild && Age >= 4f && hr >= Tune.SchoolStart && hr < Tune.SchoolEnd && !Sick && clock.Weekday)
                gSchool.Priority = 0.62f * (0.8f + t.C * 0.4f);

            // --- social / fun / comfort / purpose
            float evening = hr >= 17.5f && hr < 22f ? 1f : 0f;
            // Gloubs with a job postpone leisure to the evening unless a need becomes critical.
            float duty = gWork.Priority > 0f ? 0.55f : 1f;
            gSocial.Priority = (LifeNeeds.Urgency(Needs[Need.Social]) * Mathf.Lerp(0.7f, 1.25f, t.E) * duty + 0.04f + evening * 0.08f) * (sleepTime ? 0.3f : 1f);
            gFun.Priority = (LifeNeeds.Urgency(Needs[Need.Amusement]) * Mathf.Lerp(0.8f, 1.15f, t.O) * duty + 0.05f + evening * 0.12f) * (sleepTime ? 0.3f : 1f);
            gComfort.Priority = LifeNeeds.Urgency(Needs[Need.Confort]) * 0.75f * duty * (sleepTime ? 0.3f : 1f);
            if (IsAdult && !HasRealJob || Stage == LifeStage.Ado)
                gPurpose.Priority = LifeNeeds.Urgency(Needs[Need.Accomplissement]) * Mathf.Lerp(0.6f, 1.1f, t.C) * (sleepTime ? 0f : 1f);

            // --- family
            if (IsAdult && !sleepTime || IsAdult && CareTarget != null)
            {
                if (Now >= _nextCareScan) { _nextCareScan = Now + 0.25f; CareTarget = soc.NeedyBabyFor(this); }
                if (CareTarget != null)
                    gCare.Priority = (0.45f + (1f - CareTarget.Needs[Need.Faim]) * 0.8f) * Mathf.Lerp(0.75f, 1.2f, t.A);
            }
            var partner = Partner;
            if (partner != null && partner.Alive && IsAdult && !sleepTime && Now - LastDateHour > 9f)
                gDate.Priority = 0.2f + PartnerRomance / 300f + evening * 0.2f + (t.Has(Quirk.Romantique) ? 0.1f : 0f);
            float grief = Mind.Emo[(int)Emotion.Deuil];
            if (grief > 0.35f && Now - LastMournHour > 20f && !sleepTime && IsAdult || grief > 0.35f && Stage == LifeStage.Ado && Now - LastMournHour > 20f && !sleepTime)
                gMourn.Priority = 0.3f + grief * 0.35f;

            // --- village events (weddings, funerals, festivals)
            var ev = soc.EventFor(this);
            if (ev != null) gEvent.Priority = ev.PriorityFor(this);

            // --- health
            if (Sick || Injury > 0.3f) gHeal.Priority = 0.7f + (1f - Health) * 0.5f;

            // --- breakdowns and duty
            if (Breaking) gBreak.Priority = 3f;
            if (InterveneTarget != null)
            {
                if (!InterveneTarget.Alive || !InterveneTarget.Fighting) InterveneTarget = null;
                else gIntervene.Priority = 2.2f;
            }
            gIdle.Priority = 0.06f;
            return _goals;
        }

        float _nextCareScan;

        // ================= helpers used by actions =================

        public Vector3 Pos => transform.position;

        public float Dist(Vector3 p)
        {
            var a = transform.position; a.y = 0f; p.y = 0f;
            return Vector3.Distance(a, p);
        }

        public float DistCost(Vector3 p) => Dist(p) * 0.045f;

        public void AddSkill(Job j, float h)
        {
            int i = (int)j;
            if (i >= Skills.Length) return;
            float before = Skills[i];
            float rate = 0.06f * (0.6f + Traits.O * 0.5f + Traits.C * 0.3f) * (Traits.Has(Quirk.Curieux) ? 1.2f : 1f) * (1f + Education * 0.04f);
            Skills[i] = Mathf.Min(10f, Skills[i] + rate * h / (1f + Skills[i] * 0.12f));
            if (Mathf.FloorToInt(Skills[i]) > Mathf.FloorToInt(before))
            {
                Think("progres");
                Prestige = Mathf.Min(100f, Prestige + 1.5f);
            }
        }

        public float Productivity => (0.6f + Skill * 0.1f) * (0.75f + Health * 0.25f) * (Mind.Mood < 25f ? 0.75f : 1f)
                                     * (Traits.Has(Quirk.Maladroit) ? 0.9f : 1f);

        public bool WillSteal
        {
            get
            {
                if (!IsAdult && Stage != LifeStage.Ado) return false;
                if (Money >= Tune.RawPrice) return false;
                float desperation = 1f - Needs[Need.Faim];
                float honesty = Traits.A * 0.6f + Traits.C * 0.4f;
                return desperation > 0.55f && honesty < 0.62f;
            }
        }

        public void Die()
        {
            Alive = false;
            Sleeping = false;
            if (Inside) ExitHouse();
            if (Agent != null) Agent.Abort();
            var nav = GetComponent<NavMeshAgent>();
            if (nav != null) nav.enabled = false;
            var loco = GetComponent<GloubLocomotion>();
            if (loco != null) loco.enabled = false;
            if (Mover != null) Mover.enabled = false;
            var idle = GetComponent<GloubIdle>();
            if (idle != null) idle.enabled = false;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f);
            transform.position += Vector3.up * 0.35f * transform.localScale.x;
            Village.Appearance(this);
        }
    }
}
