namespace MFDConnect.Shared.Contracts;

public enum EfbAction { Inspect, Install, Update, Uninstall }
public enum CommunityChoice { Store, Steam, Custom }
public sealed record CommunitySelection(CommunityChoice Choice=CommunityChoice.Store,string Custom="")
{
    public string Folder => Choice switch
    {
        CommunityChoice.Store => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages","Microsoft.Limitless_8wekyb3d8bbwe","LocalCache","Packages","Community2024"),
        CommunityChoice.Steam => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft Flight Simulator 2024","Packages","Community2024"),
        _ => Custom
    };
}

public sealed record EfbInspection(string State, string? Installed=null, string? Bundled=null,
    bool Install=false,bool Update=false,bool Uninstall=false);

public interface IEfbInstaller
{
    CommunitySelection Read();
    EfbInspection Execute(CommunitySelection selection,EfbAction action);
}
