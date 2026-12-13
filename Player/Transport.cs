using System.Diagnostics;
using System.Threading.Channels;
using System.Windows.Threading;
namespace Emerald;

sealed class Transport(Dispatcher ui,Action<Observation> report)
{
    readonly Channel<EngineCommand> mailbox=Channel.CreateUnbounded<EngineCommand>();
    public void Start()=>_=Task.Run(Run);
    public void Send(EngineCommand item)=>mailbox.Writer.TryWrite(item);
    public TaskCompletionSource Closed {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Close()=>mailbox.Writer.TryComplete();
    async Task Run()
    {
        Process? worker=null;int generation=0;
        try{
            await foreach(var command in mailbox.Reader.ReadAllAsync())
            {
                generation=command.Generation;
                try{
                    if(worker==null || worker.HasExited)
                    {
                        worker?.Dispose();
                        var info=new ProcessStartInfo(Environment.ProcessPath!,"--worker"){UseShellExecute=false,CreateNoWindow=true,
                            WorkingDirectory=AppContext.BaseDirectory,RedirectStandardInput=true,RedirectStandardOutput=true};
                        var child=worker=Process.Start(info)!;
                        _=Task.Run(async ()=>{
                            try{
                                while(await child.StandardOutput.ReadLineAsync() is {} json)
                                {
                                    var snapshot=JsonSerializer.Deserialize<Observation>(json)!;
                                    await ui.InvokeAsync(()=>report(snapshot));
                                }
                            }catch(Exception){}
                            if(child==worker && !mailbox.Reader.Completion.IsCompleted)
                            {
                                int failed=generation;
                                await ui.InvokeAsync(()=>report(new(failed,"failed",Error:"Decoder closed. Press Play to retry.")));
                            }
                        });
                    }
                    await worker.StandardInput.WriteLineAsync(JsonSerializer.Serialize(command));
                }catch{int failed=generation;await ui.InvokeAsync(()=>report(new(failed,"failed",Error:"Could not start the decoder.")));}
            }
            if(worker!=null && !worker.HasExited)
            {
                worker.StandardInput.Close();
                if(!worker.WaitForExit(2500))worker.Kill();
            }
        }finally{worker?.Dispose();Closed.TrySetResult();}
    }
}
