namespace GothicOnline.Commands;

/// <summary>Reasons a player-supplied command argument can be rejected.</summary>
public enum CommandArgumentError
{
    TooManyArguments,
    MissingValue,
    OutOfRange,
    InvalidValue,
    ExpectedInt32,
    ExpectedInt64,
    ExpectedNumber,
    ExpectedBoolean,
    ExpectedEnumValue,
    InvalidDuration,
    InvalidDurationUnit,
    PlayerNotFoundById,
    PlayerNotFoundByName,
    AmbiguousPlayerName,
}
