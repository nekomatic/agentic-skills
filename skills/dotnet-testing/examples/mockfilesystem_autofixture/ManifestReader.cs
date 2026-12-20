// MIT License - Original .NET 8 IFileSystem abstraction skeleton
using System.IO.Abstractions;

namespace Contoso.Testing.Files;

internal sealed class ManifestReader(IFileSystem fileSystem)
{
    public async Task<string?> ReadVersionAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!fileSystem.File.Exists(path))
        {
            return null;
        }

        var content = await fileSystem.File.ReadAllTextAsync(path, cancellationToken);
        return content.Trim();
    }
}
