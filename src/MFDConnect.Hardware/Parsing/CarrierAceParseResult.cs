using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Parsing;

/// <summary>Result of <see cref="CarrierAceParser.Parse"/>.</summary>
public readonly struct CarrierAceParseResult
{
    private CarrierAceParseResult(CarrierAceParseStatus status, CarrierAceState? state)
    {
        Status = status;
        State = state;
    }

    public CarrierAceParseStatus Status { get; }

    public CarrierAceState? State { get; }

    public bool IsSuccess => Status == CarrierAceParseStatus.Success;

    public static CarrierAceParseResult Success(CarrierAceState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new CarrierAceParseResult(CarrierAceParseStatus.Success, state);
    }

    public static CarrierAceParseResult Ignored() =>
        new(CarrierAceParseStatus.Ignored, state: null);

    public static CarrierAceParseResult Rejected() =>
        new(CarrierAceParseStatus.Rejected, state: null);
}
