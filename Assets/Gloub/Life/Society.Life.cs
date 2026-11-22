using System.Collections.Generic;
using Gloub.AI;
using Gloub.Village;
using UnityEngine;

namespace Gloub.Life
{
    public sealed partial class Society
    {
        // =============== per-Gloub slow tick (every 0.25 h) ===============

        public void SlowTick(GloubVillager v, float h)
        {
            if (!v.Alive) return;
            var n = v.Needs;
            var sit = v.Mind.Situational;
            sit.Clear();
            void S(string text, float m) => sit.Add(new KeyValuePair<string, float>(v.Genderize(text), m));

            if (n[Need.Faim] < 0.12f) S("Affamé(e)", -18f); else if (n[Need.Faim] < 0.3f) S("A faim", -7f);
            if (n[Need.Soif] < 0.15f) S("Assoiffé(e)", -10f);
            if (n[Need.Energie] < 0.15f) S("Épuisé(e)", -12f); else if (n[Need.Energie] < 0.3f) S("Fatigué(e)", -4f);
            if (n[Need.Hygiene] < 0.2f) S("Se sent sale", -6f);
            if (n[Need.Social] < 0.2f) S("Se sent seul(e)", -9f);
            if (n[Need.Amusement] < 0.2f) S("S'ennuie à mourir", -9f); else if (n[Need.Amusement] < 0.4f) S("S'ennuie", -3f);
            if (n[Need.Confort] < 0.2f) S("Inconfortable", -5f);
            if (v.IsAdult && n[Need.Accomplissement] < 0.2f) S("Se sent inutile", -8f);
            if (v.Stage != LifeStage.Bebe && (v.Home == null || !v.Home.Built)) S("Sans-abri", -14f);
            if (v.Sick) S("Malade", -10f);
            if (v.Injury > 0.3f) S("Blessé(e)", -8f);
            if (v.Pregnant) S("Enceinte", v.Traits.N > 0.65f ? -3f : 4f);
            var partner = v.Partner;
            if (partner != null)
            {
                float rom = v.PartnerRomance;
                if (v.Married) S(rom > 45f ? "Marié(e) et heureux" + (v.Sex == Sex.Femme ? "se" : "") : "Mariage en crise", rom > 45f ? 10f : -6f);
                else S(rom > 30f ? "En couple" : "Couple en crise", rom > 30f ? 6f : -4f);
            }
            else if (v.IsAdult && v.Age > 24f && v.Traits.Has(Quirk.Romantique)) S("Célibataire et romantique", -5f);
            if (v.Widowed && partner == null) S("Veuf/veuve", -3f);
            if (v.IsChief) S("Chef du village", 8f);
            if (v.IsAdult && v.Money < 2f) S("Fauché(e)", -5f);
            else if (v.Money > 60f) S("À l'aise financièrement", 5f);
            if (v.Prestige > 60f) S("Respecté(e) au village", 5f);
            else if (v.Prestige < 4f && v.IsAdult) S("Mal vu(e) au village", -5f);
            if (v.HasRealJob && v.Job != Job.Chef)
            {
                float apt = Aptitude(v, v.Job);
                if (apt > 0.6f) S("Aime son métier", 4f); else if (apt < 0.3f) S("N'aime pas son métier", -4f);
            }
            if (v.IsAdult && v.Job == Job.Aucun) S("Sans emploi", -4f);
            if (v.IsChild || v.Stage == LifeStage.Bebe)
            {
                bool parent = (V.Find(v.MotherId) != null) || (V.Find(v.FatherId) != null);
                if (!parent) S("Orphelin(e)", -10f); else S("Ses parents sont là", 3f);
            }
            if (v.Stage == LifeStage.Ancien) S("Vieux os", -2f);
            float bestOp = -100f, worstOp = 100f;
            foreach (var kv in v.Relations) { if (kv.Value.Opinion > bestOp) bestOp = kv.Value.Opinion; if (kv.Value.Opinion < worstOp) worstOp = kv.Value.Opinion; }
            if (bestOp > 65f) S("A un(e) meilleur(e) ami(e)", 4f);
            if (worstOp < -65f) S("A un ennemi juré", -3f);
            if (Rationing) S("Rationnement", -3f);

            v.Mind.Recompute(Now, n, v.PartnerRomance);

            // ---- health
            if (n[Need.Faim] <= 0.01f) { v.StarveHours += h; if (v.StarveHours > 6f) v.Health -= 0.012f * h * 4f; }
            else v.StarveHours = Mathf.Max(0f, v.StarveHours - h);
            if (v.Sick)
            {
                v.SickHours += h;
                float dmg = 0.005f * (v.Stage == LifeStage.Ancien || v.Stage == LifeStage.Bebe ? 1.6f : 1f) * (v.Sleeping ? 0.5f : 1f);
                v.Health -= dmg * h;
                if (Rng.NextDouble() < 0.006 * h * (v.Stage == LifeStage.Adulte ? 1.5 : 1.0)) Cure(v, null);
            }
            else if (v.StarveHours <= 0f && n[Need.Faim] > 0.3f)
                v.Health = Mathf.Min(1f, v.Health + 0.01f * h * (v.Sleeping ? 2f : 1f));
            if (v.Injury > 0f) { v.Injury = Mathf.Max(0f, v.Injury - 0.012f * h * (v.Sleeping ? 2f : 1f)); if (v.Injury <= 0.3f) v.RefreshSpeed(); }
            if (v.Health <= 0f)
            {
                Debug.Log($"GLOUB_DEATH {v.FirstName} age={v.Age:F0} stage={v.Stage} job={v.Job} money={v.Money:F1} faim={n[Need.Faim]:F2} sick={v.Sick} inj={v.Injury:F2} starve={v.StarveHours:F1} goal={v.GoalLabel} act={v.CurrentActionLabel} plans={v.Agent.PlansFormed}/{v.Agent.PlansFailed}/{v.Agent.ActionsCompleted} food={FoodTotal:F0} engaged={v.Engaged} brk={v.Mind.Break}");
                Kill(v, v.StarveHours > 6f ? "de faim" : v.Sick ? "de maladie" : "de ses blessures");
                return;
            }

            // ---- pregnancy
            if (v.Pregnant)
            {
                v.PregHours += h;
                if (v.PregHours >= Tune.PregnancyHours) Birth(v);
            }

            // ---- breakdowns
            if (v.Stage != LifeStage.Bebe) BreakdownCheck(v, h);
        }

