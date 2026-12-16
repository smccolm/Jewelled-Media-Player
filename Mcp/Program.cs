using Emerald.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.Text.Json;
using System.Text.Json.Nodes;

bool test=args.Contains("--test-profile");
var options=new McpServerOptions{
    ServerInfo=new(){Name="Emerald",Version="0.1.20"},
    Capabilities=new(){Tools=new()},
    Handlers=new(){
        ListToolsHandler=(_,_)=>ValueTask.FromResult(new ListToolsResult{
            Tools=Catalogue.All.Select(x=>new Tool{
                Name=x.Tool,Description=x.Description+(x.Write?" Supply the revision from state_get and a unique idempotency key.":""),
                InputSchema=JsonSerializer.SerializeToElement(x.Schema()),
                OutputSchema=JsonSerializer.SerializeToElement(new{type="object",properties=new{status=new{type="string"},result=new{},error=new{}}})
            }).ToList()
        }),
        CallToolHandler=async(context,token)=>{
            var op=Catalogue.All.FirstOrDefault(x=>x.Tool==context.Params?.Name);
            string reply=op==null?Wire.Reply(new(),null,"unknown_action"):
                await Wire.Call(Wire.Request(op.Id,JsonSerializer.SerializeToNode(context.Params!.Arguments)?.AsObject()??new()),test,token);
            var json=JsonSerializer.Deserialize<JsonElement>(reply);
            return new CallToolResult{Content=[new TextContentBlock{Text=reply}],StructuredContent=json,IsError=json.GetProperty("status").GetString()!="completed"};
        }
    }
};
await using var server=McpServer.Create(new StdioServerTransport(options),options);
await server.RunAsync();
