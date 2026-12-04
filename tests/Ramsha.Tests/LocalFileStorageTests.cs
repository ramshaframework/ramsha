using System.Text;
using Microsoft.Extensions.Options;
using Ramsha.Files;

namespace Ramsha.Tests;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "ramsha-files-" + Guid.NewGuid());
    private string Root => Path.Combine(_base, "Files");
    private LocalFileStorage Storage => new(Options.Create(new RamshaFilesOptions
    {
        RootFilesPath = Root,
        PublicRootFilesPath = Path.Combine(_base, "Public")
    }));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nested_file_round_trips_and_can_be_deleted(bool isPublic)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("hello"));
        var result = await Storage.SaveAsync(input, new("note.txt", "nested", IsPublic: isPublic));
        Assert.True(result.Succeeded);
        var info = new RamshaFileInfo(Path.Combine("nested", "note.txt"), isPublic);
        Assert.True(await Storage.ExistsAsync(info));
        await using (var stream = await Storage.ReadAsync(info))
        {
            Assert.NotNull(stream);
            using var reader = new StreamReader(stream);
            Assert.Equal("hello", await reader.ReadToEndAsync());
        }
        Assert.True((await Storage.DeleteAsync(info)).Succeeded);
        Assert.False(await Storage.ExistsAsync(info));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../FilesBackup")]
    public async Task Traversal_cannot_save_read_or_delete_outside_root(string directory)
    {
        Directory.CreateDirectory(Root);
        var outside = Path.GetFullPath(Path.Combine(Root, directory, "secret.txt"));
        Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
        await File.WriteAllTextAsync(outside, "untouched");
        var info = new RamshaFileInfo(Path.Combine(directory, "secret.txt"), false);
        using var input = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.SaveAsync(input,
            new("secret.txt", directory, Overwrite: true)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.ReadAsync(info));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.ExistsAsync(info));
        Assert.False((await Storage.DeleteAsync(info)).Succeeded);
        Assert.Equal("untouched", await File.ReadAllTextAsync(outside));
    }

    [Fact]
    public async Task Absolute_path_is_rejected_even_inside_root()
    {
        var info = new RamshaFileInfo(Path.Combine(Root, "note.txt"), false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.ReadAsync(info));
    }

    [Fact]
    public async Task Unix_paths_are_case_sensitive()
    {
        if (OperatingSystem.IsWindows()) return;
        var info = new RamshaFileInfo("../files/note.txt", false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.ReadAsync(info));
    }

    [Fact]
    public async Task Existing_directory_symlink_cannot_escape_root()
    {
        // Windows symlink creation may require privileges; the Linux CI job exercises this.
        if (OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(Root);
        var outside = Path.Combine(_base, "outside");
        Directory.CreateDirectory(outside);
        await File.WriteAllTextAsync(Path.Combine(outside, "secret.txt"), "secret");
        var link = Path.Combine(Root, "link");
        Directory.CreateSymbolicLink(link, outside);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.ReadAsync(new("link/secret.txt", false)));
            using var input = new MemoryStream([1]);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Storage.SaveAsync(input, new("new.txt", "link")));
            Assert.False((await Storage.DeleteAsync(new("link/secret.txt", false))).Succeeded);
            Assert.True(File.Exists(Path.Combine(outside, "secret.txt")));
        }
        finally { Directory.Delete(link); }
    }

    [Fact]
    public async Task Save_without_overwrite_preserves_existing_contents()
    {
        using var first = new MemoryStream(Encoding.UTF8.GetBytes("first"));
        using var second = new MemoryStream(Encoding.UTF8.GetBytes("second"));
        Assert.True((await Storage.SaveAsync(first, new("note.txt", ""))).Succeeded);
        Assert.False((await Storage.SaveAsync(second, new("note.txt", ""))).Succeeded);
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(Root, "note.txt")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_base)) Directory.Delete(_base, true);
    }
}
