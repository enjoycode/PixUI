using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;

namespace PixUI.Live.Utils;

internal static class ReflectionUtils
{
    // Nullable metadata byte semantics (see
    // https://github.com/dotnet/roslyn/blob/main/docs/features/nullable-metadata.md):
    //   0 = oblivious, 1 = not annotated (non-null for reference types), 2 = annotated (nullable)
    private const byte Annotated = 2;

    public static void GetPropertyNullableInfo(PropertyInfo propertyInfo, out bool isPropertyNullable,
        out bool isGenericNullable)
    {
        ArgumentNullException.ThrowIfNull(propertyInfo);

        Type type = propertyInfo.PropertyType;
        if (type.IsByRef)
            throw new NotSupportedException("ByRef is not supported"); //type = type.GetElementType()!;
        byte[] flags = ReadNullableFlags(propertyInfo);
        int context = ReadNullableContext(propertyInfo);

        // Walk the property's type reference in parallel with the flag array so that we
        // obtain both the property type's own nullability (rootFlag) and the nullability
        // of its first generic type argument (firstArgFlag) when the type is constructed.
        int index = 0;
        byte firstArgFlag = 0;
        byte rootFlag = Decode(type, ref index, flags, context, ref firstArgFlag, captureFirstArg: true);

        isPropertyNullable = type.IsValueType
            ? IsNullableValueType(type) // value types: only Nullable<T> is nullable
            : rootFlag == Annotated; // reference types: outer flag decides

        Type genericContainerType = IsNullableValueType(type)
            ? type.GetGenericArguments()[0]
            : type;
        isGenericNullable = false;
        if (genericContainerType.IsGenericType && !genericContainerType.IsGenericParameter)
        {
            Type arg0 = genericContainerType.GetGenericArguments()[0];
            // For a plain CLR (non-generic) property this branch is never reached, so the
            // generic flag stays false as required by the contract.
            isGenericNullable = arg0.IsValueType
                ? IsNullableValueType(arg0) // value-type arg: int? is Nullable<int>
                : firstArgFlag == Annotated; // reference-type arg: use its decoded flag
        }
    }

    // --------------------------------------------------------------------------------------
    // NullableAttribute / NullableContextAttribute decoding helpers
    // --------------------------------------------------------------------------------------

    /// <summary>
    /// Reads the <c>NullableAttribute</c> flags attached to a property's type reference.
    /// The compiler emits either <c>NullableAttribute(byte)</c> (single flag) or
    /// <c>NullableAttribute(byte[])</c>; when the flag array is empty no attribute is emitted.
    /// </summary>
    private static byte[] ReadNullableFlags(PropertyInfo propertyInfo)
    {
        CustomAttributeData? attr = FindNullableAttribute(propertyInfo.GetCustomAttributesData());
        if (attr == null && propertyInfo.GetMethod is { } getter)
            attr = FindNullableAttribute(getter.ReturnParameter.GetCustomAttributesData());
        if (attr == null && propertyInfo.SetMethod is { } setter)
        {
            ParameterInfo[] parameters = setter.GetParameters();
            if (parameters.Length > 0)
                attr = FindNullableAttribute(parameters[^1].GetCustomAttributesData());
        }

        if (attr == null || attr.ConstructorArguments.Count == 0)
            return Array.Empty<byte>();

        object? value = attr.ConstructorArguments[0].Value;
        return value switch
        {
            byte flag => new[] { flag },
            byte[] flags => flags,
            ReadOnlyCollection<CustomAttributeTypedArgument> collection =>
                collection.Select(argument => argument.Value is byte flag
                    ? flag
                    : throw new InvalidOperationException("Unexpected NullableAttribute flag value.")).ToArray(),
            _ => throw new InvalidOperationException("Unexpected NullableAttribute metadata.")
        };
    }

    private static CustomAttributeData? FindNullableAttribute(IEnumerable<CustomAttributeData> attributes)
        => attributes.FirstOrDefault(attribute =>
            attribute.AttributeType.FullName == "System.Runtime.CompilerServices.NullableAttribute");

