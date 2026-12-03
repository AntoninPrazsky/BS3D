using System;
using System.Runtime.CompilerServices;

namespace BS3D.Tests
{
    /// <summary>
    /// xUnit's <c>Assert</c>, with one difference: <b>a message is put together only when the assertion fails</b> (#1251).
    /// <c>Assert.True(far, $"{where}: {distance:F2} from the tree")</c> formats its sentence on every call, and a test that walks
    /// four hundred flights pose by pose past every tree did so millions of times, for nobody: 48 of that test's 62 seconds.
    /// <para>
    /// Nothing has to ask for it. Inside this namespace the name <c>Assert</c> is this class, whose two methods take an
    /// interpolated string in pieces and look at the condition first; everything else is inherited. A message that is a plain
    /// string goes to xUnit's own method as before. What a message <i>calls</i> is not called either while the assertion holds,
    /// so it may be as dear as it likes and must have no effect. A <c>string where = $"..."</c> built ahead of the assertions is
    /// still built: in a loop that runs often, write it as a local function, <c>string Where() => $"..."</c>.
    /// </para>
    /// </summary>
    internal class Assert : Xunit.Assert
    {
        public static void True(bool condition, [InterpolatedStringHandlerArgument(nameof(condition))] ref UnlessTrue message)
        {
            if (!condition) Xunit.Assert.True(condition, message.Text());
        }

        public static void False(bool condition, [InterpolatedStringHandlerArgument(nameof(condition))] ref UnlessFalse message)
        {
            if (condition) Xunit.Assert.False(condition, message.Text());
        }

        /// <summary>The pieces of a message that is wanted when the condition does not hold.</summary>
        [InterpolatedStringHandler]
        public ref struct UnlessTrue
        {
            private DefaultInterpolatedStringHandler _text;

            public UnlessTrue(int literals, int holes, bool condition, out bool wanted)
            {
                wanted = !condition;
                _text = wanted ? new DefaultInterpolatedStringHandler(literals, holes) : default;
            }

            public void AppendLiteral(string text) => _text.AppendLiteral(text);
            public void AppendFormatted<T>(T value) => _text.AppendFormatted(value);
            public void AppendFormatted<T>(T value, string format) => _text.AppendFormatted(value, format);
            public void AppendFormatted<T>(T value, int alignment) => _text.AppendFormatted(value, alignment);
            public void AppendFormatted<T>(T value, int alignment, string format) => _text.AppendFormatted(value, alignment, format);
            public void AppendFormatted(ReadOnlySpan<char> value) => _text.AppendFormatted(value);
            internal string Text() => _text.ToStringAndClear();
        }

        /// <summary>The pieces of a message that is wanted when the condition holds.</summary>
        [InterpolatedStringHandler]
        public ref struct UnlessFalse
        {
            private UnlessTrue _text;

            public UnlessFalse(int literals, int holes, bool condition, out bool wanted) => _text = new UnlessTrue(literals, holes, !condition, out wanted);

            public void AppendLiteral(string text) => _text.AppendLiteral(text);
            public void AppendFormatted<T>(T value) => _text.AppendFormatted(value);
            public void AppendFormatted<T>(T value, string format) => _text.AppendFormatted(value, format);
            public void AppendFormatted<T>(T value, int alignment) => _text.AppendFormatted(value, alignment);
            public void AppendFormatted<T>(T value, int alignment, string format) => _text.AppendFormatted(value, alignment, format);
            public void AppendFormatted(ReadOnlySpan<char> value) => _text.AppendFormatted(value);
            internal string Text() => _text.Text();
        }
    }
}