        // =============== stage changes ===============

        public void OnStageChanged(GloubVillager v, LifeStage old)
        {
            if (v.Stage == LifeStage.Enfant) v.Job = Job.Ecolier;
            if (v.Stage == LifeStage.Adulte && old == LifeStage.Ado)
            {
                v.Job = Job.Aucun;
                v.Think("adulte");
                Log(LogCat.Famille, $"{v.FirstName} {v.LastName} est devenu{(v.Sex == Sex.Femme ? "e" : "")} adulte.");
                AssignJobs();
            }
            if (v.Stage == LifeStage.Ancien)
                Log(LogCat.Famille, $"{v.FirstName} fête ses {Mathf.FloorToInt(v.Age)} ans : {(v.Sex == Sex.Femme ? "une ancienne" : "un ancien")} du village.");
            v.Needs.Configure(v.Traits, v.Stage);
        }

        // =============== babies ===============

        public GloubVillager NeedyBabyFor(GloubVillager carer)
        {
            GloubVillager best = null; float worst = 0.55f;
            foreach (var p in People)
            {
                if (p.Stage != LifeStage.Bebe || !p.Alive) continue;
                bool mine = p.MotherId == carer.Id || p.FatherId == carer.Id || (p.Home != null && p.Home == carer.Home);
                if (!mine) continue;
                float need = Mathf.Min(p.Needs[Need.Faim], p.Needs[Need.Social] + 0.2f);
                if (p.CareTarget != null && p.CareTarget != carer && p.CareTarget.Alive) continue; // someone already on it
                if (need < worst) { worst = need; best = p; }
            }
            if (best != null) best.CareTarget = carer;
            return best;
        }

