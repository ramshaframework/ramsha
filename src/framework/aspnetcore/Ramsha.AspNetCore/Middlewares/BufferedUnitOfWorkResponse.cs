using System.IO.Pipelines;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Ramsha.AspNetCore;

/// <summary>Intercepts the response features, not just Response.Body. Explicit
/// StartAsync/CompleteAsync/BodyWriter/SendFile cannot publish uncommitted success.</summary>
internal sealed class BufferedUnitOfWorkResponse : IHttpResponseFeature, IHttpResponseBodyFeature, IDisposable
{
    private readonly IHttpResponseFeature original;
    private readonly BoundedStream stream;
    private readonly Stack<(Func<object, Task> Callback, object State)> starting = new();
    private ResponsePipeWriter? writer;
    private bool started;

    public BufferedUnitOfWorkResponse(IHttpResponseFeature original, int limit)
    {
        this.original = original;
        stream = new BoundedStream(limit);
        StatusCode = original.StatusCode;
        ReasonPhrase = original.ReasonPhrase;
        Headers = new HeaderDictionary();
        foreach (var header in original.Headers) Headers[header.Key] = header.Value;
    }

    public int StatusCode { get; set; }
    public string? ReasonPhrase { get; set; }
    public IHeaderDictionary Headers { get; set; }
    // No bytes or headers have been published to the transport yet.
    public bool HasStarted => false;
    public Stream Body { get => stream; set => throw new NotSupportedException("Replace IHttpResponseBodyFeature, not IHttpResponseFeature.Body."); }
    public Stream Stream => stream;
    public PipeWriter Writer => writer ??= new ResponsePipeWriter(PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true)), stream);
    public void DisableBuffering() => throw new InvalidOperationException("This endpoint buffers its response until commit. Select an explicit streaming UoW policy instead.");
    public void OnStarting(Func<object, Task> callback, object state)
    {
        if (started) throw new InvalidOperationException("Response starting callbacks have already run.");
        starting.Push((callback, state));
    }
    public void OnCompleted(Func<object, Task> callback, object state) => original.OnCompleted(callback, state);

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (started) return;
        started = true;
        while (starting.TryPop(out var callback)) await callback.Callback(callback.State);
    }

    public async Task CompleteAsync()
    {
        await StartAsync();
        await FlushWriterAsync(CancellationToken.None);
    }

    public async Task SendFileAsync(string path, long offset, long? count, CancellationToken cancellationToken = default)
    {
        await using var file = File.OpenRead(path);
        file.Position = offset;
        var remaining = count ?? (file.Length - offset);
        var bytes = new byte[81920];
        while (remaining > 0)
        {
            var read = await file.ReadAsync(bytes.AsMemory(0, (int)Math.Min(bytes.Length, remaining)), cancellationToken);
            if (read == 0) break;
            await stream.WriteAsync(bytes.AsMemory(0, read), cancellationToken);
            remaining -= read;
        }
    }

    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        await FlushWriterAsync(cancellationToken);
        await StartAsync(cancellationToken);
        await FlushWriterAsync(cancellationToken);
    }

    private async Task FlushWriterAsync(CancellationToken cancellationToken)
    {
        if (writer is not null) await writer.FlushPendingAsync(cancellationToken);
        // The exception is sticky even if application code caught an overflow.
        stream.ThrowIfExceeded();
    }

    public async Task PublishAsync(IHttpResponseBodyFeature body, CancellationToken cancellationToken)
    {
        original.StatusCode = StatusCode;
        original.ReasonPhrase = ReasonPhrase;
        original.Headers.Clear();
        foreach (var header in Headers) original.Headers[header.Key] = header.Value;
        stream.Position = 0;
        await stream.CopyToAsync(body.Stream, cancellationToken);
    }

    public void Dispose()
    {
        writer?.Release();
        stream.Dispose();
    }

    private sealed class ResponsePipeWriter(PipeWriter inner, BoundedStream target) : PipeWriter
    {
        private bool completed;
        private Exception? failure;
        public async Task FlushPendingAsync(CancellationToken cancellationToken)
        {
            if (failure is not null) throw new InvalidOperationException("Response BodyWriter failed.", failure);
            if (!completed) await inner.FlushAsync(cancellationToken);
        }
        public void Release()
        {
            if (completed) return;
            // Release pooled buffers without publishing abandoned response data.
            try { inner.Complete(new OperationCanceledException("Response buffer disposed.")); }
            catch { /* Cleanup must not hide the original request failure. */ }
            completed = true;
        }
        public override bool CanGetUnflushedBytes => true;
        public override long UnflushedBytes => inner.UnflushedBytes;
        public override void Advance(int bytes)
        {
            target.CheckAdditional(inner.UnflushedBytes + bytes);
            inner.Advance(bytes);
        }
        public override Memory<byte> GetMemory(int sizeHint = 0)
        {
            target.CheckAdditional(inner.UnflushedBytes + Math.Max(sizeHint, 1));
            return inner.GetMemory(sizeHint);
        }
        public override Span<byte> GetSpan(int sizeHint = 0)
        {
            target.CheckAdditional(inner.UnflushedBytes + Math.Max(sizeHint, 1));
            return inner.GetSpan(sizeHint);
        }
        public override void CancelPendingFlush() => inner.CancelPendingFlush();
        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default) => inner.FlushAsync(cancellationToken);
        public override void Complete(Exception? exception = null)
        {
            failure = exception;
            inner.Complete(exception);
            completed = true;
        }
        public override async ValueTask CompleteAsync(Exception? exception = null)
        {
            failure = exception;
            await inner.CompleteAsync(exception);
            completed = true;
        }
    }

    private sealed class BoundedStream(int limit) : Stream
    {
        private readonly MemoryStream inner = new();
        private bool exceeded;
        public void ThrowIfExceeded()
        {
            if (exceeded) throw new InvalidOperationException("The buffered UoW response limit was exceeded. Increase MaxBufferedResponseBytes or explicitly configure a streaming endpoint.");
        }
        public void CheckAdditional(long bytes) => Check(Position + bytes);
        private void Check(long end)
        {
            if (end > limit) exceeded = true;
            ThrowIfExceeded();
        }
        public override void Write(byte[] buffer, int offset, int count) { Check(Position + count); inner.Write(buffer, offset, count); }
        public override void Write(ReadOnlySpan<byte> buffer) { Check(Position + buffer.Length); inner.Write(buffer); }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); Write(buffer.Span); return ValueTask.CompletedTask; }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        { cancellationToken.ThrowIfCancellationRequested(); Write(buffer, offset, count); return Task.CompletedTask; }
        public override void SetLength(long value) { Check(value); inner.SetLength(value); }
        public override long Position { get => inner.Position; set { Check(value); inner.Position = value; } }
        public override long Seek(long offset, SeekOrigin origin)
        {
            var position = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => Position + offset, _ => Length + offset };
            Check(position); return inner.Seek(offset, origin);
        }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override long Length => inner.Length;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => true;
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }
}
