using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.UI.Xaml;

namespace MFDConnect.UI.Navigation;

/// <summary>
/// Creates MFD pages bound to a specific <see cref="IMfdNavigationService"/> instance
/// (per-window routing without cross-talk).
/// </summary>
public interface IMfdPageFactory
{
    FrameworkElement Create(MfdPageKey key, IMfdNavigationService navigation);
}
