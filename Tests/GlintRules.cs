using Xunit;

namespace Emerald.Tests;

public class GlintRules
{
    [Fact]
    public void IdleSparklesKeepTheirIntervalsAndNeverOverlap()
    {
        var schedule=new GlintSchedule(new Random(58));
        for(int run=0;run<100;run++)
        {
            schedule.Reset();
            int now=0,play=0,stop=0;
            for(int i=0;i<1000;i++)
            {
                int delay=schedule.DelayMs;
                Assert.InRange(delay,1500,16000);
                now+=delay;
                switch(schedule.Advance())
                {
                    case GlintSlot.Play:
                        Assert.InRange(now-play,7000,16000);
                        play=now;
                        break;
                    case GlintSlot.Stop:
                        Assert.InRange(now-stop,20000,40000);
                        stop=now;
                        break;
                }
                Assert.InRange(now-play,0,16000);
                Assert.InRange(now-stop,0,40000);
            }
        }
    }
}