    /// <summary>
    /// Resolves the nearest <c>NullableContextAttribute</c> on the declaring or containing
    /// type. Returns 0 (oblivious) when no context is present.
    /// </summary>
    private static int ReadNullableContext(PropertyInfo propertyInfo)
    {
        int accessorFlag = propertyInfo.GetMethod is { } getter
            ? TryGetContextFlag(getter)
            : -1;
        if (accessorFlag < 0 && propertyInfo.SetMethod is { } setter)
            accessorFlag = TryGetContextFlag(setter);
        if (accessorFlag >= 0)
            return accessorFlag;

        Type? current = propertyInfo.DeclaringType;
        while (current != null)
        {
            int flag = TryGetContextFlag(current);
            if (flag >= 0)
                return flag;
            current = current.DeclaringType;
        }

        return 0;
    }

    private static int TryGetContextFlag(MemberInfo member)
    {
        CustomAttributeData? attr = member.GetCustomAttributesData()
            .FirstOrDefault(a =>
                a.AttributeType.FullName == "System.Runtime.CompilerServices.NullableContextAttribute");
        if (attr == null || attr.ConstructorArguments.Count == 0)
            return -1;

        object? value = attr.ConstructorArguments[0].Value;
        return value is byte b ? b : value is int i ? i : -1;
    }

    private static bool IsNullableValueType(Type type)
        => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>);

    /// <summary>
    /// Decodes <paramref name="type"/>'s nullability following the Roslyn metadata layout and
    /// advances <paramref name="index"/> across the flag array. When
    /// <paramref name="captureFirstArg"/> is set, the nullability of the top-level type's first
    /// type argument is written to <paramref name="firstArgFlag"/>.
    /// </summary>
    private static byte Decode(Type type, ref int index, byte[] flags, int context,
        ref byte firstArgFlag, bool captureFirstArg)
    {
        // Flags are missing (optimized away): fall back to the surrounding context.
        if (type.IsByRef || type.IsPointer)
            return 0;

        if (type.IsValueType)
        {
            // Nullable value type (T?): representation is the inner type only; inherently nullable.
            if (IsNullableValueType(type))
            {
                Decode(type.GetGenericArguments()[0], ref index, flags, context,
                    ref firstArgFlag, captureFirstArg);
                return Annotated;
            }

            // Generic value type: an explicit 0 for the type itself, then its arguments.
            if (type.IsGenericType)
            {
                byte self = ConsumeFlag(ref index, flags, context);
                var args = type.GetGenericArguments();
                if (captureFirstArg && args.Length > 0)
                {
                    firstArgFlag = Decode(args[0], ref index, flags, context,
                        ref firstArgFlag, captureFirstArg: false);
                    for (int i = 1; i < args.Length; i++)
                        Decode(args[i], ref index, flags, context, ref firstArgFlag, false);
                    // captureFirstArg = false;
                }
                else
                {
                    foreach (var arg in args)
                        Decode(arg, ref index, flags, context, ref firstArgFlag, captureFirstArg);
                }

                return self; // the struct reference itself is non-nullable (0)
            }

            // Non-generic value type: skipped in the flag array.
            return 0;
        }

        // Reference type / array / generic parameter / tuple: own flag is its nullability.
        byte flag = ConsumeFlag(ref index, flags, context);
        if (type.IsArray)
        {
            Decode(type.GetElementType()!, ref index, flags, context, ref firstArgFlag, captureFirstArg);
        }
        else if (!type.IsGenericParameter && type.IsGenericType)
        {
            var args = type.GetGenericArguments();
            if (captureFirstArg && args.Length > 0)
            {
                firstArgFlag = Decode(args[0], ref index, flags, context,
                    ref firstArgFlag, captureFirstArg: false);
                for (int i = 1; i < args.Length; i++)
                    Decode(args[i], ref index, flags, context, ref firstArgFlag, false);
                // captureFirstArg = false;
            }
            else
            {
                foreach (var arg in args)
                    Decode(arg, ref index, flags, context, ref firstArgFlag, captureFirstArg);
            }
        }

        return flag;
    }

    private static byte ConsumeFlag(ref int index, byte[] flags, int context)
    {
        // Roslyn compresses an all-identical flag sequence to a single byte. That byte
        // applies to every node in the type tree, not just its root.
        if (flags.Length == 1)
            return flags[0];

        return index < flags.Length ? flags[index++] : (byte)context;
    }
}