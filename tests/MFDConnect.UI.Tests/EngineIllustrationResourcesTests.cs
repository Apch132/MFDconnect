using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class EngineIllustrationResourcesTests
{
    [Fact]
    public void All_Eighteen_Engine_Illustrations_Are_Embedded_Jpegs()
    {
        const string prefix = "MFDConnect.Engine.";
        var assembly = typeof(EnginePageViewModel).Assembly;
        var expected = Enumerable.Range(0, 8).Select(i => $"jet{i}")
            .Concat(Enumerable.Range(0, 8).Select(i => $"prop{i}"))
            .Concat(new[] { "piston", "heli" })
            .Select(name => $"{prefix}{name}.jpg")
            .OrderBy(name => name, StringComparer.Ordinal).ToArray();

        var actual = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, actual);

        foreach (var name in expected)
        {
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Missing ENGINE illustration: {name}");
            Assert.True(stream.Length > 4, name);
            Assert.Equal(0xFF, stream.ReadByte());
            Assert.Equal(0xD8, stream.ReadByte());
            Assert.Equal(0xFF, stream.ReadByte());
            stream.Seek(-2, SeekOrigin.End);
            Assert.Equal(0xFF, stream.ReadByte());
            Assert.Equal(0xD9, stream.ReadByte());
        }
    }
}
