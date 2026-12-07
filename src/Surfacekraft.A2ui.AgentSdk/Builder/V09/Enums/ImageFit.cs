namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Specifies how an <see cref="Image"/> should be resized to fit its container (corresponding to CSS <c>object-fit</c>).</summary>
public enum ImageFit
{
    /// <summary>Scales the image to fit within the container while preserving its aspect ratio.</summary>
    [BuilderEnumValue("contain")] Contain,
    /// <summary>Scales the image to cover the entire container while preserving its aspect ratio, cropping if necessary.</summary>
    [BuilderEnumValue("cover")] Cover,
    /// <summary>Stretches the image to fill the container without preserving aspect ratio.</summary>
    [BuilderEnumValue("fill")] Fill,
    /// <summary>Displays the image at its intrinsic size without resizing.</summary>
    [BuilderEnumValue("none")] None,
    /// <summary>Scales the image down like <see cref="Contain"/> only if it is larger than the container; otherwise behaves like <see cref="None"/>.</summary>
    [BuilderEnumValue("scaleDown")] ScaleDown,
}
