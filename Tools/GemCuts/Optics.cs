using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace GemCuts;

internal static class Optics
{
    // Single-index dielectric in air. The absorption coefficients are art
    // parameters per unit length, independent of the face being shaded.
    internal const float Index = 1.58f;
    static readonly Vector3 Absorption = new(2.9f, .19f, .94f);

    // normal points into the incident medium, eta = n_in / n_out.
    // Return unpolarized Fresnel reflectance and the transmitted direction.
    public static float Split(Vector3 ray, Vector3 normal, float eta, out Vector3 transmitted)
    {
        float ci = Math.Clamp(-Dot(ray,normal),0,1);
        float ct2 = 1 - eta*eta*(1-ci*ci);
        if (ct2 <= 0) { transmitted=Zero; return 1; }
        float ct = Sqrt(ct2);
        transmitted = Normalize(ray*eta + normal*(eta*ci-ct));
        float rs = (eta*ci-ct)/(eta*ci+ct);
        float rp = (ci-eta*ct)/(ci+eta*ct);
        return .5f*(rs*rs+rp*rp);
    }

    // The convex body is the intersection of its supporting half spaces.
    // Clip the camera ray on entry. Inside, take the first outward crossing.
    public static int Entry(Cut cut, Vector3 origin, Vector3 ray, out float distance)
    {
        distance = float.NegativeInfinity;
        float far = float.PositiveInfinity;
        int first = -1;
        for(int i=0; i<cut.Surfaces.Length; i++)
        {
            ref readonly var f = ref cut.Surfaces[i];
            float cos = Dot(ray,f.Normal), gap = -f.D-Dot(origin,f.Normal);
            if (Abs(cos)<1e-7f) { if (gap<0) return -1; continue; }
            float t = gap/cos;
            if (cos>0) far = Min(far,t);
            else if(t>distance) { first=i; distance=t; }
            if (far<distance) return -1;
        }
        return first;
    }
    static int Exit(Cut cut, int last, Vector3 origin, Vector3 ray, out float distance)
    {
        distance = float.PositiveInfinity;
        int first = -1;
        for(int i=0; i<cut.Surfaces.Length; i++)
        {
            ref readonly var f = ref cut.Surfaces[i];
            float cos = Dot(ray,f.Normal);
            if (cos<=1e-7f || i==last) continue;
            float t = (-f.D-Dot(origin,f.Normal))/cos;
            if (t<distance) { first=i; distance=Max(0,t); }
        }
        return first;
    }

    // Soft studio cards surrounding the stone. Map a departing ray to a
    // sphere a few radii away so the reflected lights vary across a flat face.
    static float Soft(float v)
    {
        float t = Math.Clamp(v,0,1);
        return t*t*(3-2*t);
    }
    static float Card(Vector3 p, Vector3 center, float width, float feather)
        => Soft((Dot(p,center)-width)/feather+.5f);
    static readonly Vector3 Key=Normalize(new(-.68f,.72f,.6f)), Rim=Normalize(new(.88f,.16f,.48f)),
        Bounce=Normalize(new(.18f,-.86f,.65f)), Strip=Normalize(new(-.8f,.55f,.26f));

    static Vector3 Studio(Cut cut, Vector3 point, Vector3 ray, Vector3 energy, Span<float> sweep)
    {
        float b = Dot(point,ray);
        var p = (point+ray*(Sqrt(b*b+16-point.LengthSquared())-b))*.25f;
        float key = Card(p,Key,.72f,.32f), side = Card(p,Rim,.8f,.18f);
        float bottom = Card(p,Bounce,.81f,.28f), white = Card(p,Strip,.973f,.052f);
        float light = .045f + .095f*(.5f+.5f*p.Z) + 2.6f*key + 1.55f*side + 2*bottom;
        if (!sweep.IsEmpty)
        {
            // The same ray paths also sample a narrow moving vertical softbox.
            float u = (p.X-.25f*p.Y+1.34f)/2.68f*(sweep.Length-1);
            // Favor the surface reflection over the green light returning
            // through the pavilion so the moving strip preserves contrast.
            float weight = Soft((p.Z+.1f)*4)*(.26f*energy.Y + 3.95f*energy.X);
            for(int i=Math.Max(0,(int)u-2); i<=Math.Min(sweep.Length-1,(int)u+2); i++)
                sweep[i]+=weight*Exp(-1.25f*(i-u)*(i-u));
        }
        Vector3 scene=new Vector3(.075f,1,.60f)*light + new Vector3(white*3);
        if (cut.Name=="Play")
        {
            // Two concentric softboxes at different elevations separate
            // the two rows of alternating crown slopes.
            const float radius=12.5f;
            float height=(point.Z+ray.Z*(Sqrt(b*b+radius*radius-point.LengthSquared())-b))/radius;
            float outer = Exp(-MathF.Pow((height-.169f)/.026f,2));
            float inner = Exp(-MathF.Pow((height-.638f)/.019f,2));
            float tilt = .54f+.40f*MathF.Sin(3*MathF.Atan2(p.Y,p.X)+1);
            // Soften the crown lights to reveal the deeper pavilion reflections.
            const float ringStrength=.48f, glintStrength=.52f;
            scene+=new Vector3(.002f,1,.34f)*(ringStrength*(outer*tilt*12+inner*(1.1f-tilt)*26));
            float line = Exp(-MathF.Pow((height-.239f)/.009f,2))*Soft((Abs(p.X-.57f*p.Y)-1.015f)*8);
            scene+=new Vector3(30,71,56)*line*glintStrength;
        }
        return energy * scene;
    }

    public static Vector3 Trace(Cut cut, Vector3 eye, Vector3 ray, Span<float> sweep)
    {
        int face = Entry(cut,eye,ray,out float distance);
        if(face<0) return Zero;
        Vector3 p=eye+distance*ray, n=cut.Surfaces[face].Normal;
        float f = Split(ray,n,1/Index,out var inside);
        Vector3 result=Studio(cut,p,Reflect(ray,n),new(f),sweep);
        Vector3 weight=new(1-f);
        ray=inside;
        // At each interface accumulate all energy escaping to the studio,
        // then follow the reflected remainder, including total reflection.
        for(int bounce=0; bounce<16 && weight.Y>.0001f; ++bounce)
        {
            face=Exit(cut,face,p,ray,out distance);
            if (face<0) throw new InvalidOperationException("Ray escaped without an exit face.");
            p+=ray*distance;
            weight*=Vector3.Exp(-Absorption*distance);
            n=cut.Surfaces[face].Normal;
            f=Split(ray,-n,Index,out var outgoing);
            if (f<1) result+=Studio(cut,p,outgoing,weight*(1-f),sweep);
            weight*=f;
            ray=Normalize(Reflect(ray,n));
        }
        return result;
    }
}
