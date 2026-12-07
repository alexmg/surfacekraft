namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record ComponentModel(
    string WireName,
    string CSharpName,
    string? Description,
    bool IsCheckable,
    bool HasAccessibilityProperty,
    EquatableArray<PropertyModel> Properties);
