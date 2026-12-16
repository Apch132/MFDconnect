using MFDConnect.Shared.Models.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Bounded Core-only counters for the Aircraft State domain bus.
/// Not a Shared DTO — Launcher projects these via <c>IDiagnosticService</c> statuses.
/// </summary>
public readonly record struct AircraftStateDiagnostics(
    long PublishAcceptedCount,
    long PublishSuppressedCount,
    long StateChangedCount,
    long AvailabilityChangedCount,
    long DegradationChangedCount,
    long FanoutDroppedCount,
    long? LastSequence,
    int SubscriberCount,
    AircraftStateAvailability Availability,
    AircraftDegradationLevel Degradation);
