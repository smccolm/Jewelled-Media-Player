using System.IO;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace GemCuts;

// Right-handed model space. The bezel is in XY, the camera looks down -Z.
// Distances are in girdle radii. One plane per polished face, including kites.
internal sealed class Cut
{
    internal readonly record struct Facet(Vector3 Normal, float Offset, int[] Loop);
    public readonly Vector3[] Vertices;
    public readonly Facet[] Faces;
    public readonly Plane[] Surfaces;
    public readonly string Name;
    public readonly int Symmetry;
    public readonly float Aperture;
    const float Epsilon = .00001f;

    public static Cut Triangular()
    {
        // Each tier is a regular 16-gon. Rotating the middle tier by half a
        // sector forms two bands of 32 triangles and a 16-face cap.
        var points = Girdle();
        Ring(points,16,.70f,.263f,PI/16);
        Ring(points,16,.40f,.393f);
        points.Add(new(0,0,.448f));
        // Starburst #58. The 16 outer pavilion vertices sit halfway
        // between the girdle tips. The inner eight line up with every
        // other tip, splitting the returning light into eight groups.
        Ring(points,8,.39f,-.628f);
        Ring(points,16,.734f,-.334f,PI/16);
        points.Add(new(0,0,-.946f));
        return new("Play",8,points);
    }

    public static Cut Square()
    {
        var points = Girdle();
        // The flat square over the Stop mark transitions through a cut-corner
        // octagon to the round seat. A second octagon under the girdle
        // directs returning light along the four edges of the table.
        Ring(points, 4, .385f * Sqrt(2), .365f, PI/4);
        Octagon(points, .632f, .364f, .25f);
        Octagon(points, .423f, .193f, -.52f);
        points.Add(new(0, 0, -.84f));
        return new("Stop", 4, points);
    }

    const float Belt = .03f;
    static List<Vector3> Girdle()
    {
        var points = new List<Vector3>();
        Ring(points, 16, 1, Belt);
        Ring(points, 16, 1, -Belt);
        return points;
    }
    static void Ring(List<Vector3> points, int count, float radius, float z, float start = 0)
    {
        for (int i=0; i<count; ++i)
        {
            var (s,c) = SinCos(start + MathF.Tau*i/count);
            points.Add(new(radius*c, radius*s, z));
        }
    }
    static void Octagon(List<Vector3> points, float x, float y, float z)
    {
        float radius = Sqrt(x*x+y*y), angle = Atan2(y,x);
        Ring(points, 4, radius, z, angle);
        Ring(points, 4, radius, z, -angle);
    }

    Cut(string name, int order, List<Vector3> points)
    {
        Name = name;
        Symmetry = order;
        Aperture = Cos(PI/16) - .002f;
        Vertices = points.ToArray();
        Faces = Hull().ToArray();
        Validate();
        Surfaces = PolishedSurfaces().ToArray();
    }

    // Clip both sides of a crown edge by the same physical distance. The
    // bisector plane makes a hairline polished bevel that can catch a strip
    // light. Like the main faces it affects both incoming and internal rays.
    IEnumerable<Plane> PolishedSurfaces()
    {
        foreach(var face in Faces) yield return new Plane(face.Normal,-face.Offset);
        if (Name=="Stop") yield break;
        const float width=.006f;
        for(int i=0;i<Faces.Length;i++)
        for(int j=0;j<i;j++)
        {
            var a=Faces[i]; var b=Faces[j];
            if(a.Normal.Z<=.01f || b.Normal.Z<=.01f || a.Loop.Intersect(b.Loop).Count()!=2)continue;
            var sum=a.Normal+b.Normal;
            float offset=(a.Offset+b.Offset)/sum.Length()-width*(a.Normal-b.Normal).Length()*.5f;
            yield return new Plane(Normalize(sum),-offset);
        }
    }

    // Small convex hull by supporting planes. Merge coplanar triples so a
    // polished polygon has exactly one normal and no artificial diagonal.
    IEnumerable<Facet> Hull()
    {
        var v = Vertices;
        for (int i=0; i<v.Length-2; i++)
        for (int j=i+1; j<v.Length-1; j++)
        for (int k=j+1; k<v.Length; k++)
        {
            Vector3 n = Cross(v[j]-v[i], v[k]-v[i]);
            if (n.LengthSquared()<1e-10f) continue;
            n = Normalize(n);
            if (Dot(n,v[i]) < 0) n = -n;
            float h = Dot(n,v[i]);
            bool outside = false;
            foreach (var p in v)
                if (Dot(n,p)-h > Epsilon) { outside = true; break; }
            if (outside) continue;
            var loop = Enumerable.Range(0,v.Length).Where(t=>Abs(Dot(n,v[t])-h)<Epsilon).ToArray();
            if (loop[0]!=i || loop[1]!=j || loop[2]!=k) continue;
            Vector3 center = loop.Aggregate(Zero,(sum,t)=>sum+v[t])/loop.Length;
            Vector3 x = Normalize(v[i]-center), y = Cross(n,x);
            Array.Sort(loop.Select(t=>Atan2(Dot(y,v[t]-center),Dot(x,v[t]-center))).ToArray(),loop);
            yield return new(n,h,loop);
        }
    }

    void Validate()
    {
        var edges = new HashSet<(int,int)>();
        var v = Vertices;
        float volume = 0;
        foreach (var (normal,h,loop) in Faces)
        {
            if (!(h>0 && Abs(normal.Length()-1)<Epsilon) || v.Any(p=>Dot(normal,p)-h>Epsilon))
                throw new InvalidDataException("A plane is not an outward support of the solid.");
            for (int i=0; i<loop.Length; i++)
            {
                int a=loop[i], b=loop[(i+1)%loop.Length], c=loop[(i+2)%loop.Length];
                if (!edges.Add((a,b)) || Abs(Dot(normal,v[a])-h)>Epsilon ||
                    Dot(normal,Cross(v[b]-v[a],v[c]-v[b]))<=Epsilon)
                    throw new InvalidDataException("Duplicate edge, non-planar or inverted face.");
                volume += h*Dot(normal,Cross(v[a],v[b]))/6;
            }
        }
        if (!(volume>0) || edges.Any(e=>!edges.Contains((e.Item2,e.Item1))) ||
            edges.Select(e=>e.Item1).Distinct().Count()!=v.Length || v.Length-edges.Count/2+Faces.Length!=2)
            throw new InvalidDataException("The stone is not a sealed convex solid.");
        var turn=Matrix4x4.CreateRotationZ(MathF.Tau/Symmetry);
        if (v.Any(p=>!v.Any(q=>Distance(Transform(p,turn),q)<Epsilon)))
            throw new InvalidDataException("Cut lost its rotational symmetry.");
        Console.WriteLine($"{Name}  V={v.Length} E={edges.Count/2} F={Faces.Length}  volume={volume:F4}  " +
            $"crown={Faces.Count(p=>p.Normal.Z>.001f)}  pavilion={Faces.Count(p=>p.Normal.Z<-.001f)}");
    }
}
