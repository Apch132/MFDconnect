using System.Runtime.InteropServices;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.SimConnect.Acquisition;

internal enum WirePeriod : uint { Never, Once, Visual, Sim, Second }

internal interface ISimConnectTransport : IDisposable
{
    void Open(string name);
    uint Event(uint id, string name);
    void CheckConnection();
    uint Add(uint definition, string variable, string unit, bool text);
    uint Request(uint request, uint definition, WirePeriod period);
    uint Nearby(uint request, uint definition, uint radius, uint type) => throw new NotSupportedException();
    uint FacilityDefinition(uint definition,string field) => throw new NotSupportedException();
    uint FacilityList(uint type,uint request) => throw new NotSupportedException();
    uint AirportDetail(uint definition,uint request,string ident,string region) => throw new NotSupportedException();
    uint FacilityDetail(uint definition,uint request,string ident,string region,byte type) => throw new NotSupportedException();
    uint MapClientEvent(uint id,string name) => throw new NotSupportedException();
    uint Transmit(uint id,uint data) => throw new NotSupportedException();
    uint Clear(uint definition);
    int Next(byte[] buffer);
}

// Construct, use and close on the pump thread. No pointers leave this class.
internal sealed class NativeTransport : ISimConnectTransport
{
    private IntPtr _handle;
    private const string Dll = "SimConnect.dll";
    private static readonly object DllGate=new();
    private static bool _dllConfigured;
    private static IntPtr _explicitDll;
    private bool _facilityExportsLogged;

    // Opt-in only: use the exact SDK library verified by the local probe.
    // Keep the existing default loader when the environment variable is absent.
    private static void ConfigureDll()
    {
        lock (DllGate)
        {
            if (_dllConfigured) return;
            string? path=Environment.GetEnvironmentVariable("MFD_NATIVE_DLL");
            if (!string.IsNullOrWhiteSpace(path))
            {
                if (!Path.IsPathFullyQualified(path) || !File.Exists(path))
                    throw new FileNotFoundException("MFD_NATIVE_DLL must identify an existing absolute x64 SDK library.");
                var handle=NativeLibrary.Load(path);
                try
                {
                    NativeLibrary.SetDllImportResolver(typeof(NativeTransport).Assembly,
                        (name,_,_)=>string.Equals(name,Dll,StringComparison.OrdinalIgnoreCase)?handle:IntPtr.Zero);
                    _explicitDll=handle; // Process lifetime, shared by every native session.
                }
                catch { NativeLibrary.Free(handle); throw; }
            }
            _dllConfigured=true;
        }
    }

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern IntPtr GetModuleHandleW(string name);

    private void TraceFacilityExports()
    {
        if (!NavaidTrace.Enabled || _facilityExportsLogged) return;
        _facilityExportsLogged=true;
        IntPtr module=_explicitDll!=0?_explicitDll:GetModuleHandleW(Dll);
        bool Has(string name)=>module!=0 && NativeLibrary.TryGetExport(module,name,out _);
        NavaidTrace.Write($"native sdkOverride={_explicitDll!=0} moduleFound={module!=0} listEX1={Has("SimConnect_RequestFacilitiesList_EX1")} definition={Has("SimConnect_AddToFacilityDefinition")} detailEX1={Has("SimConnect_RequestFacilityData_EX1")}");
    }

    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_Open(out IntPtr handle, string name, IntPtr window,
        uint message, IntPtr signal, uint config);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_Close(IntPtr handle);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_RequestSystemState(IntPtr handle, uint id, string state);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_SubscribeToSystemEvent(IntPtr handle, uint id, string name);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_AddToDataDefinition(IntPtr handle, uint definition,
        string name, string? units, uint type, float epsilon, uint id);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_RequestDataOnSimObject(IntPtr handle, uint request,
        uint definition, uint obj, uint period, uint flags, uint origin, uint interval, uint limit);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_RequestDataOnSimObjectType(IntPtr handle, uint request, uint definition, uint radius, uint type);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_AddToFacilityDefinition(IntPtr handle,uint definition,string field);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_RequestFacilitiesList_EX1(IntPtr handle,uint type,uint request);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_RequestFacilityData(IntPtr handle,uint definition,uint request,string ident,string region);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_RequestFacilityData_EX1(IntPtr handle,uint definition,uint request,string ident,string region,byte type);
    [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_MapClientEventToSimEvent(IntPtr handle,uint id,string name);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_TransmitClientEvent(IntPtr handle,uint obj,uint id,uint data,uint group,uint flags);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_ClearDataDefinition(IntPtr handle, uint definition);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_GetLastSentPacketID(IntPtr handle, out uint packet);
    [DllImport(Dll, ExactSpelling = true)]
    private static extern int SimConnect_GetNextDispatch(IntPtr handle, out IntPtr data, out uint size);

    public void Open(string name)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("MSFS SimConnect requires Windows x64.");
        ConfigureDll();
        Marshal.ThrowExceptionForHR(SimConnect_Open(out _handle, name, 0, 0, 0, 0));
        if (_handle == 0) throw new IOException("Empty SimConnect handle.");
    }

