// Watches how long frames take and says when to draw less, with no Unity types so the logic tests can feed it a
// slow phone. It only ever steps down: going back up would make the picture jump in and out on a warm phone.
public class QualityGovernor
{
    // 0 as the player set it, 1 lighter, 2 as light as it goes and a steady 30
    public const int Lightest = 2;
    // aiming for 60, this is where it stops feeling smooth
    const float SlowBelow = 48f;
    const float WindowSeconds = 3f, WarmUpSeconds = 2f;
    const int SlowWindows = 2;
    // one long frame is a loading hitch, not a slow phone
    const float Hitch = 0.25f;

    public int Step { get; private set; }
    float warmUp = WarmUpSeconds, time;
    int frames, slow;

    public QualityGovernor(int step)
    {
        Step = step < 0 ? 0 : step > Lightest ? Lightest : step;
    }

    // a fight begins: whatever was being measured is over
    public void Restart()
    {
        warmUp = WarmUpSeconds;
        time = 0f;
        frames = slow = 0;
    }

    // true when it's time to draw less
    public bool Tick(float frameSeconds)
    {
        if (Step >= Lightest || frameSeconds <= 0f || frameSeconds > Hitch) return false;
        if (warmUp > 0f)
        {
            warmUp -= frameSeconds;
            return false;
        }
        time += frameSeconds;
        frames++;
        if (time < WindowSeconds) return false;
        slow = frames / time < SlowBelow ? slow + 1 : 0;
        time = 0f;
        frames = 0;
        if (slow < SlowWindows) return false;
        Step++;
        Restart();
        return true;
    }
}
