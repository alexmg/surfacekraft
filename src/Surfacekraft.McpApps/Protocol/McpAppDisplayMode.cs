namespace Surfacekraft.McpApps;

/// <summary>
/// SEP-1865 display modes supported by an MCP App host container.
/// </summary>
public enum McpAppDisplayMode
{
    /// <summary>Rendered inline inside the conversation stream.</summary>
    Inline = 0,

    /// <summary>Expanded to occupy the host viewport.</summary>
    Fullscreen = 1,

    /// <summary>Floating picture-in-picture overlay.</summary>
    PictureInPicture = 2,
}
