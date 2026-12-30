using System.Collections.Generic;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IMediaUrlService
    {
        string SignUrl(string? rawOrSignedUrl);
        List<string> SignUrls(IEnumerable<string>? rawOrSignedUrls);
        string? NormalizeAndValidateForWrite(string? inputUrl, string targetScopeTenantId);
        List<string> NormalizeAndValidateForWrite(IEnumerable<string>? inputUrls, string targetScopeTenantId);
        bool TryVerifySignedRequest(string? path, long exp, string? sig, out string canonicalPath);
    }
}
