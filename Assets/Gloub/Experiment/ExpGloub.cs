using System.Collections.Generic;
using Gloub.AI.GOAP;
using Gloub.Life;
using UnityEngine;

namespace Gloub.Experiment
{
    public static class XF
    {
        public const string FoodKnown = "FoodKnown", WaterKnown = "WaterKnown", ShelterKnown = "ShelterKnown", FireKnown = "FireKnown";
        public const string HerbKnown = "HerbKnown", HasTools = "HasTools", HasSeeds = "HasSeeds", FriendNear = "FriendNear", MateReady = "MateReady";
        public const string Fed = "Fed", Drank = "Drank", Rested = "Rested", Safe = "Safe", Warm = "Warm", Healed = "Healed";
        public const string Socialized = "Socialized", Mated = "Mated", Fled = "Fled", Planted = "Planted", Recovered = "Recovered", Idled = "Idled";
    }

    /// <summary>
    /// A Gloub in the survival experiment. Everything visible on screen comes from these numbers:
    /// needs decay every in-game hour, stress follows what the Gloub perceives (no shelter, no food,
    /// no water, alone, night, danger), health takes damage from empty needs, and the GOAP agent
    /// plans what to do (search, eat, drink, sleep, hide, flee, socialise, mate...).
    /// </summary>
    public sealed class ExpGloub : MonoBehaviour
    {
        // identity
        public int Number;
        public Sex Sex;
        public float Hue = 0.3f;
        public string Label => "GLOUB #" + Number;

        // body & needs (1 = satisfied)
        public float Satiety = 0.8f, Hydration = 1f, Energy = 0.9f, Social = 0.8f, Warmth = 1f;
        public float Stress = 0.3f, Health = 1f;
        public float AgeDays = 4f;
        public bool Alive = true, Sick, Pregnant, Sleeping, Sitting, LyingDown, InShelter;
        public float StarveHours, SickHours, PregHours, LastBirthHour = -999f, LastPlantHour = -999f, LastChatHour = -999f, LastMateHour = -999f;
        public float BornHour, ArrivedHour, DiedHour;
        public DeathCause Cause;
        public readonly float[] RecentDamage = new float[System.Enum.GetValues(typeof(DeathCause)).Length];
        public ExpState State = ExpState.Calm;
        public float StateSinceHour;
        public readonly Dictionary<ExpGloub, float> Bond = new Dictionary<ExpGloub, float>();
        public readonly HashSet<ExpThing> Known = new HashSet<ExpThing>();
        public ExpShelter CurrentShelter;
        public ExpGloub ChatTarget, MateTarget;
        public ExpPredator Threat;
        public int FailedSearches;
        public string Activity = "Looking around";
        public string Emote = "";
        public float EmoteUntil;

        // runtime
        public ExpWorld World;
        public GoapAgent Agent { get; private set; }
        public ExpMover Mover { get; private set; }
        public System.Random Rng;
        Transform _anim;
        Renderer[] _bodyRenderers;
        Material _bodyMat;
        Color _baseCol;
        float _phase;
        float _lastScale = -1f;
        float _dbg;

        readonly List<GoapGoal> _goals = new List<GoapGoal>(16);
        GoapGoal gEat, gDrink, gSleep, gSafe, gWarm, gHeal, gSocial, gMate, gFlee, gPlant, gRecover, gIdle;

        public float Now => World != null ? World.Hours : 0f;
        public bool IsAdult => AgeDays >= ExpTune.AdultAgeDays;
        public bool Moving => Mover != null && Mover.Moving;
        public bool Starving => Satiety <= 0.001f;
        public bool Dehydrated => Hydration < ExpTune.DehydratedBelow;
        public float AliveHours => (Alive ? Now : DiedHour) - ArrivedHour;

        static readonly string[] BodyParts =
        {
            "AnimRoot/Body", "AnimRoot/ArmL", "AnimRoot/ArmR", "AnimRoot/HandL", "AnimRoot/HandR",
            "AnimRoot/ShoulderL", "AnimRoot/ShoulderR", "LeftFoot", "RightFoot"
        };

