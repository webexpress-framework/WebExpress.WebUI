using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WebExpress.WebUI.Test.Fixture
{
    /// <summary>
    /// Measures how much work an action is, for tests that compare the growth between two sizes.
    /// </summary>
    /// <remarks>
    /// A full test run stretches wall-clock time unevenly: a short run fits into one time slice, a
    /// long one is preempted in favor of every other runnable thread. The processor time of the
    /// test's own thread does not depend on what else the machine does.
    /// </remarks>
    public static class ThreadWork
    {
        /// <summary>
        /// Measures the work an action does on the calling thread. On Windows these are the
        /// processor cycles of the thread, which neither preemption nor a changing clock rate
        /// affect; elsewhere it falls back to elapsed ticks.
        /// </summary>
        /// <param name="action">The action to measure.</param>
        /// <returns>The work, in cycles or ticks; only comparable within one platform.</returns>
        public static long Measure(Action action)
        {
            if (!OperatingSystem.IsWindows())
            {
                var watch = Stopwatch.StartNew();
                action();
                return watch.ElapsedTicks;
            }

            QueryThreadCycleTime(GetCurrentThread(), out var before);
            action();
            QueryThreadCycleTime(GetCurrentThread(), out var after);

            return (long)(after - before);
        }

        /// <summary>
        /// Measures how many times the work of one action another one is. The fastest of several
        /// attempts counts, so a cache or a collection that happens to hit one attempt does not
        /// decide the comparison.
        /// </summary>
        /// <param name="small">The action with the small input.</param>
        /// <param name="large">The action with the large input.</param>
        /// <param name="attempts">How often both are run.</param>
        /// <returns>The work of the large input divided by that of the small one.</returns>
        public static double Growth(Action small, Action large, int attempts)
        {
            var smallest = long.MaxValue;
            var largest = long.MaxValue;

            // warm up, so that the JIT does not distort the first measurement
            small();

            for (var attempt = 0; attempt < attempts; attempt++)
            {
                smallest = Math.Min(smallest, Measure(small));
                largest = Math.Min(largest, Measure(large));
            }

            return (double)largest / Math.Max(smallest, 1);
        }

        /// <summary>
        /// Reads the processor cycles a thread has used.
        /// </summary>
        /// <param name="thread">The handle of the thread.</param>
        /// <param name="cycles">The cycles.</param>
        /// <returns>True if the cycles were read.</returns>
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);

        /// <summary>
        /// Returns the handle of the calling thread.
        /// </summary>
        /// <returns>The handle.</returns>
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentThread();
    }
}
