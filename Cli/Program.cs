using System.Text;
using System.Text.Json.Nodes;
using Emerald.Core;
Console.OutputEncoding=new UTF8Encoding(false);
bool test=args.Contains("--test-profile");
var rest=args.Where(a=>a is not ("--test-profile" or "--json")).ToArray();
if(rest.Length<2 || rest[0]=="--help")
{
    Console.WriteLine("Emerald.Cli actions list | state get | <area> <verb> [--key value] | invoke --stdin\nEnable access from F10 in the player. For edits supply --expected-revision and --idempotency-key.");
    return 0;
}
try{
    JsonObject request;
    if(rest[0]=="invoke" && rest[1]=="--stdin")
        request=JsonNode.Parse(await Console.In.ReadToEndAsync())!.AsObject();
    else
    {
        var action=rest[0]+"."+rest[1];
        if(action=="playback.wait")action="state.wait";
        JsonObject fields=new();
        for(int i=2;i<rest.Length;i+=2)
        {
            var parts=rest[i].TrimStart('-').Split('-');
            string key=parts[0]+string.Concat(parts.Skip(1).Select(x=>char.ToUpperInvariant(x[0])+x[1..]));
            var value=rest[i+1];
            if(key is "editor" or "queue")fields[key+"Visible"]=value=="visible";
            else if(key is "expectedRevision" or "offset" or "limit" or "cursor" or "timeoutMs" or "value" or "positionMs" or "percent" or "rate" or "enabled" or "play" or "saved" or "queueVisible" or "editorVisible" or "lengthWidth" or "mainWidth" or "playlistWidth")fields[key]=JsonNode.Parse(value);
            else if(key is "occurrenceIds" or "mediaIds")fields[key]=new JsonArray(value.Split(',').Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());
            else fields[key]=value;
        }
        request=Wire.Request(action,fields);
    }
    var result=await Wire.Call(request,test);
    Console.WriteLine(result);
    return JsonNode.Parse(result)!["status"]?.ToString()=="completed"?0:1;
}catch{Console.Error.WriteLine("Invalid input. Use actions list for the contract.");return 2;}
