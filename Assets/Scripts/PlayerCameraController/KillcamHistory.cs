namespace PlayerCameraController
{
    // One rolling track per remote player. Ownership passes to DeadCamera on a kill.
    internal sealed class KillcamHistory<T> where T : struct
    {
        internal const double Duration = 3;
        private const int Rate = 30;
        private const int Capacity = Rate * (int)Duration + 2;
        private readonly double[] _times = new double[Capacity];
        private readonly T[] _frames = new T[Capacity];
        private int _first;
        private int _count;

        private int Last => (_first + _count - 1) % Capacity;
        internal double End => _times[Last];
        internal double Start => System.Math.Max(_times[_first], End - Duration);

        internal void Record(double now, T frame, bool final = false)
        {
            if (_count > 0)
            {
                double gap = now - End;
                if (gap > 0.25 || gap < 0)
                    _count = 0;
                else if (gap == 0)
                {
                    _frames[Last] = frame;
                    return;
                }
                else if (!final && gap < 1.0 / Rate)
                    return;
            }

            if (_count == Capacity)
                _first = (_first + 1) % Capacity;
            else
                _count++;

            _times[Last] = now;
            _frames[Last] = frame;
        }

        internal bool Ready => _count > 1 && End - Start >= 0.5;

        // Playback only moves forward. Retain the last sample for the impact hold.
        internal float Read(double time, out T a, out T b)
        {
            while (_count > 1 && _times[(_first + 1) % Capacity] <= time)
            {
                _first = (_first + 1) % Capacity;
                _count--;
            }

            int next = (_first + 1) % Capacity;
            a = _frames[_first];
            b = _count == 1 ? a : _frames[next];
            if (_count == 1 || time <= _times[_first]) return 0;
            return (float)((time - _times[_first]) / (_times[next] - _times[_first]));
        }
    }
}
