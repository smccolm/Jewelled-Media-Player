using System.IO;
using GemCuts;

// Run from the repository root. The player ships the results and needs no
// rendering service, extra dependencies or background rendering thread.
const int size=320, tile=128, frames=16;
string folder=args.Contains("--bake") ? "Player/Stones" : "artifacts/preview/gems";
Directory.CreateDirectory(folder);
var cuts=new[]{Cut.Triangular(),Cut.Square()};
foreach(var cut in cuts)
{
    var grade=Render.Calibrate(cut);
    var pixels=Render.Image(cut,grade,size,2);
    Render.Write(Path.Combine(folder,cut.Name+".png"),size,size,pixels);
    var atlas=Render.Highlights(cut,tile,frames);
    Render.Write(Path.Combine(folder,cut.Name+"Light.png"),tile,tile*frames,atlas);
}
if(!args.Contains("--bake"))Study.Export(folder,cuts);
