using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Gloub.AI;
using Gloub.Life;
using UnityEngine;

namespace Gloub.Village
{
    /// <summary>
    /// Command-line harness for the standalone build.
    ///   -gloubSoak 120 [-out dir]        : simulate 120 days as fast as possible (no rendering), write CSV + event log, quit.
    ///   -gloubShots dir [-shotDay 25]   : fast-forward, then take screenshots of the HUD, panels and emotes, quit.
    /// </summary>
    public sealed class SimDriver : MonoBehaviour
    {
        public bool Active { get; private set; }
        VillageController _vc;
        VillageHUD _hud;
        CameraRig _rig;
        string _out = "/workspace/gloubvillage";
        int _soakDays, _shotDay = 25;
        string _shotDir;

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        void Awake()
        {
            var soak = Arg("-gloubSoak");
            _shotDir = Arg("-gloubShots");
            if (Arg("-out") != null) _out = Arg("-out");
            if (Arg("-shotDay") != null) int.TryParse(Arg("-shotDay"), out _shotDay);
            if (soak != null) int.TryParse(soak, out _soakDays);
            Active = _soakDays > 0 || _shotDir != null;
        }

        IEnumerator Start()
        {
            if (!Active) yield break;
            _vc = FindFirstObjectByType<VillageController>();
            _hud = FindFirstObjectByType<VillageHUD>();
            _rig = FindFirstObjectByType<CameraRig>();
            while (!_vc.Ready) yield return null;
            Directory.CreateDirectory(_out);
            if (_soakDays > 0) yield return Soak();
            else yield return Shots();
            Application.Quit(0);
        }

        void Fast(bool on)
        {
            Time.maximumDeltaTime = 1f;
            if (on) { Time.captureDeltaTime = 0.05f; Time.timeScale = 6f; }
            else { Time.captureDeltaTime = 0f; Time.timeScale = 1f; }
            var cam = Camera.main;
            if (cam != null) cam.enabled = !on;
        }

        IEnumerator FastTo(float totalHours)
        {
            Fast(true);
            while (_vc.Clock.TotalHours < totalHours) yield return null;
            Fast(false);
            yield return null;
        }

        // ---------------- soak

