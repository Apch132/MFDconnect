using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Navigation;

/// <summary>
/// Applies hardware-free navigation intents to <see cref="IMfdNavigationService"/>.
/// </summary>
public static class MfdContextualNavigationDispatcher
{
    public static bool Dispatch(IMfdNavigationService navigation, MfdNavigationIntent intent)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(intent);

        return intent.Kind switch
        {
            MfdNavigationIntentKind.GoHome => DispatchHome(navigation),
            MfdNavigationIntentKind.GoBack => navigation.GoBack(),
            MfdNavigationIntentKind.NavigatePage when intent.Page is { } page =>
                DispatchNavigatePage(navigation, page),
            MfdNavigationIntentKind.InvokePageAction when intent.ActionId is { } actionId =>
                navigation.InvokePageAction(actionId),
            _ => false,
        };
    }

    private static bool DispatchHome(IMfdNavigationService navigation)
    {
        navigation.GoHome();
        return navigation.CurrentPage == MfdContextualNavigationRules.GlobalHomePage;
    }

    private static bool DispatchNavigatePage(IMfdNavigationService navigation, MfdPageKey page)
    {
        if (page == MfdContextualNavigationRules.GlobalHomePage)
        {
            return DispatchHome(navigation);
        }

        // 016.4A — residual catalog path must not open modules off HOME.
        if (!MfdModuleNavigationRules.CanOpenModuleFrom(navigation.CurrentPage))
        {
            return false;
        }

        return navigation.Navigate(page);
    }
}
