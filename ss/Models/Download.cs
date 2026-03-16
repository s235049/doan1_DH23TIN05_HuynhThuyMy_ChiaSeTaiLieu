using System;
using System.Collections.Generic;

namespace ss.Models;

public partial class Download
{
    public int DownloadId { get; set; }

    public int? UserId { get; set; }

    public int? DocumentId { get; set; }

    public DateTime? DownloadDate { get; set; }

    public virtual Document? Document { get; set; }

    public virtual User? User { get; set; }
}
