using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Shared;

namespace MFDConnect.UI.ViewModels.Launcher;

public partial class AboutPageViewModel : ObservableObject
{
    public string PageTitle { get; } = "About";

    public string ProductName { get; } = ProductInfo.Name;

    public string ProductVersion { get; } = ProductInfo.Version;

    public string Copyright { get; } = ProductInfo.Copyright;

    public string FrameworkLabel { get; } = ProductInfo.FrameworkLabel;

    public string GitHubUrl { get; } = ProductInfo.GitHubUrl;

    public string RoleLabel { get; } = "Desktop configurator · control centre";
}
