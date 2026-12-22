using System.Security.Cryptography;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.Integrations.Updates;

public sealed class Sha256Verifier : IIntegrityVerifier
{
    public async Task<IntegrityResult> VerifyAsync(string filePath, string expectedSha256, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256) || expectedSha256.Length != 64)
            return new(false, "", "SHA-256 digest is unavailable.");
        if (!File.Exists(filePath))
            return new(false, "", "Downloaded file is missing.");

        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        var ok = hash.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase);
        return new(ok, hash, ok ? "SHA-256 matches the published digest." : "SHA-256 does not match the published digest.");
    }
}
