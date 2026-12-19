using System.Reflection;

namespace GothicOnline.Network;

internal sealed record MessageField(PropertyInfo Property, string ScriptName, FieldKind Kind, Type ValueType, bool IsArray, Type? ElementType)
{
    internal Type Scalar => ElementType ?? ValueType;
}
