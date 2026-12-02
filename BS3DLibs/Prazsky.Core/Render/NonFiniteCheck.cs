using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using System;
using System.Globalization;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>Counts the pixels of the HDR scene that are not a number</b> (#1252), the <c>nancheck</c> argument of the Testbed and the
    /// Game: every few frames the whole scene target is read back and every texel with a NaN or an infinity in any channel is
    /// reported, where it is and what it holds. A shader that divides by zero or raises a negative number to a power draws one,
    /// and on the finished frame it is one black pixel nobody sees, until the glare or a blur picks it up. Which drivers draw one
    /// differs: a <c>cos</c> that comes back a hair under -1 is within the specification, and not on the card the shader was
    /// written on.
    /// <para>
    /// <b>An instrument, not a feature</b>: the readback waits for the GPU and the scan walks every texel, so a frame it looks at
    /// takes tens of milliseconds. Nothing constructs it but the argument. The pipeline it is handed to lets it go.
    /// </para>
    /// <para>
    /// Negative light is counted beside it, not as a fault. Nothing divides by it, but a colour under zero takes light away
    /// from whatever is blended over it and from the glare's average.
    /// </para>
    /// </summary>
    public sealed class NonFiniteCheck : IDisposable
    {
        /// <summary>How many frames pass between two looks when the argument names no number.</summary>
        public const int DEFAULT_EVERY = 10;

        //How many faulty looks are written out one by one: a fault that stands in every frame would fill the log with itself
        private const int REPORTED = 12;

        //Looks between two summary lines, so a run ended from outside still leaves one
        private const int SUMMARY_EVERY = 20;

        private readonly int _every;
        private readonly bool _plant;

        //MonoGame reads no HdrBlendable texture back (its GetSize has no row for the format), so each target is drawn texel for
        //texel into one of the same half floats under the name it does read
        private SpriteBatch _copier;
        private RenderTarget2D _copy;
        private Texture2D _nan;

        private HalfVector4[] _texels = Array.Empty<HalfVector4>();
        private int _frame, _looks, _faulty, _reported;
        private long _read, _bad, _negative, _glareBad;
        private float _brightest, _darkest;

        /// <param name="every">Frames between two looks, 1 for every frame.</param>
        /// <param name="plant">
        /// Writes one NaN into the middle of the scene before each resolve, which is how the check is seen to fire and how far one
        /// bad texel spreads is photographed.
        /// </param>
        public NonFiniteCheck(int every, bool plant)
        {
            _every = Math.Max(1, every);
            _plant = plant;
            Console.WriteLine($"[nan] the HDR scene is read back every {_every} frame(s)" + (plant ? ", with one NaN planted in the middle of it" : ""));
        }

        /// <summary>
        /// Reads <c>nancheck</c>'s value: nothing, the number of frames between two looks, or <c>plant</c>. False for anything else.
        /// </summary>
        public static bool TryParse(string value, out int every, out bool plant)
        {
            every = DEFAULT_EVERY;
            plant = string.Equals(value, "plant", StringComparison.OrdinalIgnoreCase);

            return plant || string.IsNullOrEmpty(value)
                || int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out every) && every > 0;
        }

        /// <summary>
        /// Whether a half-float texel is finite in all four channels, off its packed bits: a half is a NaN or an infinity when its five
        /// exponent bits are all set. ⚠ Never through <see cref="HalfVector4.ToVector4"/>, which does not keep either.
        /// </summary>
        public static bool IsFinite(ulong packed) =>
            //One more in the exponent's last place carries into the sign's only from all ones, and no lane reaches the next
            (((packed & 0x7C00_7C00_7C00_7C00UL) + 0x0400_0400_0400_0400UL) & 0x8000_8000_8000_8000UL) == 0;

        /// <summary>
        /// The scene as it is complete and before anything reads it. No target is bound afterwards.
        /// </summary>
        internal void LookAtScene(RenderTarget2D scene)
        {
            GraphicsDevice device = scene.GraphicsDevice;
            _copier ??= new SpriteBatch(device);

            if (_plant)
            {
                if (_nan == null)
                {
                    _nan = new Texture2D(device, 1, 1, false, SurfaceFormat.HalfVector4);
                    _nan.SetData(new[] { new HalfVector4 { PackedValue = 0x3C00_7E00_7E00_7E00UL } });
                }

                //Bound here and not taken as bound: the Game's velocity pass is the last thing drawn before a level's resolve
                device.SetRenderTarget(scene);
                Stamp(_nan, new Rectangle(scene.Width / 2, scene.Height / 2, 1, 1));
            }

            //A multisampled target is resolved as it is let go
            device.SetRenderTarget(null);
            if (_frame++ % _every != 0) return;

            int count = Read(scene);
            int bad = 0, first = -1;
            for (int i = 0; i < count; i++)
            {
                ulong packed = _texels[i].PackedValue;
                if (!IsFinite(packed))
                {
                    if (bad++ == 0) first = i;
                    continue;
                }

                //The lanes with the sign set and anything else, alpha left out: a negative zero is a zero
                bool negative = false;
                for (int channel = 0; channel < 3; channel++)
                {
                    float value = (float)BitConverter.UInt16BitsToHalf((ushort)(packed >> (16 * channel)));
                    if (value < 0f) negative = true;
                    if (value > _brightest) _brightest = value;
                    if (value < _darkest) _darkest = value;
                }
                if (negative) _negative++;
            }

            _looks++;
            _read += count;
            _bad += bad;
            if (bad > 0)
            {
                _faulty++;
                if (_reported++ < REPORTED)
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"[nan] frame {_frame}: {bad} of {count} texels are not finite, the first at {first % scene.Width},{first / scene.Width} of {scene.Width}x{scene.Height}: {Describe(_texels[first].PackedValue)}"));
            }
            if (_looks % SUMMARY_EVERY == 0) Summarize();
        }

        /// <summary>The glare's finest level, after it was built from the scene: what one bad texel became.</summary>
        internal void LookAtGlare(RenderTarget2D glare)
        {
            if ((_frame - 1) % _every != 0) return;

            int count = Read(glare), bad = 0;
            for (int i = 0; i < count; i++)
                if (!IsFinite(_texels[i].PackedValue)) bad++;

            if (bad > 0 && _glareBad == 0)
                Console.WriteLine($"[nan] frame {_frame}: the glare holds {bad} of {count} texels that are not finite");
            _glareBad += bad;
        }

        //The run so far in one line
        private void Summarize()
        {
            if (_looks == 0) return;

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[nan] {_looks} frames, {_read} texels: {_bad} not finite in {_faulty} frame(s), {_glareBad} in the glare; {_negative} negative (least {_darkest:0.####}), brightest {_brightest:0.#}"));
        }

        private int Read(RenderTarget2D target)
        {
            GraphicsDevice device = target.GraphicsDevice;
            if (_copy == null || _copy.Width != target.Width || _copy.Height != target.Height)
            {
                _copy?.Dispose();
                _copy = new RenderTarget2D(device, target.Width, target.Height, false, SurfaceFormat.HalfVector4, DepthFormat.None);
            }

            device.SetRenderTarget(_copy);
            Stamp(target, new Rectangle(0, 0, target.Width, target.Height));
            device.SetRenderTarget(null);

            int count = target.Width * target.Height;
            if (_texels.Length < count) _texels = new HalfVector4[count];
            _copy.GetData(_texels, 0, count);

            return count;
        }

        private void Stamp(Texture2D texture, Rectangle place)
        {
            _copier.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
            _copier.Draw(texture, place, Color.White);
            _copier.End();
        }

        /// <summary>The run's summary, and what it made.</summary>
        public void Dispose()
        {
            Summarize();
            _copier?.Dispose();
            _copy?.Dispose();
            _nan?.Dispose();
        }

        private static string Describe(ulong packed)
        {
            var parts = new string[4];
            for (int channel = 0; channel < 4; channel++)
                parts[channel] = ((float)BitConverter.UInt16BitsToHalf((ushort)(packed >> (16 * channel)))).ToString("0.###", CultureInfo.InvariantCulture);

            return string.Join(" ", parts);
        }
    }
}
