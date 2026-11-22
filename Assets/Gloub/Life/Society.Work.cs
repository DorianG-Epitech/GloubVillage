using System.Collections.Generic;
using System.Linq;
using Gloub.AI;
using Gloub.Village;
using UnityEngine;

namespace Gloub.Life
{
    public sealed partial class Society
    {
        static readonly Job[] Jobs = { Job.Fermier, Job.Cueilleur, Job.Cuisinier, Job.Batisseur, Job.Marchand, Job.Garde, Job.Enseignant, Job.Guerisseur };

        // =============== jobs ===============

        public float Aptitude(GloubVillager v, Job j)
        {
            var t = v.Traits;
            float a = 0f;
            switch (j)
            {
                case Job.Fermier: a = t.C * 0.6f + (1f - t.O) * 0.2f + (t.Has(Quirk.Travailleur) ? 0.2f : 0f); break;
                case Job.Cueilleur: a = 0.2f + t.O * 0.3f + t.E * 0.1f + (t.Has(Quirk.Curieux) ? 0.15f : 0f); break;
                case Job.Cuisinier: a = t.O * 0.4f + t.C * 0.3f + (t.Has(Quirk.Gourmand) ? 0.3f : 0f); break;
                case Job.Batisseur: a = t.C * 0.5f + (1f - t.N) * 0.3f - (t.Has(Quirk.Maladroit) ? 0.2f : 0f); break;
                case Job.Marchand: a = t.E * 0.6f + (1f - t.A) * 0.1f + (t.Has(Quirk.Avare) ? 0.2f : 0f) + (t.Has(Quirk.Bavard) ? 0.2f : 0f); break;
                case Job.Garde: a = t.C * 0.3f + (1f - t.A) * 0.3f + (1f - t.N) * 0.3f + (t.Has(Quirk.Colerique) ? 0.1f : 0f) - (t.Has(Quirk.Timide) ? 0.2f : 0f); break;
                case Job.Enseignant: a = t.A * 0.4f + t.O * 0.3f + t.E * 0.2f + (t.Has(Quirk.Curieux) ? 0.2f : 0f) + v.Education * 0.02f; break;
                case Job.Guerisseur: a = t.A * 0.5f + t.C * 0.3f + v.Education * 0.015f; break;
            }
            return Mathf.Clamp01(a);
        }

        Dictionary<Job, int> JobTargets()
        {
            int pop = People.Count;
            int kids = People.Count(p => p.IsChild && p.Age >= 4f);
            float demand = pop * 2.5f;
            float perFarmer = 3.0f * 6f * Clock.SeasonYield;
            float stockDays = FoodTotal / Mathf.Max(1f, demand);
            int homeless = People.Count(p => p.Stage != LifeStage.Bebe && (p.Home == null || !p.Home.Built));
            var t = new Dictionary<Job, int>
            {
                [Job.Fermier] = Mathf.Max(1, Mathf.CeilToInt(demand / perFarmer * (stockDays < 2f ? 1.35f : stockDays > 6f ? 0.8f : 1.05f))),
                [Job.Cueilleur] = 1 + pop / 30,
                [Job.Cuisinier] = 1 + pop / 22,
                [Job.Batisseur] = Project != null || homeless > 0 ? 2 + pop / 30 : 1,
                [Job.Marchand] = 1 + pop / 35,
                [Job.Garde] = 1 + pop / 25 + (Chief != null && Chief.Traits.C > 0.65f ? 1 : 0),
                [Job.Enseignant] = kids > 0 ? 1 + kids / 12 : 0,
                [Job.Guerisseur] = 1 + pop / 30,
            };
            return t;
        }

