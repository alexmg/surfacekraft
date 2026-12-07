
namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Supported parameter kinds for an A2UI <see cref="MacroDefinition"/>.</summary>
public enum MacroParameterKind
{
    /// <summary>Plain string value.</summary>
    String,
    /// <summary>Integral numeric value.</summary>
    Integer,
    /// <summary>Floating-point or decimal numeric value.</summary>
    Number,
    /// <summary>Boolean value.</summary>
    Boolean,
    /// <summary>Enumerated literal value constrained by <see cref="MacroParameter.EnumValues"/>.</summary>
    Enum,
    /// <summary>Single child component reference.</summary>
    Component,
    /// <summary>Static list of child component references.</summary>
    ComponentList,
    /// <summary>Static or dynamic <c>ChildList</c> value.</summary>
    ChildList,
    /// <summary>Dynamic template-bound <c>ChildList</c> value.</summary>
    DynamicChildList,
    /// <summary>Component action payload (event or client function call).</summary>
    Action,
    /// <summary>Literal string, data binding, or function call resolving to a string.</summary>
    DynamicString,
    /// <summary>Literal number, data binding, or function call resolving to a number.</summary>
    DynamicNumber,
    /// <summary>Literal boolean, data binding, or function call resolving to a boolean.</summary>
    DynamicBoolean,
    /// <summary>Literal string list, data binding, or function call resolving to strings.</summary>
    DynamicStringList,
    /// <summary>Any literal value, data binding, or function call.</summary>
    DynamicValue,
    /// <summary>Data model binding expression.</summary>
    DataBinding,
    /// <summary>Client function call expression.</summary>
    FunctionCall,
    /// <summary>Single validation check rule object.</summary>
    CheckRule,
    /// <summary>Array of validation check rule objects.</summary>
    CheckRuleList,
    /// <summary>Accessibility metadata object.</summary>
    Accessibility,
    /// <summary>v1.0 component metadata extensions object.</summary>
    Extensions,
    /// <summary>Arbitrary JSON object.</summary>
    Object,
    /// <summary>Arbitrary JSON array.</summary>
    Array,
    /// <summary>Array of strings.</summary>
    StringArray,
    /// <summary>Unconstrained JSON value.</summary>
    Any,
}