        IEnumerator Soak()
        {
            var soc = _vc.Society;
            string csv = Path.Combine(_out, "soak_stats.csv");
            string log = Path.Combine(_out, "soak_events.log");
            File.WriteAllText(csv, soc.DumpCsvHeader() + "\n");
            File.WriteAllText(log, "");
            foreach (var e in soc.LogEntries) File.AppendAllText(log, $"[J{e.Day} {e.Time}] [{e.Cat}] {e.Text}\n");
            soc.LogFile = log;
            float t0 = Time.realtimeSinceStartup;
            Fast(true);
            int written = 0;
            int frames = 0;
            bool dbg = Arg("-gloubDebug") != null;
            float nextDbg = 0f;
            var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
            Debug.Log($"GLOUB_NAV verts={tri.vertices.Length} tris={tri.indices.Length / 3}");
            string trace = Arg("-gloubTrace");
            GloubVillager traced = null;
            while (_vc.Clock.Day <= _soakDays)
            {
                frames++;
                if (trace != null && traced == null)
                {
                    traced = _vc.Villagers.FirstOrDefault(x => x.FirstName == trace);
                    if (traced != null)
                    {
                        var tv = traced;
                        tv.Agent.Verbose = true;
                        tv.Agent.Log = line => Debug.Log($"GLOUB_TRACE J{_vc.Clock.Day} {_vc.Clock.TimeLabel} faim={tv.Needs.V[0]:F2} eng={tv.Engaged} {line}");
                    }
                }
                if (dbg && _vc.Clock.TotalHours >= nextDbg)
                {
                    nextDbg = _vc.Clock.TotalHours + 1f;
                    var sb0 = new StringBuilder($"GLOUB_DBG {_vc.Clock.TimeLabel} ");
                    foreach (var p in _vc.Villagers.Take(6))
                        sb0.Append($"| {p.FirstName} g={p.GoalLabel} a={p.CurrentActionLabel} pos={p.transform.position.x:F0},{p.transform.position.z:F0} nav={(p.Mover != null && p.Mover.Agent != null ? p.Mover.Agent.isOnNavMesh.ToString() : "?")} faim={p.Needs.V[0]:F2} plans={p.Agent.PlansFormed}/{p.Agent.PlansFailed}/{p.Agent.ActionsCompleted} ");
                    Debug.Log(sb0.ToString());
                    var hist = _vc.Villagers.GroupBy(p => p.Engaged ? "(interaction)" : p.GoalLabel).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}");
                    foreach (var p in _vc.Villagers.Where(x => x.Needs.V[0] < 0.05f).Take(4))
                    {
                        var ag = p.Mover.Agent;
                        Debug.Log($"GLOUB_HUNGRY {_vc.Clock.Day} {_vc.Clock.TimeLabel} {p.FirstName} st={p.Stage} g={p.GoalLabel} a={p.CurrentActionLabel} fail={p.Agent.LastFail} pos={p.transform.position.x:F1},{p.transform.position.z:F1} agentOn={(ag != null && ag.enabled)} onNav={(ag != null && ag.enabled && ag.isOnNavMesh)} path={(ag != null && ag.enabled && ag.isOnNavMesh ? ag.pathStatus.ToString() + " rem=" + ag.remainingDistance.ToString("F1") : "-")} inside={p.Inside} money={p.Money:F1} plans={p.Agent.PlansFormed}/{p.Agent.PlansFailed}/{p.Agent.ActionsCompleted} rat={_vc.Society.Rationing}");
                    }
                    Debug.Log($"GLOUB_HIST {_vc.Clock.TimeLabel} " + string.Join(" ", hist));
                }
                while (written < soc.History.Count)
                {
                    var s = soc.History[written++];
                    File.AppendAllText(csv, soc.DumpCsv(s) + "\n");
                    Debug.Log($"GLOUB_DAY {soc.DumpCsv(s)}  ({Time.realtimeSinceStartup - t0:F0}s réel, {frames} frames)");
                }
                if (_vc.Villagers.Count == 0) { Debug.Log("GLOUB_EXTINCT"); break; }
                yield return null;
            }
            var sb = new StringBuilder();
            var h = soc.History;
            sb.AppendLine($"GLOUB_SOAK_SUMMARY jours={_vc.Clock.Day - 1} reel={Time.realtimeSinceStartup - t0:F0}s");
            sb.AppendLine($"population finale={_vc.Villagers.Count} min={h.Min(x => x.Pop)} max={h.Max(x => x.Pop)}");
            sb.AppendLine($"naissances={soc.TotalBirths} deces={soc.TotalDeaths} arrivees={soc.TotalArrived} departs={soc.TotalLeft}");
            sb.AppendLine($"mariages={soc.TotalMarriages} divorces={soc.TotalDivorces} bagarres={soc.TotalFights} elections={soc.TotalElections}");
            sb.AppendLine($"humeur moyenne={h.Average(x => x.Mood):F1} (min jour {h.Min(x => x.Mood):F1}) nourriture fin={soc.FoodTotal:F0} tresor fin={soc.Treasury:F0}");
            sb.AppendLine($"maisons={_vc.Homes.Count(x => x.Built)} sans-abri fin={h.Last().Homeless} crises totales={h.Sum(x => x.Breakdowns)}");
            var causes = soc.Records.Values.Where(r => r.DiedDay >= 0 && !r.Left).GroupBy(r => r.Cause).Select(g => $"{g.Key}:{g.Count()}");
            sb.AppendLine("causes de deces: " + string.Join(", ", causes));
            sb.AppendLine("metiers: " + string.Join(", ", _vc.Villagers.Where(p => p.IsAdult).GroupBy(p => p.Job).Select(g => $"{g.Key}:{g.Count()}")));
            int maxGen = 0;
            foreach (var r in soc.Records.Values) maxGen = Mathf.Max(maxGen, Gen(soc, r.Id, 0));
            sb.AppendLine($"generations={maxGen + 1} registre={soc.Records.Count}");
            File.WriteAllText(Path.Combine(_out, "soak_summary.txt"), sb.ToString());
            Debug.Log(sb.ToString());
        }

        static int Gen(Society s, int id, int depth)
        {
            if (depth > 12) return depth;
            var r = s.Rec(id);
            if (r == null) return depth;
            int g = depth;
            if (r.Mother >= 0) g = Mathf.Max(g, Gen(s, r.Mother, depth + 1));
            if (r.Father >= 0) g = Mathf.Max(g, Gen(s, r.Father, depth + 1));
            return g;
        }

