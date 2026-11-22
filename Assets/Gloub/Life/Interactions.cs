using System.Collections.Generic;
using Gloub.AI;
using UnityEngine;

namespace Gloub.Life
{
    public sealed class Interaction
    {
        public GloubVillager A, B;
        public Interactions.Kind Kind;
        public float Start, End;
        public bool Stopped, Done;
        public GloubVillager StoppedBy;
        public bool Fight => Kind == Interactions.Kind.Bagarre;
    }

    /// <summary>
    /// Pairwise social life: choosing what to say/do to someone, and the consequences on
    /// opinions, romance, thoughts, gossip, jealousy, fights and couples.
    /// </summary>
    public static class Interactions
    {
        public enum Kind { Discuter, Plaisanter, Ragoter, Complimenter, Flirter, Consoler, Insulter, Disputer, Bagarre, Reconcilier, RendezVous, Jouer, Calin, Cadeau }

        public static readonly List<Interaction> Active = new List<Interaction>();
        static readonly float[] W = new float[14];

        public static string Label(Kind k)
        {
            switch (k)
            {
                case Kind.Discuter: return "discute";
                case Kind.Plaisanter: return "plaisante";
                case Kind.Ragoter: return "raconte des ragots";
                case Kind.Complimenter: return "fait un compliment";
                case Kind.Flirter: return "drague";
                case Kind.Consoler: return "console";
                case Kind.Insulter: return "insulte";
                case Kind.Disputer: return "se dispute";
                case Kind.Bagarre: return "SE BAT !";
                case Kind.Reconcilier: return "tente de se réconcilier";
                case Kind.RendezVous: return "câlin en amoureux";
                case Kind.Jouer: return "joue";
                case Kind.Calin: return "fait un câlin";
                case Kind.Cadeau: return "offre un cadeau";
            }
            return "discute";
        }

        static string Glyph(Kind k, out Color c)
        {
            c = new Color(0.95f, 0.95f, 0.95f);
            switch (k)
            {
                case Kind.Plaisanter: c = new Color(1f, 0.85f, 0.3f); return "ha ha";
                case Kind.Ragoter: c = new Color(0.75f, 0.9f, 0.5f); return "psst…";
                case Kind.Complimenter: c = new Color(1f, 0.8f, 0.4f); return "☺";
                case Kind.Flirter: c = new Color(1f, 0.45f, 0.65f); return "♥";
                case Kind.Consoler: c = new Color(0.6f, 0.8f, 1f); return "là, là…";
                case Kind.Insulter: c = new Color(1f, 0.35f, 0.25f); return "#@!";
                case Kind.Disputer: c = new Color(1f, 0.3f, 0.2f); return "grr !";
                case Kind.Bagarre: c = new Color(1f, 0.15f, 0.1f); return "PAF !";
                case Kind.Reconcilier: c = new Color(0.7f, 1f, 0.7f); return "pardon";
                case Kind.RendezVous: c = new Color(1f, 0.4f, 0.6f); return "♥ ♥";
                case Kind.Jouer: c = new Color(1f, 0.9f, 0.4f); return "♪";
                case Kind.Calin: c = new Color(1f, 0.6f, 0.75f); return "♥";
                case Kind.Cadeau: c = new Color(1f, 0.75f, 0.3f); return "♦";
            }
            return "bla bla";
        }

        public static bool Available(GloubVillager b, GloubVillager a)
        {
            if (b == null || !b.Alive || b == a || b.Inside || b.Engaged || b.Sleeping || b.Stage == LifeStage.Bebe) return false;
            var run = b.Agent != null ? b.Agent.RunningAction as LifeAction : null;
            if (run != null && (run.Name == "Discuter" || run.Name == "Rendez-vous galant" || run.Name == "Intervenir" || run.Name == "Participer à l'événement")) return false;
            if (b.Breaking && b.Mind.Break == Breakdown.Fugue) return false;
            return true;
        }

        // ---------------- attraction

        static float Chemistry(int a, int b)
        {
            int x = a < b ? a * 7919 + b : b * 7919 + a;
            x = (x ^ 61) ^ (x >> 16); x *= 9; x ^= x >> 4; x *= 0x27d4eb2d; x ^= x >> 15;
            return (x & 0xFFFF) / 65535f;
        }

        public static bool LikesSex(GloubVillager a, Sex s)
        {
            switch (a.Orient)
            {
                case Orientation.Hetero: return s != a.Sex;
                case Orientation.Homo: return s == a.Sex;
                default: return true;
            }
        }