        public void AssignJobs()
        {
            var targets = JobTargets();
            var count = new Dictionary<Job, int>();
            foreach (var j in Jobs) count[j] = 0;
            var free = new List<GloubVillager>();
            foreach (var p in People)
            {
                if (!p.Alive) continue;
                if (p.IsChild) { p.Job = Job.Ecolier; continue; }
                if (p.Stage == LifeStage.Bebe) { p.Job = Job.Aucun; continue; }
                if (p.Age >= Tune.RetireAge)
                {
                    if (p.Job != Job.Retraite && p.Job != Job.Chef) { p.Job = Job.Retraite; p.Think("retraite"); Log(LogCat.Travail, $"{p.FirstName} prend sa retraite."); }
                    continue;
                }
                if (p.IsChief) { p.Job = Job.Chef; continue; }
                if (p.Job == Job.Chef || p.Job == Job.Retraite || p.Job == Job.Ecolier) p.Job = Job.Aucun;
                if (p.Job != Job.Aucun && count.ContainsKey(p.Job))
                {
                    if (count[p.Job] >= targets[p.Job] + 1) { p.Job = Job.Aucun; free.Add(p); }
                    else count[p.Job]++;
                }
                else free.Add(p);
            }
            // Fill the worst shortages first with the most suited free Gloubs.
            for (int guard = 0; guard < 200 && free.Count > 0; guard++)
            {
                Job need = Job.Aucun; float worst = 0f;
                foreach (var j in Jobs)
                {
                    int tgt = targets[j];
                    if (tgt <= 0) continue;
                    float shortage = (tgt - count[j]) / (float)tgt;
                    if (shortage > worst) { worst = shortage; need = j; }
                }
                if (need == Job.Aucun) break;
                GloubVillager pick = null; float bs = float.NegativeInfinity;
                foreach (var p in free)
                {
                    float s = Aptitude(p, need) + p.Skills[(int)need] * 0.08f + (float)Rng.NextDouble() * 0.15f;
                    if (s > bs) { bs = s; pick = p; }
                }
                if (pick == null) break;
                free.Remove(pick);
                count[need]++;
                if (pick.Job != need)
                {
                    pick.Job = need;
                    pick.Think("nouveau_metier");
                    Log(LogCat.Travail, $"{pick.FirstName} devient {FR.JobName(need, pick.Sex).ToLowerInvariant()}.");
                }
            }
            // Food emergency: everyone left helps in the fields.
            foreach (var p in free)
            {
                if (FoodTotal < People.Count * 1.5f) { p.Job = Job.Fermier; Log(LogCat.Travail, $"Pénurie : {p.FirstName} est envoyé{(p.Sex == Sex.Femme ? "e" : "")} aux champs."); }
                else if (p.Job != Job.Aucun) { }
                else if (Rng.NextDouble() < 0.3) p.Think("pas_de_travail");
            }
        }

        void PaySalaries()
        {
            int paid = 0; float total = 0f;
            foreach (var p in People)
            {
                if (!p.HasRealJob || p.HoursWorkedToday < 0.5f) continue;
                float s = Salary * (0.7f + p.Skill * 0.06f) * Mathf.Clamp01(p.HoursWorkedToday / 6f) * (p.Job == Job.Chef ? 1.5f : 1f);
                if (Treasury < s) s = Mathf.Max(0f, Treasury);
                Treasury -= s;
                p.Money += s;
                total += s; paid++;
            }
            // Retirees get a small pension, generous members share with the poor.
            foreach (var p in People)
            {
                if (p.Job == Job.Retraite && Treasury > 20f) { p.Money += 1.5f; Treasury -= 1.5f; }
                if (p.Traits.Has(Quirk.Genereux) && p.Money > 25f)
                {
                    GloubVillager poor = null;
                    foreach (var o in People) if (o.IsAdult && o.Money < 3f && p.Opinion(o) > 0f && (poor == null || o.Money < poor.Money)) poor = o;
                    if (poor != null) { p.Money -= 6f; poor.Money += 6f; poor.AddOpinion(p, 8f); p.Think("aide", poor); }
                }
            }
            if (Treasury <= 1f) Log(LogCat.Politique, "Les caisses du village sont vides : salaires impayés !");
        }

        public Vector3? WorkTarget(GloubVillager v)
        {
            var r = v.Rng;
            switch (v.Job)
            {
                case Job.Fermier:
                    var fields = V.PlacesOf(PlaceType.Champ);
                    return fields.Count > 0 ? fields[v.Id % fields.Count].RandomPoint(r) : (Vector3?)null;
                case Job.Cueilleur:
                    var b = V.NearestStockedBush(v.Pos);
                    if (b != null) return b.ApproachPoint;
                    return V.PlacePt(PlaceType.Champ, v.Pos, r);
                case Job.Cuisinier: return V.PlacePt(PlaceType.Taverne, v.Pos, r);
                case Job.Batisseur:
                    if (Project != null) return Project.ApproachPoint + new Vector3((float)r.NextDouble() * 2f - 1f, 0f, (float)r.NextDouble() * 2f - 1f);
                    return V.PlacePt(PlaceType.Atelier, v.Pos, r);
                case Job.Marchand: return V.PlacePt(PlaceType.Marche, v.Pos, r);
                case Job.Garde:
                    if (r.NextDouble() < 0.3) return V.PlacePt(PlaceType.PosteDeGarde, v.Pos, r);
                    return V.RandomVillagePoint(r);
                case Job.Enseignant: return V.PlacePt(PlaceType.Ecole, v.Pos, r);
                case Job.Guerisseur: return V.PlacePt(PlaceType.Infirmerie, v.Pos, r);
                case Job.Chef: return V.PlacePt(PlaceType.Mairie, v.Pos, r);
            }
            return null;
        }

