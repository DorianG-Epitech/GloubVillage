using System.Collections.Generic;
using Gloub.AI;
using Gloub.Village;
using UnityEngine;

namespace Gloub.Life
{
    public sealed partial class Society
    {
        // =============== choosing who to talk to ===============

        public GloubVillager ChooseSocialPartner(GloubVillager v)
        {
            GloubVillager best = null; float bestS = float.NegativeInfinity;
            foreach (var o in People)
            {
                if (!Interactions.Available(o, v)) continue;
                float d = v.Dist(o.Pos);
                if (d > 40f) continue;
                Relation r = v.Relations.TryGetValue(o.Id, out var rr) ? rr : null;
                float op = r != null ? r.Opinion : 0f;
                float s = -d * 0.05f + (float)v.Rng.NextDouble() * 0.5f;
                s += op * Mathf.Lerp(0.025f, 0.01f, v.Traits.E);
                if (r != null) s += r.Romance * 0.015f + r.Familiarity * 0.3f;
                if (o.Id == v.PartnerId) s += 0.3f;
                if (v.IsChild == o.IsChild) s += 0.45f; else if (v.IsChild) s -= 0.3f;
                if (Kin(v.Id, o.Id) != null) s += 0.2f;
                if (op < -30f && v.Mind.Emo[(int)Emotion.Colere] < 0.4f) s -= 1f;
                if (o.Mind.Mood < 35f && v.Traits.A > 0.6f && op > 10f) s += 0.4f; // goes to cheer up a friend
                if (s > bestS) { bestS = s; best = o; }
            }
            return best;
        }

        public float ChiefRespect(GloubVillager v)
        {
            var c = Chief;
            if (c == null || c == v) return 0f;
            return v.Opinion(c) + c.Prestige * 0.3f - 12f;
        }

        public float Compliance(GloubVillager v) =>
            Mathf.Clamp(0.55f + v.Traits.A * 0.25f + v.Traits.C * 0.2f + ChiefRespect(v) / 200f, 0.2f, 1.3f);

        public void OnFightStarted(Interaction it)
        {
            TotalFights++;
            // Nearest guard on duty, the chief, or a brave friend runs to break it up.
            GloubVillager best = null; float bestS = float.MaxValue;
            foreach (var p in People)
            {
                if (p == it.A || p == it.B || !p.IsAdult || p.Engaged || p.Inside || p.Sleeping || p.Fighting) continue;
                float d = p.Dist(it.A.Pos);
                float s = d;
                if (p.Job == Job.Garde) { s -= 15f; if (p.WorkHours) s -= 10f; }
                else if (p.IsChief) s -= 8f;
                else if (p.Traits.A > 0.6f && (p.Opinion(it.A) > 40f || p.Opinion(it.B) > 40f)) s -= 2f;
                else continue;
                if (d > 30f) continue;
                if (s < bestS) { bestS = s; best = p; }
            }
            if (best != null) best.InterveneTarget = it.A;
        }

        // =============== couples ===============

        public void CheckCouple(GloubVillager a, GloubVillager b)
        {
            if (a.PartnerId == b.Id) return;
            var ra = a.Rel(b); var rb = b.Rel(a);
            if (ra.Romance < 50f || rb.Romance < 50f || ra.Opinion < 25f || rb.Opinion < 25f) return;
            if (a.PartnerId < 0 && b.PartnerId < 0)
            {
                MakeCouple(a, b);
                return;
            }
            // At least one of them is taken: a secret affair begins.
            if (a.AffairId == b.Id && b.AffairId == a.Id) return;
            var cheater = a.PartnerId >= 0 ? a : b;
            var lover = cheater == a ? b : a;
            if (cheater.AffairId >= 0 && cheater.AffairId != lover.Id) { var old = V.Find(cheater.AffairId); if (old != null) old.AffairId = -1; }
            a.AffairId = b.Id; b.AffairId = a.Id;
            a.Think("liaison", b); b.Think("liaison", a);
            var victim = cheater.Partner;
            Log(LogCat.Amour, $"Chut… {cheater.FirstName} a une liaison secrète avec {lover.FirstName}{(victim != null ? $" (dans le dos de {victim.FirstName})" : "")}.");
        }

