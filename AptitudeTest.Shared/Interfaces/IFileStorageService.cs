using System.IO;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IFileStorageService
    {
        Task<string> SaveImageAsync(Stream fileStream, string fileName, string contentType);
        Task DeleteImageIfLocalAsync(string? imageUrl);
        Stream? OpenAuthorizedReadStream(string canonicalPath, out string contentType);
    }
}
