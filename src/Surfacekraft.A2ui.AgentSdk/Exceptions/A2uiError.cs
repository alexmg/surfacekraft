using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Base class for all A2UI-related errors.</summary>
public abstract class A2uiError : InvalidOperationException
{
    private static readonly HashSet<string> PassthroughDetailCodes = new(StringComparer.Ordinal)
    {
        "UNALLOWED_PARENT",
        "UNALLOWED_CHILD",
        "INVALID_FUNCTION_CALL",
        "INVALID_RESERVED_KEY",
    };

    /// <summary>Gets the default machine-readable error code for this exception type.</summary>
    public virtual string? DefaultCode => null;

    /// <summary>Gets or sets the machine-readable error code.</summary>
    public string? Code { get; set; }

    /// <summary>Gets or sets the JSON Pointer path associated with the error, if any.</summary>
    public string? Path { get; set; }

    /// <summary>Gets or sets the surface identifier associated with the error, if any.</summary>
    public string? SurfaceId { get; set; }

    /// <summary>Gets or sets the RPC function call identifier associated with the error, if any.</summary>
    public string? FunctionCallId { get; set; }

    /// <summary>Gets or sets structured validation or diagnostic error details.</summary>
    public IReadOnlyList<A2uiErrorDetail> Details { get; set; }

    /// <summary>Gets or sets any partial messages parsed before the error occurred.</summary>
    public IReadOnlyList<object> PartialResults { get; set; } = [];

    /// <summary>Initializes a new <see cref="A2uiError"/>.</summary>
    protected A2uiError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        var inputDetails = details ?? [];
        var firstDetail = inputDetails.Count > 0 ? inputDetails[0] : null;
        var resolvedCode = code;
        if (resolvedCode is null)
        {
            if (firstDetail is not null && PassthroughDetailCodes.Contains(firstDetail.Code))
            {
                resolvedCode = firstDetail.Code;
            }
            else
            {
                resolvedCode = DefaultCode;
            }
        }

        Code = resolvedCode;
        var resolvedPath = path ?? (firstDetail is not null && !string.IsNullOrEmpty(firstDetail.Path) ? firstDetail.Path : null);
        Path = !string.IsNullOrEmpty(resolvedPath) ? PayloadValidator.ToJsonPointer(resolvedPath) : (resolvedPath == "" ? "" : null);
        SurfaceId = surfaceId ?? firstDetail?.SurfaceId;
        FunctionCallId = functionCallId;

        var mappedDetails = new List<A2uiErrorDetail>(inputDetails.Count);
        foreach (var d in inputDetails)
        {
            var mappedSurfaceId = d.SurfaceId ?? SurfaceId;
            mappedDetails.Add(d with { SurfaceId = mappedSurfaceId });
        }

        Details = mappedDetails;
    }

    /// <summary>Populates <see cref="SurfaceId"/> and any missing detail surface IDs with <paramref name="surfaceId"/>.</summary>
    public void AttachSurfaceId(string? surfaceId)
    {
        if (string.IsNullOrEmpty(SurfaceId) && !string.IsNullOrEmpty(surfaceId))
        {
            SurfaceId = surfaceId;
        }

        if (!string.IsNullOrEmpty(surfaceId) && Details.Count > 0 && Details.Any(d => string.IsNullOrEmpty(d.SurfaceId)))
        {
            Details = Details.Select(d => string.IsNullOrEmpty(d.SurfaceId) ? d with { SurfaceId = surfaceId } : d).ToList();
        }
    }
}
