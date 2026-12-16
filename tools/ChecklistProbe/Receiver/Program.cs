using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MFDConnect.SimConnect.Efb;

internal static class Program
{
    private const string Dll="SimConnect.dll";
    private const string ReadEvent="mfd.chk.probe.v1.read", DataEvent="mfd.chk.probe.v1.data";
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_Open(out nint h,string name,nint hwnd,uint msg,nint signal,uint config);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_Close(nint h);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_GetNextDispatch(nint h,out nint data,out uint size);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_SubscribeToCommBusEvent(nint h,uint id,string name);
    [DllImport(Dll,ExactSpelling=true,CharSet=CharSet.Ansi)] static extern int SimConnect_CallCommBusEvent(nint h,string name,uint flags,uint size,byte[] data);

    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture!=Architecture.X64 || args.Length!=2)
            return 2;
        nint handle=0;
        try
        {
            if (Console.IsInputRedirected) throw new InvalidOperationException("Interactive console required");
            int[] abi=File.ReadAllText(args[0]).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            if (abi.Length!=6||abi[0]!=43||abi[1]!=28||abi[2]!=20||abi[3]!=24||abi[4]!=32||
                abi.Skip(1).Take(3).Any(x=>x<12||x+4>abi[4])||abi.Skip(1).Take(3).Distinct().Count()!=3||abi[5]<=0)
                throw new InvalidDataException("Unexpected CommBus ABI");
            // SDK header is authoritative; do not reuse the production WASM flag.
            var dll=NativeLibrary.Load(Path.GetFullPath(args[1]));
            NativeLibrary.SetDllImportResolver(typeof(Program).Assembly,(name,_,_)=>name==Dll?dll:0);
            Marshal.ThrowExceptionForHR(SimConnect_Open(out handle,"MFDConnect CHK Probe",0,0,0,0));
            Marshal.ThrowExceptionForHR(SimConnect_SubscribeToCommBusEvent(handle,1,DataEvent));
            Marshal.ThrowExceptionForHR(SimConnect_SubscribeToCommBusEvent(handle,2,"mfd.chk.probe.v1.ping"));
            Console.WriteLine("CHK receiver: R=request, Q=quit. PING confirms JS -> C# independently.");
            var clock=Stopwatch.StartNew();
            var frames=new BusFrames();
            var assembled=new StringBuilder();
            var buffer=new byte[65536];
            string? nonce=null;
            long started=0;
            int next=0,total=0,requests=0,ok=0,pings=0,packets=0;
            while (clock.Elapsed.TotalSeconds<240)
            {
                if (Console.KeyAvailable)
                {
                    var key=Console.ReadKey(true).Key;
                    if (key==ConsoleKey.Q) break;
                    if (key==ConsoleKey.R && nonce==null && requests<6)
                    {
                        nonce=Guid.NewGuid().ToString("N"); next=total=0; assembled.Clear(); frames=new BusFrames();
                        started=clock.ElapsedMilliseconds;
                        byte[] bytes=Encoding.ASCII.GetBytes(nonce+"\0");
                        Marshal.ThrowExceptionForHR(SimConnect_CallCommBusEvent(handle,ReadEvent,(uint)abi[5],(uint)bytes.Length,bytes));
                        Console.WriteLine($"REQUEST {++requests} (12s timeout)");
                    }
                }
                for(int i=0;i<128;i++)
                {
                    int hr=SimConnect_GetNextDispatch(handle,out var ptr,out var size);
                    if(hr==unchecked((int)0x80004005)) break;
                    Marshal.ThrowExceptionForHR(hr);
                    if(ptr==0||size<12||size>buffer.Length||Marshal.ReadInt32(ptr)!=size) throw new InvalidDataException("Packet");
                    Marshal.Copy(ptr,buffer,0,(int)size);
                    int Word(int n)=>n+4<=size?BitConverter.ToInt32(buffer,n):throw new InvalidDataException("Offset");
                    int kind=Word(8);
                    if(kind==3) return 0;
                    if(kind==1) { Console.WriteLine($"SIM EXCEPTION {Word(12)}"); continue; }
                    if(kind!=abi[0]||size<=abi[4]) continue;
                    int eventId=Word(abi[1]);
                    if(eventId==2)
                    {
                        var ping=buffer.AsSpan(abi[4],(int)size-abi[4]);
                        int nul=ping.IndexOf((byte)0);
                        if(nul>=0) ping=ping[..nul];
                        if(ping.SequenceEqual("CHK-PING"u8)) Console.WriteLine($"PING RX {++pings}");
                        else Console.WriteLine("PING invalid payload");
                        continue;
                    }
                    if(eventId!=1) continue;
                    packets++;
                    if(nonce==null) continue;
                    string? frame=frames.Push(Word(abi[2]),Word(abi[3]),buffer.AsSpan(abi[4],(int)size-abi[4]));
                    if(frame==null) continue;
                    var f=frame.Split('|',4);
                    if(f.Length!=4||f[0]!=nonce) continue;
                    if(!int.TryParse(f[1],out int index)||!int.TryParse(f[2],out int count)||
                        count is <1 or >69||index!=next||(next!=0&&total!=count)||f[3].Length>700||assembled.Length+f[3].Length>48000)
                    { Console.WriteLine("REJECT framing"); nonce=null; continue; }
                    total=count; assembled.Append(f[3]); next++;
                    if(next!=total) continue;
                    try
                    {
                        using var json=JsonDocument.Parse(assembled.ToString(),new JsonDocumentOptions{MaxDepth=20});
                        var root=json.RootElement;
                        if(root.GetProperty("v").GetInt32()!=1) throw new InvalidDataException("Version");
                        if(root.TryGetProperty("error",out _)) Console.WriteLine("JS READ FAILED");
                        else
                        {
                            var pages=root.GetProperty("pages");
                            if(pages.GetArrayLength()>128) throw new InvalidDataException("Pages");
                            int items=0,blocks=0,loaded=0,budget=2000;
                            foreach(var page in pages.EnumerateArray())
                            {
                                if(string.IsNullOrEmpty(page.GetProperty("group").GetString())||page.GetProperty("id").GetInt32()<0||
                                    page.GetProperty("title").GetString() is not string title||title.Length>512) throw new InvalidDataException("Page");
                                bool has=page.GetProperty("loaded").GetBoolean();
                                if(has) loaded++;
                                var rows=page.GetProperty("rows");
                                if(!has&&rows.GetArrayLength()!=0) throw new InvalidDataException("Unloaded");
                                Walk(rows,0,ref budget,ref items,ref blocks);
                            }
                            Console.WriteLine($"RX OK visible={root.GetProperty("visible").GetBoolean()} pages={pages.GetArrayLength()} loaded={loaded} checkpoints={items} blocks={blocks} bytes={assembled.Length} parts={total} ms={clock.ElapsedMilliseconds-started}");
                            ok++;
                        }
                    }
                    catch(Exception ex) when(ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or InvalidDataException)
                    { Console.WriteLine($"REJECT snapshot {ex.GetType().Name}"); }
                    nonce=null; assembled.Clear();
                }
                if(nonce!=null&&clock.ElapsedMilliseconds-started>=12000)
                { Console.WriteLine($"TIMEOUT pings={pings} dataPackets={packets} assembledParts={next}"); nonce=null; assembled.Clear(); frames=new BusFrames(); }
                Thread.Sleep(20);
            }
            Console.WriteLine($"DONE requests={requests} valid={ok} pings={pings} dataPackets={packets}"); return 0;
        }
        catch(Exception ex) { Console.WriteLine($"ERROR {ex.GetType().Name} hr=0x{ex.HResult:X8}"); return 1; }
        finally { if(handle!=0) SimConnect_Close(handle); }
    }

    private static void Walk(JsonElement rows,int depth,ref int budget,ref int items,ref int blocks)
    {
        if(depth>5) throw new InvalidDataException("Depth");
        foreach(var row in rows.EnumerateArray())
        {
            if(--budget<0||row.GetProperty("id").GetInt32()<0||row.GetProperty("subject").GetString() is not string subject||subject.Length>512)
                throw new InvalidDataException("Node");
            if(row.TryGetProperty("children",out var child)) { blocks++; Walk(child,depth+1,ref budget,ref items,ref blocks); }
            else
            {
                if(row.GetProperty("expectation").GetString() is not string expectation||expectation.Length>512)
                    throw new InvalidDataException("Expectation");
                if(row.GetProperty("checked").ValueKind is not (JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null))
                    throw new InvalidDataException("Checked");
                items++;
            }
        }
    }
}
