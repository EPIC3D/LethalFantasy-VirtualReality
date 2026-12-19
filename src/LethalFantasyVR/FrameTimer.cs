using System.Collections;
using System.Diagnostics;
using UnityEngine;

namespace LethalFantasyVR
{
    /// <summary>
    /// Wall-clock split of each frame: "work" = first Update .. end of frame (scripts + render submission),
    /// "gap" = end of frame .. next first Update (XR frame wait, present, engine work before scripts).
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    internal sealed class FrameTimer : MonoBehaviour
    {
        static readonly Stopwatch sw = Stopwatch.StartNew();
        double frameStart, lastEnd;
        internal static double WorkSum, GapSum, BeforeRenderSum; internal static int N;
        static double startStatic;
        static readonly double[] marks = new double[3];
        internal static void Mark(int i) => marks[i] += sw.Elapsed.TotalMilliseconds - startStatic;

        void OnEnable() { StartCoroutine(EndOfFrame()); Application.onBeforeRender += BeforeRender; }
        void OnDisable() => Application.onBeforeRender -= BeforeRender;

        void Update()
        {
            frameStart = sw.Elapsed.TotalMilliseconds; startStatic = frameStart;
            if (lastEnd > 0) GapSum += frameStart - lastEnd;
        }

        void BeforeRender() => BeforeRenderSum += sw.Elapsed.TotalMilliseconds - frameStart;

        IEnumerator EndOfFrame()
        {
            var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                lastEnd = sw.Elapsed.TotalMilliseconds;
                if (frameStart > 0) { WorkSum += lastEnd - frameStart; N++; }
            }
        }

        internal static string Report()
        {
            if (N == 0) return "";
            string r = $"frame split: Update end {marks[0] / N:F1}, LateUpdate start {marks[1] / N:F1}, LateUpdate end {marks[2] / N:F1}, scripts->beforeRender {BeforeRenderSum / N:F1}, scripts->endOfFrame {WorkSum / N:F1}, endOfFrame->nextUpdate {GapSum / N:F1} ms";
            WorkSum = GapSum = BeforeRenderSum = 0; N = 0; marks[0] = marks[1] = marks[2] = 0;
            return r;
        }
    }
}

namespace LethalFantasyVR
{
    /// <summary>Marks the end of Update and the start/end of LateUpdate for FrameTimer.</summary>
    [UnityEngine.DefaultExecutionOrder(32000)]
    internal sealed class FrameTimerLate : UnityEngine.MonoBehaviour
    {
        void Update() => FrameTimer.Mark(0);
        void LateUpdate() => FrameTimer.Mark(2);
    }

    [UnityEngine.DefaultExecutionOrder(-32000)]
    internal sealed class FrameTimerEarlyLate : UnityEngine.MonoBehaviour
    {
        void LateUpdate() => FrameTimer.Mark(1);
    }
}
