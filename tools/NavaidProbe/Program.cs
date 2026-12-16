using System.Diagnostics;
using System.Runtime.InteropServices;
using NavaidProbe;

if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture!=Architecture.X64 ||
    (args.Length is <3 or >4) || (args.Length==4 && args[3]!="--extended") || !int.TryParse(args[2],out int seconds) || seconds is <10 or >300)
{
    Console.Error.WriteLine("Windows x64: NavaidProbe layout.txt absolute-SimConnect.dll seconds(10..300) [--extended]");
    return 2;
}

bool extended=args.Length==4;
nint handle=0;
try
{
    var abi=Abi.Parse(File.ReadAllText(args[0]).Trim());
    if (!Path.IsPathFullyQualified(args[1])) return 2;
    var native=NativeLibrary.Load(args[1]);
    NativeLibrary.SetDllImportResolver(typeof(Api).Assembly,(name,_,_)=>name=="SimConnect.dll"?native:0);
    foreach (var name in new[]{"RequestFacilitiesList_EX1","AddToFacilityDefinition","RequestFacilityData_EX1",
        "RequestFacilityData","SubscribeToFacilities_EX1","RequestAllFacilities"})
    {
        bool ok=NativeLibrary.TryGetExport(native,"SimConnect_"+name,out _);
        Console.WriteLine($"{name}={ok}");
        if (!ok && name is "RequestFacilitiesList_EX1" or "AddToFacilityDefinition" or "RequestFacilityData_EX1") return 2;
    }
    void Check(int hr)=>Marshal.ThrowExceptionForHR(hr);
    Check(Api.SimConnect_Open(out handle,"MFDConnect local NAVAID probe",0,0,0,0));
    if (handle==0) return 2;
    void Define(char type,params string[] fields)
    {
        foreach (var field in fields) Check(Api.SimConnect_AddToFacilityDefinition(handle,type,field));
    }
    if (extended)
        Define('V',"OPEN VOR","VOR_LATITUDE","VOR_LONGITUDE","FREQUENCY","TYPE","IS_NAV",
            "IS_DME","IS_TACAN","TACAN_LATITUDE","TACAN_LONGITUDE","CLOSE VOR");
    else
        Define('V',"OPEN VOR","VOR_LATITUDE","VOR_LONGITUDE","FREQUENCY","TYPE","IS_NAV","CLOSE VOR");
    Define('N',"OPEN NDB","LATITUDE","LONGITUDE","FREQUENCY","CLOSE NDB");
    var scan=new Scan(abi,extended);
    using var process=Process.GetCurrentProcess();
    var cpu=process.TotalProcessorTime;
    var watch=Stopwatch.StartNew();
    var ids=scan.Start(1,0);
    Check(Api.SimConnect_RequestFacilitiesList_EX1(handle,3,ids.Vor));
    Check(Api.SimConnect_RequestFacilitiesList_EX1(handle,2,ids.Ndb));
    int requests=2;
    long bytes=0;
    byte[] buffer=new byte[65536];
    bool cancel=false;
    Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;Volatile.Write(ref cancel,true);};
    while (!Volatile.Read(ref cancel) && watch.Elapsed.TotalSeconds<seconds && !scan.Done)
    {
        for (int i=0;i<64;i++)
        {
            int hr=Api.SimConnect_GetNextDispatch(handle,out var ptr,out uint size);
            if (hr==unchecked((int)0x80004005)) break;
            Check(hr);
            if (ptr==0 || size<12 || size>buffer.Length || Marshal.ReadInt32(ptr)!=size)
                throw new InvalidDataException($"Dispatch size {size}");
            int kind=Marshal.ReadInt32(ptr,8);
            if (kind==1 && size>=24)
                throw new IOException($"SimConnect exception={Marshal.ReadInt32(ptr,12)} send={Marshal.ReadInt32(ptr,16)} index={Marshal.ReadInt32(ptr,20)}");
            if (kind is 1 or 3) throw new IOException("SimConnect exception or quit");
            if (kind!=abi.Vor && kind!=abi.Ndb && kind!=abi.Data && kind!=abi.End) continue;
            Marshal.Copy(ptr,buffer,0,(int)size);
            bytes+=size;
            scan.Receive(buffer.AsSpan(0,(int)size),1,watch.ElapsedMilliseconds);
        }
        if (scan.Tick(watch.ElapsedMilliseconds) is { } work)
        {
            var k=work.Key;
            Check(Api.SimConnect_RequestFacilityData_EX1(handle,k.Kind,work.Id,k.Ident,k.Region,(byte)k.Kind));
            requests++;
        }
        Thread.Sleep(5);
    }
    watch.Stop();
    double t=Math.Max(.001,watch.Elapsed.TotalSeconds);
    Console.WriteLine($"status={(scan.Done?scan.Status:"INCOMPLETE")} seconds={t:F2} requests={requests} req/s={requests/t:F2} rxBytes/s={bytes/t:F1} cpuMs={(process.TotalProcessorTime-cpu).TotalMilliseconds:F1} peakBytes={process.PeakWorkingSet64}");
    Console.WriteLine($"details={scan.Details} invalid={scan.Invalid} excluded={scan.Excluded} duplicate={scan.Duplicates} timeout={scan.Timeouts} late={scan.Late} maxListMs={scan.MaxListDelay} maxDetailMs={scan.MaxDelay}");
    foreach (char type in "VN")
    {
        var rows=scan.Cache.Values.Where(s=>s.Key.Kind==type).ToArray();
        int candidates=rows.Count(s=>s.Matching!=null);
        Console.WriteLine($"{type} stations={rows.Length} listZero={rows.Count(s=>s.ListRaw==0)} candidateHz={candidates} unknown={rows.Length-candidates}");
        if (extended && type=='V')
        {
            foreach (var group in rows.GroupBy(s=>s.Classification??"UNKNOWN").OrderBy(g=>g.Key))
            {
                Console.WriteLine($"CLASS {group.Key} stations={group.Count()} candidateHz={group.Count(s=>s.Matching!=null)} channelUnknown={group.Count(s=>s.HasTacan)}");
                foreach (var station in group.Take(6))
                    Console.WriteLine($"LOCAL {group.Key} {station.Key.Ident}/{station.Key.Region} list={station.ListRaw} detail={station.DetailRaw?.ToString()??"?"} hypothesis={station.Matching??"?"} channel={(station.HasTacan?"N/A":"-")}");
            }
        }
        else
            foreach (var s in rows.OrderByDescending(s=>s.Matching!=null).Take(6))
                Console.WriteLine($"LOCAL {type} {s.Key.Ident}/{s.Key.Region} list={s.ListRaw} detail={s.DetailRaw?.ToString()??"?"} hypothesis={s.Matching??"?"}");
    }
    return scan.Status is "CANDIDATES" or "EMPTY" ? 0 : 1;
}
catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 2; }
finally { if (handle!=0) Api.SimConnect_Close(handle); }

internal static class Api
{
    private const string Dll="SimConnect.dll";
    [DllImport(Dll,ExactSpelling=true)] internal static extern int SimConnect_Open(out nint h,string name,nint hwnd,uint msg,nint signal,uint config);
    [DllImport(Dll,ExactSpelling=true)] internal static extern int SimConnect_Close(nint h);
    [DllImport(Dll,ExactSpelling=true)] internal static extern int SimConnect_GetNextDispatch(nint h,out nint data,out uint size);
    [DllImport(Dll,ExactSpelling=true)] internal static extern int SimConnect_RequestFacilitiesList_EX1(nint h,uint type,uint id);
    [DllImport(Dll,ExactSpelling=true)] internal static extern int SimConnect_AddToFacilityDefinition(nint h,uint def,string field);
    [DllImport(Dll,ExactSpelling=true)] internal static extern int SimConnect_RequestFacilityData_EX1(nint h,uint def,uint id,string ident,string region,byte type);
}
