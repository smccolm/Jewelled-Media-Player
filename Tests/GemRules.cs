using System.Numerics;
using GemCuts;
using Xunit;

namespace Emerald.Tests;

public class GemRules
{
    [Fact]
    public void StarburstPlayHasATriangularCrownAndTwoPavilionTiers()
    {
        // Construction also verifies manifold edges, convexity and symmetry.
        var cut=Cut.Triangular();
        var crown=cut.Faces.Where(f=>f.Normal.Z>.001f).ToArray();
        Assert.Equal(80,crown.Length);
        Assert.All(crown,f=>Assert.Equal(3,f.Loop.Length));
        Assert.Equal(64,cut.Faces.Count(f=>f.Normal.Z<-.001f));
        Assert.Equal(16,cut.Vertices.Count(v=>v.Z==-.334f));
        Assert.Equal(8,cut.Vertices.Count(v=>v.Z==-.628f));
        Assert.Equal(-.946f,cut.Vertices.Min(v=>v.Z));
    }

    [Fact]
    public void StopHasASquareTableAndFourfoldSymmetry()
    {
        var cut=Cut.Square();
        Assert.Equal(4,cut.Symmetry);
        var table=Assert.Single(cut.Faces,f=>f.Normal.Z>.999f);
        Assert.Equal(4,table.Loop.Length);
        Assert.Equal(32,cut.Faces.Count(f=>f.Normal.Z<-.001f));
    }

    [Fact]
    public void InterfaceObeysSnellAndFresnelAtNormalAndObliqueIncidence()
    {
        var n=Vector3.UnitZ;
        float ratio=1/Optics.Index;
        float reflected=Optics.Split(-n,n,ratio,out var straight);
        Assert.Equal(-n,straight);
        Assert.Equal(MathF.Pow((1-ratio)/(1+ratio),2),reflected,5);
        var ray=new Vector3(.6f,0,-.8f);
        float f=Optics.Split(ray,n,ratio,out var bent);
        Assert.Equal(ray.X*ratio,bent.X,5);
        Assert.Equal(1f,bent.Length(),5);
        Assert.Equal(f,Optics.Split(-bent,-n,Optics.Index,out var reversed),5);
        Assert.True(Vector3.Distance(-ray,reversed)<.00001f);
    }

    [Fact]
    public void NoLightEscapesBeyondTheCriticalAngle()
    {
        float f=Optics.Split(new(.8f,0,-.6f),Vector3.UnitZ,Optics.Index,out var outgoing);
        Assert.Equal(1f,f);
        Assert.Equal(Vector3.Zero,outgoing);
    }

    [Fact]
    public void BothStonesReturnFiniteLightAcrossTheOpening()
    {
        foreach(var cut in new[]{Cut.Triangular(),Cut.Square()})
        {
            float[] sweep=new float[16];
            for(int ring=0;ring<=10;ring++)
            for(int i=0;i<64;i++)
            {
                var (s,c)=MathF.SinCos(i*MathF.Tau/64);
                var start=new Vector3(c,s,0)*cut.Aperture*(ring/10f)+Vector3.UnitZ*2;
                var value=Optics.Trace(cut,start,-Vector3.UnitZ,sweep);
                Assert.True(float.IsFinite(value.LengthSquared()) && value.Y>0);
            }
            Assert.True(sweep.Max()>0);
        }
    }
}
