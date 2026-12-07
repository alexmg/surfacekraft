namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record PropertyTypeRef(
    PropertyTypeKind Kind,
    string? TypeName = null,
    PropertyTypeRef? ElementType = null);
