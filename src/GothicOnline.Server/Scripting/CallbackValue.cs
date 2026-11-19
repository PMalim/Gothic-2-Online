using System.Runtime.InteropServices;

namespace GothicOnline;

internal sealed record BlobPayload(byte[] Bytes);

internal sealed record CallbackValue(Func<object?[], CallbackOutput> Invoke);

internal sealed record CallbackOutput(object? Value, IDisposable? Lifetime = null);
