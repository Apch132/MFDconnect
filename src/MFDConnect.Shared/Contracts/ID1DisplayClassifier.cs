using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Shared.Contracts;

/// <summary>Pure D1 classification from observable display signals (no Windows API).</summary>
public interface ID1DisplayClassifier
{
    D1ClassificationResult Classify(DisplayInfo display);
}

/// <summary>Typed classification outcome with diagnostic reasons.</summary>
public sealed record D1ClassificationResult(
    D1Classification Classification,
    string Reason,
    IReadOnlyList<string> Signals,
    bool IsMfdCandidate);
