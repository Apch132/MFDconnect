using MFDConnect.Shared.Contracts;

namespace MFDConnect.Integrations.Updates;

public sealed class DriveFreeSpaceProbe : IFreeSpaceProbe
{
    public long AvailableBytes(string path)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path));
        if (string.IsNullOrWhiteSpace(root)) return 0;
        return new DriveInfo(root).AvailableFreeSpace;
    }
}
