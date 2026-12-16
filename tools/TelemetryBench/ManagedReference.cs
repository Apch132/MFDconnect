using Bench;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;

// SDK supplied by the operator. Bind only the official managed API, without a
// redistributable dependency or any fallback to the third-party wrapper.
internal static class ManagedReference
{
    private enum Request : uint { }
    private enum Definition : uint { }

    internal static void Compare(ProbeRun run)
    {
        var path = Environment.GetEnvironmentVariable("MFD_MANAGED_DLL");
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            throw new FileNotFoundException("Set MFD_MANAGED_DLL to Microsoft.FlightSimulator.SimConnect.dll from the x64 SDK.");
        var api = Assembly.LoadFrom(Path.GetFullPath(path));
        const string ns = "Microsoft.FlightSimulator.SimConnect.";
        var type = api.GetType(ns + "SimConnect", true)!;
        var dataType = Enum.Parse(api.GetType(ns + "SIMCONNECT_DATATYPE", true)!, "FLOAT64");
        var flags = Enum.Parse(api.GetType(ns + "SIMCONNECT_DATA_REQUEST_FLAG", true)!, "DEFAULT");
        var periodType = api.GetType(ns + "SIMCONNECT_PERIOD", true)!;
        using var signal = new AutoResetEvent(false);
        using var client = (IDisposable)Activator.CreateInstance(type, "MFDConnect managed P0",
            IntPtr.Zero, 0u, signal, 0u)!;
        var routes = run.Blocks.ToDictionary(b => b.Id);
        Hook(client, "OnRecvException", e => run.Reject("managed",
            $"exception={Number(e,"dwException")} sendId={Number(e,"dwSendID")} index={Number(e,"dwIndex")}"));
        Hook(client, "OnRecvQuit", _ => run.Reject("managed", "QUIT"));
        Hook(client, "OnRecvSimobjectData", e =>
        {
            var id = Number(e, "dwRequestID");
            if (!routes.TryGetValue(id, out var b) || Number(e, "dwDefineID") != id ||
                Number(e, "dwDefineCount") != b.Fields.Length || Member(e, "dwData") is not object[] { Length: > 0 } data ||
                data[0].GetType() != b.Payload)
            {
                run.Reject("managed", $"unexpected route or shape {id}");
                return;
            }
            var pinned = GCHandle.Alloc(data[0], GCHandleType.Pinned);
            try
            {
                var values = new double[b.Fields.Length];
                Marshal.Copy(pinned.AddrOfPinnedObject(), values, 0, values.Length);
                run.Receive(b, values, Number(e, "dwObjectID"));
            }
            finally { pinned.Free(); }
        });
        run.RecordModules();
        var register = type.GetMethods().Single(m => m.Name == "RegisterDataDefineStruct" && m.IsGenericMethodDefinition);
        var receive = type.GetMethod("ReceiveMessage", Type.EmptyTypes)!.CreateDelegate<Action>(client);
        var add = type.GetMethod("AddToDataDefinition")!;
        var request = type.GetMethod("RequestDataOnSimObject")!;
        var lastSent = type.GetMethod("GetLastSentPacketID");
        void Sent(Block b, string operation)
        {
            if (lastSent?.GetParameters().Length != 1) { run.Log(b.Name, operation, "sendId unavailable"); return; }
            object[] output = [0u];
            lastSent.Invoke(client, output);
            run.Log(b.Name, operation, $"sendId={output[0]}");
        }
        run.Start();
        foreach (var b in run.Blocks)
        {
            foreach (var field in b.Fields)
            {
                add.Invoke(client, [(Definition)b.Id, field.Name, field.Unit, dataType, 0f, uint.MaxValue]);
                Sent(b, "add " + field.Name);
            }
            var typed = register.MakeGenericMethod(b.Payload);
            object definition = typed.GetParameters()[0].ParameterType == typeof(uint) ? (object)b.Id : (Definition)b.Id;
            typed.Invoke(client, [definition]);
            request.Invoke(client, [(Request)b.Id, (Definition)b.Id, 0u,
                Enum.Parse(periodType, b.Slow ? "SECOND" : "VISUAL_FRAME"), flags, 0u, 0u, 0u]);
            Sent(b, "request");
        }
        while (run.Running)
            if (signal.WaitOne(20)) receive();
    }

    private static object Member(object value, string key) =>
        value.GetType().GetField(key)?.GetValue(value) ?? value.GetType().GetProperty(key)?.GetValue(value)
        ?? throw new MissingMemberException(value.GetType().FullName, key);
    private static uint Number(object value, string key) => Convert.ToUInt32(Member(value, key));

    private static void Hook(object target, string name, Action<object> handler)
    {
        var evt = target.GetType().GetEvent(name) ?? throw new MissingMemberException(name);
        var delegateType = evt.EventHandlerType!;
        var parameters = delegateType.GetMethod("Invoke")!.GetParameters()
            .Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
        var body = Expression.Invoke(Expression.Constant(handler), Expression.Convert(parameters[1], typeof(object)));
        evt.AddEventHandler(target, Expression.Lambda(delegateType, body, parameters).Compile());
    }
}
