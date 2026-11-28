using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Gloub.Experiment
{
    /// <summary>
    /// Test/recording helper, enabled with "-expSmoke &lt;dir&gt;": saves a screenshot the first time Gloub #1
    /// enters each state, one of the death card, writes timeline.txt, then quits a few seconds after the death.
    /// "-expQuitAfter &lt;seconds&gt;" is a safety net.
    /// </summary>
    public sealed class ExpSmoke : MonoBehaviour
    {
        string _dir;
        readonly HashSet<ExpState> _seen = new HashSet<ExpState>();
        readonly List<string> _timeline = new List<string>();
        int _n;
        float _quitAt = -1f;

        void Start()
        {
            var w = ExpWorld.I;
            _dir = ExpWorld.Arg("-expSmoke");
            Directory.CreateDirectory(_dir);
            var q = ExpWorld.Arg("-expQuitAfter");
            if (q != null && float.TryParse(q, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s)) _quitAt = s;
            w.StateChanged += OnState;
            w.Died += g => { if (g.Number == 1) StartCoroutine(Shot("death_card", 1.6f, true)); };
            StartCoroutine(Shot("00_drop", 2.5f, false));
            if (ExpWorld.Flag("-expMenuShot")) StartCoroutine(MenuShot());
        }

        void OnState(ExpGloub g, ExpState old, ExpState now)
        {
            var w = ExpWorld.I;
            _timeline.Add($"{ExpText.State(now),-11} gloub #{g.Number}  sim +{w.Hours - ExpTune.StartHour:F1} h  (Day {w.Day} {w.Clock})  hunger={1 - g.Satiety:P0} thirst={1 - g.Hydration:P0} stress={g.Stress:P0} energy={g.Energy:P0} health={g.Health:P0}  doing: {g.Activity}");
            File.WriteAllLines(Path.Combine(_dir, "timeline.txt"), _timeline);
            if (g.Number != 1 || _seen.Contains(now) || now == ExpState.Dead) return;
            _seen.Add(now);
            _n++;
            StartCoroutine(Shot($"{_n:00}_{ExpText.State(now).ToLowerInvariant()}", 0.25f, false));
        }

        IEnumerator Shot(string name, float delay, bool quitAfter)
        {
            yield return new WaitForSecondsRealtime(delay);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            Debug.Log("[EXP] screenshot " + name);
            if (quitAfter)
            {
                yield return new WaitForSecondsRealtime(4f);
                Application.Quit();
            }
        }

        IEnumerator MenuShot()
        {
            yield return new WaitForSecondsRealtime(5f);
            ExpHUD.Instance.MenuOpen = true;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "menu.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            ExpHUD.Instance.MenuOpen = false;
        }

        void Update()
        {
            if (_quitAt > 0f && Time.realtimeSinceStartup > _quitAt) Application.Quit();
        }
    }
}
