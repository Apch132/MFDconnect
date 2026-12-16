using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Navigation;

/// <summary>
/// Applies Builder navigation results to <see cref="IMfdNavigationService"/>.
/// Keeps Builder free of UI types while Runtime still owns page rendering.
/// </summary>
public static class BuilderNavigationDispatcher
{
    public static bool Dispatch(
        IMfdNavigationService navigation,
        IBuilderRuntimeCatalog catalog,
        IBuilderNavigationService builderNavigation,
        BuilderNavigationResult result)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(builderNavigation);
        ArgumentNullException.ThrowIfNull(result);

        switch (result.Kind)
        {
            case BuilderNavigationResultKind.Unavailable:
            case BuilderNavigationResultKind.Invalid:
                return false;

            case BuilderNavigationResultKind.Stay:
            {
                var invokeId = result.PageActionId;
                if (string.IsNullOrWhiteSpace(invokeId))
                {
                    return false;
                }

                navigation.InvokePageAction(invokeId);
                return true;
            }

            case BuilderNavigationResultKind.Back:
                builderNavigation.Apply(result);
                return navigation.GoBack();

            case BuilderNavigationResultKind.Home:
                builderNavigation.Apply(result);
                navigation.GoHome();
                return true;

            case BuilderNavigationResultKind.NavigateToPage:
            {
                if (string.IsNullOrWhiteSpace(result.PageId)
                    || !catalog.TryGetPage(result.PageId, out var page)
                    || page.RuntimePageKey is not { } key)
                {
                    return false;
                }

                // 016.4A — module hops only from HOME.
                if (!MfdModuleNavigationRules.CanOpenModuleFrom(navigation.CurrentPage)
                    && key != MfdContextualNavigationRules.GlobalHomePage)
                {
                    return false;
                }

                builderNavigation.Apply(result);
                if (!navigation.Navigate(key)) return false;
                // Older profiles may carry both ENV and WX. WX selects the existing WEATHER section.
                if (key == MfdPageKey.Environment && result.FunctionId == MfdNavigationFunctionIds.PageWeather)
                    navigation.InvokePageAction(EnvironmentSystemsActionIds.Weather);
                return true;
            }

            case BuilderNavigationResultKind.NavigateToSubPage:
            {
                // Sub-page surfaces are still rendered by the parent Runtime page;
                // Builder tracks location; InvokePageAction may refine later.
                if (string.IsNullOrWhiteSpace(result.PageId)
                    || !catalog.TryGetPage(result.PageId, out var page)
                    || page.RuntimePageKey is not { } key)
                {
                    return false;
                }

                // 016.4A — opening another module page is HOME-only; same-module sub-pages stay allowed.
                if (navigation.CurrentPage != key
                    && !MfdModuleNavigationRules.CanOpenModuleFrom(navigation.CurrentPage)
                    && key != MfdContextualNavigationRules.GlobalHomePage)
                {
                    return false;
                }

                builderNavigation.Apply(result);
                if (navigation.CurrentPage != key)
                {
                    navigation.Navigate(key);
                }

                var invokeId = result.PageActionId ?? result.FunctionId ?? result.ActionId;
                if (!string.IsNullOrWhiteSpace(invokeId))
                {
                    navigation.InvokePageAction(invokeId);
                }

                return true;
            }

            default:
                return false;
        }
    }
}