        /// <summary>0..1, 0 when impossible (minors, close family, age gap, orientation).</summary>
        public static float Attraction(GloubVillager a, GloubVillager b)
        {
            if (a.Age < Tune.AgeAdult || b.Age < Tune.AgeAdult) return 0f;
            if (Mathf.Abs(a.Age - b.Age) > 14f) return 0f;
            if (!LikesSex(a, b.Sex)) return 0f;
            if (a.Village.Society.CloseKin(a.Id, b.Id)) return 0f;
            var r = a.Rel(b);
            float v = Chemistry(a.Id, b.Id) * 0.6f + (r.Compat + 1f) * 0.15f + b.Prestige / 100f * 0.1f;
            if (b.Needs[Need.Hygiene] < 0.2f) v -= 0.15f;
            return Mathf.Clamp01(v);
        }

        static bool Committed(GloubVillager a) => a.PartnerId >= 0;

        static bool OpenToFlirt(GloubVillager a, GloubVillager target)
        {
            if (!Committed(a)) return true;
            if (a.PartnerId == target.Id) return true;
            if (a.AffairId == target.Id) return true;
            if (a.Traits.Has(Quirk.Fidele)) return false;
            return a.Traits.Has(Quirk.Volage) ? a.PartnerRomance < 75f : a.PartnerRomance < 22f && a.Traits.C < 0.4f;
        }

        // ---------------- choosing the interaction

        public static Kind Choose(GloubVillager a, GloubVillager b)
        {
            var t = a.Traits;
            var r = a.Rel(b);
            float op = r.Opinion;
            float anger = a.Mind.Emo[(int)Emotion.Colere] + (a.Breaking && a.Mind.Break == Breakdown.CriseDeColere ? 1.5f : 0f);
            float jealousy = 0f;
            var partner = a.Partner;
            if (partner != null && (partner.AffairId == b.Id || b.AffairId == partner.Id) && a.Relations.TryGetValue(b.Id, out var rr) && rr.KnowsAffair) jealousy = 1.5f;
            bool kids = a.IsChild && b.IsChild;
            bool kin = a.Village.Society.Kin(a.Id, b.Id) != null;
            for (int i = 0; i < W.Length; i++) W[i] = 0f;
            W[(int)Kind.Discuter] = 1f;
            if (op > -10f) W[(int)Kind.Plaisanter] = 0.3f + t.E * 0.8f;
            W[(int)Kind.Ragoter] = (t.Has(Quirk.Bavard) ? 0.9f : 0.25f) + (1f - t.A) * 0.2f;
            if (op > 15f) W[(int)Kind.Complimenter] = t.A * 0.7f;
            if (b.Mind.Mood < 38f && op > 0f && !kids) W[(int)Kind.Consoler] = 1.1f + t.A;
            if (op < -15f || anger > 0.5f) W[(int)Kind.Insulter] = ((1f - t.A) * 1.1f + anger) * (t.Has(Quirk.Colerique) ? 1.5f : 1f);
            if (op < -30f || jealousy > 0f) W[(int)Kind.Disputer] = (1f - t.A) * 0.9f + anger * 1.4f + jealousy;
            if (op < -5f && t.A > 0.45f && anger < 0.4f) W[(int)Kind.Reconcilier] = t.A * 0.8f * (t.Has(Quirk.Rancunier) ? 0.3f : 1f);
            if (kids) W[(int)Kind.Jouer] = 2.2f;
            if (kin && op > 20f) W[(int)Kind.Calin] = 0.7f;
            if (!kids && Attraction(a, b) > 0.35f && op > 10f && OpenToFlirt(a, b))
                W[(int)Kind.Flirter] = 0.35f + a.Rel(b).Romance / 60f + (t.Has(Quirk.Romantique) ? 0.5f : 0f) + (t.Has(Quirk.Timide) ? -0.2f : 0f);
            if (a.IsAdult && op > 40f && a.Money > 8f && (t.Has(Quirk.Genereux) || a.PartnerId == b.Id)) W[(int)Kind.Cadeau] = 0.25f + (t.Has(Quirk.Genereux) ? 0.4f : 0f);
            if (a.IsChief && op < -40f) W[(int)Kind.Insulter] *= 0.5f;
            if (b.IsChief) { W[(int)Kind.Insulter] *= 0.6f; W[(int)Kind.Disputer] *= 0.7f; } // respect for the chief

            float sum = 0f;
            for (int i = 0; i < W.Length; i++) sum += W[i];
            float x = (float)a.Rng.NextDouble() * sum;
            for (int i = 0; i < W.Length; i++)
            {
                x -= W[i];
                if (x <= 0f) return (Kind)i;
            }
            return Kind.Discuter;
        }