        public Vector3? WorkLook(GloubVillager v)
        {
            switch (v.Job)
            {
                case Job.Cueilleur: var b = V.BushNear(v.Pos, 2f); return b != null ? b.transform.position : (Vector3?)null;
                case Job.Batisseur: return Project != null ? Project.transform.position : (Vector3?)null;
                case Job.Cuisinier: return V.PlacePos(PlaceType.Taverne, v.Pos);
                case Job.Marchand: return V.PlacePos(PlaceType.Marche, v.Pos);
                case Job.Enseignant: return V.PlacePos(PlaceType.Ecole, v.Pos);
                case Job.Chef: return V.PlacePos(PlaceType.Mairie, v.Pos);
            }
            return null;
        }

        public string WorkLabel(GloubVillager v)
        {
            switch (v.Job)
            {
                case Job.Fermier: return "cultive les champs";
                case Job.Cueilleur: return "cueille des baies";
                case Job.Cuisinier: return "cuisine à la taverne";
                case Job.Batisseur: return Project != null ? "construit une maison" : "bricole à l'atelier";
                case Job.Marchand: return "tient le marché";
                case Job.Garde: return "monte la garde";
                case Job.Enseignant: return "fait la classe";
                case Job.Guerisseur: return "soigne à l'infirmerie";
                case Job.Chef: return "dirige le village";
            }
            return "travaille";
        }

        public bool DoWork(GloubVillager v, float h)
        {
            float prod = v.Productivity;
            float foodBefore = FoodRaw;
            if ((int)v.Job < WorkH.Length) WorkH[(int)v.Job] += h;
            v.HoursWorkedToday += h;
            v.HoursWorkedTotal += h;
            v.AddSkill(v.Job, h);
            v.Needs[Need.Accomplissement] += 0.14f * h * (0.6f + Aptitude(v, v.Job));
            v.Needs[Need.Energie] -= 0.012f * h;
            bool done = false;
            switch (v.Job)
            {
                case Job.Fermier:
                    FoodRaw += 3.0f * prod * Clock.SeasonYield * h;
                    v.Needs[Need.Hygiene] -= 0.03f * h;
                    break;
                case Job.Cueilleur:
                    var b = V.BushNear(v.Pos, 1.8f);
                    if (b == null || !b.HasFruit) { done = true; break; }
                    if (v.Rng.NextDouble() < h * 4f * prod && b.TryPick()) FoodRaw += 1.2f;
                    break;
                case Job.Cuisinier:
                    float cook = Mathf.Min(FoodRaw, 3.5f * prod * h);
                    if (Meals < People.Count * 1.2f) { FoodRaw -= cook; Meals += cook * 1.1f; }
                    break;
                case Job.Batisseur:
                    if (Project != null && v.Dist(Project.ApproachPoint) < 4f)
                    {
                        Project.SetProgress(Project.Progress + prod * h / Tune.HouseBuildHours);
                        if (Project.Built) FinishProject();
                    }
                    v.Needs[Need.Hygiene] -= 0.03f * h;
                    break;
                case Job.Marchand:
                    Treasury += 2.6f * prod * h;
                    if (FoodTotal < People.Count * 1.2f && Treasury > 25f)
                    {
                        float imp = Mathf.Min(6f * h, (Treasury - 20f) / 2f);
                        Treasury -= imp * 2f; FoodRaw += imp;
                    }
                    break;
                case Job.Chef:
                    v.Prestige = Mathf.Min(100f, v.Prestige + 0.15f * h);
                    break;
                case Job.Garde:
                    v.Needs[Need.Amusement] -= 0.01f * h;
                    break;
            }
            if (v.Rng.NextDouble() < 0.02 * h * 4 && Aptitude(v, v.Job) > 0.45f) v.Think("bon_travail");
            if (FoodRaw > foodBefore) ProducedToday += FoodRaw - foodBefore;
            return done;
        }

        public bool Study(GloubVillager v, float h)
        {
            bool teacher = false; float tSkill = 0f;
            var school = V.Place(PlaceType.Ecole, v.Pos);
            foreach (var p in People)
                if (p.Job == Job.Enseignant && school != null && p.Dist(school.transform.position) < 5f && p.Agent?.RunningAction?.Name == "Travailler") { teacher = true; tSkill = Mathf.Max(tSkill, p.Skill); }
            float rate = 0.12f * (teacher ? 1.3f + tSkill * 0.07f : 0.5f) * (0.6f + v.Traits.C * 0.4f + v.Traits.O * 0.3f);
            v.Education = Mathf.Min(20f, v.Education + rate * h);
            v.Needs[Need.Accomplissement] += 0.12f * h;
            v.Needs[Need.Social] += 0.05f * h;
            if (v.Rng.NextDouble() < 0.03 * h * 4)
                v.Think(v.Traits.C < 0.35f && !v.Traits.Has(Quirk.Curieux) ? "ecole_nul" : "ecole_bien");
            return Clock.Hour >= Tune.SchoolEnd;
        }