        public void Setup(ExpWorld world, int number, Sex sex, float ageDays, System.Random rng)
        {
            World = world;
            Number = number;
            Sex = sex;
            AgeDays = ageDays;
            Rng = rng;
            BornHour = world.Hours - ageDays * 24f;
            ArrivedHour = world.Hours;
            StateSinceHour = world.Hours;
            name = "Gloub_" + number;
            _anim = transform.Find("AnimRoot");

            Mover = gameObject.AddComponent<ExpMover>();
            Agent = gameObject.AddComponent<GoapAgent>();
            Agent.DisplayName = Label;
            Agent.AgentId = number;
            Agent.Mover = Mover;
            Agent.Sense = Sense;
            Agent.EvaluateGoals = EvaluateGoals;
            Agent.InterruptMargin = 0.18f;
            Agent.MaxMoveSeconds = 60f;
            Agent.Actions.AddRange(ExpActions.Build(this));

            G(ref gEat, "Eat", XF.Fed); G(ref gDrink, "Drink", XF.Drank); G(ref gSleep, "Sleep", XF.Rested);
            G(ref gSafe, "Feel safe", XF.Safe); G(ref gWarm, "Get warm", XF.Warm); G(ref gHeal, "Get cured", XF.Healed);
            G(ref gSocial, "Socialise", XF.Socialized); G(ref gMate, "Have a baby", XF.Mated); G(ref gFlee, "Flee", XF.Fled);
            G(ref gPlant, "Plant", XF.Planted); G(ref gRecover, "Save energy", XF.Recovered); G(ref gIdle, "Idle", XF.Idled);

            // body colour material shared by all body parts of this Gloub
            var list = new List<Renderer>();
            foreach (var p in BodyParts)
            {
                var t = transform.Find(p);
                if (t == null) continue;
                var mr = t.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                if (_bodyMat == null) { _bodyMat = new Material(mr.sharedMaterial); _baseCol = _bodyMat.HasProperty("_BaseColor") ? _bodyMat.GetColor("_BaseColor") : _bodyMat.color; }
                mr.sharedMaterial = _bodyMat;
                list.Add(mr);
            }
            _bodyRenderers = list.ToArray();
            if (sex == Sex.Femme) AddFlower();
            Appearance();
        }

        void G(ref GoapGoal g, string n, string fact)
        {
            g = new GoapGoal(n);
            g.Desired.Set(fact, 1);
            _goals.Add(g);
        }

        void AddFlower()
        {
            var leaf = FindDeep(transform, "Leaf");
            var parent = leaf != null ? leaf.parent : transform;
            var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            f.name = "Flower";
            Destroy(f.GetComponent<Collider>());
            f.transform.SetParent(parent, false);
            f.transform.localPosition = leaf != null ? leaf.localPosition + new Vector3(-0.09f, 0.02f, 0f) : new Vector3(0f, 1.6f, 0f);
            f.transform.localScale = Vector3.one * 0.13f;
            f.GetComponent<MeshRenderer>().sharedMaterial = World.Mat("flower", new Color(1f, 0.45f, 0.7f));
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = FindDeep(c, n); if (f != null) return f; }
            return null;
        }

        // ================= simulation =================

