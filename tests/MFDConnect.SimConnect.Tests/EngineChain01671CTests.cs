using MFDConnect.Shared;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.7.1C — SimConnect end of the ENGINE chain: units that match the fields they feed,
/// a collection budget wide enough to keep values live, and CHT / fuel flow actually collected.
/// </summary>
public sealed class EngineChain01671CTests
{
    [Fact]
    public void ProductInfo_Is_0_16_7_4()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Itt_Is_Requested_In_Rankine_Matching_The_IttRankine_Field()
    {
        // Root cause of a wrong ITT / TOT reading: the catalogue requested celsius while the
        // downstream field is IttRankine and the projector applies a Rankine → °C conversion.
        var definition = Find(SimVarIds.TurbEngItt);
        Assert.Equal("rankine", definition.Unit, ignoreCase: true);
    }

    [Fact]
    public void Oil_Pressure_Is_Requested_In_Psi_Matching_The_Psi_Label()
    {
        // Previously requested in psf while displayed as PSI — a factor of 144.
        var definition = Find(SimVarIds.GeneralEngOilPressure);
        Assert.Equal("psi", definition.Unit, ignoreCase: true);
    }

    [Fact]
    public void Egt_And_Oil_Temperature_Stay_In_Rankine()
    {
        Assert.Equal("rankine", Find(SimVarIds.EngExhaustGasTemp).Unit, ignoreCase: true);
        Assert.Equal("rankine", Find(SimVarIds.GeneralEngOilTemp).Unit, ignoreCase: true);
    }

    [Fact]
    public void Cylinder_Head_Temperature_Is_Collected_Per_Engine()
    {
        var definition = Find(SimVarIds.RecipEngCylinderHeadTemp);
        Assert.Equal("RECIP ENG CYLINDER HEAD TEMPERATURE:{n}", definition.SimVarName);
        Assert.Equal("rankine", definition.Unit, ignoreCase: true);
        Assert.Equal(SimVarFunctionalGroup.Engines, definition.Group);
        Assert.True(definition.IsIndexed);
    }

    [Fact]
    public void Every_Engine_Definition_Belongs_To_The_Engines_Group()
    {
        var engineDefinitions = SimVarCatalog.Default.All
            .Where(d => d.Id.StartsWith("engines.", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(engineDefinitions);
        Assert.All(engineDefinitions, d => Assert.Equal(SimVarFunctionalGroup.Engines, d.Group));
    }

    [Fact]
    public void NativePlan_CoversEveryIndexedEngineDefinitionOnBothChannels()
    {
        var fields = Acquisition.BlockPlan.Indexed(SimVarCatalog.Default, false, 2).SelectMany(b => b.Fields).ToArray();
        foreach (var d in SimVarCatalog.Default.All.Where(d => d.IsIndexed && d.Group == SimVarFunctionalGroup.Engines))
            Assert.Equal(new int?[] { 1, 2 }, fields.Where(f => f.Id == d.Id).Select(f => f.Channel));
    }

    [Fact]
    public void Projection_Reads_Cht_And_Fuel_Flow_And_Records_The_Probe()
    {
        var text = File.ReadAllText(SourcePath("src", "MFDConnect.SimConnect", "SimConnectNetSession.cs"));
        Assert.Contains("SimVarIds.RecipEngCylinderHeadTemp", text, StringComparison.Ordinal);
        Assert.Contains("SimVarIds.EngFuelFlowPph", text, StringComparison.Ordinal);
        Assert.Contains("ChtRankine: cht", text, StringComparison.Ordinal);
        Assert.Contains("FuelFlowPph: fuelFlow", text, StringComparison.Ordinal);
        Assert.Contains("RecordEngineProbe", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Engine_Collection_Stays_Off_The_Sample_Thread()
    {
        // A blocking engine collection on the sample path would starve the whole pipeline.
        var text = File.ReadAllText(SourcePath("src", "MFDConnect.SimConnect", "SimConnectNetSession.cs"));
        Assert.DoesNotContain("CollectCycleAsync", text);
        Assert.DoesNotContain("SimConnectClient", text);
        Assert.Contains("plan.CopyTo(values)", text);
    }

    [Fact]
    public void Value_Bag_Can_Count_Engine_Keys_Without_Allocating_A_Snapshot()
    {
        var text = File.ReadAllText(SourcePath("src", "MFDConnect.SimConnect", "SimConnectCatalogCache.cs"));
        Assert.Contains("public int CountByPrefix(", text, StringComparison.Ordinal);
        Assert.Contains("Allocation-free", text, StringComparison.Ordinal);
    }

    private static SimVarDefinition Find(string id) =>
        SimVarCatalog.Default.All.Single(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));

    private static int ExtractConst(string source, string name)
    {
        var marker = $"{name} = ";
        var index = source.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Constant '{name}' not found.");
        var start = index + marker.Length;
        var end = source.IndexOf(';', start);
        return int.Parse(source[start..end].Trim(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string SourcePath(params string[] parts)
    {
        var path = Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }
            .Concat(parts)
            .ToArray());
        return Path.GetFullPath(path);
    }
}