        public void Volunteer(GloubVillager v, float h)
        {
            FoodRaw += 0.9f * h;
            v.Needs[Need.Accomplissement] += 0.3f * h;
            v.AddSkill(Job.Fermier, h * 0.5f);
            v.Prestige = Mathf.Min(100f, v.Prestige + 0.05f * h);
        }

        // =============== food & money ===============

        public void EatAtTavern(GloubVillager v)
        {
            if (Rationing && v.Needs[Need.Faim] > 0.6f) { v.Needs[Need.Faim] += 0.15f; return; }
            bool pays = v.IsAdult && v.Job != Job.Retraite;
            bool meal = Meals >= 1f;
            float price = meal ? Tune.MealPrice : Tune.RawPrice;
            if (pays)
            {
                if (v.Money >= price) { v.Money -= price; Treasury += price; }
                else if (FreeSoup) { v.Think("soupe"); price = 0f; }
                else if (v.Money >= Tune.RawPrice) { meal = false; v.Money -= Tune.RawPrice; Treasury += Tune.RawPrice; }
                else return;
            }
            else if (v.Job == Job.Retraite && v.Money >= 1f) { v.Money -= 1f; Treasury += 1f; }
            EatenToday++;
            if (meal && Meals >= 1f)
            {
                Meals -= 1f;
                v.Needs[Need.Faim] += 0.78f;
                float cookSkill = 0f;
                foreach (var p in People) if (p.Job == Job.Cuisinier) cookSkill = Mathf.Max(cookSkill, p.Skill);
                v.Think(cookSkill > 2.5f || v.Traits.Has(Quirk.Gourmand) ? "repas_bon" : "fruit");
            }
            else if (FoodRaw >= 1f)
            {
                FoodRaw -= 1f;
                v.Needs[Need.Faim] += 0.55f;
                v.Think("repas_cru");
            }
            v.Needs[Need.Social] += 0.04f;
            v.Needs[Need.Confort] += 0.08f;
        }

        public void HaveDrink(GloubVillager v)
        {
            if (v.Money < Tune.DrinkPrice) return;
            v.Money -= Tune.DrinkPrice; Treasury += Tune.DrinkPrice;
            v.Needs[Need.Amusement] += 0.45f * (v.Traits.Has(Quirk.Fetard) ? 1.3f : 1f);
            v.Needs[Need.Social] += 0.15f;
            v.Needs[Need.Soif] = 1f;
            v.Think("verre");
            if (v.Rng.NextDouble() < 0.05 && v.Traits.A < 0.4f) { v.Mind.Add("insulte", Now, -1, "l'alcool", 0.5f, v.Traits); }
        }

        public void Steal(GloubVillager v)
        {
            if (FoodRaw < 1f) return;
            FoodRaw -= 1f;
            v.HasFruitInHand = true;
            var gran = V.Place(PlaceType.Grenier, v.Pos);
            int witnesses = 0; GloubVillager catcher = null;
            foreach (var p in People)
            {
                if (p == v || !p.IsAdult || p.Inside || p.Sleeping) continue;
                float d = p.Dist(v.Pos);
                if (p.Job == Job.Garde && d < 16f) { witnesses += 2; catcher = p; }
                else if (d < 6f) { witnesses++; if (catcher == null) catcher = p; }
            }
            if (catcher != null && v.Rng.NextDouble() < 0.2 + witnesses * 0.18)
            {
                v.Think("attrape");
                v.Prestige = Mathf.Max(0f, v.Prestige - 10f);
                catcher.AddOpinion(v, -15f);
                foreach (var p in People) if (p != v && p.Dist(v.Pos) < 12f) p.AddOpinion(v, -6f);
                float fine = Mathf.Min(v.Money, 5f); v.Money -= fine; Treasury += fine;
                Log(LogCat.Conflit, $"{v.FirstName} s'est fait pincer par {catcher.FirstName} en train de voler au grenier !");
            }
            else
            {
                v.Think("vol");
                if (Rng.NextDouble() < 0.4)
                {
                    Log(LogCat.Conflit, "Des provisions ont mystérieusement disparu du grenier…");
                    foreach (var p in People) if (p.IsAdult && Rng.NextDouble() < 0.3) p.Think("vole_village");
                }
            }
        }

        // =============== housing ===============

