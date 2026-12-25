using Microsoft.Xna.Framework;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;
using System.Globalization;
using System.Linq;

namespace BS3D.Effects
{
    //TEMPORARY (#1433): never committed
    internal static class VeilProbe
    {
        static string Env(string n) => Environment.GetEnvironmentVariable(n);
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        internal static readonly float[] Times = Env("VEIL_HOLD") is { Length: > 0 } h ? h.Split(',').Select(F).ToArray() : null;
        internal static readonly bool Survey = Env("VEIL_SURVEY") == "1";
        //VEIL_JUMP=t:deg,...: at that second the orbit is put that many degrees off looking straight at the sun
        static readonly (float T, float Deg)[] Jumps = Env("VEIL_JUMP") is { Length: > 0 } j
            ? j.Split(',').Select(x => (F(x.Split(':')[0]), F(x.Split(':')[1]))).ToArray() : Array.Empty<(float, float)>();
        static int _jumped;
        internal static void Jump(ref float angle)
        {
            if (_jumped >= Jumps.Length || Now < Jumps[_jumped].T) return;
            angle = MathF.Atan2(Sun.Z, Sun.X) + MathF.PI + MathHelper.ToRadians(Jumps[_jumped++].Deg);
        }
        internal static readonly int Modes = Env("VEIL_MODES") is { Length: > 0 } m ? int.Parse(m) : 4;
        internal static Vector3 Sun;
        internal static int Index, Mode;
        internal static bool Held;
        internal static float Now, NextLog;

        internal static bool Step(float now)
        {
            Now = now;
            if (Times == null || Index >= Times.Length) return Held = false;
            if (!Held && now >= Times[Index]) { Held = true; Mode = 0; }
            return Held;
        }

        internal static void Written()
        {
            if (++Mode >= Modes) { Held = false; Index++; }
        }

        internal static ScreenVeil Apply(ScreenVeil v, ICamera camera, Vector2 centre, Vector2 box, float presence)
        {
            bool log = Survey ? Now >= NextLog : Held;
            if (log)
            {
                NextLog = Now + 0.5f;
                Vector4 s = Vector4.Transform(new Vector4(Sun, 0f), camera.View * camera.Projection);
                Console.WriteLine(FormattableString.Invariant(
                    $"[veil] t={Now:0.000} mode={(Held ? Mode : -1)} presence={presence:0.0000} cx={centre.X:0.00000} cy={centre.Y:0.00000} bw={box.X:0.00000} bh={box.Y:0.00000} sunx={s.X / s.W * 0.5f + 0.5f:0.000} suny={0.5f - s.Y / s.W * 0.5f:0.000} sunw={s.W:0.00}"));
            }
            if (!Held) return v;
            return Mode switch
            {
                0 or 3 => default,
                1 => new ScreenVeil(centre, new Vector2(1e6f), v.Colour, 3f, v.Shape),
                4 => new ScreenVeil(centre, new Vector2(1e6f), v.Colour, 2f, v.Shape),
                _ => v
            };
        }
    }
}