        // ---------------- lifecycle

        public static Interaction TryStart(GloubVillager a, GloubVillager b, Kind? kind)
        {
            if (a == null || !Available(b, a)) return null;
            var k = kind ?? Choose(a, b);
            if (k == Kind.RendezVous && a.PartnerId != b.Id) k = Kind.Discuter;
            float dur = k == Kind.Bagarre ? 0.4f : k == Kind.RendezVous ? 0.8f : k == Kind.Insulter ? 0.15f : 0.4f + (float)a.Rng.NextDouble() * 0.3f;
            if (a.Traits.Has(Quirk.Bavard)) dur *= 1.3f;
            return Begin(a, b, k, dur);
        }

        public static readonly int[] KindCount = new int[16];
        public static Interaction Begin(GloubVillager a, GloubVillager b, Kind k, float dur)
        {
            KindCount[(int)k]++;
            var now = a.Now;
            var it = new Interaction { A = a, B = b, Kind = k, Start = now, End = now + dur };
            if (b.Agent != null) b.Agent.Abort();
            b.EngagedWith = a;
            b.EngagedUntil = it.End;
            b.EngagedLabel = Label(k) + " avec " + a.FirstName;
            var g = Glyph(k, out var c);
            a.ShowEmote(g, c, dur);
            b.ShowEmote(k == Kind.Insulter ? "!!" : k == Kind.Flirter ? "?" : g, c, dur);
            if (k == Kind.Bagarre) StartFightFlags(it);
            Active.Add(it);
            return it;
        }

        static void StartFightFlags(Interaction it)
        {
            it.A.Fighting = true; it.B.Fighting = true;
            it.A.ShowEmote("PAF !", new Color(1f, 0.15f, 0.1f), it.End - it.Start);
            it.B.ShowEmote("BIM !", new Color(1f, 0.15f, 0.1f), it.End - it.Start);
            it.A.Village.Society.OnFightStarted(it);
        }

        /// <summary>Called every frame by the initiator's action. Returns true when finished.</summary>
        public static bool StepInteraction(Interaction it, GloubVillager a)
        {
            if (it == null) return true;
            if (!it.B.Alive || !it.A.Alive) it.Stopped = true;
            return it.Stopped || it.Done || a.Now >= it.End;
        }

        public static void Finish(Interaction it, bool completed)
        {
            if (it == null) return;
            if (!it.Done)
            {
                it.Done = true;
                if (completed || it.Stopped || it.A.Now >= it.End - 0.05f) Resolve(it);
            }
            Release(it);
        }

        static void Release(Interaction it)
        {
            Active.Remove(it);
            if (it.B.EngagedWith == it.A && it.B.EngagedUntil <= it.End + 0.001f) { it.B.EngagedUntil = 0f; it.B.EngagedWith = null; it.B.EngagedLabel = null; }
            if (it.A.EngagedWith == it.B && it.A.EngagedUntil <= it.End + 0.001f) { it.A.EngagedUntil = 0f; it.A.EngagedWith = null; it.A.EngagedLabel = null; }
            if (it.Fight) { it.A.Fighting = false; it.B.Fighting = false; }
        }

        public static void StopFight(GloubVillager fighter, GloubVillager by)
        {
            if (fighter == null) return;
            for (int i = 0; i < Active.Count; i++)
            {
                var it = Active[i];
                if (!it.Fight || (it.A != fighter && it.B != fighter) || it.Stopped) continue;
                it.Stopped = true;
                it.StoppedBy = by;
                by.ShowEmote("STOP !", new Color(0.4f, 0.6f, 1f), 0.4f);
                by.Village.Society.Log(LogCat.Conflit, $"{by.FirstName} ({FR.JobName(by.Job, by.Sex)}) sépare {it.A.FirstName} et {it.B.FirstName}.");
                by.Prestige = Mathf.Min(100f, by.Prestige + 2f);
                by.Think("aide", it.A);
            }
        }