        public void MoveIn(GloubVillager v, HomeBed h, bool announce)
        {
            if (v.Home == h) { if (!h.Occupants.Contains(v)) h.Occupants.Add(v); return; }
            var old = v.Home;
            if (old != null) old.Occupants.Remove(v);
            v.Home = h;
            if (!h.Occupants.Contains(v)) h.Occupants.Add(v);
            if (h.OwnerId < 0 || V.Find(h.OwnerId) == null || !h.Occupants.Exists(o => o.Id == h.OwnerId))
            {
                h.OwnerId = v.IsAdult ? v.Id : h.OwnerId;
                h.FamilyName = "Famille " + v.LastName;
            }
            if (announce && v.IsAdult) v.Think("demenage");
            // Babies follow.
            foreach (var cid in ChildrenOf(v.Id))
            {
                var c = V.Find(cid);
                if (c != null && c.Stage == LifeStage.Bebe && c.Home == old && old != null) MoveIn(c, h, false);
            }
        }

        bool IsHomeless(GloubVillager p) => p.Home == null || !p.Home.Built;

        HomeBed EmptyHouse()
        {
            HomeBed best = null; float bd = float.MaxValue;
            foreach (var h in V.Homes)
                if (h.Built && h.Occupants.Count == 0)
                {
                    float d = h.transform.position.magnitude;
                    if (d < bd) { bd = d; best = h; }
                }
            return best;
        }

        public void Housing()
        {
            // 1) married / dating couples living apart move together
            foreach (var a in People.ToArray())
            {
                var b = a.Partner;
                if (b == null || a.Id > b.Id || !a.IsAdult || !b.IsAdult) continue;
                if (!a.Married && Now - a.CoupleSinceHour < 48f) continue;
                if (a.Home != null && a.Home == b.Home) continue;
                HomeBed target = null;
                if (a.Home != null && a.Home.Built && a.Home.OwnerId == a.Id && a.Home.Free >= 1 + KidsCount(b)) target = a.Home;
                else if (b.Home != null && b.Home.Built && b.Home.OwnerId == b.Id && b.Home.Free >= 1 + KidsCount(a)) target = b.Home;
                else target = EmptyHouse();
                if (target == null) continue;
                bool newHouse = target.Occupants.Count == 0;
                foreach (var p in new[] { a, b })
                {
                    if (p.Home == target) continue;
                    MoveIn(p, target, true);
                    foreach (var cid in ChildrenOf(p.Id)) { var c = V.Find(cid); if (c != null && !c.IsAdult && c.Home != target) MoveIn(c, target, false); }
                }
                if (newHouse) target.OwnerId = a.Id;
                target.FamilyName = "Famille " + a.LastName;
                Log(LogCat.Famille, $"{a.FirstName} et {b.FirstName} emménagent ensemble.");
            }
            // 2) homeless: children with a parent, then empty houses, then lodging
            foreach (var p in People.ToArray())
            {
                if (!IsHomeless(p)) continue;
                HomeBed target = null;
                if (!p.IsAdult)
                {
                    foreach (var pid in new[] { p.MotherId, p.FatherId }) { var par = V.Find(pid); if (par != null && par.Home != null && par.Home.Built) { target = par.Home; break; } }
                    if (target == null) target = AdoptiveHome(p);
                }
                if (target == null) target = EmptyHouse();
                if (target == null)
                {
                    HomeBed best = null; float bs = float.NegativeInfinity;
                    foreach (var h in V.Homes)
                    {
                        if (!h.Built || h.Free <= 0) continue;
                        float s = h.Free;
                        foreach (var o in h.Occupants) s += o.Opinion(p) * 0.03f + (Kin(o.Id, p.Id) != null ? 2f : 0f);
                        if (s > bs) { bs = s; best = h; }
                    }
                    target = best;
                }
                if (target != null)
                {
                    bool announce = target.Occupants.Count == 0;
                    MoveIn(p, target, announce);
                    if (!p.IsAdult && p.MotherId >= 0 && V.Find(p.MotherId) == null && V.Find(p.FatherId) == null)
                    {
                        var host = target.Occupants.Find(o => o.IsAdult);
                        if (host != null) Log(LogCat.Famille, $"{p.FirstName}, orphelin{(p.Sex == Sex.Femme ? "e" : "")}, est recueilli{(p.Sex == Sex.Femme ? "e" : "")} par {host.FirstName}.");
                    }
                }
            }
            // 3) grown-up children leave the nest when a house is free
            foreach (var p in People.ToArray())
            {
                if (!p.IsAdult || p.Age < 21f || p.Home == null || p.Home.OwnerId == p.Id || p.PartnerId >= 0) continue;
                bool withParents = p.Home.Occupants.Exists(o => o.Id == p.MotherId || o.Id == p.FatherId);
                if (!withParents && p.Home.Occupants.Count < p.Home.Capacity) continue;
                if (p.Traits.E < 0.3f && p.Age < 28f) continue;
                var h = EmptyHouse();
                if (h == null) break;
                MoveIn(p, h, true);
                h.OwnerId = p.Id; h.FamilyName = "Famille " + p.LastName;
                Log(LogCat.Famille, $"{p.FirstName} quitte le nid et s'installe dans sa propre maison.");
            }
        }

