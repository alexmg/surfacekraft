namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Specifies how an <see cref="Image"/> should be resized to fit its container (corresponds to CSS <c>object-fit</c>).</summary>
public enum ImageFit
{
    /// <summary>Scales the image to fit inside the container while preserving aspect ratio (<c>"contain"</c>).</summary>
    [BuilderEnumValue("contain")] Contain,

    /// <summary>Scales the image to cover the container while preserving aspect ratio, clipping if needed (<c>"cover"</c>).</summary>
    [BuilderEnumValue("cover")] Cover,

    /// <summary>Stretches the image to fill the container (<c>"fill"</c>).</summary>
    [BuilderEnumValue("fill")] Fill,

    /// <summary>Displays the image at its intrinsic dimensions without resizing (<c>"none"</c>).</summary>
    [BuilderEnumValue("none")] None,

    /// <summary>Displays the image as <see cref="None"/> or <see cref="Contain"/>, whichever produces a smaller size (<c>"scaleDown"</c>).</summary>
    [BuilderEnumValue("scaleDown")] ScaleDown,
}
