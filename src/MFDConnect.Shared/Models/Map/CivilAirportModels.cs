using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>One physical runway. Coordinates and elevation refer to its center.</summary>
public sealed record CivilRunway(string Ident,double HeadingDegreesTrue,double LengthMeters)
{
    public string PrimaryIdent { get; init; } = Ident.Split('/')[0];
    public string SecondaryIdent { get; init; } = Ident.Contains('/') ? Ident[(Ident.IndexOf('/')+1)..] : "";
    public double Latitude { get; init; } = double.NaN;
    public double Longitude { get; init; } = double.NaN;
    public double ElevationMeters { get; init; } = double.NaN;
    public double WidthMeters { get; init; } = double.NaN;
    public int Surface { get; init; } = -1;
    public double? SlopeDegrees { get; init; }
    // Null means the SDK did not yield a verified threshold. Zero is an explicitly disabled/zero offset.
    public double? PrimaryThresholdMeters { get; init; }
    public double? SecondaryThresholdMeters { get; init; }
    public byte? EdgeLights { get; init; }
    public byte? CenterLights { get; init; }
    public CivilApproachLights? PrimaryApproachLights { get; init; }
    public CivilApproachLights? SecondaryApproachLights { get; init; }
    public CivilVasi? PrimaryLeftVasi { get; init; }
    public CivilVasi? PrimaryRightVasi { get; init; }
    public CivilVasi? SecondaryLeftVasi { get; init; }
    public CivilVasi? SecondaryRightVasi { get; init; }
}

public sealed record CivilApproachLights(int System,int StrobeCount,bool HasEndLights,bool HasReilLights,
    bool HasTouchdownLights,bool OnGround,bool Enabled,double OffsetMeters,double SpacingMeters,double SlopeDegrees);
public sealed record CivilVasi(int Type,double BiasXMeters,double BiasZMeters,double SpacingMeters,double AngleDegrees);
/// <summary>One actual simulator channel; Type is the SDK airport FREQUENCY.TYPE code.</summary>
public sealed record CivilAirportFrequency(int Type,uint Hertz,string? Name = null);

public enum CivilAirportRunwayState { Unknown, Partial, Complete, Unavailable }
public enum CivilAirportTowerState { Unknown, Unavailable, NoTower, Available }

public sealed record CivilAirport(string Ident,string Region,double Latitude,double Longitude,double ElevationFeet)
{
    public string Key=>Ident+"/"+Region;
    public string? Name { get; init; }
    /// <summary>SDK N_RUNWAYS, independent of how many runway records have been validated.</summary>
    public int? RunwayCount { get; init; }
    public ImmutableArray<CivilRunway> Runways { get; init; } = [];
    // Retained for NRST consumers that display a single (longest) runway.
    public CivilRunway? Runway { get; init; }
    public CivilAirportRunwayState RunwayState { get; init; }
    public ImmutableArray<CivilAirportFrequency> Frequencies { get; init; } = [];
    public CivilAirportTowerState TowerState { get; init; }
    // Only a completed frequency inventory can establish the lowest valid tower frequency.
    public uint? TowerHz { get; init; }
    public bool DetailAvailable { get; init; }
}
public sealed record CivilAirportSnapshot(ImmutableArray<CivilAirport> Airports,string Status,DateTimeOffset? ObservedAt);
public readonly record struct CivilAirportDemand(int Epoch,double Latitude,double Longitude);
