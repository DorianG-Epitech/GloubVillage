using System;
using System.Collections.Generic;
using Gloub.AI.GOAP;
using Gloub.Life;
using Gloub.Village;
using UnityEngine;

namespace Gloub.AI
{
    /// <summary>
    /// Data-driven GOAP action: optional destination, a duration in in-game hours,
    /// begin/step/end callbacks. One instance per Gloub, so runtime state is per agent.
    /// </summary>
    public sealed class LifeAction : GoapAction
    {
        public readonly GloubVillager V;
        public Func<GloubVillager, Vector3?> PickTarget;
        public bool DynamicTarget;
        public Func<GloubVillager, bool> Can;
        public Func<GloubVillager, float> CostFn;
        public Func<GloubVillager, float> Duration;
        public Action<LifeAction, GloubVillager> Begin;
        public Func<LifeAction, GloubVillager, float, bool> Step;
        public Action<LifeAction, GloubVillager, bool> End;
        public Func<GloubVillager, Vector3?> Look;
        public Func<GloubVillager, string> LabelFn;
        public float Radius = 1.0f;
        public bool InsideHome;

        public float Elapsed;
        public object Data;
        Vector3? _target;
        bool _picked, _completed;
        float _dur;

        public LifeAction(GloubVillager v, string name, string label)
        {
            V = v;
            Name = name;
            ShortLabel = label;
        }

        public LifeAction Pre(string k, int val = 1) { Preconditions.Set(k, val); return this; }
        public LifeAction Eff(string k, int val = 1) { Effects.Set(k, val); return this; }

        public override bool RequiresInRange => _target.HasValue;
        public override float ArriveRadius => Radius;

        public override float GetCost(GoapAgent agent) => Mathf.Max(0.05f, CostFn != null ? CostFn(V) : BaseCost);
        public override bool CheckProcedural(GoapAgent agent) => Can == null || Can(V);

        public override void ResetRuntime()
        {
            base.ResetRuntime();
            Elapsed = 0f;
            _picked = false;
            _completed = false;
            _target = null;
            Data = null;
        }

        public override Vector3 GetTarget(GoapAgent agent)
        {
            if (!_picked || DynamicTarget)
            {
                _target = PickTarget != null ? PickTarget(V) : null;
                _picked = true;
            }
            return _target ?? V.transform.position;
        }

        public override void OnEnter(GoapAgent agent)
        {
            _dur = Duration != null ? Duration(V) : 0.3f;
            if (InsideHome && V.Home != null) V.EnterHouse(V.Home);
            Begin?.Invoke(this, V);
            if (LabelFn != null) ShortLabel = LabelFn(V);
        }

        public override bool Perform(GoapAgent agent, float dt)
        {
            float h = dt * Tune.HoursPerSecond;
            Elapsed += h;
            bool early = Step != null && Step(this, V, h);
            if (HasFailed) return false;
            if (early || Elapsed >= _dur)
            {
                _completed = true;
                return true;
            }
            return false;
        }

        public override void OnExit(GoapAgent agent)
        {
            End?.Invoke(this, V, _completed);
            if (InsideHome) V.ExitHouse();
            V.LastActivity = Name;
        }

        public void Fail() => HasFailed = true;
    }

    public static class LifeActions
    {
        static float Lerp(float a, float b, float t) => Mathf.Lerp(a, b, t);

