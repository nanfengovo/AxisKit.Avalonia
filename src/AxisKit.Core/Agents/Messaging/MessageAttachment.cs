using System.Buffers.Binary;

namespace AxisKit.Core.Agents.Messaging;

public enum AttachmentState { Ready, Uploading, Uploaded, Failed, Cancelled }

/// <summary>Local draft. Never persists files or initiates a transfer without an explicit delegate.</summary>
public sealed class MessageAttachment
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public string Name { get; }
    public ReadOnlyMemory<byte> Content { get; }
    public AttachmentState State { get; private set; }
    public int Percent { get; private set; }
    public string? Receipt { get; private set; }
    public event EventHandler? Changed;

    private CancellationTokenSource? _active;

    public MessageAttachment(string name, ReadOnlyMemory<byte> content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (content.Length is 0 or > MaxBytes) throw new ArgumentOutOfRangeException(nameof(content));
        Name = name;
        Content = content.ToArray();
    }

    public static async Task<MessageAttachment> ReadAsync(string name, Stream source, CancellationToken token = default)
    {
        using var data = new MemoryStream();
        var buffer = new byte[65536];
        while (true)
        {
            var count = await source.ReadAsync(buffer.AsMemory(), token);
            if (count == 0) break;
            if (data.Length + count > MaxBytes) throw new InvalidDataException("File exceeds the attachment limit.");
            data.Write(buffer, 0, count);
        }
        return new(name, data.GetBuffer().AsMemory(0, (int)data.Length));
    }

    // Probe dimensions before asking any image decoder to allocate a raster.
    public bool CanPreviewPng()
    {
        var bytes = Content.Span;
        ReadOnlySpan<byte> png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
        return bytes.Length >= 24 && bytes.StartsWith(png) &&
            BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]) is > 0 and <= 2048 &&
            BinaryPrimitives.ReadUInt32BigEndian(bytes[20..]) is > 0 and <= 2048;
    }

    public async Task TransferAsync(Func<MessageAttachment, IProgress<int>, CancellationToken, Task<string>> upload)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (_active != null || State == AttachmentState.Uploaded) return;
        using var source = new CancellationTokenSource();
        _active = source;
        State = AttachmentState.Uploading;
        Percent = 0;
        var progress = new Progress<int>(value =>
        {
            if (_active != source || source.IsCancellationRequested) return;
            Percent = Math.Clamp(value, Percent, 99);
            Changed?.Invoke(this, EventArgs.Empty);
        });
        try
        {
            Changed?.Invoke(this, EventArgs.Empty);
            source.Token.ThrowIfCancellationRequested();
            var receipt = await upload(this, progress, source.Token);
            if (_active != source) return;
            ArgumentException.ThrowIfNullOrWhiteSpace(receipt);
            Receipt = receipt;
            Percent = 100;
            State = AttachmentState.Uploaded;
        }
        catch (Exception) { if (_active == source) State = AttachmentState.Failed; }
        finally
        {
            if (_active == source)
            {
                _active = null;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public void Cancel()
    {
        if (_active is not { } source) return;
        _active = null;
        State = AttachmentState.Cancelled;
        try { source.Cancel(); }
        catch (AggregateException) { /* A failing provider cannot keep a removed draft active. */ }
        finally { Changed?.Invoke(this, EventArgs.Empty); }
    }
}
