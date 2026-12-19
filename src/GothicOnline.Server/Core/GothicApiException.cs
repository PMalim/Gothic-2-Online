namespace GothicOnline;

/// <summary>A failure while calling the native Gothic Online API.</summary>
public class GothicApiException(string message, Exception? innerException = null) : InvalidOperationException(message, innerException);

/// <summary>The G2O version, argument count or data type differs from the SDK contract.</summary>
public sealed class GothicApiContractException(string message, Exception? innerException = null) : GothicApiException(message, innerException);
