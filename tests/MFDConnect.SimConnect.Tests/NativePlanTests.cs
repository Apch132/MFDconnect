using MFDConnect.SimConnect.Acquisition;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect.Tests;

public sealed class NativePlanTests
{
    internal static readonly Reception T = new(1, 0, DateTimeOffset.UnixEpoch);
    internal static NativeAcquisition Plan() => new(SimVarCatalog.Default, SimVarIndexLimits.Default, TimeProvider.System);

    [Fact]
    public void Manifest_CoversEveryScheduledAircraftDefinitionOnce()
    {
        var catalog = SimVarCatalog.Default;
        var blocks = BlockPlan.Initial(catalog).Concat(BlockPlan.Indexed(catalog, false, 2))
            .Concat(BlockPlan.Indexed(catalog, true, 3)).ToArray();
        var fields = blocks.SelectMany(b => b.Fields).ToArray();
        Assert.Equal(fields.Length, fields.DistinctBy(f => f.Key).Count());
        Assert.Equal(19, blocks.Count(b => b.Period == WirePeriod.Once));
        Assert.Contains(fields, f => f.Id == SimVarIds.PayloadStationCount);
        Assert.Contains(fields, f => f.Id == SimVarIds.RotorRpmPct);
        foreach (var d in catalog.All)
        {
            if (d.Cadence == SimVarCollectionCadence.OnDemand || d.Group == SimVarFunctionalGroup.BalloonSpecialAircraft)
                Assert.DoesNotContain(fields, f => f.Id == d.Id);
            else Assert.Contains(fields, f => f.Id == d.Id);
        }
    }

    [Fact]
    public void Responses_ExpandChannels_WithoutBlockingMotionOrReplayingDiscovery()
    {
        var plan = Plan();
        var api = new Link();
        api.Start(plan);
        var once = api.Calls.Where(c => c.Period == WirePeriod.Once).ToArray();
        Assert.Equal(19, once.Length);
        foreach (var c in once) plan.Receive(c.Packet(2), T);
        api.Flush(plan);
        Assert.Equal(19, plan.DiscoveryCompleted);
        Assert.Equal(19, api.Calls.Count(c => c.Period == WirePeriod.Once));
        Assert.Contains(api.Calls, c => c.Fields.Contains("GENERAL ENG RPM:2"));
        Assert.Contains(api.Calls, c => c.Fields.Contains("PAYLOAD STATION WEIGHT:2"));
        Assert.DoesNotContain(api.Calls, c => c.Fields.Contains("GENERAL ENG RPM:3"));
        Assert.Contains(api.Calls, c => c.Fields.Contains("COM ACTIVE FREQUENCY:1"));
    }

    [Fact]
    public void BrokenGroupSplits_HealthyRoutesStayLive_OldPacketsRejected()
    {
        var plan = Plan();
        var api = new Link();
        api.Start(plan);
        var motion = api.Calls.First();
        var bad = api.Calls.First(c => c.Fields.Contains("FUEL TOTAL QUANTITY"));
        plan.Fault(7, bad.Send, 2, T);
        api.Flush(plan);
        Assert.Equal(2, api.Calls.Count(c => c.Fields.Contains("FUEL TOTAL QUANTITY")));
        plan.Receive(bad.Packet(1), T);
        plan.Receive(motion.Packet(2).AsSpan(0, 40), T);
        var corrupt = motion.Packet(3);
        BitConverter.GetBytes(0).CopyTo(corrupt,20);
        plan.Receive(corrupt,T);
        Assert.Equal(3, plan.RejectedPackets);
        plan.Receive(motion.Packet(4), T);
        Assert.Equal(1, plan.Rt.Count);
        plan.Reset(api, T with { Generation = 2 });
        plan.Receive(motion.Packet(5), T);
        Assert.Equal(0, plan.Rt.Count);
    }

    [Fact]
    public void SilentDiscoveryTerminatesEvenWhenNothingResponds()
    {
        var link = new Link();
        var plan = Plan();
        link.Start(plan);
        for (int i = 1; i <= 45; i++)
            plan.Tick(link, T with { Tick = TimeProvider.System.TimestampFrequency * i / 10 });
        Assert.Equal(19, plan.DiscoveryCompleted);
    }

    internal sealed record Call(uint Request, uint Definition, WirePeriod Period, uint Send, List<string> Fields, int Size)
    {
        public byte[] Packet(double value)
        {
            var data = new byte[40 + Size];
            Buffer.BlockCopy(new uint[] { (uint)data.Length, 0, 8, Request, 1, Definition, 0, 0, 1, (uint)Fields.Count },
                0, data, 0, 40);
            for (int i = 40; i < data.Length; i += 8) BitConverter.TryWriteBytes(data.AsSpan(i), value);
            return data;
        }
    }

    internal sealed class Link : ISimConnectTransport
    {
        internal readonly List<Call> Calls = [];
        private uint _send;
        private readonly Dictionary<uint,List<string>> _fields = [];
        private readonly Dictionary<uint,int> _size = [];
        public void Start(NativeAcquisition p) { p.Reset(this, T); Flush(p); }
        public void Flush(NativeAcquisition p) { for (int i = 0; i < 32; i++) p.Tick(this,T); }
        public void Open(string name) { }
        public void CheckConnection() { }
        public uint Event(uint id, string name) => ++_send;
        public uint Add(uint definition, string variable, string unit, bool text)
        {
            if (!_fields.ContainsKey(definition)) _fields[definition] = [];
            _fields[definition].Add(variable);
            _size[definition] = _size.GetValueOrDefault(definition) + (text ? 256 : 8);
            return ++_send;
        }
        public uint Request(uint request, uint definition, WirePeriod period)
        {
            if (period != WirePeriod.Never)
                Calls.Add(new(request, definition, period, _send + 1, _fields[definition], _size[definition]));
            return ++_send;
        }
        public uint Clear(uint definition) => ++_send;
        public int Next(byte[] buffer) => 0;
        public void Dispose() { }
    }
}
