using System;
using PlayerCameraController;

internal static class KillcamTests
{
    internal static void Run()
    {
        var history = new KillcamHistory<double>();
        if (history.Ready) throw new Exception("Empty replay");
        for (int i = 0; i <= 1200; i++)
        {
            double time = i / 120.0;
            history.Record(time, time);
        }
        history.Record(10.01, 10.01, true);
        if (!history.Ready || Math.Abs(history.Start - 7.01) > 1e-6)
            throw new Exception("Incorrect rolling window");

        for (double time = history.Start; time < history.End; time += 0.013)
        {
            float t = history.Read(time, out double a, out double b);
            if (Math.Abs(a + (b - a) * t - time) > 1e-6)
                throw new Exception("Incorrect interpolation at " + time);
        }
        history.Read(12, out double first, out double last);
        if (first != 10.01 || last != first) throw new Exception("Impact hold changed pose");

        history.Record(20, 1);
        history.Record(20.25, 2);
        if (history.Ready) throw new Exception("Gap joined unrelated samples");
        history.Record(20.5, 3);
        if (!history.Ready) throw new Exception("Short valid replay rejected");
        history.Record(20.5, 4, true);
        history.Read(20.5, out first, out last);
        if (first != 4 || last != 4) throw new Exception("Duplicate timestamp lost final pose");
    }

#if KILLCAM_STANDALONE
    public static void Main() => Run();
#endif
}
