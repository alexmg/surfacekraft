namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record NestedObjectModel(
    string Name,
    string? Description,
    EquatableArray<PropertyModel> Properties);
