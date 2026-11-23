using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.InferenceFormats.Express;

public abstract class ExpressError : Exception
{
    protected ExpressError(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public class ExpressParseError : ExpressError
{
    public int? Line { get; }
    public int? Column { get; }

    public ExpressParseError(string message, int? line = null, int? column = null, Exception? innerException = null)
        : base(FormatMessage(message, line, column), innerException)
    {
        Line = line;
        Column = column;
    }

    private static string FormatMessage(string message, int? line, int? column)
    {
        if (line.HasValue && column.HasValue)
            return $"Line {line.Value}:{column.Value} - {message}";
        return message;
    }
}

public class ExpressValidationError : ExpressError
{
    public ExpressValidationError(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class ExpressUnknownComponentError : ExpressValidationError
{
    public string ComponentName { get; }
    public IReadOnlyList<string> AvailableComponents { get; }

    public ExpressUnknownComponentError(string componentName, IEnumerable<string> availableComponents)
        : base($"Unknown component '{componentName}'. Available components: {string.Join(", ", availableComponents)}")
    {
        ComponentName = componentName;
        AvailableComponents = availableComponents.ToList();
    }
}

public sealed class ExpressUnknownPropertyError : ExpressValidationError
{
    public string ComponentName { get; }
    public string PropertyName { get; }
    public IReadOnlyList<string> ValidProperties { get; }

    public ExpressUnknownPropertyError(string componentName, string propertyName, IEnumerable<string> validProperties)
        : base($"Component '{componentName}' does not have property '{propertyName}'. Valid properties: {string.Join(", ", validProperties)}")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
        ValidProperties = validProperties.ToList();
    }
}

public sealed class ExpressDuplicatePropertyError : ExpressValidationError
{
    public string ComponentName { get; }
    public string PropertyName { get; }

    public ExpressDuplicatePropertyError(string componentName, string propertyName)
        : base($"Component '{componentName}' specifies property '{propertyName}' more than once.")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
    }
}

public sealed class ExpressInvalidParamError : ExpressValidationError
{
    public string FunctionName { get; }
    public string ParamName { get; }
    public IReadOnlyList<string> ValidParams { get; }

    public ExpressInvalidParamError(string functionName, string paramName, IEnumerable<string> validParams)
        : base($"Function '{functionName}' does not accept parameter '{paramName}'. Valid parameters: {string.Join(", ", validParams)}")
    {
        FunctionName = functionName;
        ParamName = paramName;
        ValidParams = validParams.ToList();
    }
}

public sealed class ExpressDuplicateParamError : ExpressValidationError
{
    public string FunctionName { get; }
    public string ParamName { get; }

    public ExpressDuplicateParamError(string functionName, string paramName)
        : base($"Function '{functionName}' specifies parameter '{paramName}' more than once.")
    {
        FunctionName = functionName;
        ParamName = paramName;
    }
}

public sealed class ExpressForbiddenDatabindingError : ExpressValidationError
{
    public string ComponentName { get; }
    public string PropertyName { get; }

    public ExpressForbiddenDatabindingError(string componentName, string propertyName)
        : base($"Property '{propertyName}' of component '{componentName}' does not support dynamic data binding ($path).")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
    }
}

public sealed class ExpressOrphanComponentError : ExpressValidationError
{
    public IReadOnlyList<string> OrphanIds { get; }

    public ExpressOrphanComponentError(IEnumerable<string> orphanIds)
        : base(FormatMessage(orphanIds.ToList()))
    {
        OrphanIds = orphanIds.ToList();
    }

    private static string FormatMessage(List<string> orphanIds)
    {
        var ids = string.Join(", ", orphanIds.Select(id => $"'{id}'"));
        var noun = orphanIds.Count == 1 ? "Component" : "Components";
        var verb = orphanIds.Count == 1 ? "is" : "are";
        return $"{noun} {ids} {verb} defined in surface but never referenced from 'root'.";
    }
}

public sealed class ExpressUndefinedRootError : ExpressValidationError
{
    public string RootId { get; }

    public ExpressUndefinedRootError(string rootId = "root")
        : base($"Surface does not define a '{rootId}' component.")
    {
        RootId = rootId;
    }
}

public abstract record ExpressNode;

public sealed record CallNode(
    string Name,
    List<object?> Args,
    Dictionary<string, object?> Kwargs) : ExpressNode;

public sealed record CheckNode(
    string Name,
    List<object?> Args) : ExpressNode;

public sealed record PathNode(string Path) : ExpressNode;

public sealed record VariableNode(string Name) : ExpressNode;

public sealed record SkippedNode : ExpressNode;

public abstract record StatementNode;

public sealed record AssignmentStatement(
    string Target,
    bool IsPathTarget,
    object? Value) : StatementNode;

public sealed record ExpressionStatement(object? Expression) : StatementNode;