        /// <summary>Frame tick for interactions where both sides are engaged (fights started by tantrums).</summary>
        public static void TickAll(float now)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var it = Active[i];
                if (it.A == null || it.B == null || !it.A.Alive || !it.B.Alive) { it.Done = true; Release(it); continue; }
                bool both = it.A.EngagedWith == it.B;
                if (both && (now >= it.End || it.Stopped) || now > it.End + 0.6f) Finish(it, true);
            }
        }

        // ---------------- spontaneous encounters while walking

        public static void Encounter(GloubVillager a)
        {
            if (a.Engaged || a.Sleeping || a.Stage == LifeStage.Bebe) return;
            var vs = a.Village.Villagers;
            GloubVillager near = null;
            float best = 2.6f;
            for (int i = 0; i < vs.Count; i++)
            {
                var o = vs[i];
                if (o == a || !o.Alive || o.Inside || o.Stage == LifeStage.Bebe) continue;
                float d = a.Dist(o.Pos);
                if (d < best) { best = d; near = o; }
            }
            if (near == null) return;
            var r = a.Rel(near);
            r.Familiarity = Mathf.Min(1f, r.Familiarity + 0.01f);
            near.Rel(a).Familiarity = r.Familiarity;
            if (a.Now - r.LastHour < 3f) return;
            r.LastHour = a.Now;
            float anger = a.Mind.Emo[(int)Emotion.Colere];
            if (r.Opinion < -45f && (anger > 0.5f || a.Traits.Has(Quirk.Colerique)) && a.Rng.NextDouble() < 0.25 * (1.2f - a.Traits.A) && Available(near, a) && a.IsAdult == near.IsAdult)
            {
                // Hatred boils over: a fight starts right here.
                if (a.Agent != null) a.Agent.Abort();
                var it = Begin(a, near, Kind.Bagarre, 0.4f);
                a.EngagedWith = near; a.EngagedUntil = it.End; a.EngagedLabel = "SE BAT avec " + near.FirstName;
                return;
            }
            if (r.Opinion < -20f && a.Rng.NextDouble() < 0.3)
            {
                a.ShowEmote("pff", new Color(1f, 0.5f, 0.4f), 0.2f);
                near.AddOpinion(a, -1.5f);
                return;
            }
            if (r.Opinion > 20f || a.Traits.E > 0.6f)
            {
                a.ShowEmote(r.Opinion > 40f ? "☺" : "salut !", new Color(0.95f, 0.95f, 0.8f), 0.15f);
                a.AddOpinion(near, 0.6f);
                near.AddOpinion(a, 0.6f);
                a.Needs[Need.Social] += 0.03f;
            }
        }

        // ---------------- consequences

        static void Witnesses(GloubVillager a, GloubVillager b, float radius, System.Action<GloubVillager> f)
        {
            var vs = a.Village.Villagers;
            for (int i = 0; i < vs.Count; i++)
            {
                var w = vs[i];
                if (w == a || w == b || !w.Alive || w.Inside || w.Sleeping || w.Stage == LifeStage.Bebe) continue;
                if (w.Dist(a.Pos) < radius) f(w);
            }
        }

        static void Resolve(Interaction it)
        {
            var a = it.A; var b = it.B;
            var ra = a.Rel(b); var rb = b.Rel(a);
            var soc = a.Village.Society;
            ra.Talks++; rb.Talks++;
            ra.Familiarity = Mathf.Min(1f, ra.Familiarity + 0.06f); rb.Familiarity = ra.Familiarity;
            ra.LastHour = rb.LastHour = a.Now;
            float compat = 0.6f + (ra.Compat + 1f) * 0.4f; // 0.6..1.4
            float social = 0.35f;
            switch (it.Kind)
            {
                case Kind.Discuter:
                    a.AddOpinion(b, 3f * compat); b.AddOpinion(a, 3f * compat);
                    if (a.Rng.NextDouble() < 0.35) { a.Think("bonne_discussion", b); b.Think("bonne_discussion", a); }
                    if (b.Needs[Need.Hygiene] < 0.15f) a.AddOpinion(b, -3f);
                    if (a.Job == b.Job && a.HasRealJob) { a.AddOpinion(b, 1.5f); b.AddOpinion(a, 1.5f); }
                    break;
                case Kind.Plaisanter:
                    if (b.Rng.NextDouble() < 0.45 + b.Traits.E * 0.3 + (compat - 1f) * 0.5f)
                    { b.AddOpinion(a, 6f); a.AddOpinion(b, 2f); b.Think("blague", a); b.Needs[Need.Amusement] += 0.15f; a.Needs[Need.Amusement] += 0.1f; }
                    else { b.AddOpinion(a, -1.5f); b.ShowEmote("…", Color.gray, 0.2f); }
                    break;
                case Kind.Ragoter:
                    Gossip(a, b);
                    a.Think("ragots"); b.Think("ragots");
                    break;
                case Kind.Complimenter:
                    b.AddOpinion(a, 7f); a.AddOpinion(b, 2f); b.Think("compliment", a);
                    break;
                case Kind.Consoler:
                    b.AddOpinion(a, 9f); a.AddOpinion(b, 3f);
                    b.Think("console", a); a.Think("a_console", b);
                    b.Mind.ScaleGrief(0.85f);
                    if (b.Breaking && b.Mind.Break != Breakdown.Fugue) b.Mind.BreakEnd = Mathf.Min(b.Mind.BreakEnd, b.Now + 0.3f);
                    break;
                case Kind.Insulter:
                    b.AddOpinion(a, -12f); a.AddOpinion(b, -2f); b.Think("insulte", a);
                    if (b.Traits.A < 0.4f && b.Rng.NextDouble() < 0.5) { a.AddOpinion(b, -6f); a.Think("insulte", b); b.ShowEmote("#@!", new Color(1f, 0.3f, 0.2f), 0.2f); }
                    Witnesses(a, b, 7f, w => w.AddOpinion(a, -2f));
                    social = 0.05f;
                    break;
                case Kind.Disputer:
                    a.AddOpinion(b, -10f); b.AddOpinion(a, -12f);
                    a.Think("dispute", b); b.Think("dispute", a);
                    social = 0.05f;
                    Witnesses(a, b, 7f, w =>
                    {
                        w.Think("bagarre_vue");
                        if (w.IsChild && (w.MotherId == a.Id || w.FatherId == a.Id) && (w.MotherId == b.Id || w.FatherId == b.Id)) w.Think("parent_dispute");
                    });
                    float pFight = (a.Mind.Emo[(int)Emotion.Colere] + b.Mind.Emo[(int)Emotion.Colere]) * 0.25f * (2f - a.Traits.A - b.Traits.A)
                                   * (a.Traits.Has(Quirk.Colerique) || b.Traits.Has(Quirk.Colerique) ? 1.6f : 1f);
                    if (a.Rng.NextDouble() < pFight && a.IsAdult == b.IsAdult && Available(b, a) || ra.Opinion < -75f && a.Rng.NextDouble() < 0.35)
                    {
                        soc.Log(LogCat.Conflit, $"La dispute entre {a.FirstName} et {b.FirstName} tourne à la bagarre !");
                        var f = Begin(a, b, Kind.Bagarre, 0.4f);
                        a.EngagedWith = b; a.EngagedUntil = f.End; a.EngagedLabel = "SE BAT avec " + b.FirstName;
                    }
                    else if (a.Rng.NextDouble() < 0.25) soc.Log(LogCat.Conflit, $"{a.FirstName} et {b.FirstName} se sont violemment disputé(e)s.");
                    break;
                case Kind.Bagarre:
                    ResolveFight(it);
                    social = 0f;
                    break;
                case Kind.Reconcilier:
                    float accept = b.Traits.A * 0.7f + 0.25f - (b.Traits.Has(Quirk.Rancunier) ? 0.35f : 0f) + (rb.Opinion > -40f ? 0.15f : -0.1f);
                    if (b.Rng.NextDouble() < accept)
                    {
                        ra.Opinion = Mathf.Max(ra.Opinion + 22f, 5f); rb.Opinion = Mathf.Max(rb.Opinion + 22f, 5f);
                        a.Mind.List.RemoveAll(x => x.OtherId == b.Id && (x.Def.Emo == Emotion.Colere));
                        b.Mind.List.RemoveAll(x => x.OtherId == a.Id && (x.Def.Emo == Emotion.Colere));
                        a.Think("reconcilie", b); b.Think("reconcilie", a);
                        if (ra.Fights > 0 || rb.Opinion < 30f) soc.Log(LogCat.Conflit, $"{a.FirstName} et {b.FirstName} se sont réconcilié(e)s.");
                        a.ShowEmote("♥", new Color(0.6f, 1f, 0.6f), 0.2f); b.ShowEmote("♥", new Color(0.6f, 1f, 0.6f), 0.2f);
                    }
                    else { a.AddOpinion(b, -4f); b.ShowEmote("non.", new Color(1f, 0.5f, 0.4f), 0.2f); }
                    break;
                case Kind.Jouer:
                    a.AddOpinion(b, 4f); b.AddOpinion(a, 4f);
                    a.Needs[Need.Amusement] += 0.2f; b.Needs[Need.Amusement] += 0.2f;
                    a.Think("joue"); b.Think("joue");
                    break;
                case Kind.Calin:
                    a.AddOpinion(b, 3f); b.AddOpinion(a, 4f);
                    a.Needs[Need.Confort] += 0.1f; b.Needs[Need.Confort] += 0.1f;
                    break;
                case Kind.Cadeau:
                    a.Money -= 3f; soc.Treasury += 3f;
                    b.AddOpinion(a, 10f); b.Think("cadeau", a);
                    if (a.PartnerId == b.Id) { rb.Romance = Mathf.Min(100f, rb.Romance + 6f); }
                    break;
                case Kind.Flirter:
                    ResolveFlirt(a, b, ra, rb);
                    break;
                case Kind.RendezVous:
                    ResolveDate(a, b, ra, rb);
                    social = 0.5f;
                    break;
            }
            a.Needs[Need.Social] += social * Mathf.Lerp(1.2f, 0.85f, a.Traits.E);
            b.Needs[Need.Social] += social * 0.8f * Mathf.Lerp(1.2f, 0.85f, b.Traits.E);
        }

        static void Gossip(GloubVillager a, GloubVillager b)
        {
            // a talks about a third Gloub c that both know; b's opinion drifts toward a's.
            GloubVillager c = null; float strongest = 15f;
            foreach (var kv in a.Relations)
            {
                if (kv.Key == b.Id) continue;
                var o = a.Village.Find(kv.Key);
                if (o == null || !o.Alive) continue;
                float s = Mathf.Abs(kv.Value.Opinion) + (kv.Value.KnowsAffair ? 60f : 0f);
                if (s > strongest) { strongest = s; c = o; }
            }
            if (c == null) { a.AddOpinion(b, 2f); b.AddOpinion(a, 2f); return; }
            var rac = a.Rel(c); var rbc = b.Rel(c);
            float trust = Mathf.Clamp01(0.4f + b.Opinion(a) / 100f);
            rbc.Opinion = Mathf.Clamp(rbc.Opinion + (rac.Opinion - rbc.Opinion) * 0.15f * trust, -100f, 100f);
            a.AddOpinion(b, 2f); b.AddOpinion(a, 2.5f);
            if (rac.KnowsAffair && c.AffairId >= 0 && !rbc.KnowsAffair && b.Rng.NextDouble() < 0.6 + trust * 0.3)
            {
                rbc.KnowsAffair = true;
                var cheated = c.Partner;
                if (cheated == b) b.Village.Society.DiscoverAffair(c, b, a);
                else if (cheated != null)
                {
                    var rbx = b.Rel(cheated);
                    if (rbx.Opinion > 30f && b.Rng.NextDouble() < 0.5) b.Village.Society.QueueRevelation(b, cheated, c);
                }
            }
        }

        static void ResolveFight(Interaction it)
        {
            var a = it.A; var b = it.B;
            var soc = a.Village.Society;
            float pa = a.SizeGene * (a.Health + 0.3f) * (a.Stage == LifeStage.Ancien ? 0.6f : 1f) * (0.8f + a.Mind.Emo[(int)Emotion.Colere] * 0.4f) * (0.7f + (float)a.Rng.NextDouble() * 0.6f);
            float pb = b.SizeGene * (b.Health + 0.3f) * (b.Stage == LifeStage.Ancien ? 0.6f : 1f) * (0.8f + b.Mind.Emo[(int)Emotion.Colere] * 0.4f) * (0.7f + (float)b.Rng.NextDouble() * 0.6f);
            var win = pa >= pb ? a : b; var lose = win == a ? b : a;
            float dmg = it.Stopped ? 0.06f : 0.12f + (float)a.Rng.NextDouble() * 0.16f;
            lose.Injury = Mathf.Min(1f, lose.Injury + dmg * 2f);
            lose.Health = Mathf.Max(0.05f, lose.Health - dmg);
            win.Injury = Mathf.Min(1f, win.Injury + dmg * 0.6f);
            win.Health = Mathf.Max(0.05f, win.Health - dmg * 0.3f);
            lose.Think("bagarre_perdue", win);
            if (win.Traits.A < 0.45f) win.Think("bagarre_gagnee", lose); else win.Think("dispute", lose);
            a.AddOpinion(b, -15f); b.AddOpinion(a, -15f);
            a.Rel(b).Fights++; b.Rel(a).Fights++;
            a.Prestige = Mathf.Max(0f, a.Prestige - 4f); b.Prestige = Mathf.Max(0f, b.Prestige - 3f);
            win.Prestige = Mathf.Min(100f, win.Prestige + 1f);
            lose.RefreshSpeed();
            soc.FightsToday++;
            soc.Log(LogCat.Conflit, it.Stopped
                ? $"Bagarre entre {a.FirstName} et {b.FirstName} (arrêtée par {it.StoppedBy?.FirstName})."
                : $"{win.FirstName} a mis une raclée à {lose.FirstName} !");
            Witnesses(a, b, 9f, w =>
            {
                w.Think("bagarre_vue");
                w.AddOpinion(a, -3f); w.AddOpinion(b, -2f);
            });
        }

        static void ResolveFlirt(GloubVillager a, GloubVillager b, Relation ra, Relation rb)
        {
            var soc = a.Village.Society;
            float attrA = Attraction(a, b);
            float gain = 8f * (0.5f + attrA) * (a.Traits.Has(Quirk.Romantique) ? 1.4f : 1f);
            ra.Romance = Mathf.Min(100f, ra.Romance + gain);
            float attrB = Attraction(b, a);
            bool receptive = attrB > 0.35f && OpenToFlirt(b, a) && rb.Opinion > -5f;
            // Jealousy: partners who see this.
            Witnesses(a, b, 9f, w =>
            {
                if (w.PartnerId == a.Id && a.PartnerId == w.Id && b.Id != w.Id || w.PartnerId == b.Id && b.PartnerId == w.Id && receptive)
                {
                    var flirtedBy = w.PartnerId == a.Id ? a : b;
                    var rival = flirtedBy == a ? b : a;
                    w.Think("jaloux", rival);
                    w.AddOpinion(rival, -10f);
                    w.AddOpinion(flirtedBy, -5f);
                    w.Rel(flirtedBy).Romance = Mathf.Max(0f, w.Rel(flirtedBy).Romance - 4f);
                    w.ShowEmote("!!", new Color(0.5f, 0.85f, 0.3f), 0.4f);
                }
                if (a.AffairId == b.Id && w.Rel(a).Familiarity > 0.05f) { w.Rel(a).KnowsAffair = true; }
            });
            if (receptive)
            {
                rb.Romance = Mathf.Min(100f, rb.Romance + gain * (0.6f + attrB));
                b.AddOpinion(a, 4f); a.AddOpinion(b, 3f);
                b.Think("flirt", a); a.Think("flirt", b);
                soc.CheckCouple(a, b);
            }
            else
            {
                a.Think("rateau", b);
                a.AddOpinion(b, -2f);
                ra.Romance = Mathf.Max(0f, ra.Romance - 6f);
                b.ShowEmote("bof", Color.gray, 0.25f);
                if (b.PartnerId >= 0) b.AddOpinion(a, -3f);
            }
        }

        static void ResolveDate(GloubVillager a, GloubVillager b, Relation ra, Relation rb)
        {
            var soc = a.Village.Society;
            float q = 0.5f + (ra.Compat + 1f) * 0.25f;
            ra.Romance = Mathf.Min(100f, ra.Romance + 5f * q * (a.Traits.Has(Quirk.Romantique) ? 1.3f : 1f));
            rb.Romance = Mathf.Min(100f, rb.Romance + 5f * q * (b.Traits.Has(Quirk.Romantique) ? 1.3f : 1f));
            a.AddOpinion(b, 3f); b.AddOpinion(a, 3f);
            a.Think("rendezvous", b); b.Think("rendezvous", a);
            a.Needs[Need.Confort] += 0.15f; b.Needs[Need.Confort] += 0.15f;
            b.LastDateHour = a.Now;
            if (b.Mind.Mood < 35f) { b.Think("console", a); b.Mind.ScaleGrief(0.85f); }
            soc.ConsiderProposal(a, b);
        }
    }
}
