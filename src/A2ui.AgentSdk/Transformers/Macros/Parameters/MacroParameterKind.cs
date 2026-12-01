
namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>Supported parameter kinds for an A2UI <see cref="MacroDefinition"/>.</summary>
public enum MacroParameterKind
{
    String,
    Integer,
    Number,
    Boolean,
    Enum,
    Component,
    ComponentList,
    ChildList,
    DynamicChildList,
    Action,
    DynamicString,
    DynamicNumber,
    DynamicBoolean,
    DynamicStringList,
    DynamicValue,
    DataBinding,
    FunctionCall,
    CheckRule,
    CheckRuleList,
    Accessibility,
    Extensions,
    Object,
    Array,
    StringArray,
    Any,
}
