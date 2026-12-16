using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Builds a side-effect-free <see cref="SessionPlan"/> from configuration + start validation.
/// </summary>
public interface ISessionPlanner
{
    SessionPlan BuildPlan(Models.Configuration.LauncherConfiguration configuration, SessionStartValidationResult validation);
}
