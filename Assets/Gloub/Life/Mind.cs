using System.Collections.Generic;
using UnityEngine;

namespace Gloub.Life
{
    /// <summary>Eight needs in 0..1 (1 = satisfied) with personality-dependent decay per in-game hour.</summary>
    public sealed class LifeNeeds
    {
        public readonly float[] V = { 0.8f, 0.8f, 0.8f, 0.8f, 0.7f, 0.7f, 0.7f, 0.6f };
        public readonly float[] Decay = { 1f / 16f, 1f / 14f, 1f / 24f, 1f / 30f, 1f / 22f, 1f / 20f, 1f / 22f, 1f / 30f };

        public float this[Need n] { get => V[(int)n]; set => V[(int)n] = Mathf.Clamp01(value); }

        public void Configure(Traits t, LifeStage stage)
        {
            Decay[(int)Need.Social] *= Mathf.Lerp(0.55f, 1.45f, t.E) * (t.Has(Quirk.Solitaire) ? 0.7f : 1f) * (t.Has(Quirk.Bavard) ? 1.15f : 1f);
            Decay[(int)Need.Amusement] *= Mathf.Lerp(0.75f, 1.3f, t.O) * (t.Has(Quirk.Fetard) ? 1.25f : 1f);
            Decay[(int)Need.Faim] *= t.Has(Quirk.Gourmand) ? 1.25f : 1f;
            Decay[(int)Need.Energie] *= t.Has(Quirk.Paresseux) ? 1.2f : 1f;
            Decay[(int)Need.Accomplissement] *= Mathf.Lerp(0.6f, 1.4f, t.C) * (t.Has(Quirk.Travailleur) ? 1.3f : 1f) * (t.Has(Quirk.Ambitieux) ? 1.2f : 1f);
        }

        public void Tick(float h, bool sleeping, LifeStage stage, bool inside, bool winter)
        {
            for (int i = 0; i < V.Length; i++)
            {
                float d = Decay[i];
                if (stage == LifeStage.Bebe)
                {
                    if (i == (int)Need.Faim) d = 1f / 9f;
                    else if (i == (int)Need.Social) d = 1f / 9f;
                    else d *= 0.3f;
                }
                else if (stage == LifeStage.Enfant && i == (int)Need.Accomplissement) d = 0f;
                if (sleeping)
                {
                    if (i == (int)Need.Energie) { V[i] = Mathf.Clamp01(V[i] + h / 6.5f); continue; }
                    if (i == (int)Need.Confort) { V[i] = Mathf.Clamp01(V[i] + h * (inside ? 0.12f : -0.03f)); continue; }
                    d *= 0.35f;
                }
                if (i == (int)Need.Confort && winter && !inside) d *= 1.6f;
                V[i] = Mathf.Clamp01(V[i] - d * h);
            }
        }

        /// <summary>Urgency 0..~1.7: gentle above 0.55, then rises sharply (from the first version of the village).</summary>
        public static float Urgency(float value)
        {
            float deficit = 1f - Mathf.Clamp01(value);
            if (value > 0.58f) return deficit * 0.28f;
            float t = Mathf.InverseLerp(0.58f, 0.02f, value);
            return 0.28f + Mathf.Pow(t, 1.35f) * 1.45f;
        }
    }

    public sealed class ThoughtDef
    {
        public string Key, Text;
        public float Mood, Hours;
        public Emotion Emo;
        public int MaxStack;
        public ThoughtDef(string key, string text, float mood, float hours, Emotion emo, int maxStack = 1)
        { Key = key; Text = text; Mood = mood; Hours = hours; Emo = emo; MaxStack = maxStack; }
    }

    public sealed class Thought
    {
        public ThoughtDef Def;
        public string Text;
        public float Mood, Start, End;
        public int OtherId;
        public float Fade(float now)
        {
            float dur = Mathf.Max(0.01f, End - Start);
            return Mathf.Clamp01((End - now) / (dur * 0.5f));
        }
    }

    public static class Thoughts
    {
        static readonly Dictionary<string, ThoughtDef> Defs = new Dictionary<string, ThoughtDef>();
        static void D(string key, string text, float mood, float hours, Emotion emo, int stack = 1) => Defs[key] = new ThoughtDef(key, text, mood, hours, emo, stack);

