namespace Emerald;

internal enum GlintSlot { Play, Stop, Accent }

// One timer drives all three countdowns. Advance by the scheduled delay so
// a late dispatcher tick never bunches two sparkles together to catch up.
internal sealed class GlintSchedule(Random random)
{
    const int SeparationMs=1500;
    int play,stop,accent;
    internal int DelayMs=>Math.Min(play,Math.Min(stop,accent));

    internal void Reset()
    {
        play=random.Next(7000,16001);
        stop=random.Next(20000,40001);
        accent=int.MaxValue;
    }

    internal GlintSlot Advance()
    {
        int elapsed=DelayMs;
        play-=elapsed;
        stop-=elapsed;
        accent-=elapsed;
        if(stop==0)
        {
            // The next Play is already due within 16 seconds.
            stop=random.Next(20000,40001);
            return GlintSlot.Stop;
        }
        if(play==0)
        {
            // Reserve Stop's time first. Draw Play within its usual range,
            // leaving enough room on either side for the star to fade.
            do play=random.Next(7000,16001);
            while(Math.Abs(play-stop)<SeparationMs);
            accent=random.Next(play*4/10,play*6/10);
            if(Math.Abs(accent-stop)<SeparationMs)accent=int.MaxValue;
            return GlintSlot.Play;
        }
        accent=int.MaxValue;
        return GlintSlot.Accent;
    }
}
