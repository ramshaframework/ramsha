using System.IO.Pipelines;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Ramsha.AspNetCore;

/// <summary>
/// Intercepts the response features, not just Response.Body. Explicit
/// StartAsync/CompleteAsync/BodyWriter/SendFile cannot publish uncommitted success.
/// </summary>
internal sealed class BufferedUnitOfWorkResponse : IHttpResponseFeature, IHttpResponseBodyFeature, IDisposable
{
    private readonly IHttpResponseFeature _original;
    private readonly BoundedStream _stream;
    private readonly Stack<(Func<object, Task> Callback, object State)> _starting = new();
    private ResponsePipeWriter? _writer;
    private bool _started;

    public BufferedUnitOfWorkResponse(IHttpResponseFeature original, int limit)
    {
        _original = original;
        _stream = new BoundedStream(limit);
        StatusCode = original.StatusCode;
        ReasonPhrase = original.ReasonPhrase;
        Headers = new HeaderDictionary();
        foreach (var header in original.Headers)
        {
            Headers[header.Key] = header.Value;
        }
    }

    public int StatusCode { get; set; }
    public string? ReasonPhrase { get; set; }
    public IHeaderDictionary Headers { get; set; }

    // No bytes or headers have been published to the transport yet.
    public bool HasStarted => false;
    public Stream Body { get => _stream; set => throw new NotSupportedException("Replace IHttpResponseBodyFeature, not IHttpResponseFeature.Body."); }
    public Stream Stream => _stream;
    public PipeWriter Writer => _writer ??= new ResponsePipeWriter(PipeWriter.Create(_stream, new StreamPipeWriterOptions(leaveOpen: true)), _stream);

    public void DisableBuffering() => throw new InvalidOperationException("This endpoint buffers its response until commit. Select an explicit streaming UoW policy instead.");

    public void OnStarting(Func<object, Task> callback, object state)
    {
        if (_started)
        {
            throw new InvalidOperationException("Response starting callbacks have already run.");
        }

        _starting.Push((callback, state));
    }

    public void OnCompleted(Func<object, Task> callback, object state) => _original.OnCompleted(callback, state);

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_started)
        {
            return;
        }

        _started = true;
        while (_starting.TryPop(out var callback))
        {
            await callback.Callback(callback.State);
        }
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
            if (read == 0)
            {
                break;
            }

            await _stream.WriteAsync(bytes.AsMemory(0, read), cancellationToken);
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
        if (_writer is not null)
        {
            await _writer.FlushPendingAsync(cancellationToken);
        }

        // The exception is sticky even if application code caught an overflow.
        _stream.ThrowIfExceeded();
    }

    public async Task PublishAsync(IHttpResponseBodyFeature body, CancellationToken cancellationToken)
    {
        _original.StatusCode = StatusCode;
        _original.ReasonPhrase = ReasonPhrase;
        _original.Headers.Clear();
        foreach (var header in Headers)
        {
            _original.Headers[header.Key] = header.Value;
        }

        _stream.Position = 0;
        await _stream.CopyToAsync(body.Stream, cancellationToken);
    }

    public void Dispose()
    {
        _writer?.Release();
        _stream.Dispose();
    }

    private sealed class ResponsePipeWriter(PipeWriter inner, BoundedStream target) : PipeWriter
    {
        private bool _completed;
        private Exception? _failure;

        public async Task FlushPendingAsync(CancellationToken cancellationToken)
        {
            if (_failure is not null)
            {
                throw new InvalidOperationException("Response BodyWriter failed.", _failure);
            }

            if (!_completed)
            {
                await inner.FlushAsync(cancellationToken);
            }
        }

        public void Release()
        {
            if (_completed)
            {
                return;
            }

            // Release pooled buffers without publishing abandoned response data.
            try
            {
                inner.Complete(new OperationCanceledException("Response buffer disposed."));
            }
            catch
            {
                /* Cleanup must not hide the original request failure. */
            }

            _completed = true;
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
            _failure = exception;
            inner.Complete(exception);
            _completed = true;
        }

        public override async ValueTask CompleteAsync(Exception? exception = null)
        {
            _failure = exception;
            await inner.CompleteAsync(exception);
            _completed = true;
        }
    }

    private sealed class BoundedStream(int limit) : Stream
    {
        private readonly MemoryStream _inner = new();
        private bool _exceeded;

        public void ThrowIfExceeded()
        {
            if (_exceeded)
            {
                throw new InvalidOperationException("The buffered UoW response limit was exceeded. Increase MaxBufferedResponseBytes or explicitly configure a streaming endpoint.");
            }
        }

        public void CheckAdditional(long bytes) => Check(Position + bytes);

        private void Check(long end)
        {
            if (end > limit)
            {
                _exceeded = true;
            }

            ThrowIfExceeded();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Check(Position + count);
            _inner.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Check(Position + buffer.Length);
            _inner.Write(buffer);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override void SetLength(long value)
        {
            Check(value);
            _inner.SetLength(value);
        }

        public override long Position
        {
            get => _inner.Position;
            set
            {
                Check(value);
                _inner.Position = value;
            }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            var position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => Position + offset,
                _ => Length + offset
            };
            Check(position);
            return _inner.Seek(offset, origin);
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => _inner.Read(buffer);
        public override long Length => _inner.Length;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => true;
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
