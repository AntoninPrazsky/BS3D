using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace BS3D.Tests
{
    /// <summary>
    /// <b>Threads enough in the pool for the tests that wait on it</b> (#1297). xUnit runs the tests themselves on pool threads, as
    /// many at once as there are processors, which is also how many the pool keeps ready; a test that calls
    /// <c>Parallel.For</c> over a mesh takes more on top. What another test then queues with <c>Task.Run</c> waits for a thread,
    /// and a pool on a busy machine adds one only after a second for every thread it has running: 23 seconds on 24 processors,
    /// 48 for the next. A test that gave its worker 30 seconds failed once in a full run, and passed in every run by itself.
    /// <para>
    /// Below its least number the pool adds a thread at once, so the least number is raised before the first test. They are made
    /// as they are asked for and not all at once.
    /// </para>
    /// </summary>
    internal static class PoolHeadroom
    {
        [ModuleInitializer]
        internal static void Raise()
        {
            ThreadPool.GetMinThreads(out int workers, out int completionPorts);
            ThreadPool.SetMinThreads(Math.Max(workers, 4 * Environment.ProcessorCount), completionPorts);
        }
    }
}
