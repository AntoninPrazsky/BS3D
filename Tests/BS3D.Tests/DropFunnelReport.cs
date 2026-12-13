using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The measurement behind #1367, off unless <c>BS3D_DROP_FUNNEL=1</c> is set: real drops (<see cref="DropFunnelFlight"/>)
    /// over three open scenes and one solid one, the worst angular acceleration of the view per shot, and a trace round the
    /// worst frame of each scene saying what the subject was doing there.
    /// </summary>
    public class DropFunnelReport
    {
        private readonly ITestOutputHelper _output;

        public DropFunnelReport(ITestOutputHelper output) => _output = output;

        private static readonly string[] LEVELS = { "Ziggurat", "Pennant", "Helix" };
        private static readonly int[] GROUPS = { 3, 8, 20, 60 };
        private static readonly SceneKind[] SCENES = { SceneKind.NeonCity, SceneKind.City, SceneKind.Cavern, SceneKind.Meadow };

        [Fact]
        public void Report()
        {
            if (Environment.GetEnvironmentVariable("BS3D_DROP_FUNNEL") != "1")
            {
                _output.WriteLine("BS3D_DROP_FUNNEL is not set: the measurement is skipped.");
                return;
            }

            const float dt = 1f / 75f;
            CultureInfo plain = CultureInfo.InvariantCulture;

            foreach (SceneKind scene in SCENES)
            {
                List<(float view, float lens, string label, List<DropFunnelFlight.Frame> frames, float when)> shots = new();

                foreach (string level in LEVELS)
                    foreach (int group in GROUPS)
                        for (int seed = 1; seed <= 6; seed++)
                        {
                            List<DropFunnelFlight.Frame> frames = DropFunnelFlight.Fly(level, scene, seed, group, dt);
                            if (frames.Count < 4) continue;

                            (float view, float when) = DropFunnelFlight.WorstViewAcceleration(frames, dt);
                            (float lens, _) = DropFunnelFlight.WorstLensAcceleration(frames, dt);
                            shots.Add((view, lens, $"{level} {group} balls seed {seed}", frames, when));
                        }

                //Every frame of every shot, for a look at the whole signal (BS3D_DROP_TRACE names the folder)
                string traceFolder = Environment.GetEnvironmentVariable("BS3D_DROP_TRACE");
                if (!string.IsNullOrEmpty(traceFolder))
                {
                    System.Text.StringBuilder csv = new("shot,t,sx,sy,sz,share,live,lx,ly,lz,tx,ty,tz\n");
                    foreach (var shot in shots)
                        foreach (DropFunnelFlight.Frame f in shot.frames)
                            csv.Append(string.Format(plain, "{0},{1:F4},{2:F4},{3:F4},{4:F4},{5:F4},{6},{7:F4},{8:F4},{9:F4},{10:F4},{11:F4},{12:F4}\n",
                                shot.label.Replace(' ', '_'), f.Time, f.Subject.X, f.Subject.Y, f.Subject.Z, f.FunnelShare, f.Live,
                                f.Lens.X, f.Lens.Y, f.Lens.Z, f.Target.X, f.Target.Y, f.Target.Z));
                    System.IO.File.WriteAllText(System.IO.Path.Combine(traceFolder, $"{scene}.csv"), csv.ToString());
                }

                float[] views = shots.Select(s => s.view).OrderBy(v => v).ToArray();
                float[] lenses = shots.Select(s => s.lens).OrderBy(v => v).ToArray();
                _output.WriteLine(string.Format(plain,
                    "{0}: {1} shots; worst view acceleration rad/s^2 median {2:F1}, p90 {3:F1}, max {4:F1}; lens units/s^2 median {5:F0}, max {6:F0}",
                    scene, shots.Count, views[views.Length / 2], views[(int)(views.Length * 0.9)], views[^1],
                    lenses[lenses.Length / 2], lenses[^1]));

                foreach (var shot in shots.OrderByDescending(s => s.view).Take(3))
                {
                    _output.WriteLine(string.Format(plain, "  {0}: view {1:F1} at t={2:F2}, lens {3:F0}", shot.label, shot.view, shot.when,
                        shot.lens));

                    int at = shot.frames.FindIndex(f => f.Time >= shot.when);
                    for (int i = Math.Max(1, at - 4); i < Math.Min(shot.frames.Count - 1, at + 5); i++)
                    {
                        DropFunnelFlight.Frame previous = shot.frames[i - 1], frame = shot.frames[i], next = shot.frames[i + 1];
                        float subjectAcceleration = (next.Subject - 2f * frame.Subject + previous.Subject).Length() / (dt * dt);
                        float view = (DropFunnelFlight.Direction(next) - 2f * DropFunnelFlight.Direction(frame)
                            + DropFunnelFlight.Direction(previous)).Length() / (dt * dt);

                        _output.WriteLine(string.Format(plain,
                            "    t {0:F3} subject {1:F2},{2:F2},{3:F2} acc {4,6:F0}  share {5:F2} live {6,2}  view {7,6:F1}  lens {8:F1},{9:F1},{10:F1}",
                            frame.Time, frame.Subject.X, frame.Subject.Y, frame.Subject.Z, subjectAcceleration, frame.FunnelShare,
                            frame.Live, view, frame.Lens.X, frame.Lens.Y, frame.Lens.Z));
                    }
                }
            }
        }
    }
}
