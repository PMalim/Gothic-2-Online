using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

// Wartości tych enumów są logiczne. SDK mapuje je na stałe odczytane z G2O.
public enum WeaponMode { None, Fists, Dagger, OneHandedSword, TwoHandedSword, Bow, Crossbow, Magic, Maximum }

public enum WeaponSkill { OneHanded, TwoHanded, Bow, Crossbow }

public enum MeleeAttack { Forward, Left, Right, Run }

public enum DisconnectReason { Disconnected, LostConnection, Crashed, Unknown }
