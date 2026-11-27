using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>Everything that can be dropped into the experiment world.</summary>
    public enum ElementType
    {
        BerryBush, FruitTree, Pond, River, Shelter, Campfire, StoneTools, Seeds, MedicinalHerb,
        MaleGloub, FemaleGloub, Predator, Disease, Rain, Heatwave, ColdSnap, LightningStorm, Meteor, NewGloub
    }

    public enum ExpState { Calm, Content, Stressed, Thirsty, Hungry, Exhausted, Scared, Sick, Freezing, Starving, Dehydrated, Dead }

    /// <summary>Generic causes of death. The sim records the cause whose damage dominated, or the direct cause of an instant kill.</summary>
    public enum DeathCause { None, Dehydration, Starvation, Disease, Hypothermia, Predator, Lightning, Meteor, OldAge, Heatstroke }

    public static class ExpText
    {
        public static string Cause(DeathCause c)
        {
            switch (c)
            {
                case DeathCause.Dehydration: return "Dehydration";
                case DeathCause.Starvation: return "Starvation";
                case DeathCause.Disease: return "Disease (Gloub flu)";
                case DeathCause.Hypothermia: return "Hypothermia";
                case DeathCause.Predator: return "Eaten by a predator";
                case DeathCause.Lightning: return "Struck by lightning";
                case DeathCause.Meteor: return "Hit by a meteor";
                case DeathCause.OldAge: return "Old age";
                case DeathCause.Heatstroke: return "Heatstroke";
            }
            return "Unknown";
        }

        public static string State(ExpState s)
        {
            switch (s)
            {
                case ExpState.Calm: return "CALM";
                case ExpState.Content: return "CONTENT";
                case ExpState.Stressed: return "STRESSED";
                case ExpState.Thirsty: return "THIRSTY";
                case ExpState.Hungry: return "HUNGRY";
                case ExpState.Exhausted: return "EXHAUSTED";
                case ExpState.Scared: return "SCARED";
                case ExpState.Sick: return "SICK";
                case ExpState.Freezing: return "FREEZING";
                case ExpState.Starving: return "STARVING";
                case ExpState.Dehydrated: return "DEHYDRATED";
                case ExpState.Dead: return "DEAD";
            }
            return s.ToString().ToUpperInvariant();
        }

        public static Color StateColor(ExpState s)
        {
            switch (s)
            {
                case ExpState.Calm: return new Color(0.75f, 0.85f, 0.95f);
                case ExpState.Content: return new Color(0.45f, 0.9f, 0.45f);
                case ExpState.Stressed: return new Color(1f, 0.78f, 0.2f);
                case ExpState.Thirsty: return new Color(0.45f, 0.75f, 1f);
                case ExpState.Hungry: return new Color(1f, 0.55f, 0.15f);
                case ExpState.Exhausted: return new Color(0.7f, 0.6f, 0.9f);
                case ExpState.Scared: return new Color(0.85f, 0.4f, 1f);
                case ExpState.Sick: return new Color(0.6f, 0.85f, 0.25f);
                case ExpState.Freezing: return new Color(0.6f, 0.9f, 1f);
                case ExpState.Starving: return new Color(0.95f, 0.2f, 0.15f);
                case ExpState.Dehydrated: return new Color(0.25f, 0.5f, 1f);
                case ExpState.Dead: return new Color(0.6f, 0.6f, 0.6f);
            }
            return Color.white;
        }

        public static string Element(ElementType t)
        {
            switch (t)
            {
                case ElementType.BerryBush: return "Berry bush";
                case ElementType.FruitTree: return "Fruit tree";
                case ElementType.Pond: return "Pond";
                case ElementType.River: return "River";
                case ElementType.Shelter: return "Shelter";
                case ElementType.Campfire: return "Campfire";
                case ElementType.StoneTools: return "Stone tools";
                case ElementType.Seeds: return "Seeds";
                case ElementType.MedicinalHerb: return "Medicinal herb";
                case ElementType.MaleGloub: return "Male Gloub";
                case ElementType.FemaleGloub: return "Female Gloub";
                case ElementType.Predator: return "Predator";
                case ElementType.Disease: return "Disease";
                case ElementType.Rain: return "Rain";
                case ElementType.Heatwave: return "Heatwave";
                case ElementType.ColdSnap: return "Cold snap";
                case ElementType.LightningStorm: return "Lightning storm";
                case ElementType.Meteor: return "Meteor";
                case ElementType.NewGloub: return "New Gloub";
            }
            return t.ToString();
        }

        /// <summary>Key used in experiment.json ("berry_bush", "pond", ...).</summary>
        public static string Key(ElementType t)
        {
            var s = t.ToString();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i])) sb.Append('_');
                sb.Append(char.ToLowerInvariant(s[i]));
            }
            return sb.ToString();
        }

        public static bool TryParse(string key, out ElementType t)
        {
            if (string.IsNullOrEmpty(key)) { t = ElementType.BerryBush; return false; }
            string k = key.Replace("_", "").Replace("-", "").Replace(" ", "").ToLowerInvariant();
            foreach (ElementType e in Enum.GetValues(typeof(ElementType)))
                if (e.ToString().ToLowerInvariant() == k) { t = e; return true; }
            // a few friendly aliases
            switch (k)
            {
                case "bush": case "berries": t = ElementType.BerryBush; return true;
                case "tree": case "appletree": t = ElementType.FruitTree; return true;
                case "water": case "lake": t = ElementType.Pond; return true;
                case "house": case "hut": case "home": t = ElementType.Shelter; return true;
                case "fire": t = ElementType.Campfire; return true;
                case "tools": t = ElementType.StoneTools; return true;
                case "male": case "man": case "boy": t = ElementType.MaleGloub; return true;
                case "female": case "woman": case "girl": case "wife": t = ElementType.FemaleGloub; return true;
                case "wolf": case "monster": t = ElementType.Predator; return true;
                case "virus": case "plague": case "flu": t = ElementType.Disease; return true;
                case "winter": case "cold": t = ElementType.ColdSnap; return true;
                case "storm": case "lightning": t = ElementType.LightningStorm; return true;
                case "respawn": case "gloub": t = ElementType.NewGloub; return true;
                case "herb": case "medicine": t = ElementType.MedicinalHerb; return true;
            }
            t = ElementType.BerryBush;
            return false;
        }

        public static string Duration(float hours)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(hours));
            int d = total / 24, h = total % 24;
            if (d == 0) return h + (h == 1 ? " hour" : " hours");
            return d + (d == 1 ? " day " : " days ") + h + (h == 1 ? " hour" : " hours");
        }
    }

    /// <summary>Tuning for the survival sim. Time unit: in-game hours.</summary>
    public static class ExpTune
    {
        public const float HoursPerSecond = 0.1f;   // x1 = one in-game day every 4 minutes (same as the village)
        public const float StartHour = 8f;

        // Need decay per hour (1 = satisfied, 0 = empty).
        public const float SatietyDecay = 1f / 26f;
        public const float HydrationDecay = 1f / 62f;
        public const float EnergyDecay = 1f / 20f;

        public const float HungryBelow = 0.35f, ThirstyBelow = 0.4f, DehydratedBelow = 0.2f, ExhaustedBelow = 0.15f;
        public const float StressedAbove = 0.55f;

        public const float SightRadius = 13f;
        public const float WorldRadius = 42f;

        public const float AdultAgeDays = 3f, ElderAgeDays = 24f, MaxAgeDays = 34f;
        public const float PregnancyHours = 30f;
    }

    // ---------------- experiment.json ----------------

    [Serializable]
    public sealed class ExpElementEntry
    {
        public string type = "berry_bush";
        public string by = "";
        public int day;          // series day it was added (informational)
        public float x = 9999f, z = 9999f; // optional fixed position (9999 = random spot)
        public bool HasPos => Mathf.Abs(x) < 9000f && Mathf.Abs(z) < 9000f;
    }

    [Serializable]
    public sealed class ExpConfig
    {
        public string title = "THE GLOUB EXPERIMENT";
        public int seed = 1;
        public int episode;            // > 0 shows "EPISODE N" under the title
        public int previousDeaths;     // Gloubs lost in earlier episodes
        public int startGloubs = 1;
        public float startSpeed = 1f;
        public bool slowMotionOnDeath = true;
        public bool pauseOnDeath;
        public List<ExpElementEntry> elements = new List<ExpElementEntry>();
    }
}
