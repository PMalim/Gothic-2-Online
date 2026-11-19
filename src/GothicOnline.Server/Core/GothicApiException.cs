namespace GothicOnline;

/// <summary>Błąd wywołania natywnego API Gothic Online.</summary>
public class GothicApiException(string message, Exception? innerException = null) : InvalidOperationException(message, innerException);

/// <summary>Wersja, liczba argumentów albo typ danych z G2O nie zgadzają się z kontraktem SDK.</summary>
public sealed class GothicApiContractException(string message, Exception? innerException = null) : GothicApiException(message, innerException);
