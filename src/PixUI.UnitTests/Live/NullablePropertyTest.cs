using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;
using PixUI.Live.Utils;

namespace PixUI.UnitTests.Live;

public class NullablePropertyTest
{
    [Test]
    public void GetPropertyNullableInfo_DecodesNullableMetadata()
    {
        AssertInfo(nameof(NullableTestClass.NullableString), true, false);
        AssertInfo(nameof(NullableTestClass.NonNullableString), false, false);
        AssertInfo(nameof(NullableTestClass.NullableInt), true, false);
        AssertInfo(nameof(NullableTestClass.NonNullableInt), false, false);
        // AssertInfo(nameof(NullableTestClass.NullableRef), true, false);
        // AssertInfo(nameof(NullableTestClass.NonNullableRef), false, false);

        AssertInfo(nameof(NullableTestClass.NullableStyle), true, true);
        AssertInfo(nameof(NullableTestClass.NullableStringStyle), false, true);
        AssertInfo(nameof(NullableTestClass.NonNullableStringStyle), false, false);
        AssertInfo(nameof(NullableTestClass.NullableIntStyle), false, true);
        AssertInfo(nameof(NullableTestClass.NonNullableIntStyle), false, false);
        AssertInfo(nameof(NullableTestClass.NullableNestedStyle), false, true);

        AssertInfo(nameof(NullableTestClass.NullableState), true, true);
        AssertInfo(nameof(NullableTestClass.NullableStringState), false, true);
        AssertInfo(nameof(NullableTestClass.NonNullableStringState), false, false);
    }

    [Test]
    public void GetPropertyNullableInfo_RepeatsCompressedFlagForNestedTypes()
    {
        var property = CreatePropertyWithCompressedNullableFlag();

        ReflectionUtils.GetPropertyNullableInfo(property, out var isPropertyNullable, out var isGenericNullable);

        Assert.That(isPropertyNullable, Is.True);
        Assert.That(isGenericNullable, Is.True);
    }

    private static PropertyInfo CreatePropertyWithCompressedNullableFlag()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName($"NullableMetadataTest{Guid.NewGuid():N}"),
            AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("TestModule");
        var attributeBuilder = module.DefineType(
            "System.Runtime.CompilerServices.NullableAttribute",
            TypeAttributes.Public | TypeAttributes.Sealed,
            typeof(Attribute));
        var attributeConstructor = attributeBuilder.DefineConstructor(
            MethodAttributes.Public,
            CallingConventions.Standard,
            [typeof(byte[])]);
        var il = attributeConstructor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, typeof(Attribute).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            Type.EmptyTypes,
            modifiers: null)!);
        il.Emit(OpCodes.Ret);
        var attributeType = attributeBuilder.CreateType();
        var nullableAttributeConstructor = attributeType.GetConstructor([typeof(byte[])])!;

        var typeBuilder = module.DefineType("NullableMetadataTestType", TypeAttributes.Public);
        var propertyBuilder = typeBuilder.DefineProperty("Value", PropertyAttributes.None, typeof(List<string>), null);
        var getter = typeBuilder.DefineMethod(
            "get_Value",
            MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
            typeof(List<string>),
            Type.EmptyTypes);
        getter.GetILGenerator().Emit(OpCodes.Ldnull);
        getter.GetILGenerator().Emit(OpCodes.Ret);
        var setter = typeBuilder.DefineMethod(
            "set_Value",
            MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
            typeof(void),
            [typeof(List<string>)]);
        setter.GetILGenerator().Emit(OpCodes.Ret);
        propertyBuilder.SetGetMethod(getter);
        propertyBuilder.SetSetMethod(setter);
        propertyBuilder.SetCustomAttribute(new CustomAttributeBuilder(
            nullableAttributeConstructor,
            [new byte[] { 2 }]));

        return typeBuilder.CreateType().GetProperty("Value")!;
    }

    private static void AssertInfo(string propertyName, bool propertyNullable, bool genericValueNullable)
    {
        var property = typeof(NullableTestClass).GetProperty(propertyName)!;
        ReflectionUtils.GetPropertyNullableInfo(property, out var isPropertyNullable, out var isGenericNullable);

        Assert.That(isPropertyNullable, Is.EqualTo(propertyNullable), propertyName);
        Assert.That(isGenericNullable, Is.EqualTo(genericValueNullable), propertyName);
    }

    private sealed class NullableTestClass
    {
        public string? NullableString { get; set; }
        public string NonNullableString { get; set; } = string.Empty;
        public int? NullableInt { get; set; }

        public int NonNullableInt { get; set; }
        // private string? _nullableRef = null;
        // private string _nonNullableRef = string.Empty;
        // public ref string? NullableRef => ref _nullableRef;
        // public ref string NonNullableRef => ref _nonNullableRef;

        public StyleProperty<string?>? NullableStyle { get; set; }
        public StyleProperty<string?> NullableStringStyle { get; set; }
        public StyleProperty<string> NonNullableStringStyle { get; set; }
        public StyleProperty<int?> NullableIntStyle { get; set; }
        public StyleProperty<int> NonNullableIntStyle { get; set; }
        public StyleProperty<List<string?>?> NullableNestedStyle { get; set; }

        public State<string?>? NullableState { get; set; }
        public State<string?> NullableStringState { get; set; } = new RxValue<string?>(null);
        public State<string> NonNullableStringState { get; set; } = string.Empty;
    }
}