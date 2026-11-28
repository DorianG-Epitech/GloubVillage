using System.Collections.Generic;
using Gloub.AI.GOAP;
using UnityEngine;

namespace Gloub.Experiment
{
    public abstract class ExpAction : GoapAction
    {
        protected readonly ExpGloub G;
        public System.Func<ExpGloub, Vector3?> Look;
        public bool Frantic;
        protected float Timer;
        protected ExpAction(ExpGloub g, string name, float cost) { G = g; Name = name; ShortLabel = name; BaseCost = cost; }
        public virtual string Activity(ExpGloub g) => Name;
        public override void ResetRuntime() { base.ResetRuntime(); Timer = 0f; }
        protected static float H(float dt) => dt * ExpTune.HoursPerSecond;
        protected ExpWorld W => G.World;

        /// <summary>Walk target next to a thing; any side counts once close enough (crowds, bushes, ponds).</summary>
        protected Vector3 Near(ExpThing t, float within)
        {
            if (t == null) return G.transform.position;
            if (t.EdgeDistance(G.transform.position) <= within) return G.transform.position;
            return W.Reachable(t, G.transform.position);
        }
    }

    public static class ExpActions
    {
        public static List<GoapAction> Build(ExpGloub g)
        {
            return new List<GoapAction>
            {
                new Eat(g), new EatHerb(g), new Search(g, Search.Kind.Food), new Search(g, Search.Kind.Water), new Search(g, Search.Kind.Shelter),
                new Drink(g), new SleepShelter(g), new SleepGround(g), new Hide(g), new WarmAtFire(g), new BuildShelter(g),
                new Chat(g), new Mate(g), new Flee(g), new Plant(g), new Rest(g), new Wander(g)
            };
        }

