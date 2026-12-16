namespace MFDConnect.Shared.Models.Session;

/// <summary>Outcome of a Start attempt.</summary>
public sealed record SessionStartResult(
    bool Succeeded,
    SessionState State,
    string Message,
    SessionSnapshot? Session,
    SessionStartValidationResult? Validation = null)
{
    public static SessionStartResult Rejected(string message, SessionState state, SessionStartValidationResult? validation = null) =>
        new(false, state, message, Session: null, validation);

    public static SessionStartResult Ok(SessionSnapshot session, string message) =>
        new(true, session.State, message, session);

    public static SessionStartResult Fault(SessionSnapshot? session, string message, SessionState state) =>
        new(false, state, message, session);
}

/// <summary>Outcome of a Stop attempt.</summary>
public sealed record SessionStopResult(
    bool Succeeded,
    SessionState State,
    string Message,
    SessionSnapshot? Session)
{
    public static SessionStopResult Ok(SessionState state, string message, SessionSnapshot? session = null) =>
        new(true, state, message, session);
}
