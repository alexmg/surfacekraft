
namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>Optional attribute for defining an A2UI macro via a C# method.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class A2uiMacroAttribute : Attribute
{
    public A2uiMacroAttribute(string? name = null, string? description = null)
    {
        Name = name;
        Description = description;
    }

    public string? Name { get; set; }
    public string? Description { get; set; }
}
