using System.ComponentModel.DataAnnotations;

namespace DancingGoat.Services;

/// <summary>
/// Sample-only settings for <see cref="PreviewFeedSource"/>. When <see cref="Enabled"/>, the sample registers
/// a "preview" feed of synthetic items.
/// </summary>
public sealed class NewsFeedPreviewOptions
{
    public const string SectionName = "DancingGoatNewsFeedPreview";

    public bool Enabled { get; set; }

    [Range(0, 200)]
    public int ItemCount { get; set; } = 15;

    [Range(1, 24)]
    public int WindowMonths { get; set; } = 12;
}
