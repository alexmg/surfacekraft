
namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Optional attribute for defining an A2UI macro via a C# method.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class A2uiMacroAttribute : Attribute
{
    /// <summary>Initializes a new <see cref="A2uiMacroAttribute"/> with an optional macro name and description.</summary>
    public A2uiMacroAttribute(string? name = null, string? description = null)
    {
        Name = name;
        Description = description;
    }

    /// <summary>Gets or sets the macro component name; defaults to the attributed method name when omitted.</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the description included in the generated macro JSON Schema.</summary>
    public string? Description { get; set; }
}
