using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Mutable aggregated sample between generation and snapshot publication.
/// Not exposed outside Core — immutable <see cref="AircraftStateSnapshot"/> is published.
/// </summary>
internal sealed class FakeTelemetryWorkingState
{
    public long GenerationSequence { get; set; }

    public DateTimeOffset ReceivedAtUtc { get; set; }

    public string SessionTitle { get; set; } = "";

    public string AircraftTitle { get; set; } = "";

    public string AtcId { get; set; } = "";

    public double LatitudeDegrees { get; set; }

    public double LongitudeDegrees { get; set; }

    public double AltitudeFeet { get; set; }

    public double HeadingTrueDegrees { get; set; }

    public double IndicatedAirspeedKnots { get; set; }

    public double VerticalSpeedFeetPerMinute { get; set; }

    public AircraftSurfaceState SurfaceState { get; set; } = AircraftSurfaceState.OnGround;

    public int EngineCount { get; set; } = 1;

    public double EnginePowerNormalized { get; set; } = 0.2;

    public string? NextWaypointIdent { get; set; } = "SEA";

    public double DistanceToWaypointNm { get; set; } = 12.5;

    public string GpsMode { get; set; } = "GPS";

    /// <summary>When true, indicated altitude is reported as never received.</summary>
    public bool IndicatedAltitudeNeverReceived { get; set; }

    /// <summary>When true, indicated altitude is Unavailable (temporary gap).</summary>
    public bool IndicatedAltitudeUnavailable { get; set; }

    /// <summary>When true, next waypoint is Unsupported.</summary>
    public bool NavigationUnsupported { get; set; }

    /// <summary>When set, forces position cells to Stale with this receive timestamp.</summary>
    public DateTimeOffset? ForcePositionStaleReceivedAtUtc { get; set; }

    public bool HasSample { get; set; }

    public void ApplyDeterministicMotion(long generationSequence, FakeTelemetryOptions options)
    {
        GenerationSequence = generationSequence;
        SessionTitle = options.SessionTitle;
        AircraftTitle = options.AircraftTitle;
        AtcId = options.AtcId;

        // Progressive taxi then airborne climb — reproducible from sequence only.
        HeadingTrueDegrees = (generationSequence * 3.0) % 360.0;
        LatitudeDegrees = 47.45 + (generationSequence * 0.00001);
        LongitudeDegrees = -122.30 + (generationSequence * 0.00001);

        if (generationSequence <= options.AirborneAfterGeneration)
        {
            SurfaceState = AircraftSurfaceState.OnGround;
            AltitudeFeet = 120.0 + (generationSequence % 5);
            IndicatedAirspeedKnots = 20.0 + generationSequence;
            VerticalSpeedFeetPerMinute = 0.0;
            EnginePowerNormalized = 0.25 + (generationSequence * 0.01);
        }
        else
        {
            SurfaceState = AircraftSurfaceState.Airborne;
            var airborneTicks = generationSequence - options.AirborneAfterGeneration;
            AltitudeFeet = 500.0 + (airborneTicks * 50.0);
            IndicatedAirspeedKnots = 90.0 + (airborneTicks % 40);
            VerticalSpeedFeetPerMinute = 500.0;
            EnginePowerNormalized = 0.65;
        }

        DistanceToWaypointNm = Math.Max(0.5, 12.5 - (generationSequence * 0.01));
        HasSample = true;
    }
}