        int KidsCount(GloubVillager p)
        {
            int n = 0;
            foreach (var cid in ChildrenOf(p.Id)) { var c = V.Find(cid); if (c != null && !c.IsAdult && c.Home == p.Home) n++; }
            return n;
        }

        HomeBed AdoptiveHome(GloubVillager kid)
        {
            HomeBed best = null; float bs = float.NegativeInfinity;
            foreach (var a in People)
            {
                if (!a.IsAdult || a.Home == null || !a.Home.Built || a.Home.Free <= 0) continue;
                float s = a.Traits.A + (Kin(kid.Id, a.Id) != null ? 3f : 0f) + (a.Married ? 0.5f : 0f) + a.Opinion(kid) * 0.02f;
                if (s > bs) { bs = s; best = a.Home; }
            }
            return best;
        }

        void Projects()
        {
            if (Project != null) return;
            int homeless = People.Count(p => p.Stage != LifeStage.Bebe && IsHomeless(p));
            int empty = V.Homes.Count(h => h.Built && h.Occupants.Count == 0);
            int crowded = V.Homes.Count(h => h.Built && h.Occupants.Count >= h.Capacity);
            int nestlings = People.Count(p => p.IsAdult && p.Age >= 21f && p.Home != null && p.Home.OwnerId != p.Id && p.PartnerId < 0);
            int couplesApart = People.Count(p => p.PartnerId >= 0 && p.Partner != null && p.Partner.Home != p.Home);
            if (empty > 1 || homeless + crowded + nestlings / 2 + couplesApart == 0) return;
            if (Treasury < 40f) return;
            HomeBed plot = null; float bd = float.MaxValue;
            foreach (var h in V.Homes)
            {
                if (h.Built || h.Progress > 0f) continue;
                float d = h.transform.position.magnitude;
                if (d < bd) { bd = d; plot = h; }
            }
            if (plot == null) return;
            Treasury -= 40f;
            Project = plot;
            plot.SetProgress(0.01f);
            Log(LogCat.Village, "Le village lance la construction d'une nouvelle maison.");
            AssignJobs();
        }

        void FinishProject()
        {
            var h = Project;
            Project = null;
            h.FamilyName = "";
            foreach (var p in People) if (p.Job == Job.Batisseur && p.Dist(h.ApproachPoint) < 8f) { p.Think("maison_construite"); p.Prestige = Mathf.Min(100f, p.Prestige + 2f); }
            Log(LogCat.Village, "Une nouvelle maison est terminée !");
            Housing();
        }

        // =============== politics ===============

        public void Election()
        {
            NextElectionDay = Clock.Day + 12;
            var adults = People.Where(p => p.IsAdult && p.Alive && p.Age < 80f).ToList();
            if (adults.Count == 0) return;
            var cands = adults.OrderByDescending(p => p.Prestige + (p.Traits.Has(Quirk.Ambitieux) ? 25f : 0f) + p.Traits.E * 15f + Mathf.Min(p.Age, 50f) * 0.2f + (p.IsChief ? 10f : 0f)).Take(3).ToList();
            var votes = new Dictionary<int, int>();
            foreach (var c in cands) votes[c.Id] = 0;
            foreach (var voter in adults)
            {
                GloubVillager pick = null; float bs = float.NegativeInfinity;
                foreach (var c in cands)
                {
                    float s = c == voter ? 60f : voter.Opinion(c) + c.Prestige * 0.4f + (Kin(voter.Id, c.Id) != null ? 30f : 0f) + (voter.PartnerId == c.Id ? 40f : 0f) + (float)voter.Rng.NextDouble() * 10f;
                    if (s > bs) { bs = s; pick = c; }
                }
                if (pick != null) votes[pick.Id]++;
            }
            var winner = cands.OrderByDescending(c => votes[c.Id]).First();
            var previous = Chief;
            TotalElections++;
            ChiefId = winner.Id;
            ChiefSinceDay = Clock.Day;
            winner.Job = Job.Chef;
            winner.Prestige = Mathf.Min(100f, winner.Prestige + 10f);
            if (previous != null && previous != winner) { previous.Job = Job.Aucun; previous.Think("perdu_election"); }
            foreach (var c in cands) if (c != winner && c != previous) c.Think("perdu_election");
            if (previous != winner) winner.Think("elu");
            string detail = string.Join(", ", cands.Select(c => $"{c.FirstName} {votes[c.Id]}"));
            Log(LogCat.Politique, previous == winner
                ? $"Élection : {winner.FirstName} est réélu{(winner.Sex == Sex.Femme ? "e" : "")} ({detail})."
                : $"Élection : {winner.DisplayName} devient {(winner.Sex == Sex.Femme ? "cheffe" : "chef")} du village ! ({detail})");
            AssignJobs();
        }

