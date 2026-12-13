using NVorbis;
namespace Emerald;

// VLC 3's Ogg demuxer sometimes runs directly to EOF after a paused seek on
// small Vorbis files. Adapt those streams to seekable IEEE float WAVE in the worker.
sealed class VorbisStream : Stream
{
    readonly VorbisReader decoder;
    readonly Stream file;
    readonly byte[] header;
    readonly float[] samples=new float[16384];
    readonly int stride;
    long position,decoded=-1;
    VorbisStream(Stream source,VorbisReader reader,uint bytes)
    {
        decoder=reader;file=source;
        stride=decoder.Channels*4;
        using var buffer=new MemoryStream();
        using var writer=new BinaryWriter(buffer);
        writer.Write("RIFF"u8);writer.Write(bytes+36u);writer.Write("WAVEfmt "u8);writer.Write(16);
        writer.Write((ushort)3);writer.Write((ushort)reader.Channels);writer.Write(reader.SampleRate);
        writer.Write(reader.SampleRate*stride);writer.Write((ushort)stride);writer.Write((ushort)32);
        writer.Write("data"u8);writer.Write(bytes);
        header=buffer.ToArray();Length=bytes+44L;
    }
    public static Stream Adapt(Stream source)
    {
        Span<byte> prefix=stackalloc byte[64];
        int n=source.Read(prefix);source.Position=0;
        if(!prefix[..n].StartsWith("OggS"u8) || prefix[..n].IndexOf("vorbis"u8)<0)return source;
        VorbisReader? decoder=null;
        try{
            decoder=new VorbisReader(source,false);
            long size=checked(decoder.TotalSamples*decoder.Channels*4L);
            if(decoder.Channels is 1 or 2 && size is >0 and <4294967200L)
                return new VorbisStream(source,decoder,(uint)size);
        }catch(Exception){}
        decoder?.Dispose();source.Position=0;return source;
    }
    public override int Read(byte[] buffer,int offset,int count)
    {
        if(position>=Length || count==0)return 0;
        count=(int)Math.Min(count,Length-position);
        if(position<header.Length)
        {
            int take=Math.Min(header.Length-(int)position,count);
            Buffer.BlockCopy(header,(int)position,buffer,offset,take);
            position+=take;return take;
        }
        long frame=(position-header.Length)/stride;
        int shift=(int)((position-header.Length)%stride);
        if(decoded!=frame)decoder.SamplePosition=frame;
        int frames=Math.Min(samples.Length/decoder.Channels,(count+shift+stride-1)/stride);
        int read=decoder.ReadSamples(samples,0,frames*decoder.Channels);
        if(read==0)return 0;
        decoded=frame+read/decoder.Channels;
        int bytes=Math.Min(count,read*4-shift);
        Buffer.BlockCopy(samples,shift,buffer,offset,bytes);position+=bytes;
        return bytes;
    }
    public override long Seek(long value,SeekOrigin origin)=>Position=origin switch{SeekOrigin.Current=>position+value,SeekOrigin.End=>Length+value,_=>value};
    public override long Position{get=>position;set=>position=value>=0?value:throw new IOException();}
    public override long Length{get;}
    public override bool CanRead=>true;
    public override bool CanSeek=>true;
    public override bool CanWrite=>false;
    public override void Flush(){}
    public override void SetLength(long length)=>throw new NotSupportedException();
    public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    protected override void Dispose(bool disposing){if(disposing){decoder.Dispose();file.Dispose();}base.Dispose(disposing);}
}
