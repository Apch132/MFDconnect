namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Domain action exposed by a page. Binding to physical OSB buttons is owned by
/// the navigation / hardware binding layer — never by the page itself.
/// </summary>
public sealed record MfdPageAction(
    string ActionId,
    string Label,
    MfdPageActionKind Kind,
    string? FunctionId = null,
    MfdPageKey? TargetPage = null,
    bool IsEnabled = true,
    bool RequiresConfirmation = false)
{
    public void EnsureHardwareFree()
    {
        if (ActionId.Contains("hid", StringComparison.OrdinalIgnoreCase)
            || ActionId.Contains("carrierace", StringComparison.OrdinalIgnoreCase)
            || ActionId.Contains("button.", StringComparison.OrdinalIgnoreCase)
            || Label.Contains("Top1", StringComparison.OrdinalIgnoreCase)
            || Label.Contains("Left1", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Page action '{ActionId}' must not encode physical HID / OSB button numbers.");
        }
    }
}