        public void MakeCouple(GloubVillager a, GloubVillager b)
        {
            if (a.AffairId == b.Id) { a.AffairId = -1; b.AffairId = -1; }
            a.PartnerId = b.Id; b.PartnerId = a.Id;
            a.Married = b.Married = false;
            a.CoupleSinceHour = b.CoupleSinceHour = Now;
            a.Widowed = b.Widowed = false;
            a.Rel(b).Ex = false; b.Rel(a).Ex = false;
            a.Think("nouveau_couple", b); b.Think("nouveau_couple", a);
            a.ShowEmote("♥", new Color(1f, 0.4f, 0.6f), 1f); b.ShowEmote("♥", new Color(1f, 0.4f, 0.6f), 1f);
            Log(LogCat.Amour, $"♥ {a.FirstName} et {b.FirstName} sortent ensemble !");
        }

        public void Breakup(GloubVillager a, GloubVillager b, string why)
        {
            if (a.PartnerId != b.Id) return;
            bool married = a.Married;
            a.PartnerId = -1; b.PartnerId = -1;
            a.Married = b.Married = false;
            a.Rel(b).Ex = true; b.Rel(a).Ex = true;
            a.Rel(b).Romance *= 0.3f; b.Rel(a).Romance *= 0.3f;
            a.Think(married ? "divorce" : "rupture", b);
            b.Think(married ? "divorce" : "largue", a);
            a.AddOpinion(b, -10f); b.AddOpinion(a, -20f);
            if (married) TotalDivorces++;
            Log(LogCat.Amour, married ? $"Divorce : {a.FirstName} quitte {b.FirstName} ({why})." : $"{a.FirstName} a largué {b.FirstName} ({why}).");
            foreach (var cid in ChildrenOf(a.Id)) { var c = V.Find(cid); if (c != null && !c.IsAdult && (c.MotherId == b.Id || c.FatherId == b.Id)) c.Think("parent_dispute"); }
            // The one who doesn't own the house moves out at the next housing round.
            var home = a.Home;
            if (home != null && home == b.Home)
            {
                var leaver = home.OwnerId == a.Id ? b : a;
                leaver.Home = null;
                home.Occupants.Remove(leaver);
                Housing();
            }
        }

        public void ConsiderProposal(GloubVillager a, GloubVillager b)
        {
            if (a.Married || a.PartnerId != b.Id || Now - a.CoupleSinceHour < 30f) return;
            foreach (var e in Events) if (e.Type == VillageEvent.T.Mariage && !e.Closed && (e.A == a || e.B == a)) return;
            var ra = a.Rel(b); var rb = b.Rel(a);
            if (ra.Romance < 68f || ra.Opinion < 40f) return;
            if (a.Rng.NextDouble() > 0.3 + (a.Traits.Has(Quirk.Romantique) ? 0.2 : 0) - (a.Traits.Has(Quirk.Volage) ? 0.15 : 0)) return;
            if (rb.Romance >= 60f && rb.Opinion >= 35f && b.Rng.NextDouble() < 0.85)
            {
                Log(LogCat.Amour, $"{a.FirstName} a demandé {b.FirstName} en mariage… C'est OUI !");
                float start = Now + 3f;
                float day0 = Mathf.Floor(Now / 24f) * 24f;
                start = Clock.Hour < 11f ? day0 + 15f : day0 + 24f + 15f;
                var plaza = V.PlazaPos;
                var e = AddEvent(VillageEvent.T.Mariage, $"assiste au mariage de {a.FirstName} et {b.FirstName}", plaza, start, start + 2f);
                e.A = a; e.B = b; e.Radius = 3.6f;
                e.Invited = new HashSet<int> { a.Id, b.Id };
                foreach (var p in People)
                {
                    if (p == a || p == b) continue;
                    if (Kin(p.Id, a.Id) != null || Kin(p.Id, b.Id) != null || p.Opinion(a) > 30f || p.Opinion(b) > 30f || p.IsChief) e.Invited.Add(p.Id);
                }
            }
            else
            {
                a.Think("rateau", b);
                ra.Romance -= 10f;
                Log(LogCat.Amour, $"{a.FirstName} a demandé {b.FirstName} en mariage… et s'est pris un râteau.");
            }
        }