        void ChiefDecisions()
        {
            var c = Chief;
            if (c == null) return;
            int pop = People.Count;
            // Vote of no confidence.
            float respect = 0f; int n = 0;
            foreach (var p in People) if (p.IsAdult && p != c) { respect += ChiefRespect(p); n++; }
            if (n > 3 && respect / n < -20f && Clock.Day >= ChiefSinceDay + 3)
            {
                Log(LogCat.Politique, $"Motion de défiance contre {c.FirstName} ! Les Gloubs réclament une nouvelle élection.");
                foreach (var p in People) if (p.Opinion(c) < -20f) p.Think("chef_nul");
                NextElectionDay = Clock.Day + 1;
            }
            // Rationing.
            if (!Rationing && FoodTotal < pop * 1.2f)
            {
                Rationing = true;
                Log(LogCat.Politique, $"{c.FirstName} décrète le rationnement : nourriture insuffisante ({FoodTotal:F0} portions).");
            }
            else if (Rationing && FoodTotal > pop * 3f)
            {
                Rationing = false;
                Log(LogCat.Politique, $"{c.FirstName} lève le rationnement.");
            }
            // Free soup for the poor (agreeable chiefs).
            int poor = People.Count(p => p.IsAdult && p.Money < Tune.MealPrice);
            bool soup = c.Traits.A > 0.5f && poor >= 2 && Treasury > 30f;
            if (soup != FreeSoup)
            {
                FreeSoup = soup;
                Log(LogCat.Politique, soup ? $"{c.FirstName} ouvre une soupe populaire pour les plus pauvres." : $"{c.FirstName} ferme la soupe populaire.");
            }
            // Salaries.
            if (Treasury < 30f && Salary > 3f)
            {
                Salary -= 1f;
                foreach (var p in People) if (p.HasRealJob) p.Think("salaire_baisse");
                Log(LogCat.Politique, $"Caisses presque vides : {c.FirstName} baisse les salaires à {Salary:F0} glands.");
            }
            else if (Treasury > 220f && Salary < 10f)
            {
                Salary += 1f;
                foreach (var p in People) if (p.HasRealJob) p.Think("salaire_hausse");
                Log(LogCat.Politique, $"{c.FirstName} augmente les salaires à {Salary:F0} glands.");
            }
            // Festival when spirits are low (or for party chiefs).
            float mood = AverageMood();
            bool party = (mood < 50f || c.Traits.Has(Quirk.Fetard) && Rng.NextDouble() < 0.3 || Rng.NextDouble() < 0.1 + c.Traits.E * 0.1f)
                         && Treasury > 30f && Clock.Day - _lastFestivalDay >= 3f;
            if (party)
            {
                _lastFestivalDay = Clock.Day;
                Treasury -= 20f;
                float day0 = Mathf.Floor(Now / 24f) * 24f;
                AddEvent(VillageEvent.T.Fete, "fait la fête au village", V.PlazaPos, day0 + 18.5f, day0 + 21f).Radius = 3.4f;
                Log(LogCat.Politique, $"{c.FirstName} annonce une grande fête au feu de camp ce soir !");
                c.Prestige = Mathf.Min(100f, c.Prestige + 1f);
            }
        }

        // =============== founding population ===============

