// The rounds loaded in one gun, out of the ammo the player carries for it.
// Plain C# with the time passed in, so the logic tests can run it.
public class Magazine
{
    public int Loaded { get; private set; }
    public bool Reloading { get; private set; }

    float startedAt;
    float readyAt;

    // a full magazine, or whatever ammo is left
    public void Fill(int size, int carried)
    {
        Loaded = System.Math.Max(0, System.Math.Min(size, carried));
        Reloading = false;
    }

    // returns false when there's nothing to put in
    public bool StartReload(float now, float seconds, int size, int carried)
    {
        if (Reloading || Loaded >= System.Math.Min(size, carried)) return false;
        Reloading = true;
        startedAt = now;
        readyAt = now + seconds;
        return true;
    }

    // returns true on the frame the new magazine goes in
    public bool Tick(float now, int size, int carried)
    {
        if (!Reloading || now < readyAt) return false;
        Fill(size, carried);
        return true;
    }

    // swapping guns, or firing what's still loaded, drops the reload
    public void Cancel()
    {
        Reloading = false;
    }

    public void Spend()
    {
        if (Loaded > 0) Loaded--;
    }

    // a single round pushed straight in, without a reload
    public void Chamber()
    {
        Loaded++;
    }

    // 0 as the reload starts, 1 when it's done
    public float Progress(float now)
    {
        return Reloading && readyAt > startedAt ? System.Math.Min(1f, (now - startedAt) / (readyAt - startedAt)) : 1f;
    }
}