        static Thoughts()
        {
            D("repas_bon", "A mangé un bon repas", 6, 6, Emotion.Joie);
            D("repas_cru", "A mangé un truc cru", -2, 5, Emotion.Tristesse);
            D("fruit", "A grignoté un fruit", 1, 4, Emotion.Joie);
            D("poisson", "A pêché un poisson", 6, 10, Emotion.Joie);
            D("bonne_discussion", "Bonne discussion avec {0}", 4, 8, Emotion.Joie, 3);
            D("blague", "{0} l'a fait rire", 6, 8, Emotion.Joie, 2);
            D("compliment", "{0} lui a fait un compliment", 7, 12, Emotion.Joie, 2);
            D("ragots", "A papoté sur le dos de {0}", 3, 6, Emotion.Joie);
            D("insulte", "Insulté(e) par {0}", -9, 16, Emotion.Colere, 3);
            D("dispute", "S'est disputé(e) avec {0}", -11, 20, Emotion.Colere, 3);
            D("bagarre_perdue", "S'est fait tabasser par {0}", -18, 30, Emotion.Peur, 2);
            D("bagarre_gagnee", "A cogné {0}", 4, 12, Emotion.Colere, 2);
            D("reconcilie", "S'est réconcilié(e) avec {0}", 9, 24, Emotion.Joie, 2);
            D("console", "{0} l'a consolé(e)", 9, 14, Emotion.Joie, 2);
            D("a_console", "A consolé {0}", 4, 10, Emotion.Joie, 2);
            D("flirt", "{0} lui a fait les yeux doux", 8, 14, Emotion.Amour, 2);
            D("rateau", "Râteau de la part de {0}", -10, 24, Emotion.Tristesse);
            D("rendezvous", "Moment tendre avec {0}", 10, 14, Emotion.Amour);
            D("nouveau_couple", "Sort avec {0} !", 18, 60, Emotion.Amour);
            D("mariage", "S'est marié(e) avec {0} !", 30, 110, Emotion.Joie);
            D("invite_mariage", "Belle noce de {0}", 8, 24, Emotion.Joie, 2);
            D("rupture", "Rupture avec {0}", -24, 96, Emotion.Tristesse);
            D("largue", "Largué(e) par {0}", -32, 120, Emotion.Tristesse);
            D("divorce", "Divorce avec {0}", -30, 140, Emotion.Tristesse);
            D("trompe", "Trompé(e) par {0} !", -38, 150, Emotion.Jalousie);
            D("jaloux", "Jaloux/se : {0} drague quelqu'un", -12, 18, Emotion.Jalousie, 2);
            D("demasque", "Sa liaison a été découverte", -16, 48, Emotion.Peur);
            D("liaison", "Liaison secrète avec {0}", 6, 24, Emotion.Amour);
            D("enceinte", "Attend un bébé !", 14, 30, Emotion.Joie);
            D("naissance", "Naissance de {0} !", 30, 80, Emotion.Joie, 3);
            D("petit_enfant", "Petit-enfant : {0} est né(e)", 14, 48, Emotion.Joie, 3);
            D("deuil_conjoint", "Deuil : {0} est mort(e)", -45, 260, Emotion.Deuil);
            D("deuil_enfant", "Deuil : son enfant {0}", -50, 260, Emotion.Deuil, 3);
            D("deuil_parent", "Deuil : {0}, son parent", -30, 180, Emotion.Deuil, 2);
            D("deuil_famille", "Deuil : {0}", -18, 120, Emotion.Deuil, 3);
            D("deuil_ami", "Deuil : son ami(e) {0}", -15, 100, Emotion.Deuil, 3);
            D("ennemi_mort", "Pas mécontent(e) que {0} soit mort(e)", 6, 48, Emotion.Joie);
            D("vu_mort", "A vu un cadavre", -7, 14, Emotion.Peur);
            D("funerailles", "Funérailles de {0}", -4, 20, Emotion.Deuil, 2);
            D("recueilli", "S'est recueilli(e) sur la tombe de {0}", 5, 18, Emotion.Tristesse);
            D("fete", "Fête au village !", 12, 24, Emotion.Joie);
            D("danse", "A dansé au feu de camp", 6, 8, Emotion.Joie);
            D("verre", "A bu un verre à la taverne", 5, 8, Emotion.Joie);
            D("joue", "A bien joué", 6, 8, Emotion.Joie);
            D("contemple", "A contemplé le paysage", 4, 8, Emotion.Joie);
            D("balade", "Belle balade", 4, 8, Emotion.Joie);
            D("ecole_bien", "A appris plein de choses", 4, 10, Emotion.Joie);
            D("ecole_nul", "L'école c'est nul", -3, 8, Emotion.Ennui);
            D("bon_travail", "Fier/fière de son travail", 5, 10, Emotion.Joie);
            D("progres", "Devient meilleur(e) dans son métier", 6, 24, Emotion.Joie);
            D("aide", "A aidé {0}", 5, 12, Emotion.Joie, 2);
            D("nourri", "Ses parents s'occupent bien de lui/elle", 5, 10, Emotion.Joie);
            D("bebe_pleure", "Le bébé a pleuré toute la nuit", -4, 12, Emotion.Tristesse);
            D("dormi_dehors", "A dormi dehors", -10, 14, Emotion.Tristesse);
            D("bien_dormi", "A bien dormi", 4, 8, Emotion.Joie);
            D("cauchemar", "A fait un cauchemar", -5, 8, Emotion.Peur);
            D("demenage", "A emménagé dans un nouveau chez-soi", 12, 48, Emotion.Joie);
            D("maison_construite", "A construit une maison", 10, 30, Emotion.Joie);
            D("elu", "Élu(e) chef du village !", 25, 96, Emotion.Joie);
            D("perdu_election", "A perdu l'élection", -10, 48, Emotion.Tristesse);
            D("chef_nul", "Le chef ne fait rien de bien", -5, 24, Emotion.Colere);
            D("salaire_baisse", "Salaires baissés par le chef", -6, 36, Emotion.Colere);
            D("salaire_hausse", "Augmentation de salaire !", 6, 36, Emotion.Joie);
            D("soupe", "Soupe populaire du chef", 4, 24, Emotion.Joie);
            D("vol", "A volé à manger", 3, 10, Emotion.Peur);
            D("attrape", "Pris(e) la main dans le sac", -16, 48, Emotion.Peur);
            D("vole_village", "Il y a un voleur au village", -4, 24, Emotion.Peur);
            D("bagarre_vue", "A vu une bagarre", -4, 10, Emotion.Peur, 2);
            D("ami_parti", "{0} a quitté le village", -14, 96, Emotion.Tristesse, 2);
            D("nouveau_venu", "Un nouveau venu au village", 2, 24, Emotion.Joie);
            D("gueri", "Guéri(e) !", 8, 24, Emotion.Joie);
            D("malade_soin", "Soigné(e) par {0}", 5, 12, Emotion.Joie);
            D("crise", "A craqué", -4, 18, Emotion.Tristesse);
            D("pas_de_travail", "Personne ne veut de lui/elle", -6, 24, Emotion.Tristesse);
            D("nouveau_metier", "Nouveau métier", 4, 24, Emotion.Joie);
            D("adulte", "Est devenu(e) adulte !", 10, 48, Emotion.Joie);
            D("retraite", "Enfin la retraite", 8, 48, Emotion.Joie);
            D("cadeau", "{0} lui a offert un cadeau", 9, 20, Emotion.Amour, 2);
            D("parent_dispute", "Ses parents se disputent", -6, 16, Emotion.Peur);
            D("hiver", "Il fait froid", -3, 12, Emotion.Tristesse);
        }

