// MIT License - Original .NET 8 MockFileSystem + AutoFixture unit test skeleton
using System.IO.Abstractions.TestingHelpers;
using AutoFixture;
using AwesomeAssertions;
using Xunit;

namespace Contoso.Testing.Files;

public sealed class ManifestReaderTests
{
    [Fact]
    public async Task ReadVersionAsync_Returns_Trimmed_Content_From_MockFileSystem()
    {
        var fixture = new Fixture();
        var version = fixture.Create<string>();
        var fs = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            ["/config/version.txt"] = new MockFileData($"  {version}\n"),
        });

        var reader = new ManifestReader(fs);
        var actual = await reader.ReadVersionAsync("/config/version.txt", CancellationToken.None);

        actual.Should().Be(version);
    }

    [Fact]
    public async Task ReadVersionAsync_Returns_Null_When_File_Is_Missing()
    {
        var fs = new MockFileSystem();
        var reader = new ManifestReader(fs);

        var actual = await reader.ReadVersionAsync("/missing/version.txt", CancellationToken.None);

        actual.Should().BeNull();
    }
}