        // ---------------- screenshots

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(_shotDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
            Debug.Log("GLOUB_SHOT " + path);
        }

        IEnumerator Settle(float seconds)
        {
            float t = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < t) yield return null;
        }

        GloubVillager PickSubject()
        {
            var soc = _vc.Society;
            return _vc.Villagers.Where(p => p.IsAdult && !p.Inside && p.Alive)
                .OrderByDescending(p => (p.Married ? 3 : 0) + soc.ChildrenOf(p.Id).Count + p.Relations.Count(r => r.Value.Opinion < -30f) + p.Mind.List.Count * 0.2f
                                        + (soc.Rec(p.MotherId) != null ? 2 : 0) + p.Traits.Quirks.Count * 0.3f)
                .FirstOrDefault();
        }

        IEnumerator Shots()
        {
            Directory.CreateDirectory(_shotDir);
            float day0 = (_shotDay - 1) * 24f;
            yield return FastTo(day0 + 10.5f);
            _hud.ShowLog = true;
            _hud.SetSpeed(1f);
            Time.timeScale = 1f;
            _rig.Follow = false;
            _rig.Focus(Vector3.zero, 62f); _rig.Pitch = 52f; _rig.Yaw = 35f;
            yield return Settle(2.5f);
            yield return Shot("01_vue_village");

            var subj = PickSubject();
            if (subj != null)
            {
                _hud.Select(subj);
                _rig.Follow = true; _rig.Distance = 14f; _rig.Pitch = 38f;
                for (int tab = 0; tab < 4; tab++)
                {
                    _hud.Tab = tab;
                    yield return Settle(1.2f);
                    yield return Shot($"0{2 + tab}_inspect_{new[] { "profil", "humeur", "relations", "famille" }[tab]}");
                }
            }
            GloubEmotes.Selected = null;
            _rig.Follow = false;
            _hud.ShowStats = true;
            _rig.Focus(Vector3.zero, 55f);
            yield return Settle(1.2f);
            yield return Shot("06_statistiques");
            _hud.ShowStats = false;
            _hud.ShowList = true;
            yield return Settle(1f);
            yield return Shot("07_habitants");
            _hud.ShowList = false;

            // Evening at the campfire (festival if one is planned).
            yield return FastTo(day0 + 19.2f);
            _rig.Focus(Vector3.zero, 18f); _rig.Pitch = 40f; _rig.Yaw = 20f;
            yield return Settle(2f);
            yield return Shot("08_soiree_feu_de_camp");

            yield return FastTo(day0 + 23f);
            _rig.Focus(new Vector3(0f, 0f, 8f), 50f); _rig.Pitch = 55f;
            yield return Settle(2f);
            yield return Shot("09_nuit");

            // Look for drama (fight, tears, tantrum) over the next two days.
            float limit = day0 + 24f * 3f;
            int dramas = 0;
            Fast(true);
            while (_vc.Clock.TotalHours < limit && dramas < 3)
            {
                GloubVillager d = _vc.Villagers.FirstOrDefault(p => p.Alive && !p.Inside && (p.Fighting || p.Mind.Break == Breakdown.Pleurer || p.Mind.Break == Breakdown.CriseDeColere) && !_vc.Clock.IsNight);
                if (d == null) d = _vc.Villagers.FirstOrDefault(p => p.Alive && !p.Inside && p.Engaged && p.EngagedLabel != null && (p.EngagedLabel.StartsWith("drague") || p.EngagedLabel.StartsWith("câlin")) && !_vc.Clock.IsNight && dramas == 2);
                if (d != null)
                {
                    Fast(false);
                    _hud.Select(d);
                    _hud.Tab = 1;
                    _rig.Focus(d.transform.position, 11f); _rig.Pitch = 35f; _rig.Follow = true;
                    yield return Settle(1.0f);
                    yield return Shot($"1{dramas}_drame_{(d.Fighting ? "bagarre" : d.Mind.Break == Breakdown.Pleurer ? "larmes" : d.Mind.Break == Breakdown.CriseDeColere ? "colere" : "amour")}");
                    dramas++;
                    float skip = _vc.Clock.TotalHours + 3f;
                    Fast(true);
                    while (_vc.Clock.TotalHours < skip) yield return null;
                }
                yield return null;
            }
            Fast(false);
            Debug.Log("GLOUB_SHOTS_DONE");
        }
    }
}
