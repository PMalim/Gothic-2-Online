namespace GothicOnline.Commands;

/// <summary>Passes the remaining command text to the last string parameter.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class RestAttribute : Attribute;