        public void Found(int seed)
        {
            var r = new System.Random(seed);
            var vc = V;
            var used = new HashSet<string>();
            int famIndex = 0;
            string Family() => FR.FamilyNames[famIndex++ % FR.FamilyNames.Length];
            GloubVillager Make(string last, Sex s, float age, int mom = -1, int dad = -1, Traits tr = null, float hue = -1f)
            {
                var t = tr ?? Traits.Random(r);
                float h = hue >= 0f ? hue : (float)r.NextDouble();
                return vc.SpawnGloub(vc.FoundingSpawnPoint(r), last, t, age, s, h, 0.92f + (float)r.NextDouble() * 0.16f, mom, dad);
            }
            void Marry(GloubVillager a, GloubVillager b, bool married)
            {
                a.PartnerId = b.Id; b.PartnerId = a.Id; a.Married = b.Married = married;
                a.CoupleSinceHour = b.CoupleSinceHour = Now - 24f * (1f + (float)r.NextDouble() * 10f);
                a.Rel(b).Romance = 60f + (float)r.NextDouble() * 30f; b.Rel(a).Romance = 55f + (float)r.NextDouble() * 35f;
                a.Rel(b).Opinion = 40f + (float)r.NextDouble() * 40f; b.Rel(a).Opinion = 40f + (float)r.NextDouble() * 40f;
                a.Rel(b).Familiarity = b.Rel(a).Familiarity = 1f;
            }
            var homes = vc.Homes.Where(h => h.Built).OrderBy(h => h.Index).ToList();
            int hi = 0;
            HomeBed NextHome() => hi < homes.Count ? homes[hi++] : null;

            // Two elder couples whose adult children founded their own families.
            var elderFams = new List<(GloubVillager, GloubVillager)>();
            for (int e = 0; e < 2; e++)
            {
                string fam = Family();
                var gpa = Make(fam, Sex.Homme, 60f + (float)r.NextDouble() * 7f);
                var gma = Make(fam, Sex.Femme, 58f + (float)r.NextDouble() * 7f);
                Marry(gpa, gma, true);
                var home = NextHome();
                MoveIn(gpa, home, false); MoveIn(gma, home, false);
                elderFams.Add((gpa, gma));
            }
            // Five families with kids; the first two descend from the elders.
            for (int f = 0; f < 5; f++)
            {
                GloubVillager mom, dad;
                string fam;
                if (f < 2)
                {
                    var (gpa, gma) = elderFams[f];
                    fam = gpa.LastName;
                    bool son = r.NextDouble() < 0.5;
                    var child = Make(fam, son ? Sex.Homme : Sex.Femme, 30f + (float)r.NextDouble() * 8f, gma.Id, gpa.Id,
                        Traits.Inherit(gma.Traits, gpa.Traits, r), (gpa.Hue + gma.Hue) * 0.5f);
                    var spouse = Make(Family(), son ? Sex.Femme : Sex.Homme, 28f + (float)r.NextDouble() * 9f);
                    mom = son ? spouse : child; dad = son ? child : spouse;
                    fam = dad.LastName;
                    if (!son) { mom.LastName = dad.LastName; Rec(mom.Id).Last = mom.LastName; }
                }
                else
                {
                    fam = Family();
                    dad = Make(fam, Sex.Homme, 25f + (float)r.NextDouble() * 16f);
                    mom = Make(fam, Sex.Femme, 24f + (float)r.NextDouble() * 14f);
                }
                Marry(mom, dad, f != 4);
                var home = NextHome();
                MoveIn(dad, home, false); MoveIn(mom, home, false);
                int kids = 1 + r.Next(3);
                for (int k = 0; k < kids; k++)
                {
                    float age = 0.5f + (float)r.NextDouble() * Mathf.Min(14f, mom.Age - 18f);
                    var kid = Make(dad.LastName, r.NextDouble() < 0.5 ? Sex.Femme : Sex.Homme, age, mom.Id, dad.Id,
                        Traits.Inherit(mom.Traits, dad.Traits, r), Mathf.Repeat((mom.Hue + dad.Hue) * 0.5f + Traits.Gauss(r) * 0.03f + 1f, 1f));
                    MoveIn(kid, home, false);
                    kid.CribOffset = new Vector3(-1.1f + k * 0.7f, 0f, 0.5f);
                    mom.ChildrenIds.Add(kid.Id); dad.ChildrenIds.Add(kid.Id);
                    kid.Rel(mom).Opinion = 50f; kid.Rel(dad).Opinion = 45f; mom.Rel(kid).Opinion = 60f; dad.Rel(kid).Opinion = 55f;
                }
            }
            // Young singles (some living alone, two sharing).
            for (int s = 0; s < 7; s++)
            {
                var g = Make(Family(), s % 2 == 0 ? Sex.Femme : Sex.Homme, 18f + (float)r.NextDouble() * 14f);
                var home = s < 5 ? NextHome() : homes[(hi - 1)];
                if (home != null) MoveIn(g, home, false);
                g.Money = 10f + (float)r.NextDouble() * 15f;
            }
            foreach (var p in People)
            {
                if (p.IsAdult) p.Money = Mathf.Max(p.Money, 15f + (float)r.NextDouble() * 25f);
                for (int i = 0; i < p.Skills.Length; i++) p.Skills[i] = p.IsAdult ? (float)r.NextDouble() * Mathf.Min(4f, (p.Age - 16f) * 0.15f) : 0f;
                p.Education = Mathf.Clamp(p.Age - 5f, 0f, 10f) * 0.6f;
                p.Prestige = 8f + Mathf.Min(p.Age, 60f) * 0.25f + (float)r.NextDouble() * 10f;
                foreach (var q in People)
                {
                    if (q == p || p.Stage == LifeStage.Bebe) continue;
                    var rel = p.Rel(q);
                    rel.Familiarity = Mathf.Max(rel.Familiarity, 0.2f + (float)r.NextDouble() * 0.3f);
                    rel.Opinion += Traits.Gauss(r) * 14f;
                }
            }
            Log(LogCat.Village, $"Le village des Gloubs est fondé : {People.Count} habitants, {hi} maisons.");
            AssignJobs();
        }
    }
}