        public static ThoughtDef Get(string key) => Defs.TryGetValue(key, out var d) ? d : null;
    }

    public sealed class Relation
    {
        public int Other;
        public float Opinion;      // -100..100
        public float Romance;      // 0..100
        public float Familiarity;  // 0..1
        public float Compat;       // -1..1 from personalities
        public float LastHour = -999f;
        public int Talks, Fights;
        public bool Ex;
        public bool KnowsAffair;   // knows the other one cheats on their partner
    }

    /// <summary>
    /// Thoughts (RimWorld-style moodlets with expiry) + situational moodlets -> mood 0..100 and
    /// emotion levels 0..1. Emotions are derived from the active thoughts so they decay naturally.
    /// </summary>
    public sealed class Mind
    {
        public readonly List<Thought> List = new List<Thought>(16);
        public readonly List<KeyValuePair<string, float>> Situational = new List<KeyValuePair<string, float>>(8);
        public readonly float[] Emo = new float[9];
        public float Mood = 55f;
        public float Baseline;
        public Breakdown Break;
        public float BreakEnd;
        public float LowMoodHours;
        public float BreakCooldownUntil;

        public Thought Add(string key, float now, int otherId = -1, string otherName = null, float scale = 1f, Traits t = null)
        {
            var def = Thoughts.Get(key);
            if (def == null) return null;
            int same = 0;
            Thought oldest = null;
            for (int i = 0; i < List.Count; i++)
            {
                var th = List[i];
                if (th.Def != def) continue;
                if (th.OtherId == otherId)
                {
                    th.Start = now; th.End = now + def.Hours;
                    return th;
                }
                same++;
                if (oldest == null || th.Start < oldest.Start) oldest = th;
            }
            if (same >= def.MaxStack && oldest != null) List.Remove(oldest);
            float m = def.Mood * scale;
            if (t != null)
            {
                if (m < 0f) m *= (0.7f + t.N * 0.6f) * (t.Has(Quirk.Pessimiste) ? 1.2f : 1f) * (t.Has(Quirk.Optimiste) ? 0.8f : 1f);
                else m *= (t.Has(Quirk.Optimiste) ? 1.2f : 1f) * (t.Has(Quirk.Pessimiste) ? 0.8f : 1f);
                if (def.Emo == Emotion.Jalousie && t.Has(Quirk.Jaloux)) m *= 1.6f;
                if (def.Emo == Emotion.Colere && t.Has(Quirk.Colerique)) m *= 1.3f;
                if (def.Emo == Emotion.Amour && t.Has(Quirk.Romantique)) m *= 1.3f;
            }
            float hours = def.Hours;
            if (t != null && m < 0f && t.Has(Quirk.Rancunier) && (def.Emo == Emotion.Colere || def.Emo == Emotion.Jalousie)) hours *= 1.8f;
            var thought = new Thought
            {
                Def = def, Mood = m, Start = now, End = now + hours, OtherId = otherId,
                Text = otherName != null ? string.Format(def.Text, otherName) : def.Text.Replace("{0}", "?")
            };
            List.Add(thought);
            return thought;
        }