        void Wed(VillageEvent e)
        {
            var a = e.A; var b = e.B;
            if (a == null || b == null || !a.Alive || !b.Alive || a.PartnerId != b.Id) return;
            a.Married = b.Married = true;
            TotalMarriages++;
            a.Think("mariage", b); b.Think("mariage", a);
            a.Prestige = Mathf.Min(100f, a.Prestige + 3f); b.Prestige = Mathf.Min(100f, b.Prestige + 3f);
            int guests = 0;
            foreach (var id in e.Attendees)
            {
                var p = V.Find(id);
                if (p == null || p == a || p == b) continue;
                guests++;
                p.Think("invite_mariage", a);
                p.Needs[Need.Amusement] += 0.4f; p.Needs[Need.Social] += 0.4f;
            }
            // One spouse takes the other's family name (the one who does not own a house).
            var taker = b.Home != null && b.Home.OwnerId == b.Id && !(a.Home != null && a.Home.OwnerId == a.Id) ? a : b;
            var giver = taker == a ? b : a;
            string oldName = taker.LastName;
            if (taker.LastName != giver.LastName && Rng.NextDouble() < 0.7)
            {
                taker.LastName = giver.LastName;
                var rec = Rec(taker.Id); if (rec != null) rec.Last = taker.LastName;
            }
            Log(LogCat.Amour, $"Mariage de {a.FirstName} et {b.FirstName} devant {guests} invités !" +
                (oldName != taker.LastName ? $" {taker.FirstName} {oldName} devient {taker.DisplayName}." : ""));
            Housing();
        }

        public void DiscoverAffair(GloubVillager cheater, GloubVillager victim, GloubVillager informer)
        {
            if (cheater == null || victim == null || !cheater.Alive || !victim.Alive) return;
            var lover = cheater.AffairId >= 0 ? V.Find(cheater.AffairId) : null;
            victim.Rel(cheater).KnowsAffair = true;
            victim.Think("trompe", cheater);
            victim.AddOpinion(cheater, -45f);
            victim.Rel(cheater).Romance = Mathf.Max(0f, victim.Rel(cheater).Romance - 30f);
            if (lover != null) { victim.AddOpinion(lover, -40f); victim.Rel(lover).KnowsAffair = true; }
            cheater.Think("demasque");
            cheater.Prestige = Mathf.Max(0f, cheater.Prestige - 8f);
            if (informer != null) { victim.AddOpinion(informer, 6f); cheater.AddOpinion(informer, -30f); }
            Log(LogCat.Amour, $"Scandale ! {victim.FirstName} découvre que {cheater.FirstName} {(victim.Sex == Sex.Femme ? "la" : "le")} trompe{(lover != null ? " avec " + lover.FirstName : "")}{(informer != null ? $" (balancé par {informer.FirstName})" : "")} !");
            float pLeave = 0.5f + (victim.Traits.Has(Quirk.Jaloux) ? 0.25f : 0f) - victim.Traits.A * 0.25f - (victim.Married ? 0.12f : 0f) + (victim.Traits.Has(Quirk.Rancunier) ? 0.15f : 0f);
            if (victim.PartnerId == cheater.Id && victim.Rng.NextDouble() < pLeave) Breakup(victim, cheater, "infidélité");
            else if (victim.PartnerId == cheater.Id)
            {
                Log(LogCat.Amour, $"{victim.FirstName} pardonne à {cheater.FirstName}… pour cette fois.");
                if (lover != null && cheater.Rng.NextDouble() < 0.6) { cheater.AffairId = -1; lover.AffairId = -1; }
            }
            // A jealous or hot-headed victim goes after the lover.
            if (lover != null && lover.Alive && (victim.Traits.Has(Quirk.Jaloux) || victim.Traits.Has(Quirk.Colerique) || victim.Traits.A < 0.35f) && victim.Stage != LifeStage.Bebe)
            {
                victim.Mind.Break = Breakdown.CriseDeColere;
                victim.Mind.BreakEnd = Now + 2f;
                victim.Agent?.Abort();
            }
        }