        // ---------------- food ----------------
        public sealed class Eat : ExpAction
        {
            ExpFood _f;
            public Eat(ExpGloub g) : base(g, "Eat", 1f) { Preconditions.Set(XF.FoodKnown, 1); Effects.Set(XF.Fed, 1); Look = x => _f != null ? _f.Pos : (Vector3?)null; }
            public override bool CheckProcedural(GoapAgent a) => G.KnowsFood;
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_f == null || !_f.HasFood) _f = G.Nearest<ExpFood>(f => f.HasFood && !f.Medicinal);
                return Near(_f, 1.3f);
            }
            public override float ArriveRadius => 0.6f;
            public override void OnEnter(GoapAgent a) { if (_f == null || !_f.HasFood) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                G.ShowEmote("nom", 0.2f);
                if (Timer < 0.4f) return false;
                Timer = 0f;
                if (_f == null || !_f.Take()) return true;
                G.Satiety = Mathf.Clamp01(G.Satiety + _f.Nutrition * (W.HasTools ? 1.25f : 1f));
                G.Hydration = Mathf.Clamp01(G.Hydration + _f.Water);
                G.FailedSearches = 0;
                return G.Satiety > 0.95f || !_f.HasFood;
            }
            public override string Activity(ExpGloub g) => _f != null && _f.Type == ElementType.FruitTree ? "Eating fruit" : "Eating berries";
            public override void OnExit(GoapAgent a) { _f = null; }
        }

        public sealed class EatHerb : ExpAction
        {
            ExpFood _f;
            public EatHerb(ExpGloub g) : base(g, "Eat herb", 1f) { Preconditions.Set(XF.HerbKnown, 1); Effects.Set(XF.Healed, 1); }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_f == null || !_f.HasFood) _f = G.Nearest<ExpFood>(f => f.HasFood && f.Medicinal);
                return Near(_f, 1.2f);
            }
            public override void OnEnter(GoapAgent a) { if (_f == null || !_f.HasFood) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                if (Timer < 0.5f) return false;
                if (_f != null && _f.Take()) { G.Cure(); G.Satiety = Mathf.Clamp01(G.Satiety + 0.1f); }
                return true;
            }
            public override string Activity(ExpGloub g) => "Eating a medicinal herb";
        }

        // ---------------- exploring ----------------
        public sealed class Search : ExpAction
        {
            public enum Kind { Food, Water, Shelter }
            readonly Kind _k;
            Vector3 _wp;
            float _spent;
            public Search(ExpGloub g, Kind k) : base(g, "Search " + k, k == Kind.Shelter ? 5f : 4f)
            {
                _k = k;
                Frantic = true;
                Effects.Set(k == Kind.Food ? XF.FoodKnown : k == Kind.Water ? XF.WaterKnown : XF.ShelterKnown, 1);
            }
            public override bool RequiresInRange => false;
            bool Found => _k == Kind.Food ? G.KnowsFood : _k == Kind.Water ? G.KnowsWater : G.KnowsShelter;
            public override void OnEnter(GoapAgent a) { _spent = 0f; _wp = W.ExploreTarget(G); }
            public override bool Perform(GoapAgent a, float dt)
            {
                if (Found) { G.FailedSearches = 0; W.Log($"{G.Label} found {(_k == Kind.Food ? "food" : _k == Kind.Water ? "water" : "a shelter")}!"); G.ShowEmote("!", 1f); return true; }
                _spent += H(dt);
                G.ShowEmote("?", 0.3f);
                if (G.Mover.HasArrived(_wp, 0.8f)) _wp = W.ExploreTarget(G);
                G.Mover.MoveTo(_wp);
                if (_spent > 2.5f)
                {
                    G.FailedSearches++;
                    G.Stress = Mathf.Clamp01(G.Stress + 0.04f);
                    HasFailed = true;
                }
                return false;
            }
            public override void OnExit(GoapAgent a) { G.Mover.StopMoving(); }
            public override string Activity(ExpGloub g) => _k == Kind.Food ? "Searching for food" : _k == Kind.Water ? "Searching for water" : "Looking for shelter";
        }

        // ---------------- water ----------------
        public sealed class Drink : ExpAction
        {
            ExpWater _w;
            public Drink(ExpGloub g) : base(g, "Drink", 1f) { Preconditions.Set(XF.WaterKnown, 1); Effects.Set(XF.Drank, 1); Look = x => _w != null ? _w.Pos : (Vector3?)null; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                _w = G.Nearest<ExpWater>(x => true);
                return Near(_w, 1.3f);
            }
            public override float ArriveRadius => 0.7f;
            public override void OnEnter(GoapAgent a) { if (_w == null) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                float h = H(dt);
                G.Hydration = Mathf.Clamp01(G.Hydration + h * 1.8f);
                G.ShowEmote("glug", 0.2f);
                G.FailedSearches = 0;
                return G.Hydration > 0.97f;
            }
            public override string Activity(ExpGloub g) => "Drinking";
        }

        // ---------------- sleep / shelter ----------------
        static bool ShouldWake(ExpGloub g, bool inShelter)
        {
            bool night = g.World.IsNight;
            if (g.Threat != null && !inShelter) return true;
            if (g.Energy > 0.98f) return true;
            if (!night && g.Energy > 0.9f) return true;
            if (g.Hydration < 0.22f && (g.KnowsWater || g.Energy > 0.5f)) return true;
            if (g.Satiety < 0.1f && (g.KnowsFood || g.Energy > 0.5f) && !g.Starving) return true;
            if (!night && g.Energy > 0.55f && (g.Satiety < 0.3f || g.Hydration < 0.35f)) return true;
            return false;
        }

        public sealed class SleepShelter : ExpAction
        {
            ExpShelter _s;
            public SleepShelter(ExpGloub g) : base(g, "Sleep in shelter", 1f) { Preconditions.Set(XF.ShelterKnown, 1); Effects.Set(XF.Rested, 1); }
            public override bool CheckProcedural(GoapAgent a) => G.InShelter || G.Nearest<ExpShelter>(s => s.Built && s.Inside.Count < s.Capacity) != null;
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_s == null) _s = G.Nearest<ExpShelter>(s => s.Built && s.Inside.Count < s.Capacity);
                return Near(_s, 1.6f);
            }
            public override void OnEnter(GoapAgent a) { if (_s == null || !W.EnterShelter(G, _s)) HasFailed = true; else G.Sleeping = true; }
            public override bool Perform(GoapAgent a, float dt) { G.ShowEmote("zZ", 0.2f); return ShouldWake(G, true); }
            public override void OnExit(GoapAgent a) { G.Sleeping = false; W.LeaveShelter(G); _s = null; }
            public override string Activity(ExpGloub g) => "Sleeping in the shelter";
        }

        public sealed class SleepGround : ExpAction
        {
            public SleepGround(ExpGloub g) : base(g, "Sleep outside", 3f) { Effects.Set(XF.Rested, 1); }
            public override bool RequiresInRange => false;
            public override void OnEnter(GoapAgent a) { G.Mover.StopMoving(); G.Sleeping = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                G.ShowEmote("zZ", 0.2f);
                // restless sleep when stressed
                if (G.Stress > 0.8f && G.Rng.NextDouble() < 0.06f * H(dt)) return true;
                return ShouldWake(G, false);
            }
            public override void OnExit(GoapAgent a) { G.Sleeping = false; }
            public override string Activity(ExpGloub g) => "Sleeping on the ground";
        }

        public sealed class Hide : ExpAction
        {
            ExpShelter _s;
            public Hide(ExpGloub g) : base(g, "Hide in shelter", 1f) { Preconditions.Set(XF.ShelterKnown, 1); Effects.Set(XF.Safe, 1); Effects.Set(XF.Warm, 1); }
            public override bool CheckProcedural(GoapAgent a) => G.InShelter || G.Nearest<ExpShelter>(s => s.Built && s.Inside.Count < s.Capacity) != null;
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_s == null) _s = G.Nearest<ExpShelter>(s => s.Built && s.Inside.Count < s.Capacity);
                return Near(_s, 1.6f);
            }
            public override void OnEnter(GoapAgent a) { if (_s == null || !W.EnterShelter(G, _s)) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                if (W.Storm || G.Threat != null) return false;
                return Timer > 1.5f && G.Stress < 0.45f || Timer > 4f;
            }
            public override void OnExit(GoapAgent a) { W.LeaveShelter(G); _s = null; }
            public override string Activity(ExpGloub g) => "Resting in the shelter";
        }

        public sealed class WarmAtFire : ExpAction
        {
            ExpFire _f;
            public WarmAtFire(ExpGloub g) : base(g, "Warm up", 1.5f) { Preconditions.Set(XF.FireKnown, 1); Effects.Set(XF.Warm, 1); Effects.Set(XF.Safe, 1); Look = x => _f != null ? _f.Pos : (Vector3?)null; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_f == null) _f = G.Nearest<ExpFire>(f => true);
                if (_f == null) return G.transform.position;
                var d = G.transform.position - _f.Pos; d.y = 0f;
                if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
                return _f.Pos + d.normalized * 1.8f;
            }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                G.Sitting = true;
                return Timer > 1.5f && G.Warmth > 0.9f && G.Stress < 0.5f || Timer > 5f;
            }
            public override void OnExit(GoapAgent a) { G.Sitting = false; _f = null; }
            public override string Activity(ExpGloub g) => "Warming up by the fire";
        }

        public sealed class BuildShelter : ExpAction
        {
            ExpShelter _s;
            public BuildShelter(ExpGloub g) : base(g, "Build shelter", 3f) { Preconditions.Set(XF.HasTools, 1); Effects.Set(XF.ShelterKnown, 1); Look = x => _s != null ? _s.Pos : (Vector3?)null; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_s == null) _s = W.ShelterSite(G);
                return Near(_s, 1.6f);
            }
            public override void OnEnter(GoapAgent a) { if (_s == null) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                _s.AddProgress(H(dt) / 10f);
                G.ShowEmote("tok tok", 0.2f);
                if (_s.Built) { G.Known.Add(_s); W.Log($"{G.Label} built a shelter!"); return true; }
                return false;
            }
            public override void OnExit(GoapAgent a) { _s = null; }
            public override string Activity(ExpGloub g) => "Building a shelter";
        }

        // ---------------- social ----------------
        public sealed class Chat : ExpAction
        {
            ExpGloub _o;
            public Chat(ExpGloub g) : base(g, "Chat", 1f) { Preconditions.Set(XF.FriendNear, 1); Effects.Set(XF.Socialized, 1); Look = x => _o != null ? _o.transform.position : (Vector3?)null; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_o == null || !_o.Alive) _o = W.ChatPartnerFor(G);
                if (_o == null) return G.transform.position;
                var d = G.transform.position - _o.transform.position; d.y = 0f;
                if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
                return _o.transform.position + d.normalized * 1.3f;
            }
            public override float ArriveRadius => 0.9f;
            public override void OnEnter(GoapAgent a) { if (_o == null || !_o.Alive || _o.Sleeping || _o.InShelter) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                float h = H(dt);
                Timer += h;
                G.ShowEmote("blabla", 0.2f);
                G.Social = Mathf.Clamp01(G.Social + h * 0.5f);
                _o.Social = Mathf.Clamp01(_o.Social + h * 0.3f);
                if (Timer > 0.8f)
                {
                    W.AddBond(G, _o, 0.12f);
                    G.LastChatHour = W.Hours;
                    return true;
                }
                return false;
            }
            public override void OnExit(GoapAgent a) { _o = null; }
            public override string Activity(ExpGloub g) => _o != null ? "Chatting with " + _o.Label.Replace("GLOUB", "Gloub") : "Chatting";
        }

        public sealed class Mate : ExpAction
        {
            ExpGloub _o;
            public Mate(ExpGloub g) : base(g, "Mate", 1f) { Preconditions.Set(XF.MateReady, 1); Effects.Set(XF.Mated, 1); Look = x => _o != null ? _o.transform.position : (Vector3?)null; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_o == null || !_o.Alive) _o = W.MateFor(G);
                if (_o == null) return G.transform.position;
                var d = G.transform.position - _o.transform.position; d.y = 0f;
                if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
                return _o.transform.position + d.normalized * 1.1f;
            }
            public override void OnEnter(GoapAgent a) { if (_o == null || W.MateFor(G) != _o) HasFailed = true; }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                G.ShowEmote("<3", 0.2f);
                if (Timer < 0.6f) return false;
                W.Conceive(G, _o);
                return true;
            }
            public override void OnExit(GoapAgent a) { _o = null; }
            public override string Activity(ExpGloub g) => "In love";
        }

        // ---------------- danger ----------------
        public sealed class Flee : ExpAction
        {
            public Flee(ExpGloub g) : base(g, "Flee", 1f) { Effects.Set(XF.Fled, 1); }
            public override bool RequiresInRange => false;
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                var t = G.Threat;
                G.ShowEmote("!!", 0.2f);
                if (t == null || Timer > 1.5f) return true;
                var away = G.transform.position - t.transform.position; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                var shelter = G.Nearest<ExpShelter>(s => s.Built);
                Vector3 dest = shelter != null && Vector3.Dot(shelter.Pos - G.transform.position, away) > -2f
                    ? shelter.Approach(G.transform.position)
                    : G.transform.position + away.normalized * 6f;
                if (shelter != null && G.Mover.HasArrived(shelter.Approach(G.transform.position), 0.8f)) { W.EnterShelter(G, shelter); return true; }
                G.Mover.MoveTo(W.ClampToWorld(dest));
                return false;
            }
            public override void OnExit(GoapAgent a) { G.Mover.StopMoving(); }
            public override string Activity(ExpGloub g) => "Fleeing!";
        }

        // ---------------- misc ----------------
        public sealed class Plant : ExpAction
        {
            Vector3 _spot;
            public Plant(ExpGloub g) : base(g, "Plant", 1f) { Preconditions.Set(XF.HasSeeds, 1); Effects.Set(XF.Planted, 1); }
            public override void ResetRuntime() { base.ResetRuntime(); _spot = Vector3.zero; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_spot == Vector3.zero) _spot = W.FreeSpot(G.transform.position, 3f, 8f);
                return _spot;
            }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                G.Sitting = true;
                if (Timer < 1f) return false;
                W.PlantBush(G, G.transform.position + G.Mover.transform.forward * -1.2f);
                G.LastPlantHour = W.Hours;
                return true;
            }
            public override void OnExit(GoapAgent a) { G.Sitting = false; }
            public override string Activity(ExpGloub g) => "Planting seeds";
        }

        public sealed class Rest : ExpAction
        {
            public Rest(ExpGloub g) : base(g, "Rest", 1f) { Effects.Set(XF.Recovered, 1); }
            public override bool RequiresInRange => false;
            public override void OnEnter(GoapAgent a) { G.Mover.StopMoving(); }
            public override bool Perform(GoapAgent a, float dt)
            {
                float h = H(dt);
                Timer += h;
                bool lie = G.Health < 0.3f || G.Energy < 0.08f;
                G.LyingDown = lie;
                G.Sitting = !lie;
                G.Energy = Mathf.Clamp01(G.Energy + h * 0.04f);
                G.ShowEmote(lie ? "x_x" : "...", 0.2f);
                return Timer > 2f;
            }
            public override void OnExit(GoapAgent a) { G.Sitting = false; G.LyingDown = false; }
            public override string Activity(ExpGloub g)
            {
                if (g.Health < 0.3f || g.Energy < 0.08f) return "Lying down, too weak to move";
                if (g.FailedSearches >= 5) return "Sitting down, losing hope";
                return "Sitting down, exhausted";
            }
        }

        public sealed class Wander : ExpAction
        {
            Vector3 _p;
            bool _looked;
            public Wander(ExpGloub g) : base(g, "Wander", 1f) { Effects.Set(XF.Idled, 1); }
            public override void ResetRuntime() { base.ResetRuntime(); _p = Vector3.zero; _looked = false; }
            public override Vector3 GetTarget(GoapAgent a)
            {
                if (_p == Vector3.zero) _p = W.FreeSpot(G.transform.position, 2f, 7f);
                return _p;
            }
            public override bool Perform(GoapAgent a, float dt)
            {
                Timer += H(dt);
                if (!_looked && Timer > 0.2f) { _looked = true; }
                return Timer > 0.5f;
            }
            public override string Activity(ExpGloub g) => g.State == ExpState.Content ? "Enjoying life" : "Looking around";
        }
    }
}
