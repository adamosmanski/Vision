namespace Vision.Mobile.Camera;

public static class BitrateControl
{
    public const double Minimum = 0.25;
    private const double StepDown = 0.75;
    private const double StepUp = 1.08;
    private const int DropsForStepDown = 2;
    private const double SlowPingMs = 150;
    private const double FastPingMs = 80;

    private static double _factor = 1.0;
    private static int _lastDropped;

    public static double Factor => Volatile.Read(ref _factor);

    public static void Reset()
    {
        Volatile.Write(ref _factor, 1.0);
        _lastDropped = 0;
    }

    public static void Update(int droppedTotal, double? pingMs)
    {
        int dropped = Math.Max(0, droppedTotal - _lastDropped);
        _lastDropped = droppedTotal;

        double factor = Factor;
        if (dropped >= DropsForStepDown || pingMs > SlowPingMs)
            factor = Math.Max(Minimum, factor * StepDown);
        else if (dropped == 0 && (pingMs is null || pingMs < FastPingMs))
            factor = Math.Min(1.0, factor * StepUp);
        Volatile.Write(ref _factor, factor);
    }
}
