using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>Error raised when an agent attempts to create a surface ID already owned by an agent.</summary>
public sealed class SurfaceIdAlreadyExistsError : A2uiIntegrityError
{
    /// <summary>Gets the conflicting surface ID.</summary>
    public new string SurfaceId { get; }

    /// <summary>Initializes a new <see cref="SurfaceIdAlreadyExistsError"/> for <paramref name="surfaceId"/>.</summary>
    public SurfaceIdAlreadyExistsError(string surfaceId, string message)
        : base(message, surfaceId: surfaceId)
    {
        SurfaceId = surfaceId;
    }
}