        public static List<GoapAction> Build(GloubVillager v)
        {
            var list = new List<GoapAction>(32);
            var vc = v.Village;
            LifeAction A(string n, string label) { var a = new LifeAction(v, n, label); list.Add(a); return a; }
            Vector3? PlacePt(GloubVillager g, PlaceType t)
            {
                var p = vc.Place(t, g.Pos);
                return p != null ? p.RandomPoint(g.Rng) : (Vector3?)null;
            }
            Vector3? PlaceCenter(GloubVillager g, PlaceType t)
            {
                var p = vc.Place(t, g.Pos);
                return p != null ? p.transform.position : (Vector3?)null;
            }

            // ---------------- food
            var eat = A("Manger à la taverne", "mange à la taverne").Pre(F.CanBuyFood).Eff(F.Fed);
            eat.PickTarget = g => PlacePt(g, PlaceType.Taverne);
            eat.CostFn = g => 1f + g.DistCost(vc.PlacePos(PlaceType.Taverne, g.Pos)) + (g.Traits.Has(Quirk.Avare) ? 0.8f : 0f);
            eat.Duration = g => 0.45f;
            eat.Look = g => PlaceCenter(g, PlaceType.Taverne);
            eat.Radius = 1.4f;
            eat.End = (a, g, ok) => { if (ok) vc.Society.EatAtTavern(g); };

            var pick = A("Cueillir", "cueille un fruit").Pre(F.FruitAvail).Eff(F.HasFruit);
            pick.PickTarget = g => { var b = vc.NearestStockedBush(g.Pos); return b != null ? b.ApproachPoint : (Vector3?)null; };
            pick.Can = g => vc.NearestStockedBush(g.Pos) != null;
            pick.CostFn = g => { var b = vc.NearestStockedBush(g.Pos); return b == null ? 9f : 1.6f + g.DistCost(b.ApproachPoint); };
            pick.Duration = g => 0.15f;
            pick.Radius = 1.1f;
            pick.Begin = (a, g) => { var b = vc.BushNear(g.Pos, 1.6f); if (b == null || !b.TryPick()) a.Fail(); };
            pick.End = (a, g, ok) => { if (ok) g.HasFruitInHand = true; };

            var eatFruit = A("Manger un fruit", "croque un fruit").Pre(F.HasFruit).Eff(F.Fed).Eff(F.HasFruit, 0);
            eatFruit.BaseCost = 0.3f;
            eatFruit.Duration = g => 0.15f;
            eatFruit.End = (a, g, ok) =>
            {
                if (!ok) return;
                g.HasFruitInHand = false;
                g.Needs[Need.Faim] += 0.42f;
                g.Think(a.Data as string == "poisson" ? "poisson" : "fruit");
            };

            var steal = A("Voler à manger", "chaparde au grenier").Eff(F.HasFruit);
            steal.Can = g => g.WillSteal && vc.Society.FoodTotal >= 1f;
            steal.CostFn = g => 3.5f + (g.Traits.A + g.Traits.C) * 4f + g.DistCost(vc.PlacePos(PlaceType.Grenier, g.Pos));
            steal.PickTarget = g => PlacePt(g, PlaceType.Grenier);
            steal.Duration = g => 0.15f;
            steal.Radius = 1.4f;
            steal.End = (a, g, ok) => { if (ok) vc.Society.Steal(g); };

            var fish = A("Pêcher", "pêche à l'étang").Eff(F.HasFruit).Eff(F.Entertained);
            fish.Can = g => g.IsAdult || g.Stage == LifeStage.Ado;
            fish.CostFn = g => Lerp(3.4f, 1.5f, g.Traits.C) + (g.Traits.Has(Quirk.Solitaire) ? -0.4f : 0f) + g.DistCost(vc.PlacePos(PlaceType.Etang, g.Pos));
            fish.PickTarget = g => PlacePt(g, PlaceType.Etang);
            fish.Look = g => PlaceCenter(g, PlaceType.Etang);
            fish.Duration = g => 1.1f;
            fish.Radius = 1.2f;
            fish.End = (a, g, ok) =>
            {
                if (!ok) return;
                g.Needs[Need.Amusement] += 0.5f;
                g.Needs[Need.Confort] += 0.1f;
                if (g.Rng.NextDouble() < 0.55 + g.Traits.C * 0.3)
                {
                    g.HasFruitInHand = true;
                    eatFruit.Data = "poisson";
                }
            };

            var drink = A("Boire", "boit au puits").Eff(F.Drank);
            drink.PickTarget = g => { var w = vc.NearestWater(g.Pos); return w != null ? w.ApproachPoint : (Vector3?)null; };
            drink.CostFn = g => { var w = vc.NearestWater(g.Pos); return w == null ? 9f : 1f + g.DistCost(w.ApproachPoint); };
            drink.Look = g => { var w = vc.NearestWater(g.Pos); return w != null ? w.transform.position : (Vector3?)null; };
            drink.Duration = g => 0.12f;
            drink.Radius = 1.2f;
            drink.End = (a, g, ok) => { if (ok) g.Needs[Need.Soif] = 1f; };

            // ---------------- sleep / hygiene / comfort
            var sleep = A("Dormir à la maison", "dort").Pre(F.HasHome).Eff(F.Rested);
            sleep.PickTarget = g => g.Home != null ? g.Home.ApproachPoint : (Vector3?)null;
            sleep.CostFn = g => 1f + (g.Home != null ? g.DistCost(g.Home.ApproachPoint) * 0.5f : 0f);
            sleep.Duration = g => 12f;
            sleep.InsideHome = true;
            sleep.Radius = 1.0f;
            sleep.Begin = (a, g) => g.Sleeping = true;
            sleep.Step = (a, g, h) => SleepStep(g, a);
            sleep.End = (a, g, ok) =>
            {
                g.Sleeping = false;
                if (a.Elapsed > 4f)
                {
                    if (g.Rng.NextDouble() < g.Traits.N * 0.25f) g.Think("cauchemar");
                    else if (g.Needs[Need.Energie] > 0.9f) g.Think("bien_dormi");
                }
            };

            var sleepOut = A("Dormir dehors", "dort dehors").Eff(F.Rested);
            sleepOut.CostFn = g => g.Home != null && g.Home.Built ? 12f : 5f;
            sleepOut.PickTarget = g => vc.PlazaPoint(g.Rng, 4.5f, 7f);
            sleepOut.Duration = g => 12f;
            sleepOut.Begin = (a, g) => g.Sleeping = true;
            sleepOut.Step = (a, g, h) => SleepStep(g, a);
            sleepOut.End = (a, g, ok) => { g.Sleeping = false; if (a.Elapsed > 3f) g.Think("dormi_dehors"); };

            var wash = A("Se laver", "se lave à l'étang").Eff(F.Clean);
            wash.PickTarget = g => PlacePt(g, PlaceType.Etang);
            wash.CostFn = g => 1f + g.DistCost(vc.PlacePos(PlaceType.Etang, g.Pos));
            wash.Duration = g => 0.35f;
            wash.Radius = 1.3f;
            wash.End = (a, g, ok) => { if (ok) { g.Needs[Need.Hygiene] = 1f; g.Needs[Need.Confort] += 0.1f; } };

            var washWell = A("Se débarbouiller", "se débarbouille au puits").Eff(F.Clean);
            washWell.PickTarget = g => { var w = vc.NearestWater(g.Pos); return w != null ? w.ApproachPoint : (Vector3?)null; };
            washWell.CostFn = g => { var w = vc.NearestWater(g.Pos); return w == null ? 9f : 1.6f + g.DistCost(w.ApproachPoint); };
            washWell.Duration = g => 0.25f;
            washWell.Radius = 1.2f;
            washWell.End = (a, g, ok) => { if (ok) g.Needs[Need.Hygiene] += 0.7f; };

            var relax = A("Se reposer chez soi", "se repose chez soi").Pre(F.HasHome).Eff(F.Comforted);
            relax.PickTarget = g => g.Home != null ? g.Home.ApproachPoint : (Vector3?)null;
            relax.CostFn = g => 1f + (g.Home != null ? g.DistCost(g.Home.ApproachPoint) : 0f);
            relax.InsideHome = true;
            relax.Duration = g => 1f;
            relax.End = (a, g, ok) => { if (ok) { g.Needs[Need.Confort] += 0.6f; g.Needs[Need.Energie] += 0.05f; } };

            var bench = A("S'asseoir près du feu", "se pose près du feu").Eff(F.Comforted);
            bench.CostFn = g => 2.2f + g.DistCost(vc.PlazaPos);
            bench.PickTarget = g => vc.PlazaPoint(g.Rng, 2.4f, 3.6f);
            bench.Look = g => vc.PlazaPos;
            bench.Duration = g => 0.7f;
            bench.End = (a, g, ok) => { if (ok) { g.Needs[Need.Confort] += 0.4f; if (vc.Clock.Season == 3) g.Needs[Need.Confort] += 0.2f; } };

            // ---------------- work / school / purpose
            var work = A("Travailler", "travaille").Eff(F.Worked);
            work.Can = g => g.HasRealJob;
            work.PickTarget = g => vc.Society.WorkTarget(g);
            work.Look = g => vc.Society.WorkLook(g);
            work.LabelFn = g => vc.Society.WorkLabel(g);
            work.Duration = g => g.Job == Job.Garde ? 1.5f : 3f;
            work.Radius = 1.3f;
            work.Step = (a, g, h) => vc.Society.DoWork(g, h);

            var school = A("École", "est à l'école").Eff(F.Studied);
            school.Can = g => g.IsChild;
            school.PickTarget = g => PlacePt(g, PlaceType.Ecole);
            school.Look = g => PlaceCenter(g, PlaceType.Ecole);
            school.Duration = g => 2f;
            school.Radius = 1.6f;
            school.Step = (a, g, h) => vc.Society.Study(g, h);

            var volunteer = A("Donner un coup de main", "donne un coup de main").Eff(F.Accomplished);
            volunteer.PickTarget = g => PlacePt(g, PlaceType.Champ);
            volunteer.CostFn = g => 1f + g.DistCost(vc.PlacePos(PlaceType.Champ, g.Pos));
            volunteer.Duration = g => 1.2f;
            volunteer.Radius = 1.6f;
            volunteer.Step = (a, g, h) => { vc.Society.Volunteer(g, h); return false; };

            // ---------------- social
            var social = A("Discuter", "discute").Eff(F.Socialized);
            social.Can = g => (g.SocialTarget = vc.Society.ChooseSocialPartner(g)) != null;
            social.CostFn = g => Lerp(2.2f, 0.8f, g.Traits.E) + (g.SocialTarget != null ? g.DistCost(g.SocialTarget.Pos) : 2f);
            social.DynamicTarget = true;
            social.PickTarget = g => g.SocialTarget != null && g.SocialTarget.Alive && !g.SocialTarget.Inside ? g.SocialTarget.Pos + (g.Pos - g.SocialTarget.Pos).normalized * 1.3f : (Vector3?)null;
            social.Radius = 1.7f;
            social.Duration = g => 3f;
            social.Look = g => g.SocialTarget != null ? g.SocialTarget.Pos : (Vector3?)null;
            social.Begin = (a, g) => { a.Data = Interactions.TryStart(g, g.SocialTarget, null); if (a.Data == null) a.Fail(); };
            social.Step = (a, g, h) => Interactions.StepInteraction(a.Data as Interaction, g);
            social.LabelFn = g => "discute";
            social.End = (a, g, ok) => Interactions.Finish(a.Data as Interaction, ok);

            var dream = A("Rêvasser", "rêvasse seul").Eff(F.Socialized);
            dream.CostFn = g => Lerp(1.2f, 6f, g.Traits.E) * (g.Traits.Has(Quirk.Solitaire) ? 0.6f : 1f);
            dream.PickTarget = g => vc.QuietSpot(g);
            dream.Duration = g => 0.6f;
            dream.End = (a, g, ok) => { if (ok) g.Needs[Need.Social] += Lerp(0.45f, 0.15f, g.Traits.E); };

            var date = A("Rendez-vous galant", "rejoint son amour").Eff(F.Dated);
            date.Can = g => g.Partner != null && g.Partner.Alive && Interactions.Available(g.Partner, g);
            date.CostFn = g => 1f + (g.Partner != null ? g.DistCost(g.Partner.Pos) : 3f);
            date.DynamicTarget = true;
            date.PickTarget = g => g.Partner != null && !g.Partner.Inside ? g.Partner.Pos + (g.Pos - g.Partner.Pos).normalized * 1.2f : (g.Home != null ? g.Home.ApproachPoint : (Vector3?)null);
            date.Radius = 1.7f;
            date.Duration = g => 3f;
            date.Look = g => g.Partner != null ? g.Partner.Pos : (Vector3?)null;
            date.Begin = (a, g) => { a.Data = Interactions.TryStart(g, g.Partner, Interactions.Kind.RendezVous); if (a.Data == null) a.Fail(); };
            date.Step = (a, g, h) => Interactions.StepInteraction(a.Data as Interaction, g);
            date.End = (a, g, ok) => { Interactions.Finish(a.Data as Interaction, ok); g.LastDateHour = g.Now; };

            var care = A("S'occuper du bébé", "s'occupe du bébé").Eff(F.CaredChild);
            care.Can = g => g.CareTarget != null && g.CareTarget.Alive;
            care.CostFn = g => 1f + (g.CareTarget != null ? g.DistCost(g.CareTarget.Pos) : 0f);
            care.DynamicTarget = true;
            care.PickTarget = g => g.CareTarget == null ? (Vector3?)null : g.CareTarget.Inside && g.CareTarget.InsideHouse != null ? g.CareTarget.InsideHouse.ApproachPoint : g.CareTarget.Pos + (g.Pos - g.CareTarget.Pos).normalized * 0.9f;
            care.Radius = 1.3f;
            care.Duration = g => 0.35f;
            care.Look = g => g.CareTarget != null ? g.CareTarget.Pos : (Vector3?)null;
            care.Begin = (a, g) => g.ShowEmote("♥", new Color(1f, 0.55f, 0.7f), 0.35f);
            care.End = (a, g, ok) => { if (ok) vc.Society.CareForBaby(g, g.CareTarget); g.CareTarget = null; };

            // ---------------- fun
            var dance = A("Danser au feu de camp", "danse au feu de camp").Eff(F.Entertained);
            dance.CostFn = g => Lerp(3.2f, 1.1f, g.Traits.E) * (g.Traits.Has(Quirk.Fetard) ? 0.6f : 1f) + g.DistCost(vc.PlazaPos);
            dance.PickTarget = g => vc.PlazaPoint(g.Rng, 2.2f, 3.8f);
            dance.Look = g => vc.PlazaPos;
            dance.Duration = g => 0.8f;
            dance.End = (a, g, ok) => { if (ok) { g.Needs[Need.Amusement] += 0.5f; g.Needs[Need.Social] += 0.1f; g.Think("danse"); } };

            var contemplate = A("Contempler", "contemple le paysage").Eff(F.Entertained);
            contemplate.CostFn = g => Lerp(1.3f, 2.6f, g.Traits.E) + g.DistCost(vc.PlacePos(PlaceType.Etang, g.Pos)) * 0.6f;
            contemplate.PickTarget = g => g.Rng.NextDouble() < 0.5 ? PlacePt(g, PlaceType.Etang) : vc.PlazaPoint(g.Rng, 2.5f, 3.6f);
            contemplate.Duration = g => 0.8f;
            contemplate.End = (a, g, ok) => { if (ok) { g.Needs[Need.Amusement] += 0.45f; g.Needs[Need.Confort] += 0.15f; g.Think("contemple"); } };

            var explore = A("Se balader", "se balade").Eff(F.Entertained);
            explore.CostFn = g => Lerp(3f, 1.2f, g.Traits.O) * (g.Traits.Has(Quirk.Curieux) ? 0.7f : 1f);
            explore.PickTarget = g => vc.RandomWanderPoint(g.Pos, Lerp(1.5f, 3.2f, g.Traits.O));
            explore.Duration = g => 0.4f;
            explore.End = (a, g, ok) => { if (ok) { g.Needs[Need.Amusement] += 0.5f; g.Think("balade"); } };

            var bar = A("Boire un verre", "boit un verre à la taverne").Eff(F.Entertained);
            bar.Can = g => g.IsAdult && g.Money >= Tune.DrinkPrice;
            bar.CostFn = g => Lerp(3f, 1.3f, g.Traits.E) * (g.Traits.Has(Quirk.Fetard) ? 0.55f : 1f) * (g.Traits.Has(Quirk.Avare) ? 2f : 1f) + g.DistCost(vc.PlacePos(PlaceType.Taverne, g.Pos));
            bar.PickTarget = g => PlacePt(g, PlaceType.Taverne);
            bar.Look = g => PlaceCenter(g, PlaceType.Taverne);
            bar.Radius = 1.4f;
            bar.Duration = g => 0.8f;
            bar.End = (a, g, ok) => { if (ok) vc.Society.HaveDrink(g); };

            var play = A("Jouer", "joue").Eff(F.Entertained);
            play.Can = g => g.IsChild;
            play.BaseCost = 0.8f;
            play.PickTarget = g => vc.PlazaPoint(g.Rng, 4f, 7.5f);
            play.Duration = g => 0.9f;
            play.End = (a, g, ok) => { if (ok) { g.Needs[Need.Amusement] += 0.6f; g.Needs[Need.Social] += 0.15f; g.Think("joue"); } };

            var read = A("Bouquiner chez soi", "bouquine chez soi").Pre(F.HasHome).Eff(F.Entertained).Eff(F.Comforted);
            read.CostFn = g => Lerp(1.4f, 3.2f, g.Traits.E) + (g.Home != null ? g.DistCost(g.Home.ApproachPoint) : 0f);
            read.PickTarget = g => g.Home != null ? g.Home.ApproachPoint : (Vector3?)null;
            read.InsideHome = true;
            read.Duration = g => 1f;
            read.End = (a, g, ok) => { if (ok) { g.Needs[Need.Amusement] += 0.45f; g.Needs[Need.Confort] += 0.4f; } };

            // ---------------- grief / events / health
            var mourn = A("Se recueillir", "se recueille sur une tombe").Eff(F.Mourned);
            mourn.Can = g => vc.Society.GraveToVisit(g) != null;
            mourn.PickTarget = g => { var t = vc.Society.GraveToVisit(g); return t != null ? t.transform.position + t.transform.forward * 1.1f : (Vector3?)null; };
            mourn.Look = g => { var t = vc.Society.GraveToVisit(g); return t != null ? t.transform.position : (Vector3?)null; };
            mourn.Duration = g => 0.6f;
            mourn.Radius = 1.2f;
            mourn.End = (a, g, ok) => { if (ok) vc.Society.Mourned(g); };

            var attend = A("Participer à l'événement", "participe à l'événement").Eff(F.Attended);
            attend.Can = g => vc.Society.EventFor(g) != null;
            attend.PickTarget = g => { var e = vc.Society.EventFor(g); return e != null ? e.PointFor(g) : (Vector3?)null; };
            attend.Look = g => { var e = vc.Society.EventFor(g); return e != null ? e.Center : (Vector3?)null; };
            attend.LabelFn = g => { var e = vc.Society.EventFor(g); return e != null ? e.Label : "participe"; };
            attend.Radius = 1.6f;
            attend.Duration = g => 8f;
            attend.Begin = (a, g) => { var e = vc.Society.EventFor(g); a.Data = e; e?.Arrive(g); };
            attend.Step = (a, g, h) => { var e = a.Data as VillageEvent; return e == null || e.Over; };

            var heal = A("Aller se faire soigner", "se fait soigner").Eff(F.Healed);
            heal.PickTarget = g => PlacePt(g, PlaceType.Infirmerie);
            heal.Look = g => PlaceCenter(g, PlaceType.Infirmerie);
            heal.Duration = g => 2.5f;
            heal.Radius = 1.6f;
            heal.Step = (a, g, h) => vc.Society.Heal(g, h);

            var crisis = A("Craquer", "craque").Eff(F.BreakDone);
            crisis.DynamicTarget = true;
            crisis.PickTarget = g => vc.Society.BreakTarget(g, crisis);
            crisis.LabelFn = g => FR.BreakName(g.Mind.Break);
            crisis.Duration = g => 24f;
            crisis.Radius = 1.6f;
            crisis.Begin = (a, g) => vc.Society.BeginBreakAction(g, a);
            crisis.Step = (a, g, h) => vc.Society.StepBreak(g, a, h);
            crisis.End = (a, g, ok) => vc.Society.EndBreakAction(g, a, ok);

            var intervene = A("Intervenir", "sépare une bagarre").Eff(F.Intervened);
            intervene.Can = g => g.InterveneTarget != null;
            intervene.DynamicTarget = true;
            intervene.PickTarget = g => g.InterveneTarget != null ? g.InterveneTarget.Pos : (Vector3?)null;
            intervene.Radius = 2.0f;
            intervene.Duration = g => 0.1f;
            intervene.End = (a, g, ok) => { if (ok) Interactions.StopFight(g.InterveneTarget, g); g.InterveneTarget = null; };

            var wander = A("Flâner", "flâne").Eff(F.Idled);
            wander.PickTarget = g => vc.RandomWanderPoint(g.Pos, 1f);
            wander.Duration = g => 0.3f;

            return list;
        }

        static bool SleepStep(GloubVillager g, LifeAction a)
        {
            var c = g.Village.Clock;
            float e = g.Needs[Need.Energie];
            bool night = c.Hour >= 21f || c.Hour < 6.5f;
            if (e >= 0.99f && !night) return true;
            if (!night && e > 0.75f && a.Elapsed > 1f) return true;
            if (a.Elapsed > 1.5f && (g.Needs[Need.Faim] < 0.12f || g.Needs[Need.Soif] < 0.1f)) return true;
            return false;
        }
    }
}