        public void SimTick(float h)
        {
            if (!Alive) return;
            AgeDays += h / 24f;
            bool night = World.IsNight;
            bool moving = Moving;
            float heat = World.Heatwave ? 1f : 0f;
            bool nearFire = World.NearFire(transform.position);
            bool friendNear = World.FriendNear(this, 4f);
            var threat = World.ThreatFor(this);
            Threat = threat;

            // ---- perception: remember everything within sight
            World.Perceive(this);

            // ---- needs
            float act = moving ? 1.3f : 1f;
            float sleepM = Sleeping ? 0.55f : 1f;
            Satiety -= ExpTune.SatietyDecay * act * sleepM * (Warmth < 0.5f ? 1.3f : 1f) * (Pregnant ? 1.3f : 1f) * (IsAdult ? 1f : 0.8f) * h;
            float hydM = (moving ? 1.35f : 1f) * (1f + 0.4f * Stress) * (Starving ? 2f : 1f) * (1f + heat * 1.2f)
                         * (Sleeping ? 0.6f : 1f) * (InShelter ? 0.85f : 1f);
            Hydration -= ExpTune.HydrationDecay * hydM * h;
            if (World.Raining && !InShelter) Hydration += 0.07f * h;
            if (Sleeping)
            {
                float rate = (InShelter ? 1f / 6f : 1f / 9f) * (1f - Stress * 0.4f);
                Energy += rate * h;
            }
            else
            {
                Energy -= (1f / 26f) * (moving ? 1.2f : 1f) * (Starving ? 1.5f : 1f) * (Dehydrated ? 1.5f : 1f) * (Sick ? 1.3f : 1f) * h;
            }
            Energy = Mathf.Min(Energy, 0.25f + 0.75f * Health);
            bool alone = !World.AnyOtherAlive(this);
            Social -= (alone ? 1f / 26f : 1f / 34f) * h * (Sleeping ? 0.3f : 1f);
            if (friendNear)
            {
                Social += 0.08f * h;
                // living side by side slowly builds a bond
                foreach (var o in World.Gloubs)
                    if (o != null && o != this && o.Alive && !o.InShelter && Vector3.Distance(o.transform.position, transform.position) < 4f)
                        Bond[o] = Mathf.Clamp01(World.BondOf(this, o) + 0.012f * h);
            }
            if (World.Cold && !InShelter && !nearFire) Warmth -= h / 9f;
            else Warmth += h / (nearFire || InShelter ? 2f : 5f);
            Satiety = Mathf.Clamp01(Satiety); Hydration = Mathf.Clamp01(Hydration); Energy = Mathf.Clamp01(Energy);
            Social = Mathf.Clamp01(Social); Warmth = Mathf.Clamp01(Warmth);

            // ---- stress: what the Gloub perceives about its situation
            bool knowsShelter = KnowsShelter, knowsFood = KnowsFood, knowsWater = KnowsWater;
            float target = 0.15f
                           + (knowsShelter ? 0f : 0.25f)
                           + (knowsFood ? 0f : 0.15f)
                           + (knowsWater ? 0f : 0.12f)
                           + (1f - Social) * 0.15f
                           + (1f - Satiety) * 0.25f + (1f - Hydration) * 0.25f
                           + (night && !InShelter && !nearFire ? 0.1f : 0f)
                           + (threat != null ? 0.55f : 0f) + (Sick ? 0.15f : 0f) + (1f - Warmth) * 0.2f
                           + (World.Storm && !InShelter ? 0.2f : 0f)
                           - (InShelter ? 0.2f : 0f) - (nearFire ? 0.12f : 0f) - (friendNear ? 0.12f : 0f);
            target = Mathf.Clamp01(target);
            float k = target > Stress ? 0.35f : 0.2f;
            Stress = Mathf.Clamp01(Stress + (target - Stress) * (1f - Mathf.Exp(-k * h)));

            // ---- health
            if (Starving) StarveHours += h; else StarveHours = Mathf.Max(0f, StarveHours - h * 2f);
            if (StarveHours > 4f) Damage(DeathCause.Starvation, 0.015f * h);
            if (Hydration < ExpTune.DehydratedBelow)
                Damage(DeathCause.Dehydration, (0.05f * (1f - Hydration / ExpTune.DehydratedBelow) + (Hydration <= 0.001f ? 0.1f : 0f)) * h);
            if (Sick)
            {
                SickHours += h;
                Damage(DeathCause.Disease, 0.022f * (IsAdult ? 1f : 1.5f) * (Sleeping ? 0.6f : 1f) * h);
                float cure = 0.03f * (Satiety > 0.4f && Hydration > 0.4f ? 1f : 0.3f) * (SickHours > 10f ? 1f : 0.2f);
                if (Rng.NextDouble() < cure * h) Cure();
                World.SpreadDisease(this, h);
            }
            if (Warmth < 0.12f) Damage(DeathCause.Hypothermia, 0.07f * h);
            if (!Starving && Hydration > 0.4f && !Sick && Warmth > 0.3f && Satiety > 0.35f)
                Health = Mathf.Min(1f, Health + 0.02f * h * (Sleeping ? 2f : 1f));
            for (int i = 0; i < RecentDamage.Length; i++) RecentDamage[i] *= Mathf.Exp(-h / 24f);
            if (AgeDays > ExpTune.ElderAgeDays)
            {
                float p = Mathf.InverseLerp(ExpTune.ElderAgeDays, ExpTune.MaxAgeDays, AgeDays);
                if (Rng.NextDouble() < p * p * 0.03f * h || AgeDays > ExpTune.MaxAgeDays) { Die(DeathCause.OldAge); return; }
            }
            if (Health <= 0f)
            {
                int best = 1; float bv = -1f;
                for (int i = 1; i < RecentDamage.Length; i++) if (RecentDamage[i] > bv) { bv = RecentDamage[i]; best = i; }
                Die((DeathCause)best);
                return;
            }

            // ---- pregnancy
            if (Pregnant)
            {
                PregHours += h;
                if (PregHours >= ExpTune.PregnancyHours) { Pregnant = false; PregHours = 0f; LastBirthHour = Now; World.Birth(this); }
            }

            if (ExpWorld.Flag("-expDebug") && Hydration < 0.15f && KnowsWater && Now - _dbg > 1f)
            {
                _dbg = Now;
                var w = Nearest<ExpWater>(x => true);
                Debug.Log($"EXP_DBG #{Number} hyd={Hydration:F2} en={Energy:F2} hp={Health:F2} act={Activity} goal={(Agent.ActiveGoal != null ? Agent.ActiveGoal.Name : "-")} run={(Agent.RunningAction != null ? Agent.RunningAction.Name : "-")} plan={Agent.PlanSummary} fail={Agent.LastFail} sleeping={Sleeping} inShelter={InShelter} distWater={(w != null ? w.EdgeDistance(transform.position) : -1):F1} pos={transform.position}");
            }

            // ---- displayed state
            var s = ComputeState();
            if (s != State)
            {
                var old = State;
                State = s;
                StateSinceHour = Now;
                World.OnStateChanged(this, old, s);
            }
        }

