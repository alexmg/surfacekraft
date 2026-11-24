namespace A2UI.SourceGenerator.Model;

internal enum CatalogProtocol
{
    V09 = 0,
    V10 = 1,
}

internal enum DiagnosticKind
{
    InvalidJson = 0,
    InvalidCatalogSchema = 1,
    InvalidProtocolVersion = 2,
    Warning = 3,
}

internal sealed record DiagnosticInfo(
    DiagnosticKind Kind,
    string FilePath,
    string Detail);

internal sealed record CatalogInputOptions(
    string FilePath,
    string Content,
    string? ExplicitCatalogFlag,
    string? NamespaceOverride,
    string? GlobalNamespace,
    string? RootNamespace,
    string? ClassNameOverride,
    string? ProtocolVersionOverride,
    string? IncludeComponents,
    string? ExcludeComponents,
    string? Accessibility,
    bool EmitDefaultCatalogId);

internal sealed record CatalogParseResult(
    CatalogModel? Catalog,
    EquatableArray<DiagnosticInfo> Diagnostics);

internal sealed record CatalogModel(
    string SourceFilePath,
    string HintPrefix,
    string Namespace,
    string ClassName,
    string Accessibility,
    string CatalogId,
    string ProtocolVersionString,
    CatalogProtocol Protocol,
    string? Title,
    string? Description,
    bool EmitDefaultCatalogId,
    EquatableArray<EnumModel> Enums,
    EquatableArray<NestedObjectModel> NestedModels,
    EquatableArray<UnionModel> Unions,
    EquatableArray<ComponentModel> Components,
    EquatableArray<FunctionModel> Functions);

internal sealed record EnumMemberModel(
    string CSharpName,
    string WireValue);

internal sealed record EnumModel(
    string Name,
    string? Description,
    EquatableArray<EnumMemberModel> Members);

internal enum PropertyTypeKind
{
    String = 0,
    Boolean = 1,
    Int64 = 2,
    Double = 3,
    JsonNode = 4,
    JsonObject = 5,
    JsonArray = 6,
    DynamicString = 7,
    DynamicNumber = 8,
    DynamicBoolean = 9,
    DynamicStringList = 10,
    DynamicValue = 11,
    DataBinding = 12,
    FunctionCall = 13,
    Action = 14,
    AccessibilityAttributes = 15,
    CheckRule = 16,
    Child = 17,
    ChildList = 18,
    OpenEnum = 19,
    DynamicEnum = 20,
    NestedObject = 21,
    DynamicObject = 22,
    Union = 23,
    List = 24,
    DynamicList = 25,
    Dictionary = 26,
}

internal sealed record PropertyTypeRef(
    PropertyTypeKind Kind,
    string? TypeName = null,
    PropertyTypeRef? ElementType = null);

internal sealed record PropertyModel(
    string WireName,
    string CSharpName,
    string ParameterName,
    string? SnakeCaseAlias,
    string? Description,
    string? DefaultDoc,
    bool IsRequired,
    bool IsChildSlot,
    PropertyTypeRef TypeRef);

internal sealed record NestedObjectModel(
    string Name,
    string? Description,
    EquatableArray<PropertyModel> Properties);

internal enum UnionBranchKind
{
    OpenEnum = 0,
    NestedObject = 1,
    String = 2,
    Double = 3,
    Boolean = 4,
    DataBinding = 5,
    FunctionCall = 6,
}

internal sealed record UnionBranchModel(
    UnionBranchKind Kind,
    string PropertyName,
    string? TypeName = null,
    EquatableArray<string> DiscriminatorKeys = default);

internal sealed record UnionModel(
    string Name,
    string? Description,
    EquatableArray<UnionBranchModel> Branches);

internal sealed record ComponentModel(
    string WireName,
    string CSharpName,
    string? Description,
    bool IsCheckable,
    bool HasAccessibilityProperty,
    EquatableArray<PropertyModel> Properties);

internal sealed record FunctionArgModel(
    string WireName,
    string ParameterName,
    string? Description,
    bool IsRequired,
    PropertyTypeRef TypeRef);

internal sealed record FunctionModel(
    string WireName,
    string MethodName,
    string? Description,
    string? ReturnType,
    EquatableArray<FunctionArgModel> Args);
