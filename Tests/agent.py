"""Black-box test client for the packaged binaries. Never attaches to the regular profile."""
import json, pathlib, subprocess, sys, time, uuid, shutil, threading, queue, statistics
root=pathlib.Path(__file__).resolve().parents[1]
if len(sys.argv)>1:
    release=pathlib.Path(sys.argv[1]).resolve()
else:
    import xml.etree.ElementTree as ET
    version=ET.parse(root/'Directory.Build.props').findtext('PropertyGroup/Version')
    release=root/'artifacts'/('Release-'+version)
results=root/'artifacts'/'results'
results.mkdir(parents=True,exist_ok=True)
def ident():return uuid.uuid4().hex
def launch(cmd,cwd,**kw):return subprocess.Popen(cmd,cwd=cwd,creationflags=subprocess.CREATE_NO_WINDOW,**kw)
def exercise(mcp):
    name='Mcp' if mcp else 'Cli'
    cwd=results/(name+'-'+ident()[:8])
    fixtures=cwd/'artifacts'/'fixtures'
    fixtures.mkdir(parents=True)
    for tone in ['A','B','C']:
        shutil.copyfile(root/'artifacts'/'fixtures'/'tone.flac',fixtures/(tone+'.flac'))
    def start():return launch([release/'Emerald.exe','--test-profile','--minimized'],cwd)
    app=start()
    peer=None
    timings=[]
    log=[]
    try:
        if mcp:
            peer=launch([release/'Emerald.Mcp.exe','--test-profile'],cwd,stdin=subprocess.PIPE,stdout=subprocess.PIPE,text=True,encoding='utf-8')
            lines=queue.Queue()
            def listen():
                for line in peer.stdout:lines.put(json.loads(line))
            threading.Thread(target=listen,daemon=True).start()
            def rpc(method,params,notify=False):
                message={'jsonrpc':'2.0','method':method,'params':params}
                if not notify:message['id']=ident()
                peer.stdin.write(json.dumps(message)+'\n')
                peer.stdin.flush()
                if notify:return
                while True:
                    reply=lines.get(timeout=16)
                    if reply.get('id')==message['id']:
                        assert 'result' in reply,reply
                        return reply['result']
            hello=rpc('initialize',dict(protocolVersion='2025-06-18',capabilities={},clientInfo={'name':'Emerald fixture client','version':'1.0'}))
            rpc('notifications/initialized',{},True)
            tools={t['name']:t for t in rpc('tools/list',{})['tools']}
            print('negotiated',hello['protocolVersion'],len(tools),'tools')
        def invoke(action,fields=None,key=None,rev=None,error=None):
            args=(fields or {}).copy()
            req=dict(version=1,requestId=ident(),action=action)
            if key:req.update(expectedRevision=rev,idempotencyKey=key)
            t=time.perf_counter()
            if mcp:
                tool=action.replace('.','_')
                assert tool in tools
                if key:args.update(expectedRevision=rev,idempotencyKey=key)
                response=rpc('tools/call',dict(name=tool,arguments=args))
                reply=response['structuredContent']
            else:
                req['args']=args
                proc=subprocess.run([release/'Emerald.Cli.exe','invoke','--stdin','--json','--test-profile'],cwd=cwd,input=json.dumps(req),capture_output=True,encoding='utf-8',timeout=18,creationflags=subprocess.CREATE_NO_WINDOW)
                assert proc.stdout,proc.stderr
                reply=json.loads(proc.stdout)
            ms=round(1000*(time.perf_counter()-t),2)
            log.append((action,reply.get('error'),ms))
            if action=='state.get' and not reply.get('error'):timings.append(ms)
            assert reply.get('error')==error,(action,reply)
            return reply.get('result')
        def read():return invoke('state.get')
        def ready():
            until=time.monotonic()+15
            while True:
                assert app.poll() is None,app.returncode
                try:return read()
                except AssertionError:
                    if time.monotonic()>until:raise
                    time.sleep(.15)
        def change(action,**fields):return invoke(action,fields,ident(),read()['revision'])
        def wait(state):return invoke('state.wait',dict(state=state,timeoutMs=5000))
        def stop():
            change('window.exit')
            assert app.wait(timeout=8)==0
        assert ready()['bling'] is True
        catalogue=invoke('actions.list')
        if mcp: assert set(tools)=={op['tool'] for op in catalogue}
        assert invoke('actions.describe',{'id':'queue.move'})['mutates']
        media=invoke('media.list')
        assert len(media)==3,media
        a,b,c=[x['mediaId'] for x in media]
        change('playlist.create',name='Night Drive')
        change('media.add',mediaIds=[a,b,a],target='editor')
        change('playlist.save')
        change('playlist.load',play=True)
        play=wait('playing')
        current=play['currentOccurrenceId']
        change('settings.bling',enabled=False)
        dark=read()
        assert not dark['bling'] and dark['playbackGeneration']==play['playbackGeneration']
        change('playlist.create',name='Daylight')
        change('media.add',mediaIds=[b,c],target='editor')
        day=read()['editor']['rows']
        change('editor.move',occurrenceIds=[day[1]['occurrenceId']],beforeOccurrenceId=day[0]['occurrenceId'])
        change('queue.append',occurrenceIds=[x['occurrenceId'] for x in day])
        rows=read()['queue']['rows']
        first,second,dup,four,five=[x['occurrenceId'] for x in rows]
        assert rows[0]['mediaId']==rows[2]['mediaId'] and first!=dup
        rev=read()['revision']
        move=dict(occurrenceIds=[dup],beforeOccurrenceId=second)
        key=ident()
        invoke('queue.move',move,key,rev-1,'revision_conflict')
        invoke('queue.move',move,key,rev)
        assert invoke('queue.move',move,key,rev)['replayed']
        invoke('queue.remove',{'occurrenceIds':[dup]},key,rev,'key_reused')
        change('queue.save')
        after=read()
        assert [x['occurrenceId'] for x in after['queue']['rows']]==[first,dup,second,four,five]
        assert after['sourceId']!=after['selectedId'] and after['editor']['dirty'] and not after['queue']['dirty']
        assert after['currentOccurrenceId']==current and play['playbackGeneration']==after['playbackGeneration']
        change('editor.append',occurrenceIds=[second,first])
        copied=read()
        draft=copied['editor']['rows']
        assert draft[:-2]==after['editor']['rows'] and [x['mediaId'] for x in draft[-2:]]==[a,b]
        assert all(x['occurrenceId'] not in (first,second) for x in draft[-2:])
        assert copied['queue']==after['queue'] and copied['currentOccurrenceId']==current
        assert copied['playbackGeneration']==play['playbackGeneration']
        if after['state']!='playing':change('playback.play',occurrenceId=first);wait('playing')
        change('playback.pause')
        wait('paused')
        change('playback.seek',positionMs=3000)
        change('playback.repeat',mode='all')
        change('layout.set',lengthWidth=122,mainWidth=603,playlistWidth=511)
        for editor,visible in [(False,True),(False,False),(True,False),(True,True)]:
            change('layout.set',editorVisible=editor,queueVisible=visible)
            layout=read()['layout']
            assert layout['editorVisible']==editor and layout['queueVisible']==visible
            assert layout['lengthWidth']==122
            assert layout['mainWidth']==603 and layout['playlistWidth']==511
        before=read()
        assert before['state']=='paused'
        stop()
        app=start()
        restored=ready()
        assert restored['bling'] is False
        change('settings.bling',enabled=True)
        assert read()['bling'] is True
        assert restored['state']=='paused'
        assert restored['layout']['lengthWidth']==122
        assert restored['layout']['mainWidth']==603 and restored['layout']['playlistWidth']==511
        assert restored['currentOccurrenceId']==before['currentOccurrenceId']
        assert restored['queue']==before['queue'] and restored['editor']==before['editor']
        assert restored['repeat']=='all' and restored['epoch']!=before['epoch']
        assert abs(restored['positionMs']-3000)<600,restored['positionMs']
        stop()
        print(name,'PASS',len(log),'requests')
        (results/(name+'.json')).write_text(json.dumps(dict(requests=log,readMedianMs=statistics.median(timings),p95Ms=sorted(timings)[int(.95*len(timings))]),indent=1))
    finally:
        if peer:peer.stdin.close();peer.wait(timeout=5)
        if app.poll() is None:app.terminate();app.wait(timeout=5)
        (cwd/'trace.json').write_text(json.dumps(log))
for mode in [True,False]:exercise(mode)
