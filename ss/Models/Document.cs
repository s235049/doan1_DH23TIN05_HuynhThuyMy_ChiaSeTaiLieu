using System;
using System.Collections.Generic;

namespace ss.Models;

public partial class Document
{
    public int DocumentId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public string FilePath { get; set; } = null!;

    public string? ThumbnailPath { get; set; }

    public int? CategoryId { get; set; }

    public int? UserId { get; set; }

    public int? Status { get; set; }

    public DateTime? UploadDate { get; set; }

    public int? DownloadCount { get; set; }

    public virtual Categories? Category { get; set; }

    public virtual ICollection<Download> Downloads { get; set; } = new List<Download>();

    public virtual User? User { get; set; }
}
