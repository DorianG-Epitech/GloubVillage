using System.Collections.Generic;
using UnityEngine;

namespace Gloub.Life
{
    public enum Sex { Femme, Homme }
    public enum Orientation { Hetero, Homo, Bi }
    public enum LifeStage { Bebe, Enfant, Ado, Adulte, Ancien }

    public enum Job
    {
        Aucun, Fermier, Cueilleur, Cuisinier, Batisseur, Marchand, Garde, Enseignant, Guerisseur, Chef, Retraite, Ecolier
    }

    public enum Need { Faim, Soif, Energie, Hygiene, Social, Amusement, Confort, Accomplissement }

    public enum Emotion { Joie, Tristesse, Colere, Peur, Amour, Jalousie, Deuil, Solitude, Ennui }

    public enum Quirk
    {
        Romantique, Volage, Fidele, Jaloux, Colerique, Rancunier, Genereux, Avare, Gourmand, Paresseux,
        Travailleur, Bavard, Timide, Fetard, Optimiste, Pessimiste, Ambitieux, Curieux, Maladroit, Solitaire
    }

    public enum Breakdown { Aucune, Pleurer, Bouder, Errer, CriseDeColere, Deprime, Fugue }

    public enum LogCat { Amour, Famille, Deces, Conflit, Travail, Politique, Village }

    /// <summary>All the French strings and tuning constants in one place.</summary>
    public static class FR
    {
        public static readonly string[] NeedNames =
            { "Faim", "Soif", "Énergie", "Hygiène", "Social", "Amusement", "Confort", "Accomplissement" };

        public static readonly string[] EmotionNames =
            { "Joie", "Tristesse", "Colère", "Peur", "Amour", "Jalousie", "Deuil", "Solitude", "Ennui" };

        public static readonly Color[] EmotionColors =
        {
            new Color(1f, 0.85f, 0.25f), new Color(0.35f, 0.55f, 0.95f), new Color(0.92f, 0.25f, 0.2f),
            new Color(0.6f, 0.4f, 0.75f), new Color(1f, 0.45f, 0.65f), new Color(0.45f, 0.8f, 0.3f),
            new Color(0.45f, 0.45f, 0.5f), new Color(0.55f, 0.7f, 0.85f), new Color(0.7f, 0.65f, 0.55f)
        };

        public static string QuirkName(Quirk q, Sex s)
        {
            bool f = s == Sex.Femme;
            switch (q)
            {
                case Quirk.Romantique: return "Romantique";
                case Quirk.Volage: return "Volage";
                case Quirk.Fidele: return f ? "Fidèle" : "Fidèle";
                case Quirk.Jaloux: return f ? "Jalouse" : "Jaloux";
                case Quirk.Colerique: return "Colérique";
                case Quirk.Rancunier: return f ? "Rancunière" : "Rancunier";
                case Quirk.Genereux: return f ? "Généreuse" : "Généreux";
                case Quirk.Avare: return "Avare";
                case Quirk.Gourmand: return f ? "Gourmande" : "Gourmand";
                case Quirk.Paresseux: return f ? "Paresseuse" : "Paresseux";
                case Quirk.Travailleur: return f ? "Travailleuse" : "Travailleur";
                case Quirk.Bavard: return f ? "Bavarde" : "Bavard";
                case Quirk.Timide: return "Timide";
                case Quirk.Fetard: return f ? "Fêtarde" : "Fêtard";
                case Quirk.Optimiste: return "Optimiste";
                case Quirk.Pessimiste: return "Pessimiste";
                case Quirk.Ambitieux: return f ? "Ambitieuse" : "Ambitieux";
                case Quirk.Curieux: return f ? "Curieuse" : "Curieux";
                case Quirk.Maladroit: return f ? "Maladroite" : "Maladroit";
                case Quirk.Solitaire: return "Solitaire";
            }
            return q.ToString();
        }

        public static string JobName(Job j, Sex s)
        {
            bool f = s == Sex.Femme;
            switch (j)
            {
                case Job.Aucun: return f ? "Sans emploi" : "Sans emploi";
                case Job.Fermier: return f ? "Fermière" : "Fermier";
                case Job.Cueilleur: return f ? "Cueilleuse" : "Cueilleur";
                case Job.Cuisinier: return f ? "Cuisinière" : "Cuisinier";
                case Job.Batisseur: return f ? "Bâtisseuse" : "Bâtisseur";
                case Job.Marchand: return f ? "Marchande" : "Marchand";
                case Job.Garde: return "Garde";
                case Job.Enseignant: return f ? "Enseignante" : "Enseignant";
                case Job.Guerisseur: return f ? "Guérisseuse" : "Guérisseur";
                case Job.Chef: return f ? "Cheffe du village" : "Chef du village";
                case Job.Retraite: return f ? "Retraitée" : "Retraité";
                case Job.Ecolier: return f ? "Écolière" : "Écolier";
            }
            return j.ToString();
        }

