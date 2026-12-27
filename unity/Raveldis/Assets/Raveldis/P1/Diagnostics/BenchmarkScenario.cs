using Raveldis.P1.Core;
using UnityEngine;

namespace Raveldis.P1.Diagnostics
{
    public enum BenchmarkScenarioType
    {
        Idle,
        WalkJog,
        Orbit,
        Bridge,
        JumpStones,
        WaterFall,
        HudNotif,
        Mixed
    }

    public enum QualityPresetType
    {
        Original,
        Low,
        Medium,
        High
    }

    /// <summary>
    /// Pemutar input deterministik melalui jalur simulasi normal (tanpa teleportasi paksa).
    /// </summary>
    public static class BenchmarkScenario
    {
        public static string GetId(BenchmarkScenarioType t)
        {
            switch (t)
            {
                case BenchmarkScenarioType.Idle: return "PERF-01";
                case BenchmarkScenarioType.WalkJog: return "PERF-02";
                case BenchmarkScenarioType.Orbit: return "PERF-03";
                case BenchmarkScenarioType.Bridge: return "PERF-04";
                case BenchmarkScenarioType.JumpStones: return "PERF-05";
                case BenchmarkScenarioType.WaterFall: return "PERF-06";
                case BenchmarkScenarioType.HudNotif: return "PERF-07";
                case BenchmarkScenarioType.Mixed: return "PERF-08";
                default: return "PERF-01";
            }
        }

        public static BenchmarkScenarioType Parse(string name)
        {
            if (string.IsNullOrEmpty(name)) return BenchmarkScenarioType.Mixed;
            switch (name.Trim().ToLowerInvariant())
            {
                case "idle": case "perf-01": return BenchmarkScenarioType.Idle;
                case "walk": case "walkjog": case "perf-02": return BenchmarkScenarioType.WalkJog;
                case "orbit": case "perf-03": return BenchmarkScenarioType.Orbit;
                case "bridge": case "perf-04": return BenchmarkScenarioType.Bridge;
                case "jump": case "jumpstones": case "perf-05": return BenchmarkScenarioType.JumpStones;
                case "water": case "waterfall": case "perf-06": return BenchmarkScenarioType.WaterFall;
                case "hud": case "hudnotif": case "perf-07": return BenchmarkScenarioType.HudNotif;
                default: return BenchmarkScenarioType.Mixed;
            }
        }

        public static PlayerInputFrame EvaluateInput(BenchmarkScenarioType scenario, float t, HuluLarenP1 p1)
        {
            Vector2 move = Vector2.zero;
            Vector2 look = Vector2.zero;
            bool jump = false;
            bool walk = false;

            switch (scenario)
            {
                case BenchmarkScenarioType.Idle:
                    break;

                case BenchmarkScenarioType.WalkJog:
                    float cycle = t % 4f;
                    move = cycle < 2f ? new Vector2(0f, 1f) : new Vector2(0f, -1f);
                    walk = (t % 8f) < 4f;
                    break;

                case BenchmarkScenarioType.Orbit:
                    look = new Vector2(1.4f, Mathf.Sin(t * 0.8f) * 0.15f);
                    break;

                case BenchmarkScenarioType.Bridge:
                    Vector3 pos = p1.Player != null ? p1.Player.transform.position : Vector3.zero;
                    if (pos.x > -6.8f && Mathf.Abs(pos.z) > 4.5f)
                        move = new Vector2(-1f, 0f);
                    else
                        move = new Vector2(0f, Mathf.Sin(t * 0.35f) >= 0f ? 1f : -1f);
                    break;

                case BenchmarkScenarioType.JumpStones:
                    move = new Vector2(0f, (t % 3f) < 1.5f ? 0.80f : -0.80f);
                    jump = ((int)(t * 10f) % 12 == 0) && p1.IsGrounded;
                    break;

                case BenchmarkScenarioType.WaterFall:
                    move = new Vector2(0f, 1f);
                    break;

                case BenchmarkScenarioType.HudNotif:
                    if ((int)(t * 2f) != (int)((t - Time.unscaledDeltaTime) * 2f))
                    {
                        p1.Notifications?.Enqueue("Uji notifikasi performa " + ((int)(t * 2f) % 8), UI.NotificationCategory.Environment, UI.FeedbackAccent.Success, 1.5f);
                    }
                    break;

                case BenchmarkScenarioType.Mixed:
                    int phase = (int)(t / 15f) % 6;
                    if (phase == 0) return EvaluateInput(BenchmarkScenarioType.Idle, t, p1);
                    if (phase == 1) return EvaluateInput(BenchmarkScenarioType.WalkJog, t, p1);
                    if (phase == 2) return EvaluateInput(BenchmarkScenarioType.Orbit, t, p1);
                    if (phase == 3) return EvaluateInput(BenchmarkScenarioType.JumpStones, t, p1);
                    if (phase == 4) return EvaluateInput(BenchmarkScenarioType.HudNotif, t, p1);
                    return EvaluateInput(BenchmarkScenarioType.WaterFall, t, p1);
            }

            return new PlayerInputFrame(move, look, jump, walk, false, false, 0f, 0f);
        }
    }
}