        public void QueueRevelation(GloubVillager informer, GloubVillager victim, GloubVillager cheater)
        {
            if (informer.Rng.NextDouble() < 0.5 + informer.Traits.A * 0.3) DiscoverAffair(cheater, victim, informer);
        }

        void LoveDaily()
        {
            var done = new HashSet<int>();
            foreach (var a in People.ToArray())
            {
                if (!a.Alive || a.PartnerId < 0 || done.Contains(a.Id)) continue;
                var b = a.Partner;
                if (b == null || !b.Alive) { a.PartnerId = -1; continue; }
                done.Add(a.Id); done.Add(b.Id);
                var ra = a.Rel(b); var rb = b.Rel(a);
                if (a.Married)
                {
                    if ((ra.Romance < 12f || rb.Romance < 12f) && (ra.Opinion < -10f || rb.Opinion < -10f) && Rng.NextDouble() < 0.4)
                    {
                        var leaver = ra.Romance < rb.Romance ? a : b;
                        Breakup(leaver, leaver == a ? b : a, "plus rien en commun");
                    }
                }
                else if ((ra.Romance < 25f || rb.Romance < 25f || ra.Opinion < -10f || rb.Opinion < -10f) && Rng.NextDouble() < 0.5)
                {
                    var leaver = ra.Romance < rb.Romance ? a : b;
                    Breakup(leaver, leaver == a ? b : a, ra.Opinion < -10f || rb.Opinion < -10f ? "trop de disputes" : "plus de flamme");
                }
            }
            // Affairs: may be discovered by the partner, or turn official.
            foreach (var c in People.ToArray())
            {
                if (c.AffairId < 0 || !c.Alive) continue;
                var victim = c.Partner;
                var lover = V.Find(c.AffairId);
                if (lover == null) { c.AffairId = -1; continue; }
                if (victim != null && Rng.NextDouble() < 0.06 + (victim.Traits.Has(Quirk.Jaloux) ? 0.05 : 0)) DiscoverAffair(c, victim, null);
                else if (victim != null && c.Rel(lover).Romance > c.Rel(victim).Romance + 25f && Rng.NextDouble() < 0.2)
                {
                    Breakup(c, victim, "pour " + lover.FirstName);
                    if (lover.PartnerId < 0) MakeCouple(c, lover);
                }
            }
        }

        void RelationshipDrift()
        {
            foreach (var p in People)
            {
                foreach (var kv in p.Relations)
                {
                    var r = kv.Value;
                    float baseOp = Kin(p.Id, kv.Key) != null ? 20f : 0f;
                    float rate = r.Opinion < baseOp ? (p.Traits.Has(Quirk.Rancunier) ? 0.01f : 0.04f) : 0.02f;
                    r.Opinion += (baseOp - r.Opinion) * rate;
                    r.Familiarity = Mathf.Max(0f, r.Familiarity - 0.01f);
                    if (kv.Key == p.PartnerId)
                    {
                        float decay = (Now - p.LastDateHour > 48f ? 4f : 1.5f) * (p.Traits.Has(Quirk.Fidele) ? 0.5f : 1f) * (p.Traits.Has(Quirk.Volage) ? 1.7f : 1f);
                        r.Romance = Mathf.Max(0f, r.Romance - decay);
                    }
                    else r.Romance = Mathf.Max(0f, r.Romance - (kv.Key == p.AffairId ? 2f : 5f));
                }
            }
        }
    }
}