        public bool HasThought(string key, int otherId = -2)
        {
            for (int i = 0; i < List.Count; i++)
                if (List[i].Def.Key == key && (otherId == -2 || List[i].OtherId == otherId)) return true;
            return false;
        }

        public void RemoveAll(string key)
        {
            List.RemoveAll(t => t.Def.Key == key);
        }

        public void ScaleGrief(float factor)
        {
            for (int i = 0; i < List.Count; i++)
                if (List[i].Def.Emo == Emotion.Deuil) List[i].End = List[i].Start + (List[i].End - List[i].Start) * factor;
        }

        public void Recompute(float now, LifeNeeds needs, float romanceWithPartner)
        {
            List.RemoveAll(t => t.End <= now);
            for (int i = 0; i < Emo.Length; i++) Emo[i] = 0f;
            float sum = 0f;
            for (int i = 0; i < List.Count; i++)
            {
                var th = List[i];
                float f = th.Fade(now);
                sum += th.Mood * f;
                Emo[(int)th.Def.Emo] += Mathf.Abs(th.Mood) / 30f * f;
            }
            for (int i = 0; i < Situational.Count; i++)
            {
                sum += Situational[i].Value;
                if (Situational[i].Value < 0) Emo[(int)Emotion.Tristesse] += -Situational[i].Value / 60f;
            }
            Emo[(int)Emotion.Solitude] = Mathf.Clamp01(1f - needs[Need.Social] * 1.3f);
            Emo[(int)Emotion.Ennui] = Mathf.Clamp01(1f - needs[Need.Amusement] * 1.3f);
            Emo[(int)Emotion.Amour] += romanceWithPartner / 130f;
            Emo[(int)Emotion.Tristesse] += Emo[(int)Emotion.Deuil] * 0.4f + Emo[(int)Emotion.Solitude] * 0.25f;
            for (int i = 0; i < Emo.Length; i++) Emo[i] = Mathf.Clamp01(Emo[i]);
            float target = Mathf.Clamp(50f + Baseline + sum, 0f, 100f);
            Mood = Mathf.Lerp(Mood, target, 0.35f);
        }

        public Emotion Dominant(out float level)
        {
            int best = 0; level = 0f;
            for (int i = 0; i < Emo.Length; i++)
                if (Emo[i] > level) { level = Emo[i]; best = i; }
            return (Emotion)best;
        }
    }
}
