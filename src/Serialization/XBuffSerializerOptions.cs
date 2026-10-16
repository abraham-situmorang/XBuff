namespace XBuff.Serialization;

public sealed class XBuffSerializerOptions
{
    public static XBuffSerializerOptions Default { get; } = new();

    /// <summary>
    /// When true, compresses the binary payload using standard Brotli compression.
    /// </summary>
    public bool Compress { get; set; } = false;

    /// <summary>
    /// When true, automatically vectorizes uniform collections of objects into TabularArray containers.
    /// </summary>
    public bool AutoDetectTabular { get; set; } = true;

    /// <summary>
    /// Indent output when writing text format.
    /// </summary>
    public bool WriteIndented { get; set; } = true;
}