        public void Damage(DeathCause c, float amount)
        {
            if (!Alive || amount <= 0f) return;
            Health -= amount;
            RecentDamage[(int)c] += amount;
        }

        public bool KnowsFood { get { foreach (var t in Known) if (t is ExpFood f && f.HasFood && !f.Medicinal && f != null) return true; return false; } }
        public bool KnowsHerb { get { foreach (var t in Known) if (t is ExpFood f && f.HasFood && f.Medicinal) return true; return false; } }
        public bool KnowsWater { get { foreach (var t in Known) if (t is ExpWater) return true; return false; } }
        public bool KnowsShelter { get { foreach (var t in Known) if (t is ExpShelter s && s.Built) return true; return false; } }
        public bool KnowsFire { get { foreach (var t in Known) if (t is ExpFire) return true; return false; } }

        public T Nearest<T>(System.Func<T, bool> ok) where T : ExpThing
        {
            T best = null; float bd = float.MaxValue;
            foreach (var t in Known)
            {
                if (t == null || !(t is T tt) || !ok(tt)) continue;
                float d = tt.EdgeDistance(transform.position);
                if (d < bd) { bd = d; best = tt; }
            }
            return best;
        }

        public ExpState ComputeState()
        {
            if (!Alive) return ExpState.Dead;
            if (Hydration < ExpTune.DehydratedBelow) return ExpState.Dehydrated;
            if (Starving) return ExpState.Starving;
            if (Warmth < 0.3f) return ExpState.Freezing;
            if (Threat != null) return ExpState.Scared;
            if (Sick) return ExpState.Sick;
            if (Satiety < ExpTune.HungryBelow) return ExpState.Hungry;
            if (Hydration < ExpTune.ThirstyBelow) return ExpState.Thirsty;
            if (Energy < ExpTune.ExhaustedBelow) return ExpState.Exhausted;
            if (Stress > ExpTune.StressedAbove) return ExpState.Stressed;
            if (Stress < 0.3f && Satiety > 0.5f && Hydration > 0.5f) return ExpState.Content;
            return ExpState.Calm;
        }

        public void Cure()
        {
            if (!Sick) return;
            Sick = false; SickHours = 0f;
            World.Log(Label + " recovered from the disease");
        }

