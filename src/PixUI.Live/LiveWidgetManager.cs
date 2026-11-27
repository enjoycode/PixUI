using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace PixUI.Live;

/// <summary>
/// 管理设计时与运行时的LiveWidget
/// </summary>
public static partial class LiveWidgetManager
{
    static LiveWidgetManager()
    {
        Register(MakeButtonMeta());
        Register(MakeTextMeta());
        Register(MakeTextInputMeta());
        Register(MakeDatePickerMeta());
        Register(MakeSelectMeta());
        Register(MakeRow());
        Register(MakeColumn());
        Register(MakeExpanded());
        Register(MakeStackMeta());
        Register(MakePositionedMeta());
        Register(MakeCardMeta());
        Register(MakeCenterMeta());
        Register(MakeFormMeta());
        Register(MakeFormItemMeta());
    }

    private static readonly Dictionary<string, LiveWidgetMeta> LiveWidgets = new();

    private static IEventActionManager? _eventActionManager;

    public static IEventActionManager EventActionManager => _eventActionManager!;

    public static void TryInitEventActionManager(Func<IEventActionManager> creator)
    {
        _eventActionManager ??= creator();
    }

    public static void Register(LiveWidgetMeta liveWidgetMeta, bool replaceExists = false)
    {
        if (LiveWidgets.ContainsKey(liveWidgetMeta.Name) && !replaceExists)
            throw new Exception("Already exists.");

        LiveWidgets[liveWidgetMeta.Name] = liveWidgetMeta;
    }

    public static void Register<T>(IconData icon,
        string? catalog = null,
        string? name = null,
        LivePropertyMeta[]? properties = null,
        LiveEventMeta[]? events = null,
        ContainerSlot[]? slots = null, bool replaceExists = false)
        where T : Widget, new()
    {
        Register(LiveWidgetMeta.Make<T>(icon, catalog, name, properties, events, slots), replaceExists);
    }

    /// <summary>
    /// 注册标了LiveWidgetAttribute的组件
    /// </summary>
    public static bool Register(Type widgetType, bool replaceExists = false)
    {
        var baseType = typeof(Widget);
        if (!widgetType.IsAssignableTo(baseType))
            return false;

        //TODO:判断是否具备无参构造

        var attr = widgetType.GetCustomAttribute<LiveWidgetAttribute>();
        if (attr == null)
            return false;

        var catalog = string.IsNullOrEmpty(attr.Catalog) ? "Other" : attr.Catalog;
        var name = string.IsNullOrEmpty(attr.Name) ? widgetType.Name : attr.Name;
        var icon = string.IsNullOrEmpty(attr.Icon) ? MaterialIcons.Widgets : GetIconByName(attr.Icon);

        // properties
        var props = widgetType.GetProperties(BindingFlags.Instance | BindingFlags.Public);
        var list = new List<LivePropertyMeta>();
        foreach (var prop in props)
        {
            var propAttr = prop.GetCustomAttribute<LivePropertyAttribute>();
            if (propAttr == null) continue;

            var propName = prop.Name;
            var propType = prop.PropertyType;
            var allowNull = propType.IsValueType
                ? propType.GetGenericTypeDefinition() == typeof(Nullable<>)
                : propAttr.AllowNull;
            LiveValue? initValue = null;
            if (propAttr.InitValue != null)
                initValue = new LiveValue() { Value = propAttr.InitValue };

            //TODO: 使用以下示例确认是否init-only属性，不再需要手工指定LiveProperty.InitSetter属性
            //参考: https://www.meziantou.net/csharp9-init-only-properties-are-not-read-only.htm
            //prop.SetMethod!.ReturnParameter.GetRequiredCustomModifiers(),
            //check is System.Runtime.CompilerServices.IsExternalInit

            var propMeta = new LivePropertyMeta(propName, propType,
                allowNull, propAttr.InitSetter, initValue, propAttr.Editor);
            list.Add(propMeta);
        }

        var meta = new LiveWidgetMeta(catalog, name, widgetType, icon,
            () => (Widget)Activator.CreateInstance(widgetType)!,
            list.Count == 0 ? null : list.ToArray());
        try
        {
            Register(meta, replaceExists);
            return true;
        }
        catch (Exception e)
        {
            return false;
        }
    }

    // public static bool IsInitOnly(this PropertyInfo propertyInfo)
    // {
    //     var setMethod = propertyInfo.SetMethod;
    //     if (setMethod == null)
    //         return false;
    //
    //     var isExternalInitType = typeof(System.Runtime.CompilerServices.IsExternalInit);
    //     return setMethod.ReturnParameter.GetRequiredCustomModifiers().Contains(isExternalInitType);
    // }

    private static IconData GetIconByName(string iconName)
    {
        var propInfo = typeof(MaterialIcons).GetProperty(iconName, BindingFlags.Static | BindingFlags.Public);
        return propInfo == null ? MaterialIcons.Widgets : (IconData)propInfo.GetValue(null)!;
    }

    public static IEnumerable<LiveWidgetMeta> GetAll() => LiveWidgets.Values;

    public static LiveWidgetMeta GetByName(string name) => LiveWidgets[name]!;
}