    private uint Sent(int hr)
    {
        Marshal.ThrowExceptionForHR(hr);
        Marshal.ThrowExceptionForHR(SimConnect_GetLastSentPacketID(_handle, out var packet));
        return packet;
    }

    public void CheckConnection() =>
        Marshal.ThrowExceptionForHR(SimConnect_RequestSystemState(_handle, 1, "Sim"));
    public uint Event(uint id, string name) => Sent(SimConnect_SubscribeToSystemEvent(_handle, id, name));
    public uint Add(uint definition, string variable, string unit, bool text) =>
        Sent(SimConnect_AddToDataDefinition(_handle, definition, variable, text ? null : unit,
            text ? 9u : 4u, 0, uint.MaxValue)); // STRING256 / FLOAT64
    public uint Request(uint request, uint definition, WirePeriod period) =>
        Sent(SimConnect_RequestDataOnSimObject(_handle, request, definition, 0, (uint)period, 0, 0, 0, 0));
    public uint Nearby(uint request, uint definition, uint radius, uint type) =>
        Sent(SimConnect_RequestDataOnSimObjectType(_handle, request, definition, radius, type));
    public uint FacilityDefinition(uint definition,string field)
    {
        TraceFacilityExports();
        return Sent(SimConnect_AddToFacilityDefinition(_handle,definition,field));
    }
    public uint FacilityList(uint type,uint request) =>
        Sent(SimConnect_RequestFacilitiesList_EX1(_handle,type,request));
    public uint AirportDetail(uint definition,uint request,string ident,string region) =>
        Sent(SimConnect_RequestFacilityData(_handle,definition,request,ident,region));
    public uint FacilityDetail(uint definition,uint request,string ident,string region,byte type) =>
        Sent(SimConnect_RequestFacilityData_EX1(_handle,definition,request,ident,region,type));
    public uint MapClientEvent(uint id,string name)=>Sent(SimConnect_MapClientEventToSimEvent(_handle,id,name));
    // HIGHEST priority (1), GROUPID_IS_PRIORITY (0x10), user aircraft (0).
    public uint Transmit(uint id,uint data)=>Sent(SimConnect_TransmitClientEvent(_handle,0,id,data,1,0x10));
    public uint Clear(uint definition) => Sent(SimConnect_ClearDataDefinition(_handle, definition));

    public int Next(byte[] buffer)
    {
        int hr = SimConnect_GetNextDispatch(_handle, out var pointer, out var size);
        if (hr == unchecked((int)0x80004005)) return 0; // empty queue, also monitored for silence
        Marshal.ThrowExceptionForHR(hr);
        if (pointer == 0 || size < 12 || size > buffer.Length || Marshal.ReadInt32(pointer) != size)
            throw new InvalidDataException($"Invalid dispatch size {size}");
        Marshal.Copy(pointer, buffer, 0, (int)size);
        return (int)size;
    }

    public void Dispose()
    {
        var handle = Interlocked.Exchange(ref _handle, 0);
        if (handle != 0) Marshal.ThrowExceptionForHR(SimConnect_Close(handle));
    }
}
