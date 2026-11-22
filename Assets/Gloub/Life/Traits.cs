using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Gloub.Life
{
    /// <summary>
    /// Big Five personality (0..1) + quirks. Every decision reads these:
    /// O = Ouverture, C = Conscienciosité, E = Extraversion, A = Agréabilité, N = Névrosisme.
    /// </summary>
    public sealed class Traits
    {
        public float O, C, E, A, N;
        public readonly HashSet<Quirk> Quirks = new HashSet<Quirk>();
        public int WantedChildren;

        public bool Has(Quirk q) => Quirks.Contains(q);

        static readonly Quirk[][] Exclusive =
        {
            new[] { Quirk.Volage, Quirk.Fidele },
            new[] { Quirk.Genereux, Quirk.Avare },
            new[] { Quirk.Paresseux, Quirk.Travailleur },
            new[] { Quirk.Bavard, Quirk.Timide },
            new[] { Quirk.Optimiste, Quirk.Pessimiste },
            new[] { Quirk.Fetard, Quirk.Solitaire },
        };

        public static float Gauss(System.Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Sin(2.0 * System.Math.PI * u2));
        }

        static float Trait(System.Random r) => Mathf.Clamp01(0.5f + Gauss(r) * 0.2f);

        public static Traits Random(System.Random r)
        {
            var t = new Traits { O = Trait(r), C = Trait(r), E = Trait(r), A = Trait(r), N = Trait(r) };
            int n = 1 + r.Next(3);
            for (int i = 0; i < n; i++) t.TryAddQuirk((Quirk)r.Next(System.Enum.GetValues(typeof(Quirk)).Length));
            t.WantedChildren = Mathf.Clamp(Mathf.RoundToInt(0.6f + t.A * 1.6f + t.E * 1.0f + Gauss(r) * 0.8f), 0, 4);
            return t;
        }

        /// <summary>Genetics: each trait is the mean of the parents + noise; each parental quirk has 40 % to pass.</summary>
        public static Traits Inherit(Traits ma, Traits pa, System.Random r)
        {
            float Mix(float a, float b) => Mathf.Clamp01((a + b) * 0.5f + Gauss(r) * 0.12f);
            var t = new Traits { O = Mix(ma.O, pa.O), C = Mix(ma.C, pa.C), E = Mix(ma.E, pa.E), A = Mix(ma.A, pa.A), N = Mix(ma.N, pa.N) };
            foreach (var q in ma.Quirks) if (r.NextDouble() < 0.4) t.TryAddQuirk(q);
            foreach (var q in pa.Quirks) if (r.NextDouble() < 0.4) t.TryAddQuirk(q);
            if (r.NextDouble() < 0.6) t.TryAddQuirk((Quirk)r.Next(System.Enum.GetValues(typeof(Quirk)).Length));
            t.WantedChildren = Mathf.Clamp(Mathf.RoundToInt((ma.WantedChildren + pa.WantedChildren) * 0.5f + Gauss(r) * 0.8f), 0, 4);
            return t;
        }

        public bool TryAddQuirk(Quirk q)
        {
            if (Quirks.Count >= 4 || Quirks.Contains(q)) return false;
            foreach (var pair in Exclusive)
            {
                if (pair[0] == q && Quirks.Contains(pair[1])) return false;
                if (pair[1] == q && Quirks.Contains(pair[0])) return false;
            }
            Quirks.Add(q);
            return true;
        }

        /// <summary>Compatibility -1..1: similar openness/extraversion, both agreeable, not both neurotic, shared quirks.</summary>
        public static float Compatibility(Traits a, Traits b)
        {
            float sim = 1f - (Mathf.Abs(a.O - b.O) + Mathf.Abs(a.E - b.E) + Mathf.Abs(a.C - b.C)) / 3f; // 0..1
            float score = (sim - 0.6f) * 1.6f;
            score += (a.A + b.A - 1f) * 0.45f;
            score -= Mathf.Max(0f, a.N + b.N - 1.1f) * 0.6f;
            foreach (var q in a.Quirks)
            {
                if (b.Quirks.Contains(q) && q != Quirk.Jaloux && q != Quirk.Colerique) score += 0.12f;
            }
            if (a.Has(Quirk.Fetard) && b.Has(Quirk.Solitaire) || b.Has(Quirk.Fetard) && a.Has(Quirk.Solitaire)) score -= 0.2f;
            if (a.Has(Quirk.Bavard) && b.Has(Quirk.Timide) || b.Has(Quirk.Bavard) && a.Has(Quirk.Timide)) score -= 0.08f;
            return Mathf.Clamp(score, -1f, 1f);
        }

        /// <summary>Legacy MBTI label (the first version of the village used it).</summary>
        public string Mbti =>
            (E >= 0.5f ? "E" : "I") + (O >= 0.5f ? "N" : "S") + (A >= 0.5f ? "F" : "T") + (C >= 0.5f ? "J" : "P");

        public string QuirkList(Sex s)
        {
            if (Quirks.Count == 0) return "—";
            var sb = new StringBuilder();
            foreach (var q in Quirks)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(FR.QuirkName(q, s));
            }
            return sb.ToString();
        }

        public string Summary(Sex s) =>
            $"O{O * 100:F0} C{C * 100:F0} E{E * 100:F0} A{A * 100:F0} N{N * 100:F0} [{QuirkList(s)}]";
    }
}
