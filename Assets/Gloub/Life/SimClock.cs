using UnityEngine;

namespace Gloub.Life
{
    public sealed class SimClock
    {
        public float TotalHours = 7f;
        public int Day => 1 + Mathf.FloorToInt(TotalHours / 24f);
        public float Hour => Mathf.Repeat(TotalHours, 24f);
        public int Season => ((Day - 1) / Tune.DaysPerSeason) % 4;
        public int Year => 1 + (Day - 1) / (Tune.DaysPerSeason * 4);
        public bool IsNight => Hour >= 21f || Hour < 6f;
        public bool Weekday => Day % 7 != 0;
        public string SeasonName => FR.SeasonNames[Season];
        public string TimeLabel => $"{Mathf.FloorToInt(Hour):00}h{Mathf.FloorToInt((Hour % 1f) * 60f):00}";
        public string Stamp => $"J{Day} {TimeLabel}";
        public float SeasonYield => Season == 0 ? 1f : Season == 1 ? 1.25f : Season == 2 ? 1.05f : 0.55f;

        public void Advance(float hours) => TotalHours += hours;
    }

    public sealed class LogEntry
    {
        public int Day;
        public string Time;
        public LogCat Cat;
        public string Text;
    }

    public sealed class Record
    {
        public int Id;
        public string First, Last;
        public Sex Sex;
        public int Mother = -1, Father = -1;
        public float BornDay, DiedDay = -1f;
        public string Cause;
        public bool Left;
        public Gloub.AI.GloubVillager V;
        public readonly System.Collections.Generic.List<int> Children = new System.Collections.Generic.List<int>();
        public string Name => First + " " + Last;
        public bool Alive => V != null && V.Alive && !Left && DiedDay < 0f;
    }

    public sealed class DayStats
    {
        public int Day, Pop, Births, Deaths, Couples, Married, Kids, Elders, Homeless, Fights, Breakdowns, Left, Arrived, Houses, Unemployed;
        public float Mood, Food, Treasury;
        public string Chief;
    }
}