        public void Die(DeathCause cause)
        {
            if (!Alive) return;
            Alive = false;
            Cause = cause;
            DiedHour = Now;
            Sleeping = false; Sitting = false; LyingDown = true;
            if (InShelter) World.LeaveShelter(this);
            Agent.Abort();
            Agent.enabled = false;
            Mover.StopMoving();
            Mover.enabled = false;
            var idle = GetComponent<GloubIdle>();
            if (idle != null) idle.enabled = false;
            if (_anim != null) { _anim.localPosition = Vector3.zero; _anim.localEulerAngles = Vector3.zero; }
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f);
            transform.position = new Vector3(transform.position.x, 0.42f * transform.localScale.x, transform.position.z);
            var old = State;
            State = ExpState.Dead;
            Activity = "Dead";
            Emote = "";
            Appearance();
            World.OnStateChanged(this, old, ExpState.Dead);
            World.OnDeath(this);
        }

        // ================= GOAP =================

        WorldState Sense()
        {
            var s = new WorldState();
            if (KnowsFood) s.Set(XF.FoodKnown, 1);
            if (KnowsWater) s.Set(XF.WaterKnown, 1);
            if (KnowsShelter) s.Set(XF.ShelterKnown, 1);
            if (KnowsFire) s.Set(XF.FireKnown, 1);
            if (KnowsHerb) s.Set(XF.HerbKnown, 1);
            if (World.HasTools) s.Set(XF.HasTools, 1);
            if (World.HasSeeds) s.Set(XF.HasSeeds, 1);
            if (World.ChatPartnerFor(this) != null) s.Set(XF.FriendNear, 1);
            if (World.MateFor(this) != null) s.Set(XF.MateReady, 1);
            return s;
        }

        List<GoapGoal> EvaluateGoals()
        {
            foreach (var g in _goals) g.Priority = 0f;
            bool night = World.IsNight;
            float despair = Mathf.Clamp01(FailedSearches / 8f);

            gEat.Priority = LifeNeeds.Urgency(Satiety) * 1.1f;
            gDrink.Priority = LifeNeeds.Urgency(Hydration) * 1.15f;
            gSleep.Priority = LifeNeeds.Urgency(Energy) * 0.95f + (night && Energy < 0.9f ? 0.8f : 0f);
            // a critical need it can fix right now beats sleep (otherwise it would wake up straight away)
            if (Hydration < 0.25f && KnowsWater || Satiety < 0.12f && KnowsFood) gSleep.Priority *= 0.3f;
            gSafe.Priority = Stress > 0.45f ? Stress * (KnowsShelter ? 0.9f : 0.75f * (1f - despair * 0.6f)) + (night ? 0.15f : 0f) : 0f;
            if (World.Storm && KnowsShelter && !InShelter) gSafe.Priority = Mathf.Max(gSafe.Priority, 1.2f);
            if (Warmth < 0.6f) gWarm.Priority = LifeNeeds.Urgency(Warmth) * 1.25f + 0.2f;
            if (Sick && KnowsHerb) gHeal.Priority = 0.9f;
            if (World.AnyOtherAlive(this)) gSocial.Priority = (LifeNeeds.Urgency(Social) * 0.8f + 0.14f) * (night ? 0.3f : 1f);
            if (World.MateFor(this) != null && !night) gMate.Priority = 0.5f;
            if (Threat != null) gFlee.Priority = 3f;
            if (World.HasSeeds && Satiety > 0.45f && Now - LastPlantHour > 20f && !night && IsAdult) gPlant.Priority = 0.35f;
            // a weak body stops spending energy: sit down, then lie down
            float weak = Mathf.Max(Health < 0.45f ? (0.45f - Health) * 3f + 0.4f : 0f, Energy < 0.2f ? 0.95f : 0f);
            if (despair > 0.6f && (Starving || Dehydrated)) weak = Mathf.Max(weak, 0.75f);
            gRecover.Priority = weak;
            gIdle.Priority = 0.06f;
            return _goals;
        }

        // ================= frame update =================

        void Update()
        {
            if (!Alive || World == null || GetComponent<DropIn>() != null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Mover.Speed = MoveSpeed();
            Agent.Tick(dt);
            var run = Agent.RunningAction as ExpAction;
            if (run != null) { Activity = run.Activity(this); if (run.Look != null) Mover.SetLook(run.Look(this)); else Mover.SetLook(null); }
            else if (Agent.RunningAction == null) Activity = "Thinking...";
        }

        public float MoveSpeed()
        {
            float s = IsAdult ? 2.5f : 2f;
            var run = Agent != null ? Agent.RunningAction as ExpAction : null;
            if (run != null && run.Frantic && Stress > ExpTune.StressedAbove) s *= 1.3f;
            if (run is ExpActions.Flee) s *= 1.45f;
            s *= Mathf.Lerp(0.35f, 1f, Health);
            if (Starving) s *= 0.75f;
            if (Energy < 0.2f) s *= 0.7f;
            if (Dehydrated) s *= 0.75f;
            return s;
        }

        public void ShowEmote(string e, float hours)
        {
            Emote = e;
            EmoteUntil = Now + hours;
        }

        public void SetVisible(bool v)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = v;
        }

        /// <summary>Procedural look from the sim values: colour fades with dehydration and health, body shrinks when starving.</summary>
        public void Appearance()
        {
            if (_bodyMat == null) return;
            Color.RGBToHSV(_baseCol, out _, out float s, out float v);
            float sat = Mathf.Clamp01(s * 1.25f + 0.08f);
            float vit = Mathf.Clamp01(Mathf.Min(Health, 0.1f + Hydration * 1.5f));
            sat *= Mathf.Lerp(0.06f, 1f, vit);
            float val = v * Mathf.Lerp(0.75f, 1f, vit);
            if (AgeDays > ExpTune.ElderAgeDays) sat *= 0.5f;
            if (!Alive) { sat = 0.04f; val = v * 0.6f; }
            var c = Color.HSVToRGB(Hue, sat, Mathf.Clamp01(val));
            if (_bodyMat.HasProperty("_BaseColor")) _bodyMat.SetColor("_BaseColor", c);
            _bodyMat.color = c;
        }

        public float StarveLevel => Mathf.Clamp01(1f - Satiety / ExpTune.HungryBelow) * 0.45f + Mathf.Clamp01(StarveHours / 14f) * 0.55f;

        void LateUpdate()
        {
            if (World == null) return;
            // body size: age, then starvation thinning
            float age = IsAdult ? 1f : Mathf.Lerp(0.45f, 0.95f, AgeDays / ExpTune.AdultAgeDays);
            float scale = age * Mathf.Lerp(1f, 0.78f, Alive ? StarveLevel : 0.6f);
            if (Mathf.Abs(scale - _lastScale) > 0.003f) { _lastScale = scale; transform.localScale = Vector3.one * scale; }
            if (Time.frameCount % 6 == Number % 6) Appearance();
            if (!Alive || _anim == null) return;

            float t = Time.time;
            float speed = Mover.HorizontalSpeed;
            bool walking = speed > 0.2f && !Sleeping;
            float weak = 1f - Health;
            if (walking)
            {
                _phase += Time.deltaTime * 5.6f * Mathf.Clamp(speed / 1.6f, 0.6f, 1.6f);
                float wave = Mathf.Abs(Mathf.Sin(_phase * Mathf.PI));
                float hop = 0.085f * (1f - weak * 0.7f) * (Stress > 0.7f ? 1.3f : 1f);
                _anim.localPosition = new Vector3(0f, wave * hop, 0f);
                float squash = 1f - wave * 0.035f;
                var sc = _anim.localScale;
                _anim.localScale = new Vector3(sc.x * squash, sc.y * (1f + wave * 0.07f), sc.z * squash);
                _anim.localEulerAngles = new Vector3(Starving || Dehydrated ? 14f : 0f, 0f, Mathf.Sin(_phase * Mathf.PI) * (Health < 0.5f ? 9f : 0f));
                return;
            }
            _phase = 0f;
            var p = _anim.localPosition; p.x = 0f; p.z = 0f;
            float ty = 0f, tz = 0f, tx = 0f;
            if (LyingDown) { ty = -0.2f; tz = 80f; }
            else if (Sleeping) { ty = -0.08f; tz = InShelter ? 0f : 60f; }
            else if (Sitting) { ty = -0.14f; tx = 16f; }
            else if (Starving || Dehydrated) { ty = -0.04f; tx = 12f; }
            float tremble = 0f;
            if (!Sleeping && (Stress > 0.7f || Warmth < 0.35f)) tremble = Mathf.Sin(t * 47f) * 0.012f * (Warmth < 0.35f ? 2f : 1f);
            p.y = Mathf.Lerp(p.y, ty, Time.deltaTime * 6f);
            p.x = tremble;
            _anim.localPosition = p;
            var r = _anim.localEulerAngles;
            r.x = Mathf.LerpAngle(r.x, tx, Time.deltaTime * 4f);
            r.z = Mathf.LerpAngle(r.z, tz, Time.deltaTime * 3f);
            r.y = Mathf.LerpAngle(r.y, 0f, Time.deltaTime * 6f);
            _anim.localEulerAngles = r;
        }
    }
}
