using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

// SDK enum values map to constants read from the running G2O server.
public enum WeaponMode { None, Fists, Dagger, OneHandedSword, TwoHandedSword, Bow, Crossbow, Magic, Maximum }

public enum WeaponSkill { OneHanded, TwoHanded, Bow, Crossbow }

public enum MeleeAttack { Forward, Left, Right, Run }

public enum DisconnectReason { Disconnected, LostConnection, Crashed, Unknown }
