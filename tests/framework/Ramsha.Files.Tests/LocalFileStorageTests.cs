using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Moq;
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Interrupted_upload_preserves_destination_and_cleans_staging(bool overwrite, bool cancelled)
    {
        Directory.CreateDirectory(Root);
        var destination = Path.Combine(Root, "note.txt");
        if (overwrite) await File.WriteAllTextAsync(destination, "original");
        using var cancellation = new CancellationTokenSource();
        using var input = new InterruptedStream(cancelled ? cancellation : null);
        var save = () => Storage.SaveAsync(input, new("note.txt", "", Overwrite: overwrite), cancellation.Token);
        if (cancelled) await Assert.ThrowsAnyAsync<OperationCanceledException>(save);
        else await Assert.ThrowsAsync<IOException>(save);
        if (overwrite) Assert.Equal("original", await File.ReadAllTextAsync(destination));
        else Assert.False(File.Exists(destination));
        Assert.Empty(Directory.GetFiles(Root, ".ramsha-upload-*.tmp"));
    }

    [Fact]
    public async Task Completed_upload_replaces_old_content_and_leaves_no_staging_files()
    {
        Directory.CreateDirectory(Root);
        await File.WriteAllTextAsync(Path.Combine(Root, "note.txt"), "original");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("replacement"));
        Assert.True((await Storage.SaveAsync(input, new("note.txt", "", Overwrite: true))).Succeeded);
        Assert.Equal("replacement", await File.ReadAllTextAsync(Path.Combine(Root, "note.txt")));
        Assert.Equal(new[] { "note.txt" }, Directory.GetFiles(Root).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Concurrent_destination_creation_does_not_get_overwritten_when_overwrite_is_false()
    {
        Directory.CreateDirectory(Root);
        var destination = Path.Combine(Root, "note.txt");
        using var input = new RaceStream(() => File.WriteAllText(destination, "other-writer"));
        Assert.False((await Storage.SaveAsync(input, new("note.txt", ""))).Succeeded);
        Assert.Equal("other-writer", await File.ReadAllTextAsync(destination));
        Assert.Empty(Directory.GetFiles(Root, ".ramsha-upload-*.tmp"));
    }

    [Fact]
    public async Task Delete_errors_are_logged_without_exposing_exception_paths_in_the_result()
    {
        var logger = new Mock<ILogger<LocalFileStorage>>();
        var storage = new LocalFileStorage(Options.Create(new RamshaFilesOptions
            { RootFilesPath = Root, PublicRootFilesPath = Root }), logger.Object);
        var result = await storage.DeleteAsync(new(Path.Combine(_base, "secret.txt"), false));
        Assert.False(result.Succeeded);
        var json = System.Text.Json.JsonSerializer.Serialize(result, result.GetType());
        Assert.DoesNotContain(_base, json);
        Assert.DoesNotContain("Invalid file path", json);
        logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    private sealed class RaceStream(Action race) : MemoryStream([1, 2, 3])
    {
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        { race(); return base.CopyToAsync(destination, bufferSize, cancellationToken); }
    }

    private sealed class InterruptedStream(CancellationTokenSource? cancellation) : Stream
    {
        private bool read;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!read) { read = true; buffer.Span[0] = 42; return ValueTask.FromResult(1); }
            if (cancellation is not null) { cancellation.Cancel(); cancellationToken.ThrowIfCancellationRequested(); }
            throw new IOException("injected source failure");
        }
        public override bool CanRead => true;
        public override bool CanWrite => false;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    public void Dispose()
    {
        if (Directory.Exists(_base)) Directory.Delete(_base, true);
    }
}