        public void CareForBaby(GloubVillager carer, GloubVillager baby)
        {
            if (baby == null || !baby.Alive) return;
            baby.Needs[Need.Faim] += 0.65f;
            baby.Needs[Need.Social] += 0.5f;
            baby.Needs[Need.Confort] += 0.4f;
            baby.Needs[Need.Hygiene] = 1f;
            baby.CareTarget = null;
            baby.AddOpinion(carer, 3f);
            carer.AddOpinion(baby, 2f);
            carer.Needs[Need.Accomplissement] += 0.12f;
            carer.Needs[Need.Social] += 0.05f;
            baby.ShowEmote("♥", new Color(1f, 0.6f, 0.75f), 0.3f);
            if (baby.Rng.NextDouble() < 0.3) baby.Think("nourri");
        }

        // =============== conception / birth ===============

        void Conceptions()
        {
            int pop = People.Count;
            if (pop >= Tune.SoftPopCap + 8) return;
            float foodPerHead = FoodTotal / Mathf.Max(1, pop);
            foreach (var w in People.ToArray())
            {
                if (w.Sex != Sex.Femme || w.Pregnant || !w.Alive || w.Age < Tune.FertileMin || w.Age > Tune.FertileMax) continue;
                GloubVillager father = null;
                float chance = 0f;
                var p = w.Partner;
                if (p != null && p.Sex == Sex.Homme && p.Alive)
                {
                    father = p;
                    int kids = 0; float youngest = 99f;
                    foreach (var cid in ChildrenOf(w.Id)) { var c = V.Find(cid); if (c != null) { kids++; youngest = Mathf.Min(youngest, c.Age); } }
                    int want = Mathf.Max(w.Traits.WantedChildren, p.Traits.WantedChildren);
                    if (kids >= want && !(kids < 1 && Rng.NextDouble() < 0.3)) continue;
                    if (youngest < 1.5f) continue;
                    chance = w.Married ? 0.33f : 0.06f;
                    if (w.Mind.Mood < 35f || p.Mind.Mood < 30f) chance *= 0.4f;
                    if (w.Home == null || w.Home != p.Home) chance *= 0.3f;
                    else if (w.Home.Free <= 0) chance *= 0.4f;
                }
                if (w.AffairId >= 0)
                {
                    var lover = V.Find(w.AffairId);
                    if (lover != null && lover.Sex == Sex.Homme && Rng.NextDouble() < 0.04) { father = lover; chance = 1f; }
                }
                if (father == null) continue;
                if (foodPerHead < 1.0f) chance *= 0.3f;
                if (pop > Tune.SoftPopCap) chance *= 0.25f;
                if (Rng.NextDouble() < chance)
                {
                    w.Pregnant = true; w.PregHours = 0f; w.PregFatherId = father.Id;
                    w.Think("enceinte");
                    if (father == w.Partner) father.Think("enceinte");
                    Log(LogCat.Famille, $"{w.FirstName} attend un bébé{(father == w.Partner ? $" de {father.FirstName}" : "… (et ce n'est peut-être pas celui de " + (w.Partner != null ? w.Partner.FirstName : "personne") + ")")} !");
                }
            }
        }

        void Birth(GloubVillager mother)
        {
            mother.Pregnant = false;
            var fatherRec = Rec(mother.PregFatherId);
            var father = V.Find(mother.PregFatherId);
            int count = Rng.NextDouble() < 0.04 ? 2 : 1;
            for (int k = 0; k < count; k++)
            {
                var ft = father != null ? father.Traits : mother.Traits;
                string last = father != null && father == mother.Partner && mother.Married ? father.LastName : mother.LastName;
                var baby = V.SpawnGloub(mother.Home != null ? mother.Home.ApproachPoint : mother.Pos, last,
                    Traits.Inherit(mother.Traits, ft, Rng), 0f, Rng.NextDouble() < 0.5 ? Sex.Femme : Sex.Homme,
                    Mathf.Repeat((mother.Hue + (father != null ? father.Hue : mother.Hue)) * 0.5f + Traits.Gauss(Rng) * 0.025f + 1f, 1f) ,
                    Mathf.Clamp((mother.SizeGene + (father != null ? father.SizeGene : mother.SizeGene)) * 0.5f + Traits.Gauss(Rng) * 0.03f, 0.88f, 1.12f),
                    mother.Id, mother.PregFatherId);
                if (mother.Home != null) MoveIn(baby, mother.Home, false);
                baby.CribOffset = new Vector3(-1.1f + (mother.Home != null ? mother.Home.Occupants.Count % 3 : 0) * 0.7f, 0f, 0.5f);
                BirthsToday++; TotalBirths++;
                mother.ChildrenIds.Add(baby.Id);
                mother.Think("naissance", baby);
                if (father != null) { father.ChildrenIds.Add(baby.Id); father.Think("naissance", baby); }
                foreach (var gp in ParentsOf(mother.Id)) V.Find(gp)?.Think("petit_enfant", baby);
                if (father != null) foreach (var gp in ParentsOf(father.Id)) V.Find(gp)?.Think("petit_enfant", baby);
                string dad = father != null ? father.FirstName : fatherRec != null ? fatherRec.First + " (†)" : "?";
                Log(LogCat.Famille, $"Naissance de {baby.FirstName} {baby.LastName}, {(baby.Sex == Sex.Femme ? "fille" : "fils")} de {mother.FirstName} et {dad} !");
                if (father != null && mother.Partner != null && father != mother.Partner)
                {
                    var cuck = mother.Partner;
                    if (Rng.NextDouble() < 0.5)
                    {
                        Log(LogCat.Amour, $"Le bébé ressemble étrangement à {father.FirstName}… {cuck.FirstName} a des doutes.");
                        DiscoverAffair(mother, cuck, null);
                    }
                }
            }
        }

        // =============== death ===============

        void DeathChecks()
        {
            foreach (var v in People.ToArray())
            {
                if (!v.Alive) continue;
                if (v.Age > 55f)
                {
                    float p = 0.004f * Mathf.Exp(0.15f * (v.Age - 55f)) * (1.4f - v.Health * 0.5f);
                    if (Rng.NextDouble() < p) { Kill(v, "de vieillesse"); continue; }
                }
                if (v.Traits.Has(Quirk.Maladroit) && v.IsAdult && Rng.NextDouble() < 0.0025)
                {
                    string[] causes = { "en glissant sur une peau de banane", "en tombant dans le puits", "en avalant un noyau de travers", "écrasé par un tonneau" };
                    Kill(v, causes[Rng.Next(causes.Length)]);
                    continue;
                }
                if (!v.Sick)
                {
                    double pSick = 0.012 + (v.Needs[Need.Hygiene] < 0.3f ? 0.03 : 0) + (Clock.Season == 3 ? 0.018 : 0)
                                   + (v.Stage == LifeStage.Ancien ? 0.015 : 0) + (v.Stage == LifeStage.Bebe ? 0.01 : 0) + (v.Health < 0.5f ? 0.02 : 0);
                    if (Rng.NextDouble() < pSick)
                    {
                        v.Sick = true; v.SickHours = 0f; v.RefreshSpeed();
                        if (Rng.NextDouble() < 0.4) Log(LogCat.Village, $"{v.FirstName} est tombé{(v.Sex == Sex.Femme ? "e" : "")} malade.");
                    }
                }
            }
        }

        public void Kill(GloubVillager v, string cause)
        {
            if (!v.Alive) return;
            var rec = Rec(v.Id);
            if (rec != null) { rec.DiedDay = Clock.Day; rec.Cause = cause; }
            DeathsToday++; TotalDeaths++;
            bool f = v.Sex == Sex.Femme;
            Log(LogCat.Deces, $"† {v.DisplayName} est mort{(f ? "e" : "")} {cause} à {Mathf.FloorToInt(v.Age)} ans.");
            var invited = new HashSet<int>();
            foreach (var w in People)
            {
                if (w == v || !w.Alive || w.Stage == LifeStage.Bebe) continue;
                string kin = Kin(w.Id, v.Id);
                float op = w.Opinion(v);
                if (w.PartnerId == v.Id) { w.Think("deuil_conjoint", v); invited.Add(w.Id); }
                else if (kin == "Fils" || kin == "Fille") { w.Think("deuil_enfant", v); invited.Add(w.Id); }
                else if (kin == "Père" || kin == "Mère") { w.Think("deuil_parent", v); invited.Add(w.Id); }
                else if (kin != null) { w.Think("deuil_famille", v, op > 20f ? 1f : 0.5f); invited.Add(w.Id); }
                else if (op >= 35f) { w.Think("deuil_ami", v, Mathf.Clamp(op / 60f, 0.6f, 1.5f)); invited.Add(w.Id); }
                else if (op <= -50f) w.Think("ennemi_mort", v);
                else if (op >= 15f && Rng.NextDouble() < 0.5) invited.Add(w.Id);
                if (w.Dist(v.Pos) < 10f && !w.Inside) w.Think("vu_mort");
            }
            Detach(v, true);
            v.Die();
            _corpses.Add((v, Now + 2f));
            if (invited.Count > 0)
            {
                var cem = V.Place(PlaceType.Cimetiere, Vector3.zero);
                float start = Mathf.Floor(Now / 24f) * 24f + 24f + 10f;
                var e = AddEvent(VillageEvent.T.Funerailles, "assiste aux funérailles de " + v.FirstName, cem != null ? cem.transform.position : Vector3.zero, start, start + 1.2f);
                e.Invited = invited; e.DeadId = v.Id; e.DeadName = v.FirstName; e.Radius = 2.6f;
            }
        }

        /// <summary>Remove a Gloub from every social structure (death or departure).</summary>
        void Detach(GloubVillager v, bool died)
        {
            var partner = v.Partner;
            if (partner != null)
            {
                partner.PartnerId = -1;
                if (died) partner.Widowed = partner.Married;
                partner.Married = false;
            }
            foreach (var p in People) { if (p.AffairId == v.Id) p.AffairId = -1; if (p.SocialTarget == v) p.SocialTarget = null; if (p.CareTarget == v) p.CareTarget = null; if (p.InterveneTarget == v) p.InterveneTarget = null; }
            for (int i = Interactions.Active.Count - 1; i >= 0; i--)
            {
                var it = Interactions.Active[i];
                if (it.A == v || it.B == v) { it.Stopped = true; Interactions.Finish(it, false); }
            }
            var home = v.Home;
            if (home != null)
            {
                home.Occupants.Remove(v);
                if (home.OwnerId == v.Id)
                {
                    GloubVillager heir = null;
                    if (partner != null && home.Occupants.Contains(partner)) heir = partner;
                    else foreach (var o in home.Occupants) if (o.IsAdult && (heir == null || o.Age > heir.Age)) heir = o;
                    if (heir == null) foreach (var o in home.Occupants) if (heir == null || o.Age > heir.Age) heir = o;
                    home.OwnerId = heir != null ? heir.Id : -1;
                    home.FamilyName = heir != null ? "Famille " + heir.LastName : "";
                    if (heir != null && died && home.Occupants.Count > 0)
                        Log(LogCat.Famille, $"{heir.FirstName} hérite de la maison de {v.FirstName}.");
                }
                v.Home = null;
            }
            if (ChiefId == v.Id)
            {
                ChiefId = -1;
                NextElectionDay = Clock.Day + 1;
                Log(LogCat.Politique, "Le village n'a plus de chef : élection demain matin.");
            }
            V.Villagers.Remove(v);
        }

        void BuryCorpse(GloubVillager v)
        {
            if (v == null) return;
            var tomb = V.SpawnTomb(v);
            if (tomb != null) Tombs[v.Id] = tomb;
            Object.Destroy(v.gameObject);
        }

        public Transform GraveToVisit(GloubVillager v)
        {
            Transform best = null; float worst = 0f;
            foreach (var th in v.Mind.List)
            {
                if (th.Def.Emo != Emotion.Deuil || th.OtherId < 0) continue;
                if (!Tombs.TryGetValue(th.OtherId, out var t) || t == null) continue;
                if (th.Mood < worst) { worst = th.Mood; best = t; }
            }
            return best;
        }

        public void Mourned(GloubVillager v)
        {
            v.LastMournHour = Now;
            foreach (var th in v.Mind.List)
            {
                if (th.Def.Emo != Emotion.Deuil || th.OtherId < 0 || !Tombs.ContainsKey(th.OtherId)) continue;
                var r = Rec(th.OtherId);
                v.ThinkName("recueilli", th.OtherId, r != null ? r.First : "?");
                break;
            }
            v.Mind.ScaleGrief(0.8f);
        }

        // =============== sickness ===============

        public bool Heal(GloubVillager v, float h)
        {
            if (!v.Sick && v.Injury <= 0.3f) return true;
            var healer = HealerOnDuty();
            float rate = healer != null ? 0.35f + healer.Skill * 0.05f : 0.04f;
            v.Injury = Mathf.Max(0f, v.Injury - (healer != null ? 0.25f : 0.03f) * h);
            if (v.Sick && Rng.NextDouble() < rate * h) Cure(v, healer);
            if (healer != null) { healer.Needs[Need.Accomplissement] += 0.05f * h; healer.AddSkill(Job.Guerisseur, h * 0.5f); }
            return !v.Sick && v.Injury <= 0.3f;
        }

        void Cure(GloubVillager v, GloubVillager healer)
        {
            v.Sick = false; v.SickHours = 0f;
            v.Think("gueri");
            if (healer != null)
            {
                v.Think("malade_soin", healer);
                v.AddOpinion(healer, 8f);
                healer.Think("aide", v);
                healer.Prestige = Mathf.Min(100f, healer.Prestige + 1f);
            }
            v.RefreshSpeed();
        }

        GloubVillager HealerOnDuty()
        {
            var inf = V.Place(PlaceType.Infirmerie, Vector3.zero);
            if (inf == null) return null;
            foreach (var p in People)
                if (p.Job == Job.Guerisseur && p.Agent != null && p.Agent.RunningAction != null && p.Agent.RunningAction.Name == "Travailler" && p.Dist(inf.transform.position) < 5f)
                    return p;
            return null;
        }

        // =============== breakdowns ===============

        void BreakdownCheck(GloubVillager v, float h)
        {
            var m = v.Mind;
            float threshold = 16f + v.Traits.N * 18f;
            if (m.Mood < threshold) m.LowMoodHours += h; else m.LowMoodHours = Mathf.Max(0f, m.LowMoodHours - h * 2f);
            if (m.Break != Breakdown.Aucune)
            {
                bool critical = v.Needs[Need.Faim] < 0.1f || v.Needs[Need.Soif] < 0.08f;
                if (Now >= m.BreakEnd || critical && m.Break != Breakdown.Fugue) EndBreak(v);
                return;
            }
            if (Now < m.BreakCooldownUntil || m.Mood >= threshold || v.Engaged) return;
            if (Rng.NextDouble() > (0.025f + (threshold - m.Mood) * 0.004f) * h * 4f) return;

            var dom = m.Dominant(out _);
            Breakdown b;
            if (dom == Emotion.Colere || dom == Emotion.Jalousie) b = Breakdown.CriseDeColere;
            else if (dom == Emotion.Peur) b = Breakdown.Bouder;
            else if (dom == Emotion.Solitude || dom == Emotion.Ennui) b = Breakdown.Errer;
            else b = m.LowMoodHours > 40f ? Breakdown.Deprime : Breakdown.Pleurer;
            if (v.IsChild && b == Breakdown.CriseDeColere && v.Rng.NextDouble() < 0.5) b = Breakdown.Pleurer;
            bool ties = v.PartnerId >= 0;
            foreach (var cid in ChildrenOf(v.Id)) { var c = V.Find(cid); if (c != null && !c.IsAdult) ties = true; }
            if (v.IsAdult && m.LowMoodHours > 60f && !ties && (v.Traits.O > 0.5f || m.Mood < 8f) && v.Rng.NextDouble() < 0.35) b = Breakdown.Fugue;

            m.Break = b;
            float dur = b == Breakdown.Pleurer ? 1.5f : b == Breakdown.Bouder ? 3f : b == Breakdown.Errer ? 2.5f : b == Breakdown.CriseDeColere ? 1.5f : b == Breakdown.Deprime ? 10f : 30f;
            m.BreakEnd = Now + dur;
            BreaksToday++;
            v.Agent?.Abort();
            string who = v.FirstName;
            switch (b)
            {
                case Breakdown.Pleurer: Log(LogCat.Village, $"{who} craque et fond en larmes."); break;
                case Breakdown.Bouder: Log(LogCat.Village, $"{who} part bouder dans son coin."); break;
                case Breakdown.Errer: Log(LogCat.Village, $"{who} erre sans but, l'air perdu."); break;
                case Breakdown.CriseDeColere: Log(LogCat.Conflit, $"{who} pique une crise de colère !"); break;
                case Breakdown.Deprime: Log(LogCat.Village, $"{who} sombre dans la déprime."); break;
                case Breakdown.Fugue: Log(LogCat.Village, $"{who} n'en peut plus et décide de quitter le village…"); break;
            }
        }

        void EndBreak(GloubVillager v)
        {
            var m = v.Mind;
            if (m.Break == Breakdown.Aucune) return;
            m.Break = Breakdown.Aucune;
            m.BreakCooldownUntil = Now + 12f + v.Traits.C * 8f;
            v.Think("crise");
            // Letting it out helps a bit.
            m.List.RemoveAll(t => t.Mood < 0 && t.Def.Emo != Emotion.Deuil && Rng.NextDouble() < 0.25);
            if (v.Agent != null && v.Agent.ActiveGoal != null && v.Agent.ActiveGoal.Name == "Craquer") v.Agent.Abort();
        }

        public Vector3? BreakTarget(GloubVillager v, LifeAction a)
        {
            switch (v.Mind.Break)
            {
                case Breakdown.Pleurer: return null;
                case Breakdown.Bouder:
                case Breakdown.Deprime:
                    if (v.Home != null && v.Home.Built) return v.Home.ApproachPoint;
                    return a.Data is Vector3 q ? q : (Vector3?)(Vector3)(a.Data = V.QuietSpot(v));
                case Breakdown.Errer:
                    if (!(a.Data is Vector3 p) || v.Dist(p) < 1.6f) a.Data = V.RandomWanderPoint(v.Pos, 3.5f);
                    return (Vector3)a.Data;
                case Breakdown.CriseDeColere:
                    var t = a.Data as GloubVillager;
                    if (t == null || !t.Alive || t.Inside)
                    {
                        t = null; float worst = 20f;
                        foreach (var o in People)
                        {
                            if (o == v || !o.Alive || o.Inside || o.Stage == LifeStage.Bebe || v.Dist(o.Pos) > 30f) continue;
                            float s = v.Opinion(o) + v.Dist(o.Pos) * 0.8f;
                            var part = v.Partner;
                            if (part != null && (part.AffairId == o.Id) && v.Rel(o).KnowsAffair) s -= 80f;
                            if (s < worst) { worst = s; t = o; }
                        }
                        a.Data = t;
                    }
                    return t != null ? t.Pos : (Vector3?)null;
                case Breakdown.Fugue:
                    if (!(a.Data is Vector3 e)) a.Data = V.EdgePoint(v.Pos);
                    return (Vector3)a.Data;
            }
            return null;
        }

        public void BeginBreakAction(GloubVillager v, LifeAction a)
        {
            switch (v.Mind.Break)
            {
                case Breakdown.Pleurer: v.ShowEmote("T_T", new Color(0.45f, 0.65f, 1f), 1.5f); break;
                case Breakdown.Bouder:
                case Breakdown.Deprime:
                    if (v.Home != null && v.Home.Built && v.Dist(v.Home.ApproachPoint) < 2f) v.EnterHouse(v.Home);
                    else v.ShowEmote("…", Color.gray, 2f);
                    break;
                case Breakdown.CriseDeColere: v.ShowEmote("GRRR !", new Color(1f, 0.2f, 0.1f), 0.5f); break;
            }
        }

        public bool StepBreak(GloubVillager v, LifeAction a, float h)
        {
            var m = v.Mind;
            if (m.Break == Breakdown.Aucune) return true;
            switch (m.Break)
            {
                case Breakdown.Pleurer:
                    if (v.Now > v.EmoteUntil - 0.05f) v.ShowEmote("T_T", new Color(0.45f, 0.65f, 1f), 0.5f);
                    break;
                case Breakdown.CriseDeColere:
                    var t = a.Data as GloubVillager;
                    if (t != null && t.Alive && v.Dist(t.Pos) < 2.2f && Interactions.Available(t, v))
                    {
                        bool fight = v.Opinion(t) < -35f && v.IsAdult == t.IsAdult && (v.Traits.A < 0.5f || v.Traits.Has(Quirk.Colerique) || v.Rng.NextDouble() < 0.3);
                        var it = Interactions.Begin(v, t, fight ? Interactions.Kind.Bagarre : Interactions.Kind.Insulter, fight ? 0.4f : 0.2f);
                        v.EngagedWith = t; v.EngagedUntil = it.End; v.EngagedLabel = fight ? "SE BAT avec " + t.FirstName : "hurle sur " + t.FirstName;
                        if (fight) Log(LogCat.Conflit, $"{v.FirstName}, fou de rage, se jette sur {t.FirstName} !");
                        EndBreak(v);
                        return true;
                    }
                    if (t == null && v.Now > v.EmoteUntil - 0.05f) v.ShowEmote("GRRR !", new Color(1f, 0.2f, 0.1f), 0.4f);
                    break;
                case Breakdown.Fugue:
                    if (a.Data is Vector3 e && v.Dist(e) < 2.5f) { Leave(v); return true; }
                    break;
            }
            return Now >= m.BreakEnd;
        }

        public void EndBreakAction(GloubVillager v, LifeAction a, bool ok) { }

        // =============== migration ===============

        void Migration()
        {
            int pop = People.Count;
            int freeHouses = 0;
            foreach (var h in V.Homes) if (h.Built && h.Occupants.Count == 0) freeHouses++;
            double p = pop < 18 ? 0.7 : pop < 30 ? 0.25 : pop < Tune.SoftPopCap - 10 && freeHouses > 0 ? 0.1 : 0.02;
            if (Rng.NextDouble() < p)
            {
                int n = pop < 18 && Rng.NextDouble() < 0.4 ? 2 : 1;
                for (int i = 0; i < n; i++)
                {
                    var g = V.SpawnNewcomer();
                    ArrivedToday++; TotalArrived++;
                    Log(LogCat.Village, $"{g.DisplayName}, {(g.Sex == Sex.Femme ? "une inconnue" : "un inconnu")} de {Mathf.FloorToInt(g.Age)} ans, s'installe au village.");
                    foreach (var o in People) if (o != g && o.Traits.O > 0.6f && Rng.NextDouble() < 0.3) o.Think("nouveau_venu");
                }
                Housing();
                AssignJobs();
            }
        }

        public void Leave(GloubVillager v)
        {
            if (!v.Alive) return;
            var rec = Rec(v.Id);
            if (rec != null) { rec.Left = true; rec.Cause = "a quitté le village"; rec.DiedDay = Clock.Day; }
            LeftToday++; TotalLeft++;
            Log(LogCat.Village, $"{v.DisplayName} a quitté le village pour toujours.");
            foreach (var w in People)
                if (w != v && (w.Opinion(v) > 30f || Kin(w.Id, v.Id) != null)) w.Think("ami_parti", v);
            v.Mind.Break = Breakdown.Aucune;
            Detach(v, false);
            v.Alive = false;
            Object.Destroy(v.gameObject);
        }
    }
}