        public static string StageName(LifeStage st, Sex s)
        {
            bool f = s == Sex.Femme;
            switch (st)
            {
                case LifeStage.Bebe: return "Bébé";
                case LifeStage.Enfant: return "Enfant";
                case LifeStage.Ado: return f ? "Adolescente" : "Adolescent";
                case LifeStage.Adulte: return f ? "Adulte" : "Adulte";
                case LifeStage.Ancien: return f ? "Ancienne" : "Ancien";
            }
            return st.ToString();
        }

        public static string BreakName(Breakdown b)
        {
            switch (b)
            {
                case Breakdown.Pleurer: return "Crise de larmes";
                case Breakdown.Bouder: return "Boude dans son coin";
                case Breakdown.Errer: return "Erre sans but";
                case Breakdown.CriseDeColere: return "Crise de colère";
                case Breakdown.Deprime: return "Déprime";
                case Breakdown.Fugue: return "Quitte le village";
            }
            return "";
        }

        public static string E(Sex s, string masc, string fem) => s == Sex.Femme ? fem : masc;

        public static readonly string[] SeasonNames = { "Printemps", "Été", "Automne", "Hiver" };

        public static readonly string[] FemaleNames =
        {
            "Lila", "Nuage", "Lune", "Kiki", "Bleuet", "Pompom", "Mimi", "Capucine", "Praline", "Myrtille",
            "Cannelle", "Perle", "Rosée", "Brindille", "Noisette", "Clochette", "Pétale", "Plume", "Luciole", "Câline",
            "Violette", "Mirabelle", "Pâquerette", "Grenadine", "Bulle", "Coquelicot", "Fraisette", "Zinzin", "Nénette", "Olive",
            "Prune", "Moumoute", "Lili", "Tulipe", "Babette", "Cerise", "Fanfreluche", "Mélisse", "Paillette", "Jonquille",
            "Iris", "Maïa", "Nina", "Loulou", "Suzette", "Margotte", "Fifi", "Ondine", "Anis", "Pimprenelle"
        };

        public static readonly string[] MaleNames =
        {
            "Glim", "Pépin", "Mochi", "Bob", "Gaston", "Patapouf", "Filou", "Biscotte", "Marcel", "Gribouille",
            "Caramel", "Pistache", "Radis", "Tonnerre", "Barnabé", "Grumeau", "Chouquette", "Zéphyr", "Patate", "Bouchon",
            "Hector", "Popol", "Ficelle", "Gédéon", "Tartempion", "Croquet", "Nougat", "Basile", "Gaufrette", "Babylas",
            "Edmond", "Grelot", "Quenotte", "Ravioli", "Schmoll", "Tibidou", "Albert", "Lucien", "Zigoto", "Brioche",
            "Octave", "Marius", "Félix", "Jojo", "Pruneau", "Cornichon", "Fernand", "Bidule", "Loustic", "Rémi"
        };

        public static readonly string[] FamilyNames =
        {
            "Gloubi", "Patapon", "Mousseline", "Bouleau", "Tartine", "Crumble", "Pissenlit", "Champignac", "Grosbisou", "Ronchon",
            "Bidouille", "Pommeau", "Gribouillis", "Fougère", "Mirliton", "Sapinou", "Chamallow", "Trognon", "Clafoutis", "Escargot"
        };
    }

    /// <summary>Global tuning. Time is in in-game hours unless named otherwise.</summary>
    public static class Tune
    {
        public const float DayLengthSeconds = 240f;          // one in-game day at x1
        public const float HoursPerSecond = 24f / DayLengthSeconds;
        public const float YearsPerDay = 1f;                 // 1 in-game day = 1 Gloub year
        public const int DaysPerSeason = 6;

        public const float AgeChild = 2f, AgeTeen = 10f, AgeAdult = 16f, AgeElder = 60f;
        public const float RetireAge = 66f;
        public const float FertileMin = 18f, FertileMax = 44f;
        public const float PregnancyHours = 20f;
        public const int SoftPopCap = 75;

        public const float WorkStart = 8f, WorkEnd = 17f;
        public const float SchoolStart = 8.5f, SchoolEnd = 15f;
        public const float NightStart = 21.5f, NightEnd = 6.5f;

        public const float MealPrice = 2f, RawPrice = 1f, DrinkPrice = 2f;
        public const float HouseBuildHours = 22f;
    }
}
