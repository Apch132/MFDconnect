using System.Reflection;
using System.Runtime.InteropServices;
using SimConnect.NET;

namespace MFDConnect.SimConnect.Tests;

// Characterization of the pinned 0.2.1 baseline. Replace with a positive transport
// contract when migrating. No native handle or simulator is needed.
public sealed class WrapperFactoryTests
{
    [StructLayout(LayoutKind.Sequential)]
    public struct PublicAltitude
    {
        [SimConnect("PLANE ALTITUDE", "feet", SimConnectDataType.FloatDouble)]
        public double Altitude;
    }

    [Theory]
    [InlineData("Reader")]
    [InlineData("Writer")]
    public void TypedFactories_ExposeVisibilityFailure(string kind)
    {
        var wrapper = typeof(SimConnectClient).Assembly;
        var build = wrapper.GetType($"SimConnect.NET.SimVar.Internal.SimVarField{kind}Factory", true)!
            .GetMethod("Build", BindingFlags.Public | BindingFlags.Static)!;
        object? Build(Type t) => build.MakeGenericMethod(t).Invoke(null, [null]);
        Assert.NotNull(Build(typeof(PublicAltitude)));
        foreach (var t in new[] { typeof(HudRealtimeBlock), typeof(HudFastBlock),
                     typeof(HudEnvironmentBlock), typeof(HudRealtimeMinimalBlock) })
        {
            var error = Assert.Throws<TargetInvocationException>(() => Build(t));
            Assert.IsType<Microsoft.CSharp.RuntimeBinder.RuntimeBinderException>(error.GetBaseException());
            Assert.Contains("OffsetBytes", error.GetBaseException().Message);
        }
    }
}